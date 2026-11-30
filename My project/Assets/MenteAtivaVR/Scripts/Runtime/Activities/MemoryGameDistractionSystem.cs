using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MenteAtiva
{
    /// <summary>
    /// Brincadeiras do Professor Zé no jogo da memória, com dificuldade controlada.
    ///
    ///  TRANQUILO: nunca atrapalha; só ajuda.
    ///  DIVERTIDO: comentários engraçados e pequenas distrações visuais opcionais (o Zé dança,
    ///             finge que se esqueceu). Não altera regras nem aponta para cartões.
    ///  DESAFIO:   pode apontar para um cartão errado ou dar uma "dica" enganadora, SEMPRE
    ///             identificada na legenda como [Brincadeira], e baralha alguns cartões ENTRE rondas,
    ///             antes de uma nova fase de observação.
    ///
    /// Regras de justiça (todas as modalidades):
    ///  - nada acontece durante a fase de memorização nem com cartões virados para cima;
    ///  - nunca troca cartões durante uma jogada;
    ///  - pára após 2 erros seguidos, quando o apoio adaptativo está alto, ou se for desligado
    ///    pelo jogador ou pelo profissional;
    ///  - número máximo de brincadeiras por nível e intervalo mínimo entre elas;
    ///  - qualquer dica falsa é revelada como brincadeira logo a seguir.
    /// </summary>
    public class MemoryGameDistractionSystem : MonoBehaviour
    {
        [Header("Limites")]
        [SerializeField] private int maxPranksDivertido = 3;
        [SerializeField] private int maxPranksDesafio = 4;
        [Tooltip("Jogadas mínimas entre brincadeiras.")]
        [SerializeField] private int cooldownTurns = 2;
        [Range(0f, 1f)] [SerializeField] private float chanceDivertido = 0.3f;
        [Range(0f, 1f)] [SerializeField] private float chanceDesafio = 0.35f;
        [Tooltip("Pares trocados entre rondas no modo Desafio.")]
        [SerializeField] private int swapsBetweenRounds = 2;

        public const string PrankTag = "Brincadeira";

        private ActivityContext _ctx;
        private bool _allowedByDifficulty = true;
        private int _pranks;
        private int _turnsSinceLast;
        private bool _pendingReveal;

        private static AccessibilitySettings Settings =>
            AccessibilityManager.Instance != null ? AccessibilityManager.Instance.Settings : new AccessibilitySettings();

        public PrankMode Mode => Settings.prankMode;
        public bool Active => Settings.pranksEnabled && _allowedByDifficulty && Mode != PrankMode.Tranquilo;
        public int PranksThisLevel => _pranks;

        public void BeginLevel(ActivityContext ctx, LevelRuntimeParams p)
        {
            _ctx = ctx;
            _allowedByDifficulty = p.allowPranks;
            _pranks = 0;
            _turnsSinceLast = cooldownTurns; // permite uma brincadeira cedo
            _pendingReveal = false;
        }

        /// <summary>No modo Desafio (e com 3+ pares) o nível tem 2 rondas com troca de cartões entre elas.</summary>
        public int RoundsFor(LevelDefinition level) => Active && Mode == PrankMode.Desafio && level.pairs >= 3 ? 2 : 1;

        private int MaxPranks => Mode == PrankMode.Desafio ? maxPranksDesafio : maxPranksDivertido;

        private bool CanPrank(int consecutiveErrors)
        {
            return Active && _pranks < MaxPranks && _turnsSinceLast >= cooldownTurns && consecutiveErrors < 2;
        }

        /// <summary>Chamado depois de o jogador virar o primeiro cartão de uma jogada.</summary>
        public void OnFirstPick(MemoryCard first, IList<MemoryCard> cards, int consecutiveErrors)
        {
            if (!CanPrank(consecutiveErrors)) return;
            float chance = Mode == PrankMode.Desafio ? chanceDesafio : chanceDivertido;
            if (Random.value > chance) return;

            if (Mode == PrankMode.Desafio && Random.value < 0.6f)
            {
                // aponta para um cartão ERRADO, identificado como brincadeira
                var candidates = new List<MemoryCard>();
                foreach (var c in cards)
                    if (c != first && !c.IsMatched && !c.IsFaceUp && c.Symbol != first.Symbol) candidates.Add(c);
                if (candidates.Count == 0) return;
                var target = candidates[Random.Range(0, candidates.Count)];
                _ctx.assistant.SetState(AssistantState.Playful);
                _ctx.assistant.PointAt(target.WorldCenter, 2.2f, false);
                _ctx.conversation.Say(PhraseKey.PrankFakePoint, AssistantState.Playful, PrankTag);
                _pendingReveal = true;
            }
            else if (Random.value < 0.5f)
            {
                _ctx.conversation.Say(PhraseKey.PrankForgot, AssistantState.Confused, PrankTag);
            }
            else
            {
                // pequena distração visual opcional: o Zé dança enquanto comenta
                var gesture = Settings.visualDistractions && !AccessibilityManager.ReducedMotion
                    ? AssistantState.Playful
                    : AssistantState.Talking;
                _ctx.conversation.Say(PhraseKey.PrankComment, gesture, PrankTag);
            }
            _pranks++;
            _turnsSinceLast = 0;
        }

        /// <summary>Chamado depois do segundo cartão.</summary>
        public void AfterSecondPick(bool matched)
        {
            _turnsSinceLast++;
            if (_pendingReveal)
            {
                _pendingReveal = false;
                _ctx.assistant.StopPointing();
                if (!matched) _ctx.conversation.Say(PhraseKey.PrankReveal, AssistantState.Playful, PrankTag);
            }
        }

        /// <summary>
        /// Entre rondas (modo Desafio): troca a posição de alguns pares de cartões, à vista do jogador,
        /// com os cartões virados para baixo. A ronda seguinte começa com nova observação.
        /// </summary>
        public IEnumerator ShuffleBetweenRounds(List<MemoryCard> cards)
        {
            if (cards.Count < 4) yield break;
            yield return _ctx.conversation.SayAndWait(PhraseKey.PrankShuffle, AssistantState.Playful, PrankTag);
            for (int s = 0; s < swapsBetweenRounds; s++)
            {
                int a = Random.Range(0, cards.Count);
                int b = Random.Range(0, cards.Count - 1);
                if (b >= a) b++;
                var ca = cards[a];
                var cb = cards[b];
                ca.SetHighlight(true);
                cb.SetHighlight(true);
                yield return ca.Pulse(1.15f, 0.4f);
                int ia = ca.transform.GetSiblingIndex();
                int ib = cb.transform.GetSiblingIndex();
                ca.transform.SetSiblingIndex(ib);
                cb.transform.SetSiblingIndex(ia);
                yield return cb.Pulse(1.15f, 0.4f);
                ca.SetHighlight(false);
                cb.SetHighlight(false);
                yield return new WaitForSeconds(0.25f);
            }
        }
    }
}
