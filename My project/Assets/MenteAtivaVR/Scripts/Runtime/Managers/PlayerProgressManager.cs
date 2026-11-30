using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MenteAtiva
{
    /// <summary>Resumo agregado de uma área para o painel profissional.</summary>
    public struct AreaSummary
    {
        public CognitiveArea area;
        public int currentLevel;
        public int highestUnlocked;
        public int levelsCompleted;
        public int activities;
        public int rounds;
        public int correct;
        public int errors;
        public int hints;
        public float seconds;
        public List<float> lastScores;
    }

    /// <summary>
    /// Regista resultados de atividades e sessões no perfil atual e fornece agregados
    /// para o painel profissional. Não produz conclusões clínicas.
    /// </summary>
    public class PlayerProgressManager : MonoBehaviour
    {
        public static PlayerProgressManager Instance { get; private set; }

        [Tooltip("Máximo de resultados guardados por jogador (os mais antigos são removidos).")]
        [SerializeField] private int maxStoredResults = 2000;

        [NonSerialized] private SessionRecord _session;
        private float _sessionActiveSeconds;
        private bool _paused;

        public event Action<ActivityResult> OnResultRecorded;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void Start()
        {
            if (PlayerProfileManager.Instance != null)
                PlayerProfileManager.Instance.OnProfileChanged += HandleProfileChanged;
        }

        private void OnDestroy()
        {
            if (PlayerProfileManager.Instance != null)
                PlayerProfileManager.Instance.OnProfileChanged -= HandleProfileChanged;
        }

        private void Update()
        {
            if (_session != null && !_paused) _sessionActiveSeconds += Time.unscaledDeltaTime;
        }

        private PlayerProfile Profile => PlayerProfileManager.Instance != null ? PlayerProfileManager.Instance.Current : null;

        private void HandleProfileChanged(PlayerProfile profile)
        {
            EndSession();
            if (profile != null) BeginSession();
        }

        public void BeginSession()
        {
            var p = Profile;
            if (p == null) return;
            _session = new SessionRecord { startUtc = TimeUtil.NowIso(), endUtc = TimeUtil.NowIso() };
            _sessionActiveSeconds = 0f;
            p.sessions.Add(_session);
            PlayerProfileManager.Instance.SaveCurrent();
        }

        public void EndSession()
        {
            if (_session == null) return;
            _session.endUtc = TimeUtil.NowIso();
            _session.activeSeconds = _sessionActiveSeconds;
            PlayerProfileManager.Instance?.SaveCurrent();
            _session = null;
        }

        public void SetPaused(bool paused) => _paused = paused;

        public void RecordResult(ActivityResult result, bool completed)
        {
            var p = Profile;
            if (p == null) return;
            p.results.Add(result);
            if (p.results.Count > maxStoredResults) p.results.RemoveRange(0, p.results.Count - maxStoredResults);
            if (completed && !p.completedLevels.Contains(result.levelId)) p.completedLevels.Add(result.levelId);
            if (_session != null)
            {
                _session.activities++;
                _session.endUtc = TimeUtil.NowIso();
                _session.activeSeconds = _sessionActiveSeconds;
            }
            PlayerProfileManager.Instance.SaveCurrent();
            OnResultRecorded?.Invoke(result);
        }

        public static AreaSummary Summarize(PlayerProfile p, CognitiveArea area)
        {
            var progress = p.GetArea(area);
            var results = p.results.Where(r => r.area == area).ToList();
            return new AreaSummary
            {
                area = area,
                currentLevel = progress.currentLevel,
                highestUnlocked = progress.highestUnlocked,
                levelsCompleted = p.completedLevels.Count(id => id.StartsWith(AreaInfo.ShortCode(area))),
                activities = results.Count,
                rounds = results.Sum(r => r.rounds),
                correct = results.Sum(r => r.correct),
                errors = results.Sum(r => r.errors),
                hints = results.Sum(r => r.hintsUsed),
                seconds = results.Sum(r => r.durationSeconds),
                lastScores = results.Skip(Math.Max(0, results.Count - 10)).Select(r => r.score).ToList()
            };
        }

        /// <summary>Exporta os resultados em CSV (para o profissional). Devolve o caminho.</summary>
        public static string ExportCsv(PlayerProfile p, string folder)
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("jogador;nivel;area;data_utc;duracao_s;rondas;certas;erros;pistas;concluido;modo_brincadeiras");
            foreach (var r in p.results)
            {
                sb.AppendLine(string.Join(";", p.name, r.levelId, AreaInfo.DisplayName(r.area), r.startedUtc,
                    r.durationSeconds.ToString("0"), r.rounds, r.correct, r.errors, r.hintsUsed,
                    r.completed ? "sim" : "nao", r.prankMode));
            }
            System.IO.Directory.CreateDirectory(folder);
            string safeName = string.Concat(p.name.Where(char.IsLetterOrDigit));
            string path = System.IO.Path.Combine(folder, $"progresso_{safeName}_{DateTime.Now:yyyyMMdd_HHmm}.csv");
            System.IO.File.WriteAllText(path, sb.ToString(), System.Text.Encoding.UTF8);
            return path;
        }

        private void OnApplicationPause(bool pause)
        {
            if (pause && _session != null)
            {
                _session.endUtc = TimeUtil.NowIso();
                _session.activeSeconds = _sessionActiveSeconds;
                PlayerProfileManager.Instance?.SaveCurrent();
            }
        }

        private void OnApplicationQuit() => EndSession();
    }
}
