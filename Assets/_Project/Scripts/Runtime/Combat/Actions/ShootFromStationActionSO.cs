using UnityEngine;

namespace Hackathon.Combat
{
    // Действие союзного лучника: нанят в казарме — дойти до точки армии (на стену), дальше стоять на месте.
    // Сам он целей не ищет и ни за кем не идёт: врагов в радиусе выстрела, с которыми есть обзор,
    // с ним сводит CombatSystem, и бой идёт без движения.
    [CreateAssetMenu(menuName = "Hackathon/Combat/Actions/Shoot From Station", fileName = "ShootFromStationAction")]
    public sealed class ShootFromStationActionSO : UnitActionSO
    {
        public override void Execute(CombatUnit unit, float deltaTime)
        {
            unit.MarchToStation(deltaTime);
        }
    }
}
