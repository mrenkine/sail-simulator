using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SailSim.World
{
    /// <summary>Draws land and very shallow seabed from the same data that is used for the depth.</summary>
    [RequireComponent(typeof(MeshFilter))]
    public sealed class CoastMesh : MonoBehaviour
    {
        [SerializeField] private BathymetryLoader bathymetry;
        [Tooltip("Seabed deeper than this is hidden by the water, so it isn't drawn.")]
        [SerializeField] private float maxDepthMeters = 3f;

        [Tooltip("The survey includes the lighthouse, which Seamarks draws, so cut off anything taller than the cliffs.")]
        [SerializeField] private float maxHeightMeters = 28f;

        private Mesh mesh;

        private void Start()
        {
            if (bathymetry.Dataset?.grid?.depthsMeters == null) return;
            mesh = Build(bathymetry.Dataset.grid, maxDepthMeters, maxHeightMeters);
            GetComponent<MeshFilter>().sharedMesh = mesh;
        }

        private void OnDestroy() => Destroy(mesh);

        public static Mesh Build(BathymetryGridData grid, float maxDepth, float maxHeight)
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            var indexOf = new Dictionary<int, int>();
            float[][] depth = grid.depthsMeters;

            int Vertex(int row, int column)
            {
                int key = row * grid.columns + column;
                if (indexOf.TryGetValue(key, out int index)) return index;
                index = vertices.Count;
                indexOf[key] = index;
                vertices.Add(new Vector3(
                    grid.originXZ[0] + column * grid.cellSizeMeters, Mathf.Min(-depth[row][column], maxHeight),
                    grid.originXZ[1] + row * grid.cellSizeMeters));
                return index;
            }

            for (int r = 0; r < grid.rows - 1; r++)
            {
                for (int c = 0; c < grid.columns - 1; c++)
                {
                    float shallowest = Mathf.Min(
                        Mathf.Min(depth[r][c], depth[r][c + 1]), Mathf.Min(depth[r + 1][c], depth[r + 1][c + 1]));
                    if (shallowest > maxDepth) continue;
                    int a = Vertex(r, c), b = Vertex(r, c + 1), d = Vertex(r + 1, c), e = Vertex(r + 1, c + 1);
                    triangles.Add(a); triangles.Add(d); triangles.Add(b);
                    triangles.Add(b); triangles.Add(d); triangles.Add(e);
                }
            }

            var result = new Mesh { name = "Coast", indexFormat = IndexFormat.UInt32 };
            result.SetVertices(vertices);
            result.SetTriangles(triangles, 0);
            result.RecalculateNormals();
            return result;
        }
    }
}
