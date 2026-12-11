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

            Assert.That(floorTransform.localScale, Is.EqualTo(new Vector3(111f, 111f, 1f)));

            MaterialPropertyBlock block = new MaterialPropertyBlock();
            floorRenderer.GetPropertyBlock(block);
            Assert.That(block.GetFloat("_CellSize"), Is.EqualTo(2.5f).Within(1e-5f));
        }

        [TestCase(0f)]
        [TestCase(-1f)]
        [TestCase(float.NaN)]
        public void Initialize_InvalidCellSize_LogsErrorAndLeavesFloorUntouched(float cellSize)
        {
            GridFloorView view = CreateView(out Transform floorTransform, out _);
            LogAssert.Expect(LogType.Error, new Regex("GridFloorView"));

            view.Initialize(111f, 111f, cellSize);

            Assert.That(floorTransform.localScale, Is.EqualTo(Vector3.one));
        }

        private GridFloorView CreateView(out Transform floorTransform, out MeshRenderer floorRenderer)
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

            SerializedObject serialized = new SerializedObject(view);
            serialized.FindProperty("_floorVisual").objectReferenceValue = floorTransform;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            return view;
        }
    }
}
