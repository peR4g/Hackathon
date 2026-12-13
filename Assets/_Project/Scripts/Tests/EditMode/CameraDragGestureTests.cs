using Hackathon.CameraControl;
using NUnit.Framework;
using UnityEngine;

namespace Hackathon.Tests.EditMode
{
    public sealed class CameraDragGestureTests
    {
        [Test]
        public void TryGetDragSegment_WithoutPress_ReturnsFalse()
        {
            CameraDragGesture gesture = new CameraDragGesture();

            Assert.That(gesture.IsPressed, Is.False);
            Assert.That(gesture.IsDragging, Is.False);
            Assert.That(gesture.TryGetDragSegment(new Vector2(20f, 30f), 5f, out _, out _), Is.False);
        }

        [Test]
        public void TryGetDragSegment_InsideDeadzone_ReturnsFalse()
        {
            CameraDragGesture gesture = new CameraDragGesture();
            gesture.Press(new Vector2(100f, 100f));

            Assert.That(gesture.IsPressed, Is.True);
            Assert.That(gesture.TryGetDragSegment(new Vector2(103f, 100f), 5f, out _, out _), Is.False);
            Assert.That(gesture.TryGetDragSegment(new Vector2(105f, 100f), 5f, out _, out _), Is.False);
            Assert.That(gesture.IsDragging, Is.False);
        }

        [Test]
        public void TryGetDragSegment_CrossesDeadzone_StartsFromCurrentPositionWithoutJump()
        {
            CameraDragGesture gesture = new CameraDragGesture();
            gesture.Press(new Vector2(100f, 100f));

            Vector2 crossPosition = new Vector2(106f, 100f);
            bool moved = gesture.TryGetDragSegment(crossPosition, 5f, out Vector2 previous, out Vector2 current);

            Assert.That(moved, Is.True);
            Assert.That(gesture.IsDragging, Is.True);
            Assert.That(previous, Is.EqualTo(crossPosition));
            Assert.That(current, Is.EqualTo(crossPosition));
        }

        [Test]
        public void TryGetDragSegment_WhileDragging_ReturnsConsecutiveSegments()
        {
            CameraDragGesture gesture = new CameraDragGesture();
            gesture.Press(new Vector2(100f, 100f));

            Vector2 firstDragPosition = new Vector2(106f, 100f);
            Assert.That(gesture.TryGetDragSegment(firstDragPosition, 5f, out _, out _), Is.True);

            Assert.That(gesture.TryGetDragSegment(firstDragPosition, 5f, out _, out _), Is.False);

            Vector2 secondDragPosition = new Vector2(112f, 104f);
            Assert.That(
                gesture.TryGetDragSegment(secondDragPosition, 5f, out Vector2 prev1, out Vector2 curr1),
                Is.True);
            Assert.That(prev1, Is.EqualTo(firstDragPosition));
            Assert.That(curr1, Is.EqualTo(secondDragPosition));

            Vector2 thirdDragPosition = new Vector2(115f, 102f);
            Assert.That(
                gesture.TryGetDragSegment(thirdDragPosition, 5f, out Vector2 prev2, out Vector2 curr2),
                Is.True);
            Assert.That(prev2, Is.EqualTo(secondDragPosition));
            Assert.That(curr2, Is.EqualTo(thirdDragPosition));
        }

        [Test]
        public void Release_StopsDrag()
        {
            CameraDragGesture gesture = new CameraDragGesture();
            gesture.Press(new Vector2(100f, 100f));
            Assert.That(gesture.TryGetDragSegment(new Vector2(110f, 100f), 5f, out _, out _), Is.True);
            Assert.That(gesture.IsDragging, Is.True);

            gesture.Release();

            Assert.That(gesture.IsPressed, Is.False);
            Assert.That(gesture.IsDragging, Is.False);
            Assert.That(gesture.TryGetDragSegment(new Vector2(120f, 100f), 5f, out _, out _), Is.False);
        }

        [Test]
        public void Press_AfterRelease_TracksNewPressPosition()
        {
            CameraDragGesture gesture = new CameraDragGesture();
            gesture.Press(new Vector2(100f, 100f));
            Assert.That(gesture.TryGetDragSegment(new Vector2(110f, 100f), 5f, out _, out _), Is.True);
            gesture.Release();

            gesture.Press(new Vector2(300f, 300f));

            Assert.That(gesture.IsPressed, Is.True);
            Assert.That(gesture.IsDragging, Is.False);
            Assert.That(gesture.TryGetDragSegment(new Vector2(303f, 300f), 5f, out _, out _), Is.False);

            Vector2 newCrossPosition = new Vector2(306f, 300f);
            Assert.That(
                gesture.TryGetDragSegment(newCrossPosition, 5f, out Vector2 previous, out Vector2 current),
                Is.True);
            Assert.That(previous, Is.EqualTo(newCrossPosition));
            Assert.That(current, Is.EqualTo(newCrossPosition));
        }
    }
}
