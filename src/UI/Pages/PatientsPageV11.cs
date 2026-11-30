using System.Collections.Generic;
using GLib;
using Lopital;
using TrentiniCheats.Cheats;
using UnityEngine;
using UnityEngine.UI;

namespace TrentiniCheats.UI.Pages
{
    /// <summary>Complementos da aba Pacientes na v1.1.</summary>
    internal static class PatientsPageV11
    {
        private const int MaxResults = 6;
        private static readonly int[] CountPresets = { 1, 5, 10 };
        private static readonly int[] VictimPresets = { 5, 10, 20 };

        public static void Build(RectTransform page)
        {
            Text status = null;
            System.Action<string> report = message => status.text = message ?? "";

            BuildCare(page, report);
            BuildSpecific(page, report);
            BuildMassCasualty(page);
            BuildClear(page, report);

            status = Controls.Label(Controls.Row(page, 22f), "", 14, FontStyle.Italic, -1f, Controls.TextMuted);
        }

        // ------------------------------------------------------------ curar

        private static void BuildCare(RectTransform page, System.Action<string> report)
        {
            Controls.Section(page, Strings.Get("PAT_CARE"));
            Text who = Controls.Label(Controls.Row(page, 22f), "", 15, FontStyle.Bold);
            RectTransform row = Controls.Row(page);
            Controls.Button(row, Strings.Get("PAT_CURE_SELECTED"), 200f, () => report(PatientCare.Cure(Unstuck.SelectedCharacter())));

            List<Entity> critical = null;
            Confirm confirm = null;
            Controls.Button(row, Strings.Get("PAT_CURE_CRITICAL"), 220f, () =>
            {
                critical = PatientCare.CriticalPatients();
                if (critical.Count == 0)
                {
                    report(Strings.Get("PAT_NO_CRITICAL"));
                    return;
                }
                confirm.Ask(Strings.Format("PAT_CRITICAL_FOUND", critical.Count));
            });
            confirm = new Confirm(page, () => report(Strings.Format("PAT_CRITICAL_DONE", PatientCare.CureCritical(critical))));

            page.gameObject.AddComponent<LiveUpdate>().Tick += () =>
            {
                Entity e = Unstuck.SelectedCharacter();
                who.text = Unstuck.IsPatient(e) ? Unstuck.DisplayName(e) : Strings.Get("DIA_SELECT_PATIENT");
            };
        }

        // ------------------------------------------------------------ diagnóstico específico

        private static void BuildSpecific(RectTransform page, System.Action<string> report)
        {
            Controls.Section(page, Strings.Get("PAT_SPECIFIC"));
            RectTransform searchRow = Controls.Row(page);
            Controls.Label(searchRow, Strings.Get("PAT_SEARCH"), 15, FontStyle.Normal, 80f);
            InputField search = Controls.Field(searchRow, -1f, Strings.Get("PAT_SEARCH_HINT"));

            RectTransform results = GameUi.CreateRect("Results", page);
            var column = results.gameObject.AddComponent<VerticalLayoutGroup>();
            column.spacing = 3f;
            column.childControlWidth = true;
            column.childControlHeight = true;
            column.childForceExpandWidth = true;
            column.childForceExpandHeight = false;

            PatientCare.ConditionEntry chosen = null;
            Text chosenText = Controls.Label(Controls.Row(page, 36f), "", 14, FontStyle.Bold);
            chosenText.alignment = TextAnchor.UpperLeft;

            System.Action refreshChosen = () =>
            {
                if (chosen == null)
                {
                    chosenText.text = Strings.Get("PAT_PICK_CONDITION");
                    chosenText.color = Controls.TextDark;
                    return;
                }
                bool treatable = PatientSpawner.InGame && TreatableDiagnoses.Snapshot().IsTreatable(chosen.Condition);
                chosenText.text = Strings.Format("PAT_CHOSEN", chosen.Name, chosen.Department)
                    + "\n" + Strings.Get(treatable ? "PAT_TREATABLE_HERE" : "PAT_NOT_TREATABLE_HERE");
                chosenText.color = treatable ? Controls.TextDark : new Color(0.75f, 0.35f, 0.1f);
            };

            System.Action rebuild = null;
            rebuild = () =>
            {
                for (int i = results.childCount - 1; i >= 0; i--)
                {
                    Object.DestroyImmediate(results.GetChild(i).gameObject);
                }
                foreach (PatientCare.ConditionEntry entry in PatientCare.Search(search.text, MaxResults))
                {
                    PatientCare.ConditionEntry current = entry;
                    Button button = Controls.Button(Controls.Row(results, 26f), entry.Name + (entry.Department.Length > 0 ? "  —  " + entry.Department : ""), -1f, () =>
                    {
                        chosen = current;
                        refreshChosen();
                        rebuild();
                    });
                    Text label = button.GetComponentInChildren<Text>();
                    label.alignment = TextAnchor.MiddleLeft;
                    label.fontStyle = FontStyle.Normal;
                    label.fontSize = 13;
                    label.rectTransform.offsetMin = new Vector2(8f, 0f);
                    LayoutElement element = button.GetComponent<LayoutElement>();
                    element.flexibleWidth = 1f;
                    if (chosen != null && chosen.Condition == entry.Condition)
                    {
                        button.targetGraphic.color = new Color(0.33f, 0.33f, 0.33f);
                        label.color = Color.white;
                    }
                }
                CheatsWindow.Refit();
            };
            search.onValueChanged.AddListener(_ => rebuild());

            RectTransform countRow = Controls.Row(page);
            Controls.Label(countRow, Strings.Get("PAT_AMOUNT_LABEL"), 15, FontStyle.Normal, 96f);
            System.Action<int> spawn = count =>
            {
                if (chosen == null)
                {
                    report(Strings.Get("PAT_PICK_CONDITION"));
                    return;
                }
                PatientSpawner.Request(count, PatientSpawner.Mode.Value, chosen.Condition, simultaneous: false);
                report(PatientSpawner.Status);
            };
            foreach (int preset in CountPresets)
            {
                int count = preset;
                Controls.Button(countRow, count.ToString(), 50f, () => spawn(count));
            }
            InputField amount = Controls.Field(countRow, 64f, "20");
            Controls.Button(countRow, Strings.Get("PAT_SPAWN_BUTTON"), 90f, () =>
            {
                int count;
                if (int.TryParse(amount.text.Trim(), out count) && count > 0 && count <= 500)
                {
                    spawn(count);
                }
            });
            Controls.Label(Controls.Row(page, 20f), Strings.Get("PAT_SPECIFIC_HINT"), 13, FontStyle.Italic, -1f, Controls.TextMuted);

            bool built = false;
            page.gameObject.AddComponent<LiveUpdate>().Tick += () =>
            {
                // A lista do banco só existe depois de carregar a partida: monta na primeira vez que a aba aparece.
                if (!built && Database.Instance != null && Database.Instance.Loaded)
                {
                    built = true;
                    refreshChosen();
                    rebuild();
                }
            };
        }

