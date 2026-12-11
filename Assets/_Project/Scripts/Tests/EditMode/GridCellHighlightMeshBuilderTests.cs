using System;
using System.Collections.Generic;
using Hackathon.Grid;
using NUnit.Framework;
using UnityEngine;

namespace Hackathon.Tests.EditMode
{
    public sealed class GridCellHighlightMeshBuilderTests
    {
        private readonly List<Mesh> _meshes = new List<Mesh>();

        [TearDown]
        public void TearDown()
        {
            foreach (Mesh mesh in _meshes)
            {
                if (mesh != null)
                {
                    UnityEngine.Object.DestroyImmediate(mesh);
                }
            }

            _meshes.Clear();
        }

        [TestCase(0f)]
        [TestCase(-0.1f)]
        [TestCase(0.5f)]
        [TestCase(0.6f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        [TestCase(float.NegativeInfinity)]
        public void Build_InvalidBorderWidthThrows(float borderWidth)
        {
            Assert.Throws<ArgumentOutOfRangeException>(
                () => GridCellHighlightMeshBuilder.Build(borderWidth, 0.7f),
                $"Border width {borderWidth} must be rejected.");
        }

        [TestCase(0f)]
        [TestCase(-1f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        [TestCase(float.NegativeInfinity)]
        public void Build_InvalidWallHeightThrows(float wallHeight)
        {
            Assert.Throws<ArgumentOutOfRangeException>(
                () => GridCellHighlightMeshBuilder.Build(0.14f, wallHeight),
                $"Wall height {wallHeight} must be rejected.");
        }

        [Test]
        public void Build_ValidSettingsProducesRimAndWallsWithNormalizedUvs()
        {
            const float borderWidth = 0.14f;
            const float wallHeight = 0.7f;
            Mesh mesh = GridCellHighlightMeshBuilder.Build(borderWidth, wallHeight);
            _meshes.Add(mesh);

            Vector3[] vertices = mesh.vertices;
            Vector2[] uvs = mesh.uv;
            int[] triangles = mesh.triangles;

            Assert.That(vertices.Length, Is.GreaterThan(0));
            Assert.That(triangles.Length, Is.GreaterThan(0));
            Assert.That(uvs.Length, Is.EqualTo(vertices.Length));

            float minY = float.MaxValue;
            float maxY = float.MinValue;
            foreach (Vector3 vertex in vertices)
            {
                Assert.That(vertex.x, Is.InRange(-0.5f, 0.5f));
                Assert.That(vertex.z, Is.InRange(-0.5f, 0.5f));
                minY = Mathf.Min(minY, vertex.y);
                maxY = Mathf.Max(maxY, vertex.y);
            }

            foreach (Vector2 uv in uvs)
            {
                Assert.That(uv.x, Is.InRange(0f, 1f));
                Assert.That(uv.y, Is.InRange(0f, 1f));
            }

            Assert.That(minY, Is.EqualTo(GridCellHighlightMeshBuilder.FloorOffset).Within(1e-4f));
            Assert.That(maxY - minY, Is.EqualTo(wallHeight).Within(1e-4f));
        }
    }
}
