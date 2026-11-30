using Lopital;
using TrentiniCheats.Cheats;
using UnityEngine;
using UnityEngine.UI;

namespace TrentiniCheats.UI.Pages
{
    /// <summary>Aba Pacientes: gerar pacientes, controle de chegada, paciência e sem mortes.</summary>
    internal static class PatientsPage
    {
        private static readonly int[] SpawnPresets = { 1, 10, 20, 50, 100 };

        public static void Build(RectTransform page)
        {
            BuildSpawner(page);
            BuildArrival(page);
            BuildPatience(page);
            BuildNoDeaths(page);
            PatientsPageV11.Build(page);
        }

        private static void BuildSpawner(RectTransform page)
        {
            Controls.Section(page, Strings.Get("PAT_SPAWN"));

            RectTransform modeRow = Controls.Row(page);
            Controls.Label(modeRow, Strings.Get("PAT_MODE_LABEL"), 15, FontStyle.Normal, 110f);
            Controls.Choice(modeRow,
                new[] { Strings.Get("PAT_MODE_WALKING"), Strings.Get("PAT_MODE_AMBULANCE"), Strings.Get("PAT_MODE_MIXED") },
                (int)PatientSpawner.Mode.Value, 104f, index => PatientSpawner.Mode.Value = (ArrivalMode)index);

            RectTransform presets = Controls.Row(page);
            foreach (int preset in SpawnPresets)
            {
                int count = preset;
                Controls.Button(presets, count.ToString(), 60f, () => PatientSpawner.Request(count));
            }

            RectTransform custom = Controls.Row(page);
            Controls.Label(custom, Strings.Get("PAT_AMOUNT_LABEL"), 15, FontStyle.Normal, 110f);
            InputField amount = null;
            System.Action spawnCustom = () =>
            {
                int count;
                if (int.TryParse(amount.text.Trim(), out count) && count > 0 && count <= 500)
                {
                    PatientSpawner.Request(count);
                }
                else
                {
                    amount.text = "";
                }
            };
            amount = Controls.Field(custom, 90f, "30", _ => spawnCustom());
            Controls.Button(custom, Strings.Get("PAT_SPAWN_BUTTON"), 100f, spawnCustom);

            Text status = Controls.Label(Controls.Row(page, 20f), "", 14, FontStyle.Bold);
            Text possible = Controls.Label(Controls.Row(page, 20f), "", 13, FontStyle.Italic, -1f, Controls.TextMuted);

            float nextCount = 0f;
            page.gameObject.AddComponent<LiveUpdate>().Tick += () =>
            {
                status.text = PatientSpawner.Status;
                // Recalcular a lista de doenças custa um pouco: a cada 2 segundos basta.
                if (Time.unscaledTime >= nextCount && PatientSpawner.InGame)
                {
                    nextCount = Time.unscaledTime + 2f;
                    TreatableDiagnoses snapshot = TreatableDiagnoses.Snapshot();
                    int walking, walkingDepartments, ambulance, ambulanceDepartments;
                    snapshot.Count(PatientMobility.MOBILE, out walking, out walkingDepartments);
                    snapshot.Count(PatientMobility.IMOBILE, out ambulance, out ambulanceDepartments);
                    possible.text = Strings.Format("PAT_POSSIBLE", walking, walkingDepartments, ambulance,
                        PatientSpawner.CanUseAmbulance() ? "" : Strings.Get("PAT_POSSIBLE_NO_AMBULANCE"));
                }
            };
        }

        private static void BuildArrival(RectTransform page)
        {
            Controls.Section(page, Strings.Get("PAT_ARRIVAL"));

            RectTransform pauseRow = Controls.Row(page);
            Controls.Switch(pauseRow, ArrivalControl.Paused.Value, on => ArrivalControl.Paused.Value = on);
            Controls.Label(pauseRow, Strings.Get("PAT_PAUSE"), 15);

            RectTransform flowRow = Controls.Row(page);
            Controls.Label(flowRow, Strings.Get("PAT_FLOW_LABEL"), 15, FontStyle.Normal, 110f);
            Text value = null;
            Controls.Slider(flowRow, 0f, 300f, ArrivalControl.FlowPercent.Value, true, v =>
            {
                // Passos de 10% para ficar fácil acertar 100%.
                int percent = Mathf.RoundToInt(v / 10f) * 10;
                ArrivalControl.FlowPercent.Value = percent;
                value.text = percent + "%";
            });
            value = Controls.Label(flowRow, ArrivalControl.FlowPercent.Value + "%", 15, FontStyle.Bold, 56f);

            Controls.Label(Controls.Row(page, 20f), Strings.Get("PAT_FLOW_HINT"), 13, FontStyle.Italic, -1f, Controls.TextMuted);
        }

