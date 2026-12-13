using Hackathon.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace Hackathon.Grid
{
    /// <summary>Thin view for hover/selection: casts the mouse ray onto the grid plane and renders two highlight quads.</summary>
    public sealed class GridSelectionView : MonoBehaviour
    {
        private const float FadePower = 1.5f;
        public const float ClearClickMaxPixels = 5f;
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int AlphaId = Shader.PropertyToID("_Alpha");
        private static readonly int FadePowerId = Shader.PropertyToID("_FadePower");
        private static readonly Plane GroundPlane = new Plane(Vector3.up, Vector3.zero);

        [SerializeField] private Material _highlightMaterial;
        [SerializeField] private float _borderWidth = 0.14f;
        [SerializeField] private float _wallHeight = 0.7f;
        [SerializeField] private float _selectedWallHeightScale = 1.2f;
        [SerializeField] private Color _hoverAvailableColor = Color.white;
        [SerializeField] private Color _hoverUnavailableColor = new Color(1f, 0.25f, 0.25f, 1f);
        [SerializeField] private Color _selectedAvailableColor = Color.white;
        [SerializeField] private Color _selectedUnavailableColor = new Color(1f, 0.2f, 0.2f, 1f);
        [SerializeField] private float _hoverAlpha = 0.65f;
        [SerializeField] private float _selectedAlpha = 0.95f;

        private GridSystem _grid;
        private GridSelectionService _selection;
        private Camera _targetCamera;
        private Mesh _mesh;
        private GameObject _hoverObject;
        private GameObject _selectedObject;
        private MeshRenderer _hoverRenderer;
        private MeshRenderer _selectedRenderer;
        private MaterialPropertyBlock _propertyBlock;
        private bool _initialized;
        private Vector2 _rightPressPosition;
        private bool _rightPressActive;

        public void Initialize(GridSystem grid, GridSelectionService selection, Camera targetCamera)
        {
            if (_initialized)
            {
                GameLog.Error(LogCategory.Grid, $"{nameof(GridSelectionView)} is already initialized.");
                return;
            }

            if (grid == null || selection == null || targetCamera == null || _highlightMaterial == null)
            {
                FailInitialize($"{nameof(GridSelectionView)}: missing grid, selection, camera or highlight material.");
                return;
            }

            if (!IsFinitePositive(_borderWidth) || _borderWidth >= 0.5f)
            {
                FailInitialize($"{nameof(GridSelectionView)}: {nameof(_borderWidth)} must be finite and inside (0, 0.5).");
                return;
            }

            if (!IsFinitePositive(_wallHeight))
            {
                FailInitialize($"{nameof(GridSelectionView)}: {nameof(_wallHeight)} must be finite and positive.");
                return;
            }

            if (!IsFinitePositive(_selectedWallHeightScale))
            {
                FailInitialize($"{nameof(GridSelectionView)}: {nameof(_selectedWallHeightScale)} must be finite and positive.");
                return;
            }

            _grid = grid;
            _selection = selection;
            _targetCamera = targetCamera;
            _propertyBlock = new MaterialPropertyBlock();
            _mesh = GridCellHighlightMeshBuilder.Build(_borderWidth, _wallHeight);
            _hoverObject = CreateVisual("HoverHighlight", out _hoverRenderer);
            _selectedObject = CreateVisual("SelectedHighlight", out _selectedRenderer);

            _selection.HoveredCellChanged += OnHoveredCellChanged;
            _selection.SelectedCellChanged += OnSelectedCellChanged;
            _selection.AvailabilityChanged += RefreshVisuals;
            _grid.CellChanged += OnCellChanged;

            _initialized = true;
            RefreshVisuals();
        }

        public void Tick()
        {
            if (!_initialized)
            {
                return;
            }

            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            {
                _selection.SetHover(null);
                _rightPressActive = false;
                return;
            }

            Mouse mouse = Mouse.current;
            if (mouse == null)
            {
                _rightPressActive = false;
                return;
            }

            Ray ray = _targetCamera.ScreenPointToRay(mouse.position.ReadValue());
            if (GroundPlane.Raycast(ray, out float distance) &&
                _grid.TryWorldToCell(ray.GetPoint(distance), out Vector2Int cell))
            {
                _selection.SetHover(cell);
            }
            else
            {
                _selection.SetHover(null);
            }

            if (mouse.leftButton.wasPressedThisFrame)
            {
                _selection.SelectHovered();
            }

            if (mouse.rightButton.wasPressedThisFrame)
            {
                _rightPressPosition = mouse.position.ReadValue();
                _rightPressActive = true;
            }

            if (_rightPressActive && mouse.rightButton.wasReleasedThisFrame)
            {
                Vector2 releasePosition = mouse.position.ReadValue();
                if ((releasePosition - _rightPressPosition).sqrMagnitude <= ClearClickMaxPixels * ClearClickMaxPixels)
                {
                    _selection.ClearSelection();
                }

                _rightPressActive = false;
            }
        }

        public void Dispose()
        {
            if (_selection != null)
            {
                _selection.HoveredCellChanged -= OnHoveredCellChanged;
                _selection.SelectedCellChanged -= OnSelectedCellChanged;
                _selection.AvailabilityChanged -= RefreshVisuals;
                _selection = null;
            }

            if (_grid != null)
            {
                _grid.CellChanged -= OnCellChanged;
                _grid = null;
            }

            DestroyOwnedObject(_hoverObject);
            _hoverObject = null;
            _hoverRenderer = null;
            DestroyOwnedObject(_selectedObject);
            _selectedObject = null;
            _selectedRenderer = null;

            if (_mesh != null)
            {
                DestroyOwnedObject(_mesh);
                _mesh = null;
            }

            _propertyBlock = null;
            _targetCamera = null;
            _initialized = false;
        }

        private void OnDestroy()
        {
            Dispose();
        }

        private GameObject CreateVisual(string objectName, out MeshRenderer renderer)
        {
            var visual = new GameObject(objectName);
            visual.transform.SetParent(transform, false);

            var filter = visual.AddComponent<MeshFilter>();
            filter.sharedMesh = _mesh;

            renderer = visual.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _highlightMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            visual.SetActive(false);
            return visual;
        }

        private void RefreshVisuals()
        {
            if (!_initialized)
            {
                return;
            }

            bool hideHover = _selection.HoveredCell == _selection.SelectedCell;
            RefreshOne(
                _hoverObject,
                _hoverRenderer,
                _selection.HoveredCell,
                _hoverAvailableColor,
                _hoverUnavailableColor,
                _hoverAlpha,
                1f,
                hideHover);
            RefreshOne(
                _selectedObject,
                _selectedRenderer,
                _selection.SelectedCell,
                _selectedAvailableColor,
                _selectedUnavailableColor,
                _selectedAlpha,
                _selectedWallHeightScale,
                false);
        }

        private void RefreshOne(
            GameObject visual,
            MeshRenderer renderer,
            Vector2Int? cell,
            Color availableColor,
            Color unavailableColor,
            float alpha,
            float heightScale,
            bool hidden)
        {
            if (!cell.HasValue || hidden)
            {
                visual.SetActive(false);
                return;
            }

            visual.SetActive(true);
            visual.transform.position = _grid.CellToWorldCenter(cell.Value);
            visual.transform.localScale = new Vector3(_grid.CellSize, heightScale, _grid.CellSize);

            _propertyBlock.Clear();
            _propertyBlock.SetColor(ColorId, _selection.IsCellAvailable(cell.Value) ? availableColor : unavailableColor);
            _propertyBlock.SetFloat(AlphaId, alpha);
            _propertyBlock.SetFloat(FadePowerId, FadePower);
            renderer.SetPropertyBlock(_propertyBlock);
        }

        private void OnHoveredCellChanged(Vector2Int? cell)
        {
            RefreshVisuals();
        }

        private void OnSelectedCellChanged(Vector2Int? cell)
        {
            RefreshVisuals();
        }

        private void OnCellChanged(Vector2Int cell)
        {
            RefreshVisuals();
        }

        private void FailInitialize(string message)
        {
            GameLog.Error(LogCategory.Grid, message);
        }

        private static bool IsFinitePositive(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value) && value > 0f;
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
