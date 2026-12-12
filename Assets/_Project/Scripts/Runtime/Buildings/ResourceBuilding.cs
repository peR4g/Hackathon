using Hackathon.Core;
using UnityEngine;

namespace Hackathon.Buildings
{
    /// <summary>
    /// Resource producer. It has no tick of its own: Economy reads <see cref="EffectiveOutput"/> and follows
    /// the building events of BuildingSystem.
    /// </summary>
    public sealed class ResourceBuilding : BuildingBase
    {
        private readonly ResourceBuildingConfig _config;

        public ResourceBuilding(ResourceBuildingConfig config, Vector2Int originCell) : base(config, originCell)
        {
            _config = config;
        }

        public ResourceType ProducedResource => _config.ProducedResource;

        public float EffectiveOutput => _config.BaseOutputPerCycle * AdjacencyBonusMultiplier;
    }
}
