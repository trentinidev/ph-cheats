using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using GLib;
using Lopital;
using UnityEngine;
using Random = UnityEngine.Random;

namespace TrentiniCheats.Cheats
{
    internal enum ArrivalMode
    {
        Walking,
        Ambulance,
        Mixed,
    }

    /// <summary>
    /// "Gerar pacientes": cria pacientes do jeito que o jogo cria os do dia
    /// (InsuranceCompany.AddGeneratedPatient), mas com doença tratável e chegada em minutos.
    /// O paciente fica no estado Spawned e, na hora marcada, o próprio jogo o faz surgir num
    /// ponto da borda do mapa (GetRandomSpawnPosition) e entrar pela recepção/pronto-socorro.
    /// Ambulância: o jogo cuida da viagem (estado ReservingAmbulance), desde que o convênio
    /// tenha vagas de paciente imóvel no dia e o hospital tenha ambulância e internação.
    /// </summary>
    internal static class PatientSpawner
    {
        private const int PerFrame = 2;
        private const float MixedAmbulanceShare = 0.3f;

        public static ConfigEntry<ArrivalMode> Mode;

        /// <summary>Pacientes criados pelo mod (passam mesmo com "Pausar chegadas").</summary>
        public static readonly HashSet<BehaviorPatient> Ours = new HashSet<BehaviorPatient>();

        private static int _pending;
        private static int _done;
        private static int _failed;
        private static ArrivalMode _batchMode;
        private static TreatableDiagnoses _snapshot;
        private static GameDBMedicalCondition _forcedCondition;
        private static float _sharedVisitTime = -1f;

        public static string Status { get; private set; } = "";
        public static bool Busy => _pending > 0;

        public static void Bind(ConfigFile config)
        {
            Mode = config.Bind("Pacientes", "TipoDeChegada", ArrivalMode.Walking,
                "Como chegam os pacientes gerados: Walking (andando, clínica/recepção), Ambulance (ambulância/pronto-socorro) ou Mixed (misto).");
        }

        public static bool InGame => Hospital.Instance != null && Hospital.Instance.m_state != null && MainPanelController.sm_instance != null
            && DayTime.Instance != null && InsuranceManager.Instance != null;

        /// <summary>Enfileira a geração; os pacientes são criados aos poucos no Tick.</summary>
        public static void Request(int count) => Request(count, Mode.Value, null, simultaneous: false);

        /// <summary>
        /// Geração com opções: doença escolhida (null = sorteio entre as tratáveis) e chegada
        /// simultânea (todos com a mesma hora de chegada, para o evento de múltiplas vítimas).
        /// </summary>
        public static void Request(int count, ArrivalMode mode, GameDBMedicalCondition condition, bool simultaneous)
        {
            if (!InGame || count <= 0)
            {
                return;
            }
            if (Busy)
            {
                Status = Strings.Get("PAT_BUSY");
                return;
            }
            string problem = Check(mode);
            if (problem != null)
            {
                Status = problem;
                return;
            }
            _batchMode = mode;
            _forcedCondition = condition;
            _snapshot = TreatableDiagnoses.Snapshot();
            if (condition == null && _snapshot.Pick(mode == ArrivalMode.Ambulance ? PatientMobility.IMOBILE : PatientMobility.MOBILE) == null)
            {
                Status = Strings.Get(mode == ArrivalMode.Ambulance ? "PAT_NO_TREATABLE_AMBULANCE" : "PAT_NO_TREATABLE");
                _snapshot = null;
                return;
            }
            _sharedVisitTime = simultaneous ? NextVisitTime() : -1f;
            _pending += count;
            Status = Strings.Format("PAT_SPAWNING", _done, _done + _pending);
            Plugin.Log.LogInfo("Gerar pacientes: " + count + " (" + mode + (condition != null ? ", " + condition.DatabaseID : "") + (simultaneous ? ", simultâneos" : "") + ")");
        }

        /// <summary>Chega em poucos minutos do relógio do jogo; a janela de chegada do jogo é de 0,1 h.</summary>
        private static float NextVisitTime()
        {
            float now = DayTime.Instance.GetDayTimeHours();
            return Mathf.Min(now + 0.02f + Random.Range(0f, 0.03f), 23.88f);
        }

        /// <summary>Por que não dá para gerar nesse modo agora (null = dá).</summary>
        public static string Check(ArrivalMode mode)
        {
            if (mode == ArrivalMode.Walking)
            {
                return null;
            }
            bool ambulanceOk = CanUseAmbulance();
            if (mode == ArrivalMode.Ambulance && !ambulanceOk)
            {
                return Strings.Get("PAT_NO_AMBULANCE");
            }
            return null;
        }

        public static bool CanUseAmbulance()
        {
            return AmbulanceManager.Instance != null && AmbulanceManager.Instance.GetAmbulanceCount() > 0
                && Hospital.Instance.HasAnyInpatientDepartment() && PickInsurance(PatientMobility.IMOBILE) != null;
        }

