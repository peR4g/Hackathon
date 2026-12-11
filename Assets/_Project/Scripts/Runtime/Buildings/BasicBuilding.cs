using UnityEngine;

namespace Hackathon.Buildings
{
    public sealed class BasicBuilding : BuildingBase
    {
        public BasicBuilding(BasicBuildingConfig config, Vector2Int originCell) : base(config, originCell)
        {
        }
    }
}
