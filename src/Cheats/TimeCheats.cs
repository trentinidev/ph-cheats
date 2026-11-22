using System.Collections.Generic;
using BepInEx.Configuration;
using GLib;
using HarmonyLib;
using Lopital;
using UnityEngine;

namespace TrentiniCheats.Cheats
{
    /// <summary>
    /// Tempo: pular para uma hora, velocidades 20x/50x e pausa automática em eventos.
    /// Pular para hora não salta o relógio: acelera até lá, como o "pular a noite" do jogo
    /// (DayTime.SkipUntilMorning usa 25x no modo LOCKED). Assim turnos, chegadas e
    /// procedimentos agendados acontecem todos, na ordem.
    /// </summary>
    internal static class TimeCheats
    {
        public const int SkipSpeed = 25;

        public static ConfigEntry<bool> PauseOnCollapse;
        public static ConfigEntry<bool> PauseOnDeath;
        public static ConfigEntry<bool> PauseOnUntreated;

        private static double _skipTarget = -1;
        private static int _skipTargetHour;
        private static int _speedBeforeSkip = 1;

        /// <summary>Quando a "Forçar alta" do mod manda alguém embora, não é "saiu sem tratamento".</summary>
        public static bool SuppressUntreated;

        public static void Bind(ConfigFile config)
        {
            PauseOnCollapse = config.Bind("Hospital", "PausarNoColapso", false, "Pausa o jogo quando um paciente entra em colapso.");
            PauseOnDeath = config.Bind("Hospital", "PausarNaMorte", false, "Pausa o jogo quando um paciente morre.");
            PauseOnUntreated = config.Bind("Hospital", "PausarSemTratamento", false, "Pausa o jogo quando um paciente vai embora sem tratamento.");
        }

        private static bool Ready => DayTime.Instance != null && GameTimeController.Instance != null && Hospital.Instance != null;

        private static double Now => DayTime.Instance.GetDay() * 24.0 + DayTime.Instance.GetDayTimeHours();

        // ------------------------------------------------------------ pular para hora

        public static bool Skipping => _skipTarget >= 0;
        public static int SkipTargetHour => _skipTargetHour;

        /// <summary>Acelera até a próxima vez que o relógio marcar essa hora (hoje ou amanhã). Só avança.</summary>
        public static void SkipTo(float hour)
        {
            if (!Ready)
            {
                return;
            }
            hour = Mathf.Repeat(hour, 24f);
            double target = DayTime.Instance.GetDay() * 24.0 + hour;
            if (target <= Now + 0.01)
            {
                target += 24.0;
            }
            if (!Skipping)
            {
                int current = GameTimeController.Instance.TimeMultiplier;
                _speedBeforeSkip = current > 0 && current != SkipSpeed ? current : 1;
            }
            _skipTarget = target;
            _skipTargetHour = (int)hour;
            SetSpeed(SkipSpeed);
            Plugin.Log.LogInfo("Pular para " + FormatHour(hour) + ": acelerando a " + SkipSpeed + "x.");
        }

        public static void CancelSkip(bool restoreSpeed = true)
        {
            if (!Skipping)
            {
                return;
            }
            _skipTarget = -1;
            if (restoreSpeed && Ready)
            {
                SetSpeed(_speedBeforeSkip);
            }
        }

        public static void Tick()
        {
            if (!Skipping)
            {
                return;
            }
            if (!Ready)
            {
                _skipTarget = -1;
                return;
            }
            if (GameTimeController.Instance.TimeMultiplier != SkipSpeed)
            {
                // O jogador mexeu na velocidade (ou pausou): respeita e para de pular.
                _skipTarget = -1;
                Plugin.Log.LogInfo("Pular para hora cancelado: velocidade alterada.");
                return;
            }
            if (Now >= _skipTarget)
            {
                CancelSkip();
                Plugin.Log.LogInfo("Pular para hora: chegou às " + FormatHour(_skipTargetHour) + ".");
            }
        }

        public static string FormatHour(float hour)
        {
            int h = (int)hour;
            int m = Mathf.RoundToInt((hour - h) * 60f);
            if (m == 60) { h++; m = 0; }
            return (h % 24) + ":" + m.ToString("00");
        }

        // ------------------------------------------------------------ velocidade

        public static void SetSpeed(int multiplier)
        {
            if (!Ready)
            {
                return;
            }
            GameTimeController.Instance.TimeMultiplier = multiplier;
            if (SoundEngine.Instance != null)
            {
                SoundEngine.Instance.SetPaused(multiplier == 0);
            }
        }

        public static int CurrentSpeed => GameTimeController.Instance != null ? GameTimeController.Instance.TimeMultiplier : 0;

        // ------------------------------------------------------------ pausa automática

        public enum EventKind { Collapse, Death, Untreated }

        public sealed class PauseEvent
        {
            public EventKind Kind;
            public Entity Patient;
            public string Where;
            public float RealTime;
        }

