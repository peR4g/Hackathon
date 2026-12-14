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

        // насколько внутрь стены уводится точка удара луча о её грань — чтобы клетка не «соскользнула» в соседнюю
        private const float WallHitInset = 0.01f;

        // высота столба над клеткой постройки: клик по видимому кубу здания выбирает его клетку. Как у стены;
        // куб казармы ниже, поэтому вся его видимая часть попадает в казарму, а не в клетку позади
        private const float BuildingColumnHeight = 1f;

        // с каким шагом (в клетках) луч проверяется внутри столба постройки
        private const float ColumnSampleStep = 0.4f;

        // пол сетки: клетка под лучом — точка пересечения луча с этой плоскостью
        private static readonly Plane GroundPlane = new Plane(Vector3.up, Vector3.zero);

        private readonly GridSystem _grid;
        private readonly List<Gate> _gates = new List<Gate>();
        private readonly Dictionary<CombatUnit, int> _unitStations = new Dictionary<CombatUnit, int>();
        private readonly Dictionary<int, Vector2Int> _stationCells = new Dictionary<int, Vector2Int>();
        private readonly Dictionary<Vector2Int, int> _unitsPerCell = new Dictionary<Vector2Int, int>();
        private readonly HashSet<Vector2Int> _wallStations = new HashSet<Vector2Int>(); // клетки стен, на которых стоят армии
        private readonly List<Bounds> _wallBounds = new List<Bounds>(); // габариты стен сцены в мире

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

        // Клетка под лучом (например, луч из камеры через курсор): где луч пересекает пол сетки.
        // Стена (её габариты — AddWallBounds) встречается лучу раньше пола — берётся клетка точки удара
        // о стену: иначе клик по видимому верху стены попадал бы в клетку за ней. С постройкой так же:
        // её куб стоит над полом, и луч от крыши казармы без проверки столба уходил в клетку позади.
        // false — луч смотрит от пола или попадает мимо карты.
        public bool TryGetCellUnderRay(Ray ray, out Vector2Int cell)
        {
            cell = default;
            if (!GroundPlane.Raycast(ray, out float distance))
            {
                return false;
            }

            bool hitsWall = false;
            for (int i = 0; i < _wallBounds.Count; i++)
            {
                if (_wallBounds[i].IntersectRay(ray, out float wallDistance) && wallDistance < distance)
                {
                    distance = wallDistance;
                    hitsWall = true;
                }
            }

            if (TryGetBuildingCellOnRay(ray, distance, out cell))
            {
                return true;
            }

            Vector3 point = ray.GetPoint(distance);
            if (hitsWall)
            {
                point += ray.direction * WallHitInset; // точка лежит на грани — уводим её внутрь стены, в её же клетку
            }

            if (!_grid.TryWorldToCell(point, out Vector2Int hit))
            {
                return false;
            }

            cell = hit;
            return true;
        }

        // Клетка постройки, которую луч проходит не выше BuildingColumnHeight раньше точки hitDistance (пол или
        // стена): от входа в этот слой и до точки удара луч проверяется по клеткам, первая постройка — та,
        // чей куб был под курсором. Стена позади постройки её не перекрывает: луч доходит до постройки первым.
        private bool TryGetBuildingCellOnRay(Ray ray, float hitDistance, out Vector2Int cell)
        {
            cell = default;
            float descent = -ray.direction.y;
            if (descent <= 0f)
            {
                return false; // луч не спускается к полу — под ним нет построек
            }

            float columnHeight = BuildingColumnHeight * _grid.CellSize;
            float from = hitDistance - columnHeight / descent; // где луч входит в слой построек сверху
            if (from < 0f)
            {
                from = 0f;
            }

            int samples = Mathf.Max(1, Mathf.CeilToInt((hitDistance - from) / (_grid.CellSize * ColumnSampleStep)));
            for (int i = 0; i < samples; i++)
            {
                Vector3 point = ray.GetPoint(from + (hitDistance - from) * i / samples);
                if (_grid.TryWorldToCell(point, out Vector2Int candidate) && IsBuildingCell(candidate))
                {
                    cell = candidate;
                    return true;
                }
            }

            return false;
        }

        private bool IsBuildingCell(Vector2Int cell)
        {
            return _grid.TryGetCell(cell, out GridCell value)
                && (value.Occupant == CellOccupantType.Building || value.Occupant == CellOccupantType.TownHall);
        }

        // ---------- Стены ----------

        // Габариты преграды в мире (стена или ворота). По ним клик по ней выбирает её клетку
        // (TryGetCellUnderRay), а лучник встаёт на верх стены (GetWallTop). Вносит CombatBootstrapper.
        public void AddWallBounds(Bounds bounds)
        {
            _wallBounds.Add(bounds);
        }

        // Верх стены над клеткой (мировая высота Y): на нём стоят лучники. Стены в клетке нет — уровень пола (0).
        public float GetWallTop(Vector2Int cell)
        {
            Vector3 center = _grid.CellToWorldCenter(cell);
            float top = 0f;
            for (int i = 0; i < _wallBounds.Count; i++)
            {
                Bounds bounds = _wallBounds[i];
                if (Mathf.Abs(center.x - bounds.center.x) <= bounds.extents.x + CellTolerance
                    && Mathf.Abs(center.z - bounds.center.z) <= bounds.extents.z + CellTolerance)
                {
                    top = Mathf.Max(top, bounds.max.y);
                }
            }

            return top;
        }

        // ---------- Точки сбора (станции) армий союзников ----------

        // Станцию можно поставить только там, где сетка разрешает юнитов (внутренняя зона и коридор).
        public bool CanPlaceStation(Vector2Int cell)
        {
            return _grid.CanPlaceUnitAt(cell);
        }

        // Клетка, на которую можно поставить лучника: стена внутреннего кольца, не ворота, и рядом есть
        // клетка, с которой на неё можно подняться. Внешнее кольцо — барикада: с неё не видно базу, и лучники
        // стоят за ней, стреляя сквозь неё.
        public bool IsWallCell(Vector2Int cell)
        {
            if (!_grid.TryGetCell(cell, out GridCell value) || !IsWallOccupant(value.Occupant))
            {
                return false;
            }

            if (value.Occupant == CellOccupantType.OuterWall)
            {
                return false;
            }

            for (int i = 0; i < _gates.Count; i++)
            {
                if (_gates[i].Contains(cell))
                {
                    return false;
                }
            }

            foreach (Vector2Int step in NeighbourSteps())
            {
                if (_grid.IsWalkable(cell + step))
                {
                    return true;
                }
            }

            return false;
        }

        // На стене можно поставить точку армии, если на этой клетке ещё никого нет.
        public bool CanHostOnWall(Vector2Int cell)
        {
            return IsWallCell(cell) && !_unitsPerCell.ContainsKey(cell);
        }

        // Клетка, из которой новый отряд выходит из казармы: проходимая клетка, соседняя с одной из клеток
        // казармы (buildingCells), ближайшая к точке, куда отряду идти. false — казарма окружена, воины выйти не могут.
        public bool TryGetDeploymentCell(IReadOnlyList<Vector2Int> buildingCells, Vector2Int toward, out Vector2Int cell)
        {
            if (buildingCells == null)
            {
                throw new ArgumentNullException(nameof(buildingCells));
            }

            cell = default;
            float bestSqrDistance = float.MaxValue;
            for (int i = 0; i < buildingCells.Count; i++)
            {
                foreach (Vector2Int step in NeighbourSteps())
                {
                    Vector2Int candidate = buildingCells[i] + step;
                    if (!_grid.IsWalkable(candidate))
                    {
                        continue;
                    }

                    float sqrDistance = (candidate - toward).sqrMagnitude;
                    if (sqrDistance < bestSqrDistance)
                    {
                        bestSqrDistance = sqrDistance;
                        cell = candidate;
                    }
                }
            }

            return bestSqrDistance < float.MaxValue;
        }

        // Занятость клеток, которая означает «стена»: препятствие запретной зоны и оба кольца стен.
        private bool IsWallOccupant(CellOccupantType occupant)
        {
            return occupant == CellOccupantType.Obstacle
                || occupant == CellOccupantType.InnerWall
                || occupant == CellOccupantType.OuterWall;
        }

        private static Vector2Int[] NeighbourSteps()
        {
            return new[]
            {
                new Vector2Int(1, 0),
                new Vector2Int(-1, 0),
                new Vector2Int(0, 1),
                new Vector2Int(0, -1),
            };
        }

        // Занимает клетку станции за армией (CellOccupantType.Unit), пока на ней стоит хотя бы один её юнит:
        // строить на ней нельзя, проходить через неё можно. Юниты одной армии (stationIndex) делят одну клетку.
        // onWall — станция лучника на клетке стены: сетку она не занимает (стена и так стоит), но другую армию
        // на ту же клетку не пускает. false — у юнита уже есть станция, клетка занята другой армией или не подходит.
        public bool TryReserveStation(int stationIndex, CombatUnit unit, Vector2Int cell, bool onWall = false)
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
                if (_unitsPerCell.ContainsKey(cell))
                {
                    return false;
                }

                // occupy вызывается только на годной клетке: иначе сетка пишет в лог ошибку
                bool reserved = onWall
                    ? CanHostOnWall(cell)
                    : CanPlaceStation(cell) && _grid.TryOccupy(cell, CellOccupantType.Unit);
                if (!reserved)
                {
                    return false;
                }

                _stationCells.Add(stationIndex, cell);
                _unitsPerCell.Add(cell, 0);
                if (onWall)
                {
                    _wallStations.Add(cell);
                }
            }

            _unitsPerCell[cell]++;
            _unitStations.Add(unit, stationIndex);
            return true;
        }

        // Как TryReserveStation, но номер армии подбирает развёртка — для армий без номера из сцены
        // (наняты в бою). Номер — наименьший свободный; stationIndex его получает.
        public bool TryReserveNewStation(out int stationIndex, CombatUnit unit, Vector2Int cell, bool onWall = false)
        {
            if (unit == null)
            {
                throw new ArgumentNullException(nameof(unit));
            }

            stationIndex = 0;
            while (_stationCells.ContainsKey(stationIndex))
            {
                stationIndex++;
            }

            return TryReserveStation(stationIndex, unit, cell, onWall);
        }

        // Держит ли какая-нибудь армия клетку своей станцией.
        public bool HasStationAt(Vector2Int cell)
        {
            return _unitsPerCell.ContainsKey(cell);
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
            if (_wallStations.Remove(cell))
            {
                return; // стена остаётся стеной: армия занимала её клетку только для себя
            }

            _grid.TryRelease(cell);
        }

        // Освобождает все занятые клетки станций (кроме стен) и ворота.
        public void Dispose()
        {
            foreach (Vector2Int cell in _unitsPerCell.Keys)
            {
                if (!_wallStations.Contains(cell))
                {
                    _grid.TryRelease(cell);
                }
            }

            _unitsPerCell.Clear();
            _wallStations.Clear();
            _stationCells.Clear();
            _unitStations.Clear();
            _wallBounds.Clear();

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
