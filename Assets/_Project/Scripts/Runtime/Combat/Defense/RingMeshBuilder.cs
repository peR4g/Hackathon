using System;
using UnityEngine;

namespace Hackathon.Combat
{
    /// <summary>
    /// Builds the flat XZ ring used by the tower range indicator: an annulus, or a full disk at inner radius 0.
    /// The mesh is centred at the origin, faces up and shares ring vertices between neighbouring triangles.
    /// </summary>
    public static class RingMeshBuilder
    {
        public static Mesh Build(float innerRadius, float outerRadius, int segments = 64)
        {
            if (!IsFinite(innerRadius) || innerRadius < 0f)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(innerRadius),
                    innerRadius,
                    "Inner radius must be finite and non-negative.");
            }

            if (!IsFinite(outerRadius) || outerRadius <= 0f)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(outerRadius),
                    outerRadius,
                    "Outer radius must be finite and positive.");
            }

            if (innerRadius >= outerRadius)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(innerRadius),
                    innerRadius,
                    "Inner radius must be smaller than the outer radius.");
            }

            if (segments < 3)
            {
                throw new ArgumentOutOfRangeException(nameof(segments), segments, "Segments must be at least 3.");
            }

            bool isDisk = innerRadius == 0f;
            var vertices = new Vector3[isDisk ? segments + 1 : segments * 2];
            var normals = new Vector3[vertices.Length];
            for (int i = 0; i < normals.Length; i++)
            {
                normals[i] = Vector3.up;
            }

            // Диск: один треугольник на сегмент; кольцо: два треугольника на квад сегмента.
            var triangles = new int[(isDisk ? segments : segments * 2) * 3];
            if (isDisk)
            {
                for (int i = 0; i < segments; i++)
                {
                    vertices[1 + i] = PointOnRing(outerRadius, i, segments);
                    int current = 1 + i;
                    int next = 1 + (i + 1) % segments;
                    int triangle = i * 3;
                    triangles[triangle] = 0;
                    triangles[triangle + 1] = next;
                    triangles[triangle + 2] = current;
                }
            }
            else
            {
                for (int i = 0; i < segments; i++)
                {
                    vertices[i] = PointOnRing(innerRadius, i, segments);
                    vertices[segments + i] = PointOnRing(outerRadius, i, segments);

                    int inner = i;
                    int innerNext = (i + 1) % segments;
                    int outer = segments + i;
                    int outerNext = segments + (i + 1) % segments;
                    int triangle = i * 6;
                    triangles[triangle] = inner;
                    triangles[triangle + 1] = innerNext;
                    triangles[triangle + 2] = outerNext;
                    triangles[triangle + 3] = inner;
                    triangles[triangle + 4] = outerNext;
                    triangles[triangle + 5] = outer;
                }
            }

            var mesh = new Mesh { name = "TowerRangeRing" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Vector3 PointOnRing(float radius, int index, int segments)
        {
            float angle = 2f * Mathf.PI * index / segments;
            return new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}
