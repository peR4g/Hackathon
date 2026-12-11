using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hackathon.Grid
{
    /// <summary>Builds the shared unit-cell highlight mesh: a flat perimeter rim plus four vertical walls.</summary>
    public static class GridCellHighlightMeshBuilder
    {
        public const float FloorOffset = 0.02f;

        public static Mesh Build(float borderWidth, float wallHeight)
        {
            if (!IsFinite(borderWidth) || borderWidth <= 0f || borderWidth >= 0.5f)
            {
                throw new ArgumentOutOfRangeException(nameof(borderWidth), borderWidth, "Border width must be finite and inside (0, 0.5).");
            }

            if (!IsFinite(wallHeight) || wallHeight <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(wallHeight), wallHeight, "Wall height must be finite and positive.");
            }

            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();

            float outer = 0.5f;
            float inner = outer - borderWidth;
            float bottom = FloorOffset;
            float top = FloorOffset + wallHeight;

            AddHorizontalQuad(vertices, normals, uvs, triangles,
                new Vector3(-outer, bottom, -outer),
                new Vector3(-outer, bottom, -inner),
                new Vector3(outer, bottom, -inner),
                new Vector3(outer, bottom, -outer));

            AddHorizontalQuad(vertices, normals, uvs, triangles,
                new Vector3(-outer, bottom, inner),
                new Vector3(-outer, bottom, outer),
                new Vector3(outer, bottom, outer),
                new Vector3(outer, bottom, inner));

            AddHorizontalQuad(vertices, normals, uvs, triangles,
                new Vector3(-outer, bottom, -inner),
                new Vector3(-outer, bottom, inner),
                new Vector3(-inner, bottom, inner),
                new Vector3(-inner, bottom, -inner));

            AddHorizontalQuad(vertices, normals, uvs, triangles,
                new Vector3(inner, bottom, -inner),
                new Vector3(inner, bottom, inner),
                new Vector3(outer, bottom, inner),
                new Vector3(outer, bottom, -inner));

            AddVerticalQuad(vertices, normals, uvs, triangles,
                new Vector3(-outer, bottom, -outer),
                new Vector3(outer, bottom, -outer),
                new Vector3(outer, top, -outer),
                new Vector3(-outer, top, -outer),
                Vector3.back);

            AddVerticalQuad(vertices, normals, uvs, triangles,
                new Vector3(outer, bottom, outer),
                new Vector3(-outer, bottom, outer),
                new Vector3(-outer, top, outer),
                new Vector3(outer, top, outer),
                Vector3.forward);

            AddVerticalQuad(vertices, normals, uvs, triangles,
                new Vector3(-outer, bottom, outer),
                new Vector3(-outer, bottom, -outer),
                new Vector3(-outer, top, -outer),
                new Vector3(-outer, top, outer),
                Vector3.left);

            AddVerticalQuad(vertices, normals, uvs, triangles,
                new Vector3(outer, bottom, -outer),
                new Vector3(outer, bottom, outer),
                new Vector3(outer, top, outer),
                new Vector3(outer, top, -outer),
                Vector3.right);

            var mesh = new Mesh { name = "GridCellHighlight" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AddHorizontalQuad(
            List<Vector3> vertices,
            List<Vector3> normals,
            List<Vector2> uvs,
            List<int> triangles,
            Vector3 a,
            Vector3 b,
            Vector3 c,
            Vector3 d)
        {
            AddQuad(vertices, normals, uvs, triangles, a, b, c, d, Vector3.up,
                new Vector2(a.x + 0.5f, 0f),
                new Vector2(b.x + 0.5f, 0f),
                new Vector2(c.x + 0.5f, 0f),
                new Vector2(d.x + 0.5f, 0f));
        }

        private static void AddVerticalQuad(
            List<Vector3> vertices,
            List<Vector3> normals,
            List<Vector2> uvs,
            List<int> triangles,
            Vector3 a,
            Vector3 b,
            Vector3 c,
            Vector3 d,
            Vector3 normal)
        {
            AddQuad(vertices, normals, uvs, triangles, a, b, c, d, normal,
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f));
        }

        private static void AddQuad(
            List<Vector3> vertices,
            List<Vector3> normals,
            List<Vector2> uvs,
            List<int> triangles,
            Vector3 a,
            Vector3 b,
            Vector3 c,
            Vector3 d,
            Vector3 normal,
            Vector2 uvA,
            Vector2 uvB,
            Vector2 uvC,
            Vector2 uvD)
        {
            int start = vertices.Count;
            vertices.Add(a);
            vertices.Add(b);
            vertices.Add(c);
            vertices.Add(d);
            normals.Add(normal);
            normals.Add(normal);
            normals.Add(normal);
            normals.Add(normal);
            uvs.Add(uvA);
            uvs.Add(uvB);
            uvs.Add(uvC);
            uvs.Add(uvD);
            triangles.Add(start);
            triangles.Add(start + 1);
            triangles.Add(start + 2);
            triangles.Add(start);
            triangles.Add(start + 2);
            triangles.Add(start + 3);
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}
