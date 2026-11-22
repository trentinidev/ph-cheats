using System.Globalization;
using System.Reflection;
using BepInEx.Configuration;
using UnityEngine;

namespace TrentiniCheats.Cheats
{
    /// <summary>
    /// Mantém um GameDBTweakableFloat no valor do mod enquanto o cheat está ligado, e devolve o
    /// valor dos XML quando desliga. Mesmo esquema do PaymentMultiplier: o jogo lê o tweakable
    /// a cada uso, então basta manter o banco com o valor certo.
    /// </summary>
    internal sealed class FloatTweakableOverride
    {
        private static readonly MethodInfo ValueSetter =
            typeof(GameDBTweakableFloat).GetProperty("Value").GetSetMethod(nonPublic: true);

        private readonly string _id;
        private readonly System.Func<bool> _enabled;
        private readonly System.Func<float> _desired;
        private GameDBTweakableFloat _entry;
        private float _xmlValue;
        private float? _written;

        public FloatTweakableOverride(string id, System.Func<bool> enabled, System.Func<float> desired)
        {
            _id = id;
            _enabled = enabled;
            _desired = desired;
        }

        public float? XmlValue => Find() != null ? _xmlValue : (float?)null;

        public float? CurrentValue
        {
            get
            {
                GameDBTweakableFloat entry = Find();
                return entry != null ? entry.Value : (float?)null;
            }
        }

        public void Apply()
        {
            GameDBTweakableFloat entry = Find();
            if (entry == null)
            {
                return;
            }
            if (entry != _entry)
            {
                _entry = entry;
                _xmlValue = entry.Value;
                _written = null;
            }
            else if (!Mathf.Approximately(entry.Value, _written ?? _xmlValue))
            {
                _xmlValue = entry.Value; // outro código mudou o valor: passa a ser o "valor dos XML"
            }
            bool on = _enabled();
            float desired = on ? _desired() : _xmlValue;
            if (!Mathf.Approximately(entry.Value, desired))
            {
                ValueSetter.Invoke(entry, new object[] { desired });
                Plugin.Log.LogInfo(_id + " = " + desired.ToString(CultureInfo.InvariantCulture) + (on ? " (cheat)" : " (valor dos XML restaurado)"));
            }
            _written = on ? desired : (float?)null;
        }

        private GameDBTweakableFloat Find()
        {
            Database db = Database.Instance;
            return db != null && db.Loaded ? db.GetEntry<GameDBTweakableFloat>(_id) : null;
        }
    }

    /// <summary>Paciência dos pacientes: os três tempos do Tweakables.xml, editáveis no jogo.</summary>
    internal static class Patience
    {
        public const float MinHours = 0.5f;
        public const float MaxHours = 240f;

        public static ConfigEntry<bool> Enabled;
        public static ConfigEntry<float> LeaveHours;
        public static ConfigEntry<float> WarningHours;
        public static ConfigEntry<float> MaxWaitHours;

        public static FloatTweakableOverride Leave;
        public static FloatTweakableOverride Warning;
        public static FloatTweakableOverride MaxWait;

        private static float _nextCheck;

        public static void Bind(ConfigFile config)
        {
            var range = new AcceptableValueRange<float>(MinHours, MaxHours);
            Enabled = config.Bind("Pacientes", "PacienciaAtiva", false,
                "Usa os tempos de paciência abaixo no lugar dos do jogo/mods.");
            LeaveHours = config.Bind("Pacientes", "TempoTotalAteIrEmboraHoras", 24f,
                new ConfigDescription("TWEAKABLE_PATIENT_LEAVE_TIME_HOURS: tempo total no hospital até o paciente ir embora.", range));
            WarningHours = config.Bind("Pacientes", "AvisoAntesDeIrEmboraHoras", 2f,
                new ConfigDescription("TWEAKABLE_PATIENT_LEAVE_WARNING_HOURS: aviso antes de ir embora.", range));
            MaxWaitHours = config.Bind("Pacientes", "EsperaMaximaHoras", 4f,
                new ConfigDescription("TWEAKABLE_PATIENT_MAX_WAIT_TIME_HOURS: espera contínua máxima por atendimento.", range));

            System.Func<bool> on = () => Enabled.Value;
            Leave = new FloatTweakableOverride("TWEAKABLE_PATIENT_LEAVE_TIME_HOURS", on, () => LeaveHours.Value);
            Warning = new FloatTweakableOverride("TWEAKABLE_PATIENT_LEAVE_WARNING_HOURS", on, () => WarningHours.Value);
            MaxWait = new FloatTweakableOverride("TWEAKABLE_PATIENT_MAX_WAIT_TIME_HOURS", on, () => MaxWaitHours.Value);

            System.EventHandler apply = (s, e) => ApplyAll();
            Enabled.SettingChanged += apply;
            LeaveHours.SettingChanged += apply;
            WarningHours.SettingChanged += apply;
            MaxWaitHours.SettingChanged += apply;
        }

        public static void Tick()
        {
            if (Time.unscaledTime < _nextCheck)
            {
                return;
            }
            _nextCheck = Time.unscaledTime + 0.5f;
            ApplyAll();
        }

        public static void ApplyAll()
        {
            Leave.Apply();
            Warning.Apply();
            MaxWait.Apply();
        }

        /// <summary>Aceita "24", "1,5", "2.5", "4h".</summary>
        public static bool TryParseHours(string text, out float hours)
        {
            hours = 0f;
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }
            string clean = text.Trim().TrimEnd('h', 'H').Trim().Replace(',', '.');
            return float.TryParse(clean, NumberStyles.Float, CultureInfo.InvariantCulture, out hours) && hours >= MinHours && hours <= MaxHours;
        }

        public static string FormatHours(float hours)
        {
            return hours.ToString("0.##", Strings.Culture) + "h";
        }
    }
}
