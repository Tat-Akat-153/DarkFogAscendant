using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace DarkFogAscendant
{
    [Serializable]
    public sealed class SaveEnvelope
    {
        public string magic = "DFA-ASCENDANT";
        public int version = 1;
        public string payload = "";
        public string sha256 = "";
    }

    internal static class SaveStore
    {
        private static string DirectoryPath => Path.Combine(BepInEx.Paths.ConfigPath, "DarkFogAscendant", "saves");

        public static string Sanitize(string name)
        {
            if (string.IsNullOrEmpty(name)) name = "session";
            foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
            return name.Length > 80 ? name.Substring(0, 80) : name;
        }

        private static string PathFor(string gameName, int seed)
        {
            return Path.Combine(DirectoryPath, Sanitize(gameName) + "-" + seed + ".json");
        }

        public static void Save(HiveState state)
        {
            if (state == null || !state.initialized || string.IsNullOrEmpty(state.gameName)) return;
            try
            {
                Directory.CreateDirectory(DirectoryPath);
                state.schema = 1;
                string payload = JsonUtility.ToJson(state, true);
                var envelope = new SaveEnvelope { payload = payload, sha256 = Sha256(payload) };
                string path = PathFor(state.gameName, state.galaxySeed);
                string tmp = path + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(envelope, true), new UTF8Encoding(false));
                if (File.Exists(path)) File.Replace(tmp, path, null);
                else File.Move(tmp, path);
            }
            catch (Exception ex) { Log.Warn("State save failed: " + ex.Message); }
        }

        public static HiveState Load(string gameName, int seed)
        {
            var loaded = LoadFrom(PathFor(gameName, seed), gameName, seed);
            if (loaded != null) return loaded;
            try
            {
                // "Save as" and LastExit can differ from the original save name. The galaxy
                // seed is the stable identity, so recover the latest valid matching sidecar.
                if (!Directory.Exists(DirectoryPath)) return null;
                var files = Directory.GetFiles(DirectoryPath, "*-" + seed + ".json");
                Array.Sort(files, (a, b) => File.GetLastWriteTimeUtc(b).CompareTo(File.GetLastWriteTimeUtc(a)));
                foreach (var file in files)
                {
                    loaded = LoadFrom(file, gameName, seed);
                    if (loaded != null)
                    {
                        Log.Info("Recovered hive state for renamed save from " + Path.GetFileName(file));
                        return loaded;
                    }
                }
            }
            catch (Exception ex) { Log.Warn("Seed-based save recovery failed: " + ex.Message); }
            return null;
        }

        private static HiveState LoadFrom(string path, string gameName, int seed)
        {
            try
            {
                if (!File.Exists(path)) return null;
                var envelope = JsonUtility.FromJson<SaveEnvelope>(File.ReadAllText(path, Encoding.UTF8));
                if (envelope == null || envelope.magic != "DFA-ASCENDANT" || string.IsNullOrEmpty(envelope.payload)) return null;
                if (envelope.sha256 != Sha256(envelope.payload))
                {
                    Log.Error("Refusing corrupted Dark Fog Ascendant state: checksum mismatch.");
                    return null;
                }
                var state = JsonUtility.FromJson<HiveState>(envelope.payload);
                if (state == null || state.schema != 1 || state.galaxySeed != seed) return null;
                state.gameName = gameName;
                state.Normalize();
                Log.Info("Loaded hive strategy state: tick " + state.tick + ", bases " + state.bases.Count + ", colonies " + state.colonies.Count);
                return state;
            }
            catch (Exception ex)
            {
                Log.Warn("State load failed; a new state will be initialized: " + ex.Message);
                return null;
            }
        }

        private static string Sha256(string text)
        {
            using (var sha = SHA256.Create())
            {
                byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(text));
                var sb = new StringBuilder(bytes.Length * 2);
                for (int i = 0; i < bytes.Length; i++) sb.Append(bytes[i].ToString("x2"));
                return sb.ToString();
            }
        }
    }
}
