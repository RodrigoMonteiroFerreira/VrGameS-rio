using System;
using System.Collections.Generic;
using UnityEngine;

namespace MenteAtiva
{
    public enum PhraseKey
    {
        Greeting,
        AskName,
        NiceToMeet,
        ReturnPlayer,
        MenuPrompt,
        Correct,
        Incorrect,
        RevealAnswer,
        Idle,
        OfferHint,
        Encourage,
        LevelIntro,
        LevelComplete,
        LevelRetry,
        LevelEasier,
        LevelHarder,
        Pause,
        Resume,
        Goodbye,
        MemorizeStart,
        MemoryChoose,
        MemoryMatch,
        WriteNote,
        PrankComment,
        PrankForgot,
        PrankFakePoint,
        PrankReveal,
        PrankShuffle,
        HintPointing,
        DidNotHear
    }

    [Serializable]
    public class PhraseSet
    {
        public PhraseKey key;
        [TextArea(1, 3)] public List<string> lines = new List<string>();
    }

    /// <summary>
    /// Personalidade do Professor Zé: frases curtas, calorosas e brincalhonas em português europeu.
    /// As frases podem ser editadas no Inspector. Use {nome} para inserir o nome do jogador.
    /// Regra de ouro: nunca humilhar, infantilizar ou criticar.
    /// </summary>
    public class AssistantPersonality : MonoBehaviour
    {
        [Tooltip("Nome do assistente, usado nas falas.")]
        public string assistantName = "Professor Zé";

        [Range(0f, 1f)]
        [Tooltip("Quão brincalhão é o Zé nos comentários (afeta frequência de piadas).")]
        public float playfulness = 0.6f;

        [SerializeField] private List<PhraseSet> phrases = new List<PhraseSet>();

        private readonly Dictionary<PhraseKey, int> _lastIndex = new Dictionary<PhraseKey, int>();
        private readonly System.Random _rng = new System.Random();

        private void Reset() => LoadDefaults();

        private void Awake()
        {
            if (phrases == null || phrases.Count == 0) LoadDefaults();
            // acrescenta categorias novas que ainda não existam no Inspector
            var defaults = DefaultPhrases();
            foreach (var d in defaults)
                if (!phrases.Exists(p => p.key == d.key)) phrases.Add(d);
        }

        public string Get(PhraseKey key, string playerName = null)
        {
            var set = phrases.Find(p => p.key == key);
            if (set == null || set.lines.Count == 0) return "";
            int idx = _rng.Next(set.lines.Count);
            if (set.lines.Count > 1 && _lastIndex.TryGetValue(key, out int last) && last == idx)
                idx = (idx + 1) % set.lines.Count;
            _lastIndex[key] = idx;
            return Format(set.lines[idx], playerName);
        }

        public static string Format(string line, string playerName)
        {
            if (string.IsNullOrEmpty(playerName))
            {
                // remove ", {nome}" ou "{nome}, " de forma natural
                line = line.Replace(", {nome}", "").Replace("{nome}, ", "").Replace("{nome}!", "").Replace("{nome}", "");
                return line.Trim();
            }
            return line.Replace("{nome}", playerName);
        }

        [ContextMenu("Repor frases originais")]
        public void LoadDefaults() => phrases = DefaultPhrases();

