using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TrentiniCheats.UI
{
    /// <summary>
    /// Controles da janela no estilo do jogo: cabeçalho de seção cinza-escuro, botões com o
    /// quadrado do jogo, campo numérico e interruptor deslizante verde/vermelho.
    /// Tudo empilhado com LayoutGroups: cada página é uma coluna, cada linha é uma fileira.
    /// </summary>
    internal static class Controls
    {
        public static readonly Color TextDark = new Color(0.25f, 0.25f, 0.25f);
        public static readonly Color TextMuted = new Color(0.45f, 0.45f, 0.45f);
        public static readonly Color HeaderGray = new Color(0.302f, 0.302f, 0.302f, 0.94f);

        public static Font Font;

        public static RectTransform Page(string name, Transform parent)
        {
            RectTransform page = GameUi.CreateRect(name, parent);
            GameUi.Stretch(page);
            var column = page.gameObject.AddComponent<VerticalLayoutGroup>();
            column.padding = new RectOffset(12, 12, 4, 14);
            column.spacing = 7f;
            column.childAlignment = TextAnchor.UpperLeft;
            column.childControlWidth = true;
            column.childControlHeight = true;
            column.childForceExpandWidth = true;
            column.childForceExpandHeight = false;
            return page;
        }

        /// <summary>
        /// Página com rolagem: a coluna de controles (devolvida em <paramref name="page"/>) cresce com o
        /// conteúdo; se passar da altura da janela, rola com a roda do mouse ou pela barra fina à direita.
        /// </summary>
        public static RectTransform ScrollArea(string name, Transform parent, out RectTransform page)
        {
            RectTransform root = GameUi.CreateRect(name, parent);
            GameUi.Stretch(root);
            var scroll = root.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.inertia = false;
            scroll.scrollSensitivity = 40f;

            RectTransform viewport = GameUi.CreateRect("Viewport", root);
            GameUi.Stretch(viewport);
            viewport.offsetMax = new Vector2(-10f, 0f);
            viewport.gameObject.AddComponent<Image>().color = new Color(1f, 1f, 1f, 0f); // recebe a roda do mouse
            viewport.gameObject.AddComponent<RectMask2D>();

            page = Page(name + ".Inner", viewport);
            page.anchorMin = new Vector2(0f, 1f);
            page.anchorMax = new Vector2(1f, 1f);
            page.pivot = new Vector2(0.5f, 1f);
            page.offsetMin = Vector2.zero;
            page.offsetMax = Vector2.zero;
            page.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            RectTransform bar = GameUi.CreateRect("Scrollbar", root);
            bar.anchorMin = new Vector2(1f, 0f);
            bar.anchorMax = new Vector2(1f, 1f);
            bar.pivot = new Vector2(1f, 0.5f);
            bar.sizeDelta = new Vector2(8f, 0f);
            bar.anchoredPosition = Vector2.zero;
            bar.gameObject.AddComponent<Image>().color = new Color(0.85f, 0.85f, 0.85f);
            RectTransform handleArea = GameUi.CreateRect("HandleArea", bar);
            GameUi.Stretch(handleArea);
            RectTransform handle = GameUi.CreateRect("Handle", handleArea);
            GameUi.Stretch(handle);
            var handleImage = handle.gameObject.AddComponent<Image>();
            handleImage.color = new Color(0.45f, 0.45f, 0.45f);
            var scrollbar = bar.gameObject.AddComponent<Scrollbar>();
            scrollbar.handleRect = handle;
            scrollbar.targetGraphic = handleImage;
            scrollbar.direction = Scrollbar.Direction.BottomToTop;

            scroll.viewport = viewport;
            scroll.content = page;
            scroll.verticalScrollbar = scrollbar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            return root;
        }

        /// <summary>Faixa cinza-escura com título branco, como "Pacientes" na janela de Estatísticas.</summary>
        public static void Section(Transform page, string title)
        {
            RectTransform bar = GameUi.CreateRect("Section", page);
            bar.gameObject.AddComponent<Image>().color = HeaderGray;
            Size(bar, -1f, 34f);
            Text text = GameUi.CreateText("Title", bar, Font, 19, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft);
            GameUi.Stretch(text.rectTransform);
            text.rectTransform.offsetMin = new Vector2(12f, 0f);
            text.rectTransform.offsetMax = new Vector2(-8f, 0f);
            // Título comprido não pode vazar da faixa: diminui a fonte até caber numa linha.
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 12;
            text.resizeTextMaxSize = 19;
            text.text = title;
        }

        public static RectTransform Row(Transform page, float height = 30f)
        {
            RectTransform row = GameUi.CreateRect("Row", page);
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 6f;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            Size(row, -1f, height);
            return row;
        }

        public static Text Label(Transform parent, string text, int size = 15, FontStyle style = FontStyle.Normal, float width = -1f, Color? color = null)
        {
            Text label = GameUi.CreateText("Label", parent, Font, size, style, color ?? TextDark, TextAnchor.MiddleLeft);
            label.text = text;
            LayoutElement element = Size(label.rectTransform, width, -1f);
            if (width < 0f)
            {
                element.flexibleWidth = 1f;
            }
            return label;
        }

        /// <summary>Botão com o quadrado do jogo esticado e texto escuro em negrito.</summary>
        public static Button Button(Transform parent, string text, float width, Action onClick)
        {
            RectTransform rect = GameUi.CreateRect("Button", parent);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = GameUi.SlicedButton();
            image.type = Image.Type.Sliced;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            ColorBlock colors = button.colors;
            colors.highlightedColor = new Color(0.88f, 0.88f, 0.88f);
            colors.pressedColor = new Color(0.7f, 0.7f, 0.7f);
            button.colors = colors;
            button.onClick.AddListener(() =>
            {
                PlayClick();
                try
                {
                    onClick();
                }
                catch (Exception e)
                {
                    Plugin.Log.LogError("Falha no botão \"" + text + "\": " + e);
                }
            });
            Size(rect, width, 30f);

            Text label = GameUi.CreateText("Text", rect, Font, 14, FontStyle.Bold, TextDark, TextAnchor.MiddleCenter);
            GameUi.Stretch(label.rectTransform);
            label.text = text;
            return button;
        }

        /// <summary>Campo de texto curto. Enquanto tem foco, o jogo ignora os atalhos de teclado.</summary>
        public static InputField Field(Transform parent, float width, string placeholder, Action<string> onSubmit = null)
        {
            RectTransform rect = GameUi.CreateRect("Field", parent);
            rect.gameObject.SetActive(false); // configura tudo antes do OnEnable do InputField
            var background = rect.gameObject.AddComponent<Image>();
            background.color = Color.white;
            var outline = rect.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.55f, 0.55f, 0.55f);
            outline.effectDistance = new Vector2(1f, -1f);

            Text text = GameUi.CreateText("Text", rect, Font, 15, FontStyle.Normal, TextDark, TextAnchor.MiddleLeft);
            GameUi.Stretch(text.rectTransform);
            text.rectTransform.offsetMin = new Vector2(7f, 0f);
            text.rectTransform.offsetMax = new Vector2(-7f, 0f);
            text.supportRichText = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;

            Text hint = GameUi.CreateText("Placeholder", rect, Font, 15, FontStyle.Italic, new Color(0.6f, 0.6f, 0.6f), TextAnchor.MiddleLeft);
            GameUi.Stretch(hint.rectTransform);
            hint.rectTransform.offsetMin = new Vector2(7f, 0f);
            hint.text = placeholder;

            var field = rect.gameObject.AddComponent<InputField>();
            field.textComponent = text;
            field.placeholder = hint;
            field.targetGraphic = background;
            field.characterLimit = 16;
            field.lineType = InputField.LineType.SingleLine;
            if (onSubmit != null)
            {
                field.onEndEdit.AddListener(value =>
                {
                    if (Input.GetKey(KeyCode.Return) || Input.GetKey(KeyCode.KeypadEnter))
                    {
                        onSubmit(value);
                    }
                });
            }
            TextInputGuard.Register(field);
            LayoutElement element = Size(rect, width, 30f);
            if (width < 0f)
            {
                element.flexibleWidth = 1f;
                element.minWidth = 80f;
            }
            rect.gameObject.SetActive(true);
            return field;
        }

        public static ToggleSwitch Switch(Transform parent, bool value, Action<bool> onChanged)
        {
            RectTransform rect = GameUi.CreateRect("Switch", parent);
            Size(rect, 52f, 26f);
            var track = rect.gameObject.AddComponent<Image>();
            track.sprite = GameUi.PillSprite();

            RectTransform knob = GameUi.CreateRect("Knob", rect);
            knob.anchorMin = knob.anchorMax = new Vector2(0.5f, 0.5f);
            knob.sizeDelta = new Vector2(22f, 22f);
            var knobImage = knob.gameObject.AddComponent<Image>();
            knobImage.sprite = GameUi.KnobSprite();
            knobImage.raycastTarget = false;

            var toggle = rect.gameObject.AddComponent<ToggleSwitch>();
            toggle.Init(track, knob, value, onChanged);
            return toggle;
        }

        /// <summary>Controle deslizante: trilho cinza, parte preenchida verde e bolinha branca.</summary>
        public static Slider Slider(Transform parent, float min, float max, float value, bool wholeNumbers, Action<float> onChanged)
        {
            RectTransform rect = GameUi.CreateRect("Slider", parent);
            rect.gameObject.SetActive(false);
            LayoutElement element = Size(rect, -1f, 26f);
            element.flexibleWidth = 1f;
            element.minWidth = 120f;

            RectTransform track = GameUi.CreateRect("Track", rect);
            track.anchorMin = new Vector2(0f, 0.5f);
            track.anchorMax = new Vector2(1f, 0.5f);
            track.sizeDelta = new Vector2(-22f, 8f);
            var trackImage = track.gameObject.AddComponent<Image>();
            trackImage.sprite = GameUi.PillSprite();
            trackImage.color = new Color(0.78f, 0.78f, 0.78f);

            RectTransform fillArea = GameUi.CreateRect("FillArea", rect);
            fillArea.anchorMin = new Vector2(0f, 0.5f);
            fillArea.anchorMax = new Vector2(1f, 0.5f);
            fillArea.sizeDelta = new Vector2(-22f, 8f);
            RectTransform fill = GameUi.CreateRect("Fill", fillArea);
            GameUi.Stretch(fill);
            var fillImage = fill.gameObject.AddComponent<Image>();
            fillImage.sprite = GameUi.PillSprite();
            fillImage.color = new Color(0.20f, 0.78f, 0.40f);
            fillImage.raycastTarget = false;

            RectTransform handleArea = GameUi.CreateRect("HandleArea", rect);
            GameUi.Stretch(handleArea);
            handleArea.offsetMin = new Vector2(11f, 0f);
            handleArea.offsetMax = new Vector2(-11f, 0f);
            RectTransform handle = GameUi.CreateRect("Handle", handleArea);
            handle.sizeDelta = new Vector2(22f, 0f);
            var handleImage = handle.gameObject.AddComponent<Image>();
            handleImage.sprite = GameUi.KnobSprite();
            handleImage.preserveAspect = true;

            var slider = rect.gameObject.AddComponent<Slider>();
            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.targetGraphic = handleImage;
            slider.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
            slider.minValue = min;
            slider.maxValue = max;
            slider.wholeNumbers = wholeNumbers;
            slider.value = value;
            slider.onValueChanged.AddListener(v =>
            {
                try
                {
                    onChanged(v);
                }
                catch (Exception e)
                {
                    Plugin.Log.LogError("Falha no controle deslizante: " + e);
                }
            });
            rect.gameObject.SetActive(true);
            return slider;
        }

        /// <summary>
        /// Seletor "◀ texto ▶" para listas que mudam (cargos, traços). A lista é lida de novo a
        /// cada clique, então pode depender do que está selecionado no jogo.
        /// </summary>
        public sealed class Selector
        {
            private readonly Func<int> _count;
            private readonly Func<int, string> _label;
            private readonly Text _text;
            public int Index;

            public Selector(Transform parent, float width, Func<int> count, Func<int, string> label)
            {
                _count = count;
                _label = label;
                Button(parent, "<", 30f, () => Move(-1));
                RectTransform box = GameUi.CreateRect("SelectorBox", parent);
                box.gameObject.AddComponent<Image>().color = new Color(0.93f, 0.93f, 0.93f);
                Size(box, width, 30f);
                _text = GameUi.CreateText("Text", box, Font, 14, FontStyle.Normal, TextDark, TextAnchor.MiddleCenter);
                GameUi.Stretch(_text.rectTransform, 3f);
                _text.resizeTextForBestFit = true;
                _text.resizeTextMinSize = 10;
                _text.resizeTextMaxSize = 14;
                Button(parent, ">", 30f, () => Move(1));
                Refresh();
            }

            private void Move(int delta)
            {
                int count = _count();
                Index = count == 0 ? 0 : ((Index + delta) % count + count) % count;
                Refresh();
            }

            public void Refresh()
            {
                int count = _count();
                if (Index >= count)
                {
                    Index = 0;
                }
                _text.text = count == 0 ? "—" : _label(Index);
            }
        }

        /// <summary>Grupo de opções exclusivas; a escolhida fica escura, como a aba ativa.</summary>
        public static void Choice(Transform parent, string[] labels, int selected, float width, Action<int> onSelected)
        {
            var buttons = new Button[labels.Length];
            Action<int> paint = index =>
            {
                for (int i = 0; i < buttons.Length; i++)
                {
                    bool on = i == index;
                    buttons[i].targetGraphic.color = on ? new Color(0.33f, 0.33f, 0.33f) : Color.white;
                    buttons[i].GetComponentInChildren<Text>().color = on ? Color.white : TextDark;
                }
            };
            for (int i = 0; i < labels.Length; i++)
            {
                int index = i;
                buttons[i] = Button(parent, labels[i], width, () =>
                {
                    paint(index);
                    onSelected(index);
                });
            }
            paint(selected);
        }

        public static LayoutElement Size(RectTransform rect, float width, float height)
        {
            var element = rect.gameObject.GetComponent<LayoutElement>() ?? rect.gameObject.AddComponent<LayoutElement>();
            if (width >= 0f)
            {
                element.preferredWidth = width;
                element.minWidth = width;
            }
            if (height >= 0f)
            {
                element.preferredHeight = height;
                element.minHeight = height;
            }
            return element;
        }

        public static void PlayClick()
        {
            if (UISoundManager.sm_instance == null)
            {
                return;
            }
            MainPanelController main = MainPanelController.sm_instance;
            var zoom = main != null && main.m_zoomInButton != null ? main.m_zoomInButton.GetComponent<IconButtonController>() : null;
            if (zoom != null && !string.IsNullOrEmpty(zoom.m_soundEventDatabaseID))
            {
                UISoundManager.sm_instance.PlaySoundEvent(zoom.m_soundEventDatabaseID);
            }
        }
    }

    /// <summary>Interruptor deslizante: verde com a bolinha à direita = ligado; vermelho à esquerda = desligado.</summary>
    internal class ToggleSwitch : MonoBehaviour, IPointerDownHandler, IPointerClickHandler
    {
        private static readonly Color On = new Color(0.20f, 0.78f, 0.40f);
        private static readonly Color Off = new Color(0.90f, 0.32f, 0.25f);
        private const float Travel = 13f;

        private Image _track;
        private RectTransform _knob;
        private Action<bool> _changed;
        private float _position;

        public bool Value { get; private set; }

        public void Init(Image track, RectTransform knob, bool value, Action<bool> changed)
        {
            _track = track;
            _knob = knob;
            _changed = changed;
            Set(value, instant: true);
        }

        public void Set(bool value, bool instant = false)
        {
            Value = value;
            if (instant)
            {
                _position = value ? 1f : 0f;
                Apply();
            }
        }

        // Sem isto o "botão pressionado" vai para a janela (arrastável) e o Unity não entrega o clique aqui.
        public void OnPointerDown(PointerEventData eventData)
        {
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left)
            {
                return;
            }
            Value = !Value;
            Controls.PlayClick();
            try
            {
                _changed?.Invoke(Value);
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Falha no interruptor: " + e);
            }
        }

        private void Update()
        {
            float target = Value ? 1f : 0f;
            if (!Mathf.Approximately(_position, target))
            {
                _position = Mathf.MoveTowards(_position, target, Time.unscaledDeltaTime * 7f);
                Apply();
            }
        }

        private void Apply()
        {
            _knob.anchoredPosition = new Vector2(Mathf.Lerp(-Travel, Travel, _position), 0f);
            _track.color = Color.Lerp(Off, On, _position);
        }
    }

    /// <summary>Roda uma ação a cada frame enquanto o objeto estiver ativo (atualiza números da página).</summary>
    internal class LiveUpdate : MonoBehaviour
    {
        public Action Tick;

        private void Update()
        {
            try
            {
                Tick?.Invoke();
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Falha ao atualizar a página: " + e);
                Tick = null;
            }
        }
    }
}
