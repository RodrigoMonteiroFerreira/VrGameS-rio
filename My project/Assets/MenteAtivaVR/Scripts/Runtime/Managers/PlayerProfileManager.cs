using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace MenteAtiva
{
    /// <summary>
    /// Guarda e carrega perfis locais em JSON (Application.persistentDataPath/MenteAtiva/perfis).
    /// Não guarda áudio nem gravações de voz: apenas o texto do nome e os dados de jogo.
    /// </summary>
    public class PlayerProfileManager : MonoBehaviour
    {
        public static PlayerProfileManager Instance { get; private set; }

        [Tooltip("Subpasta dentro de persistentDataPath.")]
        [SerializeField] private string folderName = "MenteAtiva/perfis";

        // [NonSerialized]: evita que o Unity recrie um perfil vazio ao recarregar scripts no Editor.
        [NonSerialized] private PlayerProfile _current;
        public PlayerProfile Current => _current;
        public event Action<PlayerProfile> OnProfileChanged;

        [NonSerialized] private ProfileIndex _index = new ProfileIndex();

        public string FolderPath => Path.Combine(Application.persistentDataPath, folderName);
        private string IndexPath => Path.Combine(FolderPath, "indice.json");
        private string ProfilePath(string id) => Path.Combine(FolderPath, $"{id}.json");

        public IReadOnlyList<ProfileIndexEntry> Profiles => _index.entries;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            Directory.CreateDirectory(FolderPath);
            LoadIndex();
        }

        private void LoadIndex()
        {
            try
            {
                if (File.Exists(IndexPath))
                    _index = JsonUtility.FromJson<ProfileIndex>(File.ReadAllText(IndexPath)) ?? new ProfileIndex();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[MenteAtiva] Índice de perfis inválido, a recriar. {e.Message}");
                _index = new ProfileIndex();
            }
            // remove entradas cujo ficheiro desapareceu
            _index.entries.RemoveAll(en => !File.Exists(ProfilePath(en.id)));
        }

        private void SaveIndex()
        {
            WriteAtomic(IndexPath, JsonUtility.ToJson(_index, true));
        }

        /// <summary>Procura um perfil pelo nome (sem distinguir maiúsculas/acentos simples).</summary>
        public ProfileIndexEntry FindByName(string playerName)
        {
            string n = Normalize(playerName);
            return _index.entries.FirstOrDefault(e => Normalize(e.name) == n);
        }

        public PlayerProfile CreateProfile(string playerName)
        {
            playerName = CleanName(playerName);
            var profile = PlayerProfile.Create(playerName);
            _index.entries.Add(new ProfileIndexEntry { id = profile.id, name = profile.name, lastPlayedUtc = profile.lastPlayedUtc });
            Save(profile);
            SaveIndex();
            SetCurrent(profile);
            return profile;
        }

        /// <summary>Seleciona um perfil existente pelo nome, ou cria um novo.</summary>
        public PlayerProfile SelectOrCreate(string playerName, out bool isNew)
        {
            var existing = FindByName(playerName);
            isNew = existing == null;
            if (existing != null)
            {
                var loaded = Load(existing.id);
                if (loaded != null) { SetCurrent(loaded); return loaded; }
            }
            isNew = true;
            return CreateProfile(playerName);
        }

        public PlayerProfile Load(string id)
        {
            try
            {
                string path = ProfilePath(id);
                if (!File.Exists(path)) return null;
                var p = JsonUtility.FromJson<PlayerProfile>(File.ReadAllText(path));
                if (p == null) return null;
                foreach (var a in AreaInfo.All) p.GetArea(a);
                if (p.accessibility == null) p.accessibility = new AccessibilitySettings();
                return p;
            }
            catch (Exception e)
            {
                Debug.LogError($"[MenteAtiva] Erro ao carregar perfil {id}: {e.Message}");
                return null;
            }
        }

        public void SelectProfile(string id)
        {
            var p = Load(id);
            if (p != null) SetCurrent(p);
        }

        public void SetCurrent(PlayerProfile profile)
        {
            _current = profile;
            if (profile != null)
            {
                profile.lastPlayedUtc = TimeUtil.NowIso();
                var entry = _index.entries.FirstOrDefault(e => e.id == profile.id);
                if (entry != null) entry.lastPlayedUtc = profile.lastPlayedUtc;
                SaveIndex();
            }
            OnProfileChanged?.Invoke(profile);
        }

        public void SaveCurrent()
        {
            if (Current != null) Save(Current);
        }

        public void Save(PlayerProfile profile)
        {
            if (profile == null || string.IsNullOrEmpty(profile.id)) return;
            WriteAtomic(ProfilePath(profile.id), JsonUtility.ToJson(profile, true));
        }

        public void DeleteProfile(string id)
        {
            string path = ProfilePath(id);
            if (File.Exists(path)) File.Delete(path);
            _index.entries.RemoveAll(e => e.id == id);
            SaveIndex();
            if (Current != null && Current.id == id) SetCurrent(null);
        }

        private static void WriteAtomic(string path, string content)
        {
            try
            {
                string tmp = path + ".tmp";
                File.WriteAllText(tmp, content);
                if (File.Exists(path)) File.Delete(path);
                File.Move(tmp, path);
            }
            catch (Exception e)
            {
                Debug.LogError($"[MenteAtiva] Não foi possível guardar {path}: {e.Message}");
            }
        }

        public static string CleanName(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "Amigo";
            var parts = raw.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var fixedParts = parts.Select(p => p.Length <= 1
                ? p.ToUpperInvariant()
                : char.ToUpperInvariant(p[0]) + p.Substring(1).ToLowerInvariant());
            string result = string.Join(" ", fixedParts);
            return result.Length > 24 ? result.Substring(0, 24) : result;
        }

        private static string Normalize(string s) => (s ?? "").Trim().ToLowerInvariant();

        private void OnApplicationPause(bool paused)
        {
            if (paused) SaveCurrent();
        }

        private void OnApplicationQuit() => SaveCurrent();
    }
}
