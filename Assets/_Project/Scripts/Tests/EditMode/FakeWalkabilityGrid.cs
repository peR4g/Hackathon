using Hackathon.Core;
using UnityEngine;

namespace Hackathon.Tests.EditMode
{
    /// <summary>
    /// Test double of <see cref="IWalkabilityGrid"/>: cells anchored at a corner (cell (0,0) spans
    /// [origin, origin + cellSize]) so combat tests keep their world positions.
    /// </summary>
    public sealed class FakeWalkabilityGrid : IWalkabilityGrid
    {
        private readonly bool[] _walkable;
        private readonly float _cellSize;
        private readonly Vector3 _origin;

        public FakeWalkabilityGrid(int width, int height, float cellSize = 1f, Vector3 origin = default)
        {
            Width = width;
            Height = height;
            _cellSize = cellSize;
            _origin = origin;
            _walkable = new bool[width * height];
            for (int i = 0; i < _walkable.Length; i++)
            {
                _walkable[i] = true;
            }
        }

        public int Width { get; }

        public int Height { get; }

        public float CellSize => _cellSize;

        public void SetWalkable(Vector2Int cell, bool walkable)
        {
            _walkable[cell.y * Width + cell.x] = walkable;
        }

        public bool IsInBounds(Vector2Int cell)
        {
            return cell.x >= 0 && cell.y >= 0 && cell.x < Width && cell.y < Height;
        }

        public int WalkableQueries { get; set; } // сколько раз спросили проходимость клетки (поиск пути)

        public bool IsWalkable(Vector2Int cell)
        {
            WalkableQueries++;
            return IsInBounds(cell) && _walkable[cell.y * Width + cell.x];
        }

        public Vector2Int WorldToCell(Vector3 worldPosition)
        {
            int x = Mathf.FloorToInt((worldPosition.x - _origin.x) / _cellSize);
            int z = Mathf.FloorToInt((worldPosition.z - _origin.z) / _cellSize);
            return new Vector2Int(x, z);
        }

        public Vector3 CellToWorldCenter(Vector2Int cell)
        {
            float x = _origin.x + (cell.x + 0.5f) * _cellSize;
            float z = _origin.z + (cell.y + 0.5f) * _cellSize;
            return new Vector3(x, 0f, z);
        }
    }
}
