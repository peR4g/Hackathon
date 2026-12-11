using System.Collections.Generic;
using Hackathon.Core;

namespace Hackathon.Buildings
{
    /// <summary>Temporary free build/demolish handler until the Economy module lands.</summary>
    public sealed class FreeResourceCostHandler : IResourceCostHandler
    {
        public bool CanAfford(IReadOnlyList<ResourceAmount> costs)
        {
            return true;
        }

        public bool TrySpend(IReadOnlyList<ResourceAmount> costs)
        {
            return true;
        }
    }
}
