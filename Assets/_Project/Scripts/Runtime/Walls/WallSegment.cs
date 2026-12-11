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

        public int CurrentHp { get; private set; }

        public int MaxHp => Config.MaxHp;

        public bool IsAlive => CurrentHp > 0;

        public bool IsBreached => !IsAlive;

        public event Action<WallSegment> Breached;

        public bool TakeDamage(int amount)
        {
            if (amount <= 0 || !IsAlive)
            {
                return false;
            }

            int nextHp = CurrentHp - amount;
            CurrentHp = nextHp < 0 ? 0 : nextHp;
            if (CurrentHp == 0 && !_breachedRaised)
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
