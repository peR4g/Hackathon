using UnityEngine;

namespace Hackathon.Combat
{
    // Действие охраны точки: юнит при спавне идёт на свою станцию, атакует врагов,
    // появившихся в радиусе обнаружения, а когда врагов рядом нет — возвращается на станцию.
    // Точка-станция своя у каждого юнита (unit.StationPoint), поэтому действие остаётся stateless.
    [CreateAssetMenu(menuName = "Hackathon/Combat/Actions/Guard Station", fileName = "GuardStationAction")]
    public sealed class GuardStationActionSO : UnitActionSO
    {
        public override void Execute(CombatUnit unit, float deltaTime)
        {
            // прежняя цель погибла — сбрасываем её и маршрут к ней
            if (unit.HuntTarget != null && unit.HuntTarget.IsDead)
            {
                unit.InvalidatePath();
                unit.HuntTarget = null;
            }

            // цели нет — ищем нового врага в радиусе обнаружения
            if (unit.HuntTarget == null)
            {
                unit.HuntTarget = unit.System.FindNearestEnemy(unit, unit.DetectionRadius);
                if (unit.HuntTarget != null)
                {
                    unit.InvalidatePath(); // новая цель — прежний маршрут к станции больше не нужен
                }
            }

            if (unit.HuntTarget != null)
            {
                Pursue(unit, deltaTime);
                return;
            }

            ReturnToStation(unit, deltaTime);
        }

        // Преследование выбранного врага (как в AttackNearestEnemyActionSO).
        private static void Pursue(CombatUnit unit, float deltaTime)
        {
            if (!unit.PathRequested && !unit.RequestPath(unit.HuntTarget.Position))
            {
                return; // пути нет — юнит ждёт
            }

            unit.MoveAlongPath(deltaTime);

            // враг ушёл с прежнего места — пересчитываем маршрут на следующем тике
            if (unit.Path.Count == 0
                && Vector3.Distance(unit.Position, unit.HuntTarget.Position) > unit.ContactDistance)
            {
                unit.InvalidatePath();
            }
        }

        // Врагов в радиусе нет — возвращаемся на свою точку-станцию.
        private static void ReturnToStation(CombatUnit unit, float deltaTime)
        {
            if (unit.Path.Count == 0 && !unit.PathRequested
                && Vector3.Distance(unit.Position, unit.StationPoint) > unit.ContactDistance)
            {
                if (!unit.RequestPath(unit.StationPoint))
                {
                    return; // пути нет — юнит ждёт
                }
            }

            unit.MoveAlongPath(deltaTime);
        }
    }
}
