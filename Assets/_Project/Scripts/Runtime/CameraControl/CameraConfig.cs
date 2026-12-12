using UnityEngine;

namespace Hackathon.CameraControl
{
    /// <summary>Tunable settings for the orbital RTS camera rig and controller.</summary>
    [CreateAssetMenu(menuName = "Hackathon/Configs/Camera Config")]
    public sealed class CameraConfig : ScriptableObject
    {
        [Header("Pan")]
        [SerializeField] private float _minMoveSpeed = 18f;
        [SerializeField] private float _maxMoveSpeed = 85f;
        [SerializeField] private float _moveSmoothSharpness = 14f;
        [SerializeField] private float _dragDeadzonePixels = 5f;
        [SerializeField] private float _boundsMargin = 0f;

        [Header("Edge Scroll")]
        [SerializeField] private bool _edgeScrollEnabled = true;
        [SerializeField] private float _edgeScrollBorderPixels = 16f;
        [SerializeField] private float _edgeScrollSpeedMultiplier = 1f;

        [Header("Rotation")]
        [SerializeField] private float _yawKeySpeed = 100f;
        [SerializeField] private float _mouseYawSensitivity = 0.25f;
        [SerializeField] private float _yawSmoothSharpness = 16f;

        [Header("Zoom & Pitch")]
        [SerializeField] private float _minDistance = 25f;
        [SerializeField] private float _maxDistance = 220f;
        [SerializeField] private float _zoomKeySpeedFraction = 1.2f;
        [SerializeField] private float _wheelZoomStepFraction = 0.15f;
        [SerializeField] private float _zoomSmoothSharpness = 12f;
        [SerializeField] private float _minPitchDegrees = 42f;
        [SerializeField] private float _maxPitchDegrees = 62f;

        public float MinMoveSpeed => _minMoveSpeed;

        public float MaxMoveSpeed => _maxMoveSpeed;

        public float MoveSmoothSharpness => _moveSmoothSharpness;

        public float DragDeadzonePixels => _dragDeadzonePixels;

        public float BoundsMargin => _boundsMargin;

        public bool EdgeScrollEnabled => _edgeScrollEnabled;

        public float EdgeScrollBorderPixels => _edgeScrollBorderPixels;

        public float EdgeScrollSpeedMultiplier => _edgeScrollSpeedMultiplier;

        public float YawKeySpeed => _yawKeySpeed;

        public float MouseYawSensitivity => _mouseYawSensitivity;

        public float YawSmoothSharpness => _yawSmoothSharpness;

        public float MinDistance => _minDistance;

        public float MaxDistance => _maxDistance;

        public float ZoomKeySpeedFraction => _zoomKeySpeedFraction;

        public float WheelZoomStepFraction => _wheelZoomStepFraction;

        public float ZoomSmoothSharpness => _zoomSmoothSharpness;

        public float MinPitchDegrees => _minPitchDegrees;

        public float MaxPitchDegrees => _maxPitchDegrees;

