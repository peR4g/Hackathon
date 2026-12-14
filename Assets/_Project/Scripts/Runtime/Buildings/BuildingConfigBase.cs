using System;
using System.Collections.Generic;
using Hackathon.Core;
using UnityEngine;

namespace Hackathon.Buildings
{
    /// <summary>Base ScriptableObject data for a placeable building; concrete configs create their building instances.</summary>
    public abstract class BuildingConfigBase : ScriptableObject
    {
        [SerializeField] private string _id;
        [SerializeField] private string _displayName;
        [SerializeField] private GameObject _prefab;
        [SerializeField] private int _maxHp = 100;
        [SerializeField] private Vector2Int _footprint = Vector2Int.one;
        [SerializeField] private ResourceAmount[] _buildCost;
        [SerializeField] private ResourceAmount[] _demolishCost;
        [SerializeField] private BuildingCategory _category = BuildingCategory.Economy;
        [SerializeField] private int _housingCapacity;

        public string Id => _id;

        public string DisplayName => _displayName;

        public GameObject Prefab => _prefab;

        public int MaxHp => _maxHp;

        public virtual Vector2Int Footprint => _footprint;

        public IReadOnlyList<ResourceAmount> BuildCost => _buildCost ?? Array.Empty<ResourceAmount>();

        public IReadOnlyList<ResourceAmount> DemolishCost => _demolishCost ?? Array.Empty<ResourceAmount>();

        public BuildingCategory Category => _category;

        public int HousingCapacity => _housingCapacity;

        public abstract BuildingBase CreateBuilding(Vector2Int originCell);

        public virtual bool TryValidate(out string error)
        {
            if (string.IsNullOrWhiteSpace(_id))
            {
                error = $"{nameof(_id)} must not be empty.";
                return false;
            }

            if (_maxHp <= 0)
            {
                error = $"{nameof(_maxHp)} must be positive (got {_maxHp}).";
                return false;
            }

            if (_prefab == null)
            {
                error = $"{nameof(_prefab)} must be assigned.";
                return false;
            }

            Vector2Int footprint = Footprint;
            if (footprint.x < 1 || footprint.y < 1 || footprint.x % 2 == 0 || footprint.y % 2 == 0)
            {
                error = $"{nameof(Footprint)} must be positive and odd on both axes (got {footprint}).";
                return false;
            }

            if (_housingCapacity < 0)
            {
                error = $"{nameof(_housingCapacity)} must be non-negative (got {_housingCapacity}).";
                return false;
            }

            if (!Enum.IsDefined(typeof(BuildingCategory), _category))
            {
                error = $"{nameof(_category)} has undefined {nameof(BuildingCategory)} value {(int)_category}.";
                return false;
            }

            if (!TryValidateCosts(_buildCost, nameof(_buildCost), out error))
            {
                return false;
            }

            if (!TryValidateCosts(_demolishCost, nameof(_demolishCost), out error))
            {
                return false;
            }

            error = null;
            return true;
        }

        private static bool TryValidateCosts(ResourceAmount[] costs, string fieldName, out string error)
        {
            if (costs == null)
            {
                error = null;
                return true;
            }

            for (int i = 0; i < costs.Length; i++)
            {
                if (!costs[i].IsValid)
                {
                    error = $"{fieldName}[{i}] must have a positive {nameof(ResourceAmount.Amount)} (got {costs[i].Amount}).";
                    return false;
                }

                for (int j = i + 1; j < costs.Length; j++)
                {
                    if (costs[i].Type == costs[j].Type)
                    {
                        error = $"{fieldName} contains duplicate {nameof(ResourceType)} {costs[i].Type}.";
                        return false;
                    }
                }
            }

            error = null;
            return true;
        }

        /// <summary>Finite and above zero. NaN fails the comparison on its own, so it is rejected as well.</summary>
        protected static bool IsPositiveFinite(float value)
        {
            return value > 0f && !float.IsNaN(value) && !float.IsInfinity(value);
        }

        protected static bool IsNonNegativeFinite(float value)
        {
            return value >= 0f && !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}
