using TrentiniCheats.Cheats;
using UnityEngine;
using UnityEngine.UI;

namespace TrentiniCheats.UI.Pages
{
    /// <summary>Aba Depuração (v1.1, Etapa 4): ferramentas do jogo, sobreposições, validação, testes e contadores.</summary>
    internal static class DebugPage
    {
        public static void Build(RectTransform page)
        {
            Text status = null;
            System.Action<string> report = message => status.text = message ?? "";

            // Ferramentas de desenvolvedor do jogo
            Controls.Section(page, Strings.Get("DBG_DEV_TOOLS"));
            RectTransform toolsRow = Controls.Row(page);
            Controls.Switch(toolsRow, DebugCheats.DevTools.Value, on => DebugCheats.DevTools.Value = on);
            Controls.Label(toolsRow, Strings.Get("DBG_DEV_TOOLS_SWITCH"), 15);
            Controls.Button(Controls.Row(page), Strings.Get("DBG_OPEN_PANEL"), 200f, () => report(DebugCheats.OpenDevPanel()));
            Controls.Label(Controls.Row(page, 36f), Strings.Get("DBG_DEV_TOOLS_HINT"), 13, FontStyle.Italic, -1f, Controls.TextMuted).alignment = TextAnchor.UpperLeft;

            // Sobreposições no mapa
            Controls.Section(page, Strings.Get("DBG_OVERLAYS"));
            var switches = new ToggleSwitch[DebugCheats.Overlays.Length];
            for (int i = 0; i < DebugCheats.Overlays.Length; i++)
            {
                DebugCheats.Overlay overlay = DebugCheats.Overlays[i];
                RectTransform row = Controls.Row(page);
                switches[i] = Controls.Switch(row, DebugCheats.IsOn(overlay), on => DebugCheats.Set(overlay, on));
                Controls.Label(row, Strings.Get("DBG_OVERLAY_" + overlay), 15);
            }
            Controls.Label(Controls.Row(page, 20f), Strings.Get("DBG_OVERLAYS_HINT"), 13, FontStyle.Italic, -1f, Controls.TextMuted);

            // Manutenção
            Controls.Section(page, Strings.Get("DBG_MAINTENANCE"));
            Controls.Button(Controls.Row(page), Strings.Get("DBG_VALIDATE"), 200f, () => report(DebugCheats.ValidateHospital()));
            Controls.Label(Controls.Row(page, 36f), Strings.Get("DBG_VALIDATE_HINT"), 13, FontStyle.Italic, -1f, Controls.TextMuted).alignment = TextAnchor.UpperLeft;

            // Testes no paciente selecionado
            Controls.Section(page, Strings.Get("DBG_TESTS"));
            Text who = Controls.Label(Controls.Row(page, 22f), "", 14, FontStyle.Bold);
            RectTransform collapseRow = Controls.Row(page);
            Controls.Label(collapseRow, Strings.Get("DBG_COLLAPSE"), 15, FontStyle.Normal, 90f);
            Controls.Button(collapseRow, Strings.Get("DBG_COLLAPSE_LOW"), 90f, () => report(DebugCheats.Collapse(DebugCheats.CollapseLevel.Low)));
            Controls.Button(collapseRow, Strings.Get("DBG_COLLAPSE_MEDIUM"), 90f, () => report(DebugCheats.Collapse(DebugCheats.CollapseLevel.Medium)));
            Controls.Button(collapseRow, Strings.Get("DBG_COLLAPSE_HIGH"), 90f, () => report(DebugCheats.Collapse(DebugCheats.CollapseLevel.High)));
            Controls.Button(Controls.Row(page), Strings.Get("DBG_GO_TO_DOCTOR"), 200f, () => report(DebugCheats.SendToDoctor()));

            // Contadores
            Controls.Section(page, Strings.Get("DBG_COUNTERS"));
            Text counters = Controls.Label(Controls.Row(page, 44f), "", 14);
            counters.alignment = TextAnchor.UpperLeft;

            status = Controls.Label(Controls.Row(page, 22f), "", 14, FontStyle.Italic, -1f, Controls.TextMuted);

            float nextCheck = 0f;
            page.gameObject.AddComponent<LiveUpdate>().Tick += () =>
            {
                GLib.Entity selected = Unstuck.SelectedCharacter();
                bool isPatient = selected != null && selected.GetComponent<Lopital.BehaviorPatient>() != null;
                who.text = isPatient ? Unstuck.DisplayName(selected) : Strings.Get("DBG_SELECT_PATIENT");

                if (Time.unscaledTime < nextCheck)
                {
                    return;
                }
                nextCheck = Time.unscaledTime + 1f;
                // As flags podem mudar pelo painel do próprio jogo.
                for (int i = 0; i < switches.Length; i++)
                {
                    if (switches[i] != null && switches[i].Value != DebugCheats.IsOn(DebugCheats.Overlays[i]))
                    {
                        switches[i].Set(DebugCheats.IsOn(DebugCheats.Overlays[i]));
                    }
                }
                DebugCheats.Counters c = DebugCheats.Count();
                counters.text = c == null ? "" : Strings.Format("DBG_COUNTERS_TEXT", c.Characters, c.Patients, c.Mobile, c.Immobile, c.Helicopter);
            };
        }
    }
}
