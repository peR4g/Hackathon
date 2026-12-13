using System;
using System.Collections.Generic;
using Hackathon.Core;
using UnityEngine;

namespace Hackathon.Buildings
{
    /// <summary>Pure C# runtime state of a placed building.</summary>
    public abstract class BuildingBase : IDamageable, IDisposable
    {
        private readonly Vector2Int[] _occupiedCells;
        private bool _disposed;

        protected BuildingBase(BuildingConfigBase config, Vector2Int originCell)
        {
            Config = config ?? throw new ArgumentNullException(nameof(config));
            OriginCell = originCell;
            CurrentHp = config.MaxHp;
            _occupiedCells = BuildOccupiedCells(originCell, config.Footprint);
        }

        public BuildingConfigBase Config { get; }

        public Vector2Int OriginCell { get; }

        public IReadOnlyList<Vector2Int> OccupiedCells => _occupiedCells;

        public float CurrentHp { get; private set; }

        public float MaxHp => Config.MaxHp;

        public bool IsAlive => CurrentHp > 0f;

        public float AdjacencyBonusMultiplier { get; internal set; } = 1f;

        public int HousingCapacity => Mathf.Max(0, Mathf.FloorToInt(Config.HousingCapacity * AdjacencyBonusMultiplier));

        public virtual bool CanDemolish => true;

        public event Action<BuildingBase> Destroyed;

        public bool TakeDamage(float amount)
        {
            if (!DamageAmount.IsValid(amount) || !IsAlive)
            {
                return false;
            }

            float nextHp = CurrentHp - amount;
            CurrentHp = nextHp < 0f ? 0f : nextHp;
            if (!IsAlive)
            {
                Destroyed?.Invoke(this);
            }

            return true;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            Destroyed = null;
        }

        private static Vector2Int[] BuildOccupiedCells(Vector2Int originCell, Vector2Int footprint)
        {
            int halfX = footprint.x / 2;
            int halfY = footprint.y / 2;
            var cells = new Vector2Int[footprint.x * footprint.y];
            int index = 0;
            for (int y = -halfY; y <= halfY; y++)
            {
                for (int x = -halfX; x <= halfX; x++)
                {
                    cells[index] = new Vector2Int(originCell.x + x, originCell.y + y);
                    index++;
                }
            }

            return cells;
        }
    }
}
