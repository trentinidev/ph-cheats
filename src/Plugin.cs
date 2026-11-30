using System;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using TrentiniCheats.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TrentiniCheats
{
    [BepInPlugin(Guid, Name, BuildInfo.Version)]
    public class Plugin : BaseUnityPlugin
    {
        // O GUID também dá nome ao arquivo de configuração: BepInEx\config\trentinidev.cheats.cfg
        public const string Guid = "trentinidev.cheats";
        public const string Name = "Trentini Cheats";

        internal static ManualLogSource Log;
        internal static string PluginDir;

        internal static ConfigEntry<KeyboardShortcut> ToggleKey;
        internal static ConfigEntry<string> Language;
        internal static ConfigEntry<bool> DumpUi;

        private MainPanelController _buttonOwner;
        private bool _buttonFailed;

        private void Awake()
        {
            Log = Logger;
            PluginDir = Path.GetDirectoryName(Info.Location);

            ToggleKey = Config.Bind("Interface", "Atalho", new KeyboardShortcut(KeyCode.F9),
                "Tecla que abre e fecha a janela de cheats. (F8 não: no jogo é o Modo Médico.)");
            Language = Config.Bind("Interface", "Idioma", "auto",
                new ConfigDescription("auto = segue o idioma do jogo (ptbr ou en).",
                    new AcceptableValueList<string>("auto", "ptbr", "en")));
            DumpUi = Config.Bind("Depuracao", "DespejarInterface", false,
                "Grava a hierarquia da barra inferior e da janela em BepInEx\\TrentiniCheats_ui.txt (diagnóstico).");

            Cheats.PaymentMultiplier.Bind(Config);
            Cheats.PatientSpawner.Bind(Config);
            Cheats.ArrivalControl.Bind(Config);
            Cheats.Patience.Bind(Config);
            Cheats.NoDeaths.Bind(Config);
            Cheats.Unstuck.Bind(Config);
            Cheats.StaffCheats.Bind(Config);
            Cheats.BuildingCheats.Bind(Config);
            Cheats.DiagnosisCheats.Bind(Config);
            Cheats.NeedsCheats.Bind(Config);
            Cheats.TimeCheats.Bind(Config);
            Cheats.ReputationCheats.Bind(Config);
            Cheats.EconomyCosts.Bind(Config);
            Cheats.DlcCheats.Bind(Config);
            Cheats.DebugCheats.Bind(Config);

            new Harmony(Guid).PatchAll(typeof(Plugin).Assembly);
            Log.LogInfo($"{Name} {BuildInfo.Version} carregado.");
        }

        private void Update()
        {
            EnsureButton();
            TextInputGuard.Tick();
            Cheats.PaymentMultiplier.Tick();
            Cheats.Patience.Tick();
            Cheats.PatientSpawner.Tick();
            Cheats.BuildingCheats.Tick();
            Cheats.NeedsCheats.Tick();
            Cheats.TimeCheats.Tick();
            Cheats.DebugCheats.Tick();
            if (!ToggleKey.Value.IsDown() || MainPanelController.sm_instance == null || IsTyping())
            {
                return;
            }
            try
            {
                CheatsWindow.Toggle();
            }
            catch (Exception e)
            {
                Log.LogError("Falha ao abrir a janela pelo atalho: " + e);
            }
        }

        /// <summary>
        /// Cria o botão CHEATS uma vez por partida, assim que a barra inferior e os ícones do jogo
        /// estiverem prontos. Sem patch: só observa MainPanelController.sm_instance.
        /// </summary>
        private void EnsureButton()
        {
            MainPanelController main = MainPanelController.sm_instance;
            if (main == null || (_buttonOwner == main && (CheatsButton.Exists || _buttonFailed)))
            {
                return;
            }
            try
            {
                CheatsButton.TryCreate();
                if (CheatsButton.Exists)
                {
                    _buttonOwner = main;
                    _buttonFailed = false;
                }
            }
            catch (Exception e)
            {
                _buttonOwner = main;
                _buttonFailed = true;
                Log.LogError("Falha ao criar o botão CHEATS (o atalho continua funcionando): " + e);
            }
        }

        // Não reage ao atalho enquanto o jogador digita num campo de texto.
        private static bool IsTyping()
        {
            GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            InputField field = selected != null ? selected.GetComponent<InputField>() : null;
            return field != null && field.isFocused;
        }
    }
}
