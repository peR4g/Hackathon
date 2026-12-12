using UnityEngine;

namespace Hackathon.CameraControl
{
    /// <summary>
    /// Classifies an RMB press into a click or a ground drag. Nothing moves until the cursor leaves the deadzone
    /// around the press point; the drag then starts from the current position, so the deadzone distance is never
    /// applied as movement.
    /// </summary>
    public sealed class CameraDragGesture
    {
        private Vector2 _pressPosition;
        private Vector2 _previousPosition;
        private bool _pressed;
        private bool _dragging;

        public bool IsPressed => _pressed;

        public bool IsDragging => _dragging;

        public void Press(Vector2 position)
        {
            _pressPosition = position;
            _previousPosition = position;
            _pressed = true;
            _dragging = false;
        }

        public void Release()
        {
            _pressed = false;
            _dragging = false;
        }

        public bool TryGetDragSegment(Vector2 currentPosition, float deadzonePixels, out Vector2 previous, out Vector2 current)
        {
            if (!_pressed ||
                float.IsNaN(currentPosition.x) || float.IsNaN(currentPosition.y) ||
                float.IsInfinity(currentPosition.x) || float.IsInfinity(currentPosition.y))
            {
                previous = default;
                current = default;
                return false;
            }

            if (!_dragging)
            {
                float threshold = Mathf.Max(0f, deadzonePixels);
                if ((currentPosition - _pressPosition).sqrMagnitude <= threshold * threshold)
                {
                    previous = default;
                    current = default;
                    return false;
                }

                _dragging = true;
                _previousPosition = currentPosition;
                previous = currentPosition;
                current = currentPosition;
                return true;
            }

            if (currentPosition == _previousPosition)
            {
                previous = default;
                current = default;
                return false;
            }

            previous = _previousPosition;
            current = currentPosition;
            _previousPosition = currentPosition;
            return true;
        }
    }
}
