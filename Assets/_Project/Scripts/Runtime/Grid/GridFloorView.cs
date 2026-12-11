using Hackathon.Core;
using UnityEngine;

namespace Hackathon.Grid
{
    /// <summary>Thin view that scales the grid floor quad to the world size of the map.</summary>
    public sealed class GridFloorView : MonoBehaviour
    {
        [SerializeField] private Transform _floorVisual;

        public void Initialize(float worldWidth, float worldHeight)
        {
            if (!IsFinitePositive(worldWidth) || !IsFinitePositive(worldHeight))
            {
                GameLog.Error(
                    LogCategory.Grid,
                    $"{nameof(GridFloorView)}: invalid floor size {worldWidth}x{worldHeight}, floor visual left untouched.");
                return;
            }

            if (_floorVisual == null)
            {
                GameLog.Error(LogCategory.Grid, $"{nameof(GridFloorView)}: {nameof(_floorVisual)} is not assigned, floor scale skipped.");
                return;
            }

            _floorVisual.localScale = new Vector3(worldWidth, worldHeight, 1f);
        }

        private static bool IsFinitePositive(float value)
        {
            return value > 0f && !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}
