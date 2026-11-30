using System;
using System.Collections.Generic;
using System.Linq;

namespace MenteAtiva
{
    public enum NotebookDrawing
    {
        None,
        Clock
    }

    /// <summary>Uma pergunta/ronda de uma atividade de escolha.</summary>
    public class QuestionRound
    {
        public string prompt;                 // texto mostrado no painel
        public string spokenPrompt;           // texto dito pelo Professor Zé (se vazio, usa prompt)
        public List<string> options = new List<string>();
        public int correctIndex;
        public string hint;                   // pista falada e escrita
        public string notebookText;           // o que o Professor Zé escreve no caderno
        public bool hideNotebookBeforeAnswer; // fecha o caderno antes de perguntar (memória)
        public float memorizeSeconds;
        public NotebookDrawing drawing;
        public int clockHour;
        public int clockMinute;
        public string explanation;            // explicação curta após resposta

        public string CorrectAnswer => options[correctIndex];
        public string Spoken => string.IsNullOrEmpty(spokenPrompt) ? prompt : spokenPrompt;
    }

    /// <summary>Gerador local (offline) de conteúdos em português europeu.</summary>
    public static class QuestionBank
    {
        // Objetos usados no jogo da memória e nas sequências (palavras curtas e familiares).
        public static readonly string[] Objects =
        {
            "CASA", "CHAVE", "FLOR", "GATO", "SOL", "PÃO", "BOLA", "LIVRO",
            "PEIXE", "BARCO", "RELÓGIO", "ÁRVORE", "CHÁVENA", "CHAPÉU", "LUA", "MAÇÃ"
        };

        private static readonly string[] Ordinals = { "primeiro", "segundo", "terceiro", "quarto", "quinto", "sexto" };

        public static List<QuestionRound> Generate(LevelDefinition level, int seed, int optionCount)
        {
            var rng = new Random(seed);
            optionCount = Math.Max(2, optionCount);
            var rounds = new List<QuestionRound>();
            for (int r = 0; r < level.rounds; r++)
            {
                QuestionRound q;
                switch (level.type)
                {
                    case ActivityType.MemorySequence: q = MemorySequence(level, rng, optionCount); break;
                    case ActivityType.AttentionCount: q = AttentionCount(level, rng, optionCount); break;
                    case ActivityType.ReasoningSequence: q = Reasoning(level, rng, optionCount); break;
                    case ActivityType.Language: q = Language(level, rng, optionCount, r); break;
                    case ActivityType.DailyLife: q = DailyLife(level, rng, optionCount, r); break;
                    default: throw new ArgumentException($"Nível {level.id} não usa perguntas.");
                }
                rounds.Add(q);
            }
            return rounds;
        }

        // ------------------------------------------------------------------ utilitários

        public static List<T> Shuffle<T>(IEnumerable<T> source, Random rng)
        {
            var list = source.ToList();
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
            return list;
        }

        private static void SetOptions(QuestionRound q, string correct, IEnumerable<string> distractorPool, int count, Random rng)
        {
            var distractors = Shuffle(distractorPool.Where(d => d != correct).Distinct(), rng).Take(count - 1).ToList();
            var all = new List<string>(distractors) { correct };
            all = Shuffle(all, rng);
            q.options = all;
            q.correctIndex = all.IndexOf(correct);
        }

        private static string Pick(string[] arr, Random rng) => arr[rng.Next(arr.Length)];

        // ------------------------------------------------------------------ MEMÓRIA

        private static QuestionRound MemorySequence(LevelDefinition level, Random rng, int optionCount)
        {
            int len = Math.Max(3, level.sequenceLength);
            var seq = Shuffle(Objects, rng).Take(len).ToList();
            int ask = rng.Next(len);
            var q = new QuestionRound
            {
                notebookText = "LEMBRA-TE:\n" + string.Join(" → ", seq),
                hideNotebookBeforeAnswer = true,
                memorizeSeconds = level.observationSeconds,
                prompt = $"Qual era o {Ordinals[ask]} objeto?",
                hint = $"Começava pela letra «{seq[ask][0]}».",
                explanation = $"A sequência era: {string.Join(", ", seq)}."
            };
            var pool = seq.Concat(Shuffle(Objects.Except(seq), rng).Take(2));
            SetOptions(q, seq[ask], pool, optionCount, rng);
            return q;
        }

