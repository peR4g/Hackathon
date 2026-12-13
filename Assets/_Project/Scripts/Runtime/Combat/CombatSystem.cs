using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hackathon.Combat
{
    // Управляет всеми боевыми единицами: сводит в бой тех, кто достаёт друг до друга, тикает юнитов,
    // убирает погибших.
    public sealed class CombatSystem
    {
        // приоритеты цели (см. TargetPriority)
        private const int PriorityAttacksMe = 0;
        private const int PriorityOwn = 1;
        private const int PriorityFree = 2;
        private const int PriorityClaimed = 3;

        private readonly List<CombatUnit> _units = new List<CombatUnit>();
        private readonly UnitDiedEvent _unitDiedEvent;

        public IReadOnlyList<CombatUnit> Units => _units;

        // Выстрел лучника по цели (юнит, ратуша, ворота): откуда стреляли и куда летит снаряд.
        // Урон к этому моменту уже нанесён — событие только для вида снаряда.
        public event Action<CombatUnit, Vector3> Shot;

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

            EngageUnitsInReach(); // 1. противники в радиусе удара друг друга — начинаются бои

            for (int i = 0; i < _units.Count; i++)
            {
                _units[i].Tick(deltaTime); // 2. поведение и бои
            }

            RemoveDead(); // 3. погибшие покидают бой, событие сообщает о смерти
        }

        // Выстрел лучника: подписчики рисуют снаряд. Вызывается из CombatUnit после нанесения урона.
        internal void NotifyShot(CombatUnit shooter, Vector3 target)
        {
            Shot?.Invoke(shooter, target);
        }

        // Цель охоты для юнита: лучший противник в круге radius вокруг center (для охраны center — её станция).
        // null — подходящих нет.
        public CombatUnit FindHuntTarget(CombatUnit seeker, Vector3 center, float radius)
        {
            if (seeker == null)
            {
                throw new ArgumentNullException(nameof(seeker));
            }

            return FindTarget(seeker, center, radius, withinReachOnly: false, out _);
        }

        // Сводит в бой тех, кто достаёт друг до друга. Свободный юнит вступает в бой с лучшим противником в радиусе
        // удара, а противник без цели отбивается в ответ — присоединиться можно к любому бою, и бьющих может быть
        // несколько. Дерущийся юнит не зациклен на одной цели: если его цель и так бьётся с товарищами, он
        // переключается на того, кого никто не атакует, — так каждый враг получает своего противника.
        private void EngageUnitsInReach()
        {
            for (int i = 0; i < _units.Count; i++)
            {
                CombatUnit unit = _units[i];
                // Кто сам выбирает цель на марше: мечник врага идёт к ратуше и лишь отвечает на удары,
                // а лучник врага — стрелок: он бьёт юнитов в радиусе сразу, не дожидаясь удара.
                // Нанятый союзник идёт к своей точке и дерётся после прихода.
                bool picksTargets = !unit.IsMarching || (unit.Team == UnitTeam.Enemy && unit.IsRanged);
                if (unit.IsDead || !picksTargets)
                {
                    continue;
                }

                CombatUnit best = FindTarget(unit, unit.Position, unit.AttackRadius, withinReachOnly: true, out int bestPriority);
                if (best == null)
                {
                    continue;
                }

                if (unit.FightTarget == null)
                {
                    unit.EnterFight(best);
                }
                else if (best != unit.FightTarget && bestPriority < TargetPriority(unit, unit.FightTarget))
                {
                    unit.Retarget(best);
                }
                else
                {
                    continue; // своя цель и тот, кто бьёт юнита, не меняются
                }

                // идущего к ратуше врага можно бить — и он отбивается, если достаёт: стоять под ударами
                // и идти дальше, пока его бьют, он не обязан. Отряд союзников на марше по-прежнему не
                // отбивается: он должен дойти до точки армии.
                bool responds = !best.IsMarching || best.Team == UnitTeam.Enemy;
                if (responds && best.FightTarget == null && best.CanReach(unit))
                {
                    best.EnterFight(unit); // идущий на станцию союзник отвечает только после прихода
                }
            }
        }

        // Лучший противник seeker в круге radius вокруг center — по приоритету (TargetPriority), при равном
        // приоритете ближайший к seeker. withinReachOnly — брать только тех, до кого seeker достаёт ударом
        // (для боя, но не для охоты); priority — приоритет найденной цели.
        private CombatUnit FindTarget(CombatUnit seeker, Vector3 center, float radius, bool withinReachOnly, out int priority)
        {
            CombatUnit best = null;
            priority = int.MaxValue;
            float bestSqrDistance = float.MaxValue;
            float sqrRadius = radius * radius;

            // юнит ещё идёт к своему врагу: чужой бой он подкрепит, когда своего не останется
            bool walkingToOwn = withinReachOnly && seeker.FightTarget == null && IsOwn(seeker, seeker.HuntTarget);

            for (int i = 0; i < _units.Count; i++)
            {
                CombatUnit candidate = _units[i];
                if (candidate.IsDead || candidate.Team == seeker.Team
                    || CombatUnit.SqrDistanceXZ(candidate.Position, center) > sqrRadius)
                {
                    continue;
                }

                int candidatePriority = TargetPriority(seeker, candidate);
                float sqrDistance = CombatUnit.SqrDistanceXZ(candidate.Position, seeker.Position);

                // цель должна быть выше по приоритету, либо при том же приоритете ближе
                if (candidatePriority > priority
                    || (candidatePriority == priority && sqrDistance >= bestSqrDistance))
                {
                    continue;
                }

                if (walkingToOwn && candidatePriority == PriorityClaimed)
                {
                    continue;
                }

                if (withinReachOnly && !seeker.CanReach(candidate))
                {
                    continue;
                }

                best = candidate;
                priority = candidatePriority;
                bestSqrDistance = sqrDistance;
            }

            return best;
        }

        // 0 — бьёт самого seeker; 1 — враг seeker, которого кроме него никто не трогает; 2 — свободен (его никто
        // не бьёт и не ведёт); 3 — занят товарищами seeker.
        private int TargetPriority(CombatUnit seeker, CombatUnit candidate)
        {
            if (candidate.FightTarget == seeker)
            {
                return PriorityAttacksMe;
            }

            if (IsClaimedByOthers(seeker, candidate))
            {
                return PriorityClaimed;
            }

            bool own = seeker.FightTarget == candidate || seeker.HuntTarget == candidate;
            return own ? PriorityOwn : PriorityFree;
        }

        // «Свой» враг: жив, и кроме seeker его никто не бьёт и не ведёт.
        private bool IsOwn(CombatUnit seeker, CombatUnit target)
        {
            return target != null && !target.IsDead && !IsClaimedByOthers(seeker, target);
        }

        // Врага unit бьёт или ведёт кто-то из противников — кроме seeker. Ведёт — значит идёт к нему:
        // цель охоты юнита, который уже дерётся, ничего не резервирует (после боя он выберет заново).
        public bool IsClaimedByOthers(CombatUnit seeker, CombatUnit unit)
        {
            for (int i = 0; i < _units.Count; i++)
            {
                CombatUnit other = _units[i];
                if (other != seeker && !other.IsDead && other.Team != unit.Team
                    && (other.FightTarget == unit || (other.FightTarget == null && other.HuntTarget == unit)))
                {
                    return true;
                }
            }

            return false;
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
