using System.Collections.Generic;

namespace Hackathon.Core
{
    /// <summary>Spends resource costs; the Economy module will provide the real implementation.</summary>
    public interface IResourceCostHandler
    {
        bool CanAfford(IReadOnlyList<ResourceAmount> costs);

        bool TrySpend(IReadOnlyList<ResourceAmount> costs);
    }
}