        // ------------------------------------------------------------------ ATENÇÃO

        private static readonly string[] EasyLetters = { "A", "M", "T", "L", "S", "R", "N", "B" };
        private static readonly string[][] SimilarLetterGroups =
        {
            new[] { "O", "Q", "C", "G" },
            new[] { "E", "F", "B" },
            new[] { "P", "R", "B" },
            new[] { "M", "N", "W" }
        };
        private static readonly string[][] SimilarDigitGroups =
        {
            new[] { "6", "9", "8" },
            new[] { "1", "7", "4" },
            new[] { "3", "8", "5" }
        };

        private static QuestionRound AttentionCount(LevelDefinition level, Random rng, int optionCount)
        {
            string target;
            string[] distractors;
            if (level.index == 6)
            {
                var g = SimilarDigitGroups[rng.Next(SimilarDigitGroups.Length)];
                target = g[0];
                distractors = g.Skip(1).ToArray();
            }
            else if (level.similarDistractors)
            {
                var g = SimilarLetterGroups[rng.Next(SimilarLetterGroups.Length)];
                target = g[0];
                distractors = g.Skip(1).ToArray();
            }
            else
            {
                var letters = Shuffle(EasyLetters, rng);
                target = letters[0];
                distractors = letters.Skip(1).Take(4).ToArray();
            }

            int n = Math.Max(4, level.itemCount);
            int count = rng.Next(2, Math.Max(3, n / 3 + 2));
            var items = new List<string>();
            for (int i = 0; i < count; i++) items.Add(target);
            while (items.Count < n) items.Add(distractors[rng.Next(distractors.Length)]);
            items = Shuffle(items, rng);

            // Linhas de 5 símbolos, bem espaçados.
            var lines = new List<string>();
            for (int i = 0; i < items.Count; i += 5)
                lines.Add(string.Join("   ", items.Skip(i).Take(5)));

            string kind = level.index == 6 ? "o número" : "a letra";
            var q = new QuestionRound
            {
                notebookText = string.Join("\n", lines),
                prompt = $"Quantas vezes aparece {kind} «{target}» no caderno?",
                hint = $"Conta devagar, linha a linha. Eu sublinho as linhas para ti.",
                explanation = $"{(level.index == 6 ? "O número" : "A letra")} «{target}» aparece {count} vezes."
            };
            var pool = new List<string>();
            for (int d = -3; d <= 3; d++)
                if (d != 0 && count + d >= 1) pool.Add((count + d).ToString());
            // distratores mais próximos primeiro
            pool = pool.OrderBy(p => Math.Abs(int.Parse(p) - count)).ThenBy(_ => rng.Next()).ToList();
            var opts = new List<string> { count.ToString() };
            opts.AddRange(pool.Take(optionCount - 1));
            opts = opts.OrderBy(o => int.Parse(o)).ToList();
            q.options = opts;
            q.correctIndex = opts.IndexOf(count.ToString());
            return q;
        }

        // ------------------------------------------------------------------ RACIOCÍNIO

