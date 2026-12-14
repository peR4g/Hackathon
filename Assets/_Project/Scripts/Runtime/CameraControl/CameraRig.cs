using System;
using UnityEngine;

namespace Hackathon.CameraControl
{
    /// <summary>Pure C# orbital RTS camera model with smooth focus, unwrapped yaw, and distance-driven pitch.</summary>
    public sealed class CameraRig
    {
        private const float MaxTickDeltaTime = 0.1f;

        private readonly CameraConfig _config;
        private readonly Vector2 _boundsCenter;
        private readonly Vector2 _boundsHalfSize;
        private readonly float _worldScale;

        private Vector2 _focus;
        private Vector2 _targetFocus;
        private float _yaw;
        private float _targetYaw;
        private float _distance;
        private float _targetDistance;

        public CameraRig(
            CameraConfig config,
            Rect worldBounds,
            Vector2 initialFocus,
            float initialYaw,
            float initialDistance,
            float worldScale = 1f)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            if (!config.TryValidate(out string configError))
            {
                throw new ArgumentException($"{nameof(CameraConfig)} is invalid: {configError}", nameof(config));
            }

            if (!IsFinite(worldBounds.x) || !IsFinite(worldBounds.y) ||
                !IsFinite(worldBounds.width) || !IsFinite(worldBounds.height) ||
                worldBounds.width < 0f || worldBounds.height < 0f)
            {
                throw new ArgumentException("World bounds must have finite position and non-negative finite size.", nameof(worldBounds));
            }

            if (!IsFinite(initialFocus))
            {
                throw new ArgumentException("Initial focus must be finite.", nameof(initialFocus));
            }

            if (!IsFinite(initialYaw))
            {
                throw new ArgumentException("Initial yaw must be finite.", nameof(initialYaw));
            }

            if (!IsFinite(initialDistance))
            {
                throw new ArgumentException("Initial distance must be finite.", nameof(initialDistance));
            }

            if (!IsFinite(worldScale) || worldScale <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(worldScale), "World scale must be finite and positive.");
            }

            _config = config;
            _worldScale = worldScale;
            _boundsCenter = worldBounds.center;

            float halfSizeX = worldBounds.size.x * 0.5f + config.BoundsMargin * worldScale;
            float halfSizeY = worldBounds.size.y * 0.5f + config.BoundsMargin * worldScale;
            _boundsHalfSize = (halfSizeX <= 0f || halfSizeY <= 0f) ? Vector2.zero : new Vector2(halfSizeX, halfSizeY);

