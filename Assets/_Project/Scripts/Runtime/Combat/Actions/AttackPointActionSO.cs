using UnityEngine;

namespace Hackathon.Combat
{
    // Действие врага: идёт по кратчайшему маршруту к точке (мимо запретных зон)
    // и атакует её раз в AttackInterval секунд.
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
            if (!unit.PathRequested && !unit.RequestPath(point.Position)
                && !unit.RequestPathToAdjacent(point.Position))
            {
                return; // пути нет — юнит ждёт
            }

            unit.MoveAlongPath(deltaTime);

            // маршрут пройден — точка в зоне удара, бьём по таймеру
            if (unit.Path.Count == 0 && unit.TryAttack(deltaTime))
            {
                point.TakeDamage(unit.Damage);
            }
        }
    }
}
