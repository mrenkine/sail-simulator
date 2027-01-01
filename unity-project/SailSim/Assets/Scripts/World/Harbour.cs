using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using SailSim.Boat;
using SailSim.Environment;
using UnityEngine;
using UnityEngine.Rendering;

namespace SailSim.World
{
    [Serializable]
    public sealed class GroundData
    {
        [JsonProperty("origin_xz")] public float[] originXZ;
        [JsonProperty("cell_size_meters")] public float cellSizeMeters;
        [JsonProperty("rows")] public string[] rows;

        public const char Seabed = '.', Sand = 's', Rock = 'r', Concrete = 'c', Asphalt = 'a', Garden = 'g', Scrub = 'v', Wood = 'w', Building = 'b';
    }

    [Serializable]
    public sealed class BuildingData
    {
        [JsonProperty("height")] public float height;
        [JsonProperty("house")] public bool house;
        /// <summary>x, z, x, z... anticlockwise seen from above.</summary>
        [JsonProperty("outline")] public float[] outline;
    }

    [Serializable]
    public sealed class HarbourData
    {
        /// <summary>Each one runs from the shore: x, z, x, z.</summary>
        [JsonProperty("pontoons")] public float[][] pontoons;
        [JsonProperty("jetties")] public float[][] jetties;
        /// <summary>The edges of the quays: x, z, x, z, with the water on the right.</summary>
        [JsonProperty("quays")] public float[][] quays;
        [JsonProperty("shelter")] public GroundData shelter;
        [JsonProperty("ground")] public GroundData ground;
        [JsonProperty("buildings")] public List<BuildingData> buildings;
    }

    /// <summary>Something solid that floats or stands in the water, as a rectangle seen from above.</summary>
    public readonly struct Obstacle
    {
        public readonly Vector2 Centre, Along;
        public readonly float HalfLength, HalfWidth;

        public Obstacle(Vector2 centre, Vector2 along, float halfLength, float halfWidth)
        {
            Centre = centre;
            Along = along;
            HalfLength = halfLength;
            HalfWidth = halfWidth;
        }

        public Vector2 Across => new(Along.y, -Along.x);

        /// <summary>The shortest way out for a point inside the rectangle.</summary>
        public bool Contains(Vector2 point, out Vector2 wayOut, out float depth)
        {
            Vector2 offset = point - Centre;
            float along = Vector2.Dot(offset, Along), across = Vector2.Dot(offset, Across);
            float endGap = HalfLength - Mathf.Abs(along), sideGap = HalfWidth - Mathf.Abs(across);
            depth = Mathf.Min(endGap, sideGap);
            wayOut = endGap < sideGap ? Along * Mathf.Sign(along) : Across * Mathf.Sign(across);
            return depth > 0f;
        }
    }

    /// <summary>One side of a pontoon, where a boat can lie.</summary>
    public readonly struct Quay
    {
        public readonly Vector2 From, Along, Out;
        public readonly float Length;

        public Quay(Vector2 from, Vector2 along, Vector2 outwards, float length)
        {
            From = from;
            Along = along;
            Out = outwards;
            Length = length;
        }

        public Vector2 At(float along, float outwards = 0f) => From + Along * along + Out * outwards;
    }

    /// <summary>The port and the town: loads them, draws them and knows where the boat can hit something or tie up.</summary>
    [DefaultExecutionOrder(-40)]
    public sealed class Harbour : MonoBehaviour
    {
        public const float PontoonHalfWidth = 1.2f, QuayHeight = 0.55f;
        /// <summary>The visitors' berth: metres from the outer end of the first pontoon to the middle of the boat.</summary>
        private const float BerthFromEnd = 16f, BerthLength = 46f;

        [SerializeField] private string fileName = "torredembarra_harbour.json";
        [SerializeField] private BathymetryLoader bathymetry;
        [SerializeField] private WaterSurface water;
        [SerializeField] private Material material;

        private readonly List<Obstacle> obstacles = new();
        private readonly List<Quay> quays = new();
        private readonly List<Mesh> meshes = new();

        public HarbourData Data { get; private set; }
        public IReadOnlyList<Obstacle> Obstacles => obstacles;
        public IReadOnlyList<Quay> Quays => quays;
        public int MooredBoats { get; private set; }
        public bool HasBerth => quays.Count > 0;

        /// <summary>Behind the breakwaters.</summary>
        public bool IsInside(Vector2 position) => water.Shelter != null && water.Shelter.Sample(position) < 0.75f;

        private void Awake()
        {
            string path = Path.Combine(Application.streamingAssetsPath, "Harbour", fileName);
            if (!File.Exists(path))
            {
                Debug.LogWarning($"No harbour at {path}.");
                return;
            }
            Data = JsonConvert.DeserializeObject<HarbourData>(File.ReadAllText(path));
            water.Shelter = new ShelterMap(
                new Vector2(Data.shelter.originXZ[0], Data.shelter.originXZ[1]), Data.shelter.cellSizeMeters, Data.shelter.rows);
            foreach (float[] line in Data.pontoons) AddPontoon(line);
            foreach (float[] line in Data.jetties) AddPontoon(line);
        }

        private void Start()
        {
            new GameObject("Live ships").AddComponent<LiveShips>().Set(this, bathymetry, water, material);
            if (Data == null) return;
            var town = new TownModels(bathymetry, Data);
            DrawPontoons();
            foreach (PartsMesh part in town.Buildings()) Show("Buildings", part, false);
            foreach (PartsMesh part in town.Plants()) Show("Plants", part, false);
            Show("Breakwater", town.Rocks(), true);
            Show("Quays", town.Quays(), true);
        }

