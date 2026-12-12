using System;
using Hackathon.Buildings;
using Hackathon.Core;
using UnityEngine;

namespace Hackathon.Combat
{
    // Главная цель врагов. В сцене это ратуша: прочность и разрушение у неё свои (BuildingBase),
    // а точка показывает её боёвке — позицию, клетки и IDamageable. Конструктор с собственным запасом
    // прочности — «голая» точка (тесты).
    public sealed class PointTarget : IDamageable, IDisposable
    {
        private readonly BuildingBase _building; // null — точка со своим запасом прочности
        private float _health;

        public Vector3 Position { get; }
        public CellFootprint Footprint { get; }
        public float MaxHealth { get; }
        public float Health => _building != null ? _building.CurrentHp : _health;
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
            _health = maxHealth;
            Footprint = CellFootprint.FromBounds(
                position - new Vector3(0.5f, 0f, 0.5f),
                position + new Vector3(0.5f, 0f, 0.5f));
        }

        // Точка поверх постройки (ратуши): урон и разрушение уходят в здание.
        public PointTarget(BuildingBase building, IWalkabilityGrid grid)
        {
            if (building == null)
            {
                throw new ArgumentNullException(nameof(building));
            }

            if (grid == null)
            {
                throw new ArgumentNullException(nameof(grid));
            }

            _building = building;
            Position = grid.CellToWorldCenter(building.OriginCell);
            MaxHealth = building.MaxHp;
            Footprint = CellFootprint.FromCells(grid, building.OriginCell, building.Config.Footprint);
            building.Destroyed += HandleBuildingDestroyed;
        }

        public void Dispose()
        {
            if (_building != null)
            {
                _building.Destroyed -= HandleBuildingDestroyed;
            }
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
            if (_building != null)
            {
                return _building.TakeDamage(amount);
            }

            if (IsDestroyed || !DamageAmount.IsValid(amount))
            {
                return false;
            }

            _health = Mathf.Max(0f, _health - amount);
            if (IsDestroyed)
            {
                Destroyed?.Invoke();
            }

            return true;
        }

        private void HandleBuildingDestroyed(BuildingBase building)
        {
            Destroyed?.Invoke();
        }
    }
}
