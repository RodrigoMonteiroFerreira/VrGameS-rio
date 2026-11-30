using System;
using System.Collections;
using System.Collections.Generic;
using MenteAtiva.Speech;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MenteAtiva
{
    [Serializable]
    public class VoiceClipEntry
    {
        [TextArea(1, 2)] public string text;
        public AudioClip clip;
    }

    /// <summary>
    /// Voz do Professor Zé. Ordem de prioridade (tudo funciona sem internet):
    ///  1) Clip de áudio pré-gravado para a frase exata (lista no Inspector ou Resources/MenteAtiva/Voz).
    ///  2) TTS nativo do Android em pt-PT, se o dispositivo tiver motor e voz instalados.
    ///  3) Apenas legendas, com a boca animada e duração estimada.
    /// As legendas aparecem sempre que estão ativas nas preferências.
    /// O reconhecimento de voz é opcional e nunca grava áudio.
    /// </summary>
    public class AssistantVoiceController : MonoBehaviour
    {
        [Header("Áudio")]
        [SerializeField] private AudioSource audioSource;
        [Tooltip("Frases gravadas (ex.: por um ator de voz). Têm prioridade sobre o TTS.")]
        [SerializeField] private List<VoiceClipEntry> recordedLines = new List<VoiceClipEntry>();
        [Tooltip("Pasta em Resources com clips nomeados pela chave da frase (ver documentação).")]
        [SerializeField] private string resourcesFolder = "MenteAtiva/Voz";

        [Header("Legendas")]
        [SerializeField] private TextMeshProUGUI subtitleText;
        [SerializeField] private GameObject subtitleRoot;
        [Tooltip("Altura da legenda acima da origem do personagem (metros).")]
        [SerializeField] private float subtitleHeight = 2.0f;
        [Tooltip("Avanço da legenda em direção ao jogador, para não ficar escondida pela cabeça.")]
        [SerializeField] private float subtitleForward = 0.25f;

        [Header("Ritmo")]
        [Tooltip("Segundos por palavra quando não há áudio (antes de aplicar a velocidade de fala).")]
        [SerializeField] private float secondsPerWord = 0.42f;
        [SerializeField] private float pauseAfterLine = 0.35f;

        private ISpeechSynthesizer _tts;
        private ISpeechRecognizerService _recognizer;
        private Coroutine _speakRoutine;
        private float _mouthPhase;

        public bool IsSpeaking { get; private set; }
        public string LastLine { get; private set; }
        public string LastTag { get; private set; }
        public float MouthOpen { get; private set; }
        public event Action<string> OnLineStarted;
        public event Action OnLineFinished;

        public bool RecognitionAvailable => _recognizer != null && _recognizer.IsAvailable;
        public bool IsListening => _recognizer != null && _recognizer.IsListening;
        public bool TtsAvailable => _tts != null && _tts.IsReady;

        private static AccessibilitySettings Settings =>
            AccessibilityManager.Instance != null ? AccessibilityManager.Instance.Settings : new AccessibilitySettings();

        private void Awake()
        {
            if (audioSource == null)
            {
                audioSource = gameObject.AddComponent<AudioSource>();
                audioSource.spatialBlend = 0.6f;
                audioSource.playOnAwake = false;
            }
            if (subtitleText == null) BuildSubtitle();
            subtitleRoot.SetActive(false);

#if UNITY_ANDROID && !UNITY_EDITOR
            _tts = new AndroidTextToSpeech();
            _recognizer = new AndroidSpeechRecognizer();
#elif UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
            _recognizer = new WindowsDictationRecognizer();
#endif
        }

        private void BuildSubtitle()
        {
            var canvas = WorldUI.CreateCanvas("Legenda", transform, new Vector2(900, 240), new Vector3(0, subtitleHeight, subtitleForward), Quaternion.identity);
            canvas.sortingOrder = 10;
            canvas.gameObject.AddComponent<FaceCamera>();
            var layout = WorldUI.AddVertical(canvas.gameObject, 0, 24, TextAnchor.MiddleCenter);
            layout.childForceExpandHeight = true;
            var fitter = canvas.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            subtitleText = WorldUI.CreateText(canvas.transform, "", 44, TextAlignmentOptions.Center);
            subtitleRoot = canvas.gameObject;
        }

        private void Update()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            (_recognizer as AndroidSpeechRecognizer)?.Poll();
#endif
            UpdateMouth();
        }

        private void UpdateMouth()
        {
            float target = 0f;
            if (IsSpeaking)
            {
                if (audioSource.isPlaying)
                {
                    // amplitude real do clip
                    var data = new float[64];
                    audioSource.GetOutputData(data, 0);
                    float sum = 0f;
                    foreach (var s in data) sum += s * s;
                    target = Mathf.Clamp01(Mathf.Sqrt(sum / data.Length) * 8f);
                }
                else
                {
                    _mouthPhase += Time.deltaTime * 11f;
                    target = 0.25f + 0.45f * Mathf.Abs(Mathf.Sin(_mouthPhase)) * (0.6f + 0.4f * Mathf.PerlinNoise(_mouthPhase, 0.3f));
                }
            }
            MouthOpen = Mathf.Lerp(MouthOpen, target, Time.deltaTime * 18f);
        }

        /// <summary>Diz uma frase. Devolve uma corrotina que termina quando a frase acaba.</summary>
        public Coroutine Say(string text, string tag = null)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            if (_speakRoutine != null) StopSpeaking();
            _speakRoutine = StartCoroutine(SpeakRoutine(text, tag));
            return _speakRoutine;
        }

        public IEnumerator SayAndWait(string text, string tag = null)
        {
            var c = Say(text, tag);
            if (c != null) yield return c;
        }

        public void RepeatLast()
        {
            if (!string.IsNullOrEmpty(LastLine)) Say(LastLine, LastTag);
        }

        public void StopSpeaking()
        {
            if (_speakRoutine != null) StopCoroutine(_speakRoutine);
            _speakRoutine = null;
            audioSource.Stop();
            _tts?.Stop();
            IsSpeaking = false;
            subtitleRoot.SetActive(false);
        }

        private IEnumerator SpeakRoutine(string text, string tag)
        {
            LastLine = text;
            LastTag = tag;
            IsSpeaking = true;
            OnLineStarted?.Invoke(text);

            var settings = Settings;
            if (settings.subtitles)
            {
                subtitleRoot.SetActive(true);
                string label = string.IsNullOrEmpty(tag) ? "" : $"<color=#FFCC33><b>[{tag}]</b></color>  ";
                subtitleText.text = label + text;
            }

            float rate = Mathf.Max(0.5f, settings.speechRate);
            float estimate = Mathf.Max(1.6f, CountWords(text) * secondsPerWord / rate);
            bool voice = settings.voiceEnabled;

            AudioClip clip = voice ? FindClip(text) : null;
            if (clip != null)
            {
                audioSource.pitch = Mathf.Clamp(rate, 0.85f, 1.1f);
                audioSource.clip = clip;
                audioSource.Play();
                while (audioSource.isPlaying) yield return null;
            }
            else if (voice && _tts != null && _tts.IsReady)
            {
                _tts.Speak(text, rate);
                float t = 0f;
                // espera que o motor comece a falar (até 1.5 s) e depois que termine
                while (!_tts.IsSpeaking && t < 1.5f) { t += Time.unscaledDeltaTime; yield return null; }
                while (_tts.IsSpeaking && t < estimate * 3f + 5f) { t += Time.unscaledDeltaTime; yield return null; }
            }
            else
            {
                yield return new WaitForSecondsRealtime(estimate);
            }

            IsSpeaking = false;
            yield return new WaitForSecondsRealtime(pauseAfterLine);
            if (!IsSpeaking) subtitleRoot.SetActive(false);
            _speakRoutine = null;
            OnLineFinished?.Invoke();
        }

        private AudioClip FindClip(string text)
        {
            foreach (var e in recordedLines)
                if (e.clip != null && string.Equals(e.text?.Trim(), text.Trim(), StringComparison.OrdinalIgnoreCase))
                    return e.clip;
            if (!string.IsNullOrEmpty(resourcesFolder))
                return Resources.Load<AudioClip>($"{resourcesFolder}/{ClipKey(text)}");
            return null;
        }

        /// <summary>Nome de ficheiro esperado para uma frase em Resources (ex.: "muito_bem_estas_com...").</summary>
        public static string ClipKey(string text)
        {
            var sb = new System.Text.StringBuilder();
            string normalized = text.ToLowerInvariant().Normalize(System.Text.NormalizationForm.FormD);
            foreach (char c in normalized)
            {
                var cat = System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c);
                if (cat == System.Globalization.UnicodeCategory.NonSpacingMark) continue;
                if (char.IsLetterOrDigit(c)) sb.Append(c);
                else if (sb.Length > 0 && sb[sb.Length - 1] != '_') sb.Append('_');
                if (sb.Length >= 60) break;
            }
            return sb.ToString().Trim('_');
        }

        private static int CountWords(string text) =>
            text.Split(new[] { ' ', '\n' }, StringSplitOptions.RemoveEmptyEntries).Length;

        // ------------------------------------------------------------------ reconhecimento de voz

        public void Listen(Action<string> onResult, Action<string> onError)
        {
            if (!Settings.microphoneEnabled || _recognizer == null || !_recognizer.IsAvailable)
            {
                onError?.Invoke("indisponível");
                return;
            }
            _recognizer.StartListening(onResult, onError);
        }

        public void StopListening() => _recognizer?.StopListening();

        private void OnDestroy()
        {
            _tts?.Shutdown();
            _recognizer?.Shutdown();
        }
    }
}
