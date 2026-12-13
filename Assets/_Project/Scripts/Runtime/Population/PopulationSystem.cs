using System;
using System.Collections.Generic;
using Hackathon.Buildings;
using Hackathon.Core;
using Hackathon.Economy;
using UnityEngine;

namespace Hackathon.Population
{
    /// <summary>
    /// Pure C# resident service: current population, housing capacity from buildings, feedable capacity from the
    /// food stock and the per-cycle food upkeep.
    /// </summary>
    public sealed class PopulationSystem : IDisposable
    {
        private BuildingSystem _buildings;
        private EconomySystem _economy;
        private readonly PopulationConfig _config;
        private readonly GameEvent _populationChangedEvent;

        private int _current;
        private int _housingCapacity;
        private int _feedableCapacity;
        private bool _disposed;

        public PopulationSystem(
            BuildingSystem buildings,
            EconomySystem economy,
            PopulationConfig config,
            GameEvent populationChangedEvent = null)
        {
            _buildings = buildings;
            _economy = economy;
            _config = config;
            _populationChangedEvent = populationChangedEvent;

            if (_buildings == null)
            {
                throw new ArgumentNullException(nameof(buildings));
            }

            if (_economy == null)
            {
                throw new ArgumentNullException(nameof(economy));
            }

            if (_config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            if (!_config.TryValidate(out string error))
            {
                throw new ArgumentException(error, nameof(config));
            }

            _buildings.BuildingPlaced += OnBuildingChanged;
            _buildings.BuildingRemoved += OnBuildingRemoved;
            _buildings.BuildingBonusChanged += OnBuildingChanged;
            _economy.Changed += OnEconomyChanged;

            _housingCapacity = ComputeHousingCapacity();
            _feedableCapacity = ComputeFeedableCapacity();
        }

        public event Action Changed;

        public int Current => _current;

        public int HousingCapacity => _housingCapacity;

        public int FeedableCapacity => _feedableCapacity;

        public int Cap => Mathf.Min(_housingCapacity, _feedableCapacity);

        public int Available => Mathf.Max(0, Cap - _current);

        public bool CountSceneArmies => _config.CountSceneArmies;

        public bool CanAdd(int count)
        {
            return count > 0 && _current + count <= Cap;
        }

        public bool TryAdd(int count)
        {
            ThrowIfDisposed();

            if (!CanAdd(count))
            {
                return false;
            }

            _current += count;
            ApplyUpkeep();
            RaiseChanged();
            return true;
        }

        public void ForceAdd(int count)
        {
            ThrowIfDisposed();

            if (count <= 0)
            {
                GameLog.Error(
                    LogCategory.Gameplay,
                    $"{nameof(PopulationSystem)}.{nameof(ForceAdd)}: count must be positive (got {count}).");
                return;
            }

            _current += count;
            ApplyUpkeep();
            RaiseChanged();
        }

        public void Remove(int count)
        {
            ThrowIfDisposed();

            if (count <= 0)
            {
                GameLog.Error(
                    LogCategory.Gameplay,
                    $"{nameof(PopulationSystem)}.{nameof(Remove)}: count must be positive (got {count}).");
                return;
            }

            int next = Mathf.Max(0, _current - count);
            if (next == _current)
            {
                return;
            }

            _current = next;
            ApplyUpkeep();
            RaiseChanged();
        }

        public void RecalculateHousingCapacity()
        {
            int next = ComputeHousingCapacity();
            if (next == _housingCapacity)
            {
                return;
            }

            _housingCapacity = next;
            RaiseChanged();
        }

        public void RecalculateFeedableCapacity()
        {
            int next = ComputeFeedableCapacity();
            if (next == _feedableCapacity)
            {
                return;
            }

            _feedableCapacity = next;
            RaiseChanged();
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _buildings.BuildingPlaced -= OnBuildingChanged;
            _buildings.BuildingRemoved -= OnBuildingRemoved;
            _buildings.BuildingBonusChanged -= OnBuildingChanged;
            _economy.Changed -= OnEconomyChanged;

            _economy.SetUpkeep(ResourceType.Food, 0);

            _buildings = null;
            _economy = null;

            Changed = null;
            _disposed = true;
        }

        private void OnBuildingChanged(BuildingBase building)
        {
            RecalculateHousingCapacity();
        }

        private void OnBuildingRemoved(BuildingRemovedInfo info)
        {
            RecalculateHousingCapacity();
        }

        private void OnEconomyChanged()
        {
            RecalculateFeedableCapacity();
        }

        private int ComputeHousingCapacity()
        {
            int total = 0;
            IReadOnlyList<BuildingBase> buildings = _buildings.Buildings;
            for (int i = 0; i < buildings.Count; i++)
            {
                total += buildings[i].HousingCapacity;
            }

            return total;
        }

        private int ComputeFeedableCapacity()
        {
            return Mathf.Max(
                0,
                Mathf.FloorToInt(_economy.GetAmount(ResourceType.Food) / (float)_config.FoodPerResidentPerCycle));
        }

        private void ApplyUpkeep()
        {
            _economy.SetUpkeep(ResourceType.Food, _current * _config.FoodPerResidentPerCycle);
        }

        private void RaiseChanged()
        {
            Changed?.Invoke();
            _populationChangedEvent?.Raise();
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(PopulationSystem));
            }
        }
    }
}
