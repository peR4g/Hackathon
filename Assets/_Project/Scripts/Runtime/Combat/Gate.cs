using System;
using Hackathon.Core;
using UnityEngine;

namespace Hackathon.Combat
{
    // Ворота — проход в стене. Союзники проходят через них всегда, врагам они мешают,
    // пока не разрушены (здоровье дошло до нуля). Чистый C#: клетки ворот занимает
    // и освобождает CombatDeployment, маршрут через них строит PathfindingGrid.
    public sealed class Gate : IDamageable
    {
        public RectInt Cells => Footprint.Cells;

        // габариты ворот на полу (XZ): от Min до Max
        public CellFootprint Footprint { get; }
        public Vector3 Min => Footprint.Min;
        public Vector3 Max => Footprint.Max;
        public Vector3 Center => Footprint.Center;

        public float MaxHealth { get; }
        public float Health { get; private set; }
        public bool IsBreached => Health <= 0f;

        // Ворота разрушены (здоровье дошло до нуля). Срабатывает один раз — в тот удар, который их добил.
        public event Action<Gate> Breached;

        public Gate(IWalkabilityGrid grid, RectInt cells, float maxHealth)
        {
            if (!DamageAmount.IsValid(maxHealth))
            {
                throw new ArgumentOutOfRangeException(nameof(maxHealth));
            }

            Footprint = CellFootprint.FromCells(grid, cells);
            MaxHealth = maxHealth;
            Health = maxHealth;
        }

        public bool Contains(Vector2Int cell)
        {
            return Footprint.Contains(cell);
        }

        // Расстояние от точки мира до ближайшей точки ворот по XZ (0 — точка внутри ворот).
        // От него считается радиус удара юнита: широкие ворота можно бить вдоль всей их длины.
        public float DistanceTo(Vector3 position)
        {
            return Footprint.DistanceTo(position);
        }

        // Общий контракт урона (Hackathon.Core.IDamageable): по нему любой атакующий бьёт по чему угодно.
        float IDamageable.CurrentHp => Health;
        float IDamageable.MaxHp => MaxHealth;
        bool IDamageable.IsAlive => !IsBreached;

        // Возвращает true, когда урон прошёл. Невалидный урон (0, отрицательный, NaN, бесконечность)
        // не бросает исключение и не меняет здоровье.
        public bool TakeDamage(float amount)
        {
            if (IsBreached || !DamageAmount.IsValid(amount))
            {
                return false;
            }

            Health = Mathf.Max(0f, Health - amount);
            if (IsBreached)
            {
                Breached?.Invoke(this);
            }

            return true;
        }
    }
}
