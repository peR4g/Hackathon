using System.Diagnostics;
using UnityEngine;

namespace Hackathon.Core
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class GameLog
    {
        private static DebugLogConfig _config;

        public static void Configure(DebugLogConfig config)
        {
            _config = config;
        }

        [Conditional("UNITY_EDITOR")]
        [Conditional("DEBUG")]
        public static void Info(LogCategory category, string message)
        {
            if (_config != null && !_config.IsEnabled(category))
            {
                return;
            }

            UnityEngine.Debug.Log(message);
        }

        public static void Warn(LogCategory category, string message)
        {
            UnityEngine.Debug.LogWarning(message);
        }

        public static void Error(LogCategory category, string message)
        {
            UnityEngine.Debug.LogError(message);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            _config = null;
        }
    }
}
