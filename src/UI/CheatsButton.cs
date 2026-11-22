using UnityEngine;
using UnityEngine.UI;

namespace TrentiniCheats.UI
{
    /// <summary>Botão CHEATS na barra inferior, clonado do botão de zoom da própria barra.</summary>
    internal static class CheatsButton
    {
        private const string ObjectName = "TrentiniCheats.Button";
        private const float Width = 84f;
        // Distância do centro do botão até a borda direita do MainPanel (onde começa o painel da lixeira).
        private const float RightOffset = 150f;

        private static GameObject _button;

        public static bool Exists => _button != null;

        /// <summary>
        /// Chamado a cada frame pelo plugin até dar certo: o botão precisa dos ícones do jogo,
        /// que o IconManager só termina de carregar depois do MainPanelController.Start.
        /// </summary>
        public static void TryCreate()
        {
            MainPanelController main = MainPanelController.sm_instance;
            if (main == null || main.m_zoomInButton == null || IconManager.Instance == null || !IconManager.Instance.m_initialized)
            {
                return;
            }

            Transform parent = main.m_zoomInButton.transform.parent; // "MainPanel"
            GameUi.Dump("Barra inferior", parent.parent != null ? parent.parent : parent, 4);

            GameObject button = Object.Instantiate(main.m_zoomInButton, parent, false);
            button.name = ObjectName;
            _button = button; // marca antes de montar: se falhar, não tenta de novo a cada frame
            try
            {
                Build(main, button);
                Plugin.Log.LogInfo("Botão CHEATS adicionado à barra inferior.");
            }
            catch
            {
                Object.Destroy(button);
                throw;
            }
        }

        private static void Build(MainPanelController main, GameObject button)
        {
            var rect = (RectTransform)button.transform;
            var template = (RectTransform)main.m_zoomInButton.transform;

            // Ancorado na borda direita do MainPanel, na mesma altura dos outros botões.
            rect.anchorMin = rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(-RightOffset, template.anchoredPosition.y);
            var layout = button.GetComponent<LayoutElement>() ?? button.AddComponent<LayoutElement>();
            layout.ignoreLayout = true;

            var icon = button.GetComponent<IconButtonController>();
            icon.m_iconIndex = -1; // impede o IconButtonController de pôr de volta o ícone da lupa
            icon.m_iconIndexInactive = -1;
            icon.SetTextLocID(Strings.Get("BUTTON_TOOLTIP"), directText: true);
            icon.SetOnClickedDelegate(CheatsWindow.Toggle);

            // Ícone próprio (varinha), do tamanho dos botões da barra. Sem o PNG, cai no botão de texto.
            Sprite sprite = GameUi.CheatsIcon();
            Image background = button.GetComponent<Image>();
            if (sprite != null)
            {
                rect.sizeDelta = template.sizeDelta;
                background.sprite = sprite;
                background.type = Image.Type.Simple;
                background.preserveAspect = true;
                background.color = Color.white;
                GameUi.Dump("Botão CHEATS", button.transform, 2);
                return;
            }

            // Plano B: o quadrado de botão do jogo (ícone 1024), fatiado e esticado, com o texto CHEATS.
            rect.sizeDelta = new Vector2(Width, template.sizeDelta.y);
            background.sprite = GameUi.SlicedButton();
            background.type = Image.Type.Sliced;
            background.preserveAspect = false;
            background.color = Color.white;

            Text label = GameUi.CreateText("Label", button.transform, FindBarFont(main), 14, FontStyle.Bold,
                new Color(0.25f, 0.25f, 0.25f), TextAnchor.MiddleCenter);
            GameUi.Stretch(label.rectTransform);
            label.text = Strings.Get("BUTTON_LABEL");

            GameUi.Dump("Botão CHEATS", button.transform, 2);
        }

        private static Font FindBarFont(MainPanelController main)
        {
            Text text = main.m_timeText != null ? main.m_timeText.GetComponentInChildren<Text>(true) : null;
            return text != null ? text.font : Resources.GetBuiltinResource<Font>("Arial.ttf");
        }
    }
}
