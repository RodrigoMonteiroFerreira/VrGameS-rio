using System.Linq;
using NUnit.Framework;

namespace MenteAtiva.Tests
{
    public class LevelCatalogTests
    {
        [Test]
        public void Catalog_Has30Levels_SixPerArea()
        {
            Assert.AreEqual(30, LevelCatalog.All.Count);
            foreach (var area in AreaInfo.All)
            {
                var levels = LevelCatalog.ForArea(area).ToList();
                Assert.AreEqual(6, levels.Count, area.ToString());
                CollectionAssert.AreEqual(new[] { 1, 2, 3, 4, 5, 6 }, levels.Select(l => l.index).ToArray());
            }
            Assert.AreEqual(30, LevelCatalog.All.Select(l => l.id).Distinct().Count(), "ids únicos");
        }

        [Test]
        public void Memory_PairsGrowGradually_AndObservationPerPairShrinks()
        {
            var mem = LevelCatalog.ForArea(CognitiveArea.Memoria).Where(l => l.type == ActivityType.MemoryPairs).ToList();
            CollectionAssert.AreEqual(new[] { 2, 3, 4, 5, 6 }, mem.Select(l => l.pairs).ToArray());
            for (int i = 1; i < mem.Count; i++)
            {
                Assert.AreEqual(1, mem[i].pairs - mem[i - 1].pairs, "nunca mais de 1 par novo por nível");
                float prev = mem[i - 1].observationSeconds / mem[i - 1].pairs;
                float cur = mem[i].observationSeconds / mem[i].pairs;
                Assert.LessOrEqual(cur, prev + 0.001f, "segundos por par não aumentam");
                Assert.GreaterOrEqual(cur, 2f, "tempo de observação continua confortável");
            }
            Assert.AreEqual(ActivityType.MemorySequence, LevelCatalog.Get(CognitiveArea.Memoria, 6).type);
        }

        [Test]
        public void OptionCountAndItems_NeverDecreaseWithinArea()
        {
            foreach (var area in AreaInfo.All)
            {
                var levels = LevelCatalog.ForArea(area).ToList();
                for (int i = 1; i < levels.Count; i++)
                {
                    Assert.GreaterOrEqual(levels[i].optionCount, levels[i - 1].optionCount, $"{levels[i].id} opções");
                    Assert.GreaterOrEqual(levels[i].itemCount, levels[i - 1].itemCount, $"{levels[i].id} itens");
                    Assert.LessOrEqual(levels[i].optionCount - levels[i - 1].optionCount, 1, "sem saltos abruptos");
                }
            }
        }

        [Test]
        public void AllQuestionLevels_GenerateValidRounds([Values(1, 7, 42, 2024, 99999)] int seed)
        {
            foreach (var level in LevelCatalog.All.Where(l => l.type != ActivityType.MemoryPairs))
            {
                foreach (int options in new[] { 2, level.optionCount })
                {
                    var rounds = QuestionBank.Generate(level, seed, options);
                    Assert.AreEqual(level.rounds, rounds.Count, level.id);
                    foreach (var q in rounds)
                    {
                        Assert.IsFalse(string.IsNullOrWhiteSpace(q.prompt), $"{level.id} pergunta vazia");
                        Assert.IsFalse(string.IsNullOrWhiteSpace(q.hint), $"{level.id} sem pista");
                        Assert.GreaterOrEqual(q.options.Count, 2, $"{level.id} opções");
                        Assert.LessOrEqual(q.options.Count, options, $"{level.id} demasiadas opções");
                        Assert.That(q.correctIndex, Is.InRange(0, q.options.Count - 1), $"{level.id} índice");
                        Assert.AreEqual(q.options.Count, q.options.Distinct().Count(), $"{level.id} opções repetidas: {string.Join("|", q.options)}");
                    }
                }
            }
        }

        [Test]
        public void ReasoningAnswers_FollowTheSequenceRule()
        {
            var level = LevelCatalog.Get(CognitiveArea.Raciocinio, 1);
            foreach (var q in QuestionBank.Generate(level, 5, 3))
            {
                var nums = q.notebookText.Replace("?", "").Split(',').Select(s => s.Trim()).Where(s => s.Length > 0).Select(int.Parse).ToList();
                Assert.AreEqual(nums.Last() + 1, int.Parse(q.CorrectAnswer));
            }
        }

        [Test]
        public void ClockLabels_ArePortuguese()
        {
            Assert.AreEqual("3 horas", QuestionBank.ClockLabel(3, 0));
            Assert.AreEqual("1 hora e meia", QuestionBank.ClockLabel(1, 30));
            Assert.AreEqual("Um quarto para as 5", QuestionBank.ClockLabel(4, 45));
            Assert.AreEqual("12 horas e um quarto", QuestionBank.ClockLabel(12, 15));
        }
    }

    public class AdaptiveDifficultyTests
    {
        private static PerformanceSample Sample(int correct, int errors, int hints = 0, int rounds = 4) => new PerformanceSample
        {
            correct = correct, errors = errors, hints = hints, rounds = rounds, durationSeconds = 60, expectedSeconds = 60
        };