            _targetFocus = ClampFocus(initialFocus);
            _focus = _targetFocus;
            _targetYaw = initialYaw;
            _yaw = initialYaw;
            _targetDistance = ClampDistance(initialDistance);
            _distance = _targetDistance;
        }

        public Vector2 Focus => _focus;

        public Vector2 TargetFocus => _targetFocus;

        public float Yaw => _yaw;

        public float TargetYaw => _targetYaw;

        public float Distance => _distance;

        public float TargetDistance => _targetDistance;

        public float PitchDegrees =>
            Mathf.Lerp(
                _config.MinPitchDegrees,
                _config.MaxPitchDegrees,
                Mathf.InverseLerp(MinDistance, MaxDistance, _distance));

        public CameraPose CurrentPose
        {
            get
            {
                float pitchDegrees = PitchDegrees;
                float yawRad = _yaw * Mathf.Deg2Rad;
                float pitchRad = pitchDegrees * Mathf.Deg2Rad;
                float cosPitch = Mathf.Cos(pitchRad);

                Vector3 forward = new Vector3(
                    Mathf.Sin(yawRad) * cosPitch,
                    -Mathf.Sin(pitchRad),
                    Mathf.Cos(yawRad) * cosPitch);
                Vector3 focusWorld = new Vector3(_focus.x, 0f, _focus.y);
                return new CameraPose(focusWorld - forward * _distance, Quaternion.Euler(pitchDegrees, _yaw, 0f));
            }
        }

        public void AddPanInput(Vector2 localInput, float deltaTime)
        {
            if (!IsFinite(localInput) || !IsFinite(deltaTime) || deltaTime <= 0f)
            {
                return;
            }

            if (localInput.sqrMagnitude > 1f)
            {
                localInput.Normalize();
            }

            if (localInput.sqrMagnitude == 0f)
            {
                return;
            }

            float yawRad = _yaw * Mathf.Deg2Rad;
            float sinYaw = Mathf.Sin(yawRad);
            float cosYaw = Mathf.Cos(yawRad);
            Vector2 forward = new Vector2(sinYaw, cosYaw);
            Vector2 right = new Vector2(cosYaw, -sinYaw);

            float zoomT = Mathf.InverseLerp(MinDistance, MaxDistance, _targetDistance);
            float speed = Mathf.Lerp(_config.MinMoveSpeed, _config.MaxMoveSpeed, zoomT) * _worldScale;
            Vector2 delta = (right * localInput.x + forward * localInput.y) * (speed * deltaTime);

            _targetFocus = ClampFocus(_targetFocus + delta);
        }

        public void AddWorldPanDelta(Vector2 worldDeltaXZ)
        {
            if (!IsFinite(worldDeltaXZ))
            {
                return;
            }

            _targetFocus = ClampFocus(_targetFocus + worldDeltaXZ);
            _focus = ClampFocus(_focus + worldDeltaXZ);
        }

        public void AddYawInput(float direction, float deltaTime)
        {
            if (!IsFinite(direction) || !IsFinite(deltaTime) || deltaTime <= 0f)
            {
                return;
            }

            _targetYaw += direction * _config.YawKeySpeed * deltaTime;
        }

        public void AddYawDeltaDegrees(float deltaDegrees)
        {
            if (!IsFinite(deltaDegrees))
            {
                return;
            }

            _targetYaw += deltaDegrees;
        }

        public void AddZoomKeyInput(float direction, float deltaTime)
        {
            if (!IsFinite(direction) || !IsFinite(deltaTime) || deltaTime <= 0f)
            {
                return;
            }

            _targetDistance = ClampDistance(_targetDistance * Mathf.Exp(-direction * _config.ZoomKeySpeedFraction * deltaTime));
        }

        public void AddZoomWheelSteps(float steps)
        {
            if (!IsFinite(steps))
            {
                return;
            }

            _targetDistance = ClampDistance(_targetDistance * Mathf.Pow(1f - _config.WheelZoomStepFraction, steps));
        }

        public CameraPose Tick(float deltaTime)
        {
            if (!IsFinite(deltaTime) || deltaTime <= 0f)
            {
                return CurrentPose;
            }

            float dt = Mathf.Min(deltaTime, MaxTickDeltaTime);
            float focusAlpha = 1f - Mathf.Exp(-_config.MoveSmoothSharpness * dt);
            float yawAlpha = 1f - Mathf.Exp(-_config.YawSmoothSharpness * dt);
            float zoomAlpha = 1f - Mathf.Exp(-_config.ZoomSmoothSharpness * dt);

            _focus = Vector2.Lerp(_focus, _targetFocus, focusAlpha);
            _yaw = Mathf.Lerp(_yaw, _targetYaw, yawAlpha);
            _distance = Mathf.Lerp(_distance, _targetDistance, zoomAlpha);

            return CurrentPose;
        }

        public static Vector2 ComputeEdgeScrollInput(Vector2 mousePosition, Vector2 screenSize, float borderPixels)
        {
            if (!IsFinite(mousePosition) || !IsFinite(screenSize) || !IsFinite(borderPixels) ||
                screenSize.x <= 0f || screenSize.y <= 0f || borderPixels <= 0f)
            {
                return Vector2.zero;
            }

            if (mousePosition.x < 0f || mousePosition.x > screenSize.x ||
                mousePosition.y < 0f || mousePosition.y > screenSize.y)
            {
                return Vector2.zero;
            }

            float left = Mathf.Clamp01((borderPixels - mousePosition.x) / borderPixels);
            float right = Mathf.Clamp01((mousePosition.x - (screenSize.x - borderPixels)) / borderPixels);
            float down = Mathf.Clamp01((borderPixels - mousePosition.y) / borderPixels);
            float up = Mathf.Clamp01((mousePosition.y - (screenSize.y - borderPixels)) / borderPixels);

            Vector2 result = new Vector2(right - left, up - down);
            if (result.sqrMagnitude > 1f)
            {
                result.Normalize();
            }

            return result;
        }

        public static bool TryExtractInitialRigState(
            Vector3 position,
            Quaternion rotation,
            out Vector2 focus,
            out float yaw,
            out float distance)
        {
            if (!IsFinite(position) || !IsFinite(rotation))
            {
                focus = default;
                yaw = default;
                distance = default;
                return false;
            }

            Vector3 forward = rotation * Vector3.forward;
            if (forward.y >= -1e-4f)
            {
                focus = default;
                yaw = default;
                distance = default;
                return false;
            }

            float t = -position.y / forward.y;
            if (!IsFinite(t) || t <= 0f)
            {
                focus = default;
                yaw = default;
                distance = default;
                return false;
            }

            Vector3 hit = position + forward * t;
            if (!IsFinite(hit))
            {
                focus = default;
                yaw = default;
                distance = default;
                return false;
            }

            focus = new Vector2(hit.x, hit.z);
            yaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
            distance = t;
            return true;
        }

        private Vector2 ClampFocus(Vector2 focus)
        {
            return new Vector2(
                Mathf.Clamp(focus.x, _boundsCenter.x - _boundsHalfSize.x, _boundsCenter.x + _boundsHalfSize.x),
                Mathf.Clamp(focus.y, _boundsCenter.y - _boundsHalfSize.y, _boundsCenter.y + _boundsHalfSize.y));
        }

        private float ClampDistance(float distance)
        {
            return Mathf.Clamp(distance, MinDistance, MaxDistance);
        }

        // Границы зума заданы в клетках: размер клетки масштабирует их вместе с миром.
        private float MinDistance => _config.MinDistance * _worldScale;

        private float MaxDistance => _config.MaxDistance * _worldScale;

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static bool IsFinite(Vector2 value)
        {
            return IsFinite(value.x) && IsFinite(value.y);
        }

        private static bool IsFinite(Vector3 value)
        {
            return IsFinite(value.x) && IsFinite(value.y) && IsFinite(value.z);
        }

        private static bool IsFinite(Quaternion value)
        {
            return IsFinite(value.x) && IsFinite(value.y) && IsFinite(value.z) && IsFinite(value.w);
        }
    }
}
