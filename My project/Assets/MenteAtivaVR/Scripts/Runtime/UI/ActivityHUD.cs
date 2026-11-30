using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MenteAtiva
{
    /// <summary>
    /// Barra de controlos sempre disponível: Repetir instrução, Ajuda, Silenciar e Pausa.
    /// Inclui um botão discreto "Prof." que só abre o painel profissional se for mantido
    /// premido durante alguns segundos (e depois pede PIN).
    /// </summary>
    public class ActivityHUD : MonoBehaviour
    {
        [SerializeField] private Transform anchor;
        [SerializeField] private float professionalHoldSeconds = 3f;

        public event Action OnRepeat;
        public event Action OnHelp;
        public event Action OnMute;
        public event Action OnPause;
        public event Action OnProfessional;

        private Canvas _canvas;
        private Button _help, _mute;
        private Coroutine _pulse;

        public void SetAnchor(Transform a) => anchor = a;

        public void Build()
        {
            if (_canvas != null) return;
            _canvas = WorldUI.CreateCanvas("BarraControlos", anchor != null ? anchor : transform, new Vector2(1200, 170), Vector3.zero, Quaternion.identity);
            var h = WorldUI.AddHorizontal(_canvas.gameObject, 18, 20);
            h.childForceExpandWidth = false;
            WorldUI.CreateButton(_canvas.transform, "Repetir", () => OnRepeat?.Invoke(), 44, 130, ButtonRole.Secondary, 250);
            _help = WorldUI.CreateButton(_canvas.transform, "Ajuda", () => OnHelp?.Invoke(), 44, 130, ButtonRole.Primary, 250);
            _mute = WorldUI.CreateButton(_canvas.transform, "Silenciar", () => OnMute?.Invoke(), 44, 130, ButtonRole.Neutral, 250);
            WorldUI.CreateButton(_canvas.transform, "Pausa", () => OnPause?.Invoke(), 44, 130, ButtonRole.Neutral, 250);

            var pro = WorldUI.CreateButton(_canvas.transform, "Prof.", null, 26, 80, ButtonRole.Neutral, 110);
            var colors = pro.colors;
            colors.normalColor = new Color(1, 1, 1, 0.25f);
            pro.colors = colors;
            Destroy(pro.GetComponent<ThemedButton>());
            var hold = pro.gameObject.AddComponent<HoldToActivate>();
            hold.holdSeconds = professionalHoldSeconds;
            hold.onActivated = () => OnProfessional?.Invoke();

            if (AccessibilityManager.Instance != null)
            {
                AccessibilityManager.Instance.OnSettingsChanged += s => RefreshMute();
                RefreshMute();
            }
        }

        public void SetVisible(bool v)
        {
            Build();
            _canvas.gameObject.SetActive(v);
        }

        public void SetHelpEnabled(bool enabled)
        {
            Build();
            _help.interactable = enabled;
        }

        public void RefreshMute()
        {
            if (_mute == null || AccessibilityManager.Instance == null) return;
            WorldUI.SetButtonLabel(_mute, AccessibilityManager.Instance.Settings.voiceEnabled ? "Silenciar" : "Ligar voz");
        }

        /// <summary>Faz o botão de ajuda pulsar para lembrar que existe (sem som, sem pressão).</summary>
        public void PulseHelp()
        {
            if (_help == null || !_help.interactable) return;
            if (_pulse != null) StopCoroutine(_pulse);
            _pulse = StartCoroutine(Pulse(_help.transform));
        }

        private IEnumerator Pulse(Transform t)
        {
            if (AccessibilityManager.ReducedMotion) yield break;
            for (int i = 0; i < 3; i++)
            {
                for (float e = 0; e < 0.5f; e += Time.unscaledDeltaTime)
                {
                    t.localScale = Vector3.one * (1f + 0.12f * Mathf.Sin(e / 0.5f * Mathf.PI));
                    yield return null;
                }
            }
            t.localScale = Vector3.one;
            _pulse = null;
        }
    }

    /// <summary>Botão que só ativa depois de mantido premido (protege o acesso profissional).</summary>
    public class HoldToActivate : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public float holdSeconds = 3f;
        public Action onActivated;
        private float _downTime = -1f;
        private bool _fired;

        public void OnPointerDown(PointerEventData e) { _downTime = Time.unscaledTime; _fired = false; }
        public void OnPointerUp(PointerEventData e) { _downTime = -1f; transform.localScale = Vector3.one; }
        public void OnPointerExit(PointerEventData e) { _downTime = -1f; transform.localScale = Vector3.one; }

        private void Update()
        {
            if (_downTime < 0f || _fired) return;
            float k = (Time.unscaledTime - _downTime) / holdSeconds;
            transform.localScale = Vector3.one * (1f + 0.15f * Mathf.Clamp01(k));
            if (k >= 1f)
            {
                _fired = true;
                _downTime = -1f;
                transform.localScale = Vector3.one;
                onActivated?.Invoke();
            }
        }
    }
}