        // ------------------------------------------------------------ múltiplas vítimas

        private static void BuildMassCasualty(RectTransform page)
        {
            Controls.Section(page, Strings.Get("PAT_MASS"));
            RectTransform row = Controls.Row(page);
            Controls.Label(row, Strings.Get("PAT_VICTIMS"), 15, FontStyle.Normal, 96f);
            foreach (int preset in VictimPresets)
            {
                int count = preset;
                Controls.Button(row, count.ToString(), 60f, () => PatientSpawner.Request(count, ArrivalMode.Ambulance, null, simultaneous: true));
            }
            Text status = Controls.Label(Controls.Row(page, 22f), "", 14, FontStyle.Bold);
            Controls.Label(Controls.Row(page, 20f), Strings.Get("PAT_MASS_HINT"), 13, FontStyle.Italic, -1f, Controls.TextMuted);
            page.gameObject.AddComponent<LiveUpdate>().Tick += () => status.text = PatientSpawner.Status;
        }

        // ------------------------------------------------------------ limpar hospital

        private static void BuildClear(RectTransform page, System.Action<string> report)
        {
            Controls.Section(page, Strings.Get("PAT_CLEAR"));
            Confirm second = null;
            Confirm first = null;
            Controls.Button(Controls.Row(page), Strings.Get("PAT_CLEAR_BUTTON"), 220f, () =>
            {
                int count = PatientCare.PatientsInside().Count;
                if (count == 0)
                {
                    report(Strings.Get("PAT_CLEAR_EMPTY"));
                    return;
                }
                first.Ask(Strings.Format("PAT_CLEAR_ASK1", count));
            });
            first = new Confirm(page, () => second.Ask(Strings.Get("PAT_CLEAR_ASK2")));
            second = new Confirm(page, () => report(Strings.Format("PAT_CLEAR_DONE", PatientCare.ClearHospital())));
        }

        /// <summary>Linha de confirmação escondida: mensagem + Confirmar + Cancelar.</summary>
        internal sealed class Confirm
        {
            private readonly RectTransform _row;
            private readonly Text _text;

            public Confirm(RectTransform page, System.Action onConfirm)
            {
                _row = Controls.Row(page, 30f);
                _text = Controls.Label(_row, "", 14, FontStyle.Bold, -1f, new Color(0.75f, 0.2f, 0.2f));
                Controls.Button(_row, Strings.Get("PAT_CONFIRM"), 100f, () =>
                {
                    Hide();
                    onConfirm();
                });
                Controls.Button(_row, Strings.Get("UNS_CANCEL"), 90f, Hide);
                _row.gameObject.SetActive(false);
            }

            public void Ask(string message)
            {
                _text.text = message;
                _row.gameObject.SetActive(true);
                CheatsWindow.Refit();
            }

            private void Hide()
            {
                _row.gameObject.SetActive(false);
                CheatsWindow.Refit();
            }
        }
    }
}
