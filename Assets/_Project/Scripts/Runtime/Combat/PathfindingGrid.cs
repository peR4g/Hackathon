using System;
using System.Collections.Generic;
using Hackathon.Core;
using UnityEngine;

namespace Hackathon.Combat
{
    // Поиск пути (A*, 8 направлений — включая диагонали) по реальной сетке карты. Собственной сетки здесь нет:
    // границы, проходимость и перевод координат берутся из IWalkabilityGrid (его реализует
    // GridSystem), поэтому стены, постройки, препятствия и проломы поиску видны сразу.
    //
    // Диагональ разрешена, только когда свободны обе смежные прямые клетки (без срезания углов), стоит 14
    // против 10 за прямую — так путь идёт наискосок, но не пролезает в щель между двумя стенами.
    //
    // Ворота — единственное, что зависит от команды юнита: союзникам они не мешают,
    // а врагу вход в клетку целых ворот стоит дороже обхода, сломанных — как обычный шаг.
    public sealed class PathfindingGrid
    {
        // во сколько клеток (поверх шага) обходится врагу вход в целые ворота, если цена не задана
        public const int DefaultIntactGatePathCost = 10;

        // цена шага в десятых клетки: прямая — 10, диагональ — 14 (√2 · 10)
        private const int MoveStepCost = 10;
        private const int DiagonalStepCost = 14;

        // сколько направлений перебирает поиск: 4 прямых, затем 4 диагонали
        private const int DirectionCount = 8;

        private readonly IWalkabilityGrid _grid;
        private readonly int _width;
        private readonly int _height;
        private readonly int _intactGatePathCost;
        private readonly Func<Vector2Int, bool> _barricade;
        private readonly Dictionary<Vector2Int, IGate> _gatesByCell = new Dictionary<Vector2Int, IGate>();

        // intactGatePathCost — во сколько клеток условно обходится врагу ломка целых ворот:
        // враг идёт в обход, пока обход не длиннее этой цены.
        // barricade (необязательно) — низкая преграда (внешнее кольцо): ходить сквозь неё нельзя, но стрелок
        // видит и бьёт сквозь неё, поэтому обзор её пропускает.
        public PathfindingGrid(IWalkabilityGrid grid, int intactGatePathCost = DefaultIntactGatePathCost,
            Func<Vector2Int, bool> barricade = null)
        {
            _grid = grid ?? throw new ArgumentNullException(nameof(grid));
            if (intactGatePathCost < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(intactGatePathCost));
            }

            _width = grid.Width;
            _height = grid.Height;
            _intactGatePathCost = intactGatePathCost;
            _barricade = barricade;
        }

        public bool IsWalkable(Vector2Int cell)
        {
            return _grid.IsWalkable(cell);
        }

        public float CellSize => _grid.CellSize;

        // Карта проходимости, на которой построен поиск (нужна тестам и отладке стен).
        public IWalkabilityGrid Source => _grid;

        public Vector2Int WorldToCell(Vector3 world)
        {
            return _grid.WorldToCell(world);
        }

        public Vector3 CellToWorldCenter(Vector2Int cell)
        {
            return _grid.CellToWorldCenter(cell);
        }

        // Вносит ворота в карту поиска: их клетки считаются проходимыми, а для врага — дорогими,
        // пока ворота целы. Состояние ворот читается вживую, обновлять ничего не нужно.
        public void RegisterGate(IGate gate)
        {
            if (gate == null)
            {
                throw new ArgumentNullException(nameof(gate));
            }

            RectInt cells = gate.Cells;
            for (int y = cells.yMin; y < cells.yMax; y++)
            {
                for (int x = cells.xMin; x < cells.xMax; x++)
                {
                    _gatesByCell[new Vector2Int(x, y)] = gate;
                }
            }
        }

