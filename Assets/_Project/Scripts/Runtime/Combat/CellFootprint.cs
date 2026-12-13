using System;
using Hackathon.Core;
using UnityEngine;

namespace Hackathon.Combat
{
    // Габариты прямоугольника клеток в мире (XZ): от Min до Max. По ним считается дистанция удара
    // до широких построек (ворота, ратуша) и точка, в которую целится лучник.
    public readonly struct CellFootprint
    {
        public RectInt Cells { get; }
        public Vector3 Min { get; }
        public Vector3 Max { get; }
        public Vector3 Center => (Min + Max) * 0.5f;

        private CellFootprint(RectInt cells, Vector3 min, Vector3 max)
        {
            Cells = cells;
            Min = min;
            Max = max;
        }

        // Прямоугольник клеток карты: Min/Max — внешние края его крайних клеток.
        public static CellFootprint FromCells(IWalkabilityGrid grid, RectInt cells)
        {
            if (grid == null)
            {
                throw new ArgumentNullException(nameof(grid));
            }

            if (cells.width <= 0 || cells.height <= 0)
            {
                throw new ArgumentException("Cells rectangle is empty.", nameof(cells));
            }

            Vector2Int lastCell = new Vector2Int(cells.xMax - 1, cells.yMax - 1);
            if (!grid.IsInBounds(new Vector2Int(cells.xMin, cells.yMin)) || !grid.IsInBounds(lastCell))
            {
                throw new ArgumentException($"Cells {cells} lie outside the grid.", nameof(cells));
            }

            Vector3 first = grid.CellToWorldCenter(new Vector2Int(cells.xMin, cells.yMin));
            Vector3 last = grid.CellToWorldCenter(lastCell);
            float halfCell = grid.CellSize * 0.5f;
            return new CellFootprint(
                cells,
                new Vector3(first.x - halfCell, 0f, first.z - halfCell),
                new Vector3(last.x + halfCell, 0f, last.z + halfCell));
        }

        // Клетки постройки вокруг её клетки-центра (нечётный футпринт из конфига, как BuildingBase).
        public static CellFootprint FromCells(IWalkabilityGrid grid, Vector2Int originCell, Vector2Int footprint)
        {
            return FromCells(grid, new RectInt(
                originCell.x - footprint.x / 2,
                originCell.y - footprint.y / 2,
                footprint.x,
                footprint.y));
        }

        // Габариты без клеток карты: у «голой» точки, которой они не нужны.
        public static CellFootprint FromBounds(Vector3 min, Vector3 max)
        {
            return new CellFootprint(new RectInt(0, 0, 0, 0), min, max);
        }

        public bool Contains(Vector2Int cell)
        {
            return Cells.Contains(cell);
        }

        // Расстояние от точки мира до ближайшей точки прямоугольника по XZ (0 — точка внутри).
        public float DistanceTo(Vector3 position)
        {
            float toX = Mathf.Max(Min.x - position.x, 0f, position.x - Max.x);
            float toZ = Mathf.Max(Min.z - position.z, 0f, position.z - Max.z);
            return Mathf.Sqrt(toX * toX + toZ * toZ);
        }

        // Ближайшая к position точка прямоугольника: в неё целится лучник.
        public Vector3 NearestPointTo(Vector3 position)
        {
            return new Vector3(
                Mathf.Clamp(position.x, Min.x, Max.x),
                0f,
                Mathf.Clamp(position.z, Min.z, Max.z));
        }
    }
}
