using UnityEngine;

namespace Hackathon.Combat
{
    // Действие охраны: юнит держит круг вокруг своей станции — зону охраны радиуса DetectionRadius.
    // Врага, вошедшего в зону, атакует; когда врагов в зоне нет — возвращается на станцию точно в точку.
    // Точка-станция своя у каждого юнита (unit.StationPoint), поэтому действие остаётся stateless.
    [CreateAssetMenu(menuName = "Hackathon/Combat/Actions/Guard Station", fileName = "GuardStationAction")]
    public sealed class GuardStationActionSO : UnitActionSO
    {
        // на станцию возвращаемся точно в точку: пока юнит не встал на неё, он идёт
        private const float StationArrivalTolerance = 0.01f;

        public override void Execute(CombatUnit unit, float deltaTime)
        {
            if (unit.MarchToStation(deltaTime))
            {
                return; // нанят в казарме: сначала идёт к точке армии, дерётся — когда дойдёт
            }

            // цель погибла или вышла из зоны охраны — отпускаем её и маршрут к ней
            if (unit.HuntTarget != null && (unit.HuntTarget.IsDead || !InGuardZone(unit, unit.HuntTarget)))
            {
                unit.InvalidatePath();
                unit.HuntTarget = null;
            }

            // цели нет — ищем врага в зоне охраны. Зона считается от станции, а не от того места,
            // где юнит стоит: охранник не увязается за врагами за пределами своего поста
            if (unit.HuntTarget == null)
            {
                unit.HuntTarget = unit.System.FindHuntTarget(unit, unit.StationPoint, unit.DetectionRadius);
                if (unit.HuntTarget != null)
                {
                    unit.InvalidatePath(); // новая цель — прежний маршрут к станции больше не нужен
                }
            }

            if (unit.HuntTarget != null)
            {
                unit.PreferUnclaimedHuntTarget(unit.StationPoint, unit.DetectionRadius);
                unit.PursueHuntTarget(deltaTime);
                return;
            }

            ReturnToStation(unit, deltaTime);
        }

        private static bool InGuardZone(CombatUnit unit, CombatUnit target)
        {
            float radius = unit.DetectionRadius;
            return CombatUnit.SqrDistanceXZ(target.Position, unit.StationPoint) <= radius * radius;
        }

        // Врагов в зоне нет — возвращаемся на свою станцию точно в точку.
        private static void ReturnToStation(CombatUnit unit, float deltaTime)
        {
            // допуск мал: бой мог закончиться рядом со станцией, но юнит всё равно доходит до неё
            if (unit.Path.Count == 0 && !unit.PathRequested
                && Vector3.Distance(unit.Position, unit.StationPoint) > StationArrivalTolerance
                && !unit.RequestPath(unit.StationPoint))
            {
                return; // пути нет — юнит ждёт
            }

            unit.MoveAlongPath(deltaTime);
        }
    }
}
