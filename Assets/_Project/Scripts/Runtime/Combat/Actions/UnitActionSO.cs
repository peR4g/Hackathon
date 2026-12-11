using UnityEngine;

namespace Hackathon.Combat
{
    // Действие юнита — ScriptableObject (ассет, как и событие): что делает юнит, пока не занят боем.
    // Действие не хранит состояние конкретного юнита (ассет общий для всех), всё состояние живёт в CombatUnit.
    public abstract class UnitActionSO : ScriptableObject
    {
        public abstract void Execute(CombatUnit unit, float deltaTime);
    }
}
