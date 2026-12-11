using System;
using System.Collections.Generic;
using Hackathon.Core;
using UnityEngine;

namespace Hackathon.Grid
{
    /// <summary>
    /// Pure C# grid service: concentric base zones, occupancy rules and world-cell math.
    /// Mutations are validated with explicit failures; the enemy spawn list is kept in sync incrementally.
    /// </summary>
    public sealed class GridSystem : IWalkabilityGrid, IDisposable
    {
        private readonly GridLayout _layout;
        private readonly GridCell[] _cells;
        private readonly int[] _cellToSpawnIndex;
        private readonly List<Vector2Int> _enemySpawnCells = new List<Vector2Int>();
        private bool _disposed;

        public GridSystem(GridConfig config)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            if (!config.TryValidate(out string error))
            {
                throw new ArgumentException($"Invalid {nameof(GridConfig)}: {error}", nameof(config));
            }

            _layout = GridLayout.FromConfig(config);
            _cells = new GridCell[config.Width * config.Height];
            _cellToSpawnIndex = new int[_cells.Length];
            for (int i = 0; i < _cellToSpawnIndex.Length; i++)
            {
                _cellToSpawnIndex[i] = -1;
            }

            MarkZones();
            RebuildEnemySpawnCells();
        }

        public event Action<Vector2Int> CellChanged;

        public int Width => _layout.Width;

        public int Height => _layout.Height;

        public float CellSize => _layout.CellSize;

        public float WorldWidth => _layout.WorldWidth;

        public float WorldHeight => _layout.WorldHeight;

        public Vector2Int CenterCell => _layout.CenterCell;

        public GridLayout Layout => _layout;

        public IReadOnlyList<Vector2Int> EnemySpawnCells => _enemySpawnCells;

        public bool IsInBounds(Vector2Int cell)
        {
            return cell.x >= 0 && cell.x < _layout.Width && cell.y >= 0 && cell.y < _layout.Height;
        }

        public Vector2Int WorldToCell(Vector3 worldPosition)
        {
            TryWorldToCell(worldPosition, out Vector2Int cell);
            return cell;
        }

        public bool TryWorldToCell(Vector3 worldPosition, out Vector2Int cell)
        {
            float cellSize = _layout.CellSize;
            int x = Mathf.FloorToInt(worldPosition.x / cellSize + 0.5f) + _layout.CenterCell.x;
            int y = Mathf.FloorToInt(worldPosition.z / cellSize + 0.5f) + _layout.CenterCell.y;
            cell = new Vector2Int(x, y);
            return IsInBounds(cell);
        }

        public Vector3 CellToWorldCenter(Vector2Int cell)
        {
            return new Vector3(
                (cell.x - _layout.CenterCell.x) * _layout.CellSize,
                0f,
                (cell.y - _layout.CenterCell.y) * _layout.CellSize);
        }

        public bool TryGetCell(Vector2Int cell, out GridCell value)
        {
            if (!IsInBounds(cell))
            {
                value = default;
                return false;
            }

            value = _cells[CellIndex(cell)];
            return true;
        }

        public bool CanBuildAt(Vector2Int cell)
        {
            return TryGetCell(cell, out GridCell value) && value.CanBuild;
        }

        public bool CanPlaceUnitAt(Vector2Int cell)
        {
            return TryGetCell(cell, out GridCell value) && value.CanPlaceUnit;
        }

        public bool CanSpawnEnemyAt(Vector2Int cell)
        {
            return TryGetCell(cell, out GridCell value) && value.CanSpawnEnemy;
        }

        public bool IsWalkable(Vector2Int cell)
        {
            return TryGetCell(cell, out GridCell value)
                && (value.Occupant == CellOccupantType.None || value.Occupant == CellOccupantType.Unit);
        }

