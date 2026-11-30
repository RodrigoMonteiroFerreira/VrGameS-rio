using System;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace MenteAtiva
{
    public enum TextRole { Normal, Dim, OnAccent, OnSecondary, Title }
    public enum ButtonRole { Primary, Secondary, Success, Danger, Neutral }

    /// <summary>
    /// Fábrica de interfaces World Space com tema acessível (letras grandes, alto contraste,
    /// botões grandes). Todos os canvases ficam preparados para rato (Editor) e para os
    /// raios dos controladores do XR Interaction Toolkit, se o pacote estiver instalado.
    /// </summary>
    public static class WorldUI
    {
        /// <summary>1000 píxeis de canvas = 1 metro.</summary>
        public const float PixelScale = 0.001f;

        public static class Theme
        {
            public static Color Background, Panel, Text, TextDim, Accent, AccentText, Secondary, SecondaryText,
                Success, Danger, Neutral, Disabled, Outline;
            public static float TextScale = 1.15f;
            public static bool HighContrast = true;
            public static event Action Changed;

            static Theme() { SetPalette(true); }

            public static void Apply(AccessibilitySettings s)
            {
                if (s == null) return;
                TextScale = s.textScale;
                SetPalette(s.highContrast);
                Changed?.Invoke();
            }

            private static void SetPalette(bool high)
            {
                HighContrast = high;
                if (high)
                {
                    Background = new Color(0.06f, 0.09f, 0.18f, 0.97f);
                    Panel = new Color(0.10f, 0.14f, 0.26f, 1f);
                    Text = Color.white;
                    TextDim = new Color(0.85f, 0.88f, 0.95f);
                    Accent = new Color(1f, 0.80f, 0.20f);      // amarelo forte
                    AccentText = new Color(0.05f, 0.05f, 0.08f);
                    Secondary = new Color(0.30f, 0.62f, 1f);
                    SecondaryText = new Color(0.02f, 0.05f, 0.12f);
                    Success = new Color(0.35f, 0.85f, 0.45f);
                    Danger = new Color(1f, 0.55f, 0.45f);
                    Neutral = new Color(0.82f, 0.85f, 0.92f);
                    Disabled = new Color(0.35f, 0.38f, 0.45f);
                    Outline = Color.white;
                }
                else
                {
                    Background = new Color(1f, 0.96f, 0.89f, 0.97f);
                    Panel = new Color(0.98f, 0.92f, 0.80f, 1f);
                    Text = new Color(0.16f, 0.12f, 0.10f);
                    TextDim = new Color(0.35f, 0.30f, 0.26f);
                    Accent = new Color(0.96f, 0.62f, 0.25f);
                    AccentText = new Color(0.12f, 0.08f, 0.05f);
                    Secondary = new Color(0.45f, 0.65f, 0.85f);
                    SecondaryText = new Color(0.06f, 0.08f, 0.12f);
                    Success = new Color(0.45f, 0.75f, 0.45f);
                    Danger = new Color(0.90f, 0.50f, 0.42f);
                    Neutral = new Color(0.90f, 0.86f, 0.78f);
                    Disabled = new Color(0.75f, 0.72f, 0.68f);
                    Outline = new Color(0.25f, 0.2f, 0.15f);
                }
            }

            public static Color ForText(TextRole role)
            {
                switch (role)
                {
                    case TextRole.Dim: return TextDim;
                    case TextRole.OnAccent: return AccentText;
                    case TextRole.OnSecondary: return SecondaryText;
                    case TextRole.Title: return Accent;
                    default: return Text;
                }
            }

            public static Color ForButton(ButtonRole role)
            {
                switch (role)
                {
                    case ButtonRole.Secondary: return Secondary;
                    case ButtonRole.Success: return Success;
                    case ButtonRole.Danger: return Danger;
                    case ButtonRole.Neutral: return Neutral;
                    default: return Accent;
                }
            }

            public static TextRole TextRoleFor(ButtonRole role) =>
                role == ButtonRole.Primary ? TextRole.OnAccent : TextRole.OnSecondary;
        }

        private static Type _trackedRaycasterType;
        private static bool _searchedRaycaster;

        // ------------------------------------------------------------------ canvases

        public static Canvas CreateCanvas(string name, Transform parent, Vector2 sizePx, Vector3 localPos, Quaternion localRot, bool background = true)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = LayerMask.NameToLayer("UI") >= 0 ? LayerMask.NameToLayer("UI") : 0;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.sizeDelta = sizePx;
            rt.localPosition = localPos;
            rt.localRotation = localRot;
            rt.localScale = Vector3.one * PixelScale;

            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.dynamicPixelsPerUnit = 2f;
            ConfigureForXR(canvas);

            if (background)
            {
                var img = go.AddComponent<Image>();
                img.color = Theme.Background;
                go.AddComponent<ThemedGraphic>().role = ThemedGraphic.Role.Background;
            }
            return canvas;
        }

        /// <summary>Adiciona os raycasters necessários (rato e controladores XR).</summary>
        public static void ConfigureForXR(Canvas canvas)
        {
            if (canvas.GetComponent<GraphicRaycaster>() == null) canvas.gameObject.AddComponent<GraphicRaycaster>();
            if (!_searchedRaycaster)
            {
                _searchedRaycaster = true;
                _trackedRaycasterType = Type.GetType(
                    "UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster, Unity.XR.Interaction.Toolkit");
            }
            if (_trackedRaycasterType != null && canvas.GetComponent(_trackedRaycasterType) == null)
                canvas.gameObject.AddComponent(_trackedRaycasterType);
            if (canvas.worldCamera == null) canvas.worldCamera = Camera.main;
        }

        public static RectTransform CreateRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent != null ? parent.gameObject.layer : 0;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.localScale = Vector3.one;
            return rt;
        }

        public static void Stretch(RectTransform rt, float padding = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(padding, padding);
            rt.offsetMax = new Vector2(-padding, -padding);
        }

        public static Image CreatePanel(string name, Transform parent, Color? color = null)
        {
            var rt = CreateRect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color ?? Theme.Panel;
            if (color == null) rt.gameObject.AddComponent<ThemedGraphic>().role = ThemedGraphic.Role.Panel;
            return img;
        }

        // ------------------------------------------------------------------ texto

        public static TextMeshProUGUI CreateText(Transform parent, string text, float size, TextAlignmentOptions align = TextAlignmentOptions.Center, TextRole role = TextRole.Normal)
        {
            var rt = CreateRect("Texto", parent);
            var tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.alignment = align;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.raycastTarget = false;
            var themed = rt.gameObject.AddComponent<ThemedText>();
            themed.baseSize = size;
            themed.role = role;
            themed.Refresh();
            return tmp;
        }

        // ------------------------------------------------------------------ botões

        public static Button CreateButton(Transform parent, string label, UnityAction onClick, float fontSize = 46f,
            float height = 120f, ButtonRole role = ButtonRole.Primary, float width = -1f)
        {
            var rt = CreateRect("Botao_" + label, parent);
            var img = rt.gameObject.AddComponent<Image>();
            var button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = img;
            if (onClick != null) button.onClick.AddListener(onClick);

            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.minHeight = height;
            le.preferredHeight = height;
            if (width > 0) { le.preferredWidth = width; le.minWidth = width; }
            rt.sizeDelta = new Vector2(width > 0 ? width : 400f, height);

            var outline = rt.gameObject.AddComponent<Outline>();
            outline.effectDistance = new Vector2(4f, -4f);
            outline.effectColor = new Color(0f, 0f, 0f, 0.35f);

            var text = CreateText(rt, label, fontSize, TextAlignmentOptions.Center, Theme.TextRoleFor(role));
            Stretch(text.rectTransform, 12f);
            text.fontStyle = FontStyles.Bold;
            text.enableAutoSizing = true;
            text.fontSizeMin = fontSize * 0.55f;

            var themed = rt.gameObject.AddComponent<ThemedButton>();
            themed.role = role;
            themed.Refresh();
            return button;
        }

        public static void SetButtonLabel(Button b, string label)
        {
            var t = b.GetComponentInChildren<TextMeshProUGUI>();
            if (t != null) t.text = label;
        }

        public static void SetButtonRole(Button b, ButtonRole role)
        {
            var themed = b.GetComponent<ThemedButton>();
            if (themed == null) return;
            themed.role = role;
            themed.Refresh();
            var text = b.GetComponentInChildren<ThemedText>();
            if (text != null) { text.role = Theme.TextRoleFor(role); text.Refresh(); }
        }

        // ------------------------------------------------------------------ layouts

        public static VerticalLayoutGroup AddVertical(GameObject go, float spacing = 20f, int padding = 30, TextAnchor align = TextAnchor.UpperCenter)
        {
            var v = go.AddComponent<VerticalLayoutGroup>();
            v.spacing = spacing;
            v.padding = new RectOffset(padding, padding, padding, padding);
            v.childAlignment = align;
            v.childControlWidth = true;
            v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
            return v;
        }

        public static HorizontalLayoutGroup AddHorizontal(GameObject go, float spacing = 20f, int padding = 0, TextAnchor align = TextAnchor.MiddleCenter)
        {
            var h = go.AddComponent<HorizontalLayoutGroup>();
            h.spacing = spacing;
            h.padding = new RectOffset(padding, padding, padding, padding);
            h.childAlignment = align;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = true;
            h.childForceExpandHeight = true;
            return h;
        }

        public static GridLayoutGroup AddGrid(GameObject go, Vector2 cell, Vector2 spacing, int columns)
        {
            var g = go.AddComponent<GridLayoutGroup>();
            g.cellSize = cell;
            g.spacing = spacing;
            g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            g.constraintCount = columns;
            g.childAlignment = TextAnchor.MiddleCenter;
            return g;
        }

        public static LayoutElement Layout(Component c, float preferredHeight = -1f, float flexibleHeight = -1f, float preferredWidth = -1f)
        {
            var le = c.GetComponent<LayoutElement>() ?? c.gameObject.AddComponent<LayoutElement>();
            if (preferredHeight >= 0) { le.preferredHeight = preferredHeight; le.minHeight = preferredHeight; }
            // por omissão não cresce (evita botões esticados quando sobra espaço no painel)
            le.flexibleHeight = flexibleHeight >= 0 ? flexibleHeight : 0f;
            if (preferredWidth >= 0) le.preferredWidth = preferredWidth;
            return le;
        }

        public static void ClearChildren(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--)
            {
                var child = t.GetChild(i).gameObject;
                child.SetActive(false);
                UnityEngine.Object.Destroy(child);
            }
        }
    }

    // ---------------------------------------------------------------------- componentes de tema

    /// <summary>Texto que reage ao tamanho de letra e ao contraste escolhidos.</summary>
    public class ThemedText : MonoBehaviour
    {
        public float baseSize = 40f;
        public TextRole role = TextRole.Normal;
        public bool overrideColor;
        private TMP_Text _text;

        private void OnEnable() { WorldUI.Theme.Changed += Refresh; Refresh(); }
        private void OnDisable() { WorldUI.Theme.Changed -= Refresh; }

        public void Refresh()
        {
            if (_text == null) _text = GetComponent<TMP_Text>();
            if (_text == null) return;
            float size = baseSize * WorldUI.Theme.TextScale;
            _text.fontSize = size;
            _text.fontSizeMax = size;
            if (!overrideColor) _text.color = WorldUI.Theme.ForText(role);
        }
    }

    public class ThemedButton : MonoBehaviour
    {
        public ButtonRole role = ButtonRole.Primary;
        private Button _button;

        private void OnEnable() { WorldUI.Theme.Changed += Refresh; Refresh(); }
        private void OnDisable() { WorldUI.Theme.Changed -= Refresh; }

        public void Refresh()
        {
            if (_button == null) _button = GetComponent<Button>();
            if (_button == null) return;
            var baseColor = WorldUI.Theme.ForButton(role);
            var cb = _button.colors;
            cb.normalColor = baseColor;
            cb.highlightedColor = Color.Lerp(baseColor, Color.white, 0.35f);
            cb.selectedColor = baseColor;
            cb.pressedColor = Color.Lerp(baseColor, Color.black, 0.25f);
            cb.disabledColor = WorldUI.Theme.Disabled;
            cb.colorMultiplier = 1f;
            cb.fadeDuration = 0.08f;
            _button.colors = cb;
            var img = _button.targetGraphic as Image;
            if (img != null) img.color = Color.white; // a cor vem do ColorBlock
        }
    }

    public class ThemedGraphic : MonoBehaviour
    {
        public enum Role { Background, Panel }
        public Role role = Role.Panel;

        private void OnEnable() { WorldUI.Theme.Changed += Refresh; Refresh(); }
        private void OnDisable() { WorldUI.Theme.Changed -= Refresh; }

        public void Refresh()
        {
            var g = GetComponent<Graphic>();
            if (g == null) return;
            g.color = role == Role.Background ? WorldUI.Theme.Background : WorldUI.Theme.Panel;
        }
    }

    /// <summary>Roda o objeto para ficar virado para a câmara (legendas, etiquetas).</summary>
    public class FaceCamera : MonoBehaviour
    {
        public bool yawOnly = true;

        private void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 dir = transform.position - cam.transform.position;
            if (yawOnly) dir.y = 0f;
            if (dir.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(dir);
        }
    }
}
