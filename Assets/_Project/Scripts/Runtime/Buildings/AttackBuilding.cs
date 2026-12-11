using UnityEngine;

namespace Hackathon.Buildings
{
    /// <summary>Attack building (tower). Stage 3 carries its data only; there is no targeting or firing logic.</summary>
    public sealed class AttackBuilding : BuildingBase
    {
        public AttackBuilding(AttackBuildingConfig config, Vector2Int originCell) : base(config, originCell)
        {
        }
    }
}
