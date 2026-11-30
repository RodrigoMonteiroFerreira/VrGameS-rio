using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MenteAtiva
{
    /// <summary>
    /// Jogo da memória (níveis 1–5 da área Memória). Fases: observação (cartões virados para cima,
    /// tempo confortável) → escolha de pares. O Professor Zé ajuda, comenta e, consoante o modo,
    /// faz brincadeiras através do <see cref="MemoryGameDistractionSystem"/>.
    /// </summary>
    public class MemoryCardGame : ActivityBase
    {
        [SerializeField] private Transform boardAnchor;
        [SerializeField] private MemoryGameDistractionSystem distractions;
        [SerializeField] private Vector2 cardSizePx = new Vector2(190, 240);
        [Tooltip("Segundos que um par errado fica visível antes de voltar a virar.")]
        [SerializeField] private float mismatchShowSeconds = 1.4f;

        private Canvas _canvas;
        private TextMeshProUGUI _status;
        private RectTransform _grid;
        private GameObject _memorizeRoot;
        private RectTransform _memorizeFill;
        private bool _skipMemorize;
        private readonly List<MemoryCard> _cards = new List<MemoryCard>();
        private MemoryCard _first, _second;
        private bool _inputEnabled;
        private bool _hintRunning;
        private int _consecutiveErrors;

        public void SetAnchor(Transform anchor) => boardAnchor = anchor;
        public MemoryGameDistractionSystem Distractions => distractions;

        private void Build()
        {
            if (_canvas != null) return;
            _canvas = WorldUI.CreateCanvas("TabuleiroMemoria", boardAnchor != null ? boardAnchor : transform,
                new Vector2(1250, 820), Vector3.zero, Quaternion.identity);
            WorldUI.AddVertical(_canvas.gameObject, 16, 28);
            _status = WorldUI.CreateText(_canvas.transform, "", 46, TextAlignmentOptions.Center);
            _status.fontStyle = FontStyles.Bold;
            WorldUI.Layout(_status, 70);

            var mem = WorldUI.CreateRect("Memorizar", _canvas.transform);
            WorldUI.Layout(mem, 120);
            _memorizeRoot = mem.gameObject;
            var h = WorldUI.AddHorizontal(_memorizeRoot, 20);
            h.childForceExpandWidth = false;
            var barBg = WorldUI.CreatePanel("Barra", mem, new Color(1, 1, 1, 0.15f));
            WorldUI.Layout(barBg, 30, -1, 700).flexibleWidth = 1;
            var fill = WorldUI.CreatePanel("Preenchimento", barBg.transform, WorldUI.Theme.Secondary);
            _memorizeFill = fill.rectTransform;
            _memorizeFill.anchorMin = Vector2.zero;
            _memorizeFill.anchorMax = Vector2.one;
            _memorizeFill.offsetMin = _memorizeFill.offsetMax = Vector2.zero;
            WorldUI.CreateButton(mem, "Já memorizei", () => { _skipMemorize = true; ctx.conversation.NotifyPlayerInput(); }, 40, 100, ButtonRole.Secondary, 380);

            _grid = WorldUI.CreateRect("Cartoes", _canvas.transform);
            WorldUI.Layout(_grid, 560, 1);
            WorldUI.AddGrid(_grid.gameObject, cardSizePx, new Vector2(26, 26), 4);
        }

        public override void Hide()
        {
            if (_canvas != null) _canvas.gameObject.SetActive(false);
        }

        protected override IEnumerator RunActivity()
        {
            Build();
            _canvas.gameObject.SetActive(true);
            _memorizeRoot.SetActive(false);
            _consecutiveErrors = 0;
            distractions.BeginLevel(ctx, runtime);

            // o Zé vai para trás do tabuleiro e fecha o caderno
            yield return ctx.notebook.Close();
            if (ctx.assistantSpotBoard != null) yield return ctx.assistant.WalkTo(ctx.assistantSpotBoard.position);

            int pairs = Mathf.Clamp(level.pairs, 2, 8);
            int rounds = distractions.RoundsFor(level);
            stats.errorTolerance = (pairs / 2) * rounds;
            Deal(pairs);

            Instruct($"Observa os cartões e depois encontra os {pairs} pares.");
            _status.text = level.goal;
            yield return ctx.conversation.SayTextAndWait(level.goal, AssistantState.Talking);

            for (int r = 0; r < rounds; r++)
            {
                if (r > 0)
                {
                    foreach (var c in _cards) c.ResetForNewRound();
                    _status.text = "Ronda 2: o Professor Zé vai baralhar alguns cartões!";
                    yield return distractions.ShuffleBetweenRounds(_cards);
                }
                yield return ObservationPhase();
                yield return PlayPhase(pairs);
                stats.rounds += pairs;
            }

            _status.text = "Todos os pares encontrados!";
            ctx.assistant.SetState(AssistantState.Celebrating);
            yield return WaitSeconds(1.5f);
        }

        private void Deal(int pairs)
        {
            WorldUI.ClearChildren(_grid);
            _cards.Clear();
            var grid = _grid.GetComponent<GridLayoutGroup>();
            int total = pairs * 2;
            grid.constraintCount = total <= 4 ? total : total <= 6 ? 3 : total <= 8 ? 4 : total <= 10 ? 5 : 4;
            float scale = total >= 12 ? 0.85f : 1f;
            grid.cellSize = cardSizePx * scale;

            var symbols = QuestionBank.Shuffle(QuestionBank.Objects, new System.Random()).Take(pairs).ToList();
            var colors = QuestionBank.Shuffle(MemoryCard.Palette, new System.Random()).ToList();
            var deck = new List<(string sym, Color col)>();
            for (int i = 0; i < pairs; i++)
            {
                deck.Add((symbols[i], colors[i % colors.Count]));
                deck.Add((symbols[i], colors[i % colors.Count]));
            }
            deck = QuestionBank.Shuffle(deck, new System.Random());
            foreach (var (sym, col) in deck)
                _cards.Add(MemoryCard.Create(_grid, sym, col, OnCardClicked));
            SetInput(false);
        }

        private IEnumerator ObservationPhase()
        {
            SetInput(false);
            foreach (var c in _cards) StartCoroutine(c.Flip(true));
            _status.text = "Observa bem onde está cada cartão.";
            ctx.conversation.Say(PhraseKey.MemorizeStart, AssistantState.Talking);

            float seconds = Mathf.Max(4f, runtime.observationSeconds);
            _skipMemorize = false;
            _memorizeRoot.SetActive(true);
            float t = 0f;
            while (t < seconds && !_skipMemorize)
            {
                t += Time.deltaTime;
                _memorizeFill.anchorMax = new Vector2(1f - t / seconds, 1f);
                yield return null;
            }
            _memorizeRoot.SetActive(false);
            foreach (var c in _cards) StartCoroutine(c.Flip(false));
            yield return WaitSeconds(0.4f);
        }

        private IEnumerator PlayPhase(int pairs)
        {
            _status.text = "Encontra os pares!";
            Instruct("Escolhe dois cartões iguais. Carrega num cartão para o virar.");
            ctx.conversation.Say(PhraseKey.MemoryChoose, AssistantState.Talking);
            ctx.assistant.SetBaseState(AssistantState.Listening);
            ctx.conversation.BeginIdleWatch(runtime.idleSecondsBeforeNudge, () => ctx.hud?.PulseHelp());

            int found = 0;
            while (found < pairs)
            {
                _first = _second = null;
                SetInput(true);
                while (_first == null) yield return null;
                yield return _first.Flip(true);
                distractions.OnFirstPick(_first, _cards, _consecutiveErrors);

                while (_second == null) yield return null;
                SetInput(false);
                yield return _second.Flip(true);
                ctx.conversation.NotifyPlayerInput();

                bool match = _first.Symbol == _second.Symbol;
                distractions.AfterSecondPick(match);
                if (match)
                {
                    found++;
                    stats.correct++;
                    _consecutiveErrors = 0;
                    _first.SetMatched();
                    _second.SetMatched();
                    ctx.assistant.StopPointing();
                    if (found < pairs) ctx.conversation.Say(PhraseKey.MemoryMatch, AssistantState.Celebrating);
                    else ctx.conversation.ReactCorrect();
                    _status.text = $"Pares encontrados: {found} de {pairs}";
                }
                else
                {
                    stats.errors++;
                    _consecutiveErrors++;
                    yield return WaitSeconds(mismatchShowSeconds);
                    StartCoroutine(_first.Flip(false));
                    yield return _second.Flip(false);
                    if (_consecutiveErrors >= 2 || Random.value < 0.4f)
                        ctx.conversation.ReactIncorrect(_consecutiveErrors, runtime.errorsBeforeHintOffer);
                    if (runtime.autoHints && _consecutiveErrors >= 3)
                        yield return GiveHint(null);
                }
            }
            ctx.conversation.EndIdleWatch();
            ctx.assistant.SetBaseState(AssistantState.Idle);
        }

        private void OnCardClicked(MemoryCard card)
        {
            if (!_inputEnabled || card.IsMatched || card.IsFaceUp || _hintRunning) return;
            ctx.conversation.NotifyPlayerInput();
            if (_first == null) { _first = card; card.SetInteractable(false); }
            else if (_second == null && card != _first) { _second = card; SetInput(false); }
        }

        private void SetInput(bool enabled)
        {
            _inputEnabled = enabled;
            foreach (var c in _cards) c.SetInteractable(enabled && !c.IsFaceUp);
        }

        public override void RequestHint()
        {
            if (!IsRunning || !_inputEnabled || _hintRunning) return;
            StartCoroutine(GiveHint(_first));
        }

        /// <summary>Pista: o Zé aponta para o par certo e deixa espreitar por instantes.</summary>
        private IEnumerator GiveHint(MemoryCard openCard)
        {
            _hintRunning = true;
            stats.hints++;
            ctx.conversation.NotifyPlayerInput();
            bool wasEnabled = _inputEnabled;
            SetInput(false);

            MemoryCard a, b;
            if (openCard != null && !openCard.IsMatched)
            {
                a = openCard;
                b = _cards.FirstOrDefault(c => c != openCard && c.Symbol == openCard.Symbol);
            }
            else
            {
                var hidden = _cards.Where(c => !c.IsMatched && !c.IsFaceUp).ToList();
                a = hidden.Count > 0 ? hidden[Random.Range(0, hidden.Count)] : null;
                b = a != null ? _cards.FirstOrDefault(c => c != a && c.Symbol == a.Symbol) : null;
            }

            if (b != null)
            {
                ctx.conversation.Say(PhraseKey.HintPointing, AssistantState.Helping);
                ctx.assistant.PointAt(b.WorldCenter, 2.4f);
                b.SetHighlight(true);
                bool peekA = a != null && !a.IsFaceUp;
                if (peekA) yield return a.Flip(true);
                yield return b.Flip(true);
                yield return WaitSeconds(1.4f * runtime.support);
                yield return b.Flip(false);
                if (peekA) yield return a.Flip(false);
                b.SetHighlight(false);
            }

            _hintRunning = false;
            if (wasEnabled) SetInput(true);
            if (_first != null) _first.SetInteractable(false);
        }
    }
}
