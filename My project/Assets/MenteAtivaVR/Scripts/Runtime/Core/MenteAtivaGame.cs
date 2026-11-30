using System.Collections;
using UnityEngine;

namespace MenteAtiva
{
    /// <summary>
    /// Orquestra o fluxo do jogo: boas-vindas → nome → menu → atividade → resultados,
    /// com pausa a qualquer momento, painel profissional, recentrar a vista e dificuldade adaptativa.
    /// </summary>
    public class MenteAtivaGame : MonoBehaviour
    {
        public enum Flow { Intro, Name, Menu, Activity, Results, Paused, Professional }

        [Header("Professor Zé")]
        [SerializeField] private VirtualAssistantController assistant;
        [SerializeField] private AssistantConversationManager conversation;
        [SerializeField] private VirtualNotebook notebook;

        [Header("Interface")]
        [SerializeField] private PlayerNameInput nameInput;
        [SerializeField] private GameScreens screens;
        [SerializeField] private ActivityHUD hud;
        [SerializeField] private ProfessionalDashboard dashboard;

        [Header("Atividades")]
        [SerializeField] private MemoryCardGame memoryGame;
        [SerializeField] private QuestionActivity questionActivity;

        [Header("Palco (tudo o que acompanha o jogador)")]
        [SerializeField] private Transform stageRoot;
        [Tooltip("Filho do palco com os painéis: sobe/desce com a altura dos olhos (o resto fica no chão).")]
        [SerializeField] private Transform uiHeightRoot;
        [SerializeField] private Transform spotNotebook;
        [SerializeField] private Transform spotBoard;
        [Tooltip("Altura dos olhos para a qual o palco foi desenhado (jogador sentado).")]
        [SerializeField] private float designEyeHeight = 1.2f;
        [SerializeField] private bool recenterOnStart = true;

        private Flow _flow = Flow.Intro;
        private Flow _flowBeforePause;
        private ActivityBase _activity;
        private Coroutine _levelRoutine;
        private LevelDefinition _lastLevel;
        private ActivityContext _ctx;

        public Flow CurrentFlow => _flow;

        private void Start()
        {
            _ctx = new ActivityContext
            {
                assistant = assistant,
                conversation = conversation,
                notebook = notebook,
                assistantSpotNotebook = spotNotebook,
                assistantSpotBoard = spotBoard,
                hud = hud
            };
            memoryGame.Setup(_ctx);
            questionActivity.Setup(_ctx);

            nameInput.OnNameConfirmed += OnNameConfirmed;
            screens.OnPlayLevel += PlayLevel;
            screens.OnSwitchPlayer += () => StartCoroutine(AskName(false));
            screens.OnResume += Resume;
            screens.OnBackToMenu += BackToMenu;
            screens.OnRecenter += Recenter;
            hud.OnRepeat += Repeat;
            hud.OnHelp += Help;
            hud.OnMute += () => { AccessibilityManager.Instance.ToggleMute(); if (!AccessibilityManager.Instance.Settings.voiceEnabled) assistant.Voice.StopSpeaking(); };
            hud.OnPause += TogglePause;
            hud.OnProfessional += OpenProfessional;
            dashboard.OnClosed += CloseProfessional;

            hud.Build();
            hud.SetHelpEnabled(false);
            StartCoroutine(IntroFlow());
        }

        // ------------------------------------------------------------------ fluxo

        private IEnumerator IntroFlow()
        {
            _flow = Flow.Intro;
            yield return null; // espera um frame pela pose da cabeça
            if (recenterOnStart) Recenter();
            yield return new WaitForSeconds(0.8f);
            yield return notebook.Open();
            assistant.SetState(AssistantState.Playful, 1.5f);
            yield return conversation.SayAndWait(PhraseKey.Greeting);
            yield return AskName(true);
        }

        private IEnumerator AskName(bool firstTime)
        {
            _flow = Flow.Name;
            screens.Hide();
            hud.SetHelpEnabled(false);
            nameInput.Show(PlayerProfileManager.Instance.Profiles);
            assistant.SetBaseState(AssistantState.Listening);
            yield return conversation.SayAndWait(PhraseKey.AskName);
        }

