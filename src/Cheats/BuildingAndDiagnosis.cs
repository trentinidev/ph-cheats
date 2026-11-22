using System;
using BepInEx.Configuration;
using GLib;
using HarmonyLib;
using Lopital;
using UnityEngine;

namespace TrentiniCheats.Cheats
{
    /// <summary>
    /// Construção grátis. Liga a construção livre do sandbox (m_freeBuilding) no meio da partida:
    /// é o que o jogo consulta para cobrar, reembolsar e deixar construir sem saldo. Como esse
    /// valor é gravado no save, o Prefix do Save devolve o valor original enquanto o arquivo é
    /// escrito: o save nunca fica "grátis para sempre", e tirar o mod não deixa rastro.
    /// O Prefix em Hospital.Spend (StaffCheats.SpendPatch) garante que nenhuma obra cobre.
    /// </summary>
    internal static class BuildingCheats
    {
        public static ConfigEntry<bool> Enabled;

        private static object _state;
        private static bool _original;
        private static float _nextCheck;

        public static void Bind(ConfigFile config)
        {
            Enabled = config.Bind("Construcao", "ConstrucaoGratis", false,
                "Construir não custa nada, mesmo com saldo negativo. Não fica gravado no save.");
            Enabled.SettingChanged += (s, e) => Apply();
        }

        public static void Tick()
        {
            if (Time.unscaledTime < _nextCheck)
            {
                return;
            }
            _nextCheck = Time.unscaledTime + 0.5f;
            Apply();
        }

        private static HospitalConfiguration Configuration()
        {
            Hospital hospital = Hospital.Instance;
            return hospital != null && hospital.m_state != null ? hospital.m_state.m_hospitalConfiguration : null;
        }

        public static void Apply()
        {
            HospitalConfiguration configuration = Configuration();
            if (configuration == null)
            {
                return;
            }
            if (!ReferenceEquals(_state, Hospital.Instance.m_state))
            {
                // Save carregado ou jogo novo: o valor de agora é o original deste hospital.
                _state = Hospital.Instance.m_state;
                _original = configuration.m_freeBuilding;
            }
            configuration.m_freeBuilding = Enabled.Value || _original;
        }

        [HarmonyPatch(typeof(InGameMenuController), nameof(InGameMenuController.Save))]
        private static class SavePatch
        {
            private static void Prefix()
            {
                HospitalConfiguration configuration = Configuration();
                if (configuration != null && ReferenceEquals(_state, Hospital.Instance.m_state))
                {
                    configuration.m_freeBuilding = _original;
                }
            }

            private static Exception Finalizer(Exception __exception)
            {
                Apply();
                return __exception;
            }
        }
    }

    /// <summary>
    /// Diagnóstico: revelar a doença real do paciente selecionado e resultado de exame instantâneo.
    /// Instantâneo = o teste do laboratório termina na hora (LabProcedure em BeingTested) e as
    /// ações dos exames de imagem/laboratório levam um décimo do tempo (GetActionTime).
    /// </summary>
    internal static class DiagnosisCheats
    {
        public static ConfigEntry<bool> InstantResults;

        public static void Bind(ConfigFile config)
        {
            InstantResults = config.Bind("Diagnostico", "ResultadoInstantaneo", false,
                "Exames de laboratório e de imagem (raio-X, tomografia, ressonância...) terminam quase na hora.");
        }

        /// <summary>Nome da doença real e do departamento dela, ou null se não for paciente.</summary>
        public static string RealDiagnosis(Entity e, out string department, out bool known)
        {
            department = null;
            known = false;
            BehaviorPatient patient = e != null ? e.GetComponent<BehaviorPatient>() : null;
            MedicalCondition condition = patient != null ? patient.m_state.m_medicalCondition : null;
            if (condition == null || condition.m_gameDBMedicalCondition == null)
            {
                return null;
            }
            GameDBMedicalCondition real = condition.m_gameDBMedicalCondition.Entry;
            known = condition.m_diagnosedMedicalCondition != null && condition.m_diagnosedMedicalCondition.Entry == real;
            if (real.DepartmentRef != null && real.DepartmentRef.Entry != null)
            {
                department = StringTable.GetInstance().GetLocalizedText(real.DepartmentRef.Entry);
            }
            return StringTable.GetInstance().GetLocalizedText(real.DatabaseID.ToString());
        }

        [HarmonyPatch(typeof(LabProcedure), nameof(LabProcedure.Update))]
        private static class LabProcedureUpdatePatch
        {
            private static void Prefix(LabProcedure __instance)
            {
                if (InstantResults.Value && __instance.m_state.m_labProcedureState == LabProcedureState.BeingTested)
                {
                    __instance.m_state.m_durationHours = 0f;
                }
            }
        }

        [HarmonyPatch(typeof(ProcedureScript), nameof(ProcedureScript.GetActionTime))]
        private static class GetActionTimePatch
        {
            private static void Postfix(ProcedureScript __instance, ref float __result)
            {
                if (InstantResults.Value && IsImagingOrLab(__instance))
                {
                    __result *= 0.1f;
                }
            }

            private static bool IsImagingOrLab(ProcedureScript script)
            {
                return script is ProcedureScriptExaminationRadiology || script is ProcedureScriptExaminationXray ||
                       script is ProcedureScriptExaminationSpecialEquipment || script is ProcedureScriptExaminationStatLab ||
                       script is ProcedureScriptStatLabSample || script is ProcedureScriptStatLabResult;
            }
        }
    }
}
