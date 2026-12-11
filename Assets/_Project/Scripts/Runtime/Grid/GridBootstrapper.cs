using Hackathon.CameraControl;
using Hackathon.Core;
using UnityEngine;

namespace Hackathon.Grid
{
    /// <summary>Scene-local composition root for the grid feature. Kept out of protected Core while the grid is developed in the personal test scene.</summary>
    public sealed class GridBootstrapper : MonoBehaviour
    {
        [SerializeField] private GridConfig _config;
        [SerializeField] private GridFloorView _floorView;
        [SerializeField] private GridDebugView _debugView;
        [SerializeField] private Camera _camera;
        [SerializeField] private CameraController _cameraController;
        [SerializeField] private GridSelectionView _selectionView;

        private GridSystem _grid;
        private GridSelectionService _selection;

        private void Awake()
        {
            if (_config == null)
            {
                FailValidation($"{nameof(GridBootstrapper)}: {nameof(_config)} is not assigned.");
                return;
            }

            if (_floorView == null)
            {
                FailValidation($"{nameof(GridBootstrapper)}: {nameof(_floorView)} is not assigned.");
                return;
            }

            if (_debugView == null)
            {
                FailValidation($"{nameof(GridBootstrapper)}: {nameof(_debugView)} is not assigned.");
                return;
            }

            if (_camera == null)
            {
                FailValidation($"{nameof(GridBootstrapper)}: {nameof(_camera)} is not assigned.");
                return;
            }

            if (_cameraController == null)
            {
                FailValidation($"{nameof(GridBootstrapper)}: {nameof(_cameraController)} is not assigned.");
                return;
            }

            if (_selectionView == null)
            {
                FailValidation($"{nameof(GridBootstrapper)}: {nameof(_selectionView)} is not assigned.");
                return;
            }

            if (!_config.TryValidate(out string error))
            {
                FailValidation($"{nameof(GridBootstrapper)}: invalid {nameof(GridConfig)}. {error}");
                return;
            }

            _grid = new GridSystem(_config);
            _floorView.Initialize(_grid.WorldWidth, _grid.WorldHeight, _grid.CellSize);
            _debugView.Initialize(_grid);
            _selection = new GridSelectionService(_grid);
            _cameraController.Initialize(_camera);
            _selectionView.Initialize(_grid, _selection, _camera);
        }

        private void Update()
        {
            if (_cameraController != null)
            {
                _cameraController.Tick();
            }

            if (_selectionView != null)
            {
                _selectionView.Tick();
            }
        }

        private void OnDestroy()
        {
            if (_selectionView != null)
            {
                _selectionView.Dispose();
            }

            if (_selection != null)
            {
                _selection.Dispose();
                _selection = null;
            }

            if (_grid != null)
            {
                _grid.Dispose();
                _grid = null;
            }
        }

        private void FailValidation(string message)
        {
            GameLog.Error(LogCategory.Grid, message);
            enabled = false;
        }
    }
}
