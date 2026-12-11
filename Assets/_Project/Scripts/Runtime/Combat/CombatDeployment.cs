using System;
using System.Collections.Generic;
using Hackathon.Core;
using Hackathon.Grid;
using UnityEngine;

namespace Hackathon.Combat
{
    // Расстановка боёвки на реальной сетке карты (GridSystem): запретные зоны и точки сбора союзников.
    // Чистый C#: CombatBootstrapper передаёт сюда маркёры сцены, а проверки и занятия клеток
    // живут здесь и покрыты тестами. Саму сетку создаёт GridBootstrapper.
    public sealed class CombatDeployment : IDisposable
    {
        // в клетках: прощает ошибку округления, когда граница маркёра лежит ровно на центре клетки
        private const float CellTolerance = 0.001f;

        private readonly GridSystem _grid;
        private readonly Dictionary<CombatUnit, Vector2Int> _stationCells = new Dictionary<CombatUnit, Vector2Int>();

        public CombatDeployment(GridSystem grid)
        {
            _grid = grid ?? throw new ArgumentNullException(nameof(grid));
        }

        // ---------- Запретные зоны ----------

        // Клетки запретной зоны: клетка попадает в зону, когда её центр лежит внутри прямоугольника
        // (center, size) в мире. Часть зоны за краем карты отбрасывается.
        // false — зона не накрыла ни одной клетки карты (в том числе когда center или size — NaN/Infinity).
        public static bool TryGetZoneCells(IWalkabilityGrid grid, Vector3 center, Vector3 size, out RectInt cells)
        {
            if (grid == null)
            {
                throw new ArgumentNullException(nameof(grid));
            }

            if (IsNonFinite(center) || IsNonFinite(size))
            {
                cells = default;
                return false;
            }

            Vector3 halfSize = new Vector3(Mathf.Abs(size.x), 0f, Mathf.Abs(size.z)) * 0.5f;
            Vector3 min = center - halfSize;
            Vector3 max = center + halfSize;

            // центр клетки (0,0) — начало отсчёта: центр клетки k = origin + k * cellSize
            Vector3 origin = grid.CellToWorldCenter(Vector2Int.zero);
            float cellSize = grid.CellSize;
            int minX = Mathf.Max(0, Mathf.CeilToInt((min.x - origin.x) / cellSize - CellTolerance));
            int minY = Mathf.Max(0, Mathf.CeilToInt((min.z - origin.z) / cellSize - CellTolerance));
            int maxX = Mathf.Min(grid.Width - 1, Mathf.FloorToInt((max.x - origin.x) / cellSize - CellTolerance));
            int maxY = Mathf.Min(grid.Height - 1, Mathf.FloorToInt((max.z - origin.z) / cellSize - CellTolerance));

            if (minX > maxX || minY > maxY)
            {
                cells = default;
                return false;
            }

            cells = new RectInt(minX, minY, maxX - minX + 1, maxY - minY + 1);
            return true;
        }

        // Ставит препятствия (CellOccupantType.Obstacle) на свободные клетки зоны.
        // Уже занятые клетки (стена, ратуша, постройка) пропускает — они и так непроходимы.
        // Возвращает число новых препятствий.
        public int PlaceObstacles(RectInt cells)
        {
            int placed = 0;
            for (int y = cells.yMin; y < cells.yMax; y++)
            {
                for (int x = cells.xMin; x < cells.xMax; x++)
                {
                    Vector2Int cell = new Vector2Int(x, y);
                    if (_grid.TryGetCell(cell, out GridCell value) && !value.IsOccupied && _grid.TryPlaceObstacle(cell))
                    {
                        placed++;
                    }
                }
            }

            return placed;
        }

        // ---------- Точки на сетке ----------

        // Позиция юнита в точке мира: центр её клетки по XZ, высота точки сохраняется (юнит стоит на полу).
        // false — точка за пределами карты.
        public bool TryGetCellPosition(Vector3 worldPosition, out Vector2Int cell, out Vector3 position)
        {
            if (!_grid.TryWorldToCell(worldPosition, out cell))
            {
                position = default;
                return false;
            }

            Vector3 center = _grid.CellToWorldCenter(cell);
            position = new Vector3(center.x, worldPosition.y, center.z);
            return true;
        }

        // Клетка пригодна для появления юнита: по ней можно пройти (нет стены, ратуши, постройки, препятствия).
        public bool IsWalkable(Vector2Int cell)
        {
            return _grid.IsWalkable(cell);
        }

        // ---------- Точки сбора (станции) союзников ----------

        // Станцию можно поставить только там, где сетка разрешает юнитов (внутренняя зона и коридор).
        public bool CanPlaceStation(Vector2Int cell)
        {
            return _grid.CanPlaceUnitAt(cell);
        }

        // Занимает клетку станции за юнитом (CellOccupantType.Unit) на всё время его жизни:
        // строить на ней нельзя, проходить через неё можно.
        // false — клетка не подходит, уже занята или у юнита уже есть станция.
        public bool TryReserveStation(CombatUnit unit, Vector2Int cell)
        {
            if (unit == null)
            {
                throw new ArgumentNullException(nameof(unit));
            }

            if (_stationCells.ContainsKey(unit) || !CanPlaceStation(cell) || !_grid.TryOccupy(cell, CellOccupantType.Unit))
            {
                return false;
            }

            _stationCells.Add(unit, cell);
            return true;
        }

        // Освобождает клетку станции юнита (после его смерти). Станции не было — ничего не делает.
        public void ReleaseStation(CombatUnit unit)
        {
            if (unit != null && _stationCells.TryGetValue(unit, out Vector2Int cell))
            {
                _stationCells.Remove(unit);
                _grid.TryRelease(cell);
            }
        }

        // Освобождает все занятые станции.
        public void Dispose()
        {
            foreach (Vector2Int cell in _stationCells.Values)
            {
                _grid.TryRelease(cell);
            }

            _stationCells.Clear();
        }

        private static bool IsNonFinite(Vector3 value)
        {
            return float.IsNaN(value.x) || float.IsInfinity(value.x)
                || float.IsNaN(value.y) || float.IsInfinity(value.y)
                || float.IsNaN(value.z) || float.IsInfinity(value.z);
        }
    }
}
