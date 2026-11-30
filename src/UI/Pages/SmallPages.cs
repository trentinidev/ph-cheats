using GLib;
using TrentiniCheats.Cheats;
using UnityEngine;
using UnityEngine.UI;

namespace TrentiniCheats.UI.Pages
{
    /// <summary>Aba Construção.</summary>
    internal static class BuildingPage
    {
        public static void Build(RectTransform page)
        {
            Controls.Section(page, Strings.Get("BLD_SECTION"));
            RectTransform row = Controls.Row(page);
            Controls.Switch(row, BuildingCheats.Enabled.Value, on => BuildingCheats.Enabled.Value = on);
            Controls.Label(row, Strings.Get("BLD_FREE"), 15);
            Controls.Label(Controls.Row(page, 40f), Strings.Get("BLD_FREE_HINT"), 13, FontStyle.Italic, -1f, Controls.TextMuted).alignment = TextAnchor.UpperLeft;

            Controls.Section(page, Strings.Get("BLD_INSTANT"));
            Controls.Label(Controls.Row(page, 40f), Strings.Get("BLD_INSTANT_HINT"), 14, FontStyle.Normal).alignment = TextAnchor.UpperLeft;

            // v1.1
            Text status = null;
            Controls.Section(page, Strings.Get("BLD_UNLOCK"));
            PatientsPageV11.Confirm confirm = null;
            Controls.Button(Controls.Row(page), Strings.Get("BLD_UNLOCK_BUTTON"), 240f, () => confirm.Ask(Strings.Get("BLD_UNLOCK_ASK")));
            confirm = new PatientsPageV11.Confirm(page, () => status.text = Strings.Format("BLD_UNLOCKED", BuildingCheats.UnlockAll()));

            Controls.Section(page, Strings.Get("BLD_DIRT"));
            RectTransform dirtRow = Controls.Row(page);
            Controls.Switch(dirtRow, BuildingCheats.NoDirt.Value, on => BuildingCheats.NoDirt.Value = on);
            Controls.Label(dirtRow, Strings.Get("BLD_NO_DIRT"), 15);
            Controls.Button(Controls.Row(page), Strings.Get("BLD_CLEAN_NOW"), 200f, () => status.text = Strings.Format("BLD_CLEANED", BuildingCheats.CleanEverything()));
            status = Controls.Label(Controls.Row(page, 22f), "", 14, FontStyle.Italic, -1f, Controls.TextMuted);
        }
    }

    /// <summary>Aba Diagnóstico.</summary>
    internal static class DiagnosisPage
    {
        public static void Build(RectTransform page)
        {
            Controls.Section(page, Strings.Get("DIA_REVEAL"));
            Text who = Controls.Label(Controls.Row(page, 22f), "", 15, FontStyle.Bold);
            Text real = Controls.Label(Controls.Row(page, 24f), "", 16, FontStyle.Bold);
            Text detail = Controls.Label(Controls.Row(page, 22f), "", 14, FontStyle.Normal, -1f, Controls.TextMuted);

            Controls.Section(page, Strings.Get("DIA_INSTANT"));
            RectTransform row = Controls.Row(page);
            Controls.Switch(row, DiagnosisCheats.InstantResults.Value, on => DiagnosisCheats.InstantResults.Value = on);
            Controls.Label(row, Strings.Get("DIA_INSTANT_SWITCH"), 15);
            Controls.Label(Controls.Row(page, 40f), Strings.Get("DIA_INSTANT_HINT"), 13, FontStyle.Italic, -1f, Controls.TextMuted).alignment = TextAnchor.UpperLeft;

            page.gameObject.AddComponent<LiveUpdate>().Tick = () =>
            {
                Entity e = Unstuck.SelectedCharacter();
                string department;
                bool known;
                string name = DiagnosisCheats.RealDiagnosis(e, out department, out known);
                if (name == null)
                {
                    who.text = Strings.Get("DIA_SELECT_PATIENT");
                    real.text = "";
                    detail.text = "";
                    return;
                }
                who.text = Unstuck.DisplayName(e);
                real.text = Strings.Format("DIA_REAL", name);
                real.color = new Color(0.75f, 0.2f, 0.2f);
                detail.text = (department != null ? Strings.Format("DIA_DEPARTMENT", department) + "  ·  " : "")
                    + Strings.Get(known ? "DIA_ALREADY_KNOWN" : "DIA_NOT_KNOWN");
            };
        }
    }

    /// <summary>Aba Necessidades.</summary>
    internal static class NeedsPage
    {
        private static readonly float[] SpeedPresets = { 1f, 1.5f, 2f, 3f };

        public static void Build(RectTransform page)
        {
            Controls.Section(page, Strings.Get("NDS_FREEZE"));
            Controls.Label(Controls.Row(page, 20f), Strings.Get("NDS_FREEZE_HINT"), 13, FontStyle.Italic, -1f, Controls.TextMuted);
            RectTransform staffRow = Controls.Row(page);
            Controls.Switch(staffRow, NeedsCheats.FreezeStaff.Value, on => NeedsCheats.FreezeStaff.Value = on);
            Controls.Label(staffRow, Strings.Get("NDS_FREEZE_STAFF"), 15);
            RectTransform patientRow = Controls.Row(page);
            Controls.Switch(patientRow, NeedsCheats.FreezePatients.Value, on => NeedsCheats.FreezePatients.Value = on);
            Controls.Label(patientRow, Strings.Get("NDS_FREEZE_PATIENTS"), 15);

            Controls.Section(page, Strings.Get("NDS_SPEED"));
            RectTransform speedRow = Controls.Row(page);
            Controls.Label(speedRow, Strings.Get("NDS_SPEED_LABEL"), 15, FontStyle.Normal, 100f);
            Text value = null;
            Slider slider = Controls.Slider(speedRow, NeedsCheats.MinSpeed, NeedsCheats.MaxSpeed, NeedsCheats.WalkSpeed.Value, false, v =>
            {
                float rounded = Mathf.Round(v * 10f) / 10f;
                NeedsCheats.WalkSpeed.Value = rounded;
                value.text = Format(rounded);
            });
            value = Controls.Label(speedRow, Format(NeedsCheats.WalkSpeed.Value), 15, FontStyle.Bold, 56f);

            RectTransform presets = Controls.Row(page);
            foreach (float preset in SpeedPresets)
            {
                float speed = preset;
                Controls.Button(presets, Format(speed), 70f, () => slider.value = speed);
            }

            RectTransform staff = Controls.Row(page);
            Controls.Switch(staff, NeedsCheats.SpeedStaff.Value, on => NeedsCheats.SpeedStaff.Value = on);
            Controls.Label(staff, Strings.Get("NDS_SPEED_STAFF"), 15);
            RectTransform patients = Controls.Row(page);
            Controls.Switch(patients, NeedsCheats.SpeedPatients.Value, on => NeedsCheats.SpeedPatients.Value = on);
            Controls.Label(patients, Strings.Get("NDS_SPEED_PATIENTS"), 15);
            Controls.Label(Controls.Row(page, 22f), Strings.Get("NDS_SPEED_HINT"), 13, FontStyle.Italic, -1f, Controls.TextMuted);
        }

        private static string Format(float speed) => speed.ToString("0.0#", Strings.Culture) + "x";
    }
}
