using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using GLib;
using Lopital;
using UnityEngine;

namespace TrentiniCheats.Cheats
{
    /// <summary>
    /// Ações de destravar. Regra de compatibilidade: só usa os métodos do próprio jogo
    /// (SwitchState, SetReserved, CancelReservation...), que é onde o Hospital Fixes, o Flow
    /// Optimizer e o Patient Life se penduram. Assim eles enxergam a mudança e limpam o estado
    /// deles, e o mod não duplica nenhuma correção: isto é o remédio manual para o que escapar.
    /// </summary>
    internal static class Unstuck
    {
        public static ConfigEntry<float> StuckHours;

        public static void Bind(ConfigFile config)
        {
            StuckHours = config.Bind("Destravar", "HorasParadoParaDestravarTudo", 3f,
                new ConfigDescription("\"Destravar tudo\" considera travado quem está há mais que isso (horas do jogo) na mesma ação.",
                    new AcceptableValueRange<float>(0.5f, 48f)));
        }

        // ------------------------------------------------------------ seleção

        /// <summary>Personagem aberto no cartão (painel de personagem visível), ou null.</summary>
        public static Entity SelectedCharacter()
        {
            CharacterPanelController panel = CharacterPanelController.Instance;
            if (panel == null || !panel.gameObject.activeInHierarchy)
            {
                return null;
            }
            try
            {
                return panel.Character;
            }
            catch (NullReferenceException)
            {
                return null;
            }
        }

        /// <summary>
        /// Sala alvo do "Resetar sala": a do painel de sala, se estiver aberto; senão, a sala onde
        /// está o personagem selecionado (no modo normal o jogo não deixa selecionar sala).
        /// </summary>
        public static Room SelectedRoom()
        {
            MapEditorUIController ui = MapEditorUIController.Instance;
            if (ui != null && ui.m_roomPanel != null && ui.m_roomPanel.activeInHierarchy)
            {
                RoomPanelController panel = ui.m_roomPanel.GetComponent<RoomPanelController>();
                if (panel != null && panel.m_room != null)
                {
                    return panel.m_room;
                }
            }
            Entity character = SelectedCharacter();
            WalkComponent walk = character != null ? character.GetComponent<WalkComponent>() : null;
            return walk != null && MapScriptInterface.Instance != null ? MapScriptInterface.Instance.GetRoomAt(walk) : null;
        }

        /// <summary>Nome como o jogo mostra no cartão (o Entity.Name vem com prefixo "Patient ").</summary>
        public static string DisplayName(Entity e)
        {
            CharacterPersonalInfoComponent info = e != null ? e.GetComponent<CharacterPersonalInfoComponent>() : null;
            return info != null && info.m_personalInfo != null ? info.m_personalInfo.GetFullName() : (e != null ? e.Name : "");
        }

        public static bool IsStaff(Entity e) => e != null && e.GetComponent<EmployeeComponent>() != null;
        public static bool IsPatient(Entity e) => e != null && e.GetComponent<BehaviorPatient>() != null;

        // ------------------------------------------------------------ destravar funcionário

        public static string UnstickStaff(Entity employee)
        {
            if (!IsStaff(employee))
            {
                return Strings.Get("UNS_SELECT_STAFF");
            }
            if (IsOffShift(employee))
            {
                return Strings.Format("UNS_OFF_SHIFT", DisplayName(employee));
            }
            // 1. Procedimentos em que ele está: aborta (e devolve o procedimento à fila do paciente).
            foreach (ProcedureScript script in ScriptsWith(employee))
            {
                AbortScript(script, requeue: true);
            }
            // 2. Reserva, uso de objeto (pia, cadeira) e caminhada.
            Behavior behavior = employee.GetComponent<Behavior>();
            behavior.SetReserved(false, string.Empty, null);
            StopActivity(employee);
            // 3. IA de volta ao começo, pelo SwitchState de cada função.
            ResetStaffState(employee);
            Teleport(employee);
            Plugin.Log.LogInfo("Destravar: funcionário " + employee.Name);
            return Strings.Format("UNS_DONE", DisplayName(employee));
        }

