using UnityEngine;

namespace Hackathon.Grid
{
    /// <summary>Draws zone rectangles and cell overlays for the grid in Scene View. Contains no UnityEditor imports.</summary>
    public sealed class GridDebugView : MonoBehaviour
    {
        private const float ZoneLift = 0.02f;
        private const float CellLift = 0.03f;
        private const float CellCubeHeight = 0.05f;

        [SerializeField] private GridConfig _config;
        [SerializeField] private bool _drawZoneBounds = true;
        [SerializeField] private bool _drawOccupiedCells = true;
        [SerializeField] private bool _drawCellLines = false;

        private GridSystem _grid;

        public void Initialize(GridSystem grid)
        {
            _grid = grid;
        }

        private void OnDrawGizmosSelected()
        {
            if (_config != null && _config.TryValidate(out _))
            {
                GridLayout layout = GridLayout.FromConfig(_config);
                if (_drawZoneBounds)
                {
                    DrawZoneBounds(layout);
                }

                if (_drawOccupiedCells && _grid == null)
                {
                    DrawStaticOccupants(layout);
                }

                if (_drawCellLines)
                {
                    DrawCellLines(layout);
                }
            }

            if (_grid != null && _drawOccupiedCells)
            {
                DrawRuntimeOccupants();
            }
        }

        private static void DrawZoneBounds(GridLayout layout)
        {
            DrawZoneWire(layout, layout.TownHallRect, new Color(1f, 0.2f, 0.2f, 1f));
            DrawZoneWire(layout, layout.InnerZoneRect, new Color(0.3f, 1f, 0.4f, 1f));
            DrawZoneWire(layout, layout.InnerWallRect, new Color(1f, 0.85f, 0.2f, 1f));
            DrawZoneWire(layout, layout.UnitCorridorRect, new Color(0.3f, 0.9f, 1f, 1f));
            DrawZoneWire(layout, layout.OuterWallRect, new Color(1f, 0.4f, 1f, 1f));

            Vector2Int center = layout.CenterCell;
            Vector3 spawnCenter = CellCenter(layout, center.x, center.y);
            Vector3 spawnSize = new Vector3(layout.WorldWidth, 0f, layout.WorldHeight);
            Gizmos.color = new Color(0.2f, 0.4f, 1f, 1f);
            Gizmos.DrawWireCube(spawnCenter, spawnSize);
        }

        private static void DrawZoneWire(GridLayout layout, RectInt rect, Color color)
        {
            Vector3 center = RectCenter(layout, rect);
            Vector3 size = new Vector3(rect.width * layout.CellSize, 0f, rect.height * layout.CellSize);
            Gizmos.color = color;
            Gizmos.DrawWireCube(center, size);
        }

        private static void DrawStaticOccupants(GridLayout layout)
        {
            Gizmos.color = new Color(1f, 0.25f, 0.25f, 0.55f);
            FillRectCells(layout, layout.TownHallRect);
            FillRingCells(layout, layout.InnerZoneRect, layout.InnerWallRect);
        }

        private static void FillRectCells(GridLayout layout, RectInt rect)
        {
            Vector3 size = new Vector3(layout.CellSize * 0.9f, CellCubeHeight, layout.CellSize * 0.9f);
            for (int y = rect.yMin; y < rect.yMax; y++)
            {
                for (int x = rect.xMin; x < rect.xMax; x++)
                {
                    Vector3 center = CellCenter(layout, x, y);
                    center.y = CellCubeHeight * 0.5f;
                    Gizmos.DrawCube(center, size);
                }
            }
        }

        private static void FillRingCells(GridLayout layout, RectInt inner, RectInt outer)
        {
            Vector3 size = new Vector3(layout.CellSize * 0.9f, CellCubeHeight, layout.CellSize * 0.9f);
            for (int y = outer.yMin; y < outer.yMax; y++)
            {
                for (int x = outer.xMin; x < outer.xMax; x++)
                {
                    if (inner.Contains(new Vector2Int(x, y)))
                    {
                        continue;
                    }

                    Vector3 center = CellCenter(layout, x, y);
                    center.y = CellCubeHeight * 0.5f;
                    Gizmos.DrawCube(center, size);
                }
            }
        }

        private static void DrawCellLines(GridLayout layout)
        {
            Gizmos.color = new Color(1f, 1f, 1f, 0.12f);
            float halfWidth = layout.WorldWidth * 0.5f;
            float halfHeight = layout.WorldHeight * 0.5f;
            Vector2Int centerCell = layout.CenterCell;

            for (int i = 0; i <= layout.Width; i++)
            {
                float x = (i - centerCell.x - 0.5f) * layout.CellSize;
                Vector3 from = new Vector3(x, ZoneLift, -halfHeight);
                Vector3 to = new Vector3(x, ZoneLift, halfHeight);
                Gizmos.DrawLine(from, to);
            }

            for (int i = 0; i <= layout.Height; i++)
            {
                float z = (i - centerCell.y - 0.5f) * layout.CellSize;
                Vector3 from = new Vector3(-halfWidth, ZoneLift, z);
                Vector3 to = new Vector3(halfWidth, ZoneLift, z);
                Gizmos.DrawLine(from, to);
            }
        }

        private void DrawRuntimeOccupants()
        {
            Vector3 size = new Vector3(_grid.CellSize * 0.85f, CellCubeHeight, _grid.CellSize * 0.85f);
            for (int y = 0; y < _grid.Height; y++)
            {
                for (int x = 0; x < _grid.Width; x++)
                {
                    if (!_grid.TryGetCell(new Vector2Int(x, y), out GridCell cell) || !cell.IsOccupied)
                    {
                        continue;
                    }

                    Gizmos.color = OccupantColor(cell.Occupant);
                    Vector3 center = new Vector3(
                        (x - _grid.CenterCell.x) * _grid.CellSize,
                        CellCubeHeight * 0.5f,
                        (y - _grid.CenterCell.y) * _grid.CellSize);
                    Gizmos.DrawCube(center, size);
                }
            }
        }

        private static Color OccupantColor(CellOccupantType occupant)
        {
            switch (occupant)
            {
                case CellOccupantType.TownHall:
                    return new Color(1f, 0.25f, 0.25f, 0.6f);
                case CellOccupantType.Building:
                    return new Color(0.25f, 0.6f, 1f, 0.6f);
                case CellOccupantType.Unit:
                    return new Color(0.3f, 1f, 0.45f, 0.6f);
                case CellOccupantType.Obstacle:
                    return new Color(0.7f, 0.7f, 0.7f, 0.6f);
                case CellOccupantType.InnerWall:
                    return new Color(1f, 0.85f, 0.2f, 0.6f);
                case CellOccupantType.OuterWall:
                    return new Color(1f, 0.4f, 1f, 0.6f);
                default:
                    return new Color(1f, 1f, 1f, 0.6f);
            }
        }

        private static Vector3 CellCenter(GridLayout layout, int x, int y)
        {
            Vector2Int centerCell = layout.CenterCell;
            return new Vector3((x - centerCell.x) * layout.CellSize, ZoneLift, (y - centerCell.y) * layout.CellSize);
        }

        private static Vector3 RectCenter(GridLayout layout, RectInt rect)
        {
            Vector2Int centerCell = layout.CenterCell;
            float x = rect.xMin + (rect.width - 1) * 0.5f;
            float y = rect.yMin + (rect.height - 1) * 0.5f;
            return new Vector3((x - centerCell.x) * layout.CellSize, ZoneLift, (y - centerCell.y) * layout.CellSize);
        }
    }
}
