using System.Collections.Generic;
using System.Globalization;
using BepInEx.Configuration;
using GLib;
using Lopital;
using TrentiniCheats.Cheats;
using UnityEngine;
using UnityEngine.UI;

namespace TrentiniCheats.UI.Pages
{
    /// <summary>Complementos da aba Economia na v1.1: empréstimo, custos por categoria e saldo do dia.</summary>
    internal static class EconomyPageV11
    {
        private static readonly float[] WagePresets = { 0f, 0.5f, 1f, 2f };

        public static void Build(RectTransform page)
        {
            Text status = null;
            System.Action<string> report = message => status.text = message ?? "";
            BuildLoan(page, report);
            BuildCosts(page);
            BuildDailyBalance(page);
            status = Controls.Label(Controls.Row(page, 22f), "", 14, FontStyle.Italic, -1f, Controls.TextMuted);
        }

        // ------------------------------------------------------------ empréstimo

        private static void BuildLoan(RectTransform page, System.Action<string> report)
        {
            Controls.Section(page, Strings.Get("ECO_LOAN"));
            Text debt = Controls.Label(Controls.Row(page, 22f), "", 15, FontStyle.Bold);
            RectTransform row = Controls.Row(page);
            Controls.Button(row, Strings.Get("ECO_PAY_LOAN"), 200f, () => report(EconomyCosts.PayOffLoan()));
            Controls.Button(row, Strings.Get("ECO_FORGIVE_LOAN"), 160f, () => report(EconomyCosts.ForgiveLoan()));
            RectTransform interestRow = Controls.Row(page);
            Controls.Switch(interestRow, EconomyCosts.ZeroInterest.Value, on => EconomyCosts.ZeroInterest.Value = on);
            Controls.Label(interestRow, Strings.Get("ECO_ZERO_INTEREST"), 15);
            page.gameObject.AddComponent<LiveUpdate>().Tick += () =>
                debt.text = Strings.Format("ECO_DEBT", Money.Format(EconomyCosts.Loan), Money.Format(EconomyCosts.Loan / 100));
        }

        // ------------------------------------------------------------ custos

        private static void BuildCosts(RectTransform page)
        {
            Controls.Section(page, Strings.Get("ECO_COSTS"));
            foreach (ExpenseCategory category in EconomyCosts.Categories)
            {
                ConfigEntry<float> entry = EconomyCosts.Multipliers[category];
                RectTransform row = Controls.Row(page, 28f);
                Controls.Label(row, Strings.Get("ECO_CAT_" + category), 15, FontStyle.Normal, 140f);
                InputField field = Controls.Field(row, 72f, "1,0x");
                field.text = PaymentMultiplier.FormatMultiplier(entry.Value);
                field.onEndEdit.AddListener(text =>
                {
                    float value;
                    if (float.TryParse(text.Trim().TrimEnd('x', 'X').Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value)
                        && value >= 0f && value <= EconomyCosts.MaxMultiplier)
                    {
                        entry.Value = value;
                        Plugin.Log.LogInfo("Multiplicador de custo " + category + " = " + value.ToString(CultureInfo.InvariantCulture));
                    }
                    field.text = PaymentMultiplier.FormatMultiplier(entry.Value);
                });
                if (category == ExpenseCategory.WAGES)
                {
                    foreach (float preset in WagePresets)
                    {
                        float value = preset;
                        Controls.Button(row, PaymentMultiplier.FormatMultiplier(value), 56f, () =>
                        {
                            entry.Value = value;
                            field.text = PaymentMultiplier.FormatMultiplier(value);
                            Plugin.Log.LogInfo("Multiplicador de salários = " + value.ToString(CultureInfo.InvariantCulture));
                        });
                    }
                }
            }
            Controls.Label(Controls.Row(page, 36f), Strings.Get("ECO_COSTS_HINT"), 13, FontStyle.Italic, -1f, Controls.TextMuted).alignment = TextAnchor.UpperLeft;
        }

        // ------------------------------------------------------------ saldo do dia