        // Первые целые ворота на маршруте врага — от startWorld через точки пути по порядку.
        // Ворота, внутри которых враг уже стоит (его туда перенесли), считаются тоже: иначе он прошёл бы
        // их насквозь. null — целых ворот на маршруте нет.
        public IGate FindIntactGateOnPath(Vector3 startWorld, List<Vector3> path)
        {
            if (path == null)
            {
                throw new ArgumentNullException(nameof(path));
            }

            if (_gatesByCell.TryGetValue(WorldToCell(startWorld), out IGate ownGate) && !ownGate.IsBreached)
            {
                return ownGate;
            }

            Vector3 from = startWorld;
            for (int i = 0; i < path.Count; i++)
            {
                SegmentBlocked(from, path[i], UnitTeam.Enemy, out IGate gate);
                if (gate != null)
                {
                    return gate;
                }

                from = path[i];
            }

            return null;
        }

        // Проверяет прямой отрезок движения на препятствия для команды: запретные клетки и целые ворота
        // (для врага). Клетка, где уже стоит юнит, не считается — так он может выбраться из стены.
        // intactGate — целые ворота на отрезке, если отрезок упирается именно в них.
        public bool SegmentBlocked(Vector3 from, Vector3 to, UnitTeam team, out IGate intactGate)
        {
            return Blocked(from, to, team, out intactGate, new RectInt(), alongWalls: false, sightPassesBarricade: false);
        }

        public bool SegmentBlocked(Vector3 from, Vector3 to, UnitTeam team = UnitTeam.Ally)
        {
            return Blocked(from, to, team, out _, new RectInt(), alongWalls: false, sightPassesBarricade: false);
        }

        // Обзор стрелка до юнита: чужая стена или (для врага) целые ворота на прямой. Не считаются клетка самой
        // цели и стена, на которой стоит стрелок или цель, — иначе лучник на стене не мог бы ни стрелять с неё
        // (в том числе вдоль своей стены), ни быть целью. Барикада (внешнее кольцо) обзору не мешает.
        public bool SightBlocked(Vector3 from, Vector3 to, UnitTeam team)
        {
            Vector2Int targetCell = WorldToCell(to);
            return Blocked(from, to, team, out _, new RectInt(targetCell.x, targetCell.y, 1, 1), alongWalls: true, sightPassesBarricade: true);
        }

        // Обзор стрелка до постройки (ратуша, ворота): её собственные клетки не считаются.
        public bool SightBlocked(Vector3 from, Vector3 to, UnitTeam team, RectInt targetCells)
        {
            return Blocked(from, to, team, out _, targetCells, alongWalls: false, sightPassesBarricade: true);
        }

        // Общая проверка прямой: отрезок from → to, клетки targetCells пропускаются. alongWalls — проверка
        // обзора: непроходимые клетки, идущие по прямой от клетки стрелка и к клетке цели, не мешают (стена,
        // на которой кто-то из них стоит); мешает только стена между ними. sightPassesBarricade — барикада
        // на прямой обзору не мешает (только обзору: ходьбе она мешает всегда).
        private bool Blocked(Vector3 from, Vector3 to, UnitTeam team, out IGate intactGate, RectInt targetCells,
            bool alongWalls, bool sightPassesBarricade)
        {
            Vector2Int currentCell = WorldToCell(from);
            float cellSize = _grid.CellSize;
            float length = Vector3.Distance(from, to);
            int samples = Mathf.Max(2, Mathf.CeilToInt(length / (cellSize * 0.4f)));

            // стена вплотную к цели: от конца прямой назад до первой проходимой клетки
            int targetWallFrom = int.MaxValue;
            if (alongWalls && !IsPassable(WorldToCell(to)))
            {
                for (int i = samples; i >= 1; i--)
                {
                    Vector2Int cell = WorldToCell(Vector3.Lerp(from, to, (float)i / samples));
                    if (cell == currentCell || targetCells.Contains(cell))
                    {
                        continue;
                    }

                    if (IsPassable(cell))
                    {
                        break;
                    }

                    targetWallFrom = i;
                }
            }

            bool onShootersWall = alongWalls && !IsPassable(currentCell);
            for (int i = 1; i <= samples; i++)
            {
                float t = (float)i / samples;
                Vector2Int cell = WorldToCell(Vector3.Lerp(from, to, t));
                if (cell == currentCell || targetCells.Contains(cell) || i >= targetWallFrom)
                {
                    continue;
                }

                if (onShootersWall)
                {
                    if (!IsPassable(cell))
                    {
                        continue; // та же стена, на которой стоит стрелок
                    }

                    onShootersWall = false; // прямая сошла со стены — дальше стены чужие
                }

                // барикада (внешнее кольцо) мешает ходьбе, но не обзору — клетка пропускается целиком,
                // даже если это кольцевые ворота: на середине стороны внешнего кольца стоят именно они.
                if (sightPassesBarricade && IsSeeThrough(cell))
                {
                    continue;
                }

                if (team == UnitTeam.Enemy && _gatesByCell.TryGetValue(cell, out IGate gate) && !gate.IsBreached)
                {
                    intactGate = gate;
                    return true;
                }

                intactGate = null;
                if (!InBounds(cell))
                {
                    return true;
                }

                if (!IsPassable(cell))
                {
                    return true;
                }
            }

            intactGate = null;
            return false;
        }

