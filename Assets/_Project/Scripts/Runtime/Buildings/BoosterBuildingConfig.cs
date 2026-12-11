using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hackathon.Buildings
{
    /// <summary>
    /// Booster building data: a building whose config asset is among the targets and stands within the radius
    /// gains <see cref="BonusPercent"/>. Non-sealed because the town hall config derives from it.
    /// </summary>
    [CreateAssetMenu(menuName = "Hackathon/Configs/Buildings/Booster Building Config")]
    public class BoosterBuildingConfig : BuildingConfigBase
    {
        [SerializeField] private int _radius = 1;
        [SerializeField] private float _bonusPercent = 25f;
        [SerializeField] private BuildingConfigBase[] _targetConfigs;

        public int Radius => _radius;

        public float BonusPercent => _bonusPercent;

        public IReadOnlyList<BuildingConfigBase> TargetConfigs => _targetConfigs ?? Array.Empty<BuildingConfigBase>();

        /// <summary>True only when <paramref name="target"/> is one of the listed config assets (asset reference, not class equality).</summary>
        public bool CanBoost(BuildingConfigBase target)
        {
            BuildingConfigBase[] targets = _targetConfigs;
            if (target == null || targets == null)
            {
                return false;
            }

            for (int i = 0; i < targets.Length; i++)
            {
                if (targets[i] == target)
                {
                    return true;
                }
            }

            return false;
        }

        public override BuildingBase CreateBuilding(Vector2Int originCell)
        {
            return new BoosterBuilding(this, originCell);
        }

        public override bool TryValidate(out string error)
        {
            if (!base.TryValidate(out error))
            {
                return false;
            }

            if (_radius < 1)
            {
                error = $"{nameof(_radius)} must be at least 1 (got {_radius}).";
                return false;
            }

            if (!IsPositiveFinite(_bonusPercent))
            {
                error = $"{nameof(_bonusPercent)} must be a finite positive number (got {_bonusPercent}).";
                return false;
            }

            if (_targetConfigs == null || _targetConfigs.Length == 0)
            {
                error = $"{nameof(_targetConfigs)} must hold at least one config.";
                return false;
            }

            for (int i = 0; i < _targetConfigs.Length; i++)
            {
                BuildingConfigBase target = _targetConfigs[i];
                if (target == null)
                {
                    error = $"{nameof(_targetConfigs)}[{i}] must be assigned.";
                    return false;
                }

                if (ReferenceEquals(target, this))
                {
                    error = $"{nameof(_targetConfigs)}[{i}] must not reference its own config.";
                    return false;
                }

                for (int j = 0; j < i; j++)
                {
                    if (_targetConfigs[j] == target)
                    {
                        error = $"{nameof(_targetConfigs)} contains duplicate '{target.Id}'.";
                        return false;
                    }
                }
            }

            error = null;
            return true;
        }
    }
}
