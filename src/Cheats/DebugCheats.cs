using BepInEx.Configuration;
using GLib;
using Lopital;
using UnityEngine;

namespace TrentiniCheats.Cheats
{
    /// <summary>
    /// Aba Depuração (v1.1, Etapa 4). Tudo usa ferramentas que o próprio jogo já tem:
    /// - painel de desenvolvedor: DebugControllerEngine.m_debugToolsEnabled (estático; o jogo liga
    ///   com o argumento -debugtools) mostra o botão no menu de pausa; o painel é m_debugPanel;
    /// - sobreposições: flags de SettingsManager.Instance.m_debugSettings, lidas pelos renderers;
    /// - validar: Hospital.DEBUG_ValidateAll (o que o jogo roda nas builds de desenvolvedor);
    /// - colapso: BehaviorPatient.DEBUG_Collapse com os mesmos sintoma/procedimento dos botões do painel;
    /// - contadores: InsuranceManager.DEBUG_*DiagnosesToday (preenchidos no início do dia).
    /// </summary>
    internal static class DebugCheats
    {
        public static ConfigEntry<bool> DevTools;

        public static void Bind(ConfigFile config)
        {
            DevTools = config.Bind("Depuracao", "FerramentasDoJogo", false,
                "Mostra o botão das ferramentas de desenvolvedor do jogo no menu de pausa (o mesmo do argumento -debugtools).");
            DevTools.SettingChanged += (s, e) => Apply();
        }

        public static void Tick() => Apply();

        private static void Apply()
        {
            if (DevTools.Value && !DebugControllerEngine.m_debugToolsEnabled)
            {
                DebugControllerEngine.m_debugToolsEnabled = true;
                Plugin.Log.LogInfo("Ferramentas de desenvolvedor do jogo ligadas.");
            }
            else if (!DevTools.Value && _turnedOnByMod && DebugControllerEngine.m_debugToolsEnabled)
            {
                DebugControllerEngine.m_debugToolsEnabled = false;
                Plugin.Log.LogInfo("Ferramentas de desenvolvedor do jogo desligadas.");
            }
            _turnedOnByMod = DevTools.Value;
        }

        // Só desliga o que o mod ligou (quem abriu o jogo com -debugtools continua com elas).
        private static bool _turnedOnByMod;

        // ------------------------------------------------------------ painel de desenvolvedor

        public static string OpenDevPanel()
        {
            DebugControllerEngine engine = Object.FindObjectOfType<DebugControllerEngine>();
            GameObject panel = engine != null ? engine.m_debugPanel : null;
            if (panel == null)
            {
                return Strings.Get("DBG_NO_PANEL");
            }
            panel.SetActive(true);
            panel.transform.SetAsLastSibling();
            Plugin.Log.LogInfo("Painel de desenvolvedor do jogo aberto.");
            return Strings.Get("DBG_PANEL_OPENED");
        }

        // ------------------------------------------------------------ sobreposições

        public enum Overlay { PathGridPatients, PathGridStaff, ReservedTiles, ObjectUsers }

        public static readonly Overlay[] Overlays = { Overlay.PathGridPatients, Overlay.PathGridStaff, Overlay.ReservedTiles, Overlay.ObjectUsers };

        private static GenericFlag<bool> Flag(Overlay overlay)
        {
            SettingsManager settings = SettingsManager.Instance;
            DebugSettings debug = settings != null ? settings.m_debugSettings : null;
            if (debug == null)
            {
                return null;
            }
            switch (overlay)
            {
                case Overlay.PathGridPatients: return debug.m_debugShowPathfindingGrid;
                case Overlay.PathGridStaff: return debug.m_debugShowPathfindingGridStaff;
                case Overlay.ReservedTiles: return debug.m_debugHighlightReservedTiles;
                default: return debug.m_debugObjectUsers;
            }
        }

        public static bool IsOn(Overlay overlay)
        {
            GenericFlag<bool> flag = Flag(overlay);
            return flag != null && flag.m_value;
        }

