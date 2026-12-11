namespace Hackathon.Grid
{
    /// <summary>State of a single grid cell: zone flags plus the current occupant.</summary>
    public readonly struct GridCell
    {
        public GridCell(CellFlags flags, CellOccupantType occupant)
        {
            Flags = flags;
            Occupant = occupant;
        }

        public CellFlags Flags { get; }

        public CellOccupantType Occupant { get; }

        public bool IsOccupied => Occupant != CellOccupantType.None;

        public bool CanBuild => !IsOccupied && (Flags & CellFlags.Buildable) != 0;

        public bool CanPlaceUnit => !IsOccupied && (Flags & CellFlags.UnitPlaceable) != 0;

        public bool CanSpawnEnemy => !IsOccupied && (Flags & CellFlags.EnemySpawnable) != 0;
    }
}
