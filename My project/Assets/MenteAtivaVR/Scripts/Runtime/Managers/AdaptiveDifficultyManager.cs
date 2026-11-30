using UnityEngine;

namespace MenteAtiva
{
    /// <summary>Parâmetros efetivos de um nível depois do ajuste adaptativo.</summary>
    public struct LevelRuntimeParams
    {
        public float observationSeconds;   // tempo de memorização (com apoio extra)
        public int optionCount;            // nº de respostas (pode baixar com apoio alto)
        public int errorsBeforeHintOffer;  // após quantos erros o Zé oferece pista
        public float idleSecondsBeforeNudge;
        public bool autoHints;             // pistas oferecidas proativamente
        public bool allowPranks;           // brincadeiras permitidas neste momento
        public float support;
    }

    /// <summary>
    /// Ponte entre o modelo puro <see cref="AdaptiveDifficultyModel"/> e o jogo.
    /// Calcula os parâmetros de cada nível a partir do apoio atual e avalia o desempenho.
    /// </summary>
    public class AdaptiveDifficultyManager : MonoBehaviour
    {
        public static AdaptiveDifficultyManager Instance { get; private set; }

        [Header("Ajustes")]
        [Tooltip("Segundos sem interação antes de o Professor Zé dizer algo.")]
        [SerializeField] private float baseIdleSeconds = 18f;
        [Tooltip("Com apoio acima deste valor as brincadeiras são suspensas para evitar frustração.")]
        [SerializeField] private float maxSupportForPranks = 1.3f;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        public LevelRuntimeParams GetParams(LevelDefinition level, AreaProgress progress)
        {
            float support = progress != null ? progress.support : 1f;
            var p = new LevelRuntimeParams
            {
                support = support,
                observationSeconds = level.observationSeconds * support,
                optionCount = level.optionCount,
                errorsBeforeHintOffer = support >= 1.2f ? 1 : 2,
                idleSecondsBeforeNudge = baseIdleSeconds / Mathf.Lerp(1f, 1.4f, (support - 1f) / 0.6f),
                autoHints = support >= 1.3f,
                allowPranks = support <= maxSupportForPranks
            };
            if (support >= 1.4f) p.optionCount = Mathf.Max(2, level.optionCount - 1);
            return p;
        }

        public AdjustmentResult Evaluate(AreaProgress progress, LevelDefinition level, PerformanceSample sample)
        {
            float score = AdaptiveDifficultyModel.ComputeScore(sample);
            return AdaptiveDifficultyModel.Apply(progress, level.index, score);
        }
    }
}
