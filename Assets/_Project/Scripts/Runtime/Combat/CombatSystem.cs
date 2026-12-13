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

        // во сколько раз перекрытие считается уже касанием, а не поводом толкать
        private const float SeparationTolerance = 0.02f;

        // зазор личного пространства сверх суммы радиусов: тела касаются, но не сливаются в комок
        public const float SeparationPad = 0.08f;

        private readonly List<CombatUnit> _units = new List<CombatUnit>();
        private readonly List<Vector3> _separating = new List<Vector3>(); // накопленный сдвиг расталкивания по индексу юнита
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
                _units[i].MovedThisTick = false; // «шёл в этом кадре» — только про этот тик
                _units[i].Tick(deltaTime); // 2. поведение и бои
            }

            SeparateUnits(); // 3. юниты расходятся, если встали друг в друга
            RemoveDead(); // 4. погибшие покидают бой, событие сообщает о смерти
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

        // Стоит ли на точке живое тело, кроме спрашивающего. Поиск пути тел не видит, поэтому
        // приход на точку, занятую соседом, считается по касанию (CombatUnit.IsAtStation):
        // иначе юнит шагал бы в соседа, расталкивание отыгрывало бы шаг назад — и так каждый кадр.
        // Расстояние в 3D: станция на стене выше пола, и сосед, стоящий на стене, лежит от точки
        // на стене вплотную, а не в полутора метрах, как вышло бы по одной горизонтали.
        public bool IsBodyOn(Vector3 point, CombatUnit except)
        {
            for (int i = 0; i < _units.Count; i++)
            {
                CombatUnit other = _units[i];
                if (other == except || other.IsDead)
                {
                    continue;
                }

                if ((other.Position - point).sqrMagnitude <= other.Radius * other.Radius)
                {
                    return true;
                }
            }

            return false;
        }

        // Стоит ли на точке (в пределах reach плюс свой радиус) живое тело, кроме самого спрашивающего.
        // Поиск пути юнитов не видит, поэтому маршрут может вести прямо в занятую клетку; такой шаг
        // юнит пропускает, а расталкивание проводит его сбоку (CombatUnit.MoveAlongPath).
        public bool IsBodyNear(Vector3 point, float reach, CombatUnit except)
        {
            for (int i = 0; i < _units.Count; i++)
            {
                CombatUnit other = _units[i];
                if (other == except || other.IsDead)
                {
                    continue;
                }

                float limit = reach + other.Radius;
                if (CombatUnit.SqrDistanceXZ(other.Position, point) <= limit * limit)
                {
                    return true;
                }
            }

            return false;
        }

        // Расталкивание: юниты не входят друг в друга. Идущий уступает дорогу — его отодвигают вбок,
        // а не назад: чистый отпор по прямой останавливал бы его перед стоящим, и он так и не обходил бы.
        // Стоящие держат место; если встали оба-двое, расходятся поровну. Сетку не спрашиваем:
        // маршрут и так перестраивается, а выталкивание из клетки в стену вернуло бы стену.
        //
        // Сдвиги сначала копятся в буфере и применяются одним разом: попарные сдвиги подряд гасили
        // друг друга в куче, и стоявшая куча так и не расходилась. Буфер переиспользуется — в тике
        // не должно быть аллокаций.
        private void SeparateUnits()
        {
            for (int i = 0; i < _units.Count; i++)
            {
                _separating.Add(Vector3.zero);
            }

            for (int i = 0; i < _units.Count; i++)
            {
                CombatUnit a = _units[i];
                if (a.IsDead)
                {
                    continue;
                }

                for (int j = i + 1; j < _units.Count; j++)
                {
                    CombatUnit b = _units[j];
                    if (b.IsDead)
                    {
                        continue;
                    }

                    float minDistance = a.Radius + b.Radius + SeparationPad;
                    Vector3 delta = new Vector3(b.Position.x - a.Position.x, 0f, b.Position.z - a.Position.z);
                    float sqrDistance = delta.x * delta.x + delta.z * delta.z;
                    if (sqrDistance >= minDistance * minDistance)
                    {
                        continue; // тела не перекрываются
                    }

                    // подушка уже держит тела на расстоянии, поэтому остаточное перекрытие в пару
                    // сантиметров не переиздаёт толчок каждый кадр — пара не дрожит
                    float distance = Mathf.Sqrt(sqrDistance);
                    float overlap = minDistance - distance;
                    if (overlap < SeparationTolerance)
                    {
                        continue;
                    }
                    Vector3 apart;
                    if (distance > minDistance * 0.35f)
                    {
                        apart = delta / distance;
                    }
                    else
                    {
                        // тела почти в одной точке: направление «друг от друга» считается случайным, и оба
                        // уезжали бы в одну сторону. Берём стабильную ось — поперёк курса (стоящий — по X),
                        // и разворачиваем её так, чтобы она вела от a к b.
                        Vector3 heading = a.Heading;
                        apart = heading == Vector3.zero ? Vector3.right : new Vector3(-heading.z, 0f, heading.x);
                        if (Vector3.Dot(apart, delta) < 0f)
                        {
                            apart = -apart;
                        }
                    }

                    // кто уступает: идущий, а если оба стоят (или оба идут) — делим поровну
                    bool aMoves = a.MovedThisTick || !b.MovedThisTick;
                    bool bMoves = b.MovedThisTick || !a.MovedThisTick;
                    float aShare = aMoves && bMoves ? 0.5f : aMoves ? 1f : 0f;
                    float bShare = 1f - aShare;

                    // apart ведёт от a к b, поэтому «прочь от соседа» у a — это -apart, у b — +apart.
                    // Сторону обхода фиксируем по индексам пары: по геометрии она переворачивалась,
                    // стоило телам поменяться местами, и пара начинала качаться из стороны в сторону.
                    bool flip = (i + j) % 2 == 1;
                    _separating[i] += SlipDirection(a, -apart, flip) * (overlap * aShare);
                    _separating[j] += SlipDirection(b, apart, flip) * (overlap * bShare);
                }
            }

            for (int i = 0; i < _units.Count; i++)
            {
                _units[i].PushBy(_separating[i]);
            }

            _separating.Clear();
        }

        // Куда отодвигать юнита: apart уже ведёт прочь от соседа. Стоящему — прямо, он просто уступает.
        // Идущему — вбок: продольная часть отпора отыгрывала бы его собственный шаг, и юнит топтался бы,
        // упёршись в соседа. Сторону задаёт flip от индексов пары, а не геометрия: геометрия
        // переворачивается, когда тела меняются местами, и пара качается из стороны в сторону.
        private static Vector3 SlipDirection(CombatUnit unit, Vector3 apart, bool flip)
        {
            Vector3 heading = unit.Heading;
            if (heading == Vector3.zero)
            {
                return apart; // стоит — уступает прямо
            }

            Vector3 side = new Vector3(-heading.z, 0f, heading.x); // перпендикуляр к курсу
            if (flip)
            {
                side = -side;
            }

            // уводим в ту сторону, где соседа ещё нет
            return Vector3.Dot(side, apart) < 0f ? -side : side;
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
