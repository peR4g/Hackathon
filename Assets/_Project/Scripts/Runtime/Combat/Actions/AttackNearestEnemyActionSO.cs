using UnityEngine;

namespace Hackathon.Combat
{
    // Действие союзного юнита без поста: ищет врагов в радиусе обнаружения вокруг себя
    // и идёт атаковать — сначала того, кого никто не занял. Сам бой начинает CombatSystem,
    // как только юнит оказывается в радиусе удара. Врагов нет — юнит стоит на месте.
    [CreateAssetMenu(menuName = "Hackathon/Combat/Actions/Attack Nearest Enemy", fileName = "AttackNearestEnemyAction")]
    public sealed class AttackNearestEnemyActionSO : UnitActionSO
    {
        public override void Execute(CombatUnit unit, float deltaTime)
        {
            if (unit.HuntTarget == null || unit.HuntTarget.IsDead)
            {
                unit.InvalidatePath();
                unit.HuntTarget = unit.System.FindHuntTarget(unit, unit.Position, unit.DetectionRadius);
                if (unit.HuntTarget == null)
                {
                    return; // врагов в радиусе нет — юнит стоит на месте
                }
            }

            unit.PreferUnclaimedHuntTarget(unit.Position, unit.DetectionRadius);
            unit.PursueHuntTarget(deltaTime);
        }
    }
}
