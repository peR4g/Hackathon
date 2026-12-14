using System;
using System.Collections.Generic;
using System.Globalization;
using Hackathon.Core;
using Hackathon.Grid;
using UnityEngine;

namespace Hackathon.Buildings
{
    /// <summary>
    /// Pure C# building service: town hall auto-spawn, placement, demolition, destruction, grid occupancy
    /// ownership and the reactive adjacency bonus. Expected gameplay rejections return false without error logs;
    /// invalid configs and broken cost-handler contracts log once through GameLog.Error.
    /// </summary>
    public sealed class BuildingSystem : IDisposable
    {
        private readonly GridSystem _grid;
        private readonly IResourceCostHandler _costHandler;
        private readonly BuildingEvent _buildingPlacedEvent;
        private readonly BuildingRemovedEvent _buildingRemovedEvent;
        private readonly GameEvent _townHallDestroyedEvent;
        private readonly BuildingEvent _buildingBonusChangedEvent;

        /// <summary>Cell -> building. A multi-cell building is stored under every cell it occupies.</summary>
        private readonly Dictionary<Vector2Int, BuildingBase> _buildings = new Dictionary<Vector2Int, BuildingBase>();

        /// <summary>Every placed building exactly once, in placement order.</summary>
        private readonly List<BuildingBase> _buildingList = new List<BuildingBase>();

        // Reused by every adjacency pass and notification: no steady-state allocations.
        private readonly Dictionary<BuildingConfigBase, float> _bonusPercentBySource =
            new Dictionary<BuildingConfigBase, float>();

        private readonly List<BonusChange> _pendingBonusChanged = new List<BonusChange>();

        private BuildingBase _townHall;
        private bool _disposed;

        public BuildingSystem(
            GridSystem grid,
            IResourceCostHandler costHandler,
            BuildingEvent buildingPlacedEvent = null,
            BuildingRemovedEvent buildingRemovedEvent = null,
            TownHallBuildingConfig townHallConfig = null,
            GameEvent townHallDestroyedEvent = null,
            BuildingEvent buildingBonusChangedEvent = null)
        {
            _grid = grid ?? throw new ArgumentNullException(nameof(grid));
            _costHandler = costHandler ?? throw new ArgumentNullException(nameof(costHandler));
            _buildingPlacedEvent = buildingPlacedEvent;
            _buildingRemovedEvent = buildingRemovedEvent;
            _townHallDestroyedEvent = townHallDestroyedEvent;
            _buildingBonusChangedEvent = buildingBonusChangedEvent;

            if (townHallConfig != null)
            {
                _townHall = SpawnTownHall(townHallConfig);
            }
        }

        public event Action<BuildingBase> BuildingPlaced;

        public event Action<BuildingRemovedInfo> BuildingRemoved;

        /// <summary>Raised for a placed building whose adjacency multiplier changed; never for a building that was just placed.</summary>
        public event Action<BuildingBase> BuildingBonusChanged;

        public IReadOnlyList<BuildingBase> Buildings => _buildingList;

        public bool TryPlace(BuildingConfigBase config, Vector2Int cell, out BuildingBase building)
        {
            return TryPlaceInternal(config, cell, chargeCost: true, out building);
        }

        /// <summary>Places a scene-initialization building for free; validation, occupancy and events match <see cref="TryPlace"/>.</summary>
        public bool TryPlacePreplaced(BuildingConfigBase config, Vector2Int cell, out BuildingBase building)
        {
            return TryPlaceInternal(config, cell, chargeCost: false, out building);
        }

