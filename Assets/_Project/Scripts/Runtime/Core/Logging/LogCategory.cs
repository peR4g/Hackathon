using System;

namespace Hackathon.Core
{
    [Flags]
    public enum LogCategory
    {
        None = 0,
        Core = 1 << 0,
        Grid = 1 << 1,
        Gameplay = 1 << 2,
        UI = 1 << 3,
        Input = 1 << 4,
        Audio = 1 << 5,
        All = ~0
    }
}
