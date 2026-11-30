using System.Collections;
using UnityEngine;

namespace MenteAtiva
{
    /// <summary>Contadores de uma atividade em curso.</summary>
    public class ActivityStats
    {
        public int rounds;
        public int correct;
        public int errors;
        public int hints;
        /// <summary>Erros "normais" que não contam para o ajuste (ex.: tentativas no jogo de pares).</summary>
        public int errorTolerance;
        public float startTime;
        public bool aborted;

        public PerformanceSample ToSample(float expectedSeconds) => new PerformanceSample
        {
            correct = correct,
            errors = Mathf.Max(0, errors - errorTolerance),
            hints = hints,
            rounds = Mathf.Max(1, rounds),
            durationSeconds = Time.time - startTime,
            expectedSeconds = expectedSeconds
        };
    }

    /// <summary>Referências partilhadas pelas atividades.</summary>
    public class ActivityContext
    {
        public VirtualAssistantController assistant;
        public AssistantConversationManager conversation;
        public VirtualNotebook notebook;
        public Transform assistantSpotNotebook;
        public Transform assistantSpotBoard;
        public ActivityHUD hud;
    }

    /// <summary>Base comum das atividades (jogo de pares e atividades de perguntas).</summary>
    public abstract class ActivityBase : MonoBehaviour
    {
        protected ActivityContext ctx;
        protected LevelDefinition level;
        protected LevelRuntimeParams runtime;
        protected ActivityStats stats;

        public bool IsRunning { get; protected set; }
        public string CurrentInstruction { get; protected set; }

        public void Setup(ActivityContext context) => ctx = context;

        public IEnumerator Run(LevelDefinition def, LevelRuntimeParams p, ActivityStats s)
        {
            level = def;
            runtime = p;
            stats = s;
            stats.startTime = Time.time;
            IsRunning = true;
            yield return RunActivity();
            IsRunning = false;
            ctx.conversation.EndIdleWatch();
            ctx.assistant.SetBaseState(AssistantState.Idle);
            ctx.assistant.StopPointing();
            Hide();
        }

        protected abstract IEnumerator RunActivity();

        /// <summary>O jogador carregou em «Ajuda».</summary>
        public abstract void RequestHint();

        public abstract void Hide();

        /// <summary>Termina a atividade (ex.: voltar ao menu a partir da pausa).</summary>
        public virtual void Abort()
        {
            stats.aborted = true;
            StopAllCoroutines();
            IsRunning = false;
            ctx.conversation.EndIdleWatch();
            ctx.assistant.StopPointing();
            Hide();
        }

        protected void Instruct(string text)
        {
            CurrentInstruction = text;
        }

        protected IEnumerator WaitSeconds(float s)
        {
            float t = 0f;
            while (t < s) { t += Time.deltaTime; yield return null; }
        }
    }
}
