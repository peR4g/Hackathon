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

        private GridSystem _grid;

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

            if (!_config.TryValidate(out string error))
            {
                FailValidation($"{nameof(GridBootstrapper)}: invalid {nameof(GridConfig)}. {error}");
                return;
            }

            _grid = new GridSystem(_config);
            _floorView.Initialize(_grid.WorldWidth, _grid.WorldHeight);
            _debugView.Initialize(_grid);
        }

        private void OnDestroy()
        {
            _grid?.Dispose();
            _grid = null;
        }

        private void FailValidation(string message)
        {
            GameLog.Error(LogCategory.Grid, message);
            enabled = false;
        }
    }
}