        // Клетка не мешает обзору: проходимая или низкая преграда (барикада) — сквозь неё стреляют.
        private bool IsSeeThrough(Vector2Int cell)
        {
            return _barricade != null && _barricade(cell);
        }

        // Кратчайший путь по свободным клеткам; для врага — самый дешёвый с учётом ворот.
        // null — пути нет; пустой список — юнит уже в конечной клетке.
        public List<Vector3> FindPath(Vector3 startWorld, Vector3 endWorld, UnitTeam team = UnitTeam.Ally)
        {
            Vector2Int startCell = WorldToCell(startWorld);
            Vector2Int endCell = WorldToCell(endWorld);
            if (!InBounds(startCell) || !InBounds(endCell))
            {
                return null;
            }

            // конец должен быть проходим; старт разрешён даже в стене — так юнит
            // может выбраться, если его занесло внутрь запретной зоны
            if (!IsPassable(endCell))
            {
                return null;
            }

            int cellCount = _width * _height;
            int[] gScore = new int[cellCount];
            int[] parent = new int[cellCount];
            bool[] closed = new bool[cellCount];
            List<int> open = new List<int>();

            for (int i = 0; i < cellCount; i++)
            {
                gScore[i] = int.MaxValue;
                parent[i] = -1;
            }

            int startIndex = CellIndex(startCell);
            int endIndex = CellIndex(endCell);
            gScore[startIndex] = 0;
            open.Add(startIndex);

            while (open.Count > 0)
            {
                // достаём открытую клетку с минимальной оценкой f = g + h (простой перебор, сетка маленькая)
                int current = open[0];
                int bestCost = TotalCost(current, gScore, endIndex);
                for (int i = 1; i < open.Count; i++)
                {
                    int cost = TotalCost(open[i], gScore, endIndex);
                    if (cost < bestCost)
                    {
                        bestCost = cost;
                        current = open[i];
                    }
                }

                open.Remove(current);
                if (closed[current])
                {
                    continue;
                }

                closed[current] = true;
                if (current == endIndex)
                {
                    return BuildPath(current, parent, startIndex);
                }

                Vector2Int cell = new Vector2Int(current % _width, current / _width);
                for (int dir = 0; dir < DirectionCount; dir++)
                {
                    Vector2Int neighbor = Neighbor(cell, dir);
                    if (!InBounds(neighbor) || !IsPassable(neighbor))
                    {
                        continue;
                    }

                    if (dir >= 4 && !CanCutCorner(cell, neighbor))
                    {
                        continue; // диагональ сквозь щель между двумя непроходимыми клетками
                    }

                    int neighborIndex = CellIndex(neighbor);
                    if (closed[neighborIndex])
                    {
                        continue;
                    }

                    int newGScore = gScore[current] + StepCost(neighbor, team, dir >= 4);
                    if (newGScore < gScore[neighborIndex])
                    {
                        gScore[neighborIndex] = newGScore;
                        parent[neighborIndex] = current;
                        if (!open.Contains(neighborIndex))
                        {
                            open.Add(neighborIndex);
                        }
                    }
                }
            }

            return null;
        }

