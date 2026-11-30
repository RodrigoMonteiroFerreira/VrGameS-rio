using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MenteAtiva
{
    /// <summary>
    /// Ecrãs do jogador: menu principal (áreas e níveis), resultados, pausa e acessibilidade.
    /// Separado do painel profissional.
    /// </summary>
    public class GameScreens : MonoBehaviour
    {
        [SerializeField] private Transform anchor;
        [SerializeField] private Vector2 sizePx = new Vector2(1100, 1080);

        public event Action<LevelDefinition> OnPlayLevel;
        public event Action OnSwitchPlayer;
        public event Action OnResume;
        public event Action OnBackToMenu;
        public event Action OnRecenter;

        private Canvas _canvas;
        private RectTransform _content;
        private Action _settingsReturn;

        public bool IsVisible => _canvas != null && _canvas.gameObject.activeSelf;

        public void SetAnchor(Transform a) => anchor = a;

        private void Ensure()
        {
            if (_canvas != null) return;
            _canvas = WorldUI.CreateCanvas("Ecras", anchor != null ? anchor : transform, sizePx, Vector3.zero, Quaternion.identity);
            _canvas.sortingOrder = 5;
            _content = WorldUI.CreateRect("Conteudo", _canvas.transform);
            WorldUI.Stretch(_content);
            WorldUI.AddVertical(_content.gameObject, 16, 30);
        }

        private void Begin()
        {
            Ensure();
            _canvas.gameObject.SetActive(true);
            WorldUI.ClearChildren(_content);
        }

        public void Hide()
        {
            if (_canvas != null) _canvas.gameObject.SetActive(false);
        }

        private TextMeshProUGUI Title(string text, float size = 60)
        {
            var t = WorldUI.CreateText(_content, text, size, TextAlignmentOptions.Center, TextRole.Title);
            t.fontStyle = FontStyles.Bold;
            WorldUI.Layout(t, size * 1.6f);
            return t;
        }

        private TextMeshProUGUI Line(string text, float size = 40, TextRole role = TextRole.Normal, float height = -1)
        {
            var t = WorldUI.CreateText(_content, text, size, TextAlignmentOptions.Center, role);
            WorldUI.Layout(t, height > 0 ? height : size * 1.5f);
            return t;
        }

        private RectTransform Row(float height, float spacing = 18)
        {
            var r = WorldUI.CreateRect("Linha", _content);
            WorldUI.Layout(r, height);
            WorldUI.AddHorizontal(r.gameObject, spacing);
            return r;
        }

        private static PlayerProfile Profile => PlayerProfileManager.Instance?.Current;

        // ------------------------------------------------------------------ menu

        public void ShowMenu()
        {
            Begin();
            var p = Profile;
            Title(p != null ? $"Olá, {p.name}!" : "Mente Ativa VR");
            Line("O que vamos treinar hoje?", 40, TextRole.Dim);

            var levels = CognitiveLevelManager.Instance;
            foreach (var area in AreaInfo.All)
            {
                var rec = levels.GetRecommended(area);
                int done = levels.CompletedCount(area);
                var row = Row(120);
                var label = WorldUI.CreateText(row, $"<b>{AreaInfo.DisplayName(area)}</b>\n<size=75%>Nível {rec.index} de 6 · {Dots(done)}</size>",
                    44, TextAlignmentOptions.Left);
                WorldUI.Layout(label, 120, -1, 520).flexibleWidth = 1;
                var a = area;
                WorldUI.CreateButton(row, "Jogar", () => OnPlayLevel?.Invoke(levels.GetRecommended(a)), 44, 110, ButtonRole.Primary, 230);
                WorldUI.CreateButton(row, "Níveis", () => ShowLevelPicker(a), 40, 110, ButtonRole.Secondary, 230);
            }

            var bottom = Row(110);
            WorldUI.CreateButton(bottom, "Acessibilidade", () => ShowSettings(ShowMenu), 40, 110, ButtonRole.Neutral);
            WorldUI.CreateButton(bottom, "Trocar jogador", () => OnSwitchPlayer?.Invoke(), 40, 110, ButtonRole.Neutral);
        }

        private static string Dots(int completed)
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < 6; i++) sb.Append(i < completed ? "<color=#5FD068>●</color>" : "○");
            return sb.ToString();
        }

        public void ShowLevelPicker(CognitiveArea area)
        {
            Begin();
            var levels = CognitiveLevelManager.Instance;
            var rec = levels.GetRecommended(area);
            Title(AreaInfo.DisplayName(area));
            Line("Escolhe um nível. O recomendado está em amarelo.", 38, TextRole.Dim);

            var grid = WorldUI.CreateRect("Niveis", _content);
            WorldUI.Layout(grid, 560);
            WorldUI.AddGrid(grid.gameObject, new Vector2(500, 165), new Vector2(24, 24), 2);
            foreach (var lvl in LevelCatalog.ForArea(area))
            {
                var l = lvl;
                bool unlocked = levels.IsUnlocked(l);
                bool done = levels.IsCompleted(l);
                string text = $"Nível {l.index}\n<size=70%>{l.title}{(done ? "  (feito)" : "")}{(unlocked ? "" : "  (bloqueado)")}</size>";
                var role = l.index == rec.index ? ButtonRole.Primary : ButtonRole.Neutral;
                var b = WorldUI.CreateButton(grid, text, () => OnPlayLevel?.Invoke(l), 44, 165, role);
                b.interactable = unlocked;
            }
            var bottom = Row(110);
            WorldUI.CreateButton(bottom, "Voltar", ShowMenu, 42, 110, ButtonRole.Neutral);
        }

        // ------------------------------------------------------------------ resultados

        public void ShowResults(LevelDefinition level, ActivityResult r, AdjustmentResult adj, Action onContinue, Action onRepeat)
        {
            Begin();
            Title(adj.completed ? "Atividade concluída!" : "Bom treino!");
            Line($"{AreaInfo.DisplayName(level.area)} · Nível {level.index} — {level.title}", 38, TextRole.Dim);
            Line($"Respostas certas: <b>{r.correct}</b>", 48);
            Line($"Pistas usadas: <b>{r.hintsUsed}</b>", 48);
            Line($"Tempo: <b>{TimeUtil.FormatDuration(r.durationSeconds)}</b>", 48);

            string message;
            if (adj.decision == DifficultyDecision.StepUp) message = "Novo desafio desbloqueado!";
            else if (adj.decision == DifficultyDecision.StepDown) message = "Da próxima vez vamos com mais calma e mais tempo.";
            else if (adj.unlockedNext) message = "Desbloqueaste o nível seguinte.";
            else message = "Cada treino conta. Continua assim!";
            Line(message, 44, TextRole.Title, 110);

            var row = Row(130);
            WorldUI.CreateButton(row, "Continuar", () => onContinue?.Invoke(), 46, 130, ButtonRole.Primary);
            WorldUI.CreateButton(row, "Repetir", () => onRepeat?.Invoke(), 46, 130, ButtonRole.Secondary);
            WorldUI.CreateButton(row, "Menu", ShowMenu, 46, 130, ButtonRole.Neutral);
        }

        // ------------------------------------------------------------------ pausa

        public void ShowPause(bool inActivity)
        {
            Begin();
            Title("Pausa");
            Line("Descansa o tempo que quiseres.", 44, TextRole.Dim, 90);
            WorldUI.CreateButton(_content, "Continuar", () => OnResume?.Invoke(), 52, 150, ButtonRole.Primary);
            WorldUI.CreateButton(_content, "Recentrar a vista", () => OnRecenter?.Invoke(), 44, 130, ButtonRole.Secondary);
            WorldUI.CreateButton(_content, "Acessibilidade", () => ShowSettings(() => ShowPause(inActivity)), 44, 130, ButtonRole.Neutral);
            if (inActivity) WorldUI.CreateButton(_content, "Voltar ao menu", () => OnBackToMenu?.Invoke(), 44, 130, ButtonRole.Neutral);
        }

        // ------------------------------------------------------------------ acessibilidade

        public void ShowSettings(Action onReturn)
        {
            _settingsReturn = onReturn;
            Begin();
            Title("Acessibilidade", 54);
            var acc = AccessibilityManager.Instance;
            var s = acc.Settings;

            Toggle("Tamanho da letra", s.textScale >= 1.4f ? "Muito grande" : s.textScale >= 1.15f ? "Grande" : "Normal",
                () => acc.Modify(x => x.textScale = x.textScale >= 1.4f ? 1f : x.textScale >= 1.15f ? 1.45f : 1.2f));
            Toggle("Alto contraste", YesNo(s.highContrast), () => acc.Modify(x => x.highContrast = !x.highContrast));
            Toggle("Menos animações", YesNo(s.reducedMotion), () => acc.Modify(x => x.reducedMotion = !x.reducedMotion));
            Toggle("Jogar sentado", YesNo(s.seatedMode), () => { acc.Modify(x => x.seatedMode = !x.seatedMode); OnRecenter?.Invoke(); });
            Toggle("Voz do Professor Zé", s.voiceEnabled ? "Ligada" : "Desligada", () => acc.Modify(x => x.voiceEnabled = !x.voiceEnabled));
            Toggle("Velocidade da fala", s.speechRate <= 0.8f ? "Devagar" : "Normal", () => acc.Modify(x => x.speechRate = x.speechRate <= 0.8f ? 1f : 0.75f));
            Toggle("Legendas", YesNo(s.subtitles), () => acc.Modify(x => x.subtitles = !x.subtitles));
            Toggle("Microfone (opcional)", YesNo(s.microphoneEnabled), () => acc.Modify(x => x.microphoneEnabled = !x.microphoneEnabled));
            Toggle("Brincadeiras do Zé", s.pranksEnabled ? AreaInfo.PrankModeName(s.prankMode) : "Desligadas", () => acc.Modify(x =>
            {
                if (!x.pranksEnabled) { x.pranksEnabled = true; x.prankMode = PrankMode.Tranquilo; }
                else if (x.prankMode == PrankMode.Desafio) x.pranksEnabled = false;
                else x.prankMode = (PrankMode)((int)x.prankMode + 1);
            }));

            WorldUI.CreateButton(_content, "Voltar", () => _settingsReturn?.Invoke(), 44, 110, ButtonRole.Primary);
        }

        private static string YesNo(bool v) => v ? "Sim" : "Não";

        private void Toggle(string label, string value, Action onClick)
        {
            var row = Row(66, 16);
            var t = WorldUI.CreateText(row, label, 36, TextAlignmentOptions.Left);
            WorldUI.Layout(t, 66, -1, 560).flexibleWidth = 1;
            WorldUI.CreateButton(row, value, () => { onClick(); ShowSettings(_settingsReturn); }, 34, 66, ButtonRole.Secondary, 340);
        }
    }
}
