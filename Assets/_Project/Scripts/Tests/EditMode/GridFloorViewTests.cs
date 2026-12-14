using System.Collections.Generic;
using System.Text.RegularExpressions;
using Hackathon.Grid;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Hackathon.Tests.EditMode
{
    public sealed class GridFloorViewTests
    {
        private readonly List<GameObject> _createdObjects = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject created in _createdObjects)
            {
                if (created != null)
                {
                    Object.DestroyImmediate(created);
                }
            }

            _createdObjects.Clear();
        }

        [Test]
        public void Initialize_ValidArguments_ScalesFloorAndSetsCellSizePropertyBlock()
        {
            GridFloorView view = CreateView(out Transform floorTransform, out MeshRenderer floorRenderer);

            view.Initialize(111f, 111f, 2.5f);

            AssertLocalScale(
                floorTransform,
                new Vector3(111f, 111f, 1f),
                "Valid initialization preserves the floor world dimensions");

            MaterialPropertyBlock block = new MaterialPropertyBlock();
            floorRenderer.GetPropertyBlock(block);
            Assert.That(
                block.GetFloat("_CellSize"),
                Is.EqualTo(2.5f).Within(1e-4f),
                "Valid initialization writes the requested cell size to the floor property block");
        }

        [TestCase(0f)]
        [TestCase(-1f)]
        [TestCase(float.NaN)]
        public void Initialize_InvalidCellSize_LogsErrorAndLeavesFloorUntouched(float cellSize)
        {
            GridFloorView view = CreateView(out Transform floorTransform, out _);
            LogAssert.Expect(LogType.Error, new Regex("GridFloorView"));

            view.Initialize(111f, 111f, cellSize);

            AssertLocalScale(
                floorTransform,
                Vector3.one,
                "Invalid cell size leaves the floor transform untouched");
        }

        [Test]
        public void Initialize_ScalesFieldWithMarginInCells_AtCellSize3()
        {
            GridFloorView view = CreateView(
                out _,
                out _,
                out Transform fieldTransform,
                out _);

            view.Initialize(111f, 111f, 3f);

            AssertLocalScale(
                fieldTransform,
                new Vector3(3111f, 3111f, 1f),
                "The default field margin is measured in cells at cell size three");
        }

        [Test]
        public void Initialize_ScalesFieldWithMarginInCells_AtCellSize4()
        {
            GridFloorView view = CreateView(
                out _,
                out _,
                out Transform fieldTransform,
                out _);

            view.Initialize(111f, 111f, 4f);

            AssertLocalScale(
                fieldTransform,
                new Vector3(4111f, 4111f, 1f),
                "The default field margin scales with cell size four");
        }

        [Test]
        public void Initialize_SetsFieldGridLineOpacityToZero()
        {
            GridFloorView view = CreateView(
                out _,
                out _,
                out _,
                out MeshRenderer fieldRenderer);

            MaterialPropertyBlock initialBlock = new MaterialPropertyBlock();
            initialBlock.SetFloat("_GridLineOpacity", 0.75f);
            fieldRenderer.SetPropertyBlock(initialBlock);

            view.Initialize(111f, 111f, 3f);

            MaterialPropertyBlock block = new MaterialPropertyBlock();
            fieldRenderer.GetPropertyBlock(block);
            Assert.That(
                block.GetFloat("_GridLineOpacity"),
                Is.EqualTo(0f).Within(1e-4f),
                "Field initialization hides grid lines through the field renderer property block");
        }

        [Test]
        public void Initialize_WithCustomMargin_ScalesField()
        {
            GridFloorView view = CreateView(
                out _,
                out _,
                out Transform fieldTransform,
                out _,
                fieldMargin: 10f);

            view.Initialize(111f, 111f, 2f);

            AssertLocalScale(
                fieldTransform,
                new Vector3(151f, 151f, 1f),
                "A custom ten-cell margin scales each field side by forty world units at cell size two");
        }

        [TestCase(-1f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        public void Initialize_InvalidMargin_LogsErrorAndLeavesFieldUntouched(float fieldMargin)
        {
            GridFloorView view = CreateView(
                out Transform floorTransform,
                out _,
                out Transform fieldTransform,
                out _,
                fieldMargin: fieldMargin);
            LogAssert.Expect(LogType.Error, new Regex("GridFloorView"));

            view.Initialize(111f, 111f, 3f);

            AssertLocalScale(
                fieldTransform,
                Vector3.one,
                "An invalid field margin leaves the field transform untouched");
            AssertLocalScale(
                floorTransform,
                new Vector3(111f, 111f, 1f),
                "An invalid field margin does not prevent valid floor scaling");
        }

        [Test]
        public void Initialize_WithoutFieldVisual_ScalesFloorWithoutError()
        {
            GridFloorView view = CreateViewWithoutField(out Transform floorTransform, out _);

            view.Initialize(111f, 111f, 3f);

            AssertLocalScale(
                floorTransform,
                new Vector3(111f, 111f, 1f),
                "A missing field visual is silent and does not prevent floor scaling");
        }

        [Test]
        public void Initialize_FieldWithoutRenderer_LogsErrorButStillScalesField()
        {
            GridFloorView view = CreateView(
                out _,
                out _,
                out Transform fieldTransform,
                out _,
                includeRenderer: false);
            LogAssert.Expect(LogType.Error, new Regex("Renderer"));

            view.Initialize(111f, 111f, 3f);

            AssertLocalScale(
                fieldTransform,
                new Vector3(3111f, 3111f, 1f),
                "A field without a renderer still receives its world scale");
        }

        [Test]
        public void Initialize_FloorRendererKeepsCellSize_WhenFieldIsPresent()
        {
            GridFloorView view = CreateView(
                out _,
                out MeshRenderer floorRenderer,
                out _,
                out MeshRenderer fieldRenderer);

            MaterialPropertyBlock initialFloorBlock = new MaterialPropertyBlock();
            initialFloorBlock.SetFloat("_CellSize", 0.25f);
            floorRenderer.SetPropertyBlock(initialFloorBlock);
            MaterialPropertyBlock initialFieldBlock = new MaterialPropertyBlock();
            initialFieldBlock.SetFloat("_GridLineOpacity", 0.75f);
            fieldRenderer.SetPropertyBlock(initialFieldBlock);

            view.Initialize(111f, 111f, 4f);

            MaterialPropertyBlock floorBlock = new MaterialPropertyBlock();
            floorRenderer.GetPropertyBlock(floorBlock);
            Assert.That(
                floorBlock.GetFloat("_CellSize"),
                Is.EqualTo(4f).Within(1e-4f),
                "A field visual does not replace the floor cell size property");

            MaterialPropertyBlock fieldBlock = new MaterialPropertyBlock();
            fieldRenderer.GetPropertyBlock(fieldBlock);
            Assert.That(
                fieldBlock.GetFloat("_GridLineOpacity"),
                Is.EqualTo(0f).Within(1e-4f),
                "A field visual receives zero grid-line opacity in the same initialization");
        }

        private GridFloorView CreateView(out Transform floorTransform, out MeshRenderer floorRenderer)
        {
            return CreateView(
                out floorTransform,
                out floorRenderer,
                out _,
                out _,
                includeFieldVisual: false);
        }

        private GridFloorView CreateView(
            out Transform floorTransform,
            out MeshRenderer floorRenderer,
            out Transform fieldTransform,
            out MeshRenderer fieldRenderer,
            bool includeFieldVisual = true,
            bool includeRenderer = true,
            float? fieldMargin = null)
        {
            GameObject root = new GameObject("GridFloorViewTestRoot");
            _createdObjects.Add(root);
            GridFloorView view = root.AddComponent<GridFloorView>();

            GameObject floor = new GameObject("FloorQuad");
            _createdObjects.Add(floor);
            floor.transform.SetParent(root.transform, false);
            floor.AddComponent<MeshFilter>();
            floorRenderer = floor.AddComponent<MeshRenderer>();
            floorTransform = floor.transform;

            fieldTransform = null;
            fieldRenderer = null;
            if (includeFieldVisual)
            {
                GameObject field = new GameObject("FieldQuad");
                _createdObjects.Add(field);
                field.transform.SetParent(root.transform, false);
                field.AddComponent<MeshFilter>();
                if (includeRenderer)
                {
                    fieldRenderer = field.AddComponent<MeshRenderer>();
                }

                fieldTransform = field.transform;
            }

            SerializedObject serialized = new SerializedObject(view);
            serialized.FindProperty("_floorVisual").objectReferenceValue = floorTransform;
            if (fieldTransform != null)
            {
                serialized.FindProperty("_fieldVisual").objectReferenceValue = fieldTransform;
                if (fieldMargin.HasValue)
                {
                    serialized.FindProperty("_fieldMargin").floatValue = fieldMargin.Value;
                }
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            return view;
        }

        private GridFloorView CreateViewWithoutField(
            out Transform floorTransform,
            out MeshRenderer floorRenderer)
        {
            return CreateView(
                out floorTransform,
                out floorRenderer,
                out _,
                out _,
                includeFieldVisual: false);
        }

        private static void AssertLocalScale(Transform visual, Vector3 expected, string invariant)
        {
            Assert.That(
                visual.localScale.x,
                Is.EqualTo(expected.x).Within(1e-4f),
                $"{invariant} (X component)");
            Assert.That(
                visual.localScale.y,
                Is.EqualTo(expected.y).Within(1e-4f),
                $"{invariant} (Y component)");
            Assert.That(
                visual.localScale.z,
                Is.EqualTo(expected.z).Within(1e-4f),
                $"{invariant} (Z component)");
        }
    }
}