        // Путь к свободной клетке вплотную к цели — так враги подходят к точке,
        // которая сама стоит на запретных клетках (здание). Из клеток вокруг цели берётся
        // ближайшая к юниту по маршруту: армии подходят к точке каждая со своей стороны,
        // а не обходят её все с одной. null — доступной клетки у цели нет.
        public List<Vector3> FindPathToAdjacent(Vector3 startWorld, Vector3 targetWorld, UnitTeam team = UnitTeam.Ally)
        {
            Vector2Int startCell = WorldToCell(startWorld);
            Vector2Int targetCell = WorldToCell(targetWorld);
            if (!InBounds(startCell) || !InBounds(targetCell))
            {
                return null;
            }

            if (IsPassable(targetCell))
            {
                return FindPath(startWorld, targetWorld, team);
            }

            List<Vector2Int> cellsAroundTarget = FindCellsAroundTarget(targetCell);
            Vector2Int? nearest = FindNearestByRoute(startCell, cellsAroundTarget);
            return nearest.HasValue ? FindPath(startWorld, CellToWorldCenter(nearest.Value), team) : null;
        }

        // Клетка проходима для поиска пути: свободна в сетке или занята воротами
        // (целые ворота враг оплачивает ценой шага, а не запретом — иначе ему некуда было бы идти).
        private bool IsPassable(Vector2Int cell)
        {
            return IsWalkable(cell) || _gatesByCell.ContainsKey(cell);
        }

        // Шаг в клетку: прямая — 10, диагональ — 14; вход в целые ворота для врага — плюс цена ломки
        // (она задана в клетках, поэтому переводится в те же десятые).
        private int StepCost(Vector2Int cell, UnitTeam team, bool diagonal)
        {
            bool intactGate = team == UnitTeam.Enemy
                && _gatesByCell.TryGetValue(cell, out IGate gate)
                && !gate.IsBreached;
            int step = diagonal ? DiagonalStepCost : MoveStepCost;
            return intactGate ? step + _intactGatePathCost * MoveStepCost : step;
        }

        // Диагональ клетка → neighbor проходит, только если обе прямые клетки между ними проходимы:
        // иначе юнит срезал бы угол сквозь стену.
        private bool CanCutCorner(Vector2Int from, Vector2Int to)
        {
            return IsPassable(new Vector2Int(to.x, from.y)) && IsPassable(new Vector2Int(from.x, to.y));
        }

        // Свободные клетки, прилегающие к запретной области цели: волна идёт от клетки цели
        // по запретным клеткам и останавливается на первом уровне, где встретилась свободная.
        private List<Vector2Int> FindCellsAroundTarget(Vector2Int targetCell)
        {
            var cells = new List<Vector2Int>();
            bool[] visited = new bool[_width * _height];
            Queue<Vector2Int> frontier = new Queue<Vector2Int>();
            frontier.Enqueue(targetCell);
            visited[CellIndex(targetCell)] = true;

            while (frontier.Count > 0 && cells.Count == 0)
            {
                int levelSize = frontier.Count; // клетки волны на текущем расстоянии от цели
                for (int i = 0; i < levelSize; i++)
                {
                    Vector2Int cell = frontier.Dequeue();
                    for (int dir = 0; dir < DirectionCount; dir++)
                    {
                        Vector2Int neighbor = Neighbor(cell, dir);
                        if (!InBounds(neighbor) || visited[CellIndex(neighbor)])
                        {
                            continue;
                        }

                        if (dir >= 4 && !CanCutCorner(cell, neighbor))
                        {
                            continue;
                        }

                        visited[CellIndex(neighbor)] = true;
                        if (IsPassable(neighbor))
                        {
                            cells.Add(neighbor);
                        }
                        else
                        {
                            frontier.Enqueue(neighbor);
                        }
                    }
                }
            }

            return cells;
        }

