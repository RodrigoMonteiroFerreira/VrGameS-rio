using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MenteAtiva
{
    /// <summary>
    /// Identificação do jogador. Três formas, todas opcionais entre si:
    ///  1) escolher um nome numa lista (jogadores anteriores + nomes comuns);
    ///  2) escrever num teclado virtual grande (com Ç e acentos);
    ///  3) dizer o nome ao microfone, se o reconhecimento de voz existir e estiver ativo.
    /// O áudio nunca é gravado; apenas o texto reconhecido é usado, e é sempre confirmado.
    /// </summary>
    public class PlayerNameInput : MonoBehaviour
    {
        [SerializeField] private Transform panelAnchor;
        [SerializeField] private AssistantVoiceController voice;
        [SerializeField] private Vector2 panelSizePx = new Vector2(1100, 900);
        [SerializeField] private string[] commonNames =
        {
            "Maria", "José", "Manuel", "Ana", "António", "Rosa", "Joaquim", "Isabel", "Francisco", "Teresa", "Carlos", "Fernanda"
        };

        public event Action<string> OnNameConfirmed;

        private Canvas _canvas;
        private RectTransform _content;
        private TextMeshProUGUI _display;
        private string _typed = "";
        private IReadOnlyList<ProfileIndexEntry> _existing = new List<ProfileIndexEntry>();

        public void SetAnchor(Transform anchor) => panelAnchor = anchor;
        public void SetVoice(AssistantVoiceController v) => voice = v;

        private void EnsureCanvas()
        {
            if (_canvas != null) return;
            _canvas = WorldUI.CreateCanvas("PainelNome", panelAnchor != null ? panelAnchor : transform, panelSizePx, Vector3.zero, Quaternion.identity);
            _content = WorldUI.CreateRect("Conteudo", _canvas.transform);
            WorldUI.Stretch(_content, 0);
            WorldUI.AddVertical(_content.gameObject, 18, 30);
        }

        public void Show(IReadOnlyList<ProfileIndexEntry> existingProfiles)
        {
            _existing = existingProfiles ?? new List<ProfileIndexEntry>();
            EnsureCanvas();
            _canvas.gameObject.SetActive(true);
            ShowChoices();
        }

        public void Hide()
        {
            if (_canvas != null) _canvas.gameObject.SetActive(false);
            voice?.StopListening();
        }

        // ------------------------------------------------------------------ escolha

        private void ShowChoices()
        {
            WorldUI.ClearChildren(_content);
            var title = WorldUI.CreateText(_content, "Como te chamas?", 64, TextAlignmentOptions.Center, TextRole.Title);
            title.fontStyle = FontStyles.Bold;
            WorldUI.Layout(title, 90);

            var row = WorldUI.CreateRect("Modos", _content);
            WorldUI.Layout(row, 130);
            WorldUI.AddHorizontal(row.gameObject, 20);
            WorldUI.CreateButton(row, "Escrever o nome", ShowKeyboard, 44, 130, ButtonRole.Primary);
            bool micReady = voice != null && voice.RecognitionAvailable &&
                            AccessibilityManager.Instance != null && AccessibilityManager.Instance.Settings.microphoneEnabled;
            if (micReady) WorldUI.CreateButton(row, "Dizer o nome", StartVoice, 44, 130, ButtonRole.Secondary);

            if (_existing.Count > 0)
            {
                var t = WorldUI.CreateText(_content, "Já jogaste antes? Escolhe o teu nome:", 40, TextAlignmentOptions.Center, TextRole.Dim);
                WorldUI.Layout(t, 60);
                AddNameGrid(_existing.OrderByDescending(e => e.lastPlayedUtc).Take(3).Select(e => e.name));
            }
            var t2 = WorldUI.CreateText(_content, "Ou escolhe um nome da lista:", 40, TextAlignmentOptions.Center, TextRole.Dim);
            WorldUI.Layout(t2, 60);
            AddNameGrid(commonNames.Where(n => _existing.All(e => !string.Equals(e.name, n, StringComparison.OrdinalIgnoreCase))).Take(_existing.Count > 0 ? 6 : 9));
        }

        private void AddNameGrid(IEnumerable<string> names)
        {
            var list = names.ToList();
            if (list.Count == 0) return;
            var grid = WorldUI.CreateRect("Nomes", _content);
            int rows = Mathf.CeilToInt(list.Count / 3f);
            WorldUI.Layout(grid, rows * 120 + (rows - 1) * 16);
            WorldUI.AddGrid(grid.gameObject, new Vector2(320, 110), new Vector2(16, 16), 3);
            foreach (var n in list)
            {
                string name = n;
                WorldUI.CreateButton(grid, name, () => Confirm(name), 44, 110, ButtonRole.Neutral);
            }
        }

        // ------------------------------------------------------------------ teclado

        private static readonly string[][] KeyRows =
        {
            new[] { "A", "B", "C", "D", "E", "F", "G", "H", "I" },
            new[] { "J", "K", "L", "M", "N", "O", "P", "Q", "R" },
            new[] { "S", "T", "U", "V", "W", "X", "Y", "Z", "Ç" },
            new[] { "Á", "É", "Í", "Ó", "Ú", "Ã", "Õ", "Â", "Ê" }
        };

        private void ShowKeyboard()
        {
            WorldUI.ClearChildren(_content);
            _typed = "";
            var title = WorldUI.CreateText(_content, "Escreve o teu nome", 52, TextAlignmentOptions.Center, TextRole.Title);
            WorldUI.Layout(title, 70);

            var displayBg = WorldUI.CreatePanel("Visor", _content, new Color(1f, 1f, 1f, 0.95f));
            WorldUI.Layout(displayBg, 110);
            _display = WorldUI.CreateText(displayBg.transform, "", 64, TextAlignmentOptions.Center);
            _display.GetComponent<ThemedText>().overrideColor = true;
            _display.color = new Color(0.05f, 0.05f, 0.1f);
            WorldUI.Stretch(_display.rectTransform, 10);
            RefreshDisplay();

            foreach (var keys in KeyRows)
            {
                var row = WorldUI.CreateRect("Linha", _content);
                WorldUI.Layout(row, 100);
                WorldUI.AddHorizontal(row.gameObject, 10);
                foreach (var k in keys)
                {
                    string key = k;
                    WorldUI.CreateButton(row, key, () => Type(key), 50, 100, ButtonRole.Neutral);
                }
            }

            var ctrl = WorldUI.CreateRect("Controlos", _content);
            WorldUI.Layout(ctrl, 110);
            WorldUI.AddHorizontal(ctrl.gameObject, 14);
            WorldUI.CreateButton(ctrl, "Voltar", ShowChoices, 40, 110, ButtonRole.Neutral);
            WorldUI.CreateButton(ctrl, "Espaço", () => Type(" "), 40, 110, ButtonRole.Neutral);
            WorldUI.CreateButton(ctrl, "Apagar", Backspace, 40, 110, ButtonRole.Danger);
            WorldUI.CreateButton(ctrl, "Confirmar", () =>
            {
                if (_typed.Trim().Length >= 2) Confirm(_typed);
            }, 44, 110, ButtonRole.Success);
        }

        private void Type(string s)
        {
            if (_typed.Length >= 20) return;
            if (s == " " && (_typed.Length == 0 || _typed.EndsWith(" "))) return;
            _typed += s;
            RefreshDisplay();
            AssistantConversationManager.Instance?.NotifyPlayerInput();
        }

        private void Backspace()
        {
            if (_typed.Length > 0) _typed = _typed.Substring(0, _typed.Length - 1);
            RefreshDisplay();
        }

        private void RefreshDisplay()
        {
            if (_display == null) return;
            _display.text = _typed.Length == 0 ? "<color=#888888>...</color>" : PlayerProfileManager.CleanName(_typed);
        }

        // ------------------------------------------------------------------ voz

        private void StartVoice()
        {
            WorldUI.ClearChildren(_content);
            var t = WorldUI.CreateText(_content, "Estou a ouvir...\nDiz o teu nome.", 60, TextAlignmentOptions.Center, TextRole.Title);
            WorldUI.Layout(t, 260);
            WorldUI.CreateButton(_content, "Usar o teclado", ShowKeyboard, 44, 120, ButtonRole.Neutral);
            voice.Listen(result =>
            {
                string name = ExtractName(result);
                if (string.IsNullOrEmpty(name)) { VoiceFailed(); return; }
                ShowVoiceConfirm(name);
            }, _ => VoiceFailed());
        }

        private void VoiceFailed()
        {
            AssistantConversationManager.Instance?.Say(PhraseKey.DidNotHear);
            ShowKeyboard();
        }

        private void ShowVoiceConfirm(string name)
        {
            WorldUI.ClearChildren(_content);
            var t = WorldUI.CreateText(_content, $"Ouvi «{name}».\nEstá certo?", 60, TextAlignmentOptions.Center, TextRole.Title);
            WorldUI.Layout(t, 260);
            var row = WorldUI.CreateRect("SimNao", _content);
            WorldUI.Layout(row, 140);
            WorldUI.AddHorizontal(row.gameObject, 30);
            WorldUI.CreateButton(row, "Sim", () => Confirm(name), 52, 140, ButtonRole.Success);
            WorldUI.CreateButton(row, "Não", ShowKeyboard, 52, 140, ButtonRole.Danger);
            AssistantConversationManager.Instance?.SayText($"Ouvi {name}. Está certo?");
        }

        /// <summary>Extrai o nome de frases como "Chamo-me Maria" ou "O meu nome é José Silva".</summary>
        public static string ExtractName(string utterance)
        {
            if (string.IsNullOrWhiteSpace(utterance)) return null;
            string s = utterance.Trim().Trim('.', '!', '?');
            string lower = s.ToLowerInvariant();
            string[] prefixes =
            {
                "o meu nome é", "o meu nome e", "meu nome é", "eu chamo-me", "chamo-me", "eu chamo me", "chamo me",
                "eu sou o", "eu sou a", "sou o", "sou a", "eu sou", "sou"
            };
            foreach (var p in prefixes)
            {
                if (lower.StartsWith(p))
                {
                    s = s.Substring(p.Length).Trim();
                    break;
                }
            }
            var words = s.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Take(2);
            string result = PlayerProfileManager.CleanName(string.Join(" ", words));
            return result.Length >= 2 ? result : null;
        }

        private void Confirm(string name)
        {
            voice?.StopListening();
            OnNameConfirmed?.Invoke(PlayerProfileManager.CleanName(name));
        }
    }
}
