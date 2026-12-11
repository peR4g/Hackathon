using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hackathon.Combat
{
    // Управляет всеми боевыми единицами: находит столкновения, тикает юнитов, убирает погибших.
    public sealed class CombatSystem
    {
        private readonly List<CombatUnit> _units = new List<CombatUnit>();
        private readonly UnitDiedEvent _unitDiedEvent;

        public IReadOnlyList<CombatUnit> Units => _units;

        public CombatSystem(UnitDiedEvent unitDiedEvent)
        {
            _unitDiedEvent = unitDiedEvent ?? throw new ArgumentNullException(nameof(unitDiedEvent));
        }

        public CombatUnit Spawn(CombatUnitConfig config, UnitTeam team, Vector3 position, PathfindingGrid grid,
            UnitActionSO defaultAction, PointTarget pointTarget = null)
        {
            CombatUnit unit = new CombatUnit(config, team, position, grid, this, defaultAction, pointTarget);
            _units.Add(unit);
            return unit;
        }

        public void Tick(float deltaTime)
        {
            if (deltaTime < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(deltaTime));
            }

            FindCollisions(); // 1. враг и союзник сблизились — начинается бой

            for (int i = 0; i < _units.Count; i++)
            {
                _units[i].Tick(deltaTime); // 2. поведение и бои
            }

            RemoveDead(); // 3. погибшие покидают бой, событие сообщает о смерти
        }

        // Ближайший живой враг другой стороны в радиусе (для союзных юнитов).
        public CombatUnit FindNearestEnemy(CombatUnit seeker, float radius)
        {
            if (seeker == null)
            {
                throw new ArgumentNullException(nameof(seeker));
            }

            CombatUnit nearest = null;
            float bestSqrDistance = radius * radius;
            for (int i = 0; i < _units.Count; i++)
            {
                CombatUnit other = _units[i];
                if (other.IsDead || other.Team == seeker.Team)
                {
                    continue;
                }

                float sqrDistance = (other.Position - seeker.Position).sqrMagnitude;
                if (sqrDistance <= bestSqrDistance)
                {
                    bestSqrDistance = sqrDistance;
                    nearest = other;
                }
            }

            return nearest;
        }

        private void FindCollisions()
        {
            for (int i = 0; i < _units.Count; i++)
            {
                CombatUnit enemy = _units[i];
                if (enemy.IsDead || enemy.Team != UnitTeam.Enemy)
                {
                    continue;
                }

                for (int j = 0; j < _units.Count; j++)
                {
                    CombatUnit ally = _units[j];
                    if (ally.IsDead || ally.Team != UnitTeam.Ally)
                    {
                        continue;
                    }

                    if (enemy.FightTarget != null || ally.FightTarget != null)
                    {
                        continue; // один из них уже в бою
                    }

                    float distance = Vector3.Distance(enemy.Position, ally.Position);
                    float contact = Mathf.Max(enemy.ContactDistance, ally.ContactDistance);
                    if (distance <= contact)
                    {
                        enemy.EnterFight(ally);
                        ally.EnterFight(enemy);
                    }
                }
            }
        }

        private void RemoveDead()
        {
            for (int i = _units.Count - 1; i >= 0; i--)
            {
                CombatUnit unit = _units[i];
                if (!unit.IsDead)
                {
                    continue;
                }

                _units.RemoveAt(i);
                _unitDiedEvent.Raise(unit);
            }
        }
    }
}
