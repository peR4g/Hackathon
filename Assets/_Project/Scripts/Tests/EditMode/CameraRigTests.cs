using System;
using System.Collections.Generic;
using Hackathon.CameraControl;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Hackathon.Tests.EditMode
{
    public sealed class CameraRigTests
    {
        private static readonly Rect DefaultBounds = new Rect(-50f, -50f, 100f, 100f);

        private readonly List<CameraConfig> _createdConfigs = new List<CameraConfig>();

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < _createdConfigs.Count; i++)
            {
                CameraConfig config = _createdConfigs[i];
                if (config != null)
                {
                    UnityEngine.Object.DestroyImmediate(config);
                }
            }

            _createdConfigs.Clear();
        }

        // ---------- Constructor ----------

        [Test]
        public void Constructor_RejectsMissingConfig()
        {
            ArgumentNullException exception = Assert.Throws<ArgumentNullException>(
                () => new CameraRig(null, DefaultBounds, Vector2.zero, 0f, 50f));

            Assert.That(exception.ParamName, Is.EqualTo("config"));
        }

        [Test]
        public void Constructor_RejectsInvalidConfig()
        {
            CameraConfig invalid = CreateConfig(minMoveSpeed: 0f);

            ArgumentException exception = Assert.Throws<ArgumentException>(
                () => new CameraRig(invalid, DefaultBounds, Vector2.zero, 0f, 50f));

            Assert.That(exception.ParamName, Is.EqualTo("config"));
        }

        [TestCase(-1f, 10f, 0f, 0f)]
        [TestCase(10f, -1f, 0f, 0f)]
        [TestCase(10f, 10f, float.NaN, 0f)]
        [TestCase(10f, 10f, 0f, float.PositiveInfinity)]
        public void Constructor_RejectsInvalidWorldBounds(float width, float height, float xMin, float yMin)
        {
            CameraConfig config = CreateConfig();
            Rect badBounds = new Rect(xMin, yMin, width, height);

            ArgumentException exception = Assert.Throws<ArgumentException>(
                () => new CameraRig(config, badBounds, Vector2.zero, 0f, 50f));

            Assert.That(exception.ParamName, Is.EqualTo("worldBounds"));
        }

        [Test]
        public void Constructor_RejectsNonFiniteFocus()
        {
            CameraConfig config = CreateConfig();

            ArgumentException nanException = Assert.Throws<ArgumentException>(
                () => new CameraRig(config, DefaultBounds, new Vector2(float.NaN, 0f), 0f, 50f));
            Assert.That(nanException.ParamName, Is.EqualTo("initialFocus"));

            ArgumentException infException = Assert.Throws<ArgumentException>(
                () => new CameraRig(config, DefaultBounds, new Vector2(0f, float.PositiveInfinity), 0f, 50f));
            Assert.That(infException.ParamName, Is.EqualTo("initialFocus"));
        }

        [Test]
        public void Constructor_RejectsNonFiniteYaw()
        {
            CameraConfig config = CreateConfig();

            ArgumentException nanException = Assert.Throws<ArgumentException>(
                () => new CameraRig(config, DefaultBounds, Vector2.zero, float.NaN, 50f));
            Assert.That(nanException.ParamName, Is.EqualTo("initialYaw"));

            ArgumentException infException = Assert.Throws<ArgumentException>(
                () => new CameraRig(config, DefaultBounds, Vector2.zero, float.NegativeInfinity, 50f));
            Assert.That(infException.ParamName, Is.EqualTo("initialYaw"));
        }

        [Test]
        public void Constructor_RejectsNonFiniteDistance()
        {
            CameraConfig config = CreateConfig();

            ArgumentException nanException = Assert.Throws<ArgumentException>(
                () => new CameraRig(config, DefaultBounds, Vector2.zero, 0f, float.NaN));
            Assert.That(nanException.ParamName, Is.EqualTo("initialDistance"));

            ArgumentException infException = Assert.Throws<ArgumentException>(
                () => new CameraRig(config, DefaultBounds, Vector2.zero, 0f, float.PositiveInfinity));
            Assert.That(infException.ParamName, Is.EqualTo("initialDistance"));
        }

        [Test]
        public void Constructor_ClampsInitialFocusAndDistance()
        {
            CameraConfig config = CreateConfig();
            CameraRig rigLow = CreateRig(
                config,
                DefaultBounds,
                new Vector2(-200f, 200f),
                15f,
                5f);

            Assert.That(rigLow.Focus, Is.EqualTo(new Vector2(-50f, 50f)));
            Assert.That(rigLow.TargetFocus, Is.EqualTo(new Vector2(-50f, 50f)));
            Assert.That(rigLow.Distance, Is.EqualTo(config.MinDistance));
            Assert.That(rigLow.TargetDistance, Is.EqualTo(config.MinDistance));

            CameraRig rigHigh = CreateRig(
                config,
                DefaultBounds,
                new Vector2(200f, -200f),
                15f,
                500f);

            Assert.That(rigHigh.Focus, Is.EqualTo(new Vector2(50f, -50f)));
            Assert.That(rigHigh.TargetFocus, Is.EqualTo(new Vector2(50f, -50f)));
            Assert.That(rigHigh.Distance, Is.EqualTo(config.MaxDistance));
            Assert.That(rigHigh.TargetDistance, Is.EqualTo(config.MaxDistance));
        }

        [Test]
        public void Constructor_StartsSettled()
        {
            CameraConfig config = CreateConfig();
            CameraRig rig = CreateRig(config, DefaultBounds, new Vector2(10f, -20f), 35f, 100f);
            CameraPose initialPose = rig.CurrentPose;

            Assert.That(rig.Focus, Is.EqualTo(rig.TargetFocus));
            Assert.That(rig.Yaw, Is.EqualTo(rig.TargetYaw));
            Assert.That(rig.Distance, Is.EqualTo(rig.TargetDistance));

            CameraPose afterTick = rig.Tick(0.05f);
            Assert.That(afterTick.Position, Is.EqualTo(initialPose.Position));
            Assert.That(afterTick.Rotation, Is.EqualTo(initialPose.Rotation));
        }

        // ---------- Orbit and pitch ----------

        [Test]
        public void AddYawDeltaDegrees_KeepsFocusFixedAndMovesCameraOnOrbit()
        {
            CameraConfig config = CreateConfig();
            CameraRig rig = CreateRig(config, DefaultBounds, new Vector2(5f, -5f), 0f, 100f);
            Vector3 startPos = rig.CurrentPose.Position;

            rig.AddYawDeltaDegrees(90f);
            Settle(rig);

            Assert.That(rig.Focus, Is.EqualTo(new Vector2(5f, -5f)));
            Assert.That(rig.Yaw, Is.EqualTo(90f).Within(1e-3f));

            Vector3 focus3D = new Vector3(rig.Focus.x, 0f, rig.Focus.y);
            Assert.That(Vector3.Distance(rig.CurrentPose.Position, focus3D), Is.EqualTo(rig.Distance).Within(1e-3f));
            Assert.That(Vector3.Distance(rig.CurrentPose.Position, startPos), Is.GreaterThan(10f));
        }

        [Test]
        public void AddYawInput_UsesYawKeySpeed()
        {
            CameraConfig config = CreateConfig();
            CameraRig rig = CreateRig(config, DefaultBounds, Vector2.zero, 0f, 100f);

            rig.AddYawInput(1f, 0.5f);

            Assert.That(rig.TargetYaw, Is.EqualTo(config.YawKeySpeed * 0.5f).Within(1e-4f));
        }

        [Test]
        public void Yaw_IsNotWrapped_SoSeamNeedsNoSpecialPath()
        {
            CameraConfig config = CreateConfig();
            CameraRig rig = CreateRig(config, DefaultBounds, Vector2.zero, 170f, 100f);

            rig.AddYawDeltaDegrees(30f);
            Assert.That(rig.TargetYaw, Is.EqualTo(200f).Within(1e-4f));

            Settle(rig);
            Assert.That(rig.Yaw, Is.EqualTo(200f).Within(1e-3f));

            rig.AddYawDeltaDegrees(-400f);
            Assert.That(rig.TargetYaw, Is.EqualTo(-200f).Within(1e-4f));

            Settle(rig);
            Assert.That(rig.Yaw, Is.EqualTo(-200f).Within(1e-3f));
        }

        [TestCase(0f)]
        [TestCase(-1f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        public void Constructor_RejectsInvalidWorldScale(float worldScale)
        {
            CameraConfig config = CreateConfig();

            ArgumentOutOfRangeException exception = Assert.Throws<ArgumentOutOfRangeException>(
                () => new CameraRig(config, DefaultBounds, Vector2.zero, 0f, 50f, worldScale));

            Assert.That(exception.ParamName, Is.EqualTo("worldScale"));
        }

        [Test]
        public void WorldScale_ScalesDistanceLimitsAndStartDistance()
        {
            CameraConfig config = CreateConfig();

            CameraRig zoomedIn = CreateRig(config, DefaultBounds, Vector2.zero, 0f, 1f, worldScale: 2f);
            CameraRig zoomedOut = CreateRig(config, DefaultBounds, Vector2.zero, 0f, 10_000f, worldScale: 2f);

            Assert.That(zoomedIn.Distance, Is.EqualTo(config.MinDistance * 2f).Within(1e-4f));
            Assert.That(zoomedOut.Distance, Is.EqualTo(config.MaxDistance * 2f).Within(1e-4f));
        }

        [Test]
        public void WorldScale_KeepsPitchAtTheSameRelativeZoom()
        {
            CameraConfig config = CreateConfig();

            CameraRig nearRig = CreateRig(config, DefaultBounds, Vector2.zero, 0f, config.MinDistance * 2f, worldScale: 2f);
            CameraRig farRig = CreateRig(config, DefaultBounds, Vector2.zero, 0f, config.MaxDistance * 2f, worldScale: 2f);

            Assert.That(nearRig.PitchDegrees, Is.EqualTo(config.MinPitchDegrees).Within(1e-4f));
            Assert.That(farRig.PitchDegrees, Is.EqualTo(config.MaxPitchDegrees).Within(1e-4f));
        }

        [Test]
        public void WorldScale_ScalesPanSpeed()
        {
            CameraConfig config = CreateConfig();
            CameraRig oneCell = CreateRig(config, DefaultBounds, Vector2.zero, 0f, config.MinDistance);
            CameraRig twoCells = CreateRig(config, DefaultBounds, Vector2.zero, 0f, config.MinDistance, worldScale: 2f);

            oneCell.AddPanInput(Vector2.up, 0.5f);
            twoCells.AddPanInput(Vector2.up, 0.5f);

            float oneShift = (oneCell.TargetFocus - Vector2.zero).magnitude;
            float twoShift = (twoCells.TargetFocus - Vector2.zero).magnitude;
            Assert.That(oneShift, Is.GreaterThan(0f));
            Assert.That(twoShift, Is.EqualTo(oneShift * 2f).Within(1e-4f), "Panning covers twice the world on a double cell.");
        }

        [Test]
        public void Pitch_IsMinPitchAtMinDistanceAndMaxPitchAtMaxDistance()
        {
            CameraConfig config = CreateConfig();

            CameraRig nearRig = CreateRig(config, DefaultBounds, Vector2.zero, 0f, config.MinDistance);
            Assert.That(nearRig.PitchDegrees, Is.EqualTo(config.MinPitchDegrees).Within(1e-4f));

            CameraRig farRig = CreateRig(config, DefaultBounds, Vector2.zero, 0f, config.MaxDistance);
            Assert.That(farRig.PitchDegrees, Is.EqualTo(config.MaxPitchDegrees).Within(1e-4f));
        }

        [Test]
        public void Pitch_InterpolatesLinearlyWithDistance()
        {
            CameraConfig config = CreateConfig();
            float midDistance = (config.MinDistance + config.MaxDistance) * 0.5f;
            float expectedPitch = (config.MinPitchDegrees + config.MaxPitchDegrees) * 0.5f;

            CameraRig rig = CreateRig(config, DefaultBounds, Vector2.zero, 0f, midDistance);

            Assert.That(rig.PitchDegrees, Is.EqualTo(expectedPitch).Within(1e-4f));
        }

        [Test]
        public void Pitch_FollowsCurrentDistanceNotTarget()
        {
            CameraConfig config = CreateConfig();
            CameraRig rig = CreateRig(config, DefaultBounds, Vector2.zero, 0f, config.MinDistance);
            float initialPitch = rig.PitchDegrees;

            rig.AddZoomWheelSteps(-5f);

            Assert.That(rig.TargetDistance, Is.GreaterThan(rig.Distance));
            Assert.That(rig.PitchDegrees, Is.EqualTo(initialPitch).Within(1e-4f));

            rig.Tick(0.05f);
            Assert.That(rig.PitchDegrees, Is.GreaterThan(initialPitch));
        }

        [Test]
        public void CurrentPose_LooksAtFocusFromTheOrbit()
        {
            CameraConfig config = CreateConfig();
            CameraRig rig = CreateRig(config, DefaultBounds, new Vector2(12f, -8f), 0f, 100f);

            CameraPose pose = rig.CurrentPose;
            Vector3 focus3D = new Vector3(12f, 0f, -8f);
            Vector3 toFocus = (focus3D - pose.Position).normalized;
            Vector3 forward = pose.Rotation * Vector3.forward;

            Assert.That(Vector3.Distance(pose.Position, focus3D), Is.EqualTo(100f).Within(1e-3f));
            Assert.That(Vector3.Dot(forward, toFocus), Is.EqualTo(1f).Within(1e-5f));
            Assert.That(pose.Position.z, Is.LessThan(focus3D.z));
        }

        // ---------- Zoom ----------

        [Test]
        public void AddZoomWheelSteps_ScalesDistanceByStepFraction()
        {
            CameraConfig config = CreateConfig();
            CameraRig rig = CreateRig(config, DefaultBounds, Vector2.zero, 0f, 100f);

            rig.AddZoomWheelSteps(2f);

            float expected = 100f * Mathf.Pow(1f - config.WheelZoomStepFraction, 2f);
            Assert.That(rig.TargetDistance, Is.EqualTo(expected).Within(1e-4f));
        }

        [Test]
        public void AddZoomKeyInput_ScalesDistanceExponentially()
        {
            CameraConfig config = CreateConfig();
            CameraRig rig = CreateRig(config, DefaultBounds, Vector2.zero, 0f, 100f);

            rig.AddZoomKeyInput(1f, 0.5f);

            float expected = 100f * Mathf.Exp(-1f * config.ZoomKeySpeedFraction * 0.5f);
            Assert.That(rig.TargetDistance, Is.EqualTo(expected).Within(1e-4f));
        }

        [Test]
        public void Zoom_ClampsToDistanceRange()
        {
            CameraConfig config = CreateConfig();
            CameraRig rig = CreateRig(config, DefaultBounds, Vector2.zero, 0f, 100f);

            rig.AddZoomWheelSteps(50f);
            Assert.That(rig.TargetDistance, Is.EqualTo(config.MinDistance));

            rig.AddZoomWheelSteps(-100f);
            Assert.That(rig.TargetDistance, Is.EqualTo(config.MaxDistance));
        }

        // ---------- Smoothing ----------

        [Test]
        public void Tick_ConvergesExponentiallyToTargets()
        {
            CameraConfig config = CreateConfig();
            CameraRig rig = CreateRig(config, DefaultBounds, Vector2.zero, 0f, 100f);

            rig.AddPanInput(Vector2.right, 1f);
            rig.AddYawDeltaDegrees(20f);
            rig.AddZoomWheelSteps(1f);

            Vector2 targetFocus = rig.TargetFocus;
            float targetYaw = rig.TargetYaw;
            float targetDistance = rig.TargetDistance;

            const float dt = 0.05f;
            rig.Tick(dt);

            float expectedFocusX = Mathf.Lerp(0f, targetFocus.x, 1f - Mathf.Exp(-config.MoveSmoothSharpness * dt));
            float expectedYaw = Mathf.Lerp(0f, targetYaw, 1f - Mathf.Exp(-config.YawSmoothSharpness * dt));
            float expectedDistance = Mathf.Lerp(100f, targetDistance, 1f - Mathf.Exp(-config.ZoomSmoothSharpness * dt));

            Assert.That(rig.Focus.x, Is.EqualTo(expectedFocusX).Within(1e-4f));
            Assert.That(rig.Yaw, Is.EqualTo(expectedYaw).Within(1e-4f));
            Assert.That(rig.Distance, Is.EqualTo(expectedDistance).Within(1e-4f));
        }

        [Test]
        public void Tick_CapsDeltaTimeAtPointOneSecond()
        {
            CameraConfig config = CreateConfig();
            CameraRig cappedRig = CreateRig(config, DefaultBounds, Vector2.zero, 0f, 100f);
            CameraRig referenceRig = CreateRig(config, DefaultBounds, Vector2.zero, 0f, 100f);

            cappedRig.AddPanInput(Vector2.right, 1f);
            cappedRig.AddYawDeltaDegrees(20f);
            cappedRig.AddZoomWheelSteps(1f);

            referenceRig.AddPanInput(Vector2.right, 1f);
            referenceRig.AddYawDeltaDegrees(20f);
            referenceRig.AddZoomWheelSteps(1f);

            cappedRig.Tick(1.0f);
            referenceRig.Tick(0.1f);

            Assert.That(cappedRig.Focus.x, Is.EqualTo(referenceRig.Focus.x).Within(1e-5f));
            Assert.That(cappedRig.Yaw, Is.EqualTo(referenceRig.Yaw).Within(1e-5f));
            Assert.That(cappedRig.Distance, Is.EqualTo(referenceRig.Distance).Within(1e-5f));
        }

        [TestCase(0f)]
        [TestCase(-1f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        public void Tick_IgnoresBadDeltaTime(float deltaTime)
        {
            CameraConfig config = CreateConfig();
            CameraRig rig = CreateRig(config, DefaultBounds, Vector2.zero, 0f, 100f);
            rig.AddPanInput(Vector2.right, 1f);
            rig.AddYawDeltaDegrees(20f);
            rig.AddZoomWheelSteps(1f);

            CameraPose before = rig.CurrentPose;
            CameraPose result = rig.Tick(deltaTime);

            Assert.That(rig.Focus, Is.EqualTo(Vector2.zero));
            Assert.That(rig.Yaw, Is.EqualTo(0f));
            Assert.That(rig.Distance, Is.EqualTo(100f));
            Assert.That(result.Position, Is.EqualTo(before.Position));
            Assert.That(result.Rotation, Is.EqualTo(before.Rotation));
        }

        [Test]
        public void Tick_WithoutInput_KeepsPoseStable()
        {
            CameraConfig config = CreateConfig();
            CameraRig rig = CreateRig(config, DefaultBounds, new Vector2(4f, 6f), 45f, 90f);
            CameraPose initialPose = rig.CurrentPose;

            for (int i = 0; i < 10; i++)
            {
                CameraPose pose = rig.Tick(0.05f);
                Assert.That(pose.Position, Is.EqualTo(initialPose.Position));
                Assert.That(pose.Rotation, Is.EqualTo(initialPose.Rotation));
            }
        }

        // ---------- Pan ----------

        [Test]
        public void AddPanInput_MovesTargetFocusAlongCameraAxes()
        {
            CameraConfig config = CreateConfig();
            CameraRig rigYawZero = CreateRig(config, DefaultBounds, Vector2.zero, 0f, config.MinDistance);

            rigYawZero.AddPanInput(Vector2.up, 1f);
            Assert.That(rigYawZero.Focus, Is.EqualTo(Vector2.zero));
            Assert.That(rigYawZero.TargetFocus.x, Is.EqualTo(0f).Within(1e-4f));
            Assert.That(rigYawZero.TargetFocus.y, Is.EqualTo(config.MinMoveSpeed).Within(1e-4f));

            CameraRig rigYaw90 = CreateRig(config, DefaultBounds, Vector2.zero, 90f, config.MinDistance);
            rigYaw90.AddPanInput(Vector2.up, 1f);
            Assert.That(rigYaw90.TargetFocus.x, Is.EqualTo(config.MinMoveSpeed).Within(1e-4f));
            Assert.That(rigYaw90.TargetFocus.y, Is.EqualTo(0f).Within(1e-4f));
        }

        [Test]
        public void AddPanInput_ScalesSpeedWithZoom()
        {
            CameraConfig config = CreateConfig();
            float midDistance = (config.MinDistance + config.MaxDistance) * 0.5f;
            float midSpeed = (config.MinMoveSpeed + config.MaxMoveSpeed) * 0.5f;

            Rect wideBounds = new Rect(-500f, -500f, 1000f, 1000f);
            CameraRig nearRig = CreateRig(config, wideBounds, Vector2.zero, 0f, config.MinDistance);
            CameraRig midRig = CreateRig(config, wideBounds, Vector2.zero, 0f, midDistance);
            CameraRig farRig = CreateRig(config, wideBounds, Vector2.zero, 0f, config.MaxDistance);

            nearRig.AddPanInput(Vector2.right, 1f);
            midRig.AddPanInput(Vector2.right, 1f);
            farRig.AddPanInput(Vector2.right, 1f);

            Assert.That(nearRig.TargetFocus.x, Is.EqualTo(config.MinMoveSpeed).Within(1e-4f));
            Assert.That(midRig.TargetFocus.x, Is.EqualTo(midSpeed).Within(1e-3f));
            Assert.That(farRig.TargetFocus.x, Is.EqualTo(config.MaxMoveSpeed).Within(1e-4f));
        }

        [Test]
        public void AddPanInput_ClampsInputLengthToOne()
        {
            CameraConfig config = CreateConfig();
            CameraRig rig = CreateRig(config, DefaultBounds, Vector2.zero, 0f, config.MinDistance);

            rig.AddPanInput(new Vector2(1f, 1f), 1f);

            Assert.That(rig.TargetFocus.magnitude, Is.EqualTo(config.MinMoveSpeed).Within(1e-4f));
        }

        [Test]
        public void AddPanInput_ClampsTargetFocusToBounds()
        {
            CameraConfig config = CreateConfig();
            CameraRig rig = CreateRig(config, DefaultBounds, new Vector2(45f, 45f), 0f, config.MaxDistance);

            rig.AddPanInput(new Vector2(1f, 1f), 1f);

            Assert.That(rig.TargetFocus.x, Is.EqualTo(50f));
            Assert.That(rig.TargetFocus.y, Is.EqualTo(50f));
        }

        [Test]
        public void AddWorldPanDelta_MovesFocusAndTargetFocusTogether()
        {
            CameraConfig config = CreateConfig();
            CameraRig rig = CreateRig(config, DefaultBounds, new Vector2(10f, 10f), 0f, 100f);

            rig.AddWorldPanDelta(new Vector2(6f, -4f));

            Assert.That(rig.Focus, Is.EqualTo(new Vector2(16f, 6f)));
            Assert.That(rig.TargetFocus, Is.EqualTo(new Vector2(16f, 6f)));
        }

        [Test]
        public void AddWorldPanDelta_IsPureTranslationOfThePose()
        {
            CameraConfig config = CreateConfig();
            CameraRig rig = CreateRig(config, DefaultBounds, new Vector2(0f, 0f), 35f, 100f);
            CameraPose before = rig.CurrentPose;
            Vector2 delta = new Vector2(7f, -3f);

            rig.AddWorldPanDelta(delta);
            CameraPose after = rig.CurrentPose;

            Assert.That(after.Rotation, Is.EqualTo(before.Rotation));
            Assert.That(after.Position - before.Position, Is.EqualTo(new Vector3(delta.x, 0f, delta.y)));
        }

        [Test]
        public void AddWorldPanDelta_DoesNotConsumePendingPanSmoothing()
        {
            CameraConfig config = CreateConfig();
            CameraRig rig = CreateRig(config, DefaultBounds, Vector2.zero, 0f, config.MinDistance);

            rig.AddPanInput(Vector2.right, 1f);
            Vector2 pendingOffset = rig.TargetFocus - rig.Focus;

            rig.AddWorldPanDelta(new Vector2(0f, 5f));

            Assert.That(rig.Focus, Is.EqualTo(new Vector2(0f, 5f)));
            Assert.That(rig.TargetFocus - rig.Focus, Is.EqualTo(pendingOffset));
        }

        [Test]
        public void AddWorldPanDelta_ClampsFocusAndTargetFocusToBounds()
        {
            CameraConfig config = CreateConfig();
            CameraRig rig = CreateRig(config, DefaultBounds, new Vector2(40f, -40f), 0f, 100f);

            rig.AddWorldPanDelta(new Vector2(30f, -30f));

            Assert.That(rig.Focus, Is.EqualTo(new Vector2(50f, -50f)));
            Assert.That(rig.TargetFocus, Is.EqualTo(new Vector2(50f, -50f)));
        }

        [Test]
        public void BoundsMargin_Positive_ExtendsFocusRange()
        {
            CameraConfig config = CreateConfig(boundsMargin: 10f);
            CameraRig rig = CreateRig(config, DefaultBounds, new Vector2(55f, -55f), 0f, 100f);

            Assert.That(rig.Focus, Is.EqualTo(new Vector2(55f, -55f)));

            rig.AddWorldPanDelta(new Vector2(20f, -20f));

            Assert.That(rig.Focus, Is.EqualTo(new Vector2(60f, -60f)));
        }

        [Test]
        public void BoundsMargin_LargerThanHalfMap_CollapsesFocusToCentre()
        {
            CameraConfig config = CreateConfig(boundsMargin: -60f);
            CameraRig rig = CreateRig(config, DefaultBounds, new Vector2(25f, -25f), 0f, 100f);

            Assert.That(rig.Focus, Is.EqualTo(Vector2.zero));
            Assert.That(rig.TargetFocus, Is.EqualTo(Vector2.zero));

            rig.AddWorldPanDelta(new Vector2(15f, 15f));
            Assert.That(rig.Focus, Is.EqualTo(Vector2.zero));
            Assert.That(rig.TargetFocus, Is.EqualTo(Vector2.zero));
        }

        // ---------- Input ----------

        [Test]
        public void Mutators_IgnoreNonFiniteInput()
        {
            CameraConfig config = CreateConfig();
            CameraRig rig = CreateRig(config, DefaultBounds, new Vector2(3f, -4f), 25f, 80f);

            rig.AddPanInput(new Vector2(float.NaN, 0f), 0.1f);
            rig.AddPanInput(Vector2.one, float.PositiveInfinity);
            rig.AddPanInput(Vector2.one, 0f);
            rig.AddPanInput(Vector2.one, -0.5f);
            rig.AddWorldPanDelta(new Vector2(float.NegativeInfinity, 1f));
            rig.AddYawInput(float.NaN, 0.1f);
            rig.AddYawInput(1f, float.NaN);
            rig.AddYawInput(1f, 0f);
            rig.AddYawDeltaDegrees(float.PositiveInfinity);
            rig.AddZoomKeyInput(float.NaN, 0.1f);
            rig.AddZoomKeyInput(1f, -1f);
            rig.AddZoomWheelSteps(float.NaN);
            rig.AddZoomWheelSteps(float.NegativeInfinity);

            Assert.That(rig.Focus, Is.EqualTo(new Vector2(3f, -4f)));
            Assert.That(rig.TargetFocus, Is.EqualTo(new Vector2(3f, -4f)));
            Assert.That(rig.Yaw, Is.EqualTo(25f));
            Assert.That(rig.TargetYaw, Is.EqualTo(25f));
            Assert.That(rig.Distance, Is.EqualTo(80f));
            Assert.That(rig.TargetDistance, Is.EqualTo(80f));
        }

        // ---------- Edge scroll ----------

        [TestCase(-1f, 50f)]
        [TestCase(201f, 50f)]
        [TestCase(50f, -1f)]
        [TestCase(50f, 101f)]
        public void ComputeEdgeScrollInput_OutsideScreen_ReturnsZero(float x, float y)
        {
            Vector2 result = CameraRig.ComputeEdgeScrollInput(
                new Vector2(x, y),
                new Vector2(200f, 100f),
                16f);

            Assert.That(result, Is.EqualTo(Vector2.zero));
        }

        [Test]
        public void ComputeEdgeScrollInput_CentreAndInnerEdgeOfBorder_ReturnsZero()
        {
            Vector2 screen = new Vector2(200f, 100f);
            const float border = 16f;

            Assert.That(CameraRig.ComputeEdgeScrollInput(new Vector2(100f, 50f), screen, border), Is.EqualTo(Vector2.zero));
            Assert.That(CameraRig.ComputeEdgeScrollInput(new Vector2(16f, 50f), screen, border), Is.EqualTo(Vector2.zero));
            Assert.That(CameraRig.ComputeEdgeScrollInput(new Vector2(184f, 50f), screen, border), Is.EqualTo(Vector2.zero));
            Assert.That(CameraRig.ComputeEdgeScrollInput(new Vector2(100f, 16f), screen, border), Is.EqualTo(Vector2.zero));
            Assert.That(CameraRig.ComputeEdgeScrollInput(new Vector2(100f, 84f), screen, border), Is.EqualTo(Vector2.zero));
        }

        [Test]
        public void ComputeEdgeScrollInput_MiddleOfEachEdge_ReturnsUnitAxisVector()
        {
            Vector2 screen = new Vector2(200f, 100f);
            const float border = 16f;

            Assert.That(CameraRig.ComputeEdgeScrollInput(new Vector2(0f, 50f), screen, border), Is.EqualTo(Vector2.left));
            Assert.That(CameraRig.ComputeEdgeScrollInput(new Vector2(200f, 50f), screen, border), Is.EqualTo(Vector2.right));
            Assert.That(CameraRig.ComputeEdgeScrollInput(new Vector2(100f, 0f), screen, border), Is.EqualTo(Vector2.down));
            Assert.That(CameraRig.ComputeEdgeScrollInput(new Vector2(100f, 100f), screen, border), Is.EqualTo(Vector2.up));
        }

        [Test]
        public void ComputeEdgeScrollInput_RampsLinearlyInsideBorder()
        {
            Vector2 screen = new Vector2(200f, 100f);
            const float border = 16f;

            Vector2 leftHalf = CameraRig.ComputeEdgeScrollInput(new Vector2(8f, 50f), screen, border);
            Vector2 rightQuarter = CameraRig.ComputeEdgeScrollInput(new Vector2(196f, 50f), screen, border);
            Vector2 topHalf = CameraRig.ComputeEdgeScrollInput(new Vector2(100f, 92f), screen, border);

            Assert.That(leftHalf.x, Is.EqualTo(-0.5f).Within(1e-4f));
            Assert.That(leftHalf.y, Is.EqualTo(0f).Within(1e-4f));
            Assert.That(rightQuarter.x, Is.EqualTo(0.75f).Within(1e-4f));
            Assert.That(topHalf.y, Is.EqualTo(0.5f).Within(1e-4f));
        }

        [Test]
        public void ComputeEdgeScrollInput_Corner_LengthClampedToOne()
        {
            Vector2 corner = CameraRig.ComputeEdgeScrollInput(
                new Vector2(200f, 100f),
                new Vector2(200f, 100f),
                16f);

            Assert.That(corner.magnitude, Is.EqualTo(1f).Within(1e-5f));
            Assert.That(corner.x, Is.GreaterThan(0f));
            Assert.That(corner.y, Is.GreaterThan(0f));
        }

        [Test]
        public void ComputeEdgeScrollInput_BadScreenSizeOrBorder_ReturnsZero()
        {
            Assert.That(CameraRig.ComputeEdgeScrollInput(Vector2.zero, Vector2.zero, 16f), Is.EqualTo(Vector2.zero));
            Assert.That(CameraRig.ComputeEdgeScrollInput(Vector2.zero, new Vector2(200f, -1f), 16f), Is.EqualTo(Vector2.zero));
            Assert.That(CameraRig.ComputeEdgeScrollInput(Vector2.zero, new Vector2(200f, 100f), 0f), Is.EqualTo(Vector2.zero));
            Assert.That(CameraRig.ComputeEdgeScrollInput(new Vector2(float.NaN, 0f), new Vector2(200f, 100f), 16f), Is.EqualTo(Vector2.zero));
            Assert.That(CameraRig.ComputeEdgeScrollInput(Vector2.zero, new Vector2(float.PositiveInfinity, 100f), 16f), Is.EqualTo(Vector2.zero));
            Assert.That(CameraRig.ComputeEdgeScrollInput(Vector2.zero, new Vector2(200f, 100f), float.NaN), Is.EqualTo(Vector2.zero));
        }

        // ---------- Initial state ----------

        [Test]
        public void TryExtractInitialRigState_SceneCamera_RestoresFocusYawAndDistance()
        {
            Vector3 position = new Vector3(0f, 105f, -60.62178f);
            Quaternion rotation = Quaternion.Euler(60f, 0f, 0f);

            bool extracted = CameraRig.TryExtractInitialRigState(
                position,
                rotation,
                out Vector2 focus,
                out float yaw,
                out float distance);

            Assert.That(extracted, Is.True);
            Assert.That(focus.x, Is.EqualTo(0f).Within(1e-3f));
            Assert.That(focus.y, Is.EqualTo(0f).Within(1e-3f));
            Assert.That(yaw, Is.EqualTo(0f).Within(1e-3f));
            Assert.That(distance, Is.EqualTo(121.2436f).Within(1e-3f));
        }

        [Test]
        public void TryExtractInitialRigState_RotatedCamera_RestoresYawAndFocus()
        {
            const float expectedYaw = 90f;
            const float expectedDistance = 80f;
            Vector2 expectedFocus = new Vector2(10f, 4f);
            Quaternion rotation = Quaternion.Euler(50f, expectedYaw, 0f);
            Vector3 forward = rotation * Vector3.forward;
            Vector3 position = new Vector3(expectedFocus.x, 0f, expectedFocus.y) - forward * expectedDistance;

            bool extracted = CameraRig.TryExtractInitialRigState(
                position,
                rotation,
                out Vector2 focus,
                out float yaw,
                out float distance);

            Assert.That(extracted, Is.True);
            Assert.That(focus.x, Is.EqualTo(expectedFocus.x).Within(1e-3f));
            Assert.That(focus.y, Is.EqualTo(expectedFocus.y).Within(1e-3f));
            Assert.That(yaw, Is.EqualTo(expectedYaw).Within(1e-3f));
            Assert.That(distance, Is.EqualTo(expectedDistance).Within(1e-3f));
        }

        [TestCase(-10f)]
        [TestCase(0f)]
        public void TryExtractInitialRigState_NotLookingDown_ReturnsFalse(float pitchDegrees)
        {
            bool extracted = CameraRig.TryExtractInitialRigState(
                new Vector3(0f, 50f, -50f),
                Quaternion.Euler(pitchDegrees, 0f, 0f),
                out _,
                out _,
                out _);

            Assert.That(extracted, Is.False);
        }

        [Test]
        public void TryExtractInitialRigState_CameraBelowGround_ReturnsFalse()
        {
            bool extracted = CameraRig.TryExtractInitialRigState(
                new Vector3(0f, -5f, 0f),
                Quaternion.Euler(45f, 0f, 0f),
                out _,
                out _,
                out _);

            Assert.That(extracted, Is.False);
        }

        // ---------- Helpers ----------

        private CameraConfig CreateConfig(float minMoveSpeed = 18f, float boundsMargin = 0f)
        {
            CameraConfig config = ScriptableObject.CreateInstance<CameraConfig>();
            _createdConfigs.Add(config);

            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_minMoveSpeed").floatValue = minMoveSpeed;
            serialized.FindProperty("_boundsMargin").floatValue = boundsMargin;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            return config;
        }

        private static CameraRig CreateRig(
            CameraConfig config,
            Rect worldBounds,
            Vector2 initialFocus,
            float initialYaw,
            float initialDistance,
            float worldScale = 1f)
        {
            return new CameraRig(config, worldBounds, initialFocus, initialYaw, initialDistance, worldScale);
        }

        private static void Settle(CameraRig rig)
        {
            for (int i = 0; i < 200; i++)
            {
                rig.Tick(0.05f);
                if (Vector2.Distance(rig.Focus, rig.TargetFocus) < 1e-4f &&
                    Mathf.Abs(rig.Yaw - rig.TargetYaw) < 1e-4f &&
                    Mathf.Abs(rig.Distance - rig.TargetDistance) < 1e-4f)
                {
                    return;
                }
            }
        }
    }
}
