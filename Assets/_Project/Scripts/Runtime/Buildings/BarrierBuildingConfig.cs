using UnityEngine;

namespace Hackathon.Buildings
{
    /// <summary>
    /// Barrier data. A barrier has no extra fields: its only gameplay effect is the occupied, non-walkable
    /// building cell, so validation is the base config validation.
    /// </summary>
    [CreateAssetMenu(menuName = "Hackathon/Configs/Buildings/Barrier Building Config")]
    public sealed class BarrierBuildingConfig : BuildingConfigBase
    {
        public override BuildingBase CreateBuilding(Vector2Int originCell)
        {
            return new BarrierBuilding(this, originCell);
        }

        public override bool TryValidate(out string error)
        {
            return base.TryValidate(out error);
        }
    }
}
