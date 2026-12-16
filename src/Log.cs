using BepInEx.Logging;
using System.Collections.Generic;

namespace DarkFogAscendant
{
    internal static class Log
    {
        private static ManualLogSource _source;
        private static readonly HashSet<string> SeenWarnings = new HashSet<string>();
        public static void Init(ManualLogSource source) => _source = source;
        public static void Info(object message) => _source?.LogInfo(message);
        public static void Warn(object message) => _source?.LogWarning(message);
        public static void Error(object message) => _source?.LogError(message);
        public static void WarnOnce(string key, object message)
        {
            lock (SeenWarnings)
            {
                if (!SeenWarnings.Add(key)) return;
            }
            Warn(message);
        }
        public static void Debug(object message)
        {
#if DEBUG
            _source?.LogDebug(message);
#endif
        }
    }
}
