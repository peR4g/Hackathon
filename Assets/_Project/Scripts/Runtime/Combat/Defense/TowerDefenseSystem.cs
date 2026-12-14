using System;
using System.Collections.Generic;
using Hackathon.Buildings;
using Hackathon.Grid;
using UnityEngine;

namespace Hackathon.Combat
{
    /// <summary>
    /// Owns tower targeting and fire: keeps an <see cref="AttackBuilding"/> list in sync with BuildingSystem
    /// and damages the nearest live enemy of each tower, plus an AoE splash around that primary target.
    /// </summary>
    public sealed class TowerDefenseSystem : IDisposable
    {
        private readonly GridSystem _grid;
        private readonly BuildingSystem _buildings;
        private readonly CombatSystem _combat;
        private readonly List<TowerState> _states = new List<TowerState>();
        private bool _disposed;

        /// <summary>Raised after a tower's shot lands, for the projectile view only; damage is already applied.</summary>
        public event Action<AttackBuilding, CombatUnit> Shot;

        public TowerDefenseSystem(GridSystem grid, BuildingSystem buildings, CombatSystem combat)
        {
            _grid = grid ?? throw new ArgumentNullException(nameof(grid));
            _buildings = buildings ?? throw new ArgumentNullException(nameof(buildings));
            _combat = combat ?? throw new ArgumentNullException(nameof(combat));

            _buildings.BuildingPlaced += OnBuildingPlaced;
            _buildings.BuildingRemoved += OnBuildingRemoved;

            IReadOnlyList<BuildingBase> placed = _buildings.Buildings;
            for (int i = 0; i < placed.Count; i++)
            {
                if (placed[i] is AttackBuilding tower)
                {
                    AddState(tower);
                }
            }
        }

        public void Tick(float deltaTime)
        {
            if (!(deltaTime >= 0f) || float.IsInfinity(deltaTime))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(deltaTime),
                    deltaTime,
                    "Delta time must be finite and non-negative.");
            }

            for (int stateIndex = 0; stateIndex < _states.Count; stateIndex++)
            {
                TowerState state = _states[stateIndex];
                state.Cooldown -= deltaTime;
                if (state.Cooldown > 0f)
                {
                    continue;
                }

                AttackBuilding tower = state.Building;
                Vector3 center = _grid.CellToWorldCenter(tower.OriginCell);
                float minRangeSqr = tower.MinRange * _grid.CellSize;
                minRangeSqr *= minRangeSqr;
                float rangeSqr = tower.Range * _grid.CellSize;
                rangeSqr *= rangeSqr;
                CombatUnit target = FindNearestEnemy(center, minRangeSqr, rangeSqr);
                if (target == null)
                {
                    continue;
                }

                target.TakeDamage(tower.Damage);
                if (tower.IsAoe)
                {
                    ApplyAoe(target, tower);
                }

                Shot?.Invoke(tower, target);
                state.Cooldown = tower.AttackInterval;
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _buildings.BuildingPlaced -= OnBuildingPlaced;
            _buildings.BuildingRemoved -= OnBuildingRemoved;
            _states.Clear();
        }

        private void AddState(AttackBuilding tower)
        {
            // The first shot comes after a full interval; a tower that never finds a target keeps its
            // cooldown at or below zero, so it fires on the first tick a target enters range.
            _states.Add(new TowerState { Building = tower, Cooldown = tower.AttackInterval });
        }

        private CombatUnit FindNearestEnemy(Vector3 center, float minRangeSqr, float rangeSqr)
        {
            CombatUnit nearest = null;
            float nearestSqr = float.MaxValue;
            IReadOnlyList<CombatUnit> units = _combat.Units;
            for (int i = 0; i < units.Count; i++)
            {
                CombatUnit unit = units[i];
                if (unit.IsDead || unit.Team != UnitTeam.Enemy)
                {
                    continue;
                }

                float dx = unit.Position.x - center.x;
                float dz = unit.Position.z - center.z;
                float sqrDistance = dx * dx + dz * dz;
                if (minRangeSqr <= sqrDistance && sqrDistance <= rangeSqr && sqrDistance < nearestSqr)
                {
                    nearest = unit;
                    nearestSqr = sqrDistance;
                }
            }

            return nearest;
        }

        private void ApplyAoe(CombatUnit primary, AttackBuilding tower)
        {
            float aoeSqr = tower.AoeRadius * _grid.CellSize;
            aoeSqr *= aoeSqr;
            Vector3 primaryPosition = primary.Position;
            IReadOnlyList<CombatUnit> units = _combat.Units;
            for (int i = 0; i < units.Count; i++)
            {
                CombatUnit unit = units[i];
                if (unit.IsDead || unit.Team != UnitTeam.Enemy || ReferenceEquals(unit, primary))
                {
                    continue;
                }

                float dx = unit.Position.x - primaryPosition.x;
                float dz = unit.Position.z - primaryPosition.z;
                if (dx * dx + dz * dz <= aoeSqr)
                {
                    unit.TakeDamage(tower.Damage);
                }
            }
        }

        private void OnBuildingPlaced(BuildingBase building)
        {
            if (building is AttackBuilding tower)
            {
                AddState(tower);
            }
        }

        private void OnBuildingRemoved(BuildingRemovedInfo info)
        {
            for (int i = 0; i < _states.Count; i++)
            {
                if (ReferenceEquals(_states[i].Building, info.Building))
                {
                    _states.RemoveAt(i);
                    return;
                }
            }
        }

        private sealed class TowerState
        {
            public AttackBuilding Building;
            public float Cooldown;
        }
    }
}
