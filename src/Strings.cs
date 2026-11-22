using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace TrentiniCheats
{
    /// <summary>
    /// Textos da interface, lidos de lang\&lt;idioma&gt;.txt ao lado da DLL (formato CHAVE=Texto).
    /// O inglês serve de reserva para chaves que faltarem no idioma escolhido.
    /// </summary>
    internal static class Strings
    {
        private static Dictionary<string, string> _current;
        private static Dictionary<string, string> _fallback;
        private static string _loadedLanguage;

        public static string Get(string key)
        {
            EnsureLoaded();
            string value;
            if (_current.TryGetValue(key, out value) || _fallback.TryGetValue(key, out value))
            {
                return value;
            }
            return key;
        }

        private static System.Globalization.CultureInfo _culture;
        private static string _cultureLanguage;

        /// <summary>Formatação de números do idioma ativo: pt-BR usa 1.000.000 e 6,0.</summary>
        public static System.Globalization.CultureInfo Culture
        {
            get
            {
                string language = ResolveLanguage();
                if (_culture == null || _cultureLanguage != language)
                {
                    try
                    {
                        _culture = new System.Globalization.CultureInfo(language == "ptbr" ? "pt-BR" : "en-US");
                    }
                    catch (ArgumentException)
                    {
                        _culture = System.Globalization.CultureInfo.InvariantCulture;
                    }
                    _cultureLanguage = language;
                }
                return _culture;
            }
        }

        public static string Format(string key, params object[] args)
        {
            return string.Format(Get(key), args);
        }

        private static void EnsureLoaded()
        {
            string language = ResolveLanguage();
            if (_current != null && language == _loadedLanguage)
            {
                return;
            }
            _fallback = Load("en");
            _current = language == "en" ? _fallback : Load(language);
            _loadedLanguage = language;
        }

        private static string ResolveLanguage()
        {
            string configured = Plugin.Language != null ? Plugin.Language.Value : "auto";
            if (configured != "auto")
            {
                return configured;
            }
            StringTable table = StringTable.GetInstance();
            string game = table != null ? table.GetCurrentLanguage() : null;
            return game == "ptbr" ? "ptbr" : "en";
        }

        private static Dictionary<string, string> Load(string language)
        {
            var result = new Dictionary<string, string>();
            string path = Path.Combine(Path.Combine(Plugin.PluginDir, "lang"), language + ".txt");
            if (!File.Exists(path))
            {
                Plugin.Log.LogWarning("Arquivo de textos não encontrado: " + path);
                return result;
            }
            foreach (string raw in File.ReadAllLines(path, Encoding.UTF8))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal))
                {
                    continue;
                }
                int eq = line.IndexOf('=');
                if (eq <= 0)
                {
                    continue;
                }
                result[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim().Replace("\\n", "\n");
            }
            return result;
        }
    }
}
