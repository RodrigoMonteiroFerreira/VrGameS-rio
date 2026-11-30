using System;
using System.Collections.Generic;

namespace MenteAtiva
{
    /// <summary>Preferências de acessibilidade guardadas por jogador.</summary>
    [Serializable]
    public class AccessibilitySettings
    {
        public float textScale = 1.15f;          // 1.0 = normal, até 1.5
        public bool highContrast = true;
        public bool reducedMotion = false;
        public bool seatedMode = true;
        public bool voiceEnabled = true;
        public float speechRate = 0.85f;        // < 1 = mais devagar
        public bool subtitles = true;
        public bool microphoneEnabled = false;  // reconhecimento de voz é opcional
        public PrankMode prankMode = PrankMode.Divertido;
        public bool pranksEnabled = true;
        public bool visualDistractions = true;

        public AccessibilitySettings Clone() => (AccessibilitySettings)MemberwiseClone();
    }

    /// <summary>Progresso de um jogador numa área cognitiva.</summary>
    [Serializable]
    public class AreaProgress
    {
        public CognitiveArea area;
        public int currentLevel = 1;      // nível recomendado
        public int highestUnlocked = 1;   // nível mais alto disponível
        public float support = 1f;        // 1 = apoio normal, até 1.6 = apoio máximo
        public List<float> recentScores = new List<float>();
    }

    /// <summary>Resultado de uma atividade (um nível jogado uma vez).</summary>
    [Serializable]
    public class ActivityResult
    {
        public string levelId;
        public CognitiveArea area;
        public int levelIndex;
        public string startedUtc;
        public float durationSeconds;
        public int rounds;
        public int correct;
        public int errors;
        public int hintsUsed;
        public float score;               // indicador interno de ajuste de dificuldade (não é diagnóstico)
        public bool completed;
        public int decision;              // DifficultyDecision como int
        public string prankMode;
    }

    /// <summary>Registo de uma sessão de jogo.</summary>
    [Serializable]
    public class SessionRecord
    {
        public string startUtc;
        public string endUtc;
        public int activities;
        public float activeSeconds;
    }

    /// <summary>Perfil local de um jogador. Guardado em JSON no dispositivo.
    /// Nunca guarda gravações de voz.</summary>
    [Serializable]
    public class PlayerProfile
    {
        public string id;
        public string name;
        public string createdUtc;
        public string lastPlayedUtc;
        public List<AreaProgress> areas = new List<AreaProgress>();
        public List<string> completedLevels = new List<string>();
        public List<ActivityResult> results = new List<ActivityResult>();
        public List<SessionRecord> sessions = new List<SessionRecord>();
        public List<string> notes = new List<string>();
        public AccessibilitySettings accessibility = new AccessibilitySettings();

        public static PlayerProfile Create(string playerName)
        {
            var p = new PlayerProfile
            {
                id = Guid.NewGuid().ToString("N"),
                name = playerName,
                createdUtc = TimeUtil.NowIso(),
                lastPlayedUtc = TimeUtil.NowIso()
            };
            foreach (var a in AreaInfo.All) p.GetArea(a);
            return p;
        }

        public AreaProgress GetArea(CognitiveArea area)
        {
            if (areas == null) areas = new List<AreaProgress>();
            foreach (var a in areas)
                if (a.area == area) return a;
            var created = new AreaProgress { area = area };
            areas.Add(created);
            return created;
        }

        public bool IsCompleted(string levelId) => completedLevels != null && completedLevels.Contains(levelId);
    }

    /// <summary>Entrada do índice de perfis (lista leve para o ecrã de escolha).</summary>
    [Serializable]
    public class ProfileIndexEntry
    {
        public string id;
        public string name;
        public string lastPlayedUtc;
    }

    [Serializable]
    public class ProfileIndex
    {
        public List<ProfileIndexEntry> entries = new List<ProfileIndexEntry>();
    }
}
