using System;
using System.Collections.Generic;
using Hackathon.Combat;
using NUnit.Framework;
using UnityEngine;

namespace Hackathon.Tests.EditMode
{
    public sealed class RingMeshBuilderTests
    {
        private const int DefaultSegments = 64;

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

        [Test]
        public void Build_ZeroInnerRadius_ProducesDiskWithCentreAndOuterRing()
        {
            Mesh mesh = Build(0f, 2f, 8);

            Assert.That(mesh.vertices.Length, Is.EqualTo(1 + 8), "A disk has one centre vertex and one vertex per segment.");
            Assert.That(mesh.triangles.Length, Is.EqualTo(8 * 3), "A disk has one triangle per segment.");
            Assert.That(mesh.vertices[0], Is.EqualTo(Vector3.zero), "The centre vertex sits at the origin.");
        }

        [Test]
        public void Build_PositiveInnerRadius_ProducesTwoRings()
        {
            Mesh mesh = Build(1f, 2f, 8);

            Assert.That(mesh.vertices.Length, Is.EqualTo(2 * 8), "An annulus has an inner and an outer ring.");
            Assert.That(mesh.triangles.Length, Is.EqualTo(2 * 8 * 3), "An annulus has two triangles per segment.");
        }

        [TestCase(0f, 2f)]
        [TestCase(1f, 2f)]
        public void Build_ValidRadii_ProducesFlatVerticesInsideRadii(float innerRadius, float outerRadius)
        {
            Mesh mesh = Build(innerRadius, outerRadius);

            Vector3[] vertices = mesh.vertices;
            Assert.That(vertices.Length, Is.GreaterThan(0));
            foreach (Vector3 vertex in vertices)
            {
                Assert.That(Mathf.Abs(vertex.y), Is.LessThan(1e-5f), "The ring lies in the XZ plane.");
                float radialDistance = Mathf.Sqrt(vertex.x * vertex.x + vertex.z * vertex.z);
                Assert.That(radialDistance, Is.GreaterThanOrEqualTo(innerRadius - 1e-4f));
                Assert.That(radialDistance, Is.LessThanOrEqualTo(outerRadius + 1e-4f));
            }
        }

        [TestCase(0f, 2f)]
        [TestCase(1f, 2f)]
        public void Build_ValidRadii_ProducesUpFacingNormals(float innerRadius, float outerRadius)
        {
            Mesh mesh = Build(innerRadius, outerRadius);

            Vector3[] normals = mesh.normals;
            Assert.That(normals.Length, Is.EqualTo(mesh.vertices.Length));
            foreach (Vector3 normal in normals)
            {
                Assert.That(normal.x, Is.EqualTo(0f).Within(1e-5f));
                Assert.That(normal.y, Is.EqualTo(1f).Within(1e-5f), "Every vertex normal points up.");
                Assert.That(normal.z, Is.EqualTo(0f).Within(1e-5f));
            }
        }

        [TestCase(0f)]
        [TestCase(1f)]
        public void Build_EveryTriangle_WindsUpward(float innerRadius)
        {
            Mesh mesh = Build(innerRadius, 3f, 8);

            Vector3[] vertices = mesh.vertices;
            int[] triangles = mesh.triangles;
            for (int i = 0; i < triangles.Length; i += 3)
            {
                Vector3 a = vertices[triangles[i]];
                Vector3 b = vertices[triangles[i + 1]];
                Vector3 c = vertices[triangles[i + 2]];
                Assert.That(Vector3.Cross(b - a, c - a).y, Is.GreaterThan(0f), $"Triangle {i / 3} must face up.");
            }
        }

        [TestCase(0f, 24)]
        [TestCase(1f, 48)]
        public void Build_EightSegments_HasExpectedIndexCount(float innerRadius, int expectedIndexCount)
        {
            Mesh mesh = Build(innerRadius, 2f, 8);

            Assert.That(mesh.triangles.Length, Is.EqualTo(expectedIndexCount));
        }

        [TestCase(float.NaN, 2f)]
        [TestCase(float.PositiveInfinity, 2f)]
        [TestCase(float.NegativeInfinity, 2f)]
        [TestCase(-1f, 2f)]
        [TestCase(1f, float.NaN)]
        [TestCase(1f, float.PositiveInfinity)]
        [TestCase(1f, float.NegativeInfinity)]
        [TestCase(1f, -1f)]
        [TestCase(1f, 0f)]
        [TestCase(0f, 0f)]
        [TestCase(1f, 1f)]
        [TestCase(2f, 1f)]
        public void Build_InvalidRadii_ThrowsArgumentOutOfRangeException(float innerRadius, float outerRadius)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => RingMeshBuilder.Build(innerRadius, outerRadius));
        }

        [TestCase(-1)]
        [TestCase(0)]
        [TestCase(2)]
        public void Build_TooFewSegments_ThrowsArgumentOutOfRangeException(int segments)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => RingMeshBuilder.Build(0f, 1f, segments));
        }

        private Mesh Build(float innerRadius, float outerRadius, int segments = DefaultSegments)
        {
            Mesh mesh = RingMeshBuilder.Build(innerRadius, outerRadius, segments);
            _meshes.Add(mesh);
            return mesh;
        }
    }
}
