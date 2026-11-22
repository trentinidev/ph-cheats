using System;
using System.Globalization;
using Lopital;

namespace TrentiniCheats.Cheats
{
    /// <summary>
    /// Dinheiro do hospital: Hospital.Instance.m_state.m_budget.m_currentBalance.
    /// Mexe direto no saldo (sem Hospital.Pay) para não contar como receita de eventos nas
    /// estatísticas nem desbloquear a conquista "Banqueiro".
    /// </summary>
    internal static class Money
    {
        public static bool Available => Hospital.Instance != null && Hospital.Instance.m_state != null && Hospital.Instance.m_state.m_budget != null;

        public static int Balance => Available ? Hospital.Instance.m_state.m_budget.m_currentBalance : 0;

        public static void Add(long amount)
        {
            if (!Available)
            {
                return;
            }
            Set(Balance + amount);
            Plugin.Log.LogInfo("Dinheiro: " + (amount >= 0 ? "+" : "") + amount + " (saldo " + Balance + ")");
        }

        public static void Set(long value)
        {
            if (!Available)
            {
                return;
            }
            // O saldo é int no jogo: limita para não estourar.
            Hospital.Instance.m_state.m_budget.m_currentBalance = (int)Math.Max(int.MinValue, Math.Min(int.MaxValue, value));
        }

        /// <summary>Aceita "10000", "10.000", "10 000", "$-5.000"; rejeita o resto.</summary>
        public static bool TryParse(string text, out long value)
        {
            value = 0;
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }
            string clean = text.Replace("$", "").Replace(".", "").Replace(",", "").Replace(" ", "").Trim();
            return long.TryParse(clean, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value);
        }

        public static string Format(long value)
        {
            return "$" + value.ToString("#,0", Strings.Culture);
        }
    }
}