        private static bool IsOffShift(Entity e)
        {
            BehaviorDoctor doctor = e.GetComponent<BehaviorDoctor>();
            if (doctor != null)
            {
                DoctorState s = doctor.m_state.m_doctorState;
                return s == DoctorState.AtHome || s == DoctorState.FiredAtHome || s == DoctorState.Commuting || s == DoctorState.Training;
            }
            BehaviorNurse nurse = e.GetComponent<BehaviorNurse>();
            if (nurse != null)
            {
                NurseState s = nurse.m_state.m_nurseState;
                return s == NurseState.AtHome || s == NurseState.FiredAtHome || s == NurseState.Commuting || s == NurseState.Training;
            }
            BehaviorLabSpecialist lab = e.GetComponent<BehaviorLabSpecialist>();
            if (lab != null)
            {
                LabSpecialistState s = lab.m_state.m_labSpecialistState;
                return s == LabSpecialistState.AtHome || s == LabSpecialistState.FiredAtHome || s == LabSpecialistState.Commuting || s == LabSpecialistState.Training;
            }
            BehaviorJanitor janitor = e.GetComponent<BehaviorJanitor>();
            if (janitor != null)
            {
                BehaviorJanitorState s = janitor.m_state.m_janitorState;
                return s == BehaviorJanitorState.AtHome || s == BehaviorJanitorState.FiredAtHome || s == BehaviorJanitorState.Training;
            }
            return false;
        }

        private static void ResetStaffState(Entity e)
        {
            BehaviorDoctor doctor = e.GetComponent<BehaviorDoctor>();
            if (doctor != null)
            {
                doctor.SwitchState(DoctorState.Idle);
                return;
            }
            BehaviorNurse nurse = e.GetComponent<BehaviorNurse>();
            if (nurse != null)
            {
                nurse.SwitchState(NurseState.Idle);
                return;
            }
            BehaviorLabSpecialist lab = e.GetComponent<BehaviorLabSpecialist>();
            if (lab != null)
            {
                lab.SwitchState(LabSpecialistState.Idle);
                return;
            }
            BehaviorJanitor janitor = e.GetComponent<BehaviorJanitor>();
            if (janitor != null)
            {
                // Zelador não tem "Idle": volta a ir para o posto, que escolhe a próxima sala.
                janitor.SwitchState(BehaviorJanitorState.GoingToWorkplace);
            }
        }

        // ------------------------------------------------------------ destravar paciente

        public static string UnstickPatient(Entity patientEntity)
        {
            if (!IsPatient(patientEntity))
            {
                return Strings.Get("UNS_SELECT_PATIENT");
            }
            BehaviorPatient patient = patientEntity.GetComponent<BehaviorPatient>();
            PatientState state = patient.m_state.m_patientState;
            if (state == PatientState.Spawned || state == PatientState.Left || state == PatientState.Dead ||
                state == PatientState.Collapsing || state == PatientState.GoingToCollapse || patient.m_state.m_deathTriggered)
            {
                return Strings.Format("UNS_PATIENT_BUSY", DisplayName(patientEntity));
            }

            AbortPatientProcedures(patientEntity, requeue: true);
            HospitalizationComponent hospitalization = patientEntity.GetComponent<HospitalizationComponent>();
            if (hospitalization != null && hospitalization.IsHospitalized())
            {
                // Internado: a internação escolhe o próximo passo sozinha a partir do Idle.
                StopActivity(patientEntity, keepBed: true);
                hospitalization.SwitchState(hospitalization.m_state.m_bed != null && hospitalization.m_state.m_bed.GetEntity() != null ? HospitalizationState.Idle : HospitalizationState.FindNewBed);
            }
            else
            {
                StopActivity(patientEntity);
                ReleasePatientLinks(patient);
                patient.SwitchState(PatientState.Idle);
                Teleport(patientEntity);
            }
            Plugin.Log.LogInfo("Destravar: paciente " + patientEntity.Name);
            return Strings.Format("UNS_DONE", DisplayName(patientEntity));
        }

