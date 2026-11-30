using System.Collections.Generic;
using GLib;
using Lopital;
using TrentiniCheats.Cheats;
using UnityEngine;
using UnityEngine.UI;

namespace TrentiniCheats.UI.Pages
{
    /// <summary>Complementos da aba Equipe na v1.1: promover, clonar e moral.</summary>
    internal static class StaffPageV11
    {
        public static void Build(RectTransform page)
        {
            Text status = null;
            System.Action<string> report = message => status.text = message ?? "";

            Controls.Section(page, Strings.Get("STF_MORE"));
            RectTransform actions = Controls.Row(page);
            Controls.Button(actions, Strings.Get("STF_PROMOTE"), 180f, () => report(StaffCheats.Promote(Selected())));
            Controls.Button(actions, Strings.Get("STF_CLONE"), 180f, () => report(StaffCheats.Clone(Selected())));
            Controls.Label(Controls.Row(page, 20f), Strings.Get("STF_CLONE_HINT"), 13, FontStyle.Italic, -1f, Controls.TextMuted);

            Controls.Section(page, Strings.Get("STF_MORALE"));
            RectTransform lockRow = Controls.Row(page);
            Controls.Switch(lockRow, StaffCheats.LockMorale.Value, on => StaffCheats.LockMorale.Value = on);
            Controls.Label(lockRow, Strings.Get("STF_LOCK_MORALE"), 15);

            RectTransform boostRow = Controls.Row(page);
            Controls.Label(boostRow, Strings.Get("STF_BOOST"), 15, FontStyle.Normal, 90f);
            Controls.Button(boostRow, Strings.Get("STF_SCOPE_SELECTED"), 110f, () =>
            {
                Entity e = Selected();
                report(e == null ? Strings.Get("STF_SELECT_STAFF") : Strings.Format("STF_BOOSTED", StaffCheats.BoostMorale(new List<Entity> { e })));
            });
            Controls.Button(boostRow, Strings.Get("STF_SCOPE_DEPARTMENT"), 120f, () =>
            {
                Entity e = Selected();
                EmployeeComponent employee = e != null ? e.GetComponent<EmployeeComponent>() : null;
                Department department = employee != null && employee.m_state.m_department != null ? employee.m_state.m_department.GetEntity() : StaffCheats.ActiveDepartment();
                report(department == null ? Strings.Get("STF_SELECT_STAFF") : Strings.Format("STF_BOOSTED", StaffCheats.BoostMorale(StaffCheats.Staff(department))));
            });
            Controls.Button(boostRow, Strings.Get("STF_SCOPE_HOSPITAL"), 100f, () =>
                report(Strings.Format("STF_BOOSTED", StaffCheats.BoostMorale(StaffCheats.Staff()))));
            Controls.Label(Controls.Row(page, 36f), Strings.Get("STF_MORALE_HINT"), 13, FontStyle.Italic, -1f, Controls.TextMuted).alignment = TextAnchor.UpperLeft;

            status = Controls.Label(Controls.Row(page, 22f), "", 14, FontStyle.Italic, -1f, Controls.TextMuted);
        }

        private static Entity Selected()
        {
            Entity e = Unstuck.SelectedCharacter();
            return Unstuck.IsStaff(e) ? e : null;
        }
    }
}
