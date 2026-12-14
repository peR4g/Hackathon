using Hackathon.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Hackathon.CameraControl
{
    /// <summary>Thin MonoBehaviour adapter feeding input into <see cref="CameraRig"/> and applying its pose.</summary>
    public sealed class CameraController : MonoBehaviour
    {
        private static readonly Plane GroundPlane = new Plane(Vector3.up, Vector3.zero);

        private Camera _targetCamera;
        private CameraConfig _config;
        private CameraRig _rig;
        private readonly CameraDragGesture _drag = new CameraDragGesture();
        private bool _orbiting;
        private bool _initialized;

        public void Initialize(Camera targetCamera, CameraConfig config, Rect worldBounds, float worldScale = 1f)
        {
            if (_initialized)
            {
                GameLog.Error(LogCategory.Input, $"{nameof(CameraController)} is already initialized.");
                return;
            }

            if (targetCamera == null)
            {
                GameLog.Error(LogCategory.Input, $"{nameof(CameraController)}: target camera is not assigned.");
                return;
            }

            if (config == null)
            {
                GameLog.Error(LogCategory.Input, $"{nameof(CameraController)}: {nameof(CameraConfig)} is not assigned.");
                return;
            }

            if (!config.TryValidate(out string configError))
            {
                GameLog.Error(LogCategory.Input, $"{nameof(CameraController)}: invalid {nameof(CameraConfig)}. {configError}");
                return;
            }

            if (!(worldScale > 0f) || float.IsNaN(worldScale) || float.IsInfinity(worldScale))
            {
                GameLog.Error(LogCategory.Input, $"{nameof(CameraController)}: world scale must be finite and positive (got {worldScale}).");
                return;
            }

            Transform cameraTransform = targetCamera.transform;
            if (!CameraRig.TryExtractInitialRigState(
                    cameraTransform.position,
                    cameraTransform.rotation,
                    out Vector2 focus,
                    out float yaw,
                    out float distance))
            {
                GameLog.Error(
                    LogCategory.Input,
                    $"{nameof(CameraController)}: initial camera pose must look down at the ground plane (Y = 0).");
                return;
            }

            if (float.IsNaN(worldBounds.x) || float.IsInfinity(worldBounds.x) ||
                float.IsNaN(worldBounds.y) || float.IsInfinity(worldBounds.y) ||
                float.IsNaN(worldBounds.width) || float.IsInfinity(worldBounds.width) ||
                float.IsNaN(worldBounds.height) || float.IsInfinity(worldBounds.height) ||
                worldBounds.width < 0f || worldBounds.height < 0f)
            {
                GameLog.Error(LogCategory.Input, $"{nameof(CameraController)}: invalid world bounds {worldBounds}.");
                return;
            }

            CameraRig rig = new CameraRig(config, worldBounds, focus, yaw, distance * worldScale, worldScale);
            _rig = rig;
            _targetCamera = targetCamera;
            _config = config;
            _drag.Release();
            _orbiting = false;

            CameraPose initialPose = _rig.CurrentPose;
            _targetCamera.transform.SetPositionAndRotation(initialPose.Position, initialPose.Rotation);
            _initialized = true;
        }

        public void Tick()
        {
            if (!_initialized || _targetCamera == null)
            {
                return;
            }

            bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            bool focused = Application.isFocused;
            Keyboard keyboard = Keyboard.current;
            Mouse mouse = Mouse.current;

            if (mouse == null || !focused)
            {
                _drag.Release();
                _orbiting = false;
            }
            else
            {
                ProcessMouseInput(mouse, overUi);
            }

            float deltaTime = Time.deltaTime;
            Vector2 pan = Vector2.zero;

            if (keyboard != null)
            {
                pan.x = (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f);
                pan.y = (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f);

                float yawInput = (keyboard.eKey.isPressed ? 1f : 0f) - (keyboard.qKey.isPressed ? 1f : 0f);
                float zoomInput = (keyboard.rKey.isPressed ? 1f : 0f) - (keyboard.fKey.isPressed ? 1f : 0f);
                _rig.AddYawInput(yawInput, deltaTime);
                _rig.AddZoomKeyInput(zoomInput, deltaTime);
            }

            if (mouse != null && _config.EdgeScrollEnabled && focused && !overUi && !_drag.IsPressed && !_orbiting)
            {
                Vector2 edge = CameraRig.ComputeEdgeScrollInput(
                    mouse.position.ReadValue(),
                    new Vector2(Screen.width, Screen.height),
                    _config.EdgeScrollBorderPixels);
                pan += edge * _config.EdgeScrollSpeedMultiplier;
            }

            pan = Vector2.ClampMagnitude(pan, 1f);
            _rig.AddPanInput(pan, deltaTime);

            CameraPose pose = _rig.Tick(deltaTime);
            _targetCamera.transform.SetPositionAndRotation(pose.Position, pose.Rotation);
        }

        public void Dispose()
        {
            _drag.Release();
            _orbiting = false;
            _rig = null;
            _targetCamera = null;
            _config = null;
            _initialized = false;
        }

        private void ProcessMouseInput(Mouse mouse, bool overUi)
        {
            Vector2 mousePosition = mouse.position.ReadValue();

            if (mouse.rightButton.wasPressedThisFrame && !overUi)
            {
                _drag.Press(mousePosition);
            }

            if (!mouse.rightButton.isPressed)
            {
                _drag.Release();
            }

            if (_drag.TryGetDragSegment(mousePosition, _config.DragDeadzonePixels, out Vector2 fromScreen, out Vector2 toScreen))
            {
                Ray fromRay = _targetCamera.ScreenPointToRay(fromScreen);
                Ray toRay = _targetCamera.ScreenPointToRay(toScreen);
                if (GroundPlane.Raycast(fromRay, out float fromEnter) &&
                    GroundPlane.Raycast(toRay, out float toEnter))
                {
                    Vector3 fromHit = fromRay.GetPoint(fromEnter);
                    Vector3 toHit = toRay.GetPoint(toEnter);
                    _rig.AddWorldPanDelta(new Vector2(fromHit.x - toHit.x, fromHit.z - toHit.z));
                }
            }

            if (mouse.middleButton.wasPressedThisFrame && !overUi)
            {
                _orbiting = true;
            }

            if (!mouse.middleButton.isPressed)
            {
                _orbiting = false;
            }

            if (mouse.middleButton.isPressed && (_orbiting || !overUi))
            {
                _rig.AddYawDeltaDegrees(mouse.delta.ReadValue().x * _config.MouseYawSensitivity);
            }

            float wheel = mouse.scroll.ReadValue().y;
            if (!overUi && Mathf.Abs(wheel) > 0.01f)
            {
                _rig.AddZoomWheelSteps(Mathf.Sign(wheel) * Mathf.Max(1f, Mathf.Round(Mathf.Abs(wheel))));
            }
        }
    }
}