        private static void BuildPatience(RectTransform page)
        {
            Controls.Section(page, Strings.Get("PAT_PATIENCE"));

            RectTransform switchRow = Controls.Row(page);
            Controls.Switch(switchRow, Patience.Enabled.Value, on => Patience.Enabled.Value = on);
            Controls.Label(switchRow, Strings.Get("PAT_PATIENCE_SWITCH"), 15);

            Text leaveNow = HoursRow(page, "PAT_LEAVE_LABEL", Patience.LeaveHours);
            Text warningNow = HoursRow(page, "PAT_WARNING_LABEL", Patience.WarningHours);
            Text waitNow = HoursRow(page, "PAT_MAXWAIT_LABEL", Patience.MaxWaitHours);

            page.gameObject.AddComponent<LiveUpdate>().Tick += () =>
            {
                leaveNow.text = Now(Patience.Leave);
                warningNow.text = Now(Patience.Warning);
                waitNow.text = Now(Patience.MaxWait);
            };
        }

        /// <summary>Linha "rótulo [campo] em efeito: Xh (jogo: Yh)".</summary>
        private static Text HoursRow(RectTransform page, string labelKey, BepInEx.Configuration.ConfigEntry<float> entry)
        {
            RectTransform row = Controls.Row(page);
            Controls.Label(row, Strings.Get(labelKey), 15, FontStyle.Normal, 190f);
            InputField field = Controls.Field(row, 70f, "24");
            field.text = Patience.FormatHours(entry.Value);
            field.onEndEdit.AddListener(text =>
            {
                float hours;
                if (Patience.TryParseHours(text, out hours))
                {
                    entry.Value = hours;
                }
                field.text = Patience.FormatHours(entry.Value);
            });
            return Controls.Label(row, "", 13, FontStyle.Normal, -1f, Controls.TextMuted);
        }

        private static string Now(FloatTweakableOverride tweakable)
        {
            float? current = tweakable.CurrentValue;
            float? xml = tweakable.XmlValue;
            return current.HasValue && xml.HasValue
                ? Strings.Format("PAT_HOURS_NOW", Patience.FormatHours(current.Value), Patience.FormatHours(xml.Value))
                : "";
        }

        private static void BuildNoDeaths(RectTransform page)
        {
            Controls.Section(page, Strings.Get("PAT_NODEATHS"));

            RectTransform switchRow = Controls.Row(page);
            Controls.Switch(switchRow, NoDeaths.Enabled.Value, on => NoDeaths.Enabled.Value = on);
            Controls.Label(switchRow, Strings.Get("PAT_NODEATHS_SWITCH"), 15);

            RectTransform chanceRow = Controls.Row(page);
            Controls.Label(chanceRow, Strings.Get("PAT_SURVIVAL_LABEL"), 15, FontStyle.Normal, 190f);
            InputField field = Controls.Field(chanceRow, 70f, "100");
            field.text = NoDeaths.MinSurvivalPercent.Value + "%";
            field.onEndEdit.AddListener(text =>
            {
                int percent;
                if (int.TryParse(text.Trim().TrimEnd('%').Trim(), out percent) && percent >= 0 && percent <= 100)
                {
                    NoDeaths.MinSurvivalPercent.Value = percent;
                }
                field.text = NoDeaths.MinSurvivalPercent.Value + "%";
            });
            foreach (int preset in new[] { 50, 90, 100 })
            {
                int value = preset;
                Controls.Button(chanceRow, value + "%", 52f, () =>
                {
                    NoDeaths.MinSurvivalPercent.Value = value;
                    field.text = value + "%";
                });
            }

            Controls.Label(Controls.Row(page, 34f), Strings.Get("PAT_NODEATHS_HINT"), 13, FontStyle.Italic, -1f, Controls.TextMuted);
        }
    }
}
