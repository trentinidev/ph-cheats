using System.Collections.Generic;
using System.Text;
using GLib;
using Lopital;
using TrentiniCheats.Cheats;
using UnityEngine;
using UnityEngine.UI;

namespace TrentiniCheats.UI.Pages
{
    /// <summary>Aba Equipe: traços do selecionado, treinamento, agência grátis e contratação personalizada.</summary>
    internal static class StaffPage
    {
        public static void Build(RectTransform page)
        {
            Text status = null;
            System.Action<string> report = message => status.text = message ?? "";

            BuildSelected(page, report);
            BuildAgency(page);
            BuildHiring(page, report);

            status = Controls.Label(Controls.Row(page, 22f), "", 14, FontStyle.Italic, -1f, Controls.TextMuted);
            StaffPageV11.Build(page);
        }

        private static Entity SelectedEmployee()
        {
            Entity e = Unstuck.SelectedCharacter();
            return Unstuck.IsStaff(e) ? e : null;
        }

        // ------------------------------------------------------------ selecionado

        private static void BuildSelected(RectTransform page, System.Action<string> report)
        {
            Controls.Section(page, Strings.Get("STF_SELECTED"));
            Text who = Controls.Label(Controls.Row(page, 22f), "", 15, FontStyle.Bold);

            // Lista de traços: recriada quando muda o selecionado ou a quantidade de traços.
            RectTransform list = GameUi.CreateRect("PerkList", page);
            var column = list.gameObject.AddComponent<VerticalLayoutGroup>();
            column.spacing = 4f;
            column.childControlWidth = true;
            column.childControlHeight = true;
            column.childForceExpandWidth = true;
            column.childForceExpandHeight = false;

            RectTransform addRow = Controls.Row(page);
            List<GameDBPerk> addable = new List<GameDBPerk>();
            var selector = new Controls.Selector(addRow, 250f, () => addable.Count, i => PerkLabel(addable[i]));
            Controls.Button(addRow, Strings.Get("STF_ADD_PERK"), 110f, () =>
            {
                Entity e = SelectedEmployee();
                if (e == null || addable.Count == 0)
                {
                    report(Strings.Get("STF_SELECT_STAFF"));
                    return;
                }
                StaffCheats.AddPerk(e, addable[selector.Index]);
            });

            RectTransform trainRow = Controls.Row(page);
            Controls.Button(trainRow, Strings.Get("STF_TRAIN_ONE"), 210f, () =>
            {
                Entity e = SelectedEmployee();
                if (e == null)
                {
                    report(Strings.Get("STF_SELECT_STAFF"));
                    return;
                }
                StaffCheats.MaxOut(e);
                report(Strings.Format("STF_TRAINED", Unstuck.DisplayName(e)));
            });
            Controls.Button(trainRow, Strings.Get("STF_TRAIN_DEPT"), 210f, () =>
            {
                Entity e = SelectedEmployee();
                EmployeeComponent employee = e != null ? e.GetComponent<EmployeeComponent>() : null;
                Department department = employee != null && employee.m_state.m_department != null ? employee.m_state.m_department.GetEntity() : StaffCheats.ActiveDepartment();
                if (department == null)
                {
                    report(Strings.Get("STF_SELECT_STAFF"));
                    return;
                }
                int count = StaffCheats.MaxOutDepartment(department);
                report(Strings.Format("STF_TRAINED_DEPT", count, StringTable.GetInstance().GetLocalizedText(department.GetDepartmentType())));
            });

            Entity shown = null;
            int shownCount = -1;
            page.gameObject.AddComponent<LiveUpdate>().Tick += () =>
            {
                Entity e = SelectedEmployee();
                List<Perk> perks = StaffCheats.Perks(e);
                if (e == shown && perks.Count == shownCount)
                {
                    return;
                }
                shown = e;
                shownCount = perks.Count;
                if (e == null)
                {
                    who.text = Strings.Get("STF_NOBODY");
                }
                else
                {
                    EmployeeComponent employee = e.GetComponent<EmployeeComponent>();
                    who.text = Strings.Format("STF_WHO", Unstuck.DisplayName(e), RoleName(employee.m_state.m_employeeType), employee.m_state.m_level);
                }
                for (int i = list.childCount - 1; i >= 0; i--)
                {
                    Object.DestroyImmediate(list.GetChild(i).gameObject);
                }
                foreach (Perk perk in new List<Perk>(perks))
                {
                    Perk current = perk;
                    RectTransform row = Controls.Row(list, 26f);
                    Controls.Label(row, PerkLabel(current.m_perk.Entry) + (current.m_hidden ? Strings.Get("STF_HIDDEN") : ""), 14);
                    if (!current.m_perk.Entry.NotRemovable)
                    {
                        Controls.Button(row, Strings.Get("STF_REMOVE"), 90f, () => StaffCheats.RemovePerk(shown, current));
                    }
                }
                if (e != null && perks.Count == 0)
                {
                    Controls.Label(Controls.Row(list, 22f), Strings.Get("STF_NO_PERKS"), 14, FontStyle.Italic, -1f, Controls.TextMuted);
                }
                addable.Clear();
                addable.AddRange(StaffCheats.AddablePerks(e));
                selector.Refresh();
                CheatsWindow.Refit();
            };
        }

        // ------------------------------------------------------------ agência

