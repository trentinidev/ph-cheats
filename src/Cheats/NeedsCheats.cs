using System.Collections.Generic;
using System.Reflection;
using BepInEx.Configuration;
using GLib;
using HarmonyLib;
using Lopital;
using UnityEngine;

namespace TrentiniCheats.Cheats
{
    /// <summary>
    /// Necessidades: congelar fome, bexiga e cansaço (valor 0 = satisfeito; o jogo considera
    /// crítico a partir de 80) e multiplicar a velocidade de caminhada.
    /// Congelar zera o valor a cada segundo em vez de interceptar o CheckNeeds, que o Patient
    /// Life, o Shift Handover e o Smarter Diagnosis já alteram.
    /// </summary>
    internal static class NeedsCheats
    {
        private static readonly HashSet<string> FrozenNeeds = new HashSet<string>
        {
            "NEED_HUNGER", "NEED_HUNGER_PATIENT", "NEED_HUNGER_STAFF", "NEED_BLADDER", "NEED_REST",
        };

        public const float MinSpeed = 0.5f;
        public const float MaxSpeed = 5f;

        public static ConfigEntry<bool> FreezeStaff;
        public static ConfigEntry<bool> FreezePatients;
        public static ConfigEntry<float> WalkSpeed;
        public static ConfigEntry<bool> SpeedStaff;
        public static ConfigEntry<bool> SpeedPatients;

        private static float _nextFreeze;

        public static void Bind(ConfigFile config)
        {
            FreezeStaff = config.Bind("Necessidades", "CongelarEquipe", false, "Equipe sem fome, bexiga nem cansaço.");
            FreezePatients = config.Bind("Necessidades", "CongelarPacientes", false, "Pacientes sem fome, bexiga nem cansaço.");
            WalkSpeed = config.Bind("Necessidades", "VelocidadeCaminhada", 1f,
                new ConfigDescription("Multiplicador da velocidade de caminhada (1 = normal).", new AcceptableValueRange<float>(MinSpeed, MaxSpeed)));
            SpeedStaff = config.Bind("Necessidades", "VelocidadeNaEquipe", true, "Aplicar a velocidade à equipe.");
            SpeedPatients = config.Bind("Necessidades", "VelocidadeNosPacientes", true, "Aplicar a velocidade aos pacientes.");
        }

        public static void Tick()
        {
            if ((!FreezeStaff.Value && !FreezePatients.Value) || Time.unscaledTime < _nextFreeze || Hospital.Instance == null || Hospital.Instance.m_floors == null)
            {
                return;
            }
            _nextFreeze = Time.unscaledTime + 1f;
            foreach (Floor floor in Hospital.Instance.m_floors)
            {
                foreach (Entity character in floor.GetCharacters())
                {
                    bool staff = character.GetComponent<EmployeeComponent>() != null;
                    bool patient = character.GetComponent<BehaviorPatient>() != null;
                    if ((staff && FreezeStaff.Value) || (patient && FreezePatients.Value))
                    {
                        Satisfy(character);
                    }
                }
            }
        }

        private static void Satisfy(Entity character)
        {
            MoodComponent mood = character.GetComponent<MoodComponent>();
            if (mood == null || mood.m_state == null || mood.m_state.m_needs == null)
            {
                return;
            }
            foreach (Need need in mood.m_state.m_needs)
            {
                if (need.m_gameDBNeed != null && need.m_gameDBNeed.Entry != null && FrozenNeeds.Contains(need.m_gameDBNeed.Entry.DatabaseID.ToString()))
                {
                    need.m_currentValue = 0f;
                }
            }
        }

        /// <summary>
        /// Velocidade: Postfix em Behavior.GetSpeedModifier e nas versões de zelador, enfermeiro,
        /// paramédico e paciente (que sobrescrevem o método). O WalkComponent copia esse valor
        /// no começo de cada trecho de caminhada; correr (emergência) não é afetado.
        /// </summary>
        [HarmonyPatch]
        private static class SpeedPatch
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                foreach (System.Type type in new[] { typeof(Behavior), typeof(BehaviorJanitor), typeof(BehaviorNurse), typeof(BehaviorParamedic), typeof(BehaviorPatient) })
                {
                    MethodInfo method = AccessTools.DeclaredMethod(type, nameof(Behavior.GetSpeedModifier));
                    if (method != null)
                    {
                        yield return method;
                    }
                }
            }

            private static void Postfix(Behavior __instance, ref float __result)
            {
                float multiplier = WalkSpeed.Value;
                if (Mathf.Approximately(multiplier, 1f))
                {
                    return;
                }
                bool patient = __instance is BehaviorPatient;
                if ((patient && SpeedPatients.Value) || (!patient && SpeedStaff.Value))
                {
                    __result *= Mathf.Clamp(multiplier, MinSpeed, MaxSpeed);
                }
            }
        }
    }
}
