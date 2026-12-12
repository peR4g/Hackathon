using System;
using Hackathon.Core;
using UnityEngine;

namespace Hackathon.Buildings
{
    /// <summary>Resource producer data. The output per cycle is multiplied by the building's adjacency multiplier.</summary>
    [CreateAssetMenu(menuName = "Hackathon/Configs/Buildings/Resource Building Config")]
    public sealed class ResourceBuildingConfig : BuildingConfigBase
    {
        [SerializeField] private ResourceType _producedResource;
        [SerializeField] private int _baseOutputPerCycle = 10;

        public ResourceType ProducedResource => _producedResource;

        public int BaseOutputPerCycle => _baseOutputPerCycle;

        public override BuildingBase CreateBuilding(Vector2Int originCell)
        {
            return new ResourceBuilding(this, originCell);
        }

        public override bool TryValidate(out string error)
        {
            if (!base.TryValidate(out error))
            {
                return false;
            }

            if (!Enum.IsDefined(typeof(ResourceType), _producedResource))
            {
                error = $"{nameof(_producedResource)} has undefined {nameof(ResourceType)} value {(int)_producedResource}.";
                return false;
            }

            if (_baseOutputPerCycle <= 0)
            {
                error = $"{nameof(_baseOutputPerCycle)} must be positive (got {_baseOutputPerCycle}).";
                return false;
            }

            error = null;
            return true;
        }
    }
}
