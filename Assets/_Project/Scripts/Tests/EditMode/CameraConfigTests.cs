using System.Collections.Generic;
using Hackathon.Buildings;
using Hackathon.CameraControl;
using Hackathon.Grid;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Hackathon.Tests.EditMode
{
    public sealed class CameraConfigTests
    {
        private static readonly string[] AllFloatFieldNames =
        {
            "_minMoveSpeed",
            "_maxMoveSpeed",
            "_moveSmoothSharpness",
            "_dragDeadzonePixels",
            "_boundsMargin",
            "_edgeScrollBorderPixels",
            "_edgeScrollSpeedMultiplier",
            "_yawKeySpeed",
            "_mouseYawSensitivity",
            "_yawSmoothSharpness",
            "_minDistance",
            "_maxDistance",
            "_zoomKeySpeedFraction",
            "_wheelZoomStepFraction",
            "_zoomSmoothSharpness",
            "_minPitchDegrees",
            "_maxPitchDegrees"
        };

        private readonly List<CameraConfig> _createdConfigs = new List<CameraConfig>();

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < _createdConfigs.Count; i++)
            {
                CameraConfig config = _createdConfigs[i];
                if (config != null)
                {
                    Object.DestroyImmediate(config);
                }
            }

            _createdConfigs.Clear();
        }

        [Test]
        public void CreateInstance_Defaults_AreValid()
        {
            CameraConfig config = CreateConfig();

            bool isValid = config.TryValidate(out string error);

            Assert.That(isValid, Is.True);
            Assert.That(error, Is.Null);
        }

        [TestCase("_minMoveSpeed", 0f)]
        [TestCase("_maxMoveSpeed", 17f)]
        [TestCase("_moveSmoothSharpness", 0f)]
        [TestCase("_dragDeadzonePixels", -1f)]
        [TestCase("_edgeScrollBorderPixels", 0f)]
        [TestCase("_edgeScrollSpeedMultiplier", -1f)]
        [TestCase("_yawKeySpeed", -1f)]
        [TestCase("_mouseYawSensitivity", -1f)]
        [TestCase("_yawSmoothSharpness", 0f)]
        [TestCase("_minDistance", 0f)]
        [TestCase("_maxDistance", 24f)]
        [TestCase("_zoomKeySpeedFraction", -1f)]
        [TestCase("_wheelZoomStepFraction", 1f)]
        [TestCase("_wheelZoomStepFraction", -0.1f)]
        [TestCase("_zoomSmoothSharpness", 0f)]
        [TestCase("_minPitchDegrees", 0f)]
        [TestCase("_maxPitchDegrees", 89f)]
        [TestCase("_maxPitchDegrees", 41f)]
        public void TryValidate_RejectsInvalidValue(string fieldName, float value)
        {
            CameraConfig config = CreateConfig();
            SetFloatField(config, fieldName, value);

            bool isValid = config.TryValidate(out string error);

            Assert.That(isValid, Is.False);
            Assert.That(error, Is.Not.Null.And.Not.Empty);
        }

        [Test]
        public void TryValidate_RejectsNaNInEveryFloatField()
        {
            Assert.That(AllFloatFieldNames.Length, Is.EqualTo(17));

            for (int i = 0; i < AllFloatFieldNames.Length; i++)
            {
                string fieldName = AllFloatFieldNames[i];
                CameraConfig config = CreateConfig();
                SetFloatField(config, fieldName, float.NaN);

                bool isValid = config.TryValidate(out string error);

                Assert.That(isValid, Is.False, $"Expected NaN in {fieldName} to fail validation.");
                Assert.That(error, Is.Not.Null.And.Not.Empty, $"Expected error message for NaN in {fieldName}.");
            }
        }

        [Test]
        public void TryValidate_RejectsInfinityInEveryFloatField()
        {
            Assert.That(AllFloatFieldNames.Length, Is.EqualTo(17));

            for (int i = 0; i < AllFloatFieldNames.Length; i++)
            {
                string fieldName = AllFloatFieldNames[i];

                CameraConfig positiveConfig = CreateConfig();
                SetFloatField(positiveConfig, fieldName, float.PositiveInfinity);
                Assert.That(
                    positiveConfig.TryValidate(out string positiveError),
                    Is.False,
                    $"Expected +Infinity in {fieldName} to fail validation.");
                Assert.That(positiveError, Is.Not.Null.And.Not.Empty);

                CameraConfig negativeConfig = CreateConfig();
                SetFloatField(negativeConfig, fieldName, float.NegativeInfinity);
                Assert.That(
                    negativeConfig.TryValidate(out string negativeError),
                    Is.False,
                    $"Expected -Infinity in {fieldName} to fail validation.");
                Assert.That(negativeError, Is.Not.Null.And.Not.Empty);
            }
        }

        [Test]
        public void TryValidate_AcceptsBoundaryValues()
        {
            CameraConfig config = CreateConfig();
            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_maxMoveSpeed").floatValue = config.MinMoveSpeed;
            serialized.FindProperty("_dragDeadzonePixels").floatValue = 0f;
            serialized.FindProperty("_edgeScrollSpeedMultiplier").floatValue = 0f;
            serialized.FindProperty("_yawKeySpeed").floatValue = 0f;
            serialized.FindProperty("_mouseYawSensitivity").floatValue = 0f;
            serialized.FindProperty("_maxDistance").floatValue = config.MinDistance;
            serialized.FindProperty("_zoomKeySpeedFraction").floatValue = 0f;
            serialized.FindProperty("_wheelZoomStepFraction").floatValue = 0f;
            serialized.FindProperty("_maxPitchDegrees").floatValue = config.MinPitchDegrees;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            bool isValid = config.TryValidate(out string error);

            Assert.That(isValid, Is.True);
            Assert.That(error, Is.Null);
        }

        [Test]
        public void TryValidate_NegativeBoundsMargin_IsValid()
        {
            CameraConfig config = CreateConfig();
            SetFloatField(config, "_boundsMargin", -40f);

            bool isValid = config.TryValidate(out string error);

            Assert.That(isValid, Is.True);
            Assert.That(error, Is.Null);
        }

        [Test]
        public void TryValidate_DisabledEdgeScroll_StillValidatesItsFields()
        {
            CameraConfig config = CreateConfig();
            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_edgeScrollEnabled").boolValue = false;
            serialized.FindProperty("_edgeScrollBorderPixels").floatValue = 0f;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            bool isValid = config.TryValidate(out string error);

            Assert.That(isValid, Is.False);
            Assert.That(error, Is.Not.Null.And.Not.Empty);
        }

        [Test]
        public void TryValidate_ErrorNamesTheField()
        {
            CameraConfig config = CreateConfig();
            SetFloatField(config, "_minDistance", 0f);

            bool isValid = config.TryValidate(out string error);

            Assert.That(isValid, Is.False);
            Assert.That(error, Does.Contain("_minDistance"));
        }

        [Test]
        public void CreateInstance_DragDeadzoneDefault_EqualsShortRightClickThreshold()
        {
            CameraConfig config = CreateConfig();

            Assert.That(config.DragDeadzonePixels, Is.EqualTo(GridSelectionView.ClearClickMaxPixels));
            Assert.That(config.DragDeadzonePixels, Is.EqualTo(BuildingPlacementView.ClearClickMaxPixels));
        }

        [Test]
        public void TryValidateDragDeadzoneMatches_EqualThreshold_ReturnsTrueWithoutError()
        {
            CameraConfig config = CreateConfig();

            bool isValid = config.TryValidateDragDeadzoneMatches(
                config.DragDeadzonePixels,
                nameof(GridSelectionView),
                out string error);

            Assert.That(isValid, Is.True);
            Assert.That(error, Is.Null);
        }

        [TestCase(4f, 5f)]
        [TestCase(5f, 6f)]
        public void TryValidateDragDeadzoneMatches_DifferentThreshold_ReturnsFalseAndNamesConsumer(
            float deadzone,
            float threshold)
        {
            CameraConfig config = CreateConfig();
            SetFloatField(config, "_dragDeadzonePixels", deadzone);

            bool isValid = config.TryValidateDragDeadzoneMatches(
                threshold,
                nameof(GridSelectionView),
                out string error);

            Assert.That(isValid, Is.False);
            Assert.That(error, Does.Contain(nameof(GridSelectionView)));
            Assert.That(error, Does.Contain(nameof(CameraConfig.DragDeadzonePixels)));
        }

        private CameraConfig CreateConfig()
        {
            CameraConfig config = ScriptableObject.CreateInstance<CameraConfig>();
            _createdConfigs.Add(config);
            return config;
        }

        private static void SetFloatField(CameraConfig config, string fieldName, float value)
        {
            SerializedObject serialized = new SerializedObject(config);
            SerializedProperty property = serialized.FindProperty(fieldName);
            Assert.That(property, Is.Not.Null, $"Serialized field {fieldName} was not found on {nameof(CameraConfig)}.");
            property.floatValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