        private void OnNameConfirmed(string playerName)
        {
            nameInput.Hide();
            StartCoroutine(WelcomePlayer(playerName));
        }

        private IEnumerator WelcomePlayer(string playerName)
        {
            var profile = PlayerProfileManager.Instance.SelectOrCreate(playerName, out bool isNew);
            notebook.SetNotesHeader(profile.name);
            assistant.SetBaseState(AssistantState.Idle);

            conversation.Say(isNew ? PhraseKey.NiceToMeet : PhraseKey.ReturnPlayer, AssistantState.Celebrating);
            // o Zé escreve o nome do jogador no caderno
            if (spotNotebook != null) yield return assistant.WalkTo(spotNotebook.position);
            yield return notebook.EraseAll();
            yield return notebook.Write($"Olá, {profile.name}!", false);
            yield return notebook.DrawStar(new Vector2(0.8f, 0.6f));
            while (assistant.Voice.IsSpeaking) yield return null;
            ShowMenu();
        }

        private void ShowMenu()
        {
            _flow = Flow.Menu;
            hud.SetHelpEnabled(false);
            assistant.SetBaseState(AssistantState.Idle);
            screens.ShowMenu();
            conversation.Say(PhraseKey.MenuPrompt);
        }

        private void PlayLevel(LevelDefinition level)
        {
            if (_levelRoutine != null) return;
            screens.Hide();
            _levelRoutine = StartCoroutine(RunLevel(level));
        }

        private IEnumerator RunLevel(LevelDefinition level)
        {
            _flow = Flow.Activity;
            _lastLevel = level;
            var profile = PlayerProfileManager.Instance.Current;
            var area = profile.GetArea(level.area);
            var p = AdaptiveDifficultyManager.Instance.GetParams(level, area);
            var stats = new ActivityStats();
            var started = TimeUtil.NowIso();

            _activity = level.type == ActivityType.MemoryPairs ? (ActivityBase)memoryGame : questionActivity;
            hud.SetHelpEnabled(true);
            conversation.Say(PhraseKey.LevelIntro, AssistantState.Talking);

            yield return _activity.Run(level, p, stats);
            hud.SetHelpEnabled(false);
            _activity = null;

            if (stats.aborted) { _levelRoutine = null; yield break; }

            var adj = AdaptiveDifficultyManager.Instance.Evaluate(area, level, stats.ToSample(level.ExpectedSeconds));
            var result = new ActivityResult
            {
                levelId = level.id,
                area = level.area,
                levelIndex = level.index,
                startedUtc = started,
                durationSeconds = Time.time - stats.startTime,
                rounds = stats.rounds,
                correct = stats.correct,
                errors = stats.errors,
                hintsUsed = stats.hints,
                score = adj.score,
                completed = adj.completed,
                decision = (int)adj.decision,
                prankMode = level.type == ActivityType.MemoryPairs
                    ? (AccessibilityManager.Instance.Settings.pranksEnabled ? AreaInfo.PrankModeName(AccessibilityManager.Instance.Settings.prankMode) : "Desligadas")
                    : "-"
            };
            PlayerProgressManager.Instance.RecordResult(result, adj.completed);

            _flow = Flow.Results;
            if (spotNotebook != null) assistant.WalkTo(spotNotebook.position);
            screens.ShowResults(level, result, adj, ContinueAfterResults, () => PlayLevel(level));

            if (adj.completed)
            {
                notebook.SaveNote($"{AreaInfo.DisplayName(level.area)} {level.index}: concluído");
                assistant.SetState(AssistantState.Celebrating);
                yield return conversation.SayAndWait(PhraseKey.LevelComplete, AssistantState.Celebrating);
            }
            else
            {
                yield return conversation.SayAndWait(PhraseKey.LevelRetry, AssistantState.Talking);
            }
            if (adj.decision == DifficultyDecision.StepUp) conversation.Say(PhraseKey.LevelHarder, AssistantState.Playful);
            else if (adj.decision == DifficultyDecision.StepDown) conversation.Say(PhraseKey.LevelEasier, AssistantState.Talking);

            _levelRoutine = null;
        }

        private void ContinueAfterResults()
        {
            if (_lastLevel == null) { ShowMenu(); return; }
            PlayLevel(CognitiveLevelManager.Instance.GetRecommended(_lastLevel.area));
        }

