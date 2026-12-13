using System;
using Hackathon.Core;
using Hackathon.Economy;

namespace Hackathon.Combat
{
    /// <summary>
    /// Pure C# trophy producer: every dead enemy awards trophies through <see cref="EconomySystem.Grant"/>.
    /// Allies never award; there is no kill attribution, so a melee, tower or AoE death counts the same.
    /// </summary>
    public sealed class TrophySystem : IDisposable
    {
        private readonly int _trophiesPerEnemy;
        private EconomySystem _economy;
        private UnitDiedEvent _unitDiedEvent;
        private bool _disposed;

        public TrophySystem(EconomySystem economy, UnitDiedEvent unitDiedEvent, int trophiesPerEnemy = 1)
        {
            _economy = economy ?? throw new ArgumentNullException(nameof(economy));
            _unitDiedEvent = unitDiedEvent ?? throw new ArgumentNullException(nameof(unitDiedEvent));

            if (trophiesPerEnemy <= 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(trophiesPerEnemy),
                    trophiesPerEnemy,
                    "Trophies per enemy must be positive.");
            }

            _trophiesPerEnemy = trophiesPerEnemy;
            _unitDiedEvent.Raised += HandleUnitDied;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            if (_unitDiedEvent != null)
            {
                _unitDiedEvent.Raised -= HandleUnitDied;
                _unitDiedEvent = null;
            }

            _economy = null;
        }

        private void HandleUnitDied(CombatUnit unit)
        {
            if (_disposed)
            {
                return;
            }

            if (unit == null)
            {
                GameLog.Error(LogCategory.Gameplay, $"{nameof(TrophySystem)}: died unit is null; no trophies awarded.");
                return;
            }

            if (unit.Team != UnitTeam.Enemy)
            {
                return; // союзники трофеев не дают
            }

            _economy.Grant(ResourceType.Trophies, _trophiesPerEnemy);
        }
    }
}
