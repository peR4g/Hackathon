using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hackathon.Buildings
{
    /// <summary>
    /// Recruit building data. Unit ids stay free-form strings: Combat has no unit id to reference yet and
    /// Buildings takes no dependency on it.
    /// </summary>
    [CreateAssetMenu(menuName = "Hackathon/Configs/Buildings/Recruit Building Config")]
    public sealed class RecruitBuildingConfig : BuildingConfigBase
    {
        [SerializeField] private string[] _unlockedUnitIds;
        [SerializeField] private int _maxQueueSize = 5;

        public IReadOnlyList<string> UnlockedUnitIds => _unlockedUnitIds ?? Array.Empty<string>();

        public int MaxQueueSize => _maxQueueSize;

        public override BuildingBase CreateBuilding(Vector2Int originCell)
        {
            return new RecruitBuilding(this, originCell);
        }

        public override bool TryValidate(out string error)
        {
            if (!base.TryValidate(out error))
            {
                return false;
            }

            if (_unlockedUnitIds == null || _unlockedUnitIds.Length == 0)
            {
                error = $"{nameof(_unlockedUnitIds)} must hold at least one unit id.";
                return false;
            }

            for (int i = 0; i < _unlockedUnitIds.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(_unlockedUnitIds[i]))
                {
                    error = $"{nameof(_unlockedUnitIds)}[{i}] must not be blank.";
                    return false;
                }

                for (int j = 0; j < i; j++)
                {
                    if (_unlockedUnitIds[j] == _unlockedUnitIds[i])
                    {
                        error = $"{nameof(_unlockedUnitIds)} contains duplicate '{_unlockedUnitIds[i]}'.";
                        return false;
                    }
                }
            }

            if (_maxQueueSize <= 0)
            {
                error = $"{nameof(_maxQueueSize)} must be positive (got {_maxQueueSize}).";
                return false;
            }

            error = null;
            return true;
        }
    }
}
