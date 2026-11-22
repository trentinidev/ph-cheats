using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using BepInEx.Configuration;
using UnityEngine;

namespace TrentiniCheats.Cheats
{
    /// <summary>
    /// Controla TWEAKABLE_PATIENT_PAYMENTS_PERCENT (100 = vanilla, 600 = 6x).
    /// O jogo lê o valor do banco a cada pagamento (BehaviorPatient.GetInsurancePayment), então
    /// basta manter o valor do banco igual ao desejado. A cada meio segundo o mod confere e
    /// reescreve se algo (XML de outro mod, recarga do banco, carregar save) tiver mudado.
    /// Desligado, devolve o valor que os XML definiram.
    /// </summary>
    internal static class PaymentMultiplier
    {
        public const string TweakableId = "TWEAKABLE_PATIENT_PAYMENTS_PERCENT";
        public const float Min = 0.1f;
        public const float Max = 100f;

        public static ConfigEntry<bool> Enabled;
        public static ConfigEntry<float> Multiplier;

        private static readonly MethodInfo ValueSetter =
            typeof(GameDBTweakableInt).GetProperty("Value").GetSetMethod(nonPublic: true);

        private static GameDBTweakableInt _entry;
        private static int _xmlValue;
        private static int? _written;
        private static float _nextCheck;
        private static int? _vanilla;

        public static void Bind(ConfigFile config)
        {
            Enabled = config.Bind("Economia", "MultiplicadorPagamentoAtivo", false,
                "Liga o multiplicador de pagamento dos pacientes do mod (prevalece sobre o valor dos XML, como o do mod 3x Money).");
            Multiplier = config.Bind("Economia", "MultiplicadorPagamento", 1f,
                new ConfigDescription("Multiplicador do pagamento dos pacientes (1 = vanilla, 6 = 6x). Vira o percentual de " + TweakableId + ".",
                    new AcceptableValueRange<float>(Min, Max)));
            Enabled.SettingChanged += (s, e) => Apply();
            Multiplier.SettingChanged += (s, e) => Apply();
        }

        /// <summary>Percentual que o mod quer em vigor.</summary>
        public static int DesiredPercent => Mathf.RoundToInt(Mathf.Clamp(Multiplier.Value, Min, Max) * 100f);

        /// <summary>Valor que está valendo agora no banco do jogo, ou null antes do banco carregar.</summary>
        public static int? CurrentPercent
        {
            get
            {
                GameDBTweakableInt entry = Find();
                return entry != null ? entry.Value : (int?)null;
            }
        }

        /// <summary>Valor que os XML (jogo + mods) definiram, antes do mod mexer.</summary>
        public static int? XmlPercent => Find() != null ? _xmlValue : (int?)null;

        /// <summary>Valor do Tweakables.xml original do jogo, sem mods.</summary>
        public static int VanillaPercent
        {
            get
            {
                if (!_vanilla.HasValue)
                {
                    _vanilla = ReadVanilla();
                }
                return _vanilla.Value;
            }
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

        public static void Apply()
        {
            GameDBTweakableInt entry = Find();
            if (entry == null)
            {
                return;
            }
            if (entry != _entry)
            {
                // Banco (re)carregado: o valor atual é o que os XML definiram.
                _entry = entry;
                _xmlValue = entry.Value;
                _written = null;
            }
            else if (entry.Value != (_written ?? _xmlValue))
            {
                // O banco não tem o último valor que deixamos lá: outro código mudou, e esse
                // passa a ser o "valor dos XML" (ex.: banco relido ao trocar mods).
                _xmlValue = entry.Value;
            }

            int desired = Enabled.Value ? DesiredPercent : _xmlValue;
            if (entry.Value != desired)
            {
                ValueSetter.Invoke(entry, new object[] { desired });
                Plugin.Log.LogInfo(TweakableId + " = " + desired + (Enabled.Value ? " (cheat)" : " (valor dos XML restaurado)"));
            }
            _written = Enabled.Value ? desired : (int?)null;
        }

        private static GameDBTweakableInt Find()
        {
            Database db = Database.Instance;
            return db != null && db.Loaded ? db.GetEntry<GameDBTweakableInt>(TweakableId) : null;
        }

        private static int ReadVanilla()
        {
            try
            {
                string path = Path.Combine(Path.Combine(Application.streamingAssetsPath, "Database"), "Tweakables.xml");
                Match match = Regex.Match(File.ReadAllText(path),
                    "ID=\"" + TweakableId + "\"[^>]*>\\s*<Value>\\s*(-?\\d+)\\s*</Value>");
                if (match.Success)
                {
                    return int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Não consegui ler o valor vanilla do Tweakables.xml: " + e.Message);
            }
            return 100;
        }

        /// <summary>Aceita "6", "6,0", "6.5", "6x", "6,0x".</summary>
        public static bool TryParse(string text, out float value)
        {
            value = 0f;
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }
            string clean = text.Trim().TrimEnd('x', 'X', '×').Trim().Replace(',', '.');
            return float.TryParse(clean, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && value >= Min && value <= Max;
        }

        public static string FormatMultiplier(float value)
        {
            return value.ToString("0.0#", Strings.Culture) + "x";
        }

        public static string FormatPercent(int percent)
        {
            return percent + "% (" + FormatMultiplier(percent / 100f) + ")";
        }
    }
}
