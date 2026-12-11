using Hackathon.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Hackathon.CameraControl
{
    /// <summary>Thin RTS camera controller: WASD pan, RMB drag, Q/E yaw, R/F + wheel dolly zoom. Keeps the pitch unchanged.</summary>
    public sealed class CameraController : MonoBehaviour
    {
        [SerializeField] private float _moveSpeed = 30f;
        [SerializeField] private float _yawSpeed = 90f;
        [SerializeField] private float _zoomSpeed = 40f;
        [SerializeField] private float _wheelZoomStep = 4f;
        [SerializeField] private float _dragSensitivity = 0.12f;
        [SerializeField] private float _minHeight = 25f;
        [SerializeField] private float _maxHeight = 200f;

        private Camera _targetCamera;
        private bool _initialized;
        private bool _dragging;
        private Vector2 _lastDragPosition;

        public void Initialize(Camera targetCamera)
        {
            if (_initialized)
            {
                GameLog.Error(LogCategory.Input, $"{nameof(CameraController)} is already initialized.");
                return;
            }

            if (targetCamera == null)
            {
                FailInitialize($"{nameof(CameraController)}: target camera is not assigned.");
                return;
            }

            if (!IsFiniteNonNegative(_moveSpeed) ||
                !IsFiniteNonNegative(_yawSpeed) ||
                !IsFiniteNonNegative(_zoomSpeed) ||
                !IsFiniteNonNegative(_wheelZoomStep) ||
                !IsFiniteNonNegative(_dragSensitivity) ||
                !IsFinitePositive(_minHeight) ||
                !IsFinitePositive(_maxHeight) ||
                _maxHeight < _minHeight)
            {
                FailInitialize($"{nameof(CameraController)}: speed/drag values must be finite and non-negative, heights positive, maxHeight >= minHeight.");
                return;
            }

            _targetCamera = targetCamera;
            _initialized = true;
        }

        public void Tick()
        {
            if (!_initialized)
            {
                return;
            }

            float deltaTime = Time.deltaTime;
            if (deltaTime <= 0f)
            {
                return;
            }

            Keyboard keyboard = Keyboard.current;
            Mouse mouse = Mouse.current;

            ApplyYaw(keyboard, deltaTime);
            ApplyMovement(keyboard, deltaTime);
            ApplyZoom(keyboard, mouse, deltaTime);
            ApplyDrag(mouse);
        }

        private void ApplyMovement(Keyboard keyboard, float deltaTime)
        {
            if (keyboard == null)
            {
                return;
            }

            float horizontal = (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f);
            float vertical = (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f);
            if (horizontal == 0f && vertical == 0f)
            {
                return;
            }

            Transform cameraTransform = _targetCamera.transform;
            Vector3 forward = Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up);
            Vector3 right = Vector3.ProjectOnPlane(cameraTransform.right, Vector3.up);
            if (forward.sqrMagnitude < 1e-6f)
            {
                forward = Vector3.forward;
            }
            else
            {
                forward.Normalize();
            }

            if (right.sqrMagnitude < 1e-6f)
            {
                right = Vector3.right;
            }
            else
            {
                right.Normalize();
            }

            Vector3 movement = forward * vertical + right * horizontal;
            if (movement.sqrMagnitude > 1f)
            {
                movement.Normalize();
            }

            cameraTransform.position += movement * (_moveSpeed * deltaTime);
        }

        private void ApplyYaw(Keyboard keyboard, float deltaTime)
        {
            if (keyboard == null)
            {
                return;
            }

            float yaw = (keyboard.eKey.isPressed ? 1f : 0f) - (keyboard.qKey.isPressed ? 1f : 0f);
            if (yaw != 0f)
            {
                _targetCamera.transform.Rotate(0f, yaw * (_yawSpeed * deltaTime), 0f, Space.World);
            }
        }

        private void ApplyZoom(Keyboard keyboard, Mouse mouse, float deltaTime)
        {
            float zoomInput = 0f;
            if (keyboard != null)
            {
                zoomInput = (keyboard.rKey.isPressed ? 1f : 0f) - (keyboard.fKey.isPressed ? 1f : 0f);
            }

            float zoomDelta = zoomInput * (_zoomSpeed * deltaTime);
            if (mouse != null)
            {
                float wheel = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(wheel) > 0.01f)
                {
                    zoomDelta += Mathf.Sign(wheel) * _wheelZoomStep;
                }
            }

            if (zoomDelta == 0f)
            {
                return;
            }

            Transform cameraTransform = _targetCamera.transform;
            Vector3 forward = cameraTransform.forward;
            if (forward.y >= 0f)
            {
                return;
            }

            float minDelta = (_minHeight - cameraTransform.position.y) / forward.y;
            float maxDelta = (_maxHeight - cameraTransform.position.y) / forward.y;
            zoomDelta = Mathf.Clamp(zoomDelta, maxDelta, minDelta);
            cameraTransform.position += forward * zoomDelta;
        }

        private void ApplyDrag(Mouse mouse)
        {
            if (mouse == null)
            {
                _dragging = false;
                return;
            }

            if (mouse.rightButton.wasPressedThisFrame)
            {
                _dragging = true;
                _lastDragPosition = mouse.position.ReadValue();
            }

            if (!_dragging)
            {
                return;
            }

            if (mouse.rightButton.wasReleasedThisFrame)
            {
                _dragging = false;
                return;
            }

            Vector2 currentPosition = mouse.position.ReadValue();
            Vector2 delta = currentPosition - _lastDragPosition;
            _lastDragPosition = currentPosition;
            if (delta.sqrMagnitude < 1e-4f)
            {
                return;
            }

            Transform cameraTransform = _targetCamera.transform;
            Vector3 forward = Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up);
            Vector3 right = Vector3.ProjectOnPlane(cameraTransform.right, Vector3.up);
            if (forward.sqrMagnitude < 1e-6f)
            {
                forward = Vector3.forward;
            }
            else
            {
                forward.Normalize();
            }

            if (right.sqrMagnitude < 1e-6f)
            {
                right = Vector3.right;
            }
            else
            {
                right.Normalize();
            }

            Vector3 movement = -(right * delta.x + forward * delta.y) * _dragSensitivity;
            cameraTransform.position += movement;
        }

        private void FailInitialize(string message)
        {
            GameLog.Error(LogCategory.Input, message);
            _initialized = false;
        }

        private static bool IsFiniteNonNegative(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value) && value >= 0f;
        }

        private static bool IsFinitePositive(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value) && value > 0f;
        }
    }
}
