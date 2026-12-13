using UnityEngine;

namespace Hackathon.Buildings
{
    /// <summary>
    /// Defensive barrier. It has no behavior of its own: it blocks its grid cell because BuildingSystem
    /// occupies every placed building as <c>CellOccupantType.Building</c>, which is not walkable.
    /// </summary>
    public sealed class BarrierBuilding : BuildingBase
    {
        public BarrierBuilding(BarrierBuildingConfig config, Vector2Int originCell) : base(config, originCell)
        {
        }
    }
}