        /// <summary>Solta cadeira, sala de espera e enfermeira (parte do DebugReset do jogo, sem sortear nova doença).</summary>
        private static void ReleasePatientLinks(BehaviorPatient patient)
        {
            if (patient.m_state.m_chair != null && patient.m_state.m_chair.GetEntity() != null)
            {
                patient.m_state.m_chair.GetEntity().User = null;
            }
            patient.m_state.m_chair = null;
            if (patient.m_state.m_nurse != null && patient.m_state.m_nurse.GetEntity() != null)
            {
                BehaviorNurse nurse = patient.m_state.m_nurse.GetEntity().GetComponent<BehaviorNurse>();
                if (nurse != null && nurse.CurrentPatient == patient.m_entity)
                {
                    nurse.CurrentPatient = null;
                }
            }
            patient.m_state.m_nurse = null;
            patient.m_state.m_waitingRoom = null;
        }

        // ------------------------------------------------------------ alta e cancelar

        /// <summary>
        /// Alta: para internados, leva a internação a WaitingToBeReleased (o mesmo ponto em que o
        /// médico libera) e o jogo faz o resto: paga, conta como tratado/liberado e manda para casa.
        /// Ambulatório: vai embora, pagando só se já tiver sido tratado.
        /// </summary>
        public static string ForceDischarge(Entity patientEntity)
        {
            if (!IsPatient(patientEntity))
            {
                return Strings.Get("UNS_SELECT_PATIENT");
            }
            BehaviorPatient patient = patientEntity.GetComponent<BehaviorPatient>();
            if (patient.m_state.m_deathTriggered || patient.m_state.m_patientState == PatientState.Left || patient.m_state.m_patientState == PatientState.Dead)
            {
                return Strings.Format("UNS_PATIENT_BUSY", DisplayName(patientEntity));
            }
            AbortPatientProcedures(patientEntity, requeue: false);
            ProcedureComponent procedures = patientEntity.GetComponent<ProcedureComponent>();
            procedures.CancelReservation();
            procedures.ClearPlannedProcedures();

            HospitalizationComponent hospitalization = patientEntity.GetComponent<HospitalizationComponent>();
            if (hospitalization != null && hospitalization.IsHospitalized())
            {
                patient.m_state.m_requestedHospitalizationTreatment = null;
                hospitalization.SwitchState(HospitalizationState.WaitingToBeReleased);
            }
            else
            {
                StopActivity(patientEntity);
                ReleasePatientLinks(patient);
                TimeCheats.SuppressUntreated = true;
                try
                {
                    patient.Leave(pay: patient.HasBeenTreated());
                }
                finally
                {
                    TimeCheats.SuppressUntreated = false;
                }
            }
            Plugin.Log.LogInfo("Alta forçada: " + patientEntity.Name);
            return Strings.Format("UNS_DISCHARGED", DisplayName(patientEntity));
        }

        /// <summary>Cancela o procedimento em andamento (o "laranja" que o jogo não deixa) e, se pedido, os planejados.</summary>
        public static string CancelProcedures(Entity patientEntity, bool includePlanned)
        {
            if (!IsPatient(patientEntity))
            {
                return Strings.Get("UNS_SELECT_PATIENT");
            }
            int cancelled = AbortPatientProcedures(patientEntity, requeue: false);
            ProcedureComponent procedures = patientEntity.GetComponent<ProcedureComponent>();
            if (includePlanned)
            {
                cancelled += procedures.m_state.m_procedureQueue.m_plannedExaminationStates.Count + procedures.m_state.m_procedureQueue.m_plannedTreatmentStates.Count;
                procedures.CancelReservation();
                procedures.ClearPlannedProcedures();
            }
            HospitalizationComponent hospitalization = patientEntity.GetComponent<HospitalizationComponent>();
            if (hospitalization != null && hospitalization.IsHospitalized())
            {
                hospitalization.m_state.m_procedureReservationStatus = ProcedureReservationStatus.NONE;
                hospitalization.SwitchState(hospitalization.m_state.m_bed != null && hospitalization.m_state.m_bed.GetEntity() != null ? HospitalizationState.Idle : HospitalizationState.FindNewBed);
            }
            else
            {
                BehaviorPatient patient = patientEntity.GetComponent<BehaviorPatient>();
                if (patient.m_state.m_patientState == PatientState.BeingExamined || patient.m_state.m_patientState == PatientState.BeingTreated)
                {
                    StopActivity(patientEntity);
                    patient.SwitchState(PatientState.Idle);
                }
            }
            Plugin.Log.LogInfo("Cancelar procedimentos de " + patientEntity.Name + ": " + cancelled);
            return Strings.Format("UNS_CANCELLED", cancelled, DisplayName(patientEntity));
        }

