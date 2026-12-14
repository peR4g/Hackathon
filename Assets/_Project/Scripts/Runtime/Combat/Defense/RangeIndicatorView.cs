using Hackathon.Buildings;
using Hackathon.Core;
using Hackathon.Grid;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Hackathon.Combat
{
    /// <summary>
    /// Thin world-space view for attack-building range: a flat ring on the hovered tower cell or on the
    /// selected placement preview cell. Driven by CombatBootstrapper; no Update and no steady-state allocations.
    /// </summary>
    public sealed class RangeIndicatorView : MonoBehaviour
    {
        // Кольцо лежит чуть выше пола сетки и ниже юнитов.
        private const float FloorHeight = 0.03f;

        private GridSystem _grid;
        private BuildingSystem _buildings;
        private GridSelectionService _selection;
        private BuildingPlacementView _placement;
        private MeshFilter _meshFilter;
        private MeshRenderer _meshRenderer;
        private Mesh _mesh;
        private float _lastMinRange;
        private float _lastRange;
        private bool _hasRadii;
        private bool _initialized;

        public void Initialize(
            GridSystem grid,
            BuildingSystem buildings,
            GridSelectionService selection,
            BuildingPlacementView placement)
        {
            if (_initialized)
            {
                GameLog.Error(LogCategory.Gameplay, $"{nameof(RangeIndicatorView)} is already initialized.");
                return;
            }

            if (grid == null || buildings == null || selection == null || placement == null)
            {
                GameLog.Error(
                    LogCategory.Gameplay,
                    $"{nameof(RangeIndicatorView)}: missing grid, buildings, selection or placement.");
                return;
            }

            _meshFilter = GetComponent<MeshFilter>();
            _meshRenderer = GetComponent<MeshRenderer>();
            if (_meshFilter == null || _meshRenderer == null)
            {
                GameLog.Error(
                    LogCategory.Gameplay,
                    $"{nameof(RangeIndicatorView)}: a MeshFilter and MeshRenderer are required on the same GameObject.");
                return;
            }

            _grid = grid;
            _buildings = buildings;
            _selection = selection;
            _placement = placement;
            _meshRenderer.enabled = false;
            _initialized = true;
        }

        public void Tick()
        {
            if (!_initialized)
            {
                return;
            }

            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            {
                Hide();
                return;
            }

            if (_placement.IsDemolishMode)
            {
                Hide();
                return;
            }

            Vector2Int? hovered = _selection.HoveredCell;
            if (_placement.IsModeActive
                && _placement.SelectedConfig is AttackBuildingConfig previewConfig
                && hovered.HasValue)
            {
                Show(_grid.CellToWorldCenter(hovered.Value), previewConfig.MinRange, previewConfig.Range);
                return;
            }

            if (hovered.HasValue
                && _buildings.TryGetBuilding(hovered.Value, out BuildingBase building)
                && building is AttackBuilding tower)
            {
                Show(_grid.CellToWorldCenter(tower.OriginCell), tower.MinRange, tower.Range);
                return;
            }

            Hide();
        }

        /// <summary>Hides the ring but keeps the built mesh; showing the same radii again reuses it.</summary>
        public void Hide()
        {
            if (_meshRenderer != null)
            {
                _meshRenderer.enabled = false;
            }
        }

        public void Dispose()
        {
            if (!_initialized && _meshFilter == null && _meshRenderer == null && _mesh == null)
            {
                return;
            }

            if (_meshRenderer != null)
            {
                _meshRenderer.enabled = false;
                _meshRenderer = null;
            }

            if (_meshFilter != null)
            {
                _meshFilter.sharedMesh = null;
                _meshFilter = null;
            }

            if (_mesh != null)
            {
                DestroyMesh(_mesh);
                _mesh = null;
            }

            _hasRadii = false;
            _initialized = false;
            _grid = null;
            _buildings = null;
            _selection = null;
            _placement = null;
        }

        private void Show(Vector3 center, float minRange, float range)
        {
            transform.position = new Vector3(center.x, FloorHeight, center.z);

            // Радиусы в клетках: сетка переводит их в мировые единицы. Меш пересобирается только
            // когда меняется пара (MinRange, Range), а перенос кольца — просто движение трансформа.
            if (!_hasRadii || minRange != _lastMinRange || range != _lastRange)
            {
                RebuildMesh(minRange * _grid.CellSize, range * _grid.CellSize);
                _lastMinRange = minRange;
                _lastRange = range;
                _hasRadii = true;
            }

            _meshRenderer.enabled = true;
        }

        private void RebuildMesh(float innerRadius, float outerRadius)
        {
            if (_mesh != null)
            {
                DestroyMesh(_mesh);
            }

            _mesh = RingMeshBuilder.Build(innerRadius, outerRadius);
            _meshFilter.sharedMesh = _mesh;
        }

        private static void DestroyMesh(Mesh mesh)
        {
            if (Application.isPlaying)
            {
                Object.Destroy(mesh);
            }
            else
            {
                Object.DestroyImmediate(mesh);
            }
        }
    }
}