        [Test]
        public void Score_IsBetween0And1_AndRewardsAccuracy()
        {
            float perfect = AdaptiveDifficultyModel.ComputeScore(Sample(4, 0));
            float poor = AdaptiveDifficultyModel.ComputeScore(Sample(1, 6, 4));
            Assert.That(perfect, Is.InRange(0.95f, 1f));
            Assert.That(poor, Is.InRange(0f, 0.45f));
        }

        [Test]
        public void SlowPlayers_AreBarelyPenalised()
        {
            var fast = Sample(4, 0);
            var slow = Sample(4, 0);
            slow.durationSeconds = 600;
            float diff = AdaptiveDifficultyModel.ComputeScore(fast) - AdaptiveDifficultyModel.ComputeScore(slow);
            Assert.LessOrEqual(diff, 0.15f);
            Assert.GreaterOrEqual(AdaptiveDifficultyModel.ComputeScore(slow), AdaptiveDifficultyModel.StepUpScore);
        }

        [Test]
        public void OneGoodGame_DoesNotLevelUp_TwoGoodGamesDo_OneLevelOnly()
        {
            var p = new AreaProgress();
            var r1 = AdaptiveDifficultyModel.Apply(p, 1, 0.95f);
            Assert.AreEqual(DifficultyDecision.Maintain, r1.decision);
            Assert.AreEqual(1, p.currentLevel);
            Assert.AreEqual(2, p.highestUnlocked, "passar desbloqueia o seguinte");

            var r2 = AdaptiveDifficultyModel.Apply(p, 1, 0.95f);
            Assert.AreEqual(DifficultyDecision.StepUp, r2.decision);
            Assert.AreEqual(2, p.currentLevel, "sobe apenas um nível");
        }

        [Test]
        public void RepeatedDifficulty_StepsDown_AndIncreasesSupport()
        {
            var p = new AreaProgress { currentLevel = 3, highestUnlocked = 3 };
            AdaptiveDifficultyModel.Apply(p, 3, 0.3f);
            Assert.AreEqual(3, p.currentLevel, "uma má partida não baixa o nível");
            Assert.Greater(p.support, 1f, "mas aumenta o apoio");
            float supportAfterOne = p.support;

            var r = AdaptiveDifficultyModel.Apply(p, 3, 0.3f);
            Assert.AreEqual(DifficultyDecision.StepDown, r.decision);
            Assert.AreEqual(2, p.currentLevel);
            Assert.Greater(p.support, supportAfterOne);
            Assert.AreEqual(3, p.highestUnlocked, "níveis desbloqueados mantêm-se");
        }

        [Test]
        public void Support_IsClamped_AndLevelNeverLeavesRange()
        {
            var p = new AreaProgress();
            for (int i = 0; i < 20; i++) AdaptiveDifficultyModel.Apply(p, p.currentLevel, 0f);
            Assert.AreEqual(1, p.currentLevel);
            Assert.LessOrEqual(p.support, AdaptiveDifficultyModel.MaxSupport);

            for (int i = 0; i < 40; i++) AdaptiveDifficultyModel.Apply(p, p.currentLevel, 1f);
            Assert.AreEqual(LevelCatalog.LevelsPerArea, p.currentLevel);
            Assert.GreaterOrEqual(p.support, AdaptiveDifficultyModel.MinSupport);
        }

        [Test]
        public void ReplayingOldLevel_DoesNotChangeRecommendedLevel()
        {
            var p = new AreaProgress { currentLevel = 4, highestUnlocked = 4 };
            AdaptiveDifficultyModel.Apply(p, 1, 1f);
            AdaptiveDifficultyModel.Apply(p, 1, 1f);
            Assert.AreEqual(4, p.currentLevel);
            Assert.AreEqual(0, p.recentScores.Count);
        }

        [Test]
        public void FullProgression_GoodPlayer_ReachesLevel6_InTenGames()
        {
            var p = new AreaProgress();
            int games = 0;
            while (p.currentLevel < 6 && games < 50)
            {
                AdaptiveDifficultyModel.Apply(p, p.currentLevel, 0.9f);
                games++;
            }
            Assert.AreEqual(6, p.currentLevel);
            Assert.AreEqual(10, games, "2 boas partidas por nível");
        }
    }

    public class NameAndPersonalityTests
    {
        [TestCase("Chamo-me Maria", "Maria")]
        [TestCase("o meu nome é josé silva", "José Silva")]
        [TestCase("sou a Rosa", "Rosa")]
        [TestCase("Manuel", "Manuel")]
        public void ExtractName_FromSpeech(string said, string expected)
        {
            Assert.AreEqual(expected, PlayerNameInput.ExtractName(said));
        }

        [Test]
        public void PhraseFormatting_InsertsOrRemovesName()
        {
            Assert.AreEqual("Muito bem, Maria!", AssistantPersonality.Format("Muito bem, {nome}!", "Maria"));
            Assert.AreEqual("Muito bem!", AssistantPersonality.Format("Muito bem, {nome}!", null));
        }

        [Test]
        public void Profile_CreatesAllAreas()
        {
            var p = PlayerProfile.Create("Ana");
            Assert.AreEqual(5, p.areas.Count);
            Assert.IsTrue(p.areas.All(a => a.currentLevel == 1 && a.highestUnlocked == 1));
        }
    }
}
