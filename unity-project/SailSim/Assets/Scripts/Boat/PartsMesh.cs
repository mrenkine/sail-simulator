using System.Collections.Generic;
using UnityEngine;

namespace SailSim.Boat
{
    /// <summary>
    /// Collects shapes into a single mesh. Each shape takes the place and the colour that are set when it is added;
    /// the colour only shows with a material that uses SailSim/Land.
    /// </summary>
    public sealed class PartsMesh
    {
        private readonly List<Vector3> vertices = new();
        private readonly List<int> triangles = new();
        private readonly List<Color32> colors = new();
        private readonly List<Vector4> details = new();
        private Matrix4x4 place = Matrix4x4.identity;
        private Color32 color = new(255, 255, 255, 255);
        private Vector4 detail;

        public int VertexCount => vertices.Count;

        /// <summary>Where the next shapes go.</summary>
        public Matrix4x4 Place { get => place; set { Settle(); place = value; } }

        public Color32 Color { get => color; set { Settle(); color = value; } }

        /// <summary>For SailSim/Land. Z makes lamps (-1) or windows (above 0, a different number for each building), and w makes it bob on the water.</summary>
        public Vector4 Detail { get => detail; set { Settle(); detail = value; } }

        /// <summary>Applies the current place and colour to what was added since they were set.</summary>
        private void Settle()
        {
            for (int i = colors.Count; i < vertices.Count; i++)
            {
                vertices[i] = place.MultiplyPoint3x4(vertices[i]);
                colors.Add(color);
                details.Add(detail);
            }
        }

        /// <summary>An upright wall whose outside is on the right when going from a to b. Windows are counted in whole numbers.</summary>
        public void Wall(Vector2 a, Vector2 b, float bottom, float top, float windowsAcross, float windowsUp)
        {
            int start = vertices.Count;
            Face(new Vector3(a.x, bottom, a.y), new Vector3(a.x, top, a.y), new Vector3(b.x, top, b.y), new Vector3(b.x, bottom, b.y));
            Settle();
            details[start + 1] += new Vector4(0f, windowsUp);
            details[start + 2] += new Vector4(windowsAcross, windowsUp);
            details[start + 3] += new Vector4(windowsAcross, 0f);
        }

        /// <summary>Flat triangles, given clockwise as seen from their front.</summary>
        public void Triangles(params Vector3[] corners)
        {
            for (int i = 0; i < corners.Length; i++) triangles.Add(vertices.Count + i);
            vertices.AddRange(corners);
        }

        /// <summary>A rounded lump with few faces, for plants.</summary>
        public void Lump(Vector3 centre, float radius, float height)
        {
            const int sides = 6;
            int start = vertices.Count;
            vertices.Add(centre + Vector3.up * (height * 0.5f));
            for (int ring = 0; ring < 2; ring++)
                for (int i = 0; i < sides; i++)
                {
                    float angle = (i + ring * 0.5f) * Mathf.PI * 2f / sides;
                    float wide = ring == 0 ? radius * 0.75f : radius;
                    vertices.Add(centre + new Vector3(Mathf.Cos(angle) * wide, height * (ring == 0 ? 0.25f : -0.2f), Mathf.Sin(angle) * wide));
                }
            vertices.Add(centre + Vector3.down * (height * 0.5f));
            for (int i = 0; i < sides; i++)
            {
                int next = (i + 1) % sides, a = start + 1 + i, b = start + 1 + next, c = a + sides, d = b + sides;
                Triangle(start, b, a, false);
                Triangle(a, b, c, false);
                Triangle(b, d, c, false);
                Triangle(start + 13, c, d, false);
            }
        }

        /// <summary>A smooth surface through rows of points. Its front is on the right when looking along a row with the next row up.</summary>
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
            Settle();
            var mesh = new Mesh { name = meshName };
            if (vertices.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetUVs(0, details);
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
