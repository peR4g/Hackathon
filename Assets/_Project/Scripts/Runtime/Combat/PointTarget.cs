using System;
using UnityEngine;

namespace Hackathon.Combat
{
    // Точка, которую атакуют враги (база, здание). У неё есть запас прочности.
    public sealed class PointTarget
    {
        public Vector3 Position { get; }
        public float MaxHealth { get; }
        public float Health { get; private set; }
        public bool IsDestroyed => Health <= 0f;

        public PointTarget(Vector3 position, float maxHealth)
        {
            if (maxHealth <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(maxHealth));
            }

            Position = position;
            MaxHealth = maxHealth;
            Health = maxHealth;
        }

        public void TakeDamage(float amount)
        {
            if (amount <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(amount));
            }

            if (IsDestroyed)
            {
                return;
            }

            Health = Mathf.Max(0f, Health - amount);
        }
    }
}