        public static void Tick()
        {
            if (_pending <= 0)
            {
                return;
            }
            if (!InGame)
            {
                // Saiu da partida no meio da geração: descarta o resto.
                _pending = 0;
                _snapshot = null;
                _forcedCondition = null;
                _sharedVisitTime = -1f;
                return;
            }
            for (int i = 0; i < PerFrame && _pending > 0; i++)
            {
                _pending--;
                try
                {
                    if (SpawnOne())
                    {
                        _done++;
                    }
                    else
                    {
                        _failed++;
                    }
                }
                catch (Exception e)
                {
                    _failed++;
                    Plugin.Log.LogError("Falha ao gerar paciente: " + e);
                }
            }
            if (_pending == 0)
            {
                Status = _failed == 0
                    ? Strings.Format("PAT_SPAWNED", _done)
                    : Strings.Format("PAT_SPAWNED_PARTIAL", _done, _failed);
                Plugin.Log.LogInfo("Gerar pacientes: " + _done + " criados, " + _failed + " falharam.");
                _done = 0;
                _failed = 0;
                _snapshot = null;
                _forcedCondition = null;
                _sharedVisitTime = -1f;
            }
            else
            {
                Status = Strings.Format("PAT_SPAWNING", _done, _done + _pending);
            }
        }

        private static bool SpawnOne()
        {
            PatientMobility mobility = PatientMobility.MOBILE;
            if (_batchMode == ArrivalMode.Ambulance ||
                (_batchMode == ArrivalMode.Mixed && Random.value < MixedAmbulanceShare && CanUseAmbulance()))
            {
                mobility = PatientMobility.IMOBILE;
            }

            GameDBMedicalCondition condition = _forcedCondition ?? _snapshot.Pick(mobility);
            if (condition == null && mobility == PatientMobility.IMOBILE && _batchMode == ArrivalMode.Mixed)
            {
                mobility = PatientMobility.MOBILE; // misto sem doença de ambulância possível: vem andando
                condition = _snapshot.Pick(mobility);
            }
            // Doença escolhida pode sair com sintoma que impede andar: com ambulância disponível,
            // usa um convênio que aceita paciente imóvel (ele aceita os andando também).
            InsuranceCompany insurance = _forcedCondition != null && CanUseAmbulance()
                ? PickInsurance(PatientMobility.IMOBILE)
                : PickInsurance(mobility);
            if (condition == null || insurance == null)
            {
                return false;
            }

            Floor ground = Hospital.Instance.GetGroundFloor();
            Vector2i position = MapScriptInterface.Instance.GetRandomSpawnPosition();
            Entity entity = LopitalEntityFactory.CreateCharacterPatient(ground, position, condition, mobility, insurance.m_gameDBInsuranceCompany.Entry);
            BehaviorPatient patient = entity.GetComponent<BehaviorPatient>();
            if (patient.m_state.m_medicalCondition == null)
            {
                return false;
            }

            // Encaminhamento direto ao departamento, com a mesma chance que o jogo usa.
            GameDBDepartment emergency = Database.Instance.GetEntry<GameDBDepartment>("DPT_EMERGENCY");
            GameDBTweakableInt referral = Database.Instance.GetEntry<GameDBTweakableInt>("CLINIC_REFERRAL_PATIENTS_PERCENT");
            GameDBDepartment own = condition.DepartmentRef != null ? condition.DepartmentRef.Entry : null;
            if (mobility == PatientMobility.MOBILE && referral != null && own != null && own != emergency &&
                Random.Range(0, 100) > 100 - referral.Value)
            {
                Department department = MapScriptInterface.Instance.GetDepartmentOfType(own);
                if (department != null && !department.IsClosed())
                {
                    patient.m_state.m_fromReferral = true;
                    patient.ResolveComplainedAboutSymptoms();
                    patient.m_state.m_medicalCondition.UpdatePossibleDiagnoses(entity);
                    patient.ChangeDepartment(department, checkHospitalizationPlace: false);
                    patient.m_state.m_finishedAtReception = false;
                }
            }

            patient.m_state.m_fVisitTime = _sharedVisitTime >= 0f ? _sharedVisitTime : NextVisitTime();
            patient.m_state.m_patientState = PatientState.Spawned;
            ground.AddCharacter(entity);
            Ours.Add(patient);
            return true;
        }

        /// <summary>
        /// Convênio contratado e visível, ponderado pelos pacientes que ele manda no dia.
        /// Ambulância exige vaga de paciente imóvel no dia, senão o jogo manda o paciente embora.
        /// </summary>
        private static InsuranceCompany PickInsurance(PatientMobility mobility)
        {
            var options = new List<InsuranceCompany>();
            int total = 0;
            foreach (InsuranceCompany company in InsuranceManager.Instance.m_state.m_insuranceCompanies)
            {
                if (!company.m_isContracted || company.m_hidden || company.m_gameDBInsuranceCompany.Entry.Deprecated)
                {
                    continue;
                }
                int weight = mobility == PatientMobility.IMOBILE ? company.m_immobileSpawnedToday : Math.Max(1, company.m_patientsSpawnedToday);
                if (weight <= 0)
                {
                    continue;
                }
                options.Add(company);
                total += weight;
            }
            if (options.Count == 0)
            {
                return null;
            }
            int roll = Random.Range(0, total);
            foreach (InsuranceCompany company in options)
            {
                int weight = mobility == PatientMobility.IMOBILE ? company.m_immobileSpawnedToday : Math.Max(1, company.m_patientsSpawnedToday);
                if (roll < weight)
                {
                    return company;
                }
                roll -= weight;
            }
            return options[options.Count - 1];
        }
    }
}
