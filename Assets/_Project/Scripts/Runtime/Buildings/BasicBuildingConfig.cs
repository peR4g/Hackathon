using UnityEngine;

namespace Hackathon.Buildings
{
    [CreateAssetMenu(menuName = "Hackathon/Configs/Buildings/Basic Building Config")]
    public sealed class BasicBuildingConfig : BuildingConfigBase
    {
        public override BuildingBase CreateBuilding(Vector2Int originCell)
        {
            return new BasicBuilding(this, originCell);
        }
    }
}
