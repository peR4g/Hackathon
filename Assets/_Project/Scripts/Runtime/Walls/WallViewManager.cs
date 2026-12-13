using System.Collections.Generic;
using Hackathon.Core;
using Hackathon.Grid;
using UnityEngine;

namespace Hackathon.Walls
{
    /// <summary>Thin view adapter: one pooled prefab instance per wall segment, hidden while breached.</summary>
    public sealed class WallViewManager : MonoBehaviour
    {
        private readonly Dictionary<WallSegment, GameObject> _views =
            new Dictionary<WallSegment, GameObject>();
        private GridSystem _grid;
        private WallSystem _wallSystem;
        private bool _initialized;

        public void Initialize(GridSystem grid, WallSystem wallSystem)
        {
            if (_initialized)
            {
                GameLog.Error(LogCategory.Gameplay, $"{nameof(WallViewManager)} is already initialized.");
                return;
            }

            if (grid == null || wallSystem == null)
            {
                GameLog.Error(LogCategory.Gameplay, $"{nameof(WallViewManager)}: missing grid or wall system.");
                return;
            }

            _grid = grid;
            _wallSystem = wallSystem;

            foreach (WallSegment segment in _wallSystem.Segments)
            {
                CreateView(segment);
            }

            _wallSystem.WallBreached += OnWallBreached;
            _wallSystem.WallRestored += OnWallRestored;
            _initialized = true;
        }

        public void Dispose()
        {
            if (_wallSystem != null)
            {
                _wallSystem.WallBreached -= OnWallBreached;
                _wallSystem.WallRestored -= OnWallRestored;
                _wallSystem = null;
            }

            foreach (GameObject view in _views.Values)
            {
                DestroyOwnedObject(view);
            }

            _views.Clear();
            _grid = null;
            _initialized = false;
        }

        private void OnDestroy()
        {
            Dispose();
        }

        private void OnWallBreached(WallSegment segment)
        {
            if (_views.TryGetValue(segment, out GameObject view) && view != null)
            {
                view.SetActive(false);
            }
        }

        private void OnWallRestored(WallSegment segment)
        {
            if (_views.TryGetValue(segment, out GameObject view) && view != null)
            {
                view.SetActive(true);
            }
        }

        private void CreateView(WallSegment segment)
        {
            if (segment == null || segment.Config == null)
            {
                GameLog.Error(LogCategory.Gameplay, $"{nameof(WallViewManager)}: wall segment or its config is missing, view skipped.");
                return;
            }

            if (_views.ContainsKey(segment))
            {
                return;
            }

            RectInt ringRect = segment.Layer == WallLayer.Inner ? _grid.Layout.InnerWallRect : _grid.Layout.OuterWallRect;
            WallPiecePlacement placement = WallRingGeometry.Resolve(ringRect, segment.Cell);
            GameObject prefab = SelectPrefab(segment, placement);
            if (prefab == null)
            {
                GameLog.Error(LogCategory.Gameplay, $"{nameof(WallViewManager)}: wall prefab for {segment.Cell} is missing, view skipped.");
                return;
            }

            GameObject view = Instantiate(
                prefab,
                _grid.CellToWorldCenter(segment.Cell),
                Quaternion.Euler(0f, placement.YawDegrees, 0f),
                transform);
            string kind = segment.IsGate ? "Gate" : "Wall";
            view.name = $"{segment.Layer}_{kind}_{segment.Cell.x}_{segment.Cell.y}";

            // Префаб может нести собственный локальный transform: у старых обёрток смещение FBX
            // лежало на дочернем объекте, у новых моделей — на корне. Складываем его с посадкой
            // в клетку, иначе корневой offset/поворот/масштаб префаба теряется.
            Quaternion yaw = Quaternion.Euler(0f, placement.YawDegrees, 0f);
            view.transform.position = _grid.CellToWorldCenter(segment.Cell)
                + yaw * (prefab.transform.localPosition * _grid.CellSize);
            view.transform.rotation = yaw * prefab.transform.localRotation;
            view.transform.localScale = prefab.transform.localScale * _grid.CellSize;
            view.SetActive(segment.IsAlive);
            _views.Add(segment, view);
        }

        private static GameObject SelectPrefab(WallSegment segment, WallPiecePlacement placement)
        {
            if (segment.IsGate)
            {
                return segment.Config.GatePrefab;
            }

            return placement.IsCorner ? segment.Config.CornerPrefab : segment.Config.Prefab;
        }

        private static void DestroyOwnedObject(Object target)
        {
            if (target == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(target);
            }
            else
            {
                DestroyImmediate(target);
            }
        }
    }
}
