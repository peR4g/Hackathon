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

            // враг всегда идёт прямо в точку; если она стоит на запретных клетках (здание) —
            // к свободной клетке рядом с ней, ближайшей к нему по маршруту
            if (!unit.PathRequested && !unit.RequestPath(point.Position) && !unit.RequestPathToAdjacent(point.Position))
            {
                return; // пути нет — юнит ждёт
            }

            // маршрут построен: целые ворота на нём ломаем, прежде чем идти дальше
            Gate gate = unit.GateTarget;
            if (gate != null)
            {
                BreakGate(unit, gate, deltaTime);
                return;
            }

            unit.MoveAlongPath(deltaTime);

            // маршрут пройден — точка в зоне удара, бьём по таймеру
            if (unit.Path.Count == 0 && unit.TryAttack(deltaTime))
            {
                point.TakeDamage(unit.Damage);
            }
        }

        // Ворота на маршруте врага. В радиусе удара — стоим и бьём по таймеру, вне радиуса — подходим.
        // Разрушенные ворота больше не мешают: маршрут строится заново, с учётом их новой цены.
        private static void BreakGate(CombatUnit unit, Gate gate, float deltaTime)
        {
            if (gate.IsBreached)
            {
                unit.InvalidatePath();
                return;
            }

            if (gate.DistanceTo(unit.Position) <= unit.AttackRadius)
            {
                if (unit.TryAttack(deltaTime))
                {
                    gate.TakeDamage(unit.Damage);
                }

                return;
            }

            unit.MoveAlongPath(deltaTime);
        }
    }
}
