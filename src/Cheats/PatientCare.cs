using System;
using System.Collections.Generic;
using GLib;
using Lopital;

namespace TrentiniCheats.Cheats
{
    /// <summary>
    /// Pacientes (v1.1): curar o selecionado, tirar o risco de colapso dos críticos, limpar o
    /// hospital e a lista de doenças do banco para o gerador com diagnóstico específico.
    /// </summary>
    internal static class PatientCare
    {
        // ------------------------------------------------------------ curar

        /// <summary>
        /// Cura: diagnóstico certo, sintomas desligados, tratamento principal registrado como feito
        /// e sem risco de colapso/morte. Depois sai pelo caminho limpo da "Forçar alta": conta como
        /// tratado e o convênio paga.
        /// </summary>
        public static string Cure(Entity patientEntity)
        {
            if (!Unstuck.IsPatient(patientEntity))
            {
                return Strings.Get("UNS_SELECT_PATIENT");
            }
            BehaviorPatient patient = patientEntity.GetComponent<BehaviorPatient>();
            MedicalCondition condition = patient.m_state.m_medicalCondition;
            if (condition == null || patient.m_state.m_deathTriggered || patient.m_state.m_patientState == PatientState.Left ||
                patient.m_state.m_patientState == PatientState.Dead || patient.m_state.m_patientState == PatientState.Spawned)
            {
                return Strings.Format("UNS_PATIENT_BUSY", Unstuck.DisplayName(patientEntity));
            }
            GameDBMedicalCondition real = condition.m_gameDBMedicalCondition.Entry;
            condition.m_diagnosedMedicalCondition = real;
            condition.m_correctlyDiagnosed = true;
            RemoveRisk(condition);
            foreach (Symptom symptom in condition.m_symptoms)
            {
                symptom.m_active = false;
            }

            // O jogo considera tratado quando um tratamento do sintoma principal está entre os feitos.
            GameDBSymptom main = real.GetMainSymptom();
            ProcedureQueue queue = patientEntity.GetComponent<ProcedureComponent>().m_state.m_procedureQueue;
            if (main != null && main.Treatments != null && main.Treatments.Length > 0 && main.Treatments[0].Entry != null)
            {
                queue.m_finishedTreatmentStates.Add(new TreatmentState { m_treatment = main.Treatments[0].Entry });
            }
            Plugin.Log.LogInfo("Curar: " + Unstuck.DisplayName(patientEntity) + " (" + real.DatabaseID + ")");
            Unstuck.ForceDischarge(patientEntity);
            return Strings.Format("PAT_CURED", Unstuck.DisplayName(patientEntity));
        }

        /// <summary>Desarma os cronômetros de colapso (método do próprio jogo) e de morte.</summary>
        private static void RemoveRisk(MedicalCondition condition)
        {
            condition.DisableCollapseTimers();
            foreach (Symptom symptom in condition.m_symptoms)
            {
                symptom.m_deathTriggerTimeHours = -1f;
            }
        }

        // ------------------------------------------------------------ críticos

        /// <summary>Pacientes com cronômetro de colapso ou de morte armado (e que ainda não colapsaram).</summary>
        public static List<Entity> CriticalPatients()
        {
            var list = new List<Entity>();
            foreach (Entity e in AllPatients())
            {
                BehaviorPatient patient = e.GetComponent<BehaviorPatient>();
                PatientState s = patient.m_state.m_patientState;
                if (s == PatientState.Collapsing || s == PatientState.GoingToCollapse || patient.m_state.m_deathTriggered)
                {
                    continue;
                }
                MedicalCondition condition = patient.m_state.m_medicalCondition;
                if (condition == null)
                {
                    continue;
                }
                foreach (Symptom symptom in condition.m_symptoms)
                {
                    if (symptom.m_active && (symptom.m_collapseTriggerTimeHours > 0f || symptom.m_deathTriggerTimeHours > 0f))
                    {
                        list.Add(e);
                        break;
                    }
                }
            }
            return list;
        }

        public static int CureCritical(List<Entity> patients)
        {
            int count = 0;
            foreach (Entity e in patients)
            {
                BehaviorPatient patient = e != null ? e.GetComponent<BehaviorPatient>() : null;
                if (patient != null && patient.m_state.m_medicalCondition != null)
                {
                    RemoveRisk(patient.m_state.m_medicalCondition);
                    count++;
                }
            }
            Plugin.Log.LogInfo("Curar críticos: risco de colapso removido de " + count + " paciente(s).");
            return count;
        }

