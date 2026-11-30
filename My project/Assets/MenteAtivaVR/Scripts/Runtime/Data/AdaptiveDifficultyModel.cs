using System;
using System.Collections.Generic;

namespace MenteAtiva
{
    /// <summary>Dados de desempenho de uma atividade, usados apenas para ajustar a dificuldade.</summary>
    public struct PerformanceSample
    {
        public int correct;
        public int errors;
        public int hints;
        public int rounds;
        public float durationSeconds;
        public float expectedSeconds;
    }

    public struct AdjustmentResult
    {
        public float score;
        public bool completed;
        public DifficultyDecision decision;
        public int previousLevel;
        public int newLevel;
        public float newSupport;
        public bool unlockedNext;
    }

    /// <summary>
    /// Lógica pura (sem MonoBehaviour) de dificuldade adaptativa. Testável em Edit Mode.
    /// Regras:
    ///  - O indicador combina acerto (65%), autonomia/pistas (20%) e ritmo (15%). O ritmo pesa pouco
    ///    para nunca penalizar quem joga devagar.
    ///  - Só sobe de nível após DUAS atividades boas seguidas, e só um nível de cada vez.
    ///  - Desce um nível após duas atividades difíceis seguidas, aumentando o apoio.
    ///  - Uma atividade difícil isolada aumenta o apoio (mais tempo, pistas) sem mudar de nível.
    /// </summary>
    public static class AdaptiveDifficultyModel
    {
        public const float PassScore = 0.6f;
        public const float StepUpScore = 0.75f;
        public const float StepDownScore = 0.45f;
        public const float MinSupport = 1f;
        public const float MaxSupport = 1.6f;
        public const int HistorySize = 5;

        public static float ComputeScore(PerformanceSample s)
        {
            int answered = s.correct + s.errors;
            float accuracy = answered > 0 ? (float)s.correct / answered : 0f;
            float hintRatio = s.rounds > 0 ? Clamp01((float)s.hints / s.rounds) : 0f;
            float pace = s.expectedSeconds > 0f ? Clamp01(s.expectedSeconds / Math.Max(1f, s.durationSeconds)) : 1f;
            return Clamp01(accuracy * 0.65f + (1f - hintRatio) * 0.2f + pace * 0.15f);
        }

        public static DifficultyDecision Decide(IList<float> recentScores)
        {
            int n = recentScores?.Count ?? 0;
            if (n < 2) return DifficultyDecision.Maintain;
            float last = recentScores[n - 1];
            float prev = recentScores[n - 2];
            if (last >= StepUpScore && prev >= StepUpScore) return DifficultyDecision.StepUp;
            if (last < StepDownScore && prev < StepDownScore) return DifficultyDecision.StepDown;
            return DifficultyDecision.Maintain;
        }

        /// <summary>Aplica o resultado de um nível jogado ao progresso da área.</summary>
        public static AdjustmentResult Apply(AreaProgress progress, int playedLevel, float score, int maxLevel = LevelCatalog.LevelsPerArea)
        {
            var result = new AdjustmentResult
            {
                score = score,
                previousLevel = progress.currentLevel,
                completed = score >= PassScore
            };

            // Só conta para a tendência se jogou o nível recomendado (evita saltos ao repetir níveis antigos).
            bool playedRecommended = playedLevel == progress.currentLevel;

            if (result.completed && playedLevel >= progress.highestUnlocked && progress.highestUnlocked < maxLevel)
            {
                progress.highestUnlocked = Math.Min(maxLevel, playedLevel + 1);
                result.unlockedNext = true;
            }

            if (!playedRecommended)
            {
                result.decision = DifficultyDecision.Maintain;
                result.newLevel = progress.currentLevel;
                result.newSupport = progress.support;
                return result;
            }

            progress.recentScores.Add(score);
            while (progress.recentScores.Count > HistorySize) progress.recentScores.RemoveAt(0);

            var decision = Decide(progress.recentScores);
            switch (decision)
            {
                case DifficultyDecision.StepUp:
                    if (progress.currentLevel < maxLevel)
                    {
                        progress.currentLevel += 1; // nunca mais do que um nível de cada vez
                        progress.highestUnlocked = Math.Max(progress.highestUnlocked, progress.currentLevel);
                        progress.recentScores.Clear();
                    }
                    else decision = DifficultyDecision.Maintain;
                    progress.support = Math.Max(MinSupport, progress.support - 0.1f);
                    break;

                case DifficultyDecision.StepDown:
                    if (progress.currentLevel > 1)
                    {
                        progress.currentLevel -= 1;
                        progress.recentScores.Clear();
                    }
                    else decision = DifficultyDecision.Maintain;
                    progress.support = Math.Min(MaxSupport, progress.support + 0.2f);
                    break;

                default:
                    if (score < StepDownScore) progress.support = Math.Min(MaxSupport, progress.support + 0.1f);
                    else if (score >= StepUpScore) progress.support = Math.Max(MinSupport, progress.support - 0.05f);
                    break;
            }

            result.decision = decision;
            result.newLevel = progress.currentLevel;
            result.newSupport = progress.support;
            return result;
        }

        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
    }
}
