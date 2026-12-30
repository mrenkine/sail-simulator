using UnityEngine;

namespace SailSim.Environment
{
    /// <summary>Draws the water around a target by moving a grid of vertices to the wave height.</summary>
    [RequireComponent(typeof(MeshFilter))]
    public sealed class WaterMesh : MonoBehaviour
    {
        [SerializeField] private WaterSurface waterSurface;
        [SerializeField] private Transform followTarget;
        [SerializeField] private int cellsPerSide = 100;
        [SerializeField] private float cellSizeMeters = 4f;

        private Mesh mesh;
        private Vector3[] vertices;
        private Vector3[] normals;

        private void Awake()
        {
            int side = cellsPerSide + 1;
            vertices = new Vector3[side * side];
            normals = new Vector3[vertices.Length];
            var triangles = new int[cellsPerSide * cellsPerSide * 6];
            for (int z = 0, t = 0; z < cellsPerSide; z++)
            {
                for (int x = 0; x < cellsPerSide; x++)
                {
                    int i = z * side + x;
                    triangles[t++] = i;
                    triangles[t++] = i + side;
                    triangles[t++] = i + 1;
                    triangles[t++] = i + 1;
                    triangles[t++] = i + side;
                    triangles[t++] = i + side + 1;
                }
            }

            float extent = cellsPerSide * cellSizeMeters;
            mesh = new Mesh { name = "Water" };
            mesh.MarkDynamic();
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(extent, 40f, extent));
            GetComponent<MeshFilter>().sharedMesh = mesh;
        }

        private void LateUpdate()
        {
            if (waterSurface == null) return;

            // Move in whole cells so the vertices don't slide across the waves.
            if (followTarget != null)
            {
                transform.position = new Vector3(
                    Mathf.Round(followTarget.position.x / cellSizeMeters) * cellSizeMeters, 0f,
                    Mathf.Round(followTarget.position.z / cellSizeMeters) * cellSizeMeters);
            }

            Vector3 origin = transform.position;
            float half = cellsPerSide * cellSizeMeters * 0.5f;
            for (int z = 0, i = 0; z <= cellsPerSide; z++)
            {
                for (int x = 0; x <= cellsPerSide; x++, i++)
                {
                    var local = new Vector3(x * cellSizeMeters - half, 0f, z * cellSizeMeters - half);
                    Vector3 world = origin + local;
                    local.y = waterSurface.SampleHeight(world);
                    vertices[i] = local;
                    normals[i] = waterSurface.SampleNormal(world);
                }
            }
            mesh.vertices = vertices;
            mesh.normals = normals;
        }

        private void OnDestroy() => Destroy(mesh);
    }
}