        // ------------------------------------------------------------ limpar hospital

        /// <summary>Pacientes dentro do hospital (sem os que ainda não chegaram e os que já saíram).</summary>
        public static List<Entity> PatientsInside()
        {
            var list = new List<Entity>();
            foreach (Entity e in AllPatients())
            {
                PatientState s = e.GetComponent<BehaviorPatient>().m_state.m_patientState;
                if (s != PatientState.Spawned && s != PatientState.SpawnedFromDisabledInsurance && s != PatientState.Left &&
                    s != PatientState.Dead && s != PatientState.Leaving)
                {
                    list.Add(e);
                }
            }
            return list;
        }

        /// <summary>Alta limpa para todos e filas das salas conferidas.</summary>
        public static int ClearHospital()
        {
            int count = 0;
            foreach (Entity e in PatientsInside())
            {
                try
                {
                    Unstuck.ForceDischarge(e);
                    count++;
                }
                catch (Exception ex)
                {
                    Plugin.Log.LogError("Limpar hospital: falha em " + Unstuck.DisplayName(e) + ": " + ex);
                }
            }
            foreach (Department department in Hospital.Instance.m_departments)
            {
                foreach (EntityIDPointer<Room> pointer in department.m_departmentPersistentData.m_rooms)
                {
                    Room room = pointer.GetEntity();
                    if (room == null) continue;
                    RoomPersistentData data = room.m_roomPersistentData;
                    room.CheckQueue(data.m_characterQueue);
                    room.CheckQueue(data.m_characterQueueLab);
                    room.CheckQueue(data.m_characterQueueUnits);
                }
            }
            Plugin.Log.LogInfo("Limpar hospital: alta para " + count + " paciente(s).");
            return count;
        }

        private static IEnumerable<Entity> AllPatients()
        {
            if (Hospital.Instance == null || Hospital.Instance.m_floors == null)
            {
                yield break;
            }
            foreach (Floor floor in Hospital.Instance.m_floors)
            {
                foreach (Entity e in floor.GetCharacters())
                {
                    if (e != null && e.GetComponent<BehaviorPatient>() != null)
                    {
                        yield return e;
                    }
                }
            }
        }

        // ------------------------------------------------------------ doenças para o gerador

        public sealed class ConditionEntry
        {
            public GameDBMedicalCondition Condition;
            public string Name;
            public string Department;
        }

        private static List<ConditionEntry> _all;

        /// <summary>Todas as doenças habilitadas do banco (inclusive de mods), com nome e departamento traduzidos.</summary>
        public static List<ConditionEntry> AllConditions()
        {
            if (_all != null || Database.Instance == null)
            {
                return _all ?? new List<ConditionEntry>();
            }
            _all = new List<ConditionEntry>();
            foreach (GameDBMedicalCondition condition in Database.Instance.GetEntries<GameDBMedicalCondition>())
            {
                if (condition == null || condition.Disabled)
                {
                    continue;
                }
                _all.Add(new ConditionEntry
                {
                    Condition = condition,
                    Name = StringTable.GetInstance().GetLocalizedText(condition.DatabaseID.ToString()),
                    Department = condition.DepartmentRef != null && condition.DepartmentRef.Entry != null
                        ? StringTable.GetInstance().GetLocalizedText(condition.DepartmentRef.Entry) : "",
                });
            }
            _all.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase));
            return _all;
        }

        /// <summary>Busca por nome, departamento ou ID do banco (sem diferenciar maiúsculas).</summary>
        public static List<ConditionEntry> Search(string text, int max)
        {
            var result = new List<ConditionEntry>();
            string needle = (text ?? "").Trim();
            foreach (ConditionEntry entry in AllConditions())
            {
                if (needle.Length == 0 ||
                    entry.Name.IndexOf(needle, StringComparison.CurrentCultureIgnoreCase) >= 0 ||
                    entry.Department.IndexOf(needle, StringComparison.CurrentCultureIgnoreCase) >= 0 ||
                    entry.Condition.DatabaseID.ToString().IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    result.Add(entry);
                    if (result.Count >= max)
                    {
                        break;
                    }
                }
            }
            return result;
        }
    }
}
