using System;
using Hackathon.Core;
using UnityEngine;

namespace Hackathon.Walls
{
    /// <summary>Pure C# state of one wall cell.</summary>
    public sealed class WallSegment : IDamageable, IDisposable
    {
        private bool _disposed;
        private bool _breachedRaised;

        public WallSegment(Vector2Int cell, WallLayer layer, WallConfig config)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            Cell = cell;
            Layer = layer;
            Config = config;
            CurrentHp = config.MaxHp;
        }

        public Vector2Int Cell { get; }

        public WallLayer Layer { get; }

        public WallConfig Config { get; }

        public float CurrentHp { get; private set; }

        public float MaxHp => Config.MaxHp;

        public bool IsAlive => CurrentHp > 0f;

        public bool IsBreached => !IsAlive;

        public event Action<WallSegment> Breached;

        public bool TakeDamage(float amount)
        {
            if (!DamageAmount.IsValid(amount) || !IsAlive)
            {
                return false;
            }

            float nextHp = CurrentHp - amount;
            CurrentHp = nextHp < 0f ? 0f : nextHp;
            if (!IsAlive && !_breachedRaised)
            {
                _breachedRaised = true;
                Breached?.Invoke(this);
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
            Breached = null;
        }

        internal void RestoreToFull()
        {
            CurrentHp = Config.MaxHp;
            _breachedRaised = false;
        }
    }
}
