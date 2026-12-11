using System;

namespace Hackathon.Grid
{
    [Flags]
    public enum CellFlags : byte
    {
        None = 0,
        Buildable = 1 << 0,
        UnitPlaceable = 1 << 1,
        EnemySpawnable = 1 << 2
    }
}
