using System;
using System.IO;
using System.Text;
using BepInEx;
using UnityEngine;
using UnityEngine.UI;

namespace TrentiniCheats.UI
{
    /// <summary>Ferramentas para montar interface reaproveitando sprites, fontes e objetos do jogo.</summary>
    internal static class GameUi
    {
        public const int IconButtonBase = 1024; // IconManager.ICON_BUTTON: quadrado de botão vazio

        private static Sprite _slicedButton;
        private static Material _whiteGlyph;

        public static Sprite Icon(int index)
        {
            return IconManager.Instance != null ? IconManager.Instance.GetIcon(index) : null;
        }

        /// <summary>
        /// O quadrado de botão do jogo (ícone 1024) como sprite fatiado (9-slice), para esticar
        /// na largura sem deformar os cantos nem a sombra.
        /// </summary>
        public static Sprite SlicedButton()
        {
            if (_slicedButton == null)
            {
                Sprite source = Icon(IconButtonBase);
                if (source == null)
                {
                    return null;
                }
                _slicedButton = Sprite.Create(source.texture, source.rect, new Vector2(0.5f, 0.5f),
                    source.pixelsPerUnit * 2.5f, 0, SpriteMeshType.FullRect, new Vector4(14f, 14f, 14f, 14f));
                _slicedButton.name = "TrentiniCheats.SlicedButton";
            }
            return _slicedButton;
        }

        /// <summary>
        /// Material que desenha só o formato (alfa) da textura, na cor do Graphic.
        /// Serve para obter a versão branca de um glifo escuro do atlas, que não é legível.
        /// </summary>
        public static Material WhiteGlyphMaterial()
        {
            if (_whiteGlyph == null)
            {
                Shader shader = Shader.Find("GUI/Text Shader");
                if (shader != null)
                {
                    _whiteGlyph = new Material(shader) { name = "TrentiniCheats.WhiteGlyph" };
                }
            }
            return _whiteGlyph;
        }

        public static RectTransform CreateRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        public static void Stretch(RectTransform rect, float inset = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = new Vector2(inset, inset);
            rect.offsetMax = new Vector2(-inset, -inset);
        }

        public static Text CreateText(string name, Transform parent, Font font, int size, FontStyle style, Color color, TextAnchor anchor)
        {
            RectTransform rect = CreateRect(name, parent);
            var text = rect.gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.fontStyle = style;
            text.color = color;
            text.alignment = anchor;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        /// <summary>Destrói o objeto se ele estiver dentro de <paramref name="root"/> (nunca toca no resto da cena).</summary>
        public static void DestroyIfChild(GameObject go, Transform root)
        {
            if (go != null && go.transform != root && go.transform.IsChildOf(root))
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        public static Rect WorldRect(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        // ---------- Diagnóstico: grava a hierarquia da interface ----------

        public static void Dump(string title, Transform root, int maxDepth = 12)
        {
            if (Plugin.DumpUi == null || !Plugin.DumpUi.Value || root == null)
            {
                return;
            }
            try
            {
                var sb = new StringBuilder();
                sb.AppendLine("==== " + title + " (" + DateTime.Now.ToString("HH:mm:ss") + ")");
                DumpNode(sb, root, 0, maxDepth);
                File.AppendAllText(Path.Combine(Paths.BepInExRootPath, "TrentiniCheats_ui.txt"), sb.ToString(), Encoding.UTF8);
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Falha ao despejar a interface: " + e.Message);
            }
        }

        private static void DumpNode(StringBuilder sb, Transform node, int depth, int maxDepth)
        {
            sb.Append(' ', depth * 2).Append(node.gameObject.activeSelf ? "+ " : "- ").Append(node.name);
            var rect = node as RectTransform;
            if (rect != null)
            {
                sb.AppendFormat(" pos=({0:0},{1:0}) size=({2:0},{3:0}) anchors=({4:0.##},{5:0.##})-({6:0.##},{7:0.##}) pivot=({8:0.##},{9:0.##})",
                    rect.anchoredPosition.x, rect.anchoredPosition.y, rect.sizeDelta.x, rect.sizeDelta.y,
                    rect.anchorMin.x, rect.anchorMin.y, rect.anchorMax.x, rect.anchorMax.y, rect.pivot.x, rect.pivot.y);
            }
            sb.Append(" [");
            foreach (Component c in node.GetComponents<Component>())
            {
                if (c == null || c is Transform)
                {
                    continue;
                }
                sb.Append(c.GetType().Name);
                var text = c as Text;
                if (text != null)
                {
                    sb.AppendFormat("(\"{0}\" {1} {2}pt {3})", text.text.Replace("\n", "\\n"), text.font != null ? text.font.name : "?", text.fontSize, text.fontStyle);
                }
                var image = c as Image;
                if (image != null)
                {
                    sb.AppendFormat("({0} {1} {2})", image.sprite != null ? image.sprite.name : "null", image.type, image.color);
                }
                var icon = c as IconButtonController;
                if (icon != null)
                {
                    sb.AppendFormat("(icon={0}/{1})", icon.m_iconIndex, icon.m_iconIndexInactive);
                }
                sb.Append(' ');
            }
            sb.AppendLine("]");
            if (depth >= maxDepth)
            {
                return;
            }
            for (int i = 0; i < node.childCount; i++)
            {
                DumpNode(sb, node.GetChild(i), depth + 1, maxDepth);
            }
        }
    }
}
