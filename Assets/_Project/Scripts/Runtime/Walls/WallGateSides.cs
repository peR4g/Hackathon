using System;

namespace Hackathon.Walls
{
    /// <summary>Ring sides that spawn a 1x1 gate at their midpoint.</summary>
    [Flags]
    public enum WallGateSides
    {
        None = 0,
        North = 1 << 0,
        East = 1 << 1,
        South = 1 << 2,
        West = 1 << 3,
        All = North | East | South | West
    }
}
