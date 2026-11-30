using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TrentiniCheats.UI
{
    /// <summary>
    /// Janela de cheats: clone da janela de Estatísticas (HospitalManagementPanelController),
    /// com o conteúdo trocado pelas abas do mod.
    /// </summary>
    internal static class CheatsWindow
    {
        private const string ObjectName = "TrentiniCheats.Window";
        private const int HeaderIcon = 494;
        private const float ContentHeight = 420f;
        private const float BottomMargin = 28f;
        private const float MaxContentHeight = 760f;
        private static readonly Color InactiveBase = Color.white;
        private static readonly Color ActiveBase = new Color(0.33f, 0.33f, 0.33f);

        private sealed class Tab
        {
            public string TitleKey;
            public int Stage;
            public Action<RectTransform> Builder; // monta a página; null = aviso de etapa futura
            public int IconInactive; // par nativo claro/escuro...
            public int IconActive;
            public int Glyph = -1;   // ...ou glifo sobre o quadrado vazio (quando o jogo não tem o par)
            public GameObject Button;
            public Image Base;
            public Image GlyphImage;
            public GameObject Page;       // raiz com rolagem (é ela que liga/desliga)
            public RectTransform Inner;   // coluna com os controles (é ela que se mede)
        }

        private static readonly Tab[] Tabs =
        {
            new Tab { TitleKey = "TAB_UNSTUCK", Stage = 4, Builder = Pages.UnstuckPage.Build, IconInactive = 34, IconActive = 33 },
            new Tab { TitleKey = "TAB_STAFF", Stage = 5, Builder = Pages.StaffPage.Build, IconInactive = 241, IconActive = 242 },
            new Tab { TitleKey = "TAB_PATIENTS", Stage = 3, Builder = Pages.PatientsPage.Build, Glyph = 184 },
            new Tab { TitleKey = "TAB_ECONOMY", Stage = 2, Builder = Pages.EconomyPage.Build, IconInactive = 228, IconActive = 229 },
            new Tab { TitleKey = "TAB_BUILDING", Stage = 5, Builder = Pages.BuildingPage.Build, IconInactive = 28, IconActive = 27 },
            new Tab { TitleKey = "TAB_DIAGNOSIS", Stage = 5, Builder = Pages.DiagnosisPage.Build, IconInactive = 273, IconActive = 272 },
            new Tab { TitleKey = "TAB_NEEDS", Stage = 5, Builder = Pages.NeedsPage.Build, Glyph = 639 },
            // v1.1
            new Tab { TitleKey = "TAB_HOSPITAL", Stage = 1, Builder = Pages.HospitalPage.Build, IconInactive = 26, IconActive = 25 },
            new Tab { TitleKey = "TAB_DLCS", Stage = 3, Builder = Pages.DlcPage.Build, Glyph = 42 },
            new Tab { TitleKey = "TAB_DEBUG", Stage = 4, Builder = Pages.DebugPage.Build, IconInactive = 30, IconActive = 29 },
        };

        private static GameObject _root;
        private static Text _title;
        private static Text _subtitle;
        private static RectTransform _content;
        private static int _activeTab;
        private static Font _font;

        public static void Toggle()
        {
            bool created = false;
            if (_root == null)
            {
                if (!Create())
                {
                    return;
                }
                created = true;
            }
            bool show = created || !_root.activeSelf;
            _root.SetActive(show);
            if (show)
            {
                SelectTab(_activeTab);
                _root.GetComponent<DraggablePanelController>()?.MoveToFront();
                UISoundManager.sm_instance?.PlaySoundEvent("SFX_UI_WINDOW_OPEN");
            }
            else
            {
                UISoundManager.sm_instance?.PlaySoundEvent("SFX_UI_WINDOW_CLOSED");
            }
        }

        /// <summary>Abre a janela (se fechada) já na aba pedida, pela chave do título (ex.: "TAB_HOSPITAL").</summary>
        public static void Show(string tabKey)
        {
            if (_root == null && !Create())
            {
                return;
            }
            int index = Array.FindIndex(Tabs, t => t.TitleKey == tabKey);
            if (index >= 0)
            {
                _activeTab = index;
            }
            if (!_root.activeSelf)
            {
                _root.SetActive(true);
                UISoundManager.sm_instance?.PlaySoundEvent("SFX_UI_WINDOW_OPEN");
            }
            SelectTab(_activeTab);
            _root.GetComponent<DraggablePanelController>()?.MoveToFront();
        }

        private static bool Create()
        {
            MainPanelController main = MainPanelController.sm_instance;
            GameObject source = main != null ? main.m_panelHospitalManagement : null;
            if (source == null)
            {
                Plugin.Log.LogWarning("Janela de Estatísticas não encontrada; não há como montar a janela de cheats.");
                return false;
            }

            GameUi.Dump("Janela de Estatísticas (original)", source.transform, 6);

            // O HospitalManagementPanelController destrói cópias no Awake. Clonando com a
            // original desativada, o clone nasce desativado e o Awake não roda antes da limpeza.
            bool wasActive = source.activeSelf;
            source.SetActive(false);
            GameObject clone;
            try
            {
                clone = UnityEngine.Object.Instantiate(source, source.transform.parent, false);
            }
            finally
            {
                source.SetActive(wasActive);
            }
            clone.name = ObjectName;

            try
            {
                Build(clone);
            }
            catch
            {
                UnityEngine.Object.DestroyImmediate(clone);
                throw;
            }
            _root = clone;
            // Entra na lista de painéis que bloqueiam o mouse, como as janelas do jogo; sem isso
            // o clique atravessa a janela e seleciona quem estiver no mapa atrás dela.
            MapEditorUIController ui = MapEditorUIController.Instance;
            if (ui != null && ui.m_panelsBlockingInput != null && !ui.m_panelsBlockingInput.Contains(clone))
            {
                ui.m_panelsBlockingInput.Add(clone);
            }
            GameUi.Dump("Janela de cheats (montada)", clone.transform, 6);
            Plugin.Log.LogInfo("Janela de cheats montada.");
            return true;
        }

        private static void Build(GameObject clone)
        {
            Transform root = clone.transform;
            var hm = clone.GetComponent<HospitalManagementPanelController>();

            // Molde do conteúdo: mesma âncora/largura das abas originais (layout do UpdateSize).
            var contentTemplate = (RectTransform)hm.m_tabDepartments.transform;
            Vector2 anchorMin = contentTemplate.anchorMin, anchorMax = contentTemplate.anchorMax, pivot = contentTemplate.pivot;
            float contentWidth = contentTemplate.sizeDelta.x;

            // SelectedSheet (m_textCurrentSheet) é o título grande; HospitalName é a linha menor embaixo.
            _title = hm.m_textCurrentSheet.GetComponent<Text>();
            _subtitle = hm.m_textHospitalName.GetComponent<Text>();
            _font = _title.font;

            var tabButtons = new List<GameObject>
            {
                hm.m_tabButtonDepartments, hm.m_tabButtonInsurance, hm.m_tabButtonAmbulances,
                hm.m_tabButtonBudget, hm.m_tabButtonStatistics,
            };
            tabButtons.Sort((a, b) => a.transform.localPosition.x.CompareTo(b.transform.localPosition.x));

            GameObject closeButton = hm.m_closeButton;
            GameObject headerIcon = hm.m_icon;
            GameObject panel = hm.m_panel;

            // Remove o que é da janela de Estatísticas: conteúdo das abas e botões extras.
            foreach (GameObject go in new[]
            {
                hm.m_tabDepartments, hm.m_tabInsurance, hm.m_tabStatistics, hm.m_tabBudget, hm.m_tabAmbulances,
                hm.m_buttonPurchaseAmbulances, hm.m_controlAllDeliveredPatientsButton, hm.m_buttonEmployeesTable,
                hm.m_buttonPatientsTable, hm.m_techTreeButton, hm.m_nameHospitalButton, hm.m_nameHospitalPanel,
                hm.m_panelInsurance,
            })
            {
                GameUi.DestroyIfChild(go, root);
            }
            UnityEngine.Object.DestroyImmediate(hm);
            RemoveGameScripts(root);
            RemoveLeftovers(root);
            if (panel != null)
            {
                panel.SetActive(true);
            }

            // Cabeçalho.
            _title.text = Strings.Get("WINDOW_TITLE");
            SetHeaderIcon(headerIcon);
            closeButton.GetComponent<IconButtonController>().SetOnClickedDelegate(() =>
            {
                _root.SetActive(false);
                UISoundManager.sm_instance?.PlaySoundEvent("SFX_UI_WINDOW_CLOSED");
            });

            BuildTabButtons(tabButtons);

            // Área de conteúdo com uma página por aba.
            _content = GameUi.CreateRect("TrentiniCheats.Content", root);
            _content.anchorMin = anchorMin;
            _content.anchorMax = anchorMax;
            _content.pivot = pivot;
            _content.sizeDelta = new Vector2(contentWidth, ContentHeight);
            foreach (Tab tab in Tabs)
            {
                tab.Page = BuildPage(tab);
            }

            var rootRect = (RectTransform)root;
            rootRect.sizeDelta = new Vector2(rootRect.sizeDelta.x, ContentHeight + 155f);
            _content.anchoredPosition = new Vector2(0f, -ContentHeight / 2f - 165f);
        }

        /// <summary>
        /// Ícone grande do cabeçalho: a varinha do botão CHEATS. Na janela original ele é um botão
        /// ("Selecionar departamento"); aqui vira só imagem, sem clique nem tooltip.
        /// </summary>
        private static void SetHeaderIcon(GameObject headerIcon)
        {
            if (headerIcon == null)
            {
                return;
            }
            IconButtonController button = headerIcon.GetComponentInChildren<IconButtonController>(true);
            Image image = button != null ? button.GetComponent<Image>() : headerIcon.GetComponentInChildren<Image>(true);
            Sprite wand = GameUi.CheatsIcon();
            if (button != null)
            {
                UnityEngine.Object.DestroyImmediate(button);
                Button unityButton = image != null ? image.GetComponent<Button>() : null;
                if (unityButton != null)
                {
                    UnityEngine.Object.DestroyImmediate(unityButton);
                }
            }
            if (image == null)
            {
                return;
            }
            image.raycastTarget = false;
            if (wand != null)
            {
                image.sprite = wand;
                image.preserveAspect = true;
                image.color = Color.white;
            }
            else
            {
                image.sprite = GameUi.Icon(HeaderIcon);
            }
        }

        /// <summary>
        /// Tira os scripts do jogo que vieram com o clone (atualizavam números e textos da
        /// janela original), mantendo só os de botão e de janela arrastável.
        /// </summary>
        private static void RemoveGameScripts(Transform root)
        {
            Type keepButton = typeof(IconButtonController), keepDrag = typeof(DraggablePanelController), keepClose = typeof(ClosablePanelController);
            var gameAssembly = keepButton.Assembly;
            foreach (MonoBehaviour behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (behaviour == null)
                {
                    continue;
                }
                Type type = behaviour.GetType();
                if (type.Assembly == gameAssembly && type != keepButton && type != keepDrag && type != keepClose)
                {
                    Plugin.Log.LogDebug("Removendo do clone: " + type.Name + " em " + behaviour.name);
                    UnityEngine.Object.DestroyImmediate(behaviour);
                }
            }
        }

        /// <summary>Restos invisíveis da janela original (setas de tutorial, painel de departamentos).</summary>
        private static void RemoveLeftovers(Transform root)
        {
            var doomed = new List<GameObject>();
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t != root && (t.name.StartsWith("Tutorial", StringComparison.Ordinal) || t.name == "DepartmentPanel" || t.name == "SelectDepartmentPanel"))
                {
                    doomed.Add(t.gameObject);
                }
            }
            foreach (GameObject go in doomed)
            {
                if (go != null)
                {
                    UnityEngine.Object.DestroyImmediate(go);
                }
            }
        }

        private static void BuildTabButtons(List<GameObject> existing)
        {
            float spacing = existing.Count > 1
                ? existing[1].transform.localPosition.x - existing[0].transform.localPosition.x
                : 44f;
            GameObject last = existing[existing.Count - 1];
            while (existing.Count < Tabs.Length)
            {
                GameObject extra = UnityEngine.Object.Instantiate(last, last.transform.parent, false);
                extra.transform.localPosition = last.transform.localPosition + new Vector3(spacing, 0f, 0f);
                existing.Add(extra);
                last = extra;
            }

            for (int i = 0; i < Tabs.Length; i++)
            {
                Tab tab = Tabs[i];
                int index = i;
                tab.Button = existing[i];
                tab.Button.name = "TrentiniCheats.Tab." + tab.TitleKey;
                var icon = tab.Button.GetComponent<IconButtonController>();
                icon.RemoveOnClickDelegate();
                icon.SetOnClickedDelegate(() => SelectTab(index));
                icon.SetTextLocID(Strings.Get(tab.TitleKey), directText: true);
                tab.Base = tab.Button.GetComponentInChildren<Image>(true);

                if (tab.Glyph >= 0)
                {
                    tab.IconInactive = tab.IconActive = GameUi.IconButtonBase;
                    Transform parent = tab.Base != null ? tab.Base.transform : tab.Button.transform;
                    RectTransform glyphRect = GameUi.CreateRect("Glyph", parent);
                    GameUi.Stretch(glyphRect, 4f);
                    tab.GlyphImage = glyphRect.gameObject.AddComponent<Image>();
                    tab.GlyphImage.sprite = GameUi.Icon(tab.Glyph);
                    tab.GlyphImage.preserveAspect = true;
                    tab.GlyphImage.raycastTarget = false;
                }
            }
            // Desfaz cliques que o clone possa ter herdado de abas extras.
            for (int i = Tabs.Length; i < existing.Count; i++)
            {
                existing[i].SetActive(false);
            }
        }

        private static GameObject BuildPage(Tab tab)
        {
            Controls.Font = _font;
            RectTransform scroll = Controls.ScrollArea("Page." + tab.TitleKey, _content, out RectTransform page);
            tab.Inner = page;
            if (tab.Builder != null)
            {
                try
                {
                    tab.Builder(page);
                }
                catch (Exception e)
                {
                    Plugin.Log.LogError("Falha ao montar a aba " + tab.TitleKey + ": " + e);
                }
            }
            else
            {
                Text text = Controls.Label(Controls.Row(page, 120f), Strings.Format("PLACEHOLDER", tab.Stage), 18, FontStyle.Normal, -1f, Controls.TextMuted);
                text.alignment = TextAnchor.MiddleCenter;
            }
            scroll.gameObject.SetActive(false);
            return scroll.gameObject;
        }

        /// <summary>Reajusta a altura da janela à aba ativa (para páginas que mostram/escondem linhas).</summary>
        public static void Refit()
        {
            if (_root != null && _root.activeSelf)
            {
                FitToPage(Tabs[_activeTab].Inner);
            }
        }

        /// <summary>
        /// Ajusta a altura da janela ao conteúdo da aba, com a mesma conta do jogo
        /// (HospitalManagementPanelController.UpdateSize: altura + 155, conteúdo em −altura/2 − 165).
        /// </summary>
        private static void FitToPage(RectTransform rect)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
            // Acima de MaxContentHeight a aba rola (roda do mouse ou barra à direita).
            float height = Mathf.Clamp(LayoutUtility.GetPreferredHeight(rect), 140f, MaxContentHeight);
            _content.sizeDelta = new Vector2(_content.sizeDelta.x, height);
            _content.anchoredPosition = new Vector2(0f, -height / 2f - 165f);
            var rootRect = (RectTransform)_root.transform;
            // +155 é a conta do jogo, mas ela deixa o conteúdo ~10 abaixo da borda; BottomMargin dá respiro.
            rootRect.sizeDelta = new Vector2(rootRect.sizeDelta.x, height + 155f + BottomMargin);
            LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
        }

        private static void SelectTab(int index)
        {
            _activeTab = index;
            for (int i = 0; i < Tabs.Length; i++)
            {
                Tab tab = Tabs[i];
                bool active = i == index;
                tab.Page.SetActive(active);
                var icon = tab.Button.GetComponent<IconButtonController>();
                icon.SetIcon(active ? tab.IconActive : tab.IconInactive);
                if (tab.GlyphImage != null)
                {
                    // Ativa: quadrado escurecido com glifo branco, imitando os pares nativos.
                    tab.Base.color = active ? ActiveBase : InactiveBase;
                    tab.GlyphImage.material = active ? GameUi.WhiteGlyphMaterial() : null;
                    tab.GlyphImage.color = Color.white;
                }
            }
            _subtitle.text = Strings.Get(Tabs[index].TitleKey);
            FitToPage(Tabs[index].Inner);
        }
    }
}
