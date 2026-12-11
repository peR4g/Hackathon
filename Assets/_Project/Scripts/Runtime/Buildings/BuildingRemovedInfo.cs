using UnityEngine;

namespace Hackathon.Buildings
{
    public readonly struct BuildingRemovedInfo
    {
        public BuildingRemovedInfo(BuildingBase building, Vector2Int originCell, BuildingRemovalReason reason)
        {
            Building = building;
            OriginCell = originCell;
            Reason = reason;
        }

        public BuildingBase Building { get; }

        public Vector2Int OriginCell { get; }

        public BuildingRemovalReason Reason { get; }
    }
}