        private static QuestionRound Reasoning(LevelDefinition level, Random rng, int optionCount)
        {
            var seq = new List<int>();
            int answer;
            string rule;
            int len = Math.Max(3, level.sequenceLength);
            switch (level.index)
            {
                case 1:
                {
                    int s = rng.Next(1, 6);
                    for (int i = 0; i < len; i++) seq.Add(s + i);
                    answer = s + len; rule = "Cada número é mais um do que o anterior.";
                    break;
                }
                case 2:
                {
                    int s = rng.Next(1, 6) * 2 - (rng.Next(2));
                    for (int i = 0; i < len; i++) seq.Add(s + i * 2);
                    answer = s + len * 2; rule = "Os números vão de dois em dois.";
                    break;
                }
                case 3:
                {
                    int step = rng.Next(2) == 0 ? 5 : 10;
                    int s = step * rng.Next(1, 4);
                    for (int i = 0; i < len; i++) seq.Add(s + i * step);
                    answer = s + len * step; rule = $"Os números vão de {step} em {step}.";
                    break;
                }
                case 4:
                {
                    int step = rng.Next(2) == 0 ? 2 : 3;
                    int s = 20 + rng.Next(0, 3) * 5;
                    for (int i = 0; i < len; i++) seq.Add(s - i * step);
                    answer = s - len * step; rule = $"Os números descem de {step} em {step}.";
                    break;
                }
                case 5:
                {
                    int a = 1, b = rng.Next(2) == 0 ? 2 : 3;
                    int v = rng.Next(1, 5);
                    for (int i = 0; i < len; i++) { seq.Add(v); v += (i % 2 == 0) ? a : b; }
                    answer = v; rule = $"Soma-se {a}, depois {b}, depois {a}, depois {b}...";
                    break;
                }
                default:
                {
                    int s = rng.Next(1, 4);
                    int v = s;
                    for (int i = 0; i < len; i++) { seq.Add(v); v *= 2; }
                    answer = v; rule = "Cada número é o dobro do anterior.";
                    break;
                }
            }

            var q = new QuestionRound
            {
                notebookText = string.Join(" ,  ", seq) + " ,  ?",
                prompt = "Que número vem a seguir?",
                hint = rule,
                explanation = rule
            };
            int last = seq[seq.Count - 1];
            int diff = Math.Max(1, Math.Abs(answer - last));
            var pool = new List<string>
            {
                (answer + 1).ToString(), (answer - 1).ToString(), (answer + diff).ToString(),
                (answer - diff).ToString(), (answer + 2).ToString(), last.ToString()
            }.Where(p => int.Parse(p) >= 0 && p != answer.ToString()).Distinct().ToList();
            SetOptions(q, answer.ToString(), pool, optionCount, rng);
            return q;
        }

        // ------------------------------------------------------------------ LINGUAGEM

        private static readonly (string word, string missing, string full)[] MissingLetter =
        {
            ("CA_A", "S", "CASA"), ("GA_O", "T", "GATO"), ("FLO_", "R", "FLOR"), ("BO_A", "L", "BOLA"),
            ("LI_RO", "V", "LIVRO"), ("_EIXE", "P", "PEIXE"), ("BAR_O", "C", "BARCO"), ("JANE_A", "L", "JANELA"),
            ("ME_A", "S", "MESA"), ("CA_EIRA", "D", "CADEIRA")
        };
        private static readonly string[] Letters = { "S", "T", "R", "L", "V", "P", "C", "D", "M", "N", "B" };

        private static readonly (string[] group, string intruder, string category)[] OddOneOut =
        {
            (new[] { "MAÇÃ", "PERA", "BANANA" }, "CADEIRA", "frutas"),
            (new[] { "CÃO", "GATO", "CAVALO" }, "GARFO", "animais"),
            (new[] { "CAMISA", "CASACO", "SAIA" }, "CENOURA", "roupa"),
            (new[] { "VERMELHO", "AZUL", "VERDE" }, "MESA", "cores"),
            (new[] { "LISBOA", "PORTO", "COIMBRA" }, "SAPATO", "cidades"),
            (new[] { "COLHER", "GARFO", "FACA" }, "NUVEM", "talheres"),
            (new[] { "PIANO", "GUITARRA", "VIOLINO" }, "BATATA", "instrumentos")
        };

        private static readonly (string a, string b)[] Synonyms =
        {
            ("FELIZ", "CONTENTE"), ("CASA", "LAR"), ("BONITO", "LINDO"), ("RÁPIDO", "VELOZ"),
            ("COMEÇAR", "INICIAR"), ("CARRO", "AUTOMÓVEL"), ("ALEGRIA", "SATISFAÇÃO"), ("ACABAR", "TERMINAR")
        };

        private static readonly (string a, string b)[] Antonyms =
        {
            ("QUENTE", "FRIO"), ("ALTO", "BAIXO"), ("DIA", "NOITE"), ("CHEIO", "VAZIO"),
            ("ABRIR", "FECHAR"), ("RÁPIDO", "LENTO"), ("NOVO", "VELHO"), ("CLARO", "ESCURO")
        };

        private static readonly string[] WordPool =
        {
            "MESA", "SOL", "ÁGUA", "PORTA", "LEVE", "CAMPO", "PRAIA", "FORTE", "DOCE", "TARDE", "ESTRADA", "PEQUENO"
        };