        public static void Set(Overlay overlay, bool on)
        {
            GenericFlag<bool> flag = Flag(overlay);
            if (flag == null)
            {
                return;
            }
            flag.m_value = on;
            Plugin.Log.LogInfo("Sobreposição " + overlay + ": " + (on ? "ligada" : "desligada"));
        }

        // ------------------------------------------------------------ manutenção

        public static string ValidateHospital()
        {
            if (Hospital.Instance == null)
            {
                return Strings.Get("DBG_NO_HOSPITAL");
            }
            Hospital.Instance.DEBUG_ValidateAll();
            Plugin.Log.LogInfo("Hospital validado (DEBUG_ValidateAll).");
            return Strings.Get("DBG_VALIDATED");
        }

        // ------------------------------------------------------------ testes

        public enum CollapseLevel { Low, Medium, High }

        public static string Collapse(CollapseLevel level)
        {
            Entity selected = Unstuck.SelectedCharacter();
            BehaviorPatient patient = selected != null ? selected.GetComponent<BehaviorPatient>() : null;
            if (patient == null)
            {
                return Strings.Get("DBG_SELECT_PATIENT");
            }
            string symptom = level == CollapseLevel.Low ? "SYM_EXHAUSTION" : level == CollapseLevel.Medium ? "SYM_HYPOVOLEMIC_SHOCK" : "SYM_HEART_FAILURE";
            string procedure = level == CollapseLevel.Low ? "CONTROL_PROCEDURE_COLLAPSE_LOW" : level == CollapseLevel.Medium ? "CONTROL_PROCEDURE_COLLAPSE_MEDIUM" : "CONTROL_PROCEDURE_COLLAPSE_HIGH";
            GameDBSymptom sym = Database.Instance.GetEntry<GameDBSymptom>(symptom);
            GameDBProcedure proc = Database.Instance.GetEntry<GameDBProcedure>(procedure);
            if (sym == null || proc == null)
            {
                return Strings.Get("DBG_COLLAPSE_MISSING");
            }
            patient.DEBUG_Collapse(sym, proc);
            Plugin.Log.LogInfo("Colapso forçado (" + level + "): " + Unstuck.DisplayName(selected));
            return Strings.Format("DBG_COLLAPSED", Unstuck.DisplayName(selected));
        }

        public static string SendToDoctor()
        {
            Entity selected = Unstuck.SelectedCharacter();
            BehaviorPatient patient = selected != null ? selected.GetComponent<BehaviorPatient>() : null;
            if (patient == null)
            {
                return Strings.Get("DBG_SELECT_PATIENT");
            }
            patient.DEBUG_ForceGoToDoctor();
            Plugin.Log.LogInfo("Mandado ao médico: " + Unstuck.DisplayName(selected));
            return Strings.Format("DBG_SENT_TO_DOCTOR", Unstuck.DisplayName(selected));
        }

        // ------------------------------------------------------------ contadores

        public sealed class Counters
        {
            public int Characters;
            public int Patients;
            public int Mobile;
            public int Immobile;
            public int Helicopter;
        }

        public static Counters Count()
        {
            if (Hospital.Instance == null || Hospital.Instance.m_characters == null)
            {
                return null;
            }
            var counters = new Counters { Characters = Hospital.Instance.m_characters.Count };
            foreach (Entity character in Hospital.Instance.m_characters)
            {
                if (character != null && character.GetComponent<BehaviorPatient>() != null)
                {
                    counters.Patients++;
                }
            }
            InsuranceManager insurance = InsuranceManager.Instance;
            if (insurance != null)
            {
                counters.Mobile = insurance.DEBUG_mobileDiagnosesToday;
                counters.Immobile = insurance.DEBUG_immobileDiagnosesToday;
                counters.Helicopter = insurance.DEBUG_helicopterDiagnosesToday;
            }
            return counters;
        }
    }
}
