using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using HarmonyLib;
using Lopital;
using UnityEngine;

namespace TrentiniCheats.Cheats
{
    /// <summary>
    /// Custos e empréstimos (v1.1). Todas as cobranças do jogo passam por Hospital.Spend(valor,
    /// categoria); um único Prefix aqui cuida de tudo que mexe nelas, para os cheats não brigarem:
    /// agência grátis, construção grátis, juros zero e multiplicador por categoria.
    /// Salários são a categoria WAGES: o "multiplicador de salários" é o mesmo multiplicador.
    /// </summary>
    internal static class EconomyCosts
    {
        public const float MaxMultiplier = 5f;

        public static readonly ExpenseCategory[] Categories = (ExpenseCategory[])Enum.GetValues(typeof(ExpenseCategory));
        public static readonly Dictionary<ExpenseCategory, ConfigEntry<float>> Multipliers = new Dictionary<ExpenseCategory, ConfigEntry<float>>();
        public static ConfigEntry<bool> ZeroInterest;

        public static void Bind(ConfigFile config)
        {
            foreach (ExpenseCategory category in Categories)
            {
                Multipliers[category] = config.Bind("Economia", "MultiplicadorCusto_" + category, 1f,
                    new ConfigDescription("Multiplica as cobranças da categoria " + category + " (1 = normal, 0 = grátis).",
                        new AcceptableValueRange<float>(0f, MaxMultiplier)));
            }
            ZeroInterest = config.Bind("Economia", "JurosZero", false, "Os empréstimos não cobram juros diários.");
        }

        // ------------------------------------------------------------ empréstimos

        public static int Loan => Hospital.Instance != null && Hospital.Instance.m_state != null ? Hospital.Instance.m_state.m_budget.m_loan : 0;

        /// <summary>Quita com o saldo (pode deixar o saldo negativo, como pediria o banco).</summary>
        public static string PayOffLoan()
        {
            int loan = Loan;
            if (loan <= 0)
            {
                return Strings.Get("ECO_NO_LOAN");
            }
            Budget budget = Hospital.Instance.m_state.m_budget;
            budget.m_currentBalance -= loan;
            budget.m_loan = 0;
            InsuranceManager.Instance?.UpdateInsuranceCompanyRequirementsAndObjectives();
            Plugin.Log.LogInfo("Empréstimo quitado com o saldo: " + loan);
            return Strings.Format("ECO_LOAN_PAID", Money.Format(loan));
        }

        public static string ForgiveLoan()
        {
            int loan = Loan;
            if (loan <= 0)
            {
                return Strings.Get("ECO_NO_LOAN");
            }
            Hospital.Instance.m_state.m_budget.m_loan = 0;
            InsuranceManager.Instance?.UpdateInsuranceCompanyRequirementsAndObjectives();
            Plugin.Log.LogInfo("Empréstimo perdoado: " + loan);
            return Strings.Format("ECO_LOAN_FORGIVEN", Money.Format(loan));
        }

        // ------------------------------------------------------------ cobranças

        [HarmonyPatch(typeof(Hospital), nameof(Hospital.Spend))]
        private static class SpendPatch
        {
            private static bool Prefix(ref int amount, ExpenseCategory category)
            {
                // Agência grátis: só as duas cobranças dela (trocar candidatos e revelar traços).
                if (category == ExpenseCategory.HIRING_AGENCY && StaffCheats.FreeAgency.Value && (amount == 2500 || amount == 1000))
                {
                    return false;
                }
                if (category == ExpenseCategory.BUILDING && BuildingCheats.Enabled.Value)
                {
                    return false;
                }
                if (category == ExpenseCategory.LOAN_INTEREST && ZeroInterest.Value)
                {
                    return false;
                }
                ConfigEntry<float> multiplier;
                if (Multipliers.TryGetValue(category, out multiplier) && !Mathf.Approximately(multiplier.Value, 1f))
                {
                    amount = Mathf.RoundToInt(amount * Mathf.Clamp(multiplier.Value, 0f, MaxMultiplier));
                    if (amount == 0)
                    {
                        return false;
                    }
                }
                return true;
            }
        }
    }
}