        // Provérbios tradicionais portugueses (domínio público).
        private static readonly (string start, string end, string[] wrong)[] Proverbs =
        {
            ("Água mole em pedra dura...", "tanto bate até que fura.", new[] { "faz chover no molhado.", "fica tudo na mesma." }),
            ("Quem não arrisca...", "não petisca.", new[] { "não come pão.", "fica em casa." }),
            ("Devagar...", "se vai ao longe.", new[] { "se chega tarde.", "se perde o comboio." }),
            ("Mais vale um pássaro na mão...", "do que dois a voar.", new[] { "do que um ninho vazio.", "do que três no telhado." }),
            ("Grão a grão...", "enche a galinha o papo.", new[] { "se faz o pão.", "cresce o trigo." }),
            ("Quem tem boca...", "vai a Roma.", new[] { "come sopa.", "fala muito." }),
            ("Em casa de ferreiro...", "espeto de pau.", new[] { "panela de barro.", "porta de ferro." })
        };

        private static readonly (string definition, string word)[] Definitions =
        {
            ("Usamos para ver as horas.", "RELÓGIO"), ("Serve para abrir a porta.", "CHAVE"),
            ("Bebemos café ou chá nela.", "CHÁVENA"), ("Protege-nos da chuva.", "GUARDA-CHUVA"),
            ("Usamos para pentear o cabelo.", "PENTE"), ("Aquece a casa no inverno.", "LAREIRA"),
            ("Tem páginas e conta histórias.", "LIVRO"), ("Usamos para cortar papel.", "TESOURA")
        };
        private static readonly string[] DefinitionDistractors =
        {
            "RELÓGIO", "CHAVE", "CHÁVENA", "GUARDA-CHUVA", "PENTE", "LAREIRA", "LIVRO", "TESOURA", "ALMOFADA", "ESPELHO"
        };

        private static QuestionRound Language(LevelDefinition level, Random rng, int optionCount, int round)
        {
            var q = new QuestionRound();
            switch (level.index)
            {
                case 1:
                {
                    var item = MissingLetter[rng.Next(MissingLetter.Length)];
                    q.notebookText = item.word.Replace("_", " _ ");
                    q.prompt = "Que letra falta na palavra?";
                    q.hint = $"É uma palavra do dia a dia: começa por «{item.full[0]}».";
                    q.explanation = $"A palavra é {item.full}.";
                    SetOptions(q, item.missing, Letters, optionCount, rng);
                    break;
                }
                case 2:
                {
                    var item = OddOneOut[rng.Next(OddOneOut.Length)];
                    var words = Shuffle(item.group.Take(optionCount - 1).Append(item.intruder), rng);
                    q.notebookText = string.Join("\n", words);
                    q.prompt = "Qual destas palavras não pertence ao grupo?";
                    q.hint = $"Três delas são {item.category}.";
                    q.explanation = $"As outras são {item.category}.";
                    q.options = words;
                    q.correctIndex = words.IndexOf(item.intruder);
                    break;
                }
                case 3:
                {
                    var item = Synonyms[rng.Next(Synonyms.Length)];
                    q.notebookText = item.a + "  =  ?";
                    q.prompt = $"Que palavra quer dizer o mesmo que «{item.a}»?";
                    q.hint = $"Começa pela letra «{item.b[0]}».";
                    q.explanation = $"{item.a} e {item.b} querem dizer o mesmo.";
                    SetOptions(q, item.b, Synonyms.Select(s => s.b).Concat(WordPool), optionCount, rng);
                    break;
                }
                case 4:
                {
                    var item = Antonyms[rng.Next(Antonyms.Length)];
                    q.notebookText = item.a + "  ≠  ?";
                    q.prompt = $"Qual é o contrário de «{item.a}»?";
                    q.hint = $"Começa pela letra «{item.b[0]}».";
                    q.explanation = $"O contrário de {item.a} é {item.b}.";
                    SetOptions(q, item.b, Antonyms.Select(s => s.b).Concat(WordPool), optionCount, rng);
                    break;
                }
                case 5:
                {
                    var item = Proverbs[(round + rng.Next(Proverbs.Length)) % Proverbs.Length];
                    q.notebookText = item.start;
                    q.prompt = "Como acaba este provérbio?";
                    q.hint = "É um ditado antigo que se ouve muito em Portugal.";
                    q.explanation = $"{item.start.TrimEnd('.')} {item.end}";
                    var otherEnds = Proverbs.Where(p => p.end != item.end).Select(p => p.end);
                    SetOptions(q, item.end, item.wrong.Concat(otherEnds), optionCount, rng);
                    break;
                }
                default:
                {
                    var item = Definitions[rng.Next(Definitions.Length)];
                    q.notebookText = "ADIVINHA:\n" + item.definition;
                    q.prompt = "Que palavra é?";
                    q.hint = $"Tem {item.word.Length} letras e começa por «{item.word[0]}».";
                    q.explanation = $"É {item.word}.";
                    SetOptions(q, item.word, DefinitionDistractors, optionCount, rng);
                    break;
                }
            }
            return q;
        }

