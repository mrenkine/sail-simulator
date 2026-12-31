using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SailSim.World
{
    /// <summary>Draws the land and the very shallow seabed from the same data that is used for the depth, and the hills behind.</summary>
    [DefaultExecutionOrder(10)]
    public sealed class CoastMesh : MonoBehaviour
    {
        private const int TileCells = 200;
        /// <summary>Above the water, for a boat that lies at a pontoon to look right.</summary>
        public const float QuayHeightMeters = 1.7f;

        [SerializeField] private BathymetryLoader bathymetry;
        [SerializeField] private Harbour harbour;
        [SerializeField] private Material material;
        [Tooltip("Seabed deeper than this is hidden by the water, so it isn't drawn.")]
        [SerializeField] private float maxDepthMeters = 3f;

        [Tooltip("The survey includes the lighthouse, which Seamarks draws, so cut off anything taller than the cliffs.")]
        [SerializeField] private float maxHeightMeters = 28f;

        private readonly List<Mesh> meshes = new();

        public int VertexCount { get; private set; }

        private void Start()
        {
            BathymetryGridData grid = bathymetry.Dataset?.grid;
            if (grid?.depthsMeters == null) return;
            GroundData ground = harbour != null ? harbour.Data?.ground : null;
            for (int r = 0; r < grid.rows - 1; r += TileCells)
                for (int c = 0; c < grid.columns - 1; c += TileCells)
                    Show(Build(grid, ground, r, c, TileCells, maxDepthMeters, maxHeightMeters));
            if (bathymetry.Hills != null) Show(BuildHills(bathymetry.Hills, grid));
        }

        private void OnDestroy()
        {
            foreach (Mesh mesh in meshes) Destroy(mesh);
        }

        private void Show(Mesh mesh)
        {
            meshes.Add(mesh);
            VertexCount += mesh.vertexCount;
            if (mesh.vertexCount == 0) return;
            var tile = new GameObject(mesh.name);
            tile.transform.SetParent(transform, false);
            tile.AddComponent<MeshFilter>().sharedMesh = mesh;
            var tileRenderer = tile.AddComponent<MeshRenderer>();
            tileRenderer.sharedMaterial = material;
            tileRenderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>One square of the coast. Neighbouring squares join without a seam.</summary>
        public static Mesh Build(
            BathymetryGridData grid, GroundData ground, int firstRow, int firstColumn, int cells, float maxDepth, float maxHeight)
        {
            float[][] depth = grid.depthsMeters;
            char Kind(int row, int column) => ground != null ? ground.rows[row][column] : GroundData.Sand;
            bool AtTheWater(int row, int column)
            {
                for (int r = Mathf.Max(0, row - 1); r <= Mathf.Min(grid.rows - 1, row + 1); r++)
                    for (int c = Mathf.Max(0, column - 1); c <= Mathf.Min(grid.columns - 1, column + 1); c++)
                        if (Kind(r, c) == GroundData.Seabed) return true;
                return false;
            }
            float Height(int row, int column)
            {
                row = Mathf.Clamp(row, 0, grid.rows - 1);
                column = Mathf.Clamp(column, 0, grid.columns - 1);
                float height = -depth[row][column];
                // Inland the hills may be higher than the cliffs.
                float limit = Kind(row, column) switch
                {
                    // TownModels.Quays covers the edge with an upright wall.
                    GroundData.Concrete => AtTheWater(row, column) ? -1f : QuayHeightMeters - 0.05f,
                    GroundData.Rock or GroundData.Sand => maxHeight,
                    _ => 60f
                };
                return Mathf.Min(height, limit);
            }

            return Create("Coast", firstRow, firstColumn,
                Mathf.Min(firstRow + cells, grid.rows - 1), Mathf.Min(firstColumn + cells, grid.columns - 1), grid,
                (row, column) => Mathf.Min(
                    Mathf.Min(depth[row][column], depth[row][column + 1]), Mathf.Min(depth[row + 1][column], depth[row + 1][column + 1])) <= maxDepth,
                Height, (row, column, height, steep) => GroundColor(Kind(row, column), height, steep));
        }

        public static Mesh BuildHills(BathymetryGridData hills, BathymetryGridData chart)
        {
            float west = chart.originXZ[0], south = chart.originXZ[1];
            float east = west + (chart.columns - 1) * chart.cellSizeMeters, north = south + (chart.rows - 1) * chart.cellSizeMeters;
            float X(int column) => hills.originXZ[0] + column * hills.cellSizeMeters;
            float Z(int row) => hills.originXZ[1] + row * hills.cellSizeMeters;
            bool Charted(int row, int column) => X(column) > west && X(column) < east && Z(row) > south && Z(row) < north;
            float Height(int row, int column)
            {
                row = Mathf.Clamp(row, 0, hills.rows - 1);
                column = Mathf.Clamp(column, 0, hills.columns - 1);
                float height = -hills.depthsMeters[row][column];
                // Below the detailed coast where they overlap, and below the water at sea.
                return Charted(row, column) ? height - 5f : height < 0.5f ? -3f : height;
            }
            return Create("Hills", 0, 0, hills.rows - 1, hills.columns - 1, hills,
                (row, column) =>
                    !(Charted(row, column) && Charted(row + 1, column) && Charted(row, column + 1) && Charted(row + 1, column + 1)) &&
                    Mathf.Max(Mathf.Max(Height(row, column), Height(row, column + 1)), Mathf.Max(Height(row + 1, column), Height(row + 1, column + 1))) > 0f,
                Height,
                (row, column, height, steep) => GroundColor(height < 3f ? GroundData.Sand : (row * 7 + column * 13) % 5 < 2 ? GroundData.Wood : GroundData.Scrub, height, 0f));
        }

        private static Mesh Create(
            string meshName, int fromRow, int fromColumn, int toRow, int toColumn, BathymetryGridData grid,
            System.Func<int, int, bool> isShown, System.Func<int, int, float> heightAt, System.Func<int, int, float, float, Color32> colorAt)
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var colors = new List<Color32>();
            var triangles = new List<int>();
            int width = toColumn - fromColumn + 1;
            var indexOf = new int[(toRow - fromRow + 1) * width];

            int Vertex(int row, int column)
            {
                int key = (row - fromRow) * width + column - fromColumn;
                if (indexOf[key] > 0) return indexOf[key] - 1;
                float height = heightAt(row, column);
                float across = heightAt(row, column - 1) - heightAt(row, column + 1), along = heightAt(row - 1, column) - heightAt(row + 1, column);
                float steep = new Vector2(across, along).magnitude / (2f * grid.cellSizeMeters);
                vertices.Add(new Vector3(
                    grid.originXZ[0] + column * grid.cellSizeMeters, height, grid.originXZ[1] + row * grid.cellSizeMeters));
                normals.Add(new Vector3(across, 2f * grid.cellSizeMeters, along).normalized);
                colors.Add(colorAt(row, column, height, steep));
                indexOf[key] = vertices.Count;
                return vertices.Count - 1;
            }

            for (int r = fromRow; r < toRow; r++)
            {
                for (int c = fromColumn; c < toColumn; c++)
                {
                    if (!isShown(r, c)) continue;
                    int a = Vertex(r, c), b = Vertex(r, c + 1), d = Vertex(r + 1, c), e = Vertex(r + 1, c + 1);
                    triangles.Add(a); triangles.Add(d); triangles.Add(b);
                    triangles.Add(b); triangles.Add(d); triangles.Add(e);
                }
            }

            var result = new Mesh { name = meshName, indexFormat = IndexFormat.UInt32 };
            result.SetVertices(vertices);
            result.SetNormals(normals);
            result.SetColors(colors);
            result.SetUVs(0, new Vector4[vertices.Count]);
            result.SetTriangles(triangles, 0);
            return result;
        }

        private static Color32 GroundColor(char kind, float height, float steep) => kind switch
        {
            GroundData.Seabed => new Color32(150, 138, 108, 255),
            // Wet sand by the water.
            GroundData.Sand => height < 0.5f ? new Color32(176, 154, 112, 255) : new Color32(222, 202, 156, 255),
            GroundData.Rock => height < 0.4f ? new Color32(84, 78, 66, 255) : new Color32(166, 146, 116, 255),
            GroundData.Concrete => new Color32(178, 175, 168, 255),
            GroundData.Asphalt => new Color32(104, 104, 106, 255),
            GroundData.Garden or GroundData.Building => new Color32(146, 144, 104, 255),
            GroundData.Wood => new Color32(92, 104, 62, 255),
            _ => steep > 0.45f ? new Color32(166, 146, 116, 255) : new Color32(128, 126, 78, 255)
        };
    }
}
