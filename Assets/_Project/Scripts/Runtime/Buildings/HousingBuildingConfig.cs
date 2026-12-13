using UnityEngine;

namespace Hackathon.Buildings
{
    /// <summary>Housing building data: grants population capacity equal to the base <see cref="BuildingConfigBase.HousingCapacity"/>.</summary>
    [CreateAssetMenu(menuName = "Hackathon/Configs/Buildings/Housing Building Config")]
    public sealed class HousingBuildingConfig : BuildingConfigBase
    {
        public override BuildingBase CreateBuilding(Vector2Int originCell)
        {
            return new HousingBuilding(this, originCell);
        }

        public override bool TryValidate(out string error)
        {
            if (!base.TryValidate(out error))
            {
                return false;
            }

            if (HousingCapacity <= 0)
            {
                error = $"{nameof(HousingCapacity)} must be positive (got {HousingCapacity}).";
                return false;
            }

            error = null;
            return true;
        }
    }
}