        // ------------------------------------------------------------------ VIDA DIÁRIA

        private static readonly (string situation, string answer)[] ObjectUses =
        {
            ("Para beber café, usamos uma...", "CHÁVENA"), ("Para comer sopa, usamos uma...", "COLHER"),
            ("Para abrir a porta, usamos uma...", "CHAVE"), ("Para ver as horas, usamos um...", "RELÓGIO"),
            ("Para escrever um recado, usamos um...", "LÁPIS"), ("Para varrer o chão, usamos uma...", "VASSOURA"),
            ("Para nos secarmos, usamos uma...", "TOALHA")
        };
        private static readonly string[] ObjectUseDistractors =
        {
            "CHÁVENA", "COLHER", "CHAVE", "RELÓGIO", "LÁPIS", "VASSOURA", "TOALHA", "PENTE", "SAPATO", "ALMOFADA"
        };

        private static readonly string[] ShoppingItems =
        {
            "LEITE", "PÃO", "OVOS", "ARROZ", "CAFÉ", "FRUTA", "QUEIJO", "SABÃO", "AÇÚCAR", "BATATAS", "MANTEIGA", "AZEITE"
        };

        private static readonly string[] WeekDays = { "segunda-feira", "terça-feira", "quarta-feira", "quinta-feira", "sexta-feira", "sábado", "domingo" };

        private static readonly (string task, string first, string[] others)[] Routines =
        {
            ("Para fazer chá, o que fazemos primeiro?", "Aquecer a água", new[] { "Beber o chá", "Lavar a chávena usada", "Pôr açúcar" }),
            ("Para sair de casa, o que fazemos primeiro?", "Calçar os sapatos", new[] { "Fechar a porta à chave", "Apanhar o autocarro", "Chegar ao café" }),
            ("Para fazer uma torrada, o que fazemos primeiro?", "Cortar o pão", new[] { "Barrar a manteiga", "Comer a torrada", "Lavar o prato" }),
            ("Para telefonar a um amigo, o que fazemos primeiro?", "Procurar o número", new[] { "Dizer adeus", "Desligar o telefone", "Conversar" })
        };

        public static string ClockLabel(int hour, int minute)
        {
            int h12 = ((hour - 1) % 12 + 12) % 12 + 1;
            int next = h12 % 12 + 1;
            string HourWord(int h) => h == 1 ? "1 hora" : $"{h} horas";
            switch (minute)
            {
                case 0: return HourWord(h12);
                case 15: return $"{HourWord(h12)} e um quarto";
                case 30: return $"{HourWord(h12)} e meia";
                case 45: return $"Um quarto para as {next}";
                default: return $"{h12}:{minute:00}";
            }
        }

        public static string Money(int cents) => $"{cents / 100},{cents % 100:00} €";

