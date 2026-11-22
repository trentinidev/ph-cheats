using System.Globalization;
using GLib;
using Lopital;
using TrentiniCheats.Cheats;
using UnityEngine;
using UnityEngine.UI;

namespace TrentiniCheats.UI.Pages
{
    /// <summary>Aba Hospital (v1.1): tempo, pausa automática, prestígio, convênios e objetivo de missão.</summary>
    internal static class HospitalPage
    {
        private static readonly int[] HourPresets = { 7, 12, 20, 0 };
        private static readonly int[] SpeedPresets = { 20, 50 };

        public static void Build(RectTransform page)
        {
            Text status = null;
            System.Action<string> report = message => status.text = message ?? "";

            BuildTime(page, report);
            BuildAutoPause(page);
            BuildReputation(page, report);

            status = Controls.Label(Controls.Row(page, 22f), "", 14, FontStyle.Italic, -1f, Controls.TextMuted);
        }

        // ------------------------------------------------------------ tempo

        private static void BuildTime(RectTransform page, System.Action<string> report)
        {
            Controls.Section(page, Strings.Get("HSP_TIME"));
            Text clock = Controls.Label(Controls.Row(page, 22f), "", 15, FontStyle.Bold);

            RectTransform presets = Controls.Row(page);
            Controls.Label(presets, Strings.Get("HSP_SKIP_TO"), 15, FontStyle.Normal, 104f);
            foreach (int hour in HourPresets)
            {
                int h = hour;
                Controls.Button(presets, TimeCheats.FormatHour(h), 64f, () => TimeCheats.SkipTo(h));
            }

            RectTransform custom = Controls.Row(page);
            Controls.Label(custom, Strings.Get("HSP_HOUR"), 15, FontStyle.Normal, 104f);
            InputField hourField = null;
            System.Action skip = () =>
            {
                float hour;
                if (TryParseHour(hourField.text, out hour))
                {
                    TimeCheats.SkipTo(hour);
                }
                else
                {
                    report(Strings.Get("HSP_BAD_HOUR"));
                }
            };
            hourField = Controls.Field(custom, 80f, "15:30", _ => skip());
            Controls.Button(custom, Strings.Get("HSP_SKIP"), 90f, skip);
            Controls.Button(custom, Strings.Get("HSP_STOP"), 90f, () => TimeCheats.CancelSkip());

            RectTransform speeds = Controls.Row(page);
            Controls.Label(speeds, Strings.Get("HSP_SPEED"), 15, FontStyle.Normal, 104f);
            foreach (int speed in SpeedPresets)
            {
                int s = speed;
                Controls.Button(speeds, s + "x", 64f, () =>
                {
                    TimeCheats.CancelSkip(restoreSpeed: false);
                    TimeCheats.SetSpeed(s);
                    Plugin.Log.LogInfo("Velocidade do jogo: " + s + "x");
                });
            }
            Text current = Controls.Label(speeds, "", 14, FontStyle.Normal, -1f, Controls.TextMuted);

            Controls.Label(Controls.Row(page, 36f), Strings.Get("HSP_TIME_HINT"), 13, FontStyle.Italic, -1f, Controls.TextMuted).alignment = TextAnchor.UpperLeft;

            page.gameObject.AddComponent<LiveUpdate>().Tick += () =>
            {
                if (DayTime.Instance == null)
                {
                    return;
                }
                clock.text = Strings.Format("HSP_CLOCK", DayTime.Instance.GetDay(), TimeCheats.FormatHour(DayTime.Instance.GetDayTimeHours()))
                    + (TimeCheats.Skipping ? "   " + Strings.Format("HSP_SKIPPING", TimeCheats.FormatHour(TimeCheats.SkipTargetHour), TimeCheats.SkipSpeed) : "");
                current.text = Strings.Format("HSP_CURRENT_SPEED", TimeCheats.CurrentSpeed);
            };
        }

        /// <summary>Aceita "15", "15:30", "15,5", "15.5", "15h".</summary>
        private static bool TryParseHour(string text, out float hour)
        {
            hour = 0f;
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }
            string clean = text.Trim().TrimEnd('h', 'H').Trim();
            int colon = clean.IndexOf(':');
            if (colon >= 0)
            {
                int h, m;
                if (int.TryParse(clean.Substring(0, colon), out h) && int.TryParse(clean.Substring(colon + 1), out m) && h >= 0 && h < 24 && m >= 0 && m < 60)
                {
                    hour = h + m / 60f;
                    return true;
                }
                return false;
            }
            return float.TryParse(clean.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out hour) && hour >= 0f && hour < 24f;
        }

        // ------------------------------------------------------------ pausa automática

