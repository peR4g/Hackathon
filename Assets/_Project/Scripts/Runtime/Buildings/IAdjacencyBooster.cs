using System.Collections.Generic;

namespace Hackathon.Buildings
{
    /// <summary>
    /// Building role that raises the adjacency multiplier of other buildings: every building whose config asset is
    /// listed in <see cref="TargetConfigs"/> and stands within <see cref="Radius"/> gains <see cref="BonusPercent"/>.
    /// </summary>
    public interface IAdjacencyBooster
    {
        BuildingConfigBase SourceConfig { get; }

        int Radius { get; }

        float BonusPercent { get; }

        IReadOnlyList<BuildingConfigBase> TargetConfigs { get; }

        bool CanBoost(BuildingConfigBase target);
    }
}