        // ------------------------------------------------------------ sala

        public static string ResetRoom(Room room)
        {
            if (room == null)
            {
                return Strings.Get("UNS_SELECT_ROOM");
            }
            int scripts = 0;
            foreach (ProcedureScript script in new List<ProcedureScript>(ProcedureManager.GetInstance().m_scriptEntities))
            {
                EntityIDPointer<Room> scriptRoom = script.m_stateData.m_procedureScene.m_room;
                if (scriptRoom != null && scriptRoom.GetEntity() == room)
                {
                    AbortScript(script, requeue: true);
                    scripts++;
                }
            }

            int freed = 0;
            Floor floor = FloorOf(room);
            if (floor != null)
            {
                var liveScripts = new HashSet<Entity>();
                foreach (ProcedureScript script in ProcedureManager.GetInstance().m_scriptEntities)
                {
                    liveScripts.Add(script);
                }
                foreach (TileObject tileObject in room.GetAllObjects(floor))
                {
                    Entity owner = tileObject.Owner;
                    if (owner != null && owner is ProcedureScript && !liveScripts.Contains(owner))
                    {
                        tileObject.Owner = null;
                        freed++;
                    }
                    Entity user = tileObject.User;
                    if (user != null && !IsUsing(user, tileObject))
                    {
                        tileObject.User = null;
                        freed++;
                    }
                }
            }
            RoomPersistentData data = room.m_roomPersistentData;
            if (data.m_currentProcedureOwner != null && data.m_currentProcedureOwner.GetEntity() == null)
            {
                data.m_currentProcedureOwner = null;
                freed++;
            }
            data.m_reservedByCharacter = null;
            room.CheckQueue(data.m_characterQueue);
            room.CheckQueue(data.m_characterQueueLab);
            room.CheckQueue(data.m_characterQueueUnits);
            Plugin.Log.LogInfo("Resetar sala: " + scripts + " procedimentos abortados, " + freed + " reservas soltas.");
            return Strings.Format("UNS_ROOM_DONE", scripts, freed);
        }

        private static bool IsUsing(Entity user, TileObject tileObject)
        {
            WalkComponent walk = user.GetComponent<WalkComponent>();
            if (walk != null && walk.m_state.m_objectSittingOn != null && walk.m_state.m_objectSittingOn.GetEntity() == tileObject)
            {
                return true;
            }
            BehaviorPatient patient = user.GetComponent<BehaviorPatient>();
            if (patient != null)
            {
                // Paciente indo sentar na cadeira dele é reserva legítima; qualquer outro caso é sobra.
                return patient.m_state.m_patientState != PatientState.Left && patient.m_state.m_chair != null &&
                       patient.m_state.m_chair.GetEntity() == tileObject;
            }
            // Funcionário: o objeto é dele enquanto ele estiver dentro da sala.
            return walk != null && MapScriptInterface.Instance.GetRoomAt(walk) == RoomOf(tileObject);
        }

        private static Room RoomOf(TileObject tileObject)
        {
            return tileObject != null ? MapScriptInterface.Instance.GetRoomAt(tileObject) : null;
        }

        private static Floor FloorOf(Room room)
        {
            foreach (Floor floor in Hospital.Instance.m_floors)
            {
                if (floor.m_rooms.Contains(room))
                {
                    return floor;
                }
            }
            return null;
        }

        // ------------------------------------------------------------ destravar tudo

        public sealed class StuckCharacter
        {
            public Entity Entity;
            public string Description;
        }

        /// <summary>Personagens há mais de StuckHours na mesma ação que não é de descanso/espera normal.</summary>
        public static List<StuckCharacter> Scan()
        {
            var result = new List<StuckCharacter>();
            float limit = DayTime.Instance.IngameTimeHoursToRealTimeSeconds(StuckHours.Value);
            foreach (Floor floor in Hospital.Instance.m_floors)
            {
                foreach (Entity entity in floor.GetCharacters())
                {
                    string why = StuckReason(entity, limit);
                    if (why != null)
                    {
                        result.Add(new StuckCharacter { Entity = entity, Description = DisplayName(entity) + " (" + why + ")" });
                    }
                }
            }
            return result;
        }

