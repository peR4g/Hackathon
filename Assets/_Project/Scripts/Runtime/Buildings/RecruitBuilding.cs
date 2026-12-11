using System.Collections.Generic;
using UnityEngine;

namespace Hackathon.Buildings
{
    /// <summary>Recruit building. Stage 3 stores what it can recruit; queueing and spawning units are deferred.</summary>
    public sealed class RecruitBuilding : BuildingBase
    {
        private readonly RecruitBuildingConfig _config;

        public RecruitBuilding(RecruitBuildingConfig config, Vector2Int originCell) : base(config, originCell)
        {
            _config = config;
        }

        public IReadOnlyList<string> UnlockedUnitIds => _config.UnlockedUnitIds;

        public int MaxQueueSize => _config.MaxQueueSize;
    }
}
