using System;
using System.Collections.Generic;
using Hackathon.Core;
using Hackathon.Grid;
using UnityEngine;

namespace Hackathon.Walls
{
    /// <summary>
    /// Pure C# wall service: owns one segment per inner/outer wall cell, releases breached cells
    /// and restores them through a strict layer-ring check.
    /// </summary>
    public sealed class WallSystem : IDisposable
    {
        private readonly GridSystem _grid;
        private readonly WallConfig _innerConfig;
        private readonly WallConfig _outerConfig;
        private readonly Dictionary<Vector2Int, WallSegment> _segments =
            new Dictionary<Vector2Int, WallSegment>();
        private readonly List<IGate> _gates = new List<IGate>();
        private bool _disposed;

        public WallSystem(GridSystem grid, WallConfig innerConfig, WallConfig outerConfig)
        {
            _grid = grid ?? throw new ArgumentNullException(nameof(grid));
            _innerConfig = innerConfig ?? throw new ArgumentNullException(nameof(innerConfig));
            _outerConfig = outerConfig ?? throw new ArgumentNullException(nameof(outerConfig));

            if (!_innerConfig.TryValidate(out string innerError))
            {
                throw new ArgumentException($"Invalid inner wall config: {innerError}", nameof(innerConfig));
            }

            if (!_outerConfig.TryValidate(out string outerError))
            {
                throw new ArgumentException($"Invalid outer wall config: {outerError}", nameof(outerConfig));
            }

            if (_innerConfig.Layer != WallLayer.Inner)
            {
                throw new ArgumentException(
                    $"Inner wall config must have layer {WallLayer.Inner} (got {_innerConfig.Layer}).",
                    nameof(innerConfig));
            }

            if (_outerConfig.Layer != WallLayer.Outer)
            {
                throw new ArgumentException(
                    $"Outer wall config must have layer {WallLayer.Outer} (got {_outerConfig.Layer}).",
                    nameof(outerConfig));
            }

            InitializeSegments();
        }

        public event Action<WallSegment> WallBreached;

        public event Action<WallSegment> WallRestored;

        public IReadOnlyCollection<WallSegment> Segments => _segments.Values;

        public IReadOnlyList<IGate> Gates => _gates;

        public bool TryGetWall(Vector2Int cell, out WallSegment segment)
        {
            return _segments.TryGetValue(cell, out segment);
        }

        public bool TryRestoreOrBuildWall(WallLayer layer, Vector2Int cell)
        {
            ThrowIfDisposed();

            if (layer != WallLayer.Inner && layer != WallLayer.Outer)
            {
                return false;
            }

            if (!IsInLayerRing(layer, cell))
            {
                return false;
            }

            if (_segments.TryGetValue(cell, out WallSegment segment) && segment.IsAlive)
            {
                return false;
            }

            bool restoringBreachedWall = segment != null;

            CellOccupantType occupant = layer == WallLayer.Inner
                ? CellOccupantType.InnerWall
                : CellOccupantType.OuterWall;

            if (!_grid.TryOccupy(cell, occupant))
            {
                return false;
            }

            if (segment == null)
            {
                WallConfig config = layer == WallLayer.Inner ? _innerConfig : _outerConfig;
                segment = AddSegment(cell, layer, config);
            }
            else
            {
                segment.RestoreToFull();
            }

            WallRestored?.Invoke(segment);
            GameLog.Info(
                LogCategory.Gameplay,
                restoringBreachedWall
                    ? $"{nameof(WallSystem)}: restored {segment.Layer} wall at {cell}."
                    : $"{nameof(WallSystem)}: built {segment.Layer} wall at {cell}.");
            return true;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;

            foreach (WallSegment segment in _segments.Values)
            {
                segment.Breached -= OnSegmentBreached;
                segment.Dispose();
            }

            _segments.Clear();
            _gates.Clear();
            WallBreached = null;
            WallRestored = null;
        }

        private void InitializeSegments()
        {
            InitializeLayer(WallLayer.Inner, _innerConfig, _grid.Layout.InnerWallRect);
            InitializeLayer(WallLayer.Outer, _outerConfig, _grid.Layout.OuterWallRect);
        }

        private void InitializeLayer(WallLayer layer, WallConfig config, RectInt rect)
        {
            CellOccupantType expected = layer == WallLayer.Inner
                ? CellOccupantType.InnerWall
                : CellOccupantType.OuterWall;

            for (int y = rect.yMin; y < rect.yMax; y++)
            {
                for (int x = rect.xMin; x < rect.xMax; x++)
                {
                    var cell = new Vector2Int(x, y);
                    if (!_grid.TryGetCell(cell, out GridCell value) || value.Occupant != expected)
                    {
                        continue;
                    }

                    AddSegment(cell, layer, config);
                }
            }
        }

        /// <summary>Creates the segment of a ring cell — a gate on an enabled side midpoint — and registers it.</summary>
        private WallSegment AddSegment(Vector2Int cell, WallLayer layer, WallConfig config)
        {
            WallSegment segment;
            RectInt ringRect = layer == WallLayer.Inner ? _grid.Layout.InnerWallRect : _grid.Layout.OuterWallRect;
            if (WallRingGeometry.IsGateCell(ringRect, cell, config.GateSides))
            {
                var gate = new WallGate(cell, layer, config, _grid);
                _gates.Add(gate);
                segment = gate;
            }
            else
            {
                segment = new WallSegment(cell, layer, config);
            }

            segment.Breached += OnSegmentBreached;
            _segments.Add(cell, segment);
            return segment;
        }

        private void OnSegmentBreached(WallSegment segment)
        {
            if (_disposed)
            {
                return;
            }

            _grid.TryRelease(segment.Cell);
            WallBreached?.Invoke(segment);
            GameLog.Info(LogCategory.Gameplay, $"{nameof(WallSystem)}: {segment.Layer} wall at {segment.Cell} breached.");
        }

        private bool IsInLayerRing(WallLayer layer, Vector2Int cell)
        {
            Hackathon.Grid.GridLayout layout = _grid.Layout;
            if (layer == WallLayer.Inner)
            {
                return layout.InnerWallRect.Contains(cell) && !layout.InnerZoneRect.Contains(cell);
            }

            return layout.OuterWallRect.Contains(cell) && !layout.UnitCorridorRect.Contains(cell);
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(WallSystem));
            }
        }
    }
}