        private bool TryPlaceInternal(BuildingConfigBase config, Vector2Int cell, bool chargeCost, out BuildingBase building)
        {
            ThrowIfDisposed();
            building = null;
            string operation = chargeCost ? nameof(TryPlace) : nameof(TryPlacePreplaced);

            if (config == null)
            {
                return Reject($"{operation}: building config is null.");
            }

            if (!config.TryValidate(out string validationError))
            {
                return Reject($"{operation}: invalid building config '{config.name}': {validationError}");
            }

            if (config.Footprint != Vector2Int.one)
            {
                return Reject($"{operation}: config '{config.name}' has footprint {config.Footprint}; multi-cell buildings are initialization-only.");
            }

            if (!_grid.CanBuildAt(cell))
            {
                return false;
            }

            if (chargeCost && !_costHandler.CanAfford(config.BuildCost))
            {
                return false;
            }

            if (!_grid.TryOccupy(cell, CellOccupantType.Building))
            {
                return false;
            }

            if (chargeCost && !_costHandler.TrySpend(config.BuildCost))
            {
                bool rolledBack = _grid.TryRelease(cell);
                return Reject(
                    rolledBack
                        ? $"{operation}: cost handler returned false from {nameof(IResourceCostHandler.TrySpend)} after {nameof(IResourceCostHandler.CanAfford)} was true; grid occupancy rolled back."
                        : $"{operation}: cost handler returned false from {nameof(IResourceCostHandler.TrySpend)} and grid rollback failed.");
            }

            BuildingBase created = config.CreateBuilding(cell);
            if (created == null)
            {
                bool rolledBack = _grid.TryRelease(cell);
                return Reject(
                    rolledBack
                        ? $"{operation}: config '{config.name}' returned a null building; grid occupancy rolled back."
                        : $"{operation}: config '{config.name}' returned a null building and grid rollback failed.");
            }

            Register(created);
            RecalculateAdjacency(created);
            BuildingPlaced?.Invoke(created);
            _buildingPlacedEvent?.Raise(created);
            GameLog.Info(
                LogCategory.Gameplay,
                created.AdjacencyBonusMultiplier > 1f
                    ? $"{nameof(BuildingSystem)}: placed '{created.Config.Id}' at {cell} (multiplier {Format(created.AdjacencyBonusMultiplier)})."
                    : $"{nameof(BuildingSystem)}: placed '{created.Config.Id}' at {cell}.");
            RaisePendingBonusChanged();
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

            Unregister(building);
            building.Dispose();
            RecalculateAdjacency(null);
            RaiseRemoved(new BuildingRemovedInfo(building, building.OriginCell, BuildingRemovalReason.Demolished));
            GameLog.Info(LogCategory.Gameplay, $"{nameof(BuildingSystem)}: demolished '{building.Config.Id}' at {building.OriginCell}.");
            RaisePendingBonusChanged();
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

            foreach (BuildingBase building in _buildingList)
            {
                building.Destroyed -= OnBuildingDestroyed;
                building.Dispose();
            }

            _buildings.Clear();
            _buildingList.Clear();
            _pendingBonusChanged.Clear();
            _townHall = null;
            BuildingPlaced = null;
            BuildingRemoved = null;
            BuildingBonusChanged = null;
        }

        private BuildingBase SpawnTownHall(TownHallBuildingConfig townHallConfig)
        {
            if (!townHallConfig.TryValidate(out string validationError))
            {
                throw new ArgumentException($"Invalid town hall config: {validationError}", nameof(townHallConfig));
            }

            // The footprint is data; the grid layout is the source of truth for the reserved town hall cells.
            RectInt rect = _grid.Layout.TownHallRect;
            if (townHallConfig.Footprint != new Vector2Int(rect.width, rect.height))
            {
                throw new ArgumentException(
                    $"Town hall footprint {townHallConfig.Footprint} must equal the grid town hall size {rect.width}x{rect.height}.",
                    nameof(townHallConfig));
            }

            Vector2Int center = new Vector2Int(rect.xMin + rect.width / 2, rect.yMin + rect.height / 2);
            BuildingBase created = townHallConfig.CreateBuilding(center);
            if (created == null)
            {
                throw new ArgumentException("Town hall config returned a null building.", nameof(townHallConfig));
            }

            IReadOnlyList<Vector2Int> cells = created.OccupiedCells;
            for (int i = 0; i < cells.Count; i++)
            {
                if (!_grid.TryGetCell(cells[i], out GridCell value) || value.Occupant != CellOccupantType.TownHall)
                {
                    throw new InvalidOperationException(
                        $"Cannot spawn the town hall: cell {cells[i]} does not hold the initial {nameof(CellOccupantType.TownHall)} occupant.");
                }
            }

            // The cells are already reserved by the grid, so there is no occupy, no cost and no placement event.
            Register(created);
            return created;
        }

        private void OnBuildingDestroyed(BuildingBase building)
        {
            bool isTownHall = ReferenceEquals(building, _townHall);
            if (isTownHall)
            {
                _townHall = null;
            }

            Unregister(building);

            IReadOnlyList<Vector2Int> cells = building.OccupiedCells;
            for (int i = 0; i < cells.Count; i++)
            {
                // Town hall cells keep their occupant: the reserved area stays closed after the town hall falls.
                if (_grid.TryGetCell(cells[i], out GridCell value) && value.Occupant == CellOccupantType.TownHall)
                {
                    continue;
                }

                _grid.TryRelease(cells[i]);
            }

            building.Dispose();
            RecalculateAdjacency(null);
            RaiseRemoved(new BuildingRemovedInfo(building, building.OriginCell, BuildingRemovalReason.Destroyed));
            GameLog.Info(LogCategory.Gameplay, $"{nameof(BuildingSystem)}: '{building.Config.Id}' at {building.OriginCell} was destroyed.");
            RaisePendingBonusChanged();

            if (isTownHall)
            {
                _townHallDestroyedEvent?.Raise();
            }
        }

