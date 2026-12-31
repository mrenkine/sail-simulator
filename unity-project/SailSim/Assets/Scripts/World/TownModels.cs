using System.Collections.Generic;
using SailSim.Boat;
using UnityEngine;

namespace SailSim.World
{
    /// <summary>Models of the buildings, plants and breakwater rocks. Always the same ones, because the random numbers are seeded.</summary>
    public sealed class TownModels
    {
        private const float TileMeters = 500f;
        private static readonly Color32[] Walls =
        {
            new(236, 230, 216, 255), new(242, 240, 234, 255), new(226, 206, 172, 255), new(214, 186, 150, 255), new(232, 214, 190, 255), new(206, 200, 190, 255)
        };
        private static readonly Color32[] Tiles = { new(176, 96, 64, 255), new(164, 84, 56, 255), new(188, 112, 78, 255) };
        private static readonly Color32[] FlatRoofs = { new(186, 128, 100, 255), new(176, 172, 164, 255), new(196, 188, 176, 255) };

        private readonly BathymetryLoader bathymetry;
        private readonly HarbourData data;

        public TownModels(BathymetryLoader bathymetry, HarbourData data)
        {
            this.bathymetry = bathymetry;
            this.data = data;
        }

        private float Ground(float x, float z) => -bathymetry.SampleDepthMeters(new Vector2(x, z));

        /// <summary>One mesh for each part of the town, so that the ones out of sight are not drawn.</summary>
        private sealed class TileSet
        {
            private readonly Dictionary<(int, int), PartsMesh> tiles = new();

            public PartsMesh At(float x, float z)
            {
                var key = (Mathf.FloorToInt(x / TileMeters), Mathf.FloorToInt(z / TileMeters));
                if (!tiles.TryGetValue(key, out PartsMesh mesh)) tiles[key] = mesh = new PartsMesh();
                return mesh;
            }

            public IEnumerable<PartsMesh> All => tiles.Values;
        }

        public IEnumerable<PartsMesh> Buildings()
        {
            var random = new System.Random(41);
            var tiles = new TileSet();
            int number = 0;
            foreach (BuildingData building in data.buildings)
            {
                var ring = new Vector2[building.outline.Length / 2];
                float ground = float.MaxValue;
                for (int i = 0; i < ring.Length; i++)
                {
                    ring[i] = new Vector2(building.outline[i * 2], building.outline[i * 2 + 1]);
                    ground = Mathf.Min(ground, Ground(ring[i].x, ring[i].y));
                }
                ground = Mathf.Clamp(ground, 1f, 60f);
                Add(tiles.At(ring[0].x, ring[0].y), building, ring, ground, 1 + number++ % 97, random);
            }
            return tiles.All;
        }

        private static void Add(PartsMesh mesh, BuildingData building, Vector2[] ring, float ground, int number, System.Random random)
        {
            float top = ground + building.height;
            int floors = Mathf.Max(1, Mathf.RoundToInt(building.height / 3f));
            mesh.Color = Walls[random.Next(Walls.Length)];
            mesh.Detail = new Vector4(0f, 0f, number, 0f);
            for (int i = 0; i < ring.Length; i++)
            {
                Vector2 a = ring[i], b = ring[(i + 1) % ring.Length];
                mesh.Wall(a, b, ground, top, Mathf.Max(1, Mathf.RoundToInt(Vector2.Distance(a, b) / 3.4f)), floors);
            }
            mesh.Detail = Vector4.zero;
            // Under the ground on slopes.
            for (int i = 0; i < ring.Length; i++) mesh.Wall(ring[i], ring[(i + 1) % ring.Length], ground - 4f, ground, 0f, 0f);

            if (building.house && ring.Length == 4)
            {
                mesh.Color = Tiles[random.Next(Tiles.Length)];
                HipRoof(mesh, ring, top);
                return;
            }
            mesh.Color = building.house ? Tiles[random.Next(Tiles.Length)] : FlatRoofs[random.Next(FlatRoofs.Length)];
            foreach ((int a, int b, int c) in Triangulate(ring)) mesh.Triangles(Up(ring[c], top), Up(ring[b], top), Up(ring[a], top));
        }

        private static Vector3 Up(Vector2 p, float height) => new(p.x, height, p.y);

