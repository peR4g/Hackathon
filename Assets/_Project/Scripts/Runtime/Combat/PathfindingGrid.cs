using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hackathon.Combat
{
    // Сетка проходимости карты. Запретные зоны (стены, здания) помечают клетки непроходимыми
    // (ForbidArea), а поиск пути (A*, 4 направления) строит кратчайший маршрут только по свободным клеткам.
    public sealed class PathfindingGrid
    {
        private readonly bool[] _walkable;
        private readonly int _width;
        private readonly int _height;
        private readonly float _cellSize;
        private readonly Vector3 _origin;

        public int Width => _width;
        public int Height => _height;
        public float CellSize => _cellSize;

        public PathfindingGrid(int width, int height, float cellSize, Vector3 origin)
        {
            if (width <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(width));
            }

            if (height <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(height));
            }

            if (cellSize <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(cellSize));
            }

            _width = width;
            _height = height;
            _cellSize = cellSize;
            _origin = origin;
            _walkable = new bool[width * height];
            for (int i = 0; i < _walkable.Length; i++)
            {
                _walkable[i] = true;
            }
        }

        public bool IsWalkable(Vector2Int cell)
        {
            return InBounds(cell) && _walkable[CellIndex(cell)];
        }

        public Vector2Int WorldToCell(Vector3 world)
        {
            int x = Mathf.FloorToInt((world.x - _origin.x) / _cellSize);
            int z = Mathf.FloorToInt((world.z - _origin.z) / _cellSize);
            return new Vector2Int(x, z);
        }

        public Vector3 CellToWorldCenter(Vector2Int cell)
        {
            float x = _origin.x + (cell.x + 0.5f) * _cellSize;
            float z = _origin.z + (cell.y + 0.5f) * _cellSize;
            return new Vector3(x, 0f, z);
        }

        // Запрещает прямоугольную зону в мировых координатах: все её клетки становятся непроходимыми.
        public void ForbidArea(Vector3 center, Vector3 size)
        {
            Vector3 min = center - size * 0.5f;
            Vector3 max = center + size * 0.5f;
            int minCellX = Mathf.Max(0, Mathf.FloorToInt((min.x - _origin.x) / _cellSize));
            int minCellZ = Mathf.Max(0, Mathf.FloorToInt((min.z - _origin.z) / _cellSize));
            int maxCellX = Mathf.Min(_width - 1, Mathf.CeilToInt((max.x - _origin.x) / _cellSize) - 1);
            int maxCellZ = Mathf.Min(_height - 1, Mathf.CeilToInt((max.z - _origin.z) / _cellSize) - 1);

            for (int x = minCellX; x <= maxCellX; x++)
            {
                for (int z = minCellZ; z <= maxCellZ; z++)
                {
                    _walkable[z * _width + x] = false;
                }
            }
        }

        // Проверяет прямой отрезок движения на пересечение запретных клеток.
        // Клетка, где уже стоит юнит, не считается — так он может выбраться из стены.
        public bool SegmentBlocked(Vector3 from, Vector3 to)
        {
            Vector2Int currentCell = WorldToCell(from);
            float length = Vector3.Distance(from, to);
            int samples = Mathf.Max(2, Mathf.CeilToInt(length / (_cellSize * 0.4f)));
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
            return cell.x >= 0 && cell.y >= 0 && cell.x < _width && cell.y < _height;
        }
    }
}