        private static void BuildAgency(RectTransform page)
        {
            Controls.Section(page, Strings.Get("STF_AGENCY"));
            RectTransform row = Controls.Row(page);
            Controls.Switch(row, StaffCheats.FreeAgency.Value, on => StaffCheats.FreeAgency.Value = on);
            Controls.Label(row, Strings.Get("STF_FREE_AGENCY"), 15);
        }

        // ------------------------------------------------------------ contratação

        private static void BuildHiring(RectTransform page, System.Action<string> report)
        {
            Controls.Section(page, Strings.Get("STF_HIRING"));
            Text department = Controls.Label(Controls.Row(page, 22f), "", 14, FontStyle.Bold);

            List<StaffCheats.Role> roles = new List<StaffCheats.Role>();
            RectTransform roleRow = Controls.Row(page);
            Controls.Label(roleRow, Strings.Get("STF_ROLE"), 15, FontStyle.Normal, 80f);
            var roleSelector = new Controls.Selector(roleRow, 300f, () => roles.Count, i => RoleName(roles[i].Type));

            int level = 3;
            RectTransform levelRow = Controls.Row(page);
            Controls.Label(levelRow, Strings.Get("STF_LEVEL"), 15, FontStyle.Normal, 80f);
            Controls.Choice(levelRow, new[] { "1", "2", "3", "4", "5" }, level - 1, 44f, i => level = i + 1);

            Shift shift = Shift.DAY;
            RectTransform shiftRow = Controls.Row(page);
            Controls.Label(shiftRow, Strings.Get("STF_SHIFT"), 15, FontStyle.Normal, 80f);
            Controls.Choice(shiftRow, new[] { Strings.Get("STF_DAY"), Strings.Get("STF_NIGHT") }, 0, 90f, i => shift = i == 0 ? Shift.DAY : Shift.NIGHT);

            var chosen = new List<GameDBPerk>();
            List<GameDBPerk> addable = new List<GameDBPerk>();
            Text chosenText = null;
            System.Action refreshChosen = () =>
            {
                var sb = new StringBuilder();
                foreach (GameDBPerk perk in chosen)
                {
                    sb.Append(sb.Length == 0 ? "" : ", ").Append(StaffCheats.Name(perk));
                }
                chosenText.text = Strings.Format("STF_EXTRA_PERKS", sb.Length == 0 ? Strings.Get("STF_NONE") : sb.ToString());
            };
            RectTransform perkRow = Controls.Row(page);
            var perkSelector = new Controls.Selector(perkRow, 250f, () => addable.Count, i => PerkLabel(addable[i]));
            Controls.Button(perkRow, "+", 40f, () =>
            {
                if (addable.Count > 0 && !chosen.Contains(addable[perkSelector.Index]))
                {
                    chosen.Add(addable[perkSelector.Index]);
                    refreshChosen();
                }
            });
            Controls.Button(perkRow, Strings.Get("STF_CLEAR"), 70f, () =>
            {
                chosen.Clear();
                refreshChosen();
            });
            chosenText = Controls.Label(Controls.Row(page, 22f), "", 14);
            refreshChosen();

            bool clearNegative = true;
            RectTransform negativeRow = Controls.Row(page);
            Controls.Switch(negativeRow, clearNegative, on => clearNegative = on);
            Controls.Label(negativeRow, Strings.Get("STF_NO_NEGATIVE"), 15);

            Controls.Button(Controls.Row(page), Strings.Get("STF_HIRE"), 160f, () =>
            {
                Department active = StaffCheats.ActiveDepartment();
                StaffCheats.Role role = roles.Count > 0 ? roles[roleSelector.Index] : null;
                report(StaffCheats.Hire(active, role, level, shift, new List<GameDBPerk>(chosen), clearNegative));
            });

            // Cargos e traços acompanham o departamento ativo do jogo (o escolhido na barra de departamentos).
            Department shownDepartment = null;
            int shownRoleIndex = -1;
            page.gameObject.AddComponent<LiveUpdate>().Tick += () =>
            {
                Department active = StaffCheats.ActiveDepartment();
                if (active != shownDepartment)
                {
                    shownDepartment = active;
                    department.text = active == null ? Strings.Get("STF_NO_DEPARTMENT")
                        : Strings.Format("STF_DEPARTMENT", StringTable.GetInstance().GetLocalizedText(active.GetDepartmentType()));
                    roles.Clear();
                    roles.AddRange(StaffCheats.Roles(active));
                    roleSelector.Refresh();
                    shownRoleIndex = -1;
                }
                if (roleSelector.Index != shownRoleIndex)
                {
                    shownRoleIndex = roleSelector.Index;
                    addable.Clear();
                    if (roles.Count > 0 && roles[roleSelector.Index].Candidates.Count > 0)
                    {
                        addable.AddRange(StaffCheats.AddablePerks(roles[roleSelector.Index].Candidates[0]));
                    }
                    perkSelector.Refresh();
                }
            };
        }

        private static string PerkLabel(GameDBPerk perk)
        {
            string sign = perk.PerkType == PerkType.POSITIVE ? "+ " : perk.PerkType == PerkType.NEGATIVE ? "− " : "";
            return sign + StaffCheats.Name(perk);
        }

        public static string RoleName(LopitalTypes type)
        {
            string key = "ROLE_" + type;
            string text = Strings.Get(key);
            return text == key ? type.ToString() : text;
        }
    }
}