        private void OnDestroy()
        {
            foreach (Mesh mesh in meshes) Destroy(mesh);
        }

        /// <summary>Alongside the outer end of the first pontoon, with the bow towards the way out.</summary>
        public void Berth(float halfBeam, out Vector2 position, out Vector2 heading)
        {
            Quay quay = quays[0];
            position = quay.At(quay.Length - BerthFromEnd, halfBeam);
            heading = quay.Along;
        }

        private void AddPontoon(float[] line)
        {
            var from = new Vector2(line[0], line[1]);
            Vector2 along = new Vector2(line[2], line[3]) - from;
            float length = along.magnitude;
            along /= length;
            var pontoon = new Obstacle(from + along * (length * 0.5f), along, length * 0.5f, PontoonHalfWidth);
            obstacles.Add(pontoon);
            // The first one faces the entrance.
            Vector2 south = pontoon.Across.y < 0f ? pontoon.Across : -pontoon.Across;
            quays.Add(new Quay(from + south * PontoonHalfWidth, along, south, length));
            quays.Add(new Quay(from - south * PontoonHalfWidth, along, -south, length));
        }

        private void DrawPontoons()
        {
            var random = new System.Random(8);
            var deck = new Color32(158, 140, 116, 255);
            var steel = new Color32(120, 124, 128, 255);
            for (int p = 0; p < obstacles.Count && p < Data.pontoons.Length + Data.jetties.Length; p++)
            {
                Obstacle pontoon = obstacles[p];
                bool jetty = p >= Data.pontoons.Length;
                var mesh = new PartsMesh { Place = Facing(pontoon.Centre, pontoon.Along) };
                float half = pontoon.HalfLength;
                mesh.Color = jetty ? new Color32(176, 174, 168, 255) : deck;
                mesh.Box(new Vector3(-PontoonHalfWidth, jetty ? -4f : 0.15f, -half), new Vector3(PontoonHalfWidth, QuayHeight, half));
                mesh.Color = steel;
                if (!jetty) mesh.Box(new Vector3(-PontoonHalfWidth + 0.15f, -0.4f, -half + 0.2f), new Vector3(PontoonHalfWidth - 0.15f, 0.2f, half - 0.2f));
                for (float z = -half + 4f; z < half; z += 12f)
                {
                    // Service posts with a small lamp.
                    mesh.Color = new Color32(225, 228, 230, 255);
                    mesh.Box(new Vector3(-0.14f, QuayHeight, z - 0.1f), new Vector3(0.14f, 1.5f, z + 0.1f));
                    mesh.Detail = new Vector4(0f, 0f, -1f, 0f);
                    mesh.Color = new Color32(255, 226, 170, 255);
                    mesh.Box(new Vector3(-0.16f, 1.5f, z - 0.12f), new Vector3(0.16f, 1.64f, z + 0.12f));
                    mesh.Detail = Vector4.zero;
                }
                mesh.Color = steel;
                for (float z = -half + 2f; z < half; z += 4f)
                    foreach (float x in new[] { -1.05f, 1.05f })
                        mesh.Box(new Vector3(x - 0.05f, QuayHeight, z - 0.16f), new Vector3(x + 0.05f, QuayHeight + 0.12f, z + 0.16f));
                Show("Pontoon", mesh, true);
                if (jetty) continue;

                var boats = new PartsMesh();
                for (int side = 0; side < 2; side++) FillWithBoats(boats, quays[p * 2 + side], p == 0 && side == 0, random);
                Show("Moored boats", boats, true);
            }
        }

        private void FillWithBoats(PartsMesh mesh, Quay quay, bool visitors, System.Random random)
        {
            const float space = 4.5f;
            float end = quay.Length - (visitors ? BerthLength : 3f);
            for (float s = 7f; s < end; s += space)
            {
                if (random.NextDouble() < 0.2) continue;
                float length = 7f + 5f * (float)random.NextDouble();
                Vector2 centre = quay.At(s, length * 0.5f + 0.7f);
                if (bathymetry.SampleDepthMeters(centre) < 1.5f || bathymetry.SampleDepthMeters(quay.At(s, length)) < 1.5f) continue;
                // Most lie with the stern to the pontoon.
                Vector2 bow = random.NextDouble() < 0.75 ? quay.Out : -quay.Out;
                mesh.Place = Facing(centre, bow);
                float halfBeam = MooredBoat.Add(mesh, length, random);
                obstacles.Add(new Obstacle(centre, bow, length * 0.48f, halfBeam * 0.9f));
                MooredBoats++;
            }
        }

        private static Matrix4x4 Facing(Vector2 position, Vector2 forward) => Matrix4x4.TRS(
            new Vector3(position.x, 0f, position.y), Quaternion.LookRotation(new Vector3(forward.x, 0f, forward.y)), Vector3.one);

        private void Show(string partName, PartsMesh part, bool shadows)
        {
            if (part.VertexCount == 0) return;
            Mesh mesh = part.Build(partName);
            meshes.Add(mesh);
            var shown = new GameObject(partName);
            shown.transform.SetParent(transform, false);
            shown.AddComponent<MeshFilter>().sharedMesh = mesh;
            var meshRenderer = shown.AddComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = material;
            meshRenderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        }
    }
}
