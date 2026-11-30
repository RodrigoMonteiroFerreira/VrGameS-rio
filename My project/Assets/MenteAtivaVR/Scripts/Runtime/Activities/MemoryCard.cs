using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MenteAtiva
{
    /// <summary>Cartão do jogo da memória (UI World Space, selecionável com raio XR ou rato).</summary>
    public class MemoryCard : MonoBehaviour
    {
        public string Symbol { get; private set; }
        public bool IsFaceUp { get; private set; }
        public bool IsMatched { get; private set; }

        private Image _face;
        private TextMeshProUGUI _label;
        private Button _button;
        private Outline _outline;
        private Color _frontColor;
        private Action<MemoryCard> _onClick;
        private bool _flipping;

        private static readonly Color BackColor = new Color(0.16f, 0.32f, 0.62f);
        private static readonly Color BackText = new Color(1f, 0.85f, 0.35f);
        private static readonly Color FrontText = new Color(0.08f, 0.08f, 0.12f);

        public static readonly Color[] Palette =
        {
            new Color(1.00f, 0.78f, 0.55f), new Color(0.62f, 0.86f, 0.62f), new Color(0.98f, 0.66f, 0.70f),
            new Color(0.62f, 0.80f, 0.98f), new Color(1.00f, 0.92f, 0.50f), new Color(0.80f, 0.70f, 0.95f),
            new Color(0.60f, 0.90f, 0.88f), new Color(0.95f, 0.75f, 0.92f), new Color(0.85f, 0.85f, 0.85f),
            new Color(0.95f, 0.85f, 0.70f), new Color(0.75f, 0.92f, 0.55f), new Color(0.70f, 0.78f, 0.90f),
            new Color(1.00f, 0.70f, 0.45f), new Color(0.72f, 0.95f, 0.75f), new Color(0.90f, 0.80f, 0.60f),
            new Color(0.80f, 0.90f, 1.00f)
        };

        public static MemoryCard Create(Transform parent, string symbol, Color frontColor, Action<MemoryCard> onClick)
        {
            var rt = WorldUI.CreateRect("Cartao_" + symbol, parent);
            var img = rt.gameObject.AddComponent<Image>();
            var button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = img;
            var colors = button.colors;
            colors.highlightedColor = new Color(1f, 1f, 0.85f);
            colors.pressedColor = new Color(0.85f, 0.85f, 0.85f);
            colors.disabledColor = Color.white;
            button.colors = colors;
            var outline = rt.gameObject.AddComponent<Outline>();
            outline.effectDistance = new Vector2(6, -6);
            outline.effectColor = new Color(0, 0, 0, 0.4f);

            var label = WorldUI.CreateText(rt, "?", 64, TextAlignmentOptions.Center);
            WorldUI.Stretch(label.rectTransform, 10);
            label.GetComponent<ThemedText>().overrideColor = true;
            label.fontStyle = FontStyles.Bold;
            label.enableAutoSizing = true;
            label.fontSizeMin = 30;

            var card = rt.gameObject.AddComponent<MemoryCard>();
            card._face = img;
            card._label = label;
            card._button = button;
            card._outline = outline;
            card.Symbol = symbol;
            card._frontColor = frontColor;
            card._onClick = onClick;
            button.onClick.AddListener(() => card._onClick?.Invoke(card));
            card.ApplyFace(false);
            return card;
        }

        private void ApplyFace(bool faceUp)
        {
            IsFaceUp = faceUp;
            if (faceUp)
            {
                _face.color = _frontColor;
                _label.text = Symbol;
                _label.color = FrontText;
            }
            else
            {
                _face.color = BackColor;
                _label.text = "?";
                _label.color = BackText;
            }
        }

        public void SetFaceInstant(bool faceUp) => ApplyFace(faceUp);

        public IEnumerator Flip(bool faceUp)
        {
            if (IsFaceUp == faceUp || _flipping) { ApplyFace(faceUp); yield break; }
            _flipping = true;
            float half = AccessibilityManager.ReducedMotion ? 0.01f : 0.15f;
            var t = transform;
            for (float e = 0; e < half; e += Time.deltaTime)
            {
                t.localScale = new Vector3(Mathf.Lerp(1f, 0f, e / half), 1f, 1f);
                yield return null;
            }
            ApplyFace(faceUp);
            for (float e = 0; e < half; e += Time.deltaTime)
            {
                t.localScale = new Vector3(Mathf.Lerp(0f, 1f, e / half), 1f, 1f);
                yield return null;
            }
            t.localScale = Vector3.one;
            _flipping = false;
        }

        public void SetInteractable(bool value) => _button.interactable = value && !IsMatched;

        public void SetMatched()
        {
            IsMatched = true;
            ApplyFace(true);
            _button.interactable = false;
            _outline.effectColor = new Color(0.1f, 0.6f, 0.2f, 1f);
            _outline.effectDistance = new Vector2(10, -10);
            StartCoroutine(Pulse());
        }

        public void ResetForNewRound()
        {
            IsMatched = false;
            _outline.effectColor = new Color(0, 0, 0, 0.4f);
            _outline.effectDistance = new Vector2(6, -6);
            ApplyFace(false);
        }

        public void SetHighlight(bool on)
        {
            if (IsMatched) return;
            _outline.effectColor = on ? new Color(1f, 0.85f, 0.1f, 1f) : new Color(0, 0, 0, 0.4f);
            _outline.effectDistance = on ? new Vector2(12, -12) : new Vector2(6, -6);
        }

        public IEnumerator Pulse(float scale = 1.12f, float duration = 0.35f)
        {
            if (AccessibilityManager.ReducedMotion) yield break;
            var t = transform;
            for (float e = 0; e < duration; e += Time.deltaTime)
            {
                float k = Mathf.Sin(e / duration * Mathf.PI);
                t.localScale = Vector3.one * Mathf.Lerp(1f, scale, k);
                yield return null;
            }
            t.localScale = Vector3.one;
        }

        public Vector3 WorldCenter
        {
            get
            {
                var rt = (RectTransform)transform;
                return rt.TransformPoint(rt.rect.center);
            }
        }
    }
}