        // ------------------------------------------------------------------ controlos

        private void Repeat()
        {
            conversation.NotifyPlayerInput();
            if (_activity != null && _activity.IsRunning && !string.IsNullOrEmpty(_activity.CurrentInstruction))
                conversation.SayText(_activity.CurrentInstruction, AssistantState.Talking);
            else
                assistant.Voice.RepeatLast();
        }

        private void Help()
        {
            conversation.NotifyPlayerInput();
            if (_activity != null && _activity.IsRunning) _activity.RequestHint();
        }

        public void TogglePause()
        {
            if (_flow == Flow.Paused) Resume();
            else Pause();
        }

        public void Pause()
        {
            if (_flow == Flow.Paused || _flow == Flow.Professional) return;
            _flowBeforePause = _flow;
            _flow = Flow.Paused;
            assistant.Voice.StopSpeaking();
            conversation.Paused = true;
            PlayerProgressManager.Instance?.SetPaused(true);
            Time.timeScale = 0f;
            nameInput.Hide();
            screens.ShowPause(_flowBeforePause == Flow.Activity);
            assistant.SetState(AssistantState.Idle);
        }

        private void Resume()
        {
            if (_flow != Flow.Paused) return;
            Time.timeScale = 1f;
            conversation.Paused = false;
            PlayerProgressManager.Instance?.SetPaused(false);
            _flow = _flowBeforePause;
            screens.Hide();
            switch (_flow)
            {
                case Flow.Menu: screens.ShowMenu(); break;
                case Flow.Name: nameInput.Show(PlayerProfileManager.Instance.Profiles); break;
                case Flow.Results: screens.ShowMenu(); _flow = Flow.Menu; break;
            }
            conversation.Say(PhraseKey.Resume);
        }

        private void BackToMenu()
        {
            Time.timeScale = 1f;
            conversation.Paused = false;
            PlayerProgressManager.Instance?.SetPaused(false);
            if (_levelRoutine != null) { StopCoroutine(_levelRoutine); _levelRoutine = null; }
            if (_activity != null) { _activity.Abort(); _activity = null; }
            notebook.ClearInstant();
            if (spotNotebook != null) assistant.WalkTo(spotNotebook.position);
            ShowMenu();
        }

        private void OpenProfessional()
        {
            if (_flow == Flow.Professional) return;
            if (_flow != Flow.Paused) Pause();
            screens.Hide();
            _flow = Flow.Professional;
            dashboard.Open();
        }

        private void CloseProfessional()
        {
            _flow = Flow.Paused;
            if (PlayerProfileManager.Instance.Current == null)
            {
                // o perfil atual foi apagado: volta à identificação
                Time.timeScale = 1f;
                conversation.Paused = false;
                if (_activity != null) { _activity.Abort(); _activity = null; }
                if (_levelRoutine != null) { StopCoroutine(_levelRoutine); _levelRoutine = null; }
                StartCoroutine(AskName(false));
                return;
            }
            screens.ShowPause(_flowBeforePause == Flow.Activity);
        }

        /// <summary>
        /// Coloca o palco à frente do jogador (posição e direção). O palco fica assente no chão;
        /// os painéis sobem ou descem para ficarem à altura dos olhos (sentado ou de pé).
        /// </summary>
        public void Recenter()
        {
            var cam = Camera.main;
            if (cam == null || stageRoot == null) return;
            Vector3 fwd = cam.transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
            var head = cam.transform.position;
            float floorY = stageRoot.position.y;
            stageRoot.SetPositionAndRotation(new Vector3(head.x, floorY, head.z), Quaternion.LookRotation(fwd.normalized));
            if (uiHeightRoot != null)
            {
                float offset = Mathf.Clamp(head.y - floorY - designEyeHeight, -0.25f, 0.6f);
                uiHeightRoot.localPosition = new Vector3(0f, offset, 0f);
            }
        }

        // pausa automática quando o utilizador tira os óculos ou a app perde o foco
        private void OnApplicationFocus(bool focus)
        {
            if (!focus && (_flow == Flow.Activity || _flow == Flow.Menu)) Pause();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused && (_flow == Flow.Activity || _flow == Flow.Menu)) Pause();
        }
    }
}
