using System.Collections.Generic;
using UnityEngine;

namespace Hackathon.Buildings
{
    /// <summary>Recruit building: what it can recruit and how many living units it still supports.</summary>
    public sealed class RecruitBuilding : BuildingBase
    {
        private readonly RecruitBuildingConfig _config;
        private int _aliveRecruited;

        public RecruitBuilding(RecruitBuildingConfig config, Vector2Int originCell) : base(config, originCell)
        {
            _config = config;
        }

        public IReadOnlyList<string> UnlockedUnitIds => _config.UnlockedUnitIds;

        public int MaxUnits => _config.MaxUnits;

        public int AliveRecruited => _aliveRecruited;

        public int AvailableUnits => Mathf.Max(0, MaxUnits - _aliveRecruited);

        public bool TryRegisterRecruited(int count)
        {
            if (count <= 0 || _aliveRecruited + count > MaxUnits)
            {
                return false;
            }

            _aliveRecruited += count;
            return true;
        }

        public void UnregisterRecruited(int count)
        {
            if (count <= 0)
            {
                return;
            }

            _aliveRecruited = Mathf.Max(0, _aliveRecruited - count);
        }
    }
}
