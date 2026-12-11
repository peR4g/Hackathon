using System;
using System.Collections.Generic;
using Hackathon.Core;
using Hackathon.Grid;
using UnityEngine;

namespace Hackathon.Combat
{
    // Расстановка боёвки на реальной сетке карты (GridSystem): запретные зоны и точки сбора армий.
    // Чистый C#: CombatBootstrapper передаёт сюда маркёры сцены, а проверки и занятия клеток
    // живут здесь и покрыты тестами. Саму сетку создаёт GridBootstrapper.
    public sealed class CombatDeployment : IDisposable
    {
        // в клетках: прощает ошибку округления, когда граница маркёра лежит ровно на центре клетки
        private const float CellTolerance = 0.001f;

        private readonly GridSystem _grid;
        private readonly List<Gate> _gates = new List<Gate>();
        private readonly Dictionary<CombatUnit, int> _unitStations = new Dictionary<CombatUnit, int>();
        private readonly Dictionary<int, Vector2Int> _stationCells = new Dictionary<int, Vector2Int>();
        private readonly Dictionary<Vector2Int, int> _unitsPerCell = new Dictionary<Vector2Int, int>();

        public CombatDeployment(GridSystem grid)
        {
            _grid = grid ?? throw new ArgumentNullException(nameof(grid));
        }

        // Ворота, поставленные на карту, в порядке постановки.
        public IReadOnlyList<Gate> Gates => _gates;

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

        // ---------- Ворота ----------

        // Ставит ворота на свободные клетки. Клетки занимаются как часть стены (CellOccupantType.InnerWall):
        // это единственный освобождаемый блокирующий тип сетки, поэтому разрушенные ворота сами
        // открывают проход. Строить и ставить станции на воротах нельзя, для поиска пути их учитывает
        // PathfindingGrid (RegisterGate). false — хотя бы одна клетка занята или за краем карты;
        // в этом случае не занимается ничего.
        public bool TryPlaceGate(RectInt cells, float maxHealth, out Gate gate)
        {
            if (!AreCellsFree(cells))
            {
                gate = null;
                return false;
            }

            Gate placed = new Gate(_grid, cells, maxHealth);
            RectInt gateCells = placed.Cells;
            for (int y = gateCells.yMin; y < gateCells.yMax; y++)
            {
                for (int x = gateCells.xMin; x < gateCells.xMax; x++)
                {
                    _grid.TryOccupy(new Vector2Int(x, y), CellOccupantType.InnerWall);
                }
            }

            placed.Breached += ReleaseGate;
            _gates.Add(placed);
            gate = placed;
            return true;
        }

        // Все клетки прямоугольника в границах карты и свободны.
        private bool AreCellsFree(RectInt cells)
        {
            for (int y = cells.yMin; y < cells.yMax; y++)
            {
                for (int x = cells.xMin; x < cells.xMax; x++)
                {
                    if (!_grid.TryGetCell(new Vector2Int(x, y), out GridCell value) || value.IsOccupied)
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        // Клетки ворот снова свободны — пройти может любая армия. Вызывается при разрушении ворот
        // и при Dispose для тех, что уцелели.
        private void ReleaseGate(Gate gate)
        {
            RectInt cells = gate.Cells;
            for (int y = cells.yMin; y < cells.yMax; y++)
            {
                for (int x = cells.xMin; x < cells.xMax; x++)
                {
                    _grid.TryRelease(new Vector2Int(x, y));
                }
            }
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

        // ---------- Точки сбора (станции) армий союзников ----------

        // Станцию можно поставить только там, где сетка разрешает юнитов (внутренняя зона и коридор).
        public bool CanPlaceStation(Vector2Int cell)
        {
            return _grid.CanPlaceUnitAt(cell);
        }

        // Занимает клетку станции за армией (CellOccupantType.Unit), пока на ней стоит хотя бы один её юнит:
        // строить на ней нельзя, проходить через неё можно. Юниты одной армии (stationIndex) делят одну клетку.
        // false — у юнита уже есть станция, клетка занята другой армией или не подходит для юнитов.
        public bool TryReserveStation(int stationIndex, CombatUnit unit, Vector2Int cell)
        {
            if (stationIndex < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(stationIndex));
            }

            if (unit == null)
            {
                throw new ArgumentNullException(nameof(unit));
            }

            if (_unitStations.ContainsKey(unit))
            {
                return false;
            }

            if (_stationCells.TryGetValue(stationIndex, out Vector2Int armyCell))
            {
                // армия уже стоит на клетке — новый юнит только присоединяется к ней
                if (armyCell != cell)
                {
                    return false;
                }
            }
            else
            {
                if (_unitsPerCell.ContainsKey(cell) || !CanPlaceStation(cell) || !_grid.TryOccupy(cell, CellOccupantType.Unit))
                {
                    return false;
                }

                _stationCells.Add(stationIndex, cell);
                _unitsPerCell.Add(cell, 0);
            }

            _unitsPerCell[cell]++;
            _unitStations.Add(unit, stationIndex);
            return true;
        }

        // Освобождает место юнита (после его смерти); клетка станции освобождается, когда на ней
        // не осталось ни одного юнита армии. Станции не было — ничего не делает.
        public void ReleaseStation(CombatUnit unit)
        {
            if (unit == null || !_unitStations.TryGetValue(unit, out int stationIndex))
            {
                return;
            }

            _unitStations.Remove(unit);
            Vector2Int cell = _stationCells[stationIndex];
            int remaining = _unitsPerCell[cell] - 1;
            if (remaining > 0)
            {
                _unitsPerCell[cell] = remaining;
                return;
            }

            _unitsPerCell.Remove(cell);
            _stationCells.Remove(stationIndex);
            _grid.TryRelease(cell);
        }

        // Освобождает все занятые клетки станций и ворот.
        public void Dispose()
        {
            foreach (Vector2Int cell in _unitsPerCell.Keys)
            {
                _grid.TryRelease(cell);
            }

            _unitsPerCell.Clear();
            _stationCells.Clear();
            _unitStations.Clear();

            for (int i = _gates.Count - 1; i >= 0; i--)
            {
                Gate gate = _gates[i];
                gate.Breached -= ReleaseGate;
                if (!gate.IsBreached)
                {
                    ReleaseGate(gate); // разрушенные ворота свои клетки уже отдали
                }
            }

            _gates.Clear();
        }

        private static bool IsNonFinite(Vector3 value)
        {
            return float.IsNaN(value.x) || float.IsInfinity(value.x)
                || float.IsNaN(value.y) || float.IsInfinity(value.y)
                || float.IsNaN(value.z) || float.IsInfinity(value.z);
        }
    }
}
