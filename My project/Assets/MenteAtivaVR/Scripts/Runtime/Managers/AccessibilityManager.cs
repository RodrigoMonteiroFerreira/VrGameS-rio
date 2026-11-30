using System;
using UnityEngine;

namespace MenteAtiva
{
    /// <summary>
    /// Centraliza as preferências de acessibilidade do jogador atual: tamanho de letra,
    /// alto contraste, menos animações, modo sentado, voz, legendas e brincadeiras.
    /// Os componentes de UI e o Professor Zé leem estes valores e reagem a OnSettingsChanged.
    /// </summary>
    public class AccessibilityManager : MonoBehaviour
    {
        public static AccessibilityManager Instance { get; private set; }

        [Tooltip("Valores usados antes de existir um perfil (ex.: ecrã de boas-vindas).")]
        [SerializeField] private AccessibilitySettings defaults = new AccessibilitySettings();

        [NonSerialized] private AccessibilitySettings _settings;
        public AccessibilitySettings Settings { get => _settings; private set => _settings = value; }
        public event Action<AccessibilitySettings> OnSettingsChanged;

        public static bool ReducedMotion => Instance != null && Instance.Settings.reducedMotion;
        public static float TextScale => Instance != null ? Instance.Settings.textScale : 1f;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            Settings = defaults.Clone();
        }

        private void Start()
        {
            var profiles = PlayerProfileManager.Instance;
            if (profiles != null) profiles.OnProfileChanged += HandleProfileChanged;
        }

        private void OnDestroy()
        {
            if (PlayerProfileManager.Instance != null) PlayerProfileManager.Instance.OnProfileChanged -= HandleProfileChanged;
        }

        private void HandleProfileChanged(PlayerProfile profile)
        {
            Settings = profile != null && profile.accessibility != null ? profile.accessibility : defaults.Clone();
            Notify();
        }

        /// <summary>Altera uma preferência e guarda no perfil.</summary>
        public void Modify(Action<AccessibilitySettings> change)
        {
            change?.Invoke(Settings);
            Settings.textScale = Mathf.Clamp(Settings.textScale, 0.9f, 1.5f);
            Settings.speechRate = Mathf.Clamp(Settings.speechRate, 0.6f, 1.2f);
            var profiles = PlayerProfileManager.Instance;
            if (profiles != null && profiles.Current != null)
            {
                profiles.Current.accessibility = Settings;
                profiles.SaveCurrent();
            }
            Notify();
        }

        public void ToggleMute() => Modify(s => s.voiceEnabled = !s.voiceEnabled);

        private void Notify()
        {
            WorldUI.Theme.Apply(Settings);
            OnSettingsChanged?.Invoke(Settings);
        }
    }
}