        public static PauseEvent LastEvent;
        private static readonly HashSet<Entity> Reported = new HashSet<Entity>();

        private static void Raise(EventKind kind, Entity patient)
        {
            ConfigEntry<bool> option = kind == EventKind.Collapse ? PauseOnCollapse : kind == EventKind.Death ? PauseOnDeath : PauseOnUntreated;
            if (patient == null || !option.Value || !Ready)
            {
                return;
            }
            // Morte e saída disparam por mais de um caminho: uma pausa por paciente basta.
            if (kind != EventKind.Collapse && !Reported.Add(patient))
            {
                return;
            }
            // O mesmo colapso passa por mais de um SwitchState: ignora repetição em 30 s.
            if (kind == EventKind.Collapse && LastEvent != null && LastEvent.Kind == EventKind.Collapse &&
                LastEvent.Patient == patient && Time.unscaledTime - LastEvent.RealTime < 30f)
            {
                return;
            }
            CancelSkip(restoreSpeed: false);
            SetSpeed(0);
            LastEvent = new PauseEvent { Kind = kind, Patient = patient, Where = Where(patient), RealTime = Time.unscaledTime };
            Plugin.Log.LogInfo("Pausa automática (" + kind + "): " + Unstuck.DisplayName(patient) + " - " + LastEvent.Where);
            UI.CheatsWindow.Show("TAB_HOSPITAL");
        }

        /// <summary>"Sala, Departamento" onde o paciente está.</summary>
        public static string Where(Entity patient)
        {
            var parts = new List<string>();
            WalkComponent walk = patient.GetComponent<WalkComponent>();
            Room room = walk != null && MapScriptInterface.Instance != null ? MapScriptInterface.Instance.GetRoomAt(walk) : null;
            if (room != null)
            {
                parts.Add(StringTable.GetInstance().GetLocalizedText(room.m_roomPersistentData.m_roomType.Entry.DatabaseID.ToString()));
            }
            BehaviorPatient behavior = patient.GetComponent<BehaviorPatient>();
            Department department = behavior != null && behavior.m_state.m_department != null ? behavior.m_state.m_department.GetEntity() : null;
            if (department != null)
            {
                parts.Add(StringTable.GetInstance().GetLocalizedText(department.GetDepartmentType()));
            }
            if (walk != null && walk.Floor != null)
            {
                parts.Add(Strings.Format("HSP_FLOOR", walk.Floor.m_floorIndex));
            }
            return string.Join(", ", parts.ToArray());
        }

        public static void CenterOn(Entity patient)
        {
            WalkComponent walk = patient != null ? patient.GetComponent<WalkComponent>() : null;
            if (walk != null && walk.Floor != null && CameraController.sm_instance != null)
            {
                CameraController.sm_instance.ForceTo(walk.m_state.m_currentPosition, walk.Floor.m_floorIndex);
            }
        }

        [HarmonyPatch(typeof(BehaviorPatient), nameof(BehaviorPatient.SwitchState))]
        private static class CollapsePatch
        {
            private static void Postfix(BehaviorPatient __instance, PatientState state)
            {
                if (state == PatientState.Collapsing)
                {
                    Raise(EventKind.Collapse, __instance.m_entity);
                }
            }
        }

        [HarmonyPatch(typeof(HospitalizationComponent), nameof(HospitalizationComponent.SwitchState))]
        private static class CollapseInBedPatch
        {
            private static void Postfix(HospitalizationComponent __instance, HospitalizationState state)
            {
                if (state == HospitalizationState.Collapsing || state == HospitalizationState.CollapsingInBed)
                {
                    Raise(EventKind.Collapse, __instance.m_entity);
                }
            }
        }

        [HarmonyPatch(typeof(BehaviorPatient), nameof(BehaviorPatient.Die))]
        private static class DeathPatch
        {
            private static void Postfix(BehaviorPatient __instance) => Raise(EventKind.Death, __instance.m_entity);
        }

        [HarmonyPatch(typeof(HospitalizationComponent), nameof(HospitalizationComponent.Die))]
        private static class HospitalizedDeathPatch
        {
            private static void Postfix(HospitalizationComponent __instance) => Raise(EventKind.Death, __instance.m_entity);
        }

        [HarmonyPatch(typeof(BehaviorPatient), nameof(BehaviorPatient.Leave))]
        private static class LeavePatch
        {
            private static void Prefix(BehaviorPatient __instance, out bool __state)
            {
                PatientState s = __instance.m_state.m_patientState;
                __state = s != PatientState.Leaving && s != PatientState.Left;
            }

            private static void Postfix(BehaviorPatient __instance, bool __state)
            {
                BehaviorPatientStateData data = __instance.m_state;
                if (__state && !SuppressUntreated && !data.m_deathTriggered && !data.m_sentHome && !data.m_sentAway && !__instance.HasBeenTreated())
                {
                    Raise(EventKind.Untreated, __instance.m_entity);
                }
            }
        }
    }
}
