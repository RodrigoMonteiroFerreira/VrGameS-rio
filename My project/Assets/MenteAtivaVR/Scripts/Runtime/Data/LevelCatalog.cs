using System;
using System.Collections.Generic;
using System.Linq;

namespace MenteAtiva
{
    /// <summary>Definição de um nível. Os parâmetros base são ajustados em tempo real
    /// pelo AdaptiveDifficultyManager (tempo extra, menos opções, pistas).</summary>
    [Serializable]
    public class LevelDefinition
    {
        public string id;
        public CognitiveArea area;
        public int index;                 // 1..6
        public ActivityType type;
        public string title;
        public string goal;               // descrição curta, dita pelo Professor Zé
        public int pairs;                 // jogo de pares
        public int optionCount;           // nº de respostas apresentadas
        public int rounds;                // nº de perguntas / tabuleiros
        public float observationSeconds;  // tempo base para memorizar
        public int sequenceLength;        // sequências / listas a memorizar
        public int itemCount;             // itens a analisar (atenção)
        public bool similarDistractors;   // distratores parecidos com o alvo
        public float expectedSecondsPerRound = 15f;

        public float ExpectedSeconds
        {
            get
            {
                if (type == ActivityType.MemoryPairs) return observationSeconds + pairs * 7f;
                return rounds * (expectedSecondsPerRound + observationSeconds);
            }
        }
    }

    /// <summary>Catálogo dos 30 níveis iniciais: 5 áreas x 6 níveis, com dificuldade gradual.</summary>
    public static class LevelCatalog
    {
        public const int LevelsPerArea = 6;

        private static List<LevelDefinition> _all;
        public static IReadOnlyList<LevelDefinition> All => _all ?? (_all = Build());

        public static LevelDefinition Get(CognitiveArea area, int index)
        {
            index = Math.Max(1, Math.Min(LevelsPerArea, index));
            return All.First(l => l.area == area && l.index == index);
        }

        public static LevelDefinition GetById(string id) => All.FirstOrDefault(l => l.id == id);

        public static IEnumerable<LevelDefinition> ForArea(CognitiveArea area) =>
            All.Where(l => l.area == area).OrderBy(l => l.index);

        private static LevelDefinition L(CognitiveArea area, int index, ActivityType type, string title, string goal)
        {
            return new LevelDefinition
            {
                id = $"{AreaInfo.ShortCode(area)}-{index}",
                area = area,
                index = index,
                type = type,
                title = title,
                goal = goal,
                optionCount = 3,
                rounds = 4
            };
        }

        private static List<LevelDefinition> Build()
        {
            var list = new List<LevelDefinition>();

            // ---------------- MEMÓRIA ----------------
            // Mais pares e menos segundos por par, sempre com tempo confortável.
            var m1 = L(CognitiveArea.Memoria, 1, ActivityType.MemoryPairs, "Primeiros pares", "Encontrar 2 pares de cartões iguais.");
            m1.pairs = 2; m1.observationSeconds = 8f; m1.rounds = 1;
            var m2 = L(CognitiveArea.Memoria, 2, ActivityType.MemoryPairs, "Três pares", "Encontrar 3 pares de cartões.");
            m2.pairs = 3; m2.observationSeconds = 10f; m2.rounds = 1;
            var m3 = L(CognitiveArea.Memoria, 3, ActivityType.MemoryPairs, "Quatro pares", "Encontrar 4 pares, com um pouco menos de tempo.");
            m3.pairs = 4; m3.observationSeconds = 10f; m3.rounds = 1;
            var m4 = L(CognitiveArea.Memoria, 4, ActivityType.MemoryPairs, "Mais variedade", "Encontrar 5 pares de objetos variados.");
            m4.pairs = 5; m4.observationSeconds = 12f; m4.rounds = 1;
            var m5 = L(CognitiveArea.Memoria, 5, ActivityType.MemoryPairs, "Seis pares", "Recordar a posição de 6 pares.");
            m5.pairs = 6; m5.observationSeconds = 13f; m5.rounds = 1;
            var m6 = L(CognitiveArea.Memoria, 6, ActivityType.MemorySequence, "Sequência de objetos", "Memorizar uma sequência escrita no caderno.");
            m6.sequenceLength = 4; m6.observationSeconds = 10f; m6.rounds = 3; m6.optionCount = 4;
            list.AddRange(new[] { m1, m2, m3, m4, m5, m6 });

            // ---------------- ATENÇÃO ----------------
            int[] attItems = { 5, 7, 9, 10, 12, 14 };
            int[] attOptions = { 3, 3, 3, 4, 4, 4 };
            string[] attTitles = { "Procurar a letra", "Olhar atento", "Mais letras", "Letras parecidas", "Concentração", "Números parecidos" };
            for (int i = 0; i < 6; i++)
            {
                var a = L(CognitiveArea.Atencao, i + 1, ActivityType.AttentionCount, attTitles[i],
                    "Contar quantas vezes aparece um símbolo no caderno.");
                a.itemCount = attItems[i];
                a.optionCount = attOptions[i];
                a.similarDistractors = i >= 3;
                a.expectedSecondsPerRound = 12f + i * 2f;
                list.Add(a);
            }

            // ---------------- RACIOCÍNIO ----------------
            string[] racTitles = { "Contar de um em um", "Saltos de dois", "Saltos maiores", "Contar para trás", "Padrões alternados", "Dobrar" };
            int[] racOptions = { 3, 3, 3, 4, 4, 4 };
            for (int i = 0; i < 6; i++)
            {
                var r = L(CognitiveArea.Raciocinio, i + 1, ActivityType.ReasoningSequence, racTitles[i],
                    "Descobrir o número que continua a sequência.");
                r.optionCount = racOptions[i];
                r.sequenceLength = i < 3 ? 4 : 5;
                r.expectedSecondsPerRound = 12f + i * 3f;
                list.Add(r);
            }

            // ---------------- LINGUAGEM ----------------
            string[] linTitles = { "Letra que falta", "O intruso", "Palavras irmãs", "Opostos", "Provérbios", "Adivinha a palavra" };
            int[] linOptions = { 3, 3, 3, 4, 4, 4 };
            for (int i = 0; i < 6; i++)
            {
                var g = L(CognitiveArea.Linguagem, i + 1, ActivityType.Language, linTitles[i], "Jogos de palavras.");
                g.optionCount = linOptions[i];
                g.expectedSecondsPerRound = 12f + i * 3f;
                list.Add(g);
            }

            // ---------------- VIDA DIÁRIA ----------------
            string[] avdTitles = { "Objetos do dia a dia", "Que horas são?", "Meias horas e quartos", "Contas de troco", "Lista de compras", "Dias e rotinas" };
            int[] avdOptions = { 3, 3, 3, 4, 4, 4 };
            for (int i = 0; i < 6; i++)
            {
                var d = L(CognitiveArea.VidaDiaria, i + 1, ActivityType.DailyLife, avdTitles[i], "Situações do quotidiano.");
                d.optionCount = avdOptions[i];
                d.sequenceLength = i == 4 ? 4 : 0;
                d.observationSeconds = i == 4 ? 10f : 0f;
                d.expectedSecondsPerRound = 12f + i * 3f;
                list.Add(d);
            }

            return list;
        }
    }
}
