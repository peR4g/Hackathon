using System.Collections.Generic;
using Hackathon.Core;

namespace Hackathon.Buildings
{
    /// <summary>Always-affordable <see cref="IResourceCostHandler"/> kept as the EditMode test double; production uses <c>EconomySystem</c>.</summary>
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
