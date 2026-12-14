using UnityEngine;

namespace Hackathon.Buildings
{
    /// <summary>
    /// Attack building data. <see cref="Range"/>, <see cref="MinRange"/> and <see cref="AoeRadius"/> are cells,
    /// multiplied by <c>Grid.CellSize</c> in combat; <see cref="MinRange"/> is the dead zone around the tower.
    /// <see cref="Damage"/> is per hit, <see cref="AttackInterval"/> is seconds. Data only: targeting and firing
    /// are deferred.
    /// </summary>
    [CreateAssetMenu(menuName = "Hackathon/Configs/Buildings/Attack Building Config")]
    public sealed class AttackBuildingConfig : BuildingConfigBase
    {
        [SerializeField] private float _damage = 10f;
        [SerializeField] private float _range = 6f;
        [SerializeField] private float _minRange = 0f;
        [SerializeField] private float _attackInterval = 1f;
        [SerializeField] private float _aoeRadius = 0f;

        public float Damage => _damage;

        public float Range => _range;

        public float MinRange => _minRange;

        public float AttackInterval => _attackInterval;

        public float AoeRadius => _aoeRadius;

        /// <summary>Derived from the radius, so there is no "AoE with radius 0" state.</summary>
        public bool IsAoe => AoeRadius > 0f;

        public override BuildingBase CreateBuilding(Vector2Int originCell)
        {
            return new AttackBuilding(this, originCell);
        }

        public override bool TryValidate(out string error)
        {
            if (!base.TryValidate(out error))
            {
                return false;
            }

            if (!IsPositiveFinite(_damage))
            {
                error = $"{nameof(_damage)} must be a finite positive number (got {_damage}).";
                return false;
            }

            if (!IsPositiveFinite(_range))
            {
                error = $"{nameof(_range)} must be a finite positive number (got {_range}).";
                return false;
            }

            if (!IsNonNegativeFinite(_minRange))
            {
                error = $"{nameof(_minRange)} must be a finite non-negative number (got {_minRange}).";
                return false;
            }

            if (_minRange >= _range)
            {
                error = $"{nameof(_minRange)} must be less than {nameof(_range)} (got {_minRange} >= {_range}).";
                return false;
            }

            if (!IsPositiveFinite(_attackInterval))
            {
                error = $"{nameof(_attackInterval)} must be a finite positive number (got {_attackInterval}).";
                return false;
            }

            if (!IsNonNegativeFinite(_aoeRadius))
            {
                error = $"{nameof(_aoeRadius)} must be a finite non-negative number (got {_aoeRadius}).";
                return false;
            }

            error = null;
            return true;
        }
    }
}
