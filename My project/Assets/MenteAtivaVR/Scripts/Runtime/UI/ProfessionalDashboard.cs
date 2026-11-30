using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MenteAtiva
{
    /// <summary>
    /// Painel do profissional (terapeuta, cuidador, técnico). Separado da experiência do jogador:
    /// abre-se mantendo premido o botão «Prof.» e introduzindo um PIN (definido no primeiro acesso;
    /// guardado apenas como hash SHA-256 nas PlayerPrefs do dispositivo).
    ///
    /// Mostra dados de utilização (níveis, atividades, tentativas, respostas, pistas, tempo, sessões,
    /// evolução). NÃO apresenta conclusões clínicas nem diagnósticos.
    /// </summary>
    public class ProfessionalDashboard : MonoBehaviour
    {
        private const string PinKey = "MenteAtiva.ProfPinHash";

        [SerializeField] private Transform anchor;
        [SerializeField] private Vector2 sizePx = new Vector2(1500, 1050);
        [Tooltip("Tentativas de PIN erradas antes de bloquear temporariamente.")]
        [SerializeField] private int maxPinAttempts = 5;

        public event Action OnClosed;
        public bool IsOpen => _canvas != null && _canvas.gameObject.activeSelf;

        private Canvas _canvas;
        private RectTransform _content;
        private string _pin = "";
        private string _pinFirst;
        private int _failed;
        private float _lockedUntil;
        [NonSerialized] private PlayerProfile _viewed;
        private string _tab = "resumo";

        public void SetAnchor(Transform a) => anchor = a;

        private void Ensure()
        {
            if (_canvas != null) return;
            _canvas = WorldUI.CreateCanvas("PainelProfissional", anchor != null ? anchor : transform, sizePx, Vector3.zero, Quaternion.identity);
            _canvas.sortingOrder = 20;
            _content = WorldUI.CreateRect("Conteudo", _canvas.transform);
            WorldUI.Stretch(_content);
            WorldUI.AddVertical(_content.gameObject, 12, 28);
        }

        private void Begin()
        {
            Ensure();
            _canvas.gameObject.SetActive(true);
            WorldUI.ClearChildren(_content);
        }

        public void Open()
        {
            _pin = "";
            _pinFirst = null;
            ShowPin();
        }

        public void Close()
        {
            _viewed = null;
            if (_canvas != null) _canvas.gameObject.SetActive(false);
            OnClosed?.Invoke();
        }

        // ------------------------------------------------------------------ PIN

        private static bool HasPin => PlayerPrefs.HasKey(PinKey);

        private static string Hash(string pin)
        {
            using (var sha = SHA256.Create())
            {
                var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes("MenteAtiva:" + pin));
                return Convert.ToBase64String(bytes);
            }
        }

        private void ShowPin(string message = null)
        {
            Begin();
            string title = !HasPin
                ? (_pinFirst == null ? "Definir PIN do profissional (4 dígitos)" : "Repetir o novo PIN")
                : "Acesso do profissional";
            Text(title, 50, TextRole.Title, 80);
            Text(message ?? "Introduz o PIN.", 36, TextRole.Dim, 60);
            Text(new string('●', _pin.Length) + new string('○', 4 - _pin.Length), 70, TextRole.Normal, 100);

            var grid = WorldUI.CreateRect("Teclado", _content);
            WorldUI.Layout(grid, 4 * 120 + 3 * 14);
            var g = WorldUI.AddGrid(grid.gameObject, new Vector2(230, 120), new Vector2(14, 14), 3);
            g.childAlignment = TextAnchor.MiddleCenter;
            foreach (var k in new[] { "1", "2", "3", "4", "5", "6", "7", "8", "9", "Apagar", "0", "Fechar" })
            {
                string key = k;
                var role = key == "Fechar" ? ButtonRole.Danger : key == "Apagar" ? ButtonRole.Neutral : ButtonRole.Secondary;
                WorldUI.CreateButton(grid, key, () => PinKeyPressed(key), 48, 120, role);
            }
        }

        private void PinKeyPressed(string key)
        {
            if (key == "Fechar") { Close(); return; }
            if (Time.unscaledTime < _lockedUntil) { ShowPin("Demasiadas tentativas. Aguarda um minuto."); return; }
            if (key == "Apagar") { if (_pin.Length > 0) _pin = _pin.Substring(0, _pin.Length - 1); ShowPin(); return; }
            if (_pin.Length < 4) _pin += key;
            if (_pin.Length < 4) { ShowPin(); return; }

            if (!HasPin)
            {
                if (_pinFirst == null) { _pinFirst = _pin; _pin = ""; ShowPin(); return; }
                if (_pinFirst != _pin) { _pinFirst = null; _pin = ""; ShowPin("Os PIN não coincidem. Tenta de novo."); return; }
                PlayerPrefs.SetString(PinKey, Hash(_pin));
                PlayerPrefs.Save();
                ShowProfiles();
                return;
            }

            if (Hash(_pin) == PlayerPrefs.GetString(PinKey))
            {
                _failed = 0;
                ShowProfiles();
            }
            else
            {
                _failed++;
                _pin = "";
                if (_failed >= maxPinAttempts) { _lockedUntil = Time.unscaledTime + 60f; _failed = 0; }
                ShowPin("PIN incorreto.");
            }
        }

        // ------------------------------------------------------------------ perfis

        private void ShowProfiles()
        {
            Begin();
            Text("Painel do Profissional", 54, TextRole.Title, 80);
            Disclaimer();
            var mgr = PlayerProfileManager.Instance;
            if (mgr.Profiles.Count == 0) Text("Ainda não há jogadores registados.", 40, TextRole.Normal, 80);

            var grid = WorldUI.CreateRect("Jogadores", _content);
            WorldUI.Layout(grid, 560);
            WorldUI.AddGrid(grid.gameObject, new Vector2(460, 110), new Vector2(16, 16), 3);
            foreach (var e in mgr.Profiles.OrderBy(p => p.name))
            {
                var entry = e;
                string last = TimeUtil.ParseIso(entry.lastPlayedUtc).ToLocalTime().ToString("dd/MM/yyyy");
                WorldUI.CreateButton(grid, $"{entry.name}\n<size=65%>último jogo: {last}</size>", () =>
                {
                    _viewed = mgr.Current != null && mgr.Current.id == entry.id ? mgr.Current : mgr.Load(entry.id);
                    _tab = "resumo";
                    ShowPlayer();
                }, 40, 110, ButtonRole.Neutral);
            }

            var row = Row(110);
            WorldUI.CreateButton(row, "Mudar PIN", () => { PlayerPrefs.DeleteKey(PinKey); _pin = ""; _pinFirst = null; ShowPin(); }, 38, 100, ButtonRole.Neutral);
            WorldUI.CreateButton(row, "Fechar", Close, 40, 100, ButtonRole.Primary);
        }

        // ------------------------------------------------------------------ jogador

        private void ShowPlayer()
        {
            if (_viewed == null) { ShowProfiles(); return; }
            Begin();
            Text($"{_viewed.name}", 54, TextRole.Title, 76);

            var tabs = Row(90);
            Tab(tabs, "Resumo", "resumo");
            Tab(tabs, "Atividades", "historico");
            Tab(tabs, "Sessões", "sessoes");
            Tab(tabs, "Definições", "definicoes");

            switch (_tab)
            {
                case "historico": History(); break;
                case "sessoes": Sessions(); break;
                case "definicoes": PlayerSettings(); break;
                default: Summary(); break;
            }

            Disclaimer();
            var row = Row(100);
            WorldUI.CreateButton(row, "Jogadores", ShowProfiles, 38, 96, ButtonRole.Neutral);
            WorldUI.CreateButton(row, "Exportar CSV", ExportCsv, 38, 96, ButtonRole.Secondary);
            WorldUI.CreateButton(row, "Fechar", Close, 38, 96, ButtonRole.Primary);
        }

        private void Tab(RectTransform row, string label, string id)
        {
            WorldUI.CreateButton(row, label, () => { _tab = id; ShowPlayer(); }, 38, 86, _tab == id ? ButtonRole.Primary : ButtonRole.Neutral);
        }

        private void Summary()
        {
            int sessions = _viewed.sessions.Count;
            float totalTime = _viewed.results.Sum(r => r.durationSeconds);
            Text($"Níveis concluídos: <b>{_viewed.completedLevels.Count}/30</b>   ·   Atividades: <b>{_viewed.results.Count}</b>   ·   " +
                 $"Sessões: <b>{sessions}</b>   ·   Tempo em atividade: <b>{TimeUtil.FormatDuration(totalTime)}</b>", 32, TextRole.Normal, 56);

            Header("Área", "Nível atual", "Desbloq.", "Concl.", "Ativ.", "Certas", "Erros", "Pistas", "Tempo", "Evolução (últimas 10)");
            foreach (var area in AreaInfo.All)
            {
                var s = PlayerProgressManager.Summarize(_viewed, area);
                var row = TableRow(new[]
                {
                    AreaInfo.DisplayName(area), s.currentLevel.ToString(), s.highestUnlocked.ToString(), $"{s.levelsCompleted}/6",
                    s.activities.ToString(), s.correct.ToString(), s.errors.ToString(), s.hints.ToString(), TimeUtil.FormatDuration(s.seconds)
                });
                Sparkline(row, s.lastScores);
            }
            Text("A evolução mostra o indicador interno usado para ajustar a dificuldade (0 a 100%).", 26, TextRole.Dim, 40);
        }

        private void History()
        {
            Header("Data", "Nível", "Área", "Duração", "Rondas", "Certas", "Erros", "Pistas", "Concluído", "Brincadeiras");
            foreach (var r in _viewed.results.AsEnumerable().Reverse().Take(10))
            {
                TableRow(new[]
                {
                    TimeUtil.ParseIso(r.startedUtc).ToLocalTime().ToString("dd/MM HH:mm"), r.levelId, AreaInfo.DisplayName(r.area),
                    TimeUtil.FormatDuration(r.durationSeconds), r.rounds.ToString(), r.correct.ToString(), r.errors.ToString(),
                    r.hintsUsed.ToString(), r.completed ? "Sim" : "Não", r.prankMode
                });
            }
            if (_viewed.results.Count == 0) Text("Sem atividades registadas.", 34, TextRole.Dim, 60);
        }

        private void Sessions()
        {
            Header("Início", "Fim", "Tempo ativo", "Atividades");
            foreach (var s in _viewed.sessions.AsEnumerable().Reverse().Take(10))
            {
                TableRow(new[]
                {
                    TimeUtil.ParseIso(s.startUtc).ToLocalTime().ToString("dd/MM/yyyy HH:mm"),
                    TimeUtil.ParseIso(s.endUtc).ToLocalTime().ToString("HH:mm"),
                    TimeUtil.FormatDuration(s.activeSeconds), s.activities.ToString()
                });
            }
            if (_viewed.sessions.Count == 0) Text("Sem sessões registadas.", 34, TextRole.Dim, 60);
        }

        private void PlayerSettings()
        {
            var acc = _viewed.accessibility;
            SettingRow("Brincadeiras no jogo da memória", acc.pranksEnabled ? "Ligadas" : "Desligadas", () => acc.pranksEnabled = !acc.pranksEnabled);
            SettingRow("Modo das brincadeiras", AreaInfo.PrankModeName(acc.prankMode), () => acc.prankMode = (PrankMode)(((int)acc.prankMode + 1) % 3));
            SettingRow("Distrações visuais (modo Divertido)", acc.visualDistractions ? "Sim" : "Não", () => acc.visualDistractions = !acc.visualDistractions);
            SettingRow("Menos animações", acc.reducedMotion ? "Sim" : "Não", () => acc.reducedMotion = !acc.reducedMotion);
            SettingRow("Microfone", acc.microphoneEnabled ? "Permitido" : "Desligado", () => acc.microphoneEnabled = !acc.microphoneEnabled);
            SettingRow("Repor níveis (recomeçar no nível 1)", "Repor", () =>
            {
                foreach (var a in _viewed.areas) { a.currentLevel = 1; a.support = 1f; a.recentScores.Clear(); }
            });

            var row = Row(90);
            var del = WorldUI.CreateButton(row, "Apagar este jogador", null, 34, 86, ButtonRole.Danger);
            var hold = del.gameObject.AddComponent<HoldToActivate>();
            hold.holdSeconds = 3f;
            hold.onActivated = () =>
            {
                PlayerProfileManager.Instance.DeleteProfile(_viewed.id);
                _viewed = null;
                ShowProfiles();
            };
            Text("Para apagar, mantém o botão premido 3 segundos. Esta ação não pode ser desfeita.", 26, TextRole.Dim, 40);
        }

        private void SettingRow(string label, string value, Action change)
        {
            var row = Row(78);
            var t = WorldUI.CreateText(row, label, 34, TextAlignmentOptions.Left);
            WorldUI.Layout(t, 78, -1, 900).flexibleWidth = 1;
            WorldUI.CreateButton(row, value, () =>
            {
                change();
                SaveViewed();
                ShowPlayer();
            }, 32, 74, ButtonRole.Secondary, 380);
        }

        private void SaveViewed()
        {
            var mgr = PlayerProfileManager.Instance;
            mgr.Save(_viewed);
            if (mgr.Current != null && mgr.Current.id == _viewed.id && AccessibilityManager.Instance != null)
                AccessibilityManager.Instance.Modify(s => { });
        }

        private void ExportCsv()
        {
            string folder = System.IO.Path.Combine(Application.persistentDataPath, "MenteAtiva", "exportacoes");
            string path = PlayerProgressManager.ExportCsv(_viewed, folder);
            Debug.Log($"[MenteAtiva] Exportado para {path}");
            ShowPlayer();
            Text($"Ficheiro guardado em:\n<size=70%>{path}</size>", 30, TextRole.Title, 90);
        }

        // ------------------------------------------------------------------ helpers

        private void Disclaimer()
        {
            Text("Estes dados descrevem a utilização do jogo. Não constituem avaliação clínica nem diagnóstico.", 26, TextRole.Dim, 40);
        }

        private TextMeshProUGUI Text(string s, float size, TextRole role, float height)
        {
            var t = WorldUI.CreateText(_content, s, size, TextAlignmentOptions.Center, role);
            WorldUI.Layout(t, height);
            return t;
        }

        private RectTransform Row(float height)
        {
            var r = WorldUI.CreateRect("Linha", _content);
            WorldUI.Layout(r, height);
            WorldUI.AddHorizontal(r.gameObject, 14);
            return r;
        }

        private void Header(params string[] cols)
        {
            var row = TableRow(cols, true);
            row.GetComponent<Image>().color = new Color(1, 1, 1, 0.12f);
        }

        private RectTransform TableRow(string[] cols, bool header = false)
        {
            var row = WorldUI.CreateRect("Linha", _content);
            WorldUI.Layout(row, header ? 56 : 62);
            row.gameObject.AddComponent<Image>().color = new Color(1, 1, 1, header ? 0.12f : 0.04f);
            var h = WorldUI.AddHorizontal(row.gameObject, 6, 4);
            h.childForceExpandWidth = true;
            foreach (var c in cols)
            {
                var t = WorldUI.CreateText(row, c, header ? 24 : 28, TextAlignmentOptions.Center, header ? TextRole.Title : TextRole.Normal);
                if (header) t.fontStyle = FontStyles.Bold;
            }
            return row;
        }

        private static void Sparkline(RectTransform row, System.Collections.Generic.List<float> scores)
        {
            var box = WorldUI.CreateRect("Evolucao", row);
            var h = WorldUI.AddHorizontal(box.gameObject, 3);
            h.childAlignment = TextAnchor.LowerCenter;
            h.childForceExpandHeight = false;
            h.childControlHeight = true;
            foreach (var s in scores)
            {
                var bar = WorldUI.CreatePanel("Barra", box, Color.Lerp(new Color(0.95f, 0.6f, 0.3f), new Color(0.35f, 0.85f, 0.45f), s));
                WorldUI.Layout(bar, Mathf.Lerp(4f, 50f, Mathf.Clamp01(s)));
            }
        }
    }
}
