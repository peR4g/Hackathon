using UnityEngine;

namespace Hackathon.Buildings
{
    /// <summary>Housing building instance; the capacity itself is provided by <see cref="BuildingBase.HousingCapacity"/>.</summary>
    public sealed class HousingBuilding : BuildingBase
    {
        public HousingBuilding(HousingBuildingConfig config, Vector2Int originCell) : base(config, originCell)
        {
        }
    }
}
