using System;
using System.Collections.Generic;
using Hackathon.Core;
using UnityEngine;

namespace Hackathon.Combat
{
    // Поиск пути (A*, 4 направления) по реальной сетке карты. Собственной сетки здесь нет:
    // границы, проходимость и перевод координат берутся из IWalkabilityGrid (его реализует
    // GridSystem), поэтому стены, постройки, препятствия и проломы поиску видны сразу.
    public sealed class PathfindingGrid
    {
        private readonly IWalkabilityGrid _grid;
        private readonly int _width;
        private readonly int _height;

        public PathfindingGrid(IWalkabilityGrid grid)
        {
            _grid = grid ?? throw new ArgumentNullException(nameof(grid));
            _width = grid.Width;
            _height = grid.Height;
        }

        public bool IsWalkable(Vector2Int cell)
        {
            return _grid.IsWalkable(cell);
        }

        public Vector2Int WorldToCell(Vector3 world)
        {
            return _grid.WorldToCell(world);
        }

        public Vector3 CellToWorldCenter(Vector2Int cell)
        {
            return _grid.CellToWorldCenter(cell);
        }

        // Проверяет прямой отрезок движения на пересечение запретных клеток.
        // Клетка, где уже стоит юнит, не считается — так он может выбраться из стены.
        public bool SegmentBlocked(Vector3 from, Vector3 to)
        {
            Vector2Int currentCell = WorldToCell(from);
            float cellSize = _grid.CellSize;
            float length = Vector3.Distance(from, to);
            int samples = Mathf.Max(2, Mathf.CeilToInt(length / (cellSize * 0.4f)));
            for (int i = 1; i <= samples; i++)
            {
                float t = (float)i / samples;
                Vector2Int cell = WorldToCell(Vector3.Lerp(from, to, t));
                if (cell == currentCell || (InBounds(cell) && IsWalkable(cell)))
                {
                    continue;
                }

                return true;
            }

            return false;
        }

        // Кратчайший путь по свободным клеткам.
        // null — пути нет; пустой список — юнит уже в конечной клетке.
        public List<Vector3> FindPath(Vector3 startWorld, Vector3 endWorld)
        {
            Vector2Int startCell = WorldToCell(startWorld);
            Vector2Int endCell = WorldToCell(endWorld);
            if (!InBounds(startCell) || !InBounds(endCell))
            {
                return null;
            }

            // конец должен быть проходим; старт разрешён даже в стене — так юнит
            // может выбраться, если его занесло внутрь запретной зоны
            if (!IsWalkable(endCell))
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
                for (int dir = 0; dir < 4; dir++)
                {
                    int neighborX = cell.x + (dir == 0 ? 1 : dir == 1 ? -1 : 0);
                    int neighborZ = cell.y + (dir == 2 ? 1 : dir == 3 ? -1 : 0);
                    Vector2Int neighbor = new Vector2Int(neighborX, neighborZ);
                    if (!InBounds(neighbor) || !IsWalkable(neighbor))
                    {
                        continue;
                    }

                    int neighborIndex = CellIndex(neighbor);
                    if (closed[neighborIndex])
                    {
                        continue;
                    }

                    int newGScore = gScore[current] + 1;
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

        // Путь к ближайшей свободной клетке у цели — так враги подходят к точке,
        // которая сама стоит на запретных клетках (здание).
        public List<Vector3> FindPathToAdjacent(Vector3 startWorld, Vector3 targetWorld)
        {
            Vector2Int targetCell = WorldToCell(targetWorld);
            if (!InBounds(targetCell))
            {
                return null;
            }

            if (IsWalkable(targetCell))
            {
                return FindPath(startWorld, targetWorld);
            }

            // ищем волной (BFS) ближайшую к цели свободную клетку
            bool[] visited = new bool[_width * _height];
            Queue<Vector2Int> frontier = new Queue<Vector2Int>();
            frontier.Enqueue(targetCell);
            visited[CellIndex(targetCell)] = true;

            while (frontier.Count > 0)
            {
                Vector2Int cell = frontier.Dequeue();
                for (int dir = 0; dir < 4; dir++)
                {
                    int neighborX = cell.x + (dir == 0 ? 1 : dir == 1 ? -1 : 0);
                    int neighborZ = cell.y + (dir == 2 ? 1 : dir == 3 ? -1 : 0);
                    Vector2Int neighbor = new Vector2Int(neighborX, neighborZ);
                    if (!InBounds(neighbor) || visited[CellIndex(neighbor)])
                    {
                        continue;
                    }

                    visited[CellIndex(neighbor)] = true;
                    if (IsWalkable(neighbor))
                    {
                        return FindPath(startWorld, CellToWorldCenter(neighbor));
                    }

                    frontier.Enqueue(neighbor);
                }
            }

            return null;
        }

        private int TotalCost(int cellIndex, int[] gScore, int endIndex)
        {
            if (gScore[cellIndex] == int.MaxValue)
            {
                return int.MaxValue;
            }

            int heuristic = Math.Abs(cellIndex % _width - endIndex % _width)
                + Math.Abs(cellIndex / _width - endIndex / _width);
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
