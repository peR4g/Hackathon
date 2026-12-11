using System;
using UnityEngine;
using Hackathon.Core;

namespace Hackathon.Combat
{
    // Точка, которую атакуют враги (база, здание). У неё есть запас прочности.
    public sealed class PointTarget : IDamageable
    {
        public Vector3 Position { get; }
        public float MaxHealth { get; }
        public float Health { get; private set; }
        public bool IsDestroyed => Health <= 0f;

        // Точка разрушена (здоровье дошло до нуля). Срабатывает один раз — в тот удар, который её добил.
        public event Action Destroyed;

        public PointTarget(Vector3 position, float maxHealth)
        {
            if (!DamageAmount.IsValid(maxHealth))
            {
                throw new ArgumentOutOfRangeException(nameof(maxHealth));
            }

            Position = position;
            MaxHealth = maxHealth;
            Health = maxHealth;
        }

        // Общий контракт урона (Hackathon.Core.IDamageable): по нему любой атакующий бьёт по чему угодно.
        // Реализован явно, чтобы не переименовывать Health/MaxHealth/IsDestroyed.
        // Как подключать новые классы — Docs/CONTRACTS_GUIDE.md.
        float IDamageable.CurrentHp => Health;
        float IDamageable.MaxHp => MaxHealth;
        bool IDamageable.IsAlive => !IsDestroyed;

        // Возвращает true, когда урон прошёл. Невалидный урон (0, отрицательный, NaN, бесконечность)
        // не бросает исключение и не меняет здоровье: NaN прошёл бы через сравнение «<= 0» и отравил бы Health.
        public bool TakeDamage(float amount)
        {
            if (IsDestroyed || !DamageAmount.IsValid(amount))
            {
                return false;
            }

            Health = Mathf.Max(0f, Health - amount);
            if (IsDestroyed)
            {
                Destroyed?.Invoke();
            }

            return true;
        }
    }
}
