using UnityEngine;

namespace Hackathon.Core
{
    [CreateAssetMenu(menuName = "Hackathon/Configs/Debug Log Config")]
    public sealed class DebugLogConfig : ScriptableObject
    {
        [SerializeField] private LogCategory _enabledCategories = LogCategory.All;

        public bool IsEnabled(LogCategory category)
        {
            return (_enabledCategories & category) == category;
        }
    }
}
