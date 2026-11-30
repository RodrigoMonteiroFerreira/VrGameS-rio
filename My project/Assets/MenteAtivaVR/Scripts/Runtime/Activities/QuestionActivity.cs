using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MenteAtiva
{
    /// <summary>
    /// Atividade de perguntas com resposta por botões grandes. Usada nas áreas de Atenção,
    /// Raciocínio, Linguagem, Vida Diária e na sequência de memória (nível 6).
    /// O Professor Zé escreve e desenha os dados no caderno 3D; o painel mostra a pergunta.
    /// </summary>
    public class QuestionActivity : ActivityBase
    {
        [Tooltip("Ponto onde o painel de perguntas aparece.")]
        [SerializeField] private Transform panelAnchor;
        [SerializeField] private Vector2 panelSizePx = new Vector2(900, 840);
        [Tooltip("Erros na mesma pergunta antes de o Zé mostrar a resposta com calma.")]
        [SerializeField] private int maxErrorsPerRound = 2;

        private Canvas _canvas;
        private TextMeshProUGUI _title, _prompt, _hintLine;
        private RectTransform _options;
        private GameObject _memorizeRoot;
        private RectTransform _memorizeFill;
        private bool _skipMemorize;
        private QuestionRound _current;
        private int _answer = -1;
        private readonly List<Button> _buttons = new List<Button>();
        private bool _hintGivenThisRound;

        public void SetAnchor(Transform anchor) => panelAnchor = anchor;

        private void Build()
        {
            if (_canvas != null) return;
            _canvas = WorldUI.CreateCanvas("PainelPerguntas", panelAnchor != null ? panelAnchor : transform, panelSizePx, Vector3.zero, Quaternion.identity);
            WorldUI.AddVertical(_canvas.gameObject, 18, 36);

            _title = WorldUI.CreateText(_canvas.transform, "", 40, TextAlignmentOptions.Center, TextRole.Title);
            WorldUI.Layout(_title, 60);
            _prompt = WorldUI.CreateText(_canvas.transform, "", 58, TextAlignmentOptions.Center);
            _prompt.fontStyle = FontStyles.Bold;
            WorldUI.Layout(_prompt, 170);

            // barra de memorização
            var mem = WorldUI.CreateRect("Memorizar", _canvas.transform);
            WorldUI.Layout(mem, 150);
            _memorizeRoot = mem.gameObject;
            WorldUI.AddVertical(_memorizeRoot, 10, 0);
            var barBg = WorldUI.CreatePanel("Barra", mem, new Color(1, 1, 1, 0.15f));
            WorldUI.Layout(barBg, 26);
            var fill = WorldUI.CreatePanel("Preenchimento", barBg.transform, WorldUI.Theme.Secondary);
            _memorizeFill = fill.rectTransform;
            _memorizeFill.anchorMin = Vector2.zero;
            _memorizeFill.anchorMax = new Vector2(1, 1);
            _memorizeFill.offsetMin = _memorizeFill.offsetMax = Vector2.zero;
            WorldUI.CreateButton(mem, "Já memorizei", () => { _skipMemorize = true; ctx.conversation.NotifyPlayerInput(); }, 40, 100, ButtonRole.Secondary);

            var opts = WorldUI.CreateRect("Opcoes", _canvas.transform);
            WorldUI.Layout(opts, 340, 1);
            var grid = WorldUI.AddGrid(opts.gameObject, new Vector2(400, 150), new Vector2(24, 24), 2);
            grid.childAlignment = TextAnchor.UpperCenter;
            _options = opts;

            _hintLine = WorldUI.CreateText(_canvas.transform, "", 36, TextAlignmentOptions.Center, TextRole.Dim);
            _hintLine.fontStyle = FontStyles.Italic;
            WorldUI.Layout(_hintLine, 80);
        }

        public override void Hide()
        {
            if (_canvas != null) _canvas.gameObject.SetActive(false);
        }

        protected override IEnumerator RunActivity()
        {
            Build();
            _canvas.gameObject.SetActive(true);
            _title.text = $"{AreaInfo.DisplayName(level.area)} · Nível {level.index} — {level.title}";
            _prompt.text = level.goal;
            ClearOptions();
            _memorizeRoot.SetActive(false);
            _hintLine.text = "";

            // o Zé vai para junto do caderno
            if (ctx.assistantSpotNotebook != null) yield return ctx.assistant.WalkTo(ctx.assistantSpotNotebook.position);
            yield return ctx.notebook.Open();
            yield return ctx.notebook.EraseAll();

            var rounds = QuestionBank.Generate(level, Random.Range(0, int.MaxValue), runtime.optionCount);
            Instruct(level.goal);
            yield return ctx.conversation.SayTextAndWait(level.goal, AssistantState.Talking);

            for (int r = 0; r < rounds.Count; r++)
            {
                yield return RunRound(rounds[r], r, rounds.Count);
                yield return WaitSeconds(0.6f);
            }
            ctx.conversation.EndIdleWatch();
        }

        private IEnumerator RunRound(QuestionRound q, int index, int total)
        {
            _current = q;
            _answer = -1;
            _hintGivenThisRound = false;
            stats.rounds++;
            ClearOptions();
            _hintLine.text = "";
            _title.text = $"{AreaInfo.DisplayName(level.area)} · Nível {level.index} — Pergunta {index + 1} de {total}";
            _prompt.text = "O Professor Zé está a escrever no caderno...";

            if (!ctx.notebook.IsOpen) yield return ctx.notebook.Open();
            yield return ctx.notebook.EraseAll();

            if (!string.IsNullOrEmpty(q.notebookText))
            {
                if (index == 0) ctx.conversation.Say(PhraseKey.WriteNote);
                yield return ctx.notebook.Write(q.notebookText, false);
            }
            if (q.drawing == NotebookDrawing.Clock)
                yield return ctx.notebook.DrawClock(new Vector2(0.5f, 0.38f), 0.3f, q.clockHour, q.clockMinute);

            if (q.hideNotebookBeforeAnswer)
            {
                float seconds = Mathf.Max(3f, q.memorizeSeconds * runtime.support);
                _prompt.text = "Memoriza o que está no caderno.";
                Instruct("Memoriza o que está escrito no caderno. Quando estiveres pronto, carrega em «Já memorizei».");
                yield return ctx.conversation.SayTextAndWait("Lê com calma e tenta memorizar.", AssistantState.Talking);
                yield return MemorizeTimer(seconds);
                ctx.conversation.SayText("Vou fechar o caderno.");
                yield return ctx.notebook.Close();
            }

            // pergunta
            _prompt.text = q.prompt;
            Instruct(q.Spoken);
            BuildOptions(q);
            ctx.assistant.SetBaseState(AssistantState.Listening);
            ctx.conversation.SayText(q.Spoken, AssistantState.Talking);
            ctx.conversation.BeginIdleWatch(runtime.idleSecondsBeforeNudge, HighlightHintButton);

            int roundErrors = 0;
            int consecutive = 0;
            while (true)
            {
                while (_answer < 0) yield return null;
                int chosen = _answer;
                _answer = -1;
                ctx.conversation.NotifyPlayerInput();

                if (chosen == q.correctIndex)
                {
                    stats.correct++;
                    WorldUI.SetButtonRole(_buttons[chosen], ButtonRole.Success);
                    SetButtonsInteractable(false);
                    ctx.conversation.ReactCorrect();
                    if (!ctx.notebook.IsOpen) yield return ctx.notebook.Open();
                    yield return ctx.notebook.DrawCheck(new Vector2(0.82f, 0.15f));
                    break;
                }

                stats.errors++;
                roundErrors++;
                consecutive++;
                WorldUI.SetButtonRole(_buttons[chosen], ButtonRole.Danger);
                _buttons[chosen].interactable = false;

                if (roundErrors >= maxErrorsPerRound || RemainingOptions() <= 1)
                {
                    // mostra a resposta com calma, sem penalizar mais
                    SetButtonsInteractable(false);
                    WorldUI.SetButtonRole(_buttons[q.correctIndex], ButtonRole.Success);
                    ctx.conversation.EndIdleWatch();
                    yield return ctx.conversation.SayAndWait(PhraseKey.RevealAnswer, AssistantState.Helping);
                    if (!ctx.notebook.IsOpen) yield return ctx.notebook.Open();
                    yield return ctx.notebook.Write("→ " + q.CorrectAnswer, true);
                    if (!string.IsNullOrEmpty(q.explanation))
                        yield return ctx.conversation.SayTextAndWait(q.explanation, AssistantState.Talking);
                    break;
                }
                ctx.conversation.ReactIncorrect(consecutive, runtime.errorsBeforeHintOffer);
                if (runtime.autoHints && !_hintGivenThisRound) yield return GiveHint();
            }

            ctx.conversation.EndIdleWatch();
            ctx.assistant.SetBaseState(AssistantState.Idle);
            yield return WaitSeconds(1.2f);
        }

        private IEnumerator MemorizeTimer(float seconds)
        {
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
        }

        private void BuildOptions(QuestionRound q)
        {
            ClearOptions();
            var grid = _options.GetComponent<GridLayoutGroup>();
            int n = q.options.Count;
            grid.constraintCount = n <= 2 ? 1 : 2;
            grid.cellSize = n <= 2 ? new Vector2(700, 140) : new Vector2(400, 140);
            for (int i = 0; i < n; i++)
            {
                int idx = i;
                var b = WorldUI.CreateButton(_options, q.options[i], () => _answer = idx, 62, 140, ButtonRole.Primary);
                _buttons.Add(b);
            }
        }

        private void ClearOptions()
        {
            _buttons.Clear();
            if (_options != null) WorldUI.ClearChildren(_options);
        }

        private int RemainingOptions()
        {
            int n = 0;
            foreach (var b in _buttons) if (b.interactable) n++;
            return n;
        }

        private void SetButtonsInteractable(bool v)
        {
            foreach (var b in _buttons) b.interactable = v;
        }

        private void HighlightHintButton()
        {
            if (ctx.hud != null) ctx.hud.PulseHelp();
        }

        public override void RequestHint()
        {
            if (!IsRunning || _current == null || _buttons.Count == 0) return;
            StartCoroutine(GiveHint());
        }

        private IEnumerator GiveHint()
        {
            if (_current == null) yield break;
            ctx.conversation.NotifyPlayerInput();
            if (!_hintGivenThisRound) stats.hints++;
            _hintGivenThisRound = true;
            _hintLine.text = "Pista: " + _current.hint;
            ctx.assistant.SetState(AssistantState.Helping, 2.5f);
            ctx.conversation.SayText(_current.hint, AssistantState.Helping);

            if (ctx.notebook.IsOpen && !_current.hideNotebookBeforeAnswer)
            {
                if (level.type == ActivityType.AttentionCount)
                {
                    yield return ctx.notebook.UnderlineLines();
                }
                else
                {
                    // aponta para o texto escrito no caderno
                    var p = ctx.notebook.PageToWorld(new Vector2(0.5f, 0.75f));
                    ctx.assistant.PointAt(p, 2.5f);
                }
            }
            else if (_current.hideNotebookBeforeAnswer && _buttons.Count > 2)
            {
                // apoio extra: desativa uma opção errada
                for (int i = 0; i < _buttons.Count; i++)
                {
                    if (i != _current.correctIndex && _buttons[i].interactable)
                    {
                        _buttons[i].interactable = false;
                        break;
                    }
                }
            }
        }
    }
}
