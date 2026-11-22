using BepInEx.Configuration;
using HarmonyLib;
using Lopital;
using UnityEngine;

namespace TrentiniCheats.Cheats
{
    /// <summary>
    /// Controle de chegada:
    ///  - Fluxo (0–300%): multiplica a contagem diária de cada convênio
    ///    (InsuranceCompany.CalculatePatientCounts). Vale a partir da próxima vez que o jogo
    ///    monta a agenda do dia, normalmente no começo do dia seguinte.
    ///  - Pausar: na hora de um paciente agendado aparecer (UpdateStateSpawned), segura ele.
    ///    Vale na hora. Os pacientes do "Gerar pacientes" passam mesmo assim.
    /// </summary>
    internal static class ArrivalControl
    {
        public static ConfigEntry<int> FlowPercent;
        public static ConfigEntry<bool> Paused;

        public static void Bind(ConfigFile config)
        {
            FlowPercent = config.Bind("Pacientes", "FluxoDeChegadaPercent", 100,
                new ConfigDescription("Percentual do fluxo normal de pacientes (100 = normal). Vale a partir do dia seguinte.",
                    new AcceptableValueRange<int>(0, 300)));
            Paused = config.Bind("Pacientes", "PausarChegadas", false,
                "Segura todos os pacientes agendados pelo jogo (vale na hora). Os gerados pelo mod continuam chegando.");
        }

        [HarmonyPatch(typeof(InsuranceCompany), nameof(InsuranceCompany.CalculatePatientCounts))]
        private static class CalculatePatientCountsPatch
        {
            private static void Postfix(InsuranceCompany __instance)
            {
                int percent = FlowPercent.Value;
                if (percent == 100)
                {
                    return;
                }
                __instance.m_patientsSpawnedToday = Mathf.RoundToInt(__instance.m_patientsSpawnedToday * percent / 100f);
                __instance.m_immobileSpawnedToday = Mathf.RoundToInt(__instance.m_immobileSpawnedToday * percent / 100f);
            }
        }

        [HarmonyPatch(typeof(BehaviorPatient), "UpdateStateSpawned")]
        private static class UpdateStateSpawnedPatch
        {
            private static bool Prefix(BehaviorPatient __instance)
            {
                if (!Paused.Value || PatientSpawner.Ours.Contains(__instance))
                {
                    return true;
                }
                __instance.m_state.m_hidden = true; // igual ao começo do método original
                return false;
            }
        }
    }

    /// <summary>
    /// Sem mortes. O jogo não tem "vida": o paciente morre quando entra em colapso e falha o
    /// sorteio de sobrevivência; aí o script do colapso chama BehaviorPatient.TriggerDeath()
    /// (o Smarter Diagnosis também chama esse método). O Prefix dá uma nova chance com a
    /// "chance mínima de sobreviver"; se passar, o paciente segue como sobrevivente.
    /// </summary>
    internal static class NoDeaths
    {
        public static ConfigEntry<bool> Enabled;
        public static ConfigEntry<int> MinSurvivalPercent;

        public static void Bind(ConfigFile config)
        {
            Enabled = config.Bind("Pacientes", "SemMortes", false,
                "Liga a chance mínima de sobreviver a um colapso.");
            MinSurvivalPercent = config.Bind("Pacientes", "ChanceMinimaSobreviver", 100,
                new ConfigDescription("Chance mínima (%) de um paciente sobreviver a um colapso. 100 = ninguém morre.",
                    new AcceptableValueRange<int>(0, 100)));
        }

        [HarmonyPatch(typeof(BehaviorPatient), nameof(BehaviorPatient.TriggerDeath))]
        private static class TriggerDeathPatch
        {
            private static bool Prefix(BehaviorPatient __instance)
            {
                if (!Enabled.Value || Random.Range(0, 100) >= MinSurvivalPercent.Value)
                {
                    return true; // morre como no jogo normal
                }
                __instance.m_state.m_willSurviveCollapse = true;
                Plugin.Log.LogInfo("Sem mortes: paciente salvo de um colapso.");
                return false;
            }
        }
    }
}
