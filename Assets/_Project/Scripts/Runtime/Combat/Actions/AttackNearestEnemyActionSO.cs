using UnityEngine;

namespace Hackathon.Combat
{
    // Действие союзного юнита: ищет ближайшего врага в радиусе и идёт его атаковать.
    // Сам бой начинается, когда юниты сближаются (это проверяет CombatSystem).
    [CreateAssetMenu(menuName = "Hackathon/Combat/Actions/Attack Nearest Enemy", fileName = "AttackNearestEnemyAction")]
    public sealed class AttackNearestEnemyActionSO : UnitActionSO
    {
        public override void Execute(CombatUnit unit, float deltaTime)
        {
            if (unit.HuntTarget == null || unit.HuntTarget.IsDead)
            {
                unit.InvalidatePath();
                unit.HuntTarget = unit.System.FindNearestEnemy(unit, unit.DetectionRadius);
                if (unit.HuntTarget == null)
                {
                    return; // врагов в радиусе нет — юнит стоит на месте
                }
            }

            // без точного последнего шага: союзники, не вступившие в бой, ждут у клетки врага, а не лезут на него
            if (!unit.PathRequested && !unit.RequestPath(unit.HuntTarget.Position, arriveExactly: false))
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
    }
}