        private static void HipRoof(PartsMesh mesh, Vector2[] ring, float top)
        {
            // Start with a long side.
            int s = Vector2.Distance(ring[0], ring[1]) >= Vector2.Distance(ring[1], ring[2]) ? 0 : 1;
            Vector2 a = ring[s], b = ring[s + 1], c = ring[s + 2], d = ring[(s + 3) % 4];
            float width = Vector2.Distance(b, c), length = Vector2.Distance(a, b);
            float hip = Mathf.Min(0.45f, width * 0.5f / length);
            Vector2 west = (a + d) * 0.5f, east = (b + c) * 0.5f;
            Vector3 from = Up(Vector2.Lerp(west, east, hip), top + width * 0.22f), to = Up(Vector2.Lerp(east, west, hip), top + width * 0.22f);
            Vector3 p = Up(a, top), q = Up(b, top), r = Up(c, top), t = Up(d, top);
            mesh.Triangles(p, from, to, p, to, q, r, to, from, r, from, t, t, from, p, q, to, r);
        }

        /// <summary>Cuts an anticlockwise outline into triangles, by taking off one corner at a time.</summary>
        public static List<(int, int, int)> Triangulate(IReadOnlyList<Vector2> ring)
        {
            var left = new List<int>();
            for (int i = 0; i < ring.Count; i++) left.Add(i);
            var result = new List<(int, int, int)>();
            static float Turn(Vector2 a, Vector2 b, Vector2 c) => (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
            while (left.Count > 3)
            {
                bool cut = false;
                for (int i = 0; i < left.Count && !cut; i++)
                {
                    int a = left[(i + left.Count - 1) % left.Count], b = left[i], c = left[(i + 1) % left.Count];
                    if (Turn(ring[a], ring[b], ring[c]) <= 0f) continue;
                    bool clear = true;
                    foreach (int other in left)
                    {
                        if (other == a || other == b || other == c) continue;
                        Vector2 p = ring[other];
                        if (Turn(ring[a], ring[b], p) >= 0f && Turn(ring[b], ring[c], p) >= 0f && Turn(ring[c], ring[a], p) >= 0f)
                        {
                            clear = false;
                            break;
                        }
                    }
                    if (!clear) continue;
                    result.Add((a, b, c));
                    left.RemoveAt(i);
                    cut = true;
                }
                // An outline that crosses itself has no clean cut.
                if (!cut) break;
            }
            if (left.Count == 3) result.Add((left[0], left[1], left[2]));
            return result;
        }

        public IEnumerable<PartsMesh> Plants()
        {
            var random = new System.Random(77);
            var tiles = new TileSet();
            GroundData ground = data.ground;
            for (int r = 0; r < ground.rows.Length; r++)
            {
                string row = ground.rows[r];
                for (int c = 0; c < row.Length; c++)
                {
                    char kind = row[c];
                    float chance = kind switch
                    {
                        GroundData.Wood => 0.14f, GroundData.Garden => 0.05f, GroundData.Scrub => 0.03f, GroundData.Asphalt => 0.02f, GroundData.Concrete => 0.018f, _ => 0f
                    };
                    if (chance == 0f || random.NextDouble() > chance) continue;
                    if (kind == GroundData.Concrete && !IsBuiltUp(ground, r, c)) continue;
                    float x = ground.originXZ[0] + (c + (float)random.NextDouble() - 0.5f) * ground.cellSizeMeters;
                    float z = ground.originXZ[1] + (r + (float)random.NextDouble() - 0.5f) * ground.cellSizeMeters;
                    PartsMesh mesh = tiles.At(x, z);
                    var foot = new Vector3(x, Ground(x, z) - 0.2f, z);
                    float size = 0.7f + 0.6f * (float)random.NextDouble();
                    if (kind is GroundData.Concrete or GroundData.Asphalt) Palm(mesh, foot, size, random);
                    else if (kind == GroundData.Scrub && random.NextDouble() < 0.6) Bush(mesh, foot, size, random);
                    else Pine(mesh, foot, size, random);
                }
            }
            return tiles.All;
        }

        private static Color32 Green(System.Random random, int red, int green, int blue)
        {
            int change = random.Next(-14, 15);
            return new Color32((byte)(red + change), (byte)(green + change), (byte)(blue + change / 2), 255);
        }

        /// <summary>A stone pine, with a bare trunk and a wide crown.</summary>
        private static void Pine(PartsMesh mesh, Vector3 foot, float size, System.Random random)
        {
            float height = 7.5f * size;
            mesh.Color = new Color32(98, 74, 54, 255);
            mesh.Tube(foot, foot + new Vector3(0.3f * size, height * 0.75f, 0f), 0.16f * size, 3);
            mesh.Color = Green(random, 62, 88, 44);
            mesh.Lump(foot + new Vector3(0.3f * size, height * 0.88f, 0f), 2.9f * size, height * 0.42f);
        }

        private static void Bush(PartsMesh mesh, Vector3 foot, float size, System.Random random)
        {
            mesh.Color = Green(random, 92, 102, 58);
            mesh.Lump(foot + Vector3.up * (0.5f * size), 1.5f * size, 1.9f * size);
        }

        private static void Palm(PartsMesh mesh, Vector3 foot, float size, System.Random random)
        {
            Vector3 top = foot + Vector3.up * (6.5f * size);
            mesh.Color = new Color32(124, 102, 78, 255);
            mesh.Tube(foot, top, 0.18f, 4);
            mesh.Color = Green(random, 78, 104, 50);
            for (int i = 0; i < 9; i++)
            {
                float angle = i * Mathf.PI * 2f / 9f;
                var outwards = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                Vector3 across = new Vector3(-outwards.z, 0f, outwards.x) * 0.35f;
                Vector3 bend = top + outwards * 1.4f + Vector3.up * 0.55f, tip = top + outwards * 2.6f + Vector3.down * 0.7f;
                mesh.Quad(top - across * 0.3f, bend - across, bend + across, top + across * 0.3f);
                mesh.Quad(bend - across, tip, tip, bend + across);
            }
        }

        private static bool IsBuiltUp(GroundData ground, int row, int column)
        {
            for (int r = Mathf.Max(0, row - 5); r <= Mathf.Min(ground.rows.Length - 1, row + 5); r++)
                for (int c = Mathf.Max(0, column - 5); c <= Mathf.Min(ground.rows[r].Length - 1, column + 5); c++)
                    if (ground.rows[r][c] == GroundData.Building) return true;
            return false;
        }

        /// <summary>Upright quay walls with a paved strip along the top.</summary>
        public PartsMesh Quays()
        {
            const float paved = 9f, edge = 0.35f;
            float top = CoastMesh.QuayHeightMeters;
            var mesh = new PartsMesh();
            foreach (float[] line in data.quays)
            {
                Vector2 a = new(line[0], line[1]), b = new(line[2], line[3]);
                Vector2 along = (b - a).normalized;
                var inland = new Vector2(-along.y, along.x);
                // Longer at both ends, to close the corners.
                a -= along * 0.3f;
                b += along * 0.3f;
                mesh.Color = new Color32(150, 146, 138, 255);
                mesh.Wall(a, b, -4f, top, 0f, 0f);
                mesh.Color = new Color32(206, 203, 194, 255);
                mesh.Triangles(Up(a, top), Up(a + inland * edge, top), Up(b + inland * edge, top), Up(a, top), Up(b + inland * edge, top), Up(b, top));
                mesh.Color = new Color32(178, 175, 168, 255);
                a += inland * edge;
                b += inland * edge;
                Vector2 c = b + inland * paved, d = a + inland * paved;
                mesh.Triangles(Up(a, top), Up(d, top), Up(c, top), Up(a, top), Up(c, top), Up(b, top));
            }
            return mesh;
        }

        /// <summary>Loose boulders over the rocky cells of the breakwaters.</summary>
        public PartsMesh Rocks()
        {
            var random = new System.Random(5);
            var mesh = new PartsMesh();
            GroundData ground = data.ground;
            float Between(float a, float b) => a + (b - a) * (float)random.NextDouble();
            for (int r = 0; r < ground.rows.Length; r++)
                for (int c = 0; c < ground.rows[r].Length; c++)
                {
                    float x0 = ground.originXZ[0] + c * ground.cellSizeMeters, z0 = ground.originXZ[1] + r * ground.cellSizeMeters;
                    if (x0 < 80f || x0 > 530f || z0 < 80f || z0 > 580f || !IsRocky(ground, r, c)) continue;
                    for (int i = 0; i < 3; i++)
                    {
                        float x = x0 + Between(-2.5f, 2.5f), z = z0 + Between(-2.5f, 2.5f), size = Between(0.7f, 1.35f);
                        mesh.Place = Matrix4x4.TRS(
                            new Vector3(x, Mathf.Clamp(Ground(x, z), -0.6f, 9f) + 0.1f, z),
                            Quaternion.Euler(Between(-35f, 35f), Between(0f, 360f), Between(-35f, 35f)),
                            new Vector3(size * Between(0.9f, 1.4f), size * 0.8f, size));
                        byte grey = (byte)random.Next(128, 176);
                        mesh.Color = new Color32(grey, (byte)(grey - 5), (byte)(grey - 16), 255);
                        mesh.Box(-Vector3.one, Vector3.one);
                    }
                }
            mesh.Place = Matrix4x4.identity;
            return mesh;
        }

        /// <summary>Rock, or the water right next to it, so that the boulders reach below the surface.</summary>
        private static bool IsRocky(GroundData ground, int row, int column)
        {
            char kind = ground.rows[row][column];
            if (kind == GroundData.Rock) return true;
            if (kind != GroundData.Seabed) return false;
            foreach ((int dr, int dc) in new[] { (0, 1), (1, 0), (0, -1), (-1, 0) })
                if (ground.rows[row + dr][column + dc] == GroundData.Rock) return true;
            return false;
        }
    }
}
