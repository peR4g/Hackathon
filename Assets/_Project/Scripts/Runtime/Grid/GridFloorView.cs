using Hackathon.Core;
using UnityEngine;

namespace Hackathon.Grid
{
    /// <summary>Thin view that scales the grid floor quad to the world size of the map.</summary>
    public sealed class GridFloorView : MonoBehaviour
    {
        private static readonly int CellSizeId = Shader.PropertyToID("_CellSize");

        [SerializeField] private Transform _floorVisual;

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
        }

        private static bool IsFinitePositive(float value)
        {
            return value > 0f && !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}
