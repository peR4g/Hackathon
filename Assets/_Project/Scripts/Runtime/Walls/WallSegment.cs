using System;
using Hackathon.Core;
using UnityEngine;

namespace Hackathon.Walls
{
    /// <summary>Pure C# state of one wall cell.</summary>
    public class WallSegment : IDamageable, IDisposable
    {
        private readonly int _maxHp;
        private bool _disposed;
        private bool _breachedRaised;

        public WallSegment(Vector2Int cell, WallLayer layer, WallConfig config)
            : this(cell, layer, config, MaxHpOf(config))
        {
        }

        protected WallSegment(Vector2Int cell, WallLayer layer, WallConfig config, int maxHp)
        {
            if (maxHp <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxHp), maxHp, "A wall piece needs positive HP.");
            }

            Cell = cell;
            Layer = layer;
            Config = config ?? throw new ArgumentNullException(nameof(config));
            _maxHp = maxHp;
            CurrentHp = maxHp;
        }

        public Vector2Int Cell { get; }

        public WallLayer Layer { get; }

        public WallConfig Config { get; }

        public float CurrentHp { get; private set; }

        public float MaxHp => _maxHp;

        public virtual bool IsGate => false;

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
            CurrentHp = _maxHp;
            _breachedRaised = false;
        }

        // The null guard must run before config.MaxHp is read: chaining straight to
        // `this(..., config.MaxHp)` would turn it into a NullReferenceException.
        private static int MaxHpOf(WallConfig config)
        {
            return (config ?? throw new ArgumentNullException(nameof(config))).MaxHp;
        }
    }
}
