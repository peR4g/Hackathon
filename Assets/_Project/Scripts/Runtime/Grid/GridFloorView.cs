using Hackathon.Core;
using UnityEngine;

namespace Hackathon.Grid
{
    /// <summary>Thin view that scales the grid floor quad to the world size of the map.</summary>
    public sealed class GridFloorView : MonoBehaviour
    {
        private static readonly int CellSizeId = Shader.PropertyToID("_CellSize");
        private static readonly int GridLineOpacityId = Shader.PropertyToID("_GridLineOpacity");

        [SerializeField] private Transform _floorVisual;
        [SerializeField] private Transform _fieldVisual;
        [SerializeField, Min(0f)] private float _fieldMargin = 500f;

        private MaterialPropertyBlock _propertyBlock;

        public void Initialize(float worldWidth, float worldHeight, float cellSize = 1f)
        {
            if (!IsFinitePositive(worldWidth) || !IsFinitePositive(worldHeight) || !IsFinitePositive(cellSize))
            {
                GameLog.Error(
                    LogCategory.Grid,
                    $"{nameof(GridFloorView)}: invalid floor size {worldWidth}x{worldHeight} (cell {cellSize}), floor visual left untouched.");
                return;
            }

            if (_floorVisual == null)
            {
                GameLog.Error(LogCategory.Grid, $"{nameof(GridFloorView)}: {nameof(_floorVisual)} is not assigned, floor scale skipped.");
                return;
            }

            _floorVisual.localScale = new Vector3(worldWidth, worldHeight, 1f);

            if (_floorVisual.TryGetComponent(out Renderer floorRenderer))
            {
                _propertyBlock ??= new MaterialPropertyBlock();
                floorRenderer.GetPropertyBlock(_propertyBlock);
                _propertyBlock.SetFloat(CellSizeId, cellSize);
                floorRenderer.SetPropertyBlock(_propertyBlock);
            }

            if (_fieldVisual == null)
            {
                return;
            }

            if (!IsFiniteNonNegative(_fieldMargin))
            {
                GameLog.Error(
                    LogCategory.Grid,
                    $"{nameof(GridFloorView)}: invalid {nameof(_fieldMargin)} {_fieldMargin}; field scale and opacity left untouched.");
                return;
            }

            _fieldVisual.localScale = new Vector3(
                worldWidth + 2f * _fieldMargin * cellSize,
                worldHeight + 2f * _fieldMargin * cellSize,
                1f);

            if (_fieldVisual.TryGetComponent(out Renderer fieldRenderer))
            {
                _propertyBlock ??= new MaterialPropertyBlock();
                fieldRenderer.GetPropertyBlock(_propertyBlock);
                _propertyBlock.SetFloat(GridLineOpacityId, 0f);
                fieldRenderer.SetPropertyBlock(_propertyBlock);
            }
            else
            {
                GameLog.Error(
                    LogCategory.Grid,
                    $"{nameof(GridFloorView)}: {nameof(_fieldVisual)} is missing a Renderer; field scale applied but opacity skipped.");
            }
        }

        private static bool IsFinitePositive(float value)
        {
            return value > 0f && !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static bool IsFiniteNonNegative(float value)
        {
            return value >= 0f && !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}
