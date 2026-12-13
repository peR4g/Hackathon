using Hackathon.Core;
using UnityEngine;

namespace Hackathon.Combat
{
    // Действие врага: идёт по кратчайшему маршруту к точке и атакует её раз в AttackInterval секунд.
    // Главная цель врага — точка; целые ворота на маршруте он сначала ломает.
    [CreateAssetMenu(menuName = "Hackathon/Combat/Actions/Attack Point", fileName = "AttackPointAction")]
    public sealed class AttackPointActionSO : UnitActionSO
    {
        public override void Execute(CombatUnit unit, float deltaTime)
        {
            PointTarget point = unit.PointTarget;
            if (point == null || point.IsDestroyed)
            {
                return;
            }

            // лучник не подходит вплотную: бьёт издалека, как только постройка в радиусе выстрела и видна
            if (unit.IsRanged && unit.CanReach(point.Footprint))
            {
                unit.StopMarch(); // дошёл на дистанцию выстрела — дальше стоит и стреляет
                if (unit.TryAttack(deltaTime))
                {
                    point.TakeDamage(unit.Damage);
                    unit.ReportShot(point.Footprint.NearestPointTo(unit.Position)); // ближайшая к стрелку точка постройки
                }

                return;
            }

            // враг всегда идёт прямо в точку; если она стоит на запретных клетках (здание) —
            // к свободной клетке рядом с ней, ближайшей к нему по маршруту
            if (!unit.PathRequested && !unit.RequestPath(point.Position) && !unit.RequestPathToAdjacent(point.Position))
            {
                return; // пути нет — юнит ждёт
            }

            // маршрут построен: целые ворота на нём ломаем, прежде чем идти дальше
            IGate gate = unit.GateTarget;
            if (gate != null)
            {
                BreakGate(unit, gate, deltaTime);
                return;
            }

            unit.MoveAlongPath(deltaTime);

            // маршрут пройден — точка в зоне удара, бьём по таймеру
            if (unit.Path.Count == 0 && unit.TryAttack(deltaTime))
            {
                unit.StopMarch(); // дошёл вплотную — марш окончен, дальше стоит и бьёт
                point.TakeDamage(unit.Damage);
            }
        }

        // Ворота на маршруте врага. В радиусе удара — стоим и бьём по таймеру, вне радиуса — подходим.
        // Разрушенные ворота больше не мешают: маршрут строится заново, с учётом их новой цены.
        // Лучнику нужна ещё и прямая до ворот: сквозь стены он не бьёт.
        private static void BreakGate(CombatUnit unit, IGate gate, float deltaTime)
        {
            if (gate.IsBreached)
            {
                unit.InvalidatePath();
                return;
            }

            bool inReach = unit.IsRanged
                ? unit.CanReach(gate)
                : gate.DistanceTo(unit.Position) <= unit.AttackRadius;
            if (inReach)
            {
                if (unit.TryAttack(deltaTime))
                {
                    gate.TakeDamage(unit.Damage);
                    unit.ReportShot(gate.Center);
                }

                return;
            }

            unit.MoveAlongPath(deltaTime);
        }
    }
}
