using Hackathon.Core;

namespace Hackathon.Economy
{
    /// <summary>Russian display names for resource types shown by the HUD and the recruit panel.</summary>
    public static class ResourceDisplayNames
    {
        private static readonly string[] Names = { "Еда", "Дерево", "Железо", "Люди", "Трофеи" };

        public static string Get(ResourceType type)
        {
            int index = (int)type;
            if (index < 0 || index >= Names.Length)
            {
                GameLog.Error(LogCategory.Gameplay, $"{nameof(ResourceDisplayNames)}: undefined resource value {index}.");
                return "?";
            }

            return Names[index];
        }
    }
}