        private static void BuildDailyBalance(RectTransform page)
        {
            Controls.Section(page, Strings.Get("ECO_TODAY"));
            Text income = TwoColumns(page, out Text incomeValues);
            Text expenses = TwoColumns(page, out Text expenseValues);
            Text departments = TwoColumns(page, out Text departmentValues);

            float next = 0f;
            int lastLines = -1;
            page.gameObject.AddComponent<LiveUpdate>().Tick += () =>
            {
                if (Time.unscaledTime < next || Hospital.Instance == null || Hospital.Instance.m_state == null || Hospital.Instance.m_state.m_dailyStatistics == null)
                {
                    return;
                }
                next = Time.unscaledTime + 1f;
                DailyStatistics s = Hospital.Instance.m_state.m_dailyStatistics;

                Fill(income, incomeValues, Strings.Get("ECO_INCOME"), new[]
                {
                    Line("ECO_IN_CLINIC", s.m_incomeClinic), Line("ECO_IN_HOSPITALIZATION", s.m_incomeHospitalization),
                    Line("ECO_IN_FOOD", s.m_incomeFood), Line("ECO_IN_OBJECTIVES", s.m_incomeObjectives), Line("ECO_IN_EVENTS", s.m_incomeEvents),
                });
                Fill(expenses, expenseValues, Strings.Get("ECO_EXPENSES"), new[]
                {
                    Line("ECO_OUT_WAGES", s.m_wagesClinic + s.m_wagesHospitalization), Line("ECO_CAT_BUILDING", s.m_expensesBuilding),
                    Line("ECO_CAT_AMBULANCES", s.m_expensesAmbulance), Line("ECO_CAT_LOAN_INTEREST", s.m_expensesInterest),
                    Line("ECO_CAT_PENALTIES", s.m_expensesPenalties), Line("ECO_CAT_EVENTS", s.m_expensesEvents),
                    Line("ECO_CAT_TRAINING", s.m_expensesTraining), Line("ECO_PROFIT", s.m_profit),
                });

                var lines = new List<KeyValuePair<string, string>>();
                foreach (Department department in Hospital.Instance.m_departments)
                {
                    DailyStatistics d = department.m_departmentPersistentData.m_todaysStatistics;
                    if (d == null || department.IsClosed()) continue;
                    int inSum = d.m_incomeClinic + d.m_incomeHospitalization + d.m_incomeFood;
                    int wages = d.m_wagesClinic + d.m_wagesHospitalization;
                    if (inSum == 0 && wages == 0) continue;
                    lines.Add(new KeyValuePair<string, string>(StringTable.GetInstance().GetLocalizedText(department.GetDepartmentType()),
                        "+" + Money.Format(inSum) + "  /  -" + Money.Format(wages)));
                }
                Fill(departments, departmentValues, Strings.Get("ECO_BY_DEPARTMENT"), lines.ToArray());
                if (lines.Count != lastLines)
                {
                    lastLines = lines.Count;
                    CheatsWindow.Refit();
                }
            };
        }

        private static KeyValuePair<string, string> Line(string key, int value) =>
            new KeyValuePair<string, string>(Strings.Get(key), Money.Format(value));

        /// <summary>Bloco de duas colunas: nomes à esquerda, valores à direita.</summary>
        private static Text TwoColumns(RectTransform page, out Text values)
        {
            RectTransform row = GameUi.CreateRect("Columns", page);
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            Text names = Controls.Label(row, "", 14);
            names.alignment = TextAnchor.UpperLeft;
            values = Controls.Label(row, "", 14, FontStyle.Bold, 190f);
            values.alignment = TextAnchor.UpperRight;
            return names;
        }

        private static void Fill(Text names, Text values, string title, KeyValuePair<string, string>[] lines)
        {
            var left = new System.Text.StringBuilder("<b>" + title + "</b>");
            var right = new System.Text.StringBuilder(" ");
            foreach (KeyValuePair<string, string> line in lines)
            {
                left.Append('\n').Append(line.Key);
                right.Append('\n').Append(line.Value);
            }
            names.supportRichText = true;
            names.text = left.ToString();
            values.text = right.ToString();
            float height = (lines.Length + 1) * 18f + 4f;
            Controls.Size((RectTransform)names.transform.parent, -1f, height);
        }
    }
}