        public bool TryValidate(out string error)
        {
            if (!TryRequireFinite(_minMoveSpeed, nameof(_minMoveSpeed), out error) ||
                !TryRequireFinite(_maxMoveSpeed, nameof(_maxMoveSpeed), out error) ||
                !TryRequireFinite(_moveSmoothSharpness, nameof(_moveSmoothSharpness), out error) ||
                !TryRequireFinite(_dragDeadzonePixels, nameof(_dragDeadzonePixels), out error) ||
                !TryRequireFinite(_boundsMargin, nameof(_boundsMargin), out error) ||
                !TryRequireFinite(_edgeScrollBorderPixels, nameof(_edgeScrollBorderPixels), out error) ||
                !TryRequireFinite(_edgeScrollSpeedMultiplier, nameof(_edgeScrollSpeedMultiplier), out error) ||
                !TryRequireFinite(_yawKeySpeed, nameof(_yawKeySpeed), out error) ||
                !TryRequireFinite(_mouseYawSensitivity, nameof(_mouseYawSensitivity), out error) ||
                !TryRequireFinite(_yawSmoothSharpness, nameof(_yawSmoothSharpness), out error) ||
                !TryRequireFinite(_minDistance, nameof(_minDistance), out error) ||
                !TryRequireFinite(_maxDistance, nameof(_maxDistance), out error) ||
                !TryRequireFinite(_zoomKeySpeedFraction, nameof(_zoomKeySpeedFraction), out error) ||
                !TryRequireFinite(_wheelZoomStepFraction, nameof(_wheelZoomStepFraction), out error) ||
                !TryRequireFinite(_zoomSmoothSharpness, nameof(_zoomSmoothSharpness), out error) ||
                !TryRequireFinite(_minPitchDegrees, nameof(_minPitchDegrees), out error) ||
                !TryRequireFinite(_maxPitchDegrees, nameof(_maxPitchDegrees), out error))
            {
                return false;
            }

            if (_minMoveSpeed <= 0f)
            {
                error = $"{nameof(_minMoveSpeed)} must be positive (got {_minMoveSpeed}).";
                return false;
            }

            if (_maxMoveSpeed < _minMoveSpeed)
            {
                error = $"{nameof(_maxMoveSpeed)} must be >= {nameof(_minMoveSpeed)} (got {_maxMoveSpeed}).";
                return false;
            }

            if (_moveSmoothSharpness <= 0f)
            {
                error = $"{nameof(_moveSmoothSharpness)} must be positive (got {_moveSmoothSharpness}).";
                return false;
            }

            if (_dragDeadzonePixels < 0f)
            {
                error = $"{nameof(_dragDeadzonePixels)} must be non-negative (got {_dragDeadzonePixels}).";
                return false;
            }

            if (_edgeScrollBorderPixels <= 0f)
            {
                error = $"{nameof(_edgeScrollBorderPixels)} must be positive (got {_edgeScrollBorderPixels}).";
                return false;
            }

            if (_edgeScrollSpeedMultiplier < 0f)
            {
                error = $"{nameof(_edgeScrollSpeedMultiplier)} must be non-negative (got {_edgeScrollSpeedMultiplier}).";
                return false;
            }

            if (_yawKeySpeed < 0f)
            {
                error = $"{nameof(_yawKeySpeed)} must be non-negative (got {_yawKeySpeed}).";
                return false;
            }

            if (_mouseYawSensitivity < 0f)
            {
                error = $"{nameof(_mouseYawSensitivity)} must be non-negative (got {_mouseYawSensitivity}).";
                return false;
            }

            if (_yawSmoothSharpness <= 0f)
            {
                error = $"{nameof(_yawSmoothSharpness)} must be positive (got {_yawSmoothSharpness}).";
                return false;
            }

            if (_minDistance <= 0f)
            {
                error = $"{nameof(_minDistance)} must be positive (got {_minDistance}).";
                return false;
            }

            if (_maxDistance < _minDistance)
            {
                error = $"{nameof(_maxDistance)} must be >= {nameof(_minDistance)} (got {_maxDistance}).";
                return false;
            }

            if (_zoomKeySpeedFraction < 0f)
            {
                error = $"{nameof(_zoomKeySpeedFraction)} must be non-negative (got {_zoomKeySpeedFraction}).";
                return false;
            }

            if (_wheelZoomStepFraction < 0f || _wheelZoomStepFraction >= 1f)
            {
                error = $"{nameof(_wheelZoomStepFraction)} must be in [0, 1) (got {_wheelZoomStepFraction}).";
                return false;
            }

            if (_zoomSmoothSharpness <= 0f)
            {
                error = $"{nameof(_zoomSmoothSharpness)} must be positive (got {_zoomSmoothSharpness}).";
                return false;
            }

            if (_minPitchDegrees <= 0f)
            {
                error = $"{nameof(_minPitchDegrees)} must be positive (got {_minPitchDegrees}).";
                return false;
            }

            if (_maxPitchDegrees >= 89f || _maxPitchDegrees < _minPitchDegrees)
            {
                error = $"{nameof(_maxPitchDegrees)} must be >= {nameof(_minPitchDegrees)} and < 89 (got {_maxPitchDegrees}).";
                return false;
            }

            error = null;
            return true;
        }

        /// <summary>
        /// One RMB gesture: a press is a click while it stays within DragDeadzonePixels and a drag after that.
        /// A view that classifies RMB clicks by its own threshold must use the same number, otherwise a short click
        /// moves the camera or a drag clears the selection.
        /// </summary>
        public bool TryValidateDragDeadzoneMatches(float consumerThreshold, string consumerName, out string error)
        {
            if (_dragDeadzonePixels == consumerThreshold)
            {
                error = null;
                return true;
            }

            error = $"{nameof(DragDeadzonePixels)} {_dragDeadzonePixels} must equal the short right-click threshold {consumerThreshold} of {consumerName}.";
            return false;
        }

        private static bool TryRequireFinite(float value, string fieldName, out string error)
        {
            if (!float.IsNaN(value) && !float.IsInfinity(value))
            {
                error = null;
                return true;
            }

            error = $"{fieldName} must be finite (got {value}).";
            return false;
        }
    }
}
