using System;

namespace MenteAtiva
{
    /// <summary>As cinco áreas de estimulação cognitiva do jogo.</summary>
    public enum CognitiveArea
    {
        Memoria = 0,
        Atencao = 1,
        Raciocinio = 2,
        Linguagem = 3,
        VidaDiaria = 4
    }

    /// <summary>Tipo de mecânica usada por um nível.</summary>
    public enum ActivityType
    {
        MemoryPairs,
        MemorySequence,
        AttentionCount,
        ReasoningSequence,
        Language,
        DailyLife
    }

    /// <summary>Modo de brincadeiras do Professor Zé no jogo da memória.</summary>
    public enum PrankMode
    {
        Tranquilo = 0,
        Divertido = 1,
        Desafio = 2
    }

    /// <summary>Estados da máquina de estados do Professor Zé.
    /// Os valores numéricos são enviados para o parâmetro inteiro "State" do Animator.</summary>
    public enum AssistantState
    {
        Idle = 0,
        Talking = 1,
        Listening = 2,
        Thinking = 3,
        Writing = 4,
        Helping = 5,
        Celebrating = 6,
        Confused = 7,
        Playful = 8
    }

    public enum DifficultyDecision
    {
        StepDown = -1,
        Maintain = 0,
        StepUp = 1
    }

    public static class AreaInfo
    {
        public static readonly CognitiveArea[] All =
        {
            CognitiveArea.Memoria,
            CognitiveArea.Atencao,
            CognitiveArea.Raciocinio,
            CognitiveArea.Linguagem,
            CognitiveArea.VidaDiaria
        };

        public static string DisplayName(CognitiveArea area)
        {
            switch (area)
            {
                case CognitiveArea.Memoria: return "Memória";
                case CognitiveArea.Atencao: return "Atenção";
                case CognitiveArea.Raciocinio: return "Raciocínio";
                case CognitiveArea.Linguagem: return "Linguagem";
                case CognitiveArea.VidaDiaria: return "Dia a Dia";
                default: return area.ToString();
            }
        }

        public static string ShortCode(CognitiveArea area)
        {
            switch (area)
            {
                case CognitiveArea.Memoria: return "MEM";
                case CognitiveArea.Atencao: return "ATE";
                case CognitiveArea.Raciocinio: return "RAC";
                case CognitiveArea.Linguagem: return "LIN";
                case CognitiveArea.VidaDiaria: return "AVD";
                default: return "GEN";
            }
        }

        public static string PrankModeName(PrankMode mode)
        {
            switch (mode)
            {
                case PrankMode.Tranquilo: return "Tranquilo";
                case PrankMode.Divertido: return "Divertido";
                case PrankMode.Desafio: return "Desafio";
                default: return mode.ToString();
            }
        }
    }

    /// <summary>Utilitários de tempo usados nos registos (sempre UTC, formato ISO 8601).</summary>
    public static class TimeUtil
    {
        public static string NowIso() => DateTime.UtcNow.ToString("o");

        public static DateTime ParseIso(string iso)
        {
            return DateTime.TryParse(iso, null, System.Globalization.DateTimeStyles.RoundtripKind, out var dt)
                ? dt
                : DateTime.MinValue;
        }

        public static string FormatDuration(float seconds)
        {
            var t = TimeSpan.FromSeconds(Math.Max(0, seconds));
            if (t.TotalHours >= 1) return $"{(int)t.TotalHours}h {t.Minutes:00}min";
            if (t.TotalMinutes >= 1) return $"{t.Minutes}min {t.Seconds:00}s";
            return $"{t.Seconds}s";
        }
    }
}
