using System.Collections.Generic;
using System.Text;
using GLib;
using Lopital;
using TrentiniCheats.Cheats;
using UnityEngine;
using UnityEngine.UI;

namespace TrentiniCheats.UI.Pages
{
    /// <summary>Aba Destravar: personagem selecionado, sala selecionada e "Destravar tudo" com confirmação.</summary>
    internal static class UnstuckPage
    {
        public static void Build(RectTransform page)
        {
            Text status = null;
            System.Action<string> report = message => status.text = message ?? "";

            // ---- Personagem selecionado ----
            Controls.Section(page, Strings.Get("UNS_CHARACTER"));
            Text selected = Controls.Label(Controls.Row(page, 22f), "", 15, FontStyle.Bold);

            RectTransform row1 = Controls.Row(page);
            Controls.Button(row1, Strings.Get("UNS_UNSTICK_SELECTED"), 220f, () =>
            {
                Entity e = Unstuck.SelectedCharacter();
                report(e == null ? Strings.Get("UNS_SELECT_CHARACTER")
                    : Unstuck.IsStaff(e) ? Unstuck.UnstickStaff(e) : Unstuck.UnstickPatient(e));
            });
            Controls.Button(row1, Strings.Get("UNS_DISCHARGE"), 200f, () => report(Unstuck.ForceDischarge(Unstuck.SelectedCharacter())));

            RectTransform row2 = Controls.Row(page);
            Controls.Button(row2, Strings.Get("UNS_CANCEL_ACTIVE"), 220f, () => report(Unstuck.CancelProcedures(Unstuck.SelectedCharacter(), includePlanned: false)));
            Controls.Button(row2, Strings.Get("UNS_CANCEL_ALL"), 200f, () => report(Unstuck.CancelProcedures(Unstuck.SelectedCharacter(), includePlanned: true)));

            // ---- Sala selecionada ----
            Controls.Section(page, Strings.Get("UNS_ROOM"));
            RectTransform roomRow = Controls.Row(page);
            Text roomName = Controls.Label(roomRow, "", 15, FontStyle.Bold);
            Controls.Button(roomRow, Strings.Get("UNS_RESET_ROOM"), 160f, () => report(Unstuck.ResetRoom(Unstuck.SelectedRoom())));

            // ---- Destravar tudo ----
            Controls.Section(page, Strings.Get("UNS_ALL"));
            RectTransform thresholdRow = Controls.Row(page);
            Controls.Label(thresholdRow, Strings.Get("UNS_THRESHOLD_LABEL"), 15, FontStyle.Normal, 250f);
            InputField hours = Controls.Field(thresholdRow, 70f, "3");
            hours.text = Patience.FormatHours(Unstuck.StuckHours.Value);
            hours.onEndEdit.AddListener(text =>
            {
                float value;
                if (Patience.TryParseHours(text, out value) && value <= 48f)
                {
                    Unstuck.StuckHours.Value = value;
                }
                hours.text = Patience.FormatHours(Unstuck.StuckHours.Value);
            });

            List<Unstuck.StuckCharacter> found = null;
            RectTransform confirmRow = null;
            Text foundText = null;
            System.Action hideConfirm = () =>
            {
                found = null;
                confirmRow.gameObject.SetActive(false);
                foundText.transform.parent.gameObject.SetActive(false);
                CheatsWindow.Refit();
            };

            RectTransform searchRow = Controls.Row(page);
            Controls.Button(searchRow, Strings.Get("UNS_SEARCH"), 220f, () =>
            {
                found = Unstuck.Scan();
                if (found.Count == 0)
                {
                    report(Strings.Get("UNS_NONE_FOUND"));
                    hideConfirm();
                    return;
                }
                var names = new StringBuilder();
                for (int i = 0; i < found.Count && i < 6; i++)
                {
                    names.Append(i == 0 ? "" : ", ").Append(found[i].Description);
                }
                if (found.Count > 6)
                {
                    names.Append(Strings.Format("UNS_AND_MORE", found.Count - 6));
                }
                foundText.text = Strings.Format("UNS_FOUND", found.Count, names);
                foundText.transform.parent.gameObject.SetActive(true);
                confirmRow.gameObject.SetActive(true);
                report("");
                CheatsWindow.Refit();
            });

            foundText = Controls.Label(Controls.Row(page, 56f), "", 13);
            foundText.alignment = TextAnchor.UpperLeft;
            confirmRow = Controls.Row(page);
            Controls.Button(confirmRow, Strings.Get("UNS_CONFIRM"), 150f, () =>
            {
                if (found != null)
                {
                    int done = Unstuck.UnstickAll(found);
                    report(Strings.Format("UNS_ALL_DONE", done));
                }
                hideConfirm();
            });
            Controls.Button(confirmRow, Strings.Get("UNS_CANCEL"), 120f, () =>
            {
                report("");
                hideConfirm();
            });
            foundText.transform.parent.gameObject.SetActive(false);
            confirmRow.gameObject.SetActive(false);

            // ---- Resultado ----
            status = Controls.Label(Controls.Row(page, 40f), "", 14, FontStyle.Italic, -1f, Controls.TextMuted);
            status.alignment = TextAnchor.UpperLeft;

            page.gameObject.AddComponent<LiveUpdate>().Tick = () =>
            {
                Entity e = Unstuck.SelectedCharacter();
                selected.text = e == null ? Strings.Get("UNS_NOTHING_SELECTED")
                    : Strings.Format("UNS_SELECTED", Unstuck.DisplayName(e), Strings.Get(Kind(e)));
                Room room = Unstuck.SelectedRoom();
                roomName.text = room == null ? Strings.Get("UNS_NO_ROOM")
                    : StringTable.GetInstance().GetLocalizedText(room.m_roomPersistentData.m_roomType.Entry.DatabaseID.ToString());
            };
        }

        private static string Kind(Entity e)
        {
            if (e.GetComponent<BehaviorPatient>() != null) return "UNS_KIND_PATIENT";
            if (e.GetComponent<BehaviorDoctor>() != null) return "UNS_KIND_DOCTOR";
            if (e.GetComponent<BehaviorNurse>() != null) return "UNS_KIND_NURSE";
            if (e.GetComponent<BehaviorLabSpecialist>() != null) return "UNS_KIND_LAB";
            if (e.GetComponent<BehaviorJanitor>() != null) return "UNS_KIND_JANITOR";
            return "UNS_KIND_OTHER";
        }
    }
}
