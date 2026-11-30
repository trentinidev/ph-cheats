using TrentiniCheats.Cheats;
using UnityEngine;
using UnityEngine.UI;

namespace TrentiniCheats.UI.Pages
{
    /// <summary>Aba DLCs (v1.1, Etapa 3): DLCs instaladas, vendas do Hospital Services e surto do Infectious Diseases.</summary>
    internal static class DlcPage
    {
        private static readonly float[] SalesPresets = { 1f, 2f, 5f, 10f };

        public static void Build(RectTransform page)
        {
            Text status = null;

            // DLCs instaladas
            Controls.Section(page, Strings.Get("DLC_INSTALLED"));
            Text installed = Controls.Label(Controls.Row(page, 40f), "", 14);
            installed.alignment = TextAnchor.UpperLeft;

            // Hospital Services: vendas
            Controls.Section(page, Strings.Get("DLC_SALES"));
            Text servicesMissing = Controls.Label(Controls.Row(page, 20f), Strings.Get("DLC_NEEDS_SERVICES"), 13, FontStyle.Italic, -1f, Controls.TextMuted);
            RectTransform salesRow = Controls.Row(page);
            Controls.Label(salesRow, Strings.Get("DLC_SALES_LABEL"), 15, FontStyle.Normal, 120f);
            Text salesValue = null;
            Slider slider = Controls.Slider(salesRow, 0f, DlcCheats.MaxSalesMultiplier, DlcCheats.SalesMultiplier.Value, false, v =>
            {
                float rounded = Mathf.Round(v * 2f) / 2f;
                DlcCheats.SalesMultiplier.Value = rounded;
                salesValue.text = Format(rounded);
            });
            salesValue = Controls.Label(salesRow, Format(DlcCheats.SalesMultiplier.Value), 15, FontStyle.Bold, 56f);
            RectTransform presets = Controls.Row(page);
            foreach (float preset in SalesPresets)
            {
                float value = preset;
                Controls.Button(presets, Format(value), 70f, () => slider.value = value);
            }
            Controls.Label(Controls.Row(page, 36f), Strings.Get("DLC_SALES_HINT"), 13, FontStyle.Italic, -1f, Controls.TextMuted).alignment = TextAnchor.UpperLeft;

            // Infectious Diseases: surto
            Controls.Section(page, Strings.Get("DLC_OUTBREAK"));
            Text infectiousMissing = Controls.Label(Controls.Row(page, 20f), Strings.Get("DLC_NEEDS_INFECTIOUS"), 13, FontStyle.Italic, -1f, Controls.TextMuted);
            RectTransform contagionRow = Controls.Row(page);
            Controls.Switch(contagionRow, DlcCheats.NoContagion.Value, on => DlcCheats.NoContagion.Value = on);
            Controls.Label(contagionRow, Strings.Get("DLC_NO_CONTAGION"), 15);
            Controls.Label(Controls.Row(page, 36f), Strings.Get("DLC_NO_CONTAGION_HINT"), 13, FontStyle.Italic, -1f, Controls.TextMuted).alignment = TextAnchor.UpperLeft;

            Text eventText = Controls.Label(Controls.Row(page, 22f), "", 14, FontStyle.Bold);
            RectTransform outbreakRow = Controls.Row(page);
            PatientsPageV11.Confirm confirm = null;
            Button force = Controls.Button(outbreakRow, Strings.Get("DLC_FORCE_OUTBREAK"), 170f, () =>
            {
                string other = DlcCheats.OutbreakActive ? null : DlcCheats.CurrentEventName;
                if (other != null)
                {
                    confirm.Ask(Strings.Format("DLC_REPLACE_EVENT_ASK", other));
                }
                else
                {
                    status.text = DlcCheats.ForceOutbreak();
                }
            });
            Button end = Controls.Button(outbreakRow, Strings.Get("DLC_END_OUTBREAK"), 170f, () => status.text = DlcCheats.EndOutbreak());
            confirm = new PatientsPageV11.Confirm(page, () => status.text = DlcCheats.ForceOutbreak());

            status = Controls.Label(Controls.Row(page, 22f), "", 14, FontStyle.Italic, -1f, Controls.TextMuted);

            float nextCheck = 0f;
            page.gameObject.AddComponent<LiveUpdate>().Tick += () =>
            {
                if (Time.unscaledTime < nextCheck)
                {
                    return;
                }
                nextCheck = Time.unscaledTime + 1f;

                string list = "";
                foreach (DlcCheats.Dlc dlc in DlcCheats.All)
                {
                    bool? has = DlcCheats.IsInstalled(dlc);
                    if (has == null)
                    {
                        list = Strings.Get("DLC_LOADING");
                        break;
                    }
                    list += (list.Length > 0 ? "   " : "") + Strings.Get("DLC_NAME_" + dlc) + ": " + Strings.Get(has.Value ? "DLC_YES" : "DLC_NO");
                }
                installed.text = list;

                bool services = DlcCheats.IsInstalled(DlcCheats.Dlc.HospitalServices) == true;
                bool infectious = DlcCheats.IsInstalled(DlcCheats.Dlc.InfectiousDiseases) == true;
                if (servicesMissing.gameObject.activeSelf == services || infectiousMissing.gameObject.activeSelf == infectious)
                {
                    servicesMissing.gameObject.SetActive(!services);
                    infectiousMissing.gameObject.SetActive(!infectious);
                    CheatsWindow.Refit();
                }

                string current = DlcCheats.CurrentEventName;
                eventText.text = DlcCheats.OutbreakActive ? Strings.Format("DLC_OUTBREAK_ON", DlcCheats.EventDaysLeft)
                    : current != null ? Strings.Format("DLC_OTHER_EVENT", current, DlcCheats.EventDaysLeft)
                    : Strings.Get("DLC_NO_EVENT");
                force.interactable = infectious && !DlcCheats.OutbreakActive;
                end.interactable = DlcCheats.OutbreakActive;
            };
        }

        private static string Format(float value) => value.ToString("0.#", Strings.Culture) + "x";
    }
}
