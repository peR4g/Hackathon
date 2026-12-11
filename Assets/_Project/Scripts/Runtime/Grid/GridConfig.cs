using UnityEngine;

namespace Hackathon.Grid
{
    /// <summary>Map dimensions and zone sizes for the grid. Odd sizes keep the base symmetric around the center cell.</summary>
    [CreateAssetMenu(menuName = "Hackathon/Configs/Grid Config")]
    public sealed class GridConfig : ScriptableObject
    {
        [SerializeField] private int _width = 101;
        [SerializeField] private int _height = 101;
        [SerializeField] private float _cellSize = 1f;
        [SerializeField] private Vector2Int _townHallSize = new Vector2Int(3, 3);
        [SerializeField] private Vector2Int _innerZoneSize = new Vector2Int(25, 25);
        [SerializeField] private int _unitCorridorWidth = 1;
        [SerializeField] private int _enemySpawnBorderWidth = 3;

        public int Width => _width;

        public int Height => _height;

        public float CellSize => _cellSize;

        public Vector2Int TownHallSize => _townHallSize;

        public Vector2Int InnerZoneSize => _innerZoneSize;

        public int UnitCorridorWidth => _unitCorridorWidth;

        public int EnemySpawnBorderWidth => _enemySpawnBorderWidth;

        public bool TryValidate(out string error)
        {
            if (_width <= 0 || _height <= 0)
            {
                error = $"{nameof(_width)} and {nameof(_height)} must be positive (got {_width}x{_height}).";
                return false;
            }

            if (_width % 2 == 0 || _height % 2 == 0)
            {
                error = $"{nameof(_width)} and {nameof(_height)} must be odd so the center cell sits exactly at the world origin (got {_width}x{_height}).";
                return false;
            }

            if (_cellSize <= 0f || float.IsNaN(_cellSize) || float.IsInfinity(_cellSize))
            {
                error = $"{nameof(_cellSize)} must be a finite positive number (got {_cellSize}).";
                return false;
            }

            if (_townHallSize.x < 1 || _townHallSize.y < 1)
            {
                error = $"{nameof(_townHallSize)} must be at least 1x1 (got {_townHallSize}).";
                return false;
            }

            if (_townHallSize.x % 2 == 0 || _townHallSize.y % 2 == 0)
            {
                error = $"{nameof(_townHallSize)} must be odd on both axes to stay centered (got {_townHallSize}).";
                return false;
            }

            if (_innerZoneSize.x < _townHallSize.x + 2 || _innerZoneSize.y < _townHallSize.y + 2)
            {
                error = $"{nameof(_innerZoneSize)} must leave a 1-cell buildable ring around the town hall (inner zone {_innerZoneSize}, town hall {_townHallSize}).";
                return false;
            }

            if (_innerZoneSize.x % 2 == 0 || _innerZoneSize.y % 2 == 0)
            {
                error = $"{nameof(_innerZoneSize)} must be odd on both axes to keep rings symmetric (got {_innerZoneSize}).";
                return false;
            }

            if (_unitCorridorWidth < 1)
            {
                error = $"{nameof(_unitCorridorWidth)} must be at least 1 (got {_unitCorridorWidth}).";
                return false;
            }

            if (_enemySpawnBorderWidth < 1)
            {
                error = $"{nameof(_enemySpawnBorderWidth)} must be at least 1 (got {_enemySpawnBorderWidth}).";
                return false;
            }

            int outerWallW = _innerZoneSize.x + 2 * (1 + _unitCorridorWidth + 1);
            int outerWallH = _innerZoneSize.y + 2 * (1 + _unitCorridorWidth + 1);
            if (outerWallW + 2 * (_enemySpawnBorderWidth + 1) > _width)
            {
                error = $"{nameof(_width)} {_width} is too small: outer wall needs {outerWallW} columns plus at least {_enemySpawnBorderWidth + 1} cells of empty exterior per side (enemy spawn border {_enemySpawnBorderWidth}).";
                return false;
            }

            if (outerWallH + 2 * (_enemySpawnBorderWidth + 1) > _height)
            {
                error = $"{nameof(_height)} {_height} is too small: outer wall needs {outerWallH} rows plus at least {_enemySpawnBorderWidth + 1} cells of empty exterior per side (enemy spawn border {_enemySpawnBorderWidth}).";
                return false;
            }

            error = null;
            return true;
        }
    }
}