        private static QuestionRound DailyLife(LevelDefinition level, Random rng, int optionCount, int round)
        {
            var q = new QuestionRound();
            switch (level.index)
            {
                case 1:
                {
                    var item = ObjectUses[rng.Next(ObjectUses.Length)];
                    q.notebookText = item.situation;
                    q.prompt = item.situation;
                    q.hint = "Pensa no que usas em casa todos os dias.";
                    q.explanation = $"Usamos {item.answer.ToLowerInvariant()}.";
                    SetOptions(q, item.answer, ObjectUseDistractors, optionCount, rng);
                    break;
                }
                case 2:
                case 3:
                {
                    int hour = rng.Next(1, 13);
                    int minute = level.index == 2 ? 0 : new[] { 15, 30, 45, 30 }[rng.Next(4)];
                    q.drawing = NotebookDrawing.Clock;
                    q.clockHour = hour;
                    q.clockMinute = minute;
                    q.notebookText = "Que horas são?";
                    q.prompt = "Que horas marca o relógio do caderno?";
                    q.hint = "O ponteiro pequeno mostra a hora. O grande mostra os minutos.";
                    string correct = ClockLabel(hour, minute);
                    q.explanation = $"São {correct.ToLowerInvariant()}.";
                    var pool = new List<string>();
                    pool.Add(ClockLabel(hour % 12 + 1, minute));
                    pool.Add(ClockLabel((hour + 10) % 12 + 1, minute));
                    if (minute == 0) { pool.Add(ClockLabel(hour, 30)); pool.Add(ClockLabel(12 - hour + 1, 0)); }
                    else { pool.Add(ClockLabel(hour, 0)); pool.Add(ClockLabel(hour, minute == 30 ? 15 : 30)); }
                    SetOptions(q, correct, pool, optionCount, rng);
                    break;
                }
                case 4:
                {
                    int[] prices = { 80, 150, 120, 230, 60, 340, 175, 90 };
                    int price = prices[rng.Next(prices.Length)];
                    int paid = price <= 100 ? 100 : price <= 200 ? 200 : 500;
                    int change = paid - price;
                    string[] products = { "Um pão", "Um café", "Um jornal", "Uma garrafa de água", "Um bolo" };
                    string product = products[rng.Next(products.Length)];
                    q.notebookText = $"{product}: {Money(price)}\nPago com: {Money(paid)}\nTroco: ?";
                    q.prompt = "Quanto recebo de troco?";
                    q.hint = $"Quanto falta de {Money(price)} até {Money(paid)}?";
                    q.explanation = $"{Money(paid)} menos {Money(price)} dá {Money(change)}.";
                    var pool = new[] { change + 10, change - 10, change + 50, change - 50, change + 100, change + 20 }
                        .Where(c => c > 0 && c != change).Select(Money);
                    SetOptions(q, Money(change), pool, optionCount, rng);
                    break;
                }
                case 5:
                {
                    int len = Math.Max(3, level.sequenceLength);
                    var list = Shuffle(ShoppingItems, rng).Take(len).ToList();
                    var notInList = ShoppingItems.Except(list).ToList();
                    q.notebookText = "LISTA DE COMPRAS:\n• " + string.Join("\n• ", list);
                    q.hideNotebookBeforeAnswer = true;
                    q.memorizeSeconds = level.observationSeconds;
                    q.prompt = "Qual destes produtos estava na lista?";
                    string correct = list[rng.Next(list.Count)];
                    q.hint = $"Estava na lista um produto que começa por «{correct[0]}».";
                    q.explanation = $"A lista tinha: {string.Join(", ", list).ToLowerInvariant()}.";
                    var opts = Shuffle(notInList, rng).Take(optionCount - 1).ToList();
                    opts.Add(correct);
                    opts = Shuffle(opts, rng);
                    q.options = opts;
                    q.correctIndex = opts.IndexOf(correct);
                    break;
                }
                default:
                {
                    if (round % 2 == 0)
                    {
                        int today = rng.Next(7);
                        bool afterTomorrow = rng.Next(2) == 0;
                        int target = (today + (afterTomorrow ? 2 : 1)) % 7;
                        string when = afterTomorrow ? "depois de amanhã" : "amanhã";
                        q.notebookText = $"HOJE: {WeekDays[today]}";
                        q.prompt = $"Se hoje é {WeekDays[today]}, que dia é {when}?";
                        q.hint = $"Conta os dias a partir de {WeekDays[today]}.";
                        q.explanation = $"{char.ToUpper(when[0]) + when.Substring(1)} é {WeekDays[target]}.";
                        SetOptions(q, WeekDays[target], WeekDays, optionCount, rng);
                    }
                    else
                    {
                        var item = Routines[rng.Next(Routines.Length)];
                        q.notebookText = item.task;
                        q.prompt = item.task;
                        q.hint = "Imagina que estás a fazer isso agora mesmo.";
                        q.explanation = $"Primeiro: {item.first.ToLowerInvariant()}.";
                        SetOptions(q, item.first, item.others, optionCount, rng);
                    }
                    break;
                }
            }
            return q;
        }
    }
}