        public bool TryOccupy(Vector2Int cell, CellOccupantType occupant)
        {
            ThrowIfDisposed();
            if (!IsInBounds(cell))
            {
                return Reject($"{nameof(TryOccupy)}: cell {cell} is out of bounds.");
            }

            if (occupant == CellOccupantType.None)
            {
                return Reject($"{nameof(TryOccupy)}: occupant type None is not placeable.");
            }

            if (occupant == CellOccupantType.TownHall)
            {
                return Reject($"{nameof(TryOccupy)}: the town hall occupant is reserved for the initial layout.");
            }

            int index = CellIndex(cell);
            GridCell current = _cells[index];
            if (current.IsOccupied)
            {
                return Reject($"{nameof(TryOccupy)}: cell {cell} already holds {current.Occupant}.");
            }

            bool flagsAllowed = occupant switch
            {
                CellOccupantType.Building => current.CanBuild,
                CellOccupantType.Unit => current.CanPlaceUnit,
                _ => true
            };

            if (!flagsAllowed)
            {
                return Reject($"{nameof(TryOccupy)}: {occupant} is not allowed at {cell} (flags {current.Flags}).");
            }

            GridCell updated = new GridCell(current.Flags, occupant);
            _cells[index] = updated;
            SyncSpawnCell(index, updated);
            CellChanged?.Invoke(cell);
            return true;
        }

        public bool TryRelease(Vector2Int cell)
        {
            ThrowIfDisposed();
            if (!IsInBounds(cell))
            {
                return Reject($"{nameof(TryRelease)}: cell {cell} is out of bounds.");
            }

            int index = CellIndex(cell);
            GridCell current = _cells[index];
            if (!current.IsOccupied)
            {
                return Reject($"{nameof(TryRelease)}: cell {cell} is empty.");
            }

            if (current.Occupant == CellOccupantType.TownHall || current.Occupant == CellOccupantType.Obstacle)
            {
                return Reject($"{nameof(TryRelease)}: {current.Occupant} at {cell} is indestructible through {nameof(TryRelease)}.");
            }

            GridCell updated = new GridCell(current.Flags, CellOccupantType.None);
            _cells[index] = updated;
            SyncSpawnCell(index, updated);
            CellChanged?.Invoke(cell);
            return true;
        }

        public bool TrySetFlags(Vector2Int cell, CellFlags flags)
        {
            ThrowIfDisposed();
            int index = GetEditIndex(cell, nameof(TrySetFlags));
            if (index < 0)
            {
                return false;
            }

            GridCell current = _cells[index];
            if (current.Flags == flags)
            {
                return false;
            }

            GridCell updated = new GridCell(flags, current.Occupant);
            _cells[index] = updated;
            SyncSpawnCell(index, updated);
            CellChanged?.Invoke(cell);
            return true;
        }

        public bool TryAddFlags(Vector2Int cell, CellFlags flags)
        {
            ThrowIfDisposed();
            int index = GetEditIndex(cell, nameof(TryAddFlags));
            if (index < 0)
            {
                return false;
            }

            GridCell current = _cells[index];
            CellFlags merged = current.Flags | flags;
            if (merged == current.Flags)
            {
                return false;
            }

            GridCell updated = new GridCell(merged, current.Occupant);
            _cells[index] = updated;
            SyncSpawnCell(index, updated);
            CellChanged?.Invoke(cell);
            return true;
        }

        public bool TryRemoveFlags(Vector2Int cell, CellFlags flags)
        {
            ThrowIfDisposed();
            int index = GetEditIndex(cell, nameof(TryRemoveFlags));
            if (index < 0)
            {
                return false;
            }

            GridCell current = _cells[index];
            CellFlags reduced = current.Flags & ~flags;
            if (reduced == current.Flags)
            {
                return false;
            }

            GridCell updated = new GridCell(reduced, current.Occupant);
            _cells[index] = updated;
            SyncSpawnCell(index, updated);
            CellChanged?.Invoke(cell);
            return true;
        }

