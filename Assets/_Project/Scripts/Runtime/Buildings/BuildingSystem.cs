using System;
using System.Collections.Generic;
using Hackathon.Core;
using Hackathon.Grid;
using UnityEngine;

namespace Hackathon.Buildings
{
    /// <summary>
    /// Pure C# building service: placement, demolition, destruction and grid occupancy ownership.
    /// Expected gameplay rejections return false without error logs; invalid configs and broken
    /// cost-handler contracts log once through GameLog.Error.
    /// </summary>
    public sealed class BuildingSystem : IDisposable
    {
        private readonly GridSystem _grid;
        private readonly IResourceCostHandler _costHandler;
        private readonly BuildingEvent _buildingPlacedEvent;
        private readonly BuildingRemovedEvent _buildingRemovedEvent;
        private readonly Dictionary<Vector2Int, BuildingBase> _buildings = new Dictionary<Vector2Int, BuildingBase>();
        private bool _disposed;

        public BuildingSystem(
            GridSystem grid,
            IResourceCostHandler costHandler,
            BuildingEvent buildingPlacedEvent = null,
            BuildingRemovedEvent buildingRemovedEvent = null)
        {
            _grid = grid ?? throw new ArgumentNullException(nameof(grid));
            _costHandler = costHandler ?? throw new ArgumentNullException(nameof(costHandler));
            _buildingPlacedEvent = buildingPlacedEvent;
            _buildingRemovedEvent = buildingRemovedEvent;
        }

        public event Action<BuildingBase> BuildingPlaced;

        public event Action<BuildingRemovedInfo> BuildingRemoved;

        public IReadOnlyCollection<BuildingBase> Buildings => _buildings.Values;

        public bool TryPlace(BuildingConfigBase config, Vector2Int cell, out BuildingBase building)
        {
            ThrowIfDisposed();
            building = null;

            if (config == null)
            {
                return Reject($"{nameof(TryPlace)}: building config is null.");
            }

            if (!config.TryValidate(out string validationError))
            {
                return Reject($"{nameof(TryPlace)}: invalid building config '{config.name}': {validationError}");
            }

            if (config.Footprint != Vector2Int.one)
            {
                return Reject($"{nameof(TryPlace)}: config '{config.name}' has footprint {config.Footprint}; multi-cell buildings are initialization-only.");
            }

            if (!_grid.CanBuildAt(cell))
            {
                return false;
            }

            if (!_costHandler.CanAfford(config.BuildCost))
            {
                return false;
            }

            if (!_grid.TryOccupy(cell, CellOccupantType.Building))
            {
                return false;
            }

            if (!_costHandler.TrySpend(config.BuildCost))
            {
                bool rolledBack = _grid.TryRelease(cell);
                return Reject(
                    rolledBack
                        ? $"{nameof(TryPlace)}: cost handler returned false from {nameof(IResourceCostHandler.TrySpend)} after {nameof(IResourceCostHandler.CanAfford)} was true; grid occupancy rolled back."
                        : $"{nameof(TryPlace)}: cost handler returned false from {nameof(IResourceCostHandler.TrySpend)} and grid rollback failed.");
            }

            BuildingBase created = config.CreateBuilding(cell);
            if (created == null)
            {
                bool rolledBack = _grid.TryRelease(cell);
                return Reject(
                    rolledBack
                        ? $"{nameof(TryPlace)}: config '{config.name}' returned a null building; grid occupancy rolled back."
                        : $"{nameof(TryPlace)}: config '{config.name}' returned a null building and grid rollback failed.");
            }

            created.Destroyed += OnBuildingDestroyed;
            _buildings.Add(cell, created);
            BuildingPlaced?.Invoke(created);
            _buildingPlacedEvent?.Raise(created);
            GameLog.Info(LogCategory.Gameplay, $"{nameof(BuildingSystem)}: placed '{created.Config.Id}' at {cell}.");
            building = created;
            return true;
        }

        public bool TryDemolish(Vector2Int cell)
        {
            ThrowIfDisposed();

            if (!_buildings.TryGetValue(cell, out BuildingBase building))
            {
                return false;
            }

            if (!building.CanDemolish)
            {
                return false;
            }

            if (!_costHandler.CanAfford(building.Config.DemolishCost))
            {
                return false;
            }

            if (!_grid.TryRelease(cell))
            {
                return false;
            }

            if (!_costHandler.TrySpend(building.Config.DemolishCost))
            {
                bool rolledBack = _grid.TryOccupy(cell, CellOccupantType.Building);
                return Reject(
                    rolledBack
                        ? $"{nameof(TryDemolish)}: cost handler returned false from {nameof(IResourceCostHandler.TrySpend)} after {nameof(IResourceCostHandler.CanAfford)} was true; grid occupancy rolled back."
                        : $"{nameof(TryDemolish)}: cost handler returned false from {nameof(IResourceCostHandler.TrySpend)} and grid rollback failed.");
            }

            RemoveFromLookup(building);
            building.Destroyed -= OnBuildingDestroyed;
            building.Dispose();
            RaiseRemoved(new BuildingRemovedInfo(building, building.OriginCell, BuildingRemovalReason.Demolished));
            GameLog.Info(LogCategory.Gameplay, $"{nameof(BuildingSystem)}: demolished '{building.Config.Id}' at {building.OriginCell}.");
            return true;
        }

        public bool TryGetBuilding(Vector2Int cell, out BuildingBase building)
        {
            return _buildings.TryGetValue(cell, out building);
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;

            foreach (BuildingBase building in _buildings.Values)
            {
                building.Destroyed -= OnBuildingDestroyed;
                building.Dispose();
            }

            _buildings.Clear();
            BuildingPlaced = null;
            BuildingRemoved = null;
        }

        private void OnBuildingDestroyed(BuildingBase building)
        {
            RemoveFromLookup(building);

            foreach (Vector2Int cell in building.OccupiedCells)
            {
                if (_grid.TryGetCell(cell, out GridCell value) && value.Occupant == CellOccupantType.TownHall)
                {
                    continue;
                }

                _grid.TryRelease(cell);
            }

            building.Destroyed -= OnBuildingDestroyed;
            building.Dispose();
            RaiseRemoved(new BuildingRemovedInfo(building, building.OriginCell, BuildingRemovalReason.Destroyed));
            GameLog.Info(LogCategory.Gameplay, $"{nameof(BuildingSystem)}: '{building.Config.Id}' at {building.OriginCell} was destroyed.");
        }

        private void RemoveFromLookup(BuildingBase building)
        {
            foreach (Vector2Int cell in building.OccupiedCells)
            {
                if (_buildings.TryGetValue(cell, out BuildingBase stored) && ReferenceEquals(stored, building))
                {
                    _buildings.Remove(cell);
                }
            }
        }

        private void RaiseRemoved(BuildingRemovedInfo info)
        {
            BuildingRemoved?.Invoke(info);
            _buildingRemovedEvent?.Raise(info);
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(BuildingSystem));
            }
        }

        private static bool Reject(string message)
        {
            GameLog.Error(LogCategory.Gameplay, message);
            return false;
        }
    }
}