        private static void BuildAutoPause(RectTransform page)
        {
            Controls.Section(page, Strings.Get("HSP_AUTOPAUSE"));
            SwitchRow(page, TimeCheats.PauseOnCollapse, "HSP_PAUSE_COLLAPSE");
            SwitchRow(page, TimeCheats.PauseOnDeath, "HSP_PAUSE_DEATH");
            SwitchRow(page, TimeCheats.PauseOnUntreated, "HSP_PAUSE_UNTREATED");

            RectTransform eventRow = Controls.Row(page, 34f);
            Text eventText = Controls.Label(eventRow, "", 14, FontStyle.Bold, -1f, new Color(0.75f, 0.2f, 0.2f));
            Controls.Button(eventRow, Strings.Get("HSP_CENTER"), 110f, () =>
            {
                if (TimeCheats.LastEvent != null)
                {
                    TimeCheats.CenterOn(TimeCheats.LastEvent.Patient);
                }
            });
            eventRow.gameObject.SetActive(false);

            TimeCheats.PauseEvent shown = null;
            page.gameObject.AddComponent<LiveUpdate>().Tick += () =>
            {
                TimeCheats.PauseEvent last = TimeCheats.LastEvent;
                if (last == shown)
                {
                    return;
                }
                shown = last;
                eventRow.gameObject.SetActive(last != null);
                if (last != null)
                {
                    string key = last.Kind == TimeCheats.EventKind.Collapse ? "HSP_EVENT_COLLAPSE"
                        : last.Kind == TimeCheats.EventKind.Death ? "HSP_EVENT_DEATH" : "HSP_EVENT_UNTREATED";
                    eventText.text = Strings.Format(key, Unstuck.DisplayName(last.Patient), last.Where);
                }
                CheatsWindow.Refit();
            };
        }

        private static void SwitchRow(RectTransform page, BepInEx.Configuration.ConfigEntry<bool> entry, string labelKey)
        {
            RectTransform row = Controls.Row(page);
            Controls.Switch(row, entry.Value, on => entry.Value = on);
            Controls.Label(row, Strings.Get(labelKey), 15);
        }

        // ------------------------------------------------------------ reputação, convênios, missão

        private static void BuildReputation(RectTransform page, System.Action<string> report)
        {
            Controls.Section(page, Strings.Get("HSP_REPUTATION"));
            RectTransform lockRow = Controls.Row(page);
            Controls.Switch(lockRow, ReputationCheats.LockPrestige.Value, on => ReputationCheats.LockPrestige.Value = on);
            Controls.Label(lockRow, Strings.Get("HSP_LOCK_PRESTIGE"), 15, FontStyle.Normal, 120f);
            Text starsValue = null;
            Controls.Slider(lockRow, 0f, 10f, ReputationCheats.PrestigeStars.Value * 2f, true, v =>
            {
                ReputationCheats.PrestigeStars.Value = v / 2f;
                starsValue.text = Stars(v / 2f);
            });
            starsValue = Controls.Label(lockRow, Stars(ReputationCheats.PrestigeStars.Value), 15, FontStyle.Bold, 60f);
            Text currentStars = Controls.Label(Controls.Row(page, 20f), "", 14);
            Controls.Label(Controls.Row(page, 36f), Strings.Get("HSP_PRESTIGE_HINT"), 13, FontStyle.Italic, -1f, Controls.TextMuted).alignment = TextAnchor.UpperLeft;

            RectTransform unlockRow = Controls.Row(page);
            Controls.Button(unlockRow, Strings.Get("HSP_UNLOCK_INSURANCE"), 250f, () =>
            {
                int count = ReputationCheats.UnlockAllCompanies();
                report(count == 0 ? Strings.Get("HSP_NOTHING_LOCKED") : Strings.Format("HSP_UNLOCKED", count));
            });
            Text lockedText = Controls.Label(unlockRow, "", 13, FontStyle.Normal, -1f, Controls.TextMuted);

            Controls.Button(Controls.Row(page), Strings.Get("HSP_COMPANY_OBJECTIVES"), 330f, () =>
            {
                int count = ReputationCheats.CompleteCompanyObjectives();
                report(count == 0 ? Strings.Get("HSP_NO_COMPANY_OBJECTIVE") : Strings.Format("HSP_COMPANY_DONE", count));
            });

            Controls.Section(page, Strings.Get("HSP_MISSION"));
            Text objectiveText = Controls.Label(Controls.Row(page, 36f), "", 14);
            objectiveText.alignment = TextAnchor.UpperLeft;
            Button complete = Controls.Button(Controls.Row(page), Strings.Get("HSP_COMPLETE_OBJECTIVE"), 230f,
                () => report(ReputationCheats.CompleteMissionObjective()));

            float nextCheck = 0f;
            page.gameObject.AddComponent<LiveUpdate>().Tick += () =>
            {
                float stars = ReputationCheats.CurrentStars;
                currentStars.text = stars < 0f ? "" : Strings.Format("HSP_CURRENT_PRESTIGE", Stars(stars));
                // Os objetivos e convênios mudam devagar: a cada segundo basta.
                if (Time.unscaledTime < nextCheck)
                {
                    return;
                }
                nextCheck = Time.unscaledTime + 1f;
                lockedText.text = Strings.Format("HSP_LOCKED_COUNT", ReputationCheats.LockedCompanies());
                GlobalScriptObjective objective = ReputationCheats.CurrentObjective();
                complete.interactable = objective != null;
                objectiveText.text = objective == null ? Strings.Get("HSP_NO_OBJECTIVE")
                    : Strings.Format("HSP_OBJECTIVE", objective.GetText(), objective.GetProgressPercent());
            };
        }

        private static string Stars(float value) => Strings.Format("HSP_STARS", value.ToString("0.#", Strings.Culture));
    }
}
