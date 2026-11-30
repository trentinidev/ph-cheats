using TrentiniCheats.Cheats;
using UnityEngine;
using UnityEngine.UI;

namespace TrentiniCheats.UI.Pages
{
    /// <summary>Aba Economia: adicionar/definir dinheiro e multiplicador de pagamento dos pacientes.</summary>
    internal static class EconomyPage
    {
        private static readonly float[] MultiplierPresets = { 1f, 2f, 5f, 10f };

        public static void Build(RectTransform page)
        {
            // ---- Dinheiro ----
            Controls.Section(page, Strings.Get("ECO_MONEY"));
            Text balance = Controls.Label(Controls.Row(page, 26f), "", 17, FontStyle.Bold);

            RectTransform presets = Controls.Row(page);
            Controls.Button(presets, "+10K", 96f, () => Money.Add(10000));
            Controls.Button(presets, "+100K", 96f, () => Money.Add(100000));
            Controls.Button(presets, "+1M", 96f, () => Money.Add(1000000));

            Text status = null;
            RectTransform addRow = Controls.Row(page);
            Controls.Label(addRow, Strings.Get("ECO_ADD_LABEL"), 15, FontStyle.Normal, 118f);
            InputField addField = null;
            System.Action add = () =>
            {
                long amount;
                if (Money.TryParse(addField.text, out amount))
                {
                    Money.Add(amount);
                    status.text = Strings.Format("ECO_ADDED", Money.Format(amount));
                }
                else
                {
                    status.text = Strings.Get("ECO_INVALID_NUMBER");
                }
            };
            addField = Controls.Field(addRow, -1f, "50000", _ => add());
            Controls.Button(addRow, Strings.Get("ECO_ADD_BUTTON"), 110f, add);

            RectTransform setRow = Controls.Row(page);
            Controls.Label(setRow, Strings.Get("ECO_SET_LABEL"), 15, FontStyle.Normal, 118f);
            InputField setField = null;
            System.Action set = () =>
            {
                long value;
                if (Money.TryParse(setField.text, out value))
                {
                    Money.Set(value);
                    status.text = Strings.Format("ECO_SET_DONE", Money.Format(Money.Balance));
                }
                else
                {
                    status.text = Strings.Get("ECO_INVALID_NUMBER");
                }
            };
            setField = Controls.Field(setRow, -1f, "1000000", _ => set());
            Controls.Button(setRow, Strings.Get("ECO_SET_BUTTON"), 110f, set);

            status = Controls.Label(Controls.Row(page, 20f), Strings.Get("ECO_HINT"), 13, FontStyle.Italic, -1f, Controls.TextMuted);

            // ---- Pagamento dos pacientes ----
            Controls.Section(page, Strings.Get("ECO_PAYMENT"));

            RectTransform switchRow = Controls.Row(page);
            Controls.Switch(switchRow, PaymentMultiplier.Enabled.Value, on => PaymentMultiplier.Enabled.Value = on);
            Controls.Label(switchRow, Strings.Get("ECO_PAYMENT_SWITCH"), 15);

            RectTransform multiplierRow = Controls.Row(page);
            Controls.Label(multiplierRow, Strings.Get("ECO_MULTIPLIER_LABEL"), 15, FontStyle.Normal, 104f);
            InputField multiplierField = null;
            System.Action applyMultiplier = () =>
            {
                float value;
                if (PaymentMultiplier.TryParse(multiplierField.text, out value))
                {
                    PaymentMultiplier.Multiplier.Value = value;
                }
                multiplierField.text = PaymentMultiplier.FormatMultiplier(PaymentMultiplier.Multiplier.Value);
            };
            multiplierField = Controls.Field(multiplierRow, 80f, "5,0x");
            multiplierField.text = PaymentMultiplier.FormatMultiplier(PaymentMultiplier.Multiplier.Value);
            multiplierField.onEndEdit.AddListener(_ => applyMultiplier());
            foreach (float preset in MultiplierPresets)
            {
                float value = preset;
                Controls.Button(multiplierRow, value.ToString("0", Strings.Culture) + "x", 56f, () =>
                {
                    PaymentMultiplier.Multiplier.Value = value;
                    multiplierField.text = PaymentMultiplier.FormatMultiplier(value);
                });
            }

            Text vanilla = Controls.Label(Controls.Row(page, 20f), "", 14);
            Text xml = Controls.Label(Controls.Row(page, 20f), "", 14);
            Text effective = Controls.Label(Controls.Row(page, 22f), "", 15, FontStyle.Bold);

            // Números ao vivo enquanto a aba estiver aberta.
            page.gameObject.AddComponent<LiveUpdate>().Tick = () =>
            {
                balance.text = Strings.Format("ECO_BALANCE", Money.Format(Money.Balance));
                balance.color = Money.Balance < 0 ? new Color(0.75f, 0.2f, 0.2f) : Controls.TextDark;

                vanilla.text = Strings.Format("ECO_VANILLA", PaymentMultiplier.FormatPercent(PaymentMultiplier.VanillaPercent));
                int? xmlPercent = PaymentMultiplier.XmlPercent;
                int? current = PaymentMultiplier.CurrentPercent;
                xml.text = Strings.Format("ECO_XML", xmlPercent.HasValue ? PaymentMultiplier.FormatPercent(xmlPercent.Value) : "—");
                effective.text = Strings.Format("ECO_EFFECTIVE", current.HasValue ? PaymentMultiplier.FormatPercent(current.Value) : "—");
            };

            EconomyPageV11.Build(page);
        }
    }
}
