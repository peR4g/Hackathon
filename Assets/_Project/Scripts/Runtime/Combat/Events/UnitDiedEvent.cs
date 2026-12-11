using UnityEngine;
using Hackathon.Core;

namespace Hackathon.Combat
{
    // SO-канал события: боевая система сообщает о гибели юнита.
    // Спавнер, UI и другие системы подписываются на ассет канала, не зная о системе боя.
    [CreateAssetMenu(menuName = "Hackathon/Combat/Events/Unit Died", fileName = "UnitDiedEvent")]
    public sealed class UnitDiedEvent : GameEvent<CombatUnit>
    {
    }
}