        public static int UnstickAll(List<StuckCharacter> list)
        {
            int done = 0;
            foreach (StuckCharacter stuck in list)
            {
                try
                {
                    if (IsStaff(stuck.Entity))
                    {
                        UnstickStaff(stuck.Entity);
                    }
                    else
                    {
                        UnstickPatient(stuck.Entity);
                    }
                    done++;
                }
                catch (Exception e)
                {
                    Plugin.Log.LogError("Destravar tudo: falha em " + stuck.Description + ": " + e);
                }
            }
            return done;
        }

        private static string StuckReason(Entity e, float limit)
        {
            BehaviorDoctor doctor = e.GetComponent<BehaviorDoctor>();
            if (doctor != null)
            {
                DoctorState s = doctor.m_state.m_doctorState;
                bool normal = s == DoctorState.Idle || s == DoctorState.AtHome || s == DoctorState.FiredAtHome || s == DoctorState.Commuting ||
                              s == DoctorState.Training || s == DoctorState.FillingFreeTime || s == DoctorState.FilingReports;
                return !normal && doctor.m_state.m_timeInState > limit ? s.ToString() : null;
            }
            BehaviorNurse nurse = e.GetComponent<BehaviorNurse>();
            if (nurse != null)
            {
                NurseState s = nurse.m_state.m_nurseState;
                bool normal = s == NurseState.Idle || s == NurseState.AtHome || s == NurseState.FiredAtHome || s == NurseState.Commuting ||
                              s == NurseState.Training || s == NurseState.FillingFreeTime;
                return !normal && nurse.m_state.m_timeInState > limit ? s.ToString() : null;
            }
            BehaviorLabSpecialist lab = e.GetComponent<BehaviorLabSpecialist>();
            if (lab != null)
            {
                LabSpecialistState s = lab.m_state.m_labSpecialistState;
                bool normal = s == LabSpecialistState.Idle || s == LabSpecialistState.AtHome || s == LabSpecialistState.FiredAtHome ||
                              s == LabSpecialistState.Commuting || s == LabSpecialistState.Training || s == LabSpecialistState.FillingFreeTime;
                return !normal && lab.m_state.m_timeInState > limit ? s.ToString() : null;
            }
            BehaviorJanitor janitor = e.GetComponent<BehaviorJanitor>();
            if (janitor != null)
            {
                BehaviorJanitorState s = janitor.m_state.m_janitorState;
                bool normal = s == BehaviorJanitorState.AtHome || s == BehaviorJanitorState.FiredAtHome || s == BehaviorJanitorState.AdminIdle ||
                              s == BehaviorJanitorState.Training || s == BehaviorJanitorState.FillingFreeTime;
                return !normal && janitor.m_state.m_timeInState > limit ? s.ToString() : null;
            }
            BehaviorPatient patient = e.GetComponent<BehaviorPatient>();
            if (patient != null)
            {
                PatientState s = patient.m_state.m_patientState;
                if (s == PatientState.OverriddenByHospitalization)
                {
                    HospitalizationComponent h = e.GetComponent<HospitalizationComponent>();
                    HospitalizationState hs = h.m_state.m_hospitalizationState;
                    bool resting = hs == HospitalizationState.InBed || hs == HospitalizationState.Sleeping ||
                                   hs == HospitalizationState.WaitingToBeReleased || hs == HospitalizationState.TransportedAway ||
                                   hs == HospitalizationState.BlockedByAmbiguousResults || hs == HospitalizationState.BlockedByNoTreatment;
                    return !resting && h.m_state.m_timeInState > limit ? hs.ToString() : null;
                }
                bool waiting = s == PatientState.Spawned || s == PatientState.SpawnedFromDisabledInsurance || s == PatientState.Left ||
                               s == PatientState.Dead || s == PatientState.WaitingSitting || s == PatientState.WaitingStandingIdle ||
                               s == PatientState.WaitingSittingInPharmacy || s == PatientState.WaitingStandingInPharmacy ||
                               s == PatientState.BlockedByAmbiguousResults || s == PatientState.BlockedByComplicatedDiagnosis ||
                               s == PatientState.BlockedByNoTreatment || s == PatientState.ReservingAmbulance ||
                               s == PatientState.WaitingForAmbulance || s == PatientState.Collapsing || s == PatientState.GoingToCollapse;
                return !waiting && patient.m_state.m_timeInState > limit ? s.ToString() : null;
            }
            return null;
        }

