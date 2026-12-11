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
        public RectInt Cells { get; }

        // габариты ворот на полу (XZ): от Min до Max
        public Vector3 Min { get; }
        public Vector3 Max { get; }
        public Vector3 Center { get; }

        public float MaxHealth { get; }
        public float Health { get; private set; }
        public bool IsBreached => Health <= 0f;

        // Ворота разрушены (здоровье дошло до нуля). Срабатывает один раз — в тот удар, который их добил.
        public event Action<Gate> Breached;

        public Gate(IWalkabilityGrid grid, RectInt cells, float maxHealth)
        {
            if (grid == null)
            {
                throw new ArgumentNullException(nameof(grid));
            }

            if (cells.width <= 0 || cells.height <= 0)
            {
                throw new ArgumentException("Gate cells rectangle is empty.", nameof(cells));
            }

            Vector2Int lastCell = new Vector2Int(cells.xMax - 1, cells.yMax - 1);
            if (!grid.IsInBounds(new Vector2Int(cells.xMin, cells.yMin)) || !grid.IsInBounds(lastCell))
            {
                throw new ArgumentException($"Gate cells {cells} lie outside the grid.", nameof(cells));
            }

            if (!DamageAmount.IsValid(maxHealth))
            {
                throw new ArgumentOutOfRangeException(nameof(maxHealth));
            }

            Cells = cells;
            MaxHealth = maxHealth;
            Health = maxHealth;

            Vector3 first = grid.CellToWorldCenter(new Vector2Int(cells.xMin, cells.yMin));
            Vector3 last = grid.CellToWorldCenter(lastCell);
            float halfCell = grid.CellSize * 0.5f;
            Min = new Vector3(first.x - halfCell, 0f, first.z - halfCell);
            Max = new Vector3(last.x + halfCell, 0f, last.z + halfCell);
            Center = (Min + Max) * 0.5f;
        }

        public bool Contains(Vector2Int cell)
        {
            return Cells.Contains(cell);
        }

        // Расстояние от точки мира до ближайшей точки ворот по XZ (0 — точка внутри ворот).
        // От него считается радиус удара юнита: широкие ворота можно бить вдоль всей их длины.
        public float DistanceTo(Vector3 position)
        {
            float toX = Mathf.Max(Min.x - position.x, 0f, position.x - Max.x);
            float toZ = Mathf.Max(Min.z - position.z, 0f, position.z - Max.z);
            return Mathf.Sqrt(toX * toX + toZ * toZ);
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
