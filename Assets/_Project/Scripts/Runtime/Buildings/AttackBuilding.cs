using UnityEngine;

namespace Hackathon.Buildings
{
    /// <summary>
    /// Attack building (tower). It exposes its combat stats; targeting and firing belong to
    /// <c>TowerDefenseSystem</c>, not to the building itself.
    /// </summary>
    public sealed class AttackBuilding : BuildingBase
    {
        private readonly AttackBuildingConfig _config;

        public AttackBuilding(AttackBuildingConfig config, Vector2Int originCell) : base(config, originCell)
        {
            _config = config;
        }

        public float Damage => _config.Damage;

        public float Range => _config.Range;

        public float MinRange => _config.MinRange;

        public float AttackInterval => _config.AttackInterval;

        public float AoeRadius => _config.AoeRadius;

        public bool IsAoe => _config.IsAoe;
    }
}
