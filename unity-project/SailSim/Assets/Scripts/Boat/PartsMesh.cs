using System.Collections.Generic;
using UnityEngine;

namespace SailSim.Boat
{
    /// <summary>Collects shapes of one colour into a single mesh.</summary>
    public sealed class PartsMesh
    {
        private readonly List<Vector3> vertices = new();
        private readonly List<int> triangles = new();

        /// <summary>A smooth surface through rows of points. Its front is on the left when looking along a row with the next row up.</summary>
        public void Surface(IReadOnlyList<Vector3[]> rows, bool flip = false)
        {
            int start = vertices.Count, width = rows[0].Length;
            foreach (Vector3[] row in rows) vertices.AddRange(row);
            for (int r = 0; r < rows.Count - 1; r++)
                for (int c = 0; c < width - 1; c++)
                {
                    int a = start + r * width + c, b = a + 1, d = a + width, e = d + 1;
                    Triangle(a, d, b, flip);
                    Triangle(b, d, e, flip);
                }
        }

        /// <summary>A flat four-sided face, visible from both sides.</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            foreach (bool flip in new[] { false, true })
            {
                int start = vertices.Count;
                vertices.AddRange(new[] { a, b, c, d });
                Triangle(start, start + 1, start + 2, flip);
                Triangle(start, start + 2, start + 3, flip);
            }
        }

        public void Box(Vector3 min, Vector3 max)
        {
            Vector3 P(int x, int y, int z) => new(x == 0 ? min.x : max.x, y == 0 ? min.y : max.y, z == 0 ? min.z : max.z);
            Face(P(0, 1, 0), P(0, 1, 1), P(1, 1, 1), P(1, 1, 0));
            Face(P(0, 0, 0), P(1, 0, 0), P(1, 0, 1), P(0, 0, 1));
            Face(P(0, 0, 0), P(0, 1, 0), P(1, 1, 0), P(1, 0, 0));
            Face(P(1, 0, 1), P(1, 1, 1), P(0, 1, 1), P(0, 0, 1));
            Face(P(0, 0, 1), P(0, 1, 1), P(0, 1, 0), P(0, 0, 0));
            Face(P(1, 0, 0), P(1, 1, 0), P(1, 1, 1), P(1, 0, 1));
        }

        public void Tube(Vector3 from, Vector3 to, float radius, int sides = 6)
        {
            Vector3 axis = (to - from).normalized;
            Vector3 u = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            Vector3 v = Vector3.Cross(axis, u);
            int start = vertices.Count;
            for (int i = 0; i < sides; i++)
            {
                float angle = i * Mathf.PI * 2f / sides;
                Vector3 offset = (u * Mathf.Cos(angle) + v * Mathf.Sin(angle)) * radius;
                vertices.Add(from + offset);
                vertices.Add(to + offset);
            }
            for (int i = 0; i < sides; i++)
            {
                int a = start + i * 2, b = start + (i + 1) % sides * 2;
                Triangle(a, b, a + 1, false);
                Triangle(b, b + 1, a + 1, false);
                if (i < 2) continue;
                Triangle(start, start + (i - 1) * 2, start + i * 2, true);
                Triangle(start + 1, start + (i - 1) * 2 + 1, start + i * 2 + 1, false);
            }
        }

        /// <summary>Turns an outline of (radius, height) about the vertical axis, squashed to an oval.</summary>
        public void Turned(Vector3 origin, float wide, float deep, params Vector2[] outline)
        {
            const int sides = 14;
            var rows = new List<Vector3[]>();
            foreach (Vector2 point in outline)
            {
                var row = new Vector3[sides + 1];
                for (int i = 0; i <= sides; i++)
                {
                    float angle = i * Mathf.PI * 2f / sides;
                    row[i] = origin + new Vector3(Mathf.Cos(angle) * point.x * wide, point.y, Mathf.Sin(angle) * point.x * deep);
                }
                rows.Add(row);
            }
            Surface(rows);
        }

        public void Ball(Vector3 centre, Vector3 radii)
        {
            var outline = new Vector2[9];
            for (int i = 0; i < outline.Length; i++)
            {
                float angle = Mathf.PI * i / (outline.Length - 1);
                outline[i] = new Vector2(Mathf.Sin(angle), -Mathf.Cos(angle) * radii.y);
            }
            Turned(centre, radii.x, radii.z, outline);
        }

        public void Path(float radius, params Vector3[] points)
        {
            for (int i = 1; i < points.Length; i++) Tube(points[i - 1], points[i], radius);
        }

        public Mesh Build(string meshName)
        {
            var mesh = new Mesh { name = meshName };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            return mesh;
        }

        private void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int start = vertices.Count;
            vertices.AddRange(new[] { a, b, c, d });
            Triangle(start, start + 1, start + 2, false);
            Triangle(start, start + 2, start + 3, false);
        }

        private void Triangle(int a, int b, int c, bool flip)
        {
            triangles.Add(a);
            triangles.Add(flip ? c : b);
            triangles.Add(flip ? b : c);
        }
    }
}