        private void Register(BuildingBase building)
        {
            building.Destroyed += OnBuildingDestroyed;

            IReadOnlyList<Vector2Int> cells = building.OccupiedCells;
            for (int i = 0; i < cells.Count; i++)
            {
                _buildings.Add(cells[i], building);
            }

            _buildingList.Add(building);
        }

        private void Unregister(BuildingBase building)
        {
            building.Destroyed -= OnBuildingDestroyed;

            IReadOnlyList<Vector2Int> cells = building.OccupiedCells;
            for (int i = 0; i < cells.Count; i++)
            {
                if (_buildings.TryGetValue(cells[i], out BuildingBase stored) && ReferenceEquals(stored, building))
                {
                    _buildings.Remove(cells[i]);
                }
            }

            _buildingList.Remove(building);
        }

        /// <summary>
        /// Recomputes every multiplier from the buildings that exist right now. One booster config asset counts
        /// once per target however many of its buildings are in range; different configs sum.
        /// </summary>
        /// <param name="silentBuilding">Building whose new multiplier is delivered through another event instead.</param>
        private void RecalculateAdjacency(BuildingBase silentBuilding)
        {
            for (int targetIndex = 0; targetIndex < _buildingList.Count; targetIndex++)
            {
                BuildingBase target = _buildingList[targetIndex];
                _bonusPercentBySource.Clear();
                for (int boosterIndex = 0; boosterIndex < _buildingList.Count; boosterIndex++)
                {
                    BuildingBase candidate = _buildingList[boosterIndex];
                    if (candidate is IAdjacencyBooster booster
                        && IsInRange(target, candidate, booster.Radius)
                        && booster.CanBoost(target.Config))
                    {
                        _bonusPercentBySource[booster.SourceConfig] = booster.BonusPercent;
                    }
                }

                float multiplier = 1f;
                foreach (float bonusPercent in _bonusPercentBySource.Values)
                {
                    multiplier += bonusPercent / 100f;
                }

                ApplyMultiplier(target, multiplier, silentBuilding);
            }
        }

        /// <summary>Chebyshev distance from any occupied cell of the target to any occupied cell of the booster.</summary>
        private static bool IsInRange(BuildingBase target, BuildingBase booster, int radius)
        {
            IReadOnlyList<Vector2Int> targetCells = target.OccupiedCells;
            IReadOnlyList<Vector2Int> boosterCells = booster.OccupiedCells;
            for (int targetIndex = 0; targetIndex < targetCells.Count; targetIndex++)
            {
                for (int boosterIndex = 0; boosterIndex < boosterCells.Count; boosterIndex++)
                {
                    Vector2Int delta = targetCells[targetIndex] - boosterCells[boosterIndex];
                    if (Math.Max(Math.Abs(delta.x), Math.Abs(delta.y)) <= radius)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private void ApplyMultiplier(BuildingBase target, float multiplier, BuildingBase silentBuilding)
        {
            if (Mathf.Approximately(target.AdjacencyBonusMultiplier, multiplier))
            {
                return;
            }

            if (!ReferenceEquals(target, silentBuilding))
            {
                _pendingBonusChanged.Add(new BonusChange(target, target.AdjacencyBonusMultiplier));
            }

            target.AdjacencyBonusMultiplier = multiplier;
        }

        /// <summary>
        /// Delivers the pending bonus notifications one by one, removing each before it is raised, so a handler
        /// that places or demolishes buildings can neither repeat a notification nor drop a pending one.
        /// </summary>
        private void RaisePendingBonusChanged()
        {
            while (_pendingBonusChanged.Count > 0)
            {
                BonusChange change = _pendingBonusChanged[0];
                _pendingBonusChanged.RemoveAt(0);
                GameLog.Info(
                    LogCategory.Gameplay,
                    $"{nameof(BuildingSystem)}: {nameof(BuildingBonusChanged)} '{change.Building.Config.Id}' at {change.Building.OriginCell}: multiplier {Format(change.PreviousMultiplier)} -> {Format(change.Building.AdjacencyBonusMultiplier)}.");
                BuildingBonusChanged?.Invoke(change.Building);
                _buildingBonusChangedEvent?.Raise(change.Building);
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

        private static string Format(float value)
        {
            return value.ToString("0.##", CultureInfo.InvariantCulture);
        }

        private static bool Reject(string message)
        {
            GameLog.Error(LogCategory.Gameplay, message);
            return false;
        }

        private readonly struct BonusChange
        {
            public BonusChange(BuildingBase building, float previousMultiplier)
            {
                Building = building;
                PreviousMultiplier = previousMultiplier;
            }

            public BuildingBase Building { get; }

            public float PreviousMultiplier { get; }
        }
    }
}
