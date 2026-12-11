using System;
using UnityEngine;

namespace Hackathon.Grid
{
    /// <summary>
    /// Single source of truth for the concentric map layout. Shared by GridSystem zone initialization
    /// and GridDebugView gizmo drawing so both always agree on zone rectangles.
    /// </summary>
    public readonly struct GridLayout
    {
        private readonly int _width;
        private readonly int _height;
        private readonly float _cellSize;
        private readonly int _enemySpawnBorderWidth;
        private readonly RectInt _townHallRect;
        private readonly RectInt _innerZoneRect;
        private readonly RectInt _innerWallRect;
        private readonly RectInt _unitCorridorRect;
        private readonly RectInt _outerWallRect;

        private GridLayout(
            int width,
            int height,
            float cellSize,
            int enemySpawnBorderWidth,
            RectInt townHallRect,
            RectInt innerZoneRect,
            RectInt innerWallRect,
            RectInt unitCorridorRect,
            RectInt outerWallRect)
        {
            _width = width;
            _height = height;
            _cellSize = cellSize;
            _enemySpawnBorderWidth = enemySpawnBorderWidth;
            _townHallRect = townHallRect;
            _innerZoneRect = innerZoneRect;
            _innerWallRect = innerWallRect;
            _unitCorridorRect = unitCorridorRect;
            _outerWallRect = outerWallRect;
        }

        public int Width => _width;

        public int Height => _height;

        public float CellSize => _cellSize;

        public float WorldWidth => _width * _cellSize;

        public float WorldHeight => _height * _cellSize;

        public Vector2Int CenterCell => new Vector2Int(_width / 2, _height / 2);

        public int EnemySpawnBorderWidth => _enemySpawnBorderWidth;

        public RectInt TownHallRect => _townHallRect;

        public RectInt InnerZoneRect => _innerZoneRect;

        public RectInt InnerWallRect => _innerWallRect;

        public RectInt UnitCorridorRect => _unitCorridorRect;

        public RectInt OuterWallRect => _outerWallRect;

        public static GridLayout FromConfig(GridConfig config)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            if (!config.TryValidate(out string error))
            {
                throw new ArgumentException($"Invalid {nameof(GridConfig)}: {error}", nameof(config));
            }

            Vector2Int centerCell = new Vector2Int(config.Width / 2, config.Height / 2);

            // Sizes are odd (validated above), so x / 2 is the exact half-extent of the centered ring.
            int townHalfX = config.TownHallSize.x / 2;
            int townHalfY = config.TownHallSize.y / 2;
            RectInt townHallRect = new RectInt(
                centerCell.x - townHalfX,
                centerCell.y - townHalfY,
                config.TownHallSize.x,
                config.TownHallSize.y);

            int innerHalfX = config.InnerZoneSize.x / 2;
            int innerHalfY = config.InnerZoneSize.y / 2;
            RectInt innerZoneRect = new RectInt(
                centerCell.x - innerHalfX,
                centerCell.y - innerHalfY,
                config.InnerZoneSize.x,
                config.InnerZoneSize.y);

            RectInt innerWallRect = new RectInt(
                innerZoneRect.xMin - 1,
                innerZoneRect.yMin - 1,
                innerZoneRect.width + 2,
                innerZoneRect.height + 2);

            int corridorHalfX = innerHalfX + 1 + config.UnitCorridorWidth;
            int corridorHalfY = innerHalfY + 1 + config.UnitCorridorWidth;
            RectInt unitCorridorRect = new RectInt(
                centerCell.x - corridorHalfX,
                centerCell.y - corridorHalfY,
                config.InnerZoneSize.x + 2 * (1 + config.UnitCorridorWidth),
                config.InnerZoneSize.y + 2 * (1 + config.UnitCorridorWidth));

            RectInt outerWallRect = new RectInt(
                unitCorridorRect.xMin - 1,
                unitCorridorRect.yMin - 1,
                unitCorridorRect.width + 2,
                unitCorridorRect.height + 2);

            return new GridLayout(
                config.Width,
                config.Height,
                config.CellSize,
                config.EnemySpawnBorderWidth,
                townHallRect,
                innerZoneRect,
                innerWallRect,
                unitCorridorRect,
                outerWallRect);
        }
    }
}
