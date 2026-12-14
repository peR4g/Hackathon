using System;
using UnityEngine;

namespace Hackathon.Grid
{
    /// <summary>Holds hover/selection state for the grid and answers whether a cell can receive a building or unit.</summary>
    public sealed class GridSelectionService : IDisposable
    {
        private readonly GridSystem _grid;
        private Vector2Int? _hoveredCell;
        private Vector2Int? _selectedCell;
        private Func<Vector2Int, bool> _placementRule;
        private bool _disposed;

        public GridSelectionService(GridSystem grid)
        {
            _grid = grid ?? throw new ArgumentNullException(nameof(grid));
        }

        public Vector2Int? HoveredCell => _hoveredCell;

        public Vector2Int? SelectedCell => _selectedCell;

        public event Action<Vector2Int?> HoveredCellChanged;

        public event Action<Vector2Int?> SelectedCellChanged;

        // Правило постановки сменилось или пропало — подсветке нужно перекраситься (см. SetPlacementRule).
        public event Action AvailabilityChanged;

        // Своё правило подсветки на время постановки (например, лучник встаёт только на стену):
        // null — обычное «можно строить или ставить юнита». Правило решает только цвет клетки,
        // приём клетки остаётся за владельцем (RecruitFlow).
        public void SetPlacementRule(Func<Vector2Int, bool> rule)
        {
            ThrowIfDisposed();

            if (_placementRule == rule)
            {
                return;
            }

            _placementRule = rule;
            AvailabilityChanged?.Invoke();
        }

        public bool IsCellAvailable(Vector2Int cell)
        {
            if (_placementRule != null)
            {
                return _placementRule(cell);
            }

            return _grid.CanBuildAt(cell) || _grid.CanPlaceUnitAt(cell);
        }

        public bool SetHover(Vector2Int? cell)
        {
            ThrowIfDisposed();

            Vector2Int? normalized = cell.HasValue && _grid.IsInBounds(cell.Value) ? cell : null;
            if (_hoveredCell == normalized)
            {
                return false;
            }

            _hoveredCell = normalized;
            HoveredCellChanged?.Invoke(normalized);
            return true;
        }

        public bool SelectHovered()
        {
            ThrowIfDisposed();

            if (_selectedCell == _hoveredCell)
            {
                return false;
            }

            _selectedCell = _hoveredCell;
            SelectedCellChanged?.Invoke(_selectedCell);
            return true;
        }

        public bool ClearSelection()
        {
            ThrowIfDisposed();

            if (!_selectedCell.HasValue)
            {
                return false;
            }

            _selectedCell = null;
            SelectedCellChanged?.Invoke(null);
            return true;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            HoveredCellChanged = null;
            SelectedCellChanged = null;
            AvailabilityChanged = null;
            _placementRule = null;
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(GridSelectionService));
            }
        }
    }
}
