using System.Collections.Generic;
using UnityEngine;

namespace Hackathon.Buildings
{
    /// <summary>Booster building instance; every adjacency value lives in its config and is delegated read-only.</summary>
    public class BoosterBuilding : BuildingBase, IAdjacencyBooster
    {
        private readonly BoosterBuildingConfig _config;

        public BoosterBuilding(BoosterBuildingConfig config, Vector2Int originCell) : base(config, originCell)
        {
            _config = config;
        }

        public BuildingConfigBase SourceConfig => _config;

        public int Radius => _config.Radius;

        public float BonusPercent => _config.BonusPercent;

        public IReadOnlyList<BuildingConfigBase> TargetConfigs => _config.TargetConfigs;

        public bool CanBoost(BuildingConfigBase target)
        {
            return _config.CanBoost(target);
        }
    }
}