        private static List<PhraseSet> DefaultPhrases()
        {
            PhraseSet S(PhraseKey k, params string[] l) => new PhraseSet { key = k, lines = new List<string>(l) };
            return new List<PhraseSet>
            {
                S(PhraseKey.Greeting,
                    "Olá! Eu sou o Professor Zé. Que bom ter-te aqui!",
                    "Muito bom dia! Eu sou o Professor Zé, o teu companheiro de jogos."),
                S(PhraseKey.AskName, "Olá! Como te chamas?"),
                S(PhraseKey.NiceToMeet,
                    "Muito prazer, {nome}! Vamos divertir-nos um bocadinho?",
                    "Que nome tão bonito, {nome}! Vamos começar?"),
                S(PhraseKey.ReturnPlayer,
                    "Olá outra vez, {nome}! Que bom ver-te!",
                    "{nome}! Já tinha saudades. Vamos a isto?"),
                S(PhraseKey.MenuPrompt,
                    "Então, {nome}, o que te apetece treinar hoje?",
                    "Escolhe uma atividade, {nome}. Eu vou contigo!",
                    "Então, {nome}, vamos exercitar um bocadinho a memória?"),
                S(PhraseKey.Correct,
                    "Muito bem, {nome}! Estás com a memória afinada!",
                    "Isso mesmo! Bem pensado!",
                    "Certíssimo! Assim é que é!",
                    "Excelente, {nome}!",
                    "Boa! Nem eu fazia melhor!"),
                S(PhraseKey.Incorrect,
                    "Quase! Vamos tentar mais uma vez?",
                    "Não faz mal, {nome}. Tenta outra vez, com calma.",
                    "Hmm, essa não era. Mas estás perto!",
                    "Errar faz parte do treino. Outra vez?"),
                S(PhraseKey.RevealAnswer,
                    "Esta era difícil! Eu explico.",
                    "Vamos ver juntos a resposta."),
                S(PhraseKey.Idle,
                    "Então, estamos a pensar numa estratégia?",
                    "Sem pressa, {nome}. Eu espero.",
                    "Estou aqui, se precisares de mim."),
                S(PhraseKey.OfferHint,
                    "Queres uma pequena pista?",
                    "Se quiseres, dou-te uma ajudinha. Carrega em «Ajuda»."),
                S(PhraseKey.Encourage,
                    "Com calma, {nome}. Estás a ir muito bem.",
                    "Cada tentativa conta. Vamos lá!"),
                S(PhraseKey.LevelIntro,
                    "Vamos a isto!",
                    "Pronto? Eu explico."),
                S(PhraseKey.LevelComplete,
                    "Parabéns, {nome}! Atividade concluída!",
                    "Fantástico! Fizeste um ótimo trabalho!"),
                S(PhraseKey.LevelRetry,
                    "Foi um bom treino! Podemos repetir com calma, quando quiseres."),
                S(PhraseKey.LevelEasier,
                    "Da próxima vez treinamos com mais calma e mais tempo."),
                S(PhraseKey.LevelHarder,
                    "Estás em grande forma! Desbloqueaste um desafio novo."),
                S(PhraseKey.Pause,
                    "Fazemos uma pausa. Descansa o tempo que quiseres."),
                S(PhraseKey.Resume,
                    "Bem-vindo de volta! Continuamos?"),
                S(PhraseKey.Goodbye,
                    "Até à próxima, {nome}! Foi um prazer."),
                S(PhraseKey.MemorizeStart,
                    "Observa bem onde está cada cartão.",
                    "Olha com atenção. Não há pressa."),
                S(PhraseKey.MemoryChoose,
                    "Agora, escolhe dois cartões iguais.",
                    "Vamos lá: encontra os pares!"),
                S(PhraseKey.MemoryMatch,
                    "Par encontrado!",
                    "Boa! Mais um par!"),
                S(PhraseKey.WriteNote,
                    "Vou escrever isto no meu caderno.",
                    "Deixa-me apontar no caderno."),
                S(PhraseKey.PrankComment,
                    "Eu cá tenho uma memória de elefante... ou era de peixinho?",
                    "Shhh... não digas a ninguém, mas eu também troco os cartões na cabeça!",
                    "Acho que vi esse cartão noutro sítio! Ou terá sido num sonho?"),
                S(PhraseKey.PrankForgot,
                    "Hmm... onde é que estava aquele cartão? Esqueci-me!",
                    "Ai, ai. A minha memória foi dar uma volta!"),
                S(PhraseKey.PrankFakePoint,
                    "Psst... experimenta aquele ali! Ou será brincadeira minha?",
                    "Eu apostava naquele... mas olha que eu sou um brincalhão!"),
                S(PhraseKey.PrankReveal,
                    "Era brincadeira! Confia na tua memória, {nome}.",
                    "Apanhei-te! Mas a tua memória é melhor do que as minhas dicas."),
                S(PhraseKey.PrankShuffle,
                    "Vou baralhar alguns cartões. Não te preocupes: vais poder vê-los outra vez!"),
                S(PhraseKey.HintPointing,
                    "Olha para aqui... e lembra-te onde está o par!",
                    "Vou dar-te uma espreitadela."),
                S(PhraseKey.DidNotHear,
                    "Desculpa, não percebi bem. Podes escrever no teclado?",
                    "Não consegui ouvir. Vamos usar o teclado?")
            };
        }
    }
}