        public bool TryPlaceObstacle(Vector2Int cell)
        {
            return TryOccupy(cell, CellOccupantType.Obstacle);
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            CellChanged = null;
        }

        private int GetEditIndex(Vector2Int cell, string methodName)
        {
            if (!IsInBounds(cell))
            {
                Reject($"{methodName}: cell {cell} is out of bounds.");
                return -1;
            }

            return CellIndex(cell);
        }

        private void MarkZones()
        {
            for (int y = 0; y < _layout.Height; y++)
            {
                for (int x = 0; x < _layout.Width; x++)
                {
                    Vector2Int cell = new Vector2Int(x, y);
                    GridCell value;
                    if (_layout.TownHallRect.Contains(cell))
                    {
                        value = new GridCell(CellFlags.None, CellOccupantType.TownHall);
                    }
                    else if (_layout.InnerZoneRect.Contains(cell))
                    {
                        value = new GridCell(CellFlags.Buildable | CellFlags.UnitPlaceable, CellOccupantType.None);
                    }
                    else if (_layout.InnerWallRect.Contains(cell))
                    {
                        value = new GridCell(CellFlags.None, CellOccupantType.InnerWall);
                    }
                    else if (_layout.UnitCorridorRect.Contains(cell))
                    {
                        value = new GridCell(CellFlags.UnitPlaceable, CellOccupantType.None);
                    }
                    else if (_layout.OuterWallRect.Contains(cell))
                    {
                        value = new GridCell(CellFlags.None, CellOccupantType.OuterWall);
                    }
                    else if (IsInSpawnBorder(x, y))
                    {
                        value = new GridCell(CellFlags.EnemySpawnable, CellOccupantType.None);
                    }
                    else
                    {
                        value = new GridCell(CellFlags.None, CellOccupantType.None);
                    }

                    _cells[CellIndex(cell)] = value;
                }
            }
        }

        private bool IsInSpawnBorder(int x, int y)
        {
            int border = _layout.EnemySpawnBorderWidth;
            return x < border || x >= _layout.Width - border || y < border || y >= _layout.Height - border;
        }

        private void RebuildEnemySpawnCells()
        {
            _enemySpawnCells.Clear();
            for (int i = 0; i < _cellToSpawnIndex.Length; i++)
            {
                _cellToSpawnIndex[i] = -1;
            }

            for (int y = 0; y < _layout.Height; y++)
            {
                for (int x = 0; x < _layout.Width; x++)
                {
                    int index = y * _layout.Width + x;
                    SyncSpawnCell(index, _cells[index]);
                }
            }
        }

        private void SyncSpawnCell(int index, GridCell updated)
        {
            if (updated.CanSpawnEnemy)
            {
                if (_cellToSpawnIndex[index] < 0)
                {
                    _cellToSpawnIndex[index] = _enemySpawnCells.Count;
                    _enemySpawnCells.Add(CellIndexToCell(index));
                }

                return;
            }

            int listIndex = _cellToSpawnIndex[index];
            if (listIndex < 0)
            {
                return;
            }

            _cellToSpawnIndex[index] = -1;
            int lastIndex = _enemySpawnCells.Count - 1;
            if (listIndex != lastIndex)
            {
                Vector2Int moved = _enemySpawnCells[lastIndex];
                _enemySpawnCells[listIndex] = moved;
                _cellToSpawnIndex[CellIndex(moved)] = listIndex;
            }

            _enemySpawnCells.RemoveAt(lastIndex);
        }

        private int CellIndex(Vector2Int cell)
        {
            return cell.y * _layout.Width + cell.x;
        }

        private Vector2Int CellIndexToCell(int index)
        {
            return new Vector2Int(index % _layout.Width, index / _layout.Width);
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(GridSystem));
            }
        }

        private static bool Reject(string message)
        {
            GameLog.Error(LogCategory.Grid, message);
            return false;
        }
    }
}