        // ------------------------------------------------------------ peças comuns

        /// <summary>Scripts de procedimento em que o personagem participa (como paciente ou equipe).</summary>
        private static List<ProcedureScript> ScriptsWith(Entity character)
        {
            var list = new List<ProcedureScript>();
            foreach (ProcedureScript script in ProcedureManager.GetInstance().m_scriptEntities)
            {
                ProcedureScene scene = script.m_stateData.m_procedureScene;
                if (scene == null)
                {
                    continue;
                }
                if (Is(scene.m_patient, character) || Is(scene.m_labSpecialist, character) || Is(scene.m_janitor, character) ||
                    Any(scene.m_doctors, character) || Any(scene.m_nurses, character) || Any(scene.m_indistinctEmployees, character))
                {
                    list.Add(script);
                }
            }
            return list;
        }

        private static bool Is(EntityIDPointer<Entity> pointer, Entity character) => pointer != null && pointer.GetEntity() == character;

        private static bool Any(List<EntityIDPointer<Entity>> pointers, Entity character)
        {
            if (pointers == null)
            {
                return false;
            }
            foreach (EntityIDPointer<Entity> pointer in pointers)
            {
                if (Is(pointer, character))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Aborta os procedimentos do paciente (o em andamento e o reservado). Devolve quantos.</summary>
        private static int AbortPatientProcedures(Entity patientEntity, bool requeue)
        {
            int count = 0;
            foreach (ProcedureScript script in ScriptsWith(patientEntity))
            {
                if (Is(script.m_stateData.m_procedureScene.m_patient, patientEntity))
                {
                    AbortScript(script, requeue);
                    count++;
                }
            }
            ProcedureComponent procedures = patientEntity.GetComponent<ProcedureComponent>();
            if (procedures != null && procedures.m_state.m_reservedProcedureScript != null)
            {
                procedures.CancelReservation();
            }
            return count;
        }

        /// <summary>
        /// Encerra um script de procedimento como o jogo faz ao terminar um (ProcedureComponent.Update),
        /// só que sem contar estatística: avisa todo mundo da cena, solta equipamento e reservas,
        /// tira do ProcedureManager. Com requeue, o exame/tratamento volta para a frente da fila.
        /// </summary>
        private static void AbortScript(ProcedureScript script, bool requeue)
        {
            ProcedureScene scene = script.m_stateData.m_procedureScene;
            Entity patient = scene.m_patient != null ? scene.m_patient.GetEntity() : null;

            var cancel = new Message(Messages.CANCEL_OVERRIDE_BY_PROCEDURE_SCRIPT);
            foreach (Entity member in Members(scene))
            {
                Behavior behavior = member.GetComponent<Behavior>();
                if (behavior != null && member != patient)
                {
                    behavior.ReceiveMessage(cancel);
                    behavior.SetReserved(false, string.Empty, null);
                }
            }
            script.ResetOwnerOfEquipment();
            script.ResetPatientReservationInfo();
            ProcedureManager.GetInstance().RemoveScript(script);

            if (patient != null)
            {
                ProcedureComponent procedures = patient.GetComponent<ProcedureComponent>();
                ProcedureQueue queue = procedures.m_state.m_procedureQueue;
                if (procedures.m_state.m_currentProcedureScript != null && procedures.m_state.m_currentProcedureScript.GetEntity() == script)
                {
                    procedures.m_state.m_currentProcedureScript = null;
                }
                if (procedures.m_state.m_reservedProcedureScript != null && procedures.m_state.m_reservedProcedureScript.GetEntity() == script)
                {
                    procedures.m_state.m_reservedProcedureScript = null;
                }
                GameDBExamination exam = script.m_stateData.m_examination != null ? script.m_stateData.m_examination.Entry : null;
                GameDBTreatment treatment = script.m_stateData.m_treatment != null ? script.m_stateData.m_treatment.Entry : null;
                if (exam != null && queue.m_activeExamination != null && queue.m_activeExamination.Entry == exam)
                {
                    queue.m_activeExamination = null;
                    if (requeue)
                    {
                        queue.InsertPlannedExamination(exam);
                    }
                }
                if (treatment != null && (treatment.TreatmentType == TreatmentType.PROCEDURE || treatment.TreatmentType == TreatmentType.SURGERY))
                {
                    queue.m_activeTreatmentStates.RemoveAll(t => t.m_treatment != null && t.m_treatment.Entry == treatment);
                    if (requeue)
                    {
                        queue.InsertPlannedTreatmentToFront(treatment);
                    }
                }
            }
            script.Destroy();
        }

        private static IEnumerable<Entity> Members(ProcedureScene scene)
        {
            var seen = new HashSet<Entity>();
            var pointers = new List<EntityIDPointer<Entity>> { scene.m_patient, scene.m_labSpecialist, scene.m_janitor };
            if (scene.m_doctors != null) pointers.AddRange(scene.m_doctors);
            if (scene.m_nurses != null) pointers.AddRange(scene.m_nurses);
            if (scene.m_indistinctEmployees != null) pointers.AddRange(scene.m_indistinctEmployees);
            foreach (EntityIDPointer<Entity> pointer in pointers)
            {
                Entity e = pointer != null ? pointer.GetEntity() : null;
                if (e != null && seen.Add(e))
                {
                    yield return e;
                }
            }
        }

        /// <summary>Para de andar e de usar objeto (ex.: a pia no loop de lavar as mãos) e levanta.</summary>
        private static void StopActivity(Entity e, bool keepBed = false)
        {
            UseComponent use = e.GetComponent<UseComponent>();
            if (use != null)
            {
                use.Interrupt();
            }
            WalkComponent walk = e.GetComponent<WalkComponent>();
            if (walk == null)
            {
                return;
            }
            walk.Stop();
            if (!keepBed && walk.m_state.m_objectSittingOn != null && walk.m_state.m_objectSittingOn.GetEntity() != null)
            {
                walk.StandUp();
            }
        }

        /// <summary>Move o personagem para o ladrilho livre e acessível mais próximo (busca em largura respeitando paredes e portas).</summary>
        private static void Teleport(Entity e)
        {
            WalkComponent walk = e.GetComponent<WalkComponent>();
            Floor floor = walk != null ? walk.Floor : null;
            if (floor == null)
            {
                return;
            }
            Vector2i start = walk.GetCurrentTileSafe();
            var visited = new HashSet<long> { Key(start) };
            var queue = new Queue<Vector2i>();
            queue.Enqueue(start);
            int[] dx = { 1, -1, 0, 0 };
            int[] dy = { 0, 0, 1, -1 };
            while (queue.Count > 0 && visited.Count < 600)
            {
                Vector2i tile = queue.Dequeue();
                if (tile != start && IsFreeTile(floor, tile))
                {
                    walk.ForceWorldPosition(tile.m_x + 0.5f, tile.m_y + 0.5f);
                    return;
                }
                for (int i = 0; i < 4; i++)
                {
                    var next = new Vector2i(tile.m_x + dx[i], tile.m_y + dy[i]);
                    if (next.m_x < 0 || next.m_y < 0 || next.m_x >= floor.m_size.m_x || next.m_y >= floor.m_size.m_y || !visited.Add(Key(next)))
                    {
                        continue;
                    }
                    if (floor.IsAccessible(tile, next, start, next, 0, ignoreObjects: true, ignoreAccessRights: true))
                    {
                        queue.Enqueue(next);
                    }
                }
            }
        }

        private static bool IsFreeTile(Floor floor, Vector2i tile)
        {
            return !floor.IsAnyBlockingObjectAt(tile) && !floor.IsInMidair(tile) && !floor.IsLocked(tile);
        }

        private static long Key(Vector2i v) => ((long)v.m_x << 32) | (uint)v.m_y;
    }
}
