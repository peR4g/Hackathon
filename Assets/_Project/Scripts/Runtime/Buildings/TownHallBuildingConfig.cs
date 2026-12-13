using UnityEngine;

namespace Hackathon.Buildings
{
    /// <summary>
    /// Town hall data: a booster whose footprint must equal the grid's town hall size. It is auto-spawned by
    /// BuildingSystem and is never part of a building palette.
    /// </summary>
    [CreateAssetMenu(menuName = "Hackathon/Configs/Buildings/Town Hall Building Config")]
    public sealed class TownHallBuildingConfig : BoosterBuildingConfig
    {
        public override BuildingBase CreateBuilding(Vector2Int originCell)
        {
            return new TownHallBuilding(this, originCell);
        }
    }
}
