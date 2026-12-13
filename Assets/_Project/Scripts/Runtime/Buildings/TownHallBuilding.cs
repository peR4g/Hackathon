using UnityEngine;

namespace Hackathon.Buildings
{
    /// <summary>
    /// The town hall: stands on the reserved town hall cells, cannot be demolished, and its destruction is
    /// announced by BuildingSystem. Loses only when destroyed by damage.
    /// </summary>
    public sealed class TownHallBuilding : BoosterBuilding
    {
        public TownHallBuilding(TownHallBuildingConfig config, Vector2Int originCell) : base(config, originCell)
        {
        }

        public override bool CanDemolish => false;
    }
}