        // Клетка из кандидатов, до которой от юнита короче всего идти по проходимым клеткам
        // (при равной длине — первая по порядку обхода). null — ни одна не достижима.
        private Vector2Int? FindNearestByRoute(Vector2Int startCell, List<Vector2Int> candidates)
        {
            bool[] visited = new bool[_width * _height];
            bool[] isCandidate = new bool[_width * _height];
            for (int i = 0; i < candidates.Count; i++)
            {
                isCandidate[CellIndex(candidates[i])] = true;
            }

            Queue<Vector2Int> frontier = new Queue<Vector2Int>();
            frontier.Enqueue(startCell);
            visited[CellIndex(startCell)] = true;
            while (frontier.Count > 0)
            {
                Vector2Int cell = frontier.Dequeue();
                if (isCandidate[CellIndex(cell)])
                {
                    return cell; // волна дошла до этого кандидата раньше остальных
                }

                for (int dir = 0; dir < DirectionCount; dir++)
                {
                    Vector2Int neighbor = Neighbor(cell, dir);
                    if (!InBounds(neighbor) || visited[CellIndex(neighbor)] || !IsPassable(neighbor))
                    {
                        continue;
                    }

                    if (dir >= 4 && !CanCutCorner(cell, neighbor))
                    {
                        continue;
                    }

                    visited[CellIndex(neighbor)] = true;
                    frontier.Enqueue(neighbor);
                }
            }

            return null;
        }

        // Соседняя клетка по направлению: 0–3 прямые (+x, −x, +z, −z), 4–7 диагонали (те же пары по кругу).
        private static Vector2Int Neighbor(Vector2Int cell, int dir)
        {
            switch (dir)
            {
                case 0: return new Vector2Int(cell.x + 1, cell.y);
                case 1: return new Vector2Int(cell.x - 1, cell.y);
                case 2: return new Vector2Int(cell.x, cell.y + 1);
                case 3: return new Vector2Int(cell.x, cell.y - 1);
                case 4: return new Vector2Int(cell.x + 1, cell.y + 1);
                case 5: return new Vector2Int(cell.x + 1, cell.y - 1);
                case 6: return new Vector2Int(cell.x - 1, cell.y + 1);
                default: return new Vector2Int(cell.x - 1, cell.y - 1);
            }
        }

        private int TotalCost(int cellIndex, int[] gScore, int endIndex)
        {
            if (gScore[cellIndex] == int.MaxValue)
            {
                return int.MaxValue;
            }

            int dx = Math.Abs(cellIndex % _width - endIndex % _width);
            int dy = Math.Abs(cellIndex / _width - endIndex / _width);
            // диагональное расстояние в тех же десятых: диагоналей — min, остаток — прямыми.
            // Эвристика кратчайшего пути на 8 направлений и не переоценивает его.
            int heuristic = (Math.Max(dx, dy) - Math.Min(dx, dy)) * MoveStepCost + Math.Min(dx, dy) * DiagonalStepCost;
            return gScore[cellIndex] + heuristic;
        }

        private List<Vector3> BuildPath(int endIndex, int[] parent, int startIndex)
        {
            List<Vector3> path = new List<Vector3>();
            int cell = endIndex;
            while (cell != startIndex && cell != -1)
            {
                path.Add(CellToWorldCenter(new Vector2Int(cell % _width, cell / _width)));
                cell = parent[cell];
            }

            path.Reverse();
            return path;
        }

        private int CellIndex(Vector2Int cell)
        {
            return cell.y * _width + cell.x;
        }

        private bool InBounds(Vector2Int cell)
        {
            return _grid.IsInBounds(cell);
        }
    }
}
