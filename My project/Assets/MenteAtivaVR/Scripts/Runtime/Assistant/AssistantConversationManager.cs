using System;
using System.Collections;
using UnityEngine;

namespace MenteAtiva
{
    /// <summary>
    /// Decide O QUE o Professor Zé diz e QUANDO: reações a respostas certas/erradas,
    /// deteção de jogador parado, ofertas de pista e frases de contexto.
    /// Todas as frases são locais (AssistantPersonality), pelo que funciona sem internet.
    /// </summary>
    public class AssistantConversationManager : MonoBehaviour
    {
        public static AssistantConversationManager Instance { get; private set; }

        [SerializeField] private VirtualAssistantController assistant;
        [Tooltip("Máximo de lembretes seguidos quando o jogador está parado.")]
        [SerializeField] private int maxIdleNudges = 3;
        [Tooltip("Probabilidade de dizer uma frase após cada resposta certa (para não repetir demasiado).")]
        [Range(0f, 1f)] [SerializeField] private float praiseChance = 0.85f;

        private bool _idleWatch;
        private float _idleSeconds = 18f;
        private int _idleNudges;
        private Action _onOfferHint;
        private bool _paused;

        public VirtualAssistantController Assistant => assistant;
        public float LastInputTime { get; private set; }
        public bool Paused { get => _paused; set { _paused = value; if (value) assistant.Voice.StopSpeaking(); } }

        public string PlayerName =>
            PlayerProfileManager.Instance != null && PlayerProfileManager.Instance.Current != null
                ? PlayerProfileManager.Instance.Current.name
                : null;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            if (assistant == null) assistant = FindAnyObjectByType<VirtualAssistantController>();
            LastInputTime = Time.time;
        }

        // ------------------------------------------------------------------ falar

        public Coroutine Say(PhraseKey key, AssistantState? gesture = null, string tag = null)
        {
            if (_paused) return null;
            return assistant.Say(key, PlayerName, gesture, tag);
        }

        public Coroutine SayText(string text, AssistantState? gesture = null, string tag = null)
        {
            if (_paused) return null;
            return assistant.Say(PersonalityFormat(text), gesture, tag);
        }

        public IEnumerator SayAndWait(PhraseKey key, AssistantState? gesture = null, string tag = null)
        {
            var c = Say(key, gesture, tag);
            if (c != null) yield return c;
        }

        public IEnumerator SayTextAndWait(string text, AssistantState? gesture = null, string tag = null)
        {
            var c = SayText(text, gesture, tag);
            if (c != null) yield return c;
        }

        private string PersonalityFormat(string text) => AssistantPersonality.Format(text, PlayerName);

        // ------------------------------------------------------------------ reações

        public void ReactCorrect()
        {
            NotifyPlayerInput();
            assistant.SetState(AssistantState.Celebrating);
            if (UnityEngine.Random.value <= praiseChance) Say(PhraseKey.Correct);
        }

        /// <summary>Reação gentil a uma resposta errada. Nunca critica.</summary>
        public void ReactIncorrect(int consecutiveErrors, int errorsBeforeHintOffer)
        {
            NotifyPlayerInput();
            assistant.SetState(AssistantState.Thinking, 1.2f);
            if (consecutiveErrors >= errorsBeforeHintOffer) Say(PhraseKey.OfferHint, AssistantState.Helping);
            else if (consecutiveErrors >= 2) Say(PhraseKey.Encourage);
            else Say(PhraseKey.Incorrect);
        }

        // ------------------------------------------------------------------ jogador parado

        public void NotifyPlayerInput()
        {
            LastInputTime = Time.time;
            _idleNudges = 0;
        }

        public void BeginIdleWatch(float seconds, Action onOfferHint)
        {
            _idleWatch = true;
            _idleSeconds = Mathf.Max(6f, seconds);
            _onOfferHint = onOfferHint;
            NotifyPlayerInput();
        }

        public void EndIdleWatch()
        {
            _idleWatch = false;
            _onOfferHint = null;
        }

        private void Update()
        {
            if (!_idleWatch || _paused || Time.timeScale == 0f) return;
            if (assistant.Voice.IsSpeaking) { LastInputTime += Time.deltaTime; return; }
            if (_idleNudges >= maxIdleNudges) return;
            float wait = _idleSeconds * (1f + _idleNudges * 0.6f);
            if (Time.time - LastInputTime < wait) return;

            LastInputTime = Time.time;
            _idleNudges++;
            if (_idleNudges == 1)
            {
                Say(PhraseKey.Idle, AssistantState.Thinking);
            }
            else
            {
                Say(PhraseKey.OfferHint, AssistantState.Helping);
                _onOfferHint?.Invoke();
            }
        }
    }
}
