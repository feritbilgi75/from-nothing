using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace FromNothing.Persistence
{
    public interface IWorldRepository
    {
        IReadOnlyList<WorldMeta> ListWorlds();
        bool Save(WorldSave save, WorldMeta meta, out string error);
        bool TryLoad(string worldId, out WorldSave save, out string error, out bool recoveredFromBackup);
        bool Delete(string worldId);
    }

    /// <summary>
    /// File-based world slots: &lt;root&gt;/&lt;worldId&gt;/world.fnsave (+ world.fnsave.bak, meta.json).
    /// Writes are atomic (temp file → replace with backup). Loads verify a SHA-256 checksum and the schema version,
    /// fall back to the backup on corruption, and migrate older schemas.
    /// </summary>
    public sealed class FileWorldRepository : IWorldRepository
    {
        private const string SaveName = "world.fnsave";
        private readonly string _root;

        public FileWorldRepository(string root)
        {
            _root = root;
            Directory.CreateDirectory(_root);
        }

        public static string DefaultRoot => Path.Combine(Application.persistentDataPath, "Worlds");

        private string Dir(string id) => Path.Combine(_root, Sanitize(id));
        private static string Sanitize(string id)
        {
            var sb = new StringBuilder();
            foreach (char c in id ?? "") sb.Append(char.IsLetterOrDigit(c) || c == '-' || c == '_' ? c : '_');
            return sb.Length > 0 ? sb.ToString() : "world";
        }

        public IReadOnlyList<WorldMeta> ListWorlds()
        {
            var list = new List<WorldMeta>();
            if (!Directory.Exists(_root)) return list;
            foreach (var d in Directory.GetDirectories(_root))
            {
                var metaPath = Path.Combine(d, "meta.json");
                if (!File.Exists(metaPath) || !File.Exists(Path.Combine(d, SaveName)) && !File.Exists(Path.Combine(d, SaveName + ".bak"))) continue;
                try { var m = JsonUtility.FromJson<WorldMeta>(File.ReadAllText(metaPath)); if (m != null) list.Add(m); }
                catch { /* a broken preview never hides a world: skip just the preview */ }
            }
            list.Sort((a, b) => string.CompareOrdinal(b.SavedAtUtc, a.SavedAtUtc));
            return list;
        }

        public static string Hash(string payload)
        {
            using (var sha = SHA256.Create())
            {
                var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(payload));
                var sb = new StringBuilder(bytes.Length * 2);
                foreach (var b in bytes) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }

        public bool Save(WorldSave save, WorldMeta meta, out string error)
        {
            error = null;
            try
            {
                string dir = Dir(save.WorldId);
                Directory.CreateDirectory(dir);
                string payload = JsonUtility.ToJson(save);
                var env = new SaveEnvelope { SchemaVersion = save.SchemaVersion, Sha256 = Hash(payload), Payload = payload };
                string path = Path.Combine(dir, SaveName);
                string tmp = path + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(env));
                if (File.Exists(path)) File.Replace(tmp, path, path + ".bak");
                else File.Move(tmp, path);
                File.WriteAllText(Path.Combine(dir, "meta.json"), JsonUtility.ToJson(meta, true));
                return true;
            }
            catch (Exception e)
            {
                error = e.Message;
                return false;
            }
        }

        public bool TryLoad(string worldId, out WorldSave save, out string error, out bool recoveredFromBackup)
        {
            recoveredFromBackup = false;
            string path = Path.Combine(Dir(worldId), SaveName);
            if (TryRead(path, out save, out error)) return true;
            string primaryError = error;
            if (TryRead(path + ".bak", out save, out error))
            {
                recoveredFromBackup = true;
                error = "Recovered from backup: " + primaryError;
                return true;
            }
            error = primaryError;
            return false;
        }

        public static bool TryRead(string path, out WorldSave save, out string error)
        {
            save = null; error = null;
            try
            {
                if (!File.Exists(path)) { error = "Save file not found."; return false; }
                var env = JsonUtility.FromJson<SaveEnvelope>(File.ReadAllText(path));
                if (env == null || env.Format != "FromNothing.World" || string.IsNullOrEmpty(env.Payload)) { error = "Not a From Nothing world file."; return false; }
                if (env.SchemaVersion > WorldSave.CurrentSchema) { error = $"World was saved by a newer version (schema {env.SchemaVersion})."; return false; }
                if (Hash(env.Payload) != env.Sha256) { error = "Checksum mismatch: the save is corrupted."; return false; }
                save = JsonUtility.FromJson<WorldSave>(env.Payload);
                if (save == null) { error = "Save payload unreadable."; return false; }
                return SaveMigrations.Migrate(save, out error);
            }
            catch (Exception e)
            {
                error = "Save unreadable: " + e.Message;
                save = null;
                return false;
            }
        }

        public bool Delete(string worldId)
        {
            string dir = Dir(worldId);
            if (!Directory.Exists(dir)) return false;
            Directory.Delete(dir, true);
            return true;
        }
    }

    public static class SaveMigrations
    {
        /// <summary>Upgrades a loaded save in place, one schema step at a time.</summary>
        public static bool Migrate(WorldSave save, out string error)
        {
            error = null;
            if (save.SchemaVersion < 1 || save.SchemaVersion > WorldSave.CurrentSchema) { error = $"Unsupported schema {save.SchemaVersion}."; return false; }
            // Future: while (save.SchemaVersion < CurrentSchema) { switch (save.SchemaVersion) { case 1: ...; break; } save.SchemaVersion++; }
            return true;
        }
    }
}
