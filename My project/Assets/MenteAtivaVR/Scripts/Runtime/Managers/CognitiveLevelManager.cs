using System.Collections.Generic;
using UnityEngine;

namespace MenteAtiva
{
    /// <summary>
    /// Acesso aos 30 níveis (5 áreas x 6) e ao estado de desbloqueio do jogador atual.
    /// </summary>
    public class CognitiveLevelManager : MonoBehaviour
    {
        public static CognitiveLevelManager Instance { get; private set; }

        [Tooltip("Para testes: todos os níveis ficam disponíveis.")]
        [SerializeField] private bool unlockAllLevels = false;

        public IReadOnlyList<LevelDefinition> AllLevels => LevelCatalog.All;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private static PlayerProfile Profile => PlayerProfileManager.Instance != null ? PlayerProfileManager.Instance.Current : null;

        public LevelDefinition GetLevel(CognitiveArea area, int index) => LevelCatalog.Get(area, index);

        public LevelDefinition GetRecommended(CognitiveArea area)
        {
            var p = Profile;
            int idx = p != null ? p.GetArea(area).currentLevel : 1;
            return LevelCatalog.Get(area, idx);
        }

        public bool IsUnlocked(LevelDefinition level)
        {
            if (unlockAllLevels) return true;
            var p = Profile;
            if (p == null) return level.index == 1;
            return level.index <= p.GetArea(level.area).highestUnlocked;
        }

        public bool IsCompleted(LevelDefinition level)
        {
            var p = Profile;
            return p != null && p.IsCompleted(level.id);
        }

        public int CompletedCount(CognitiveArea area)
        {
            int n = 0;
            foreach (var l in LevelCatalog.ForArea(area)) if (IsCompleted(l)) n++;
            return n;
        }

        public LevelDefinition GetNext(LevelDefinition level)
        {
            if (level.index >= LevelCatalog.LevelsPerArea) return null;
            return LevelCatalog.Get(level.area, level.index + 1);
        }
    }
}
