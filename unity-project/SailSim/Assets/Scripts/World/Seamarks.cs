using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using SailSim.Boat;
using UnityEngine;

namespace SailSim.World
{
    [Serializable]
    public sealed class SeamarkData
    {
        [JsonProperty("name")] public string name;
        [JsonProperty("type")] public string type;
        [JsonProperty("cardinal")] public string cardinal;
        [JsonProperty("position_xz")] public float[] positionXZ;
        [JsonProperty("light_colour")] public string lightColour;
        [JsonProperty("light_height_meters")] public float lightHeightMeters;
        [JsonProperty("light_sequence_seconds")] public float[] lightSequenceSeconds;

        public Vector2 Position => new(positionXZ[0], positionXZ[1]);

        public Color LightColor => lightColour switch
        {
            "green" => new Color(0.1f, 1f, 0.35f),
            "red" => new Color(1f, 0.15f, 0.1f),
            "yellow" => new Color(1f, 0.85f, 0.1f),
            _ => new Color(1f, 1f, 0.9f)
        };

        /// <summary>The sequence alternates seconds on and off, starting on, and then repeats.</summary>
        public bool IsLit(float timeSeconds)
        {
            float period = 0f;
            foreach (float length in lightSequenceSeconds) period += length;
            if (period <= 0f) return false;

            float t = Mathf.Repeat(timeSeconds, period);
            for (int i = 0; i < lightSequenceSeconds.Length; i++)
            {
                if (t < lightSequenceSeconds[i]) return i % 2 == 0;
                t -= lightSequenceSeconds[i];
            }
            return false;
        }
    }

    [Serializable]
    public sealed class SeamarkDataset
    {
        [JsonProperty("marks")] public List<SeamarkData> marks;
    }

    /// <summary>Loads the harbour's lights and beacons, draws them and flashes their lights.</summary>
    public sealed class Seamarks : MonoBehaviour
    {
        private static readonly int ColorProperty = Shader.PropertyToID("_Color");
        private static readonly Color Black = new(0.05f, 0.05f, 0.05f);
        private static readonly Color Yellow = new(1f, 0.8f, 0.05f);

        [SerializeField] private string fileName = "torredembarra_seamarks.json";
        [SerializeField] private BathymetryLoader bathymetry;
        [SerializeField] private Material bodyMaterial;
        [SerializeField] private Material lightMaterial;
        [SerializeField] private Material landMaterial;
        [Tooltip("Lights are drawn at least this large compared with their distance, so that they show from far away.")]
        [SerializeField] private float minApparentSize = 0.007f;

        private readonly List<Renderer> lights = new();
        private Mesh cone;
        private Mesh tower;

        public IReadOnlyList<SeamarkData> Marks { get; private set; } = Array.Empty<SeamarkData>();

        private void Awake()
        {
            string path = Path.Combine(Application.streamingAssetsPath, "Seamarks", fileName);
            if (!File.Exists(path))
            {
                Debug.LogWarning($"No seamarks at {path}.");
                return;
            }
            Marks = JsonConvert.DeserializeObject<SeamarkDataset>(File.ReadAllText(path)).marks;
        }

        private void Start()
        {
            cone = BuildCone();
            foreach (SeamarkData mark in Marks) Build(mark);
        }

        private void OnDestroy()
        {
            Destroy(cone);
            Destroy(tower);
        }

        private void LateUpdate()
        {
            Camera view = Camera.main;
            for (int i = 0; i < lights.Count; i++)
            {
                lights[i].enabled = Marks[i].IsLit(Time.time);
                if (!lights[i].enabled || view == null) continue;
                float distance = Vector3.Distance(view.transform.position, lights[i].transform.position);
                lights[i].transform.localScale = Vector3.one * Mathf.Max(0.8f, distance * minApparentSize);
            }
        }

        private void Build(SeamarkData mark)
        {
            var root = new GameObject($"Seamark {mark.name}").transform;
            root.SetParent(transform, false);
            root.position = new Vector3(mark.positionXZ[0], 0f, mark.positionXZ[1]);

            float top = mark.lightHeightMeters;
            // The survey already contains the lighthouse, so stay below the light in any case.
            float ground = Mathf.Min(-bathymetry.SampleDepthMeters(mark.Position), top * 0.5f);
            ground = Mathf.Max(ground, -5f);

            if (mark.type == "light_major") AddLighthouse(root, top);
            else if (mark.type == "beacon_cardinal")
            {
                // Bands and cones follow the IALA rules for each side.
                Color[] bands = mark.cardinal switch
                {
                    "north" => new[] { Yellow, Black },
                    "south" => new[] { Black, Yellow },
                    "west" => new[] { Yellow, Black, Yellow },
                    _ => new[] { Black, Yellow, Black }
                };
                const float conesHeight = 2.4f;
                float height = (top - conesHeight - ground) / bands.Length;
                for (int i = 0; i < bands.Length; i++)
                    AddPart(root, PrimitiveType.Cylinder, ground + height * (i + 0.5f), new Vector3(1.2f, height * 0.5f, 1.2f), bands[i]);
                AddCone(root, top - 1.7f, mark.cardinal is "north" or "west");
                AddCone(root, top - 0.6f, mark.cardinal is "north" or "east");
            }
            else
            {
                const float width = 1.5f;
                Color color = mark.lightColour == "white" ? Color.white : mark.LightColor * 0.7f;
                AddPart(root, PrimitiveType.Cylinder, (ground + top) * 0.5f, new Vector3(width, (top - ground) * 0.5f, width), color);
            }

            Renderer lamp = AddPart(root, PrimitiveType.Sphere, top + 0.3f, Vector3.one, mark.LightColor);
            lamp.sharedMaterial = lightMaterial;
            lamp.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lights.Add(lamp);
        }

        /// <summary>A slender white tower with a gallery and a glass lantern. The light is 38 m above its foot.</summary>
        private void AddLighthouse(Transform root, float top)
        {
            const float height = 38f;
            float foot = top - height;
            var mesh = new PartsMesh { Color = new Color32(238, 238, 234, 255) };
            void Ring(params Vector2[] outline) => mesh.Turned(Vector3.zero, 1f, 1f, outline);
            // The foot goes on below, because the ground is not level.
            Ring(new Vector2(2.3f, foot - 10f), new Vector2(2.3f, foot), new Vector2(1.7f, top - 3.4f), new Vector2(2.6f, top - 2.4f), new Vector2(2.6f, top - 2.1f), new Vector2(0f, top - 2.1f));
            mesh.Box(new Vector3(-2.9f, foot - 4f, -4.4f), new Vector3(2.9f, foot + 3.2f, 2.9f));
            mesh.Color = new Color32(96, 104, 112, 255);
            for (float y = foot + 7f; y < top - 6f; y += 6f) mesh.Box(new Vector3(-0.3f, y, -2.35f), new Vector3(0.3f, y + 1.6f, 0f));
            for (int i = 0; i < 10; i++)
            {
                float angle = i * Mathf.PI / 5f;
                var post = new Vector3(Mathf.Cos(angle) * 2.5f, top - 2.1f, Mathf.Sin(angle) * 2.5f);
                var next = new Vector3(Mathf.Cos(angle + Mathf.PI / 5f) * 2.5f, top - 1.1f, Mathf.Sin(angle + Mathf.PI / 5f) * 2.5f);
                mesh.Tube(post, post + Vector3.up, 0.05f, 3);
                mesh.Tube(post + Vector3.up, next, 0.05f, 3);
            }
            mesh.Color = new Color32(120, 146, 158, 255);
            Ring(new Vector2(1.2f, top - 2.1f), new Vector2(1.2f, top + 1.1f));
            mesh.Color = new Color32(150, 156, 160, 255);
            Ring(new Vector2(1.45f, top + 1.1f), new Vector2(1.1f, top + 1.7f), new Vector2(0f, top + 2.2f));
            tower = mesh.Build("Lighthouse");
            var shown = new GameObject("Lighthouse");
            shown.transform.SetParent(root, false);
            shown.AddComponent<MeshFilter>().sharedMesh = tower;
            shown.AddComponent<MeshRenderer>().sharedMaterial = landMaterial;
        }

        private Renderer AddPart(Transform root, PrimitiveType shape, float height, Vector3 scale, Color color)
        {
            GameObject part = GameObject.CreatePrimitive(shape);
            Destroy(part.GetComponent<Collider>());
            part.transform.SetParent(root, false);
            part.transform.localPosition = Vector3.up * height;
            part.transform.localScale = scale;
            var partRenderer = part.GetComponent<Renderer>();
            partRenderer.sharedMaterial = bodyMaterial;
            var properties = new MaterialPropertyBlock();
            properties.SetColor(ColorProperty, color);
            partRenderer.SetPropertyBlock(properties);
            return partRenderer;
        }

        private void AddCone(Transform root, float height, bool pointsUp)
        {
            Renderer part = AddPart(root, PrimitiveType.Cylinder, height, new Vector3(1.6f, pointsUp ? 1f : -1f, 1.6f), Black);
            part.GetComponent<MeshFilter>().sharedMesh = cone;
        }

        /// <summary>One metre wide and high, centred on its middle.</summary>
        private static Mesh BuildCone()
        {
            const int sides = 16;
            var vertices = new List<Vector3> { new(0f, 0.5f, 0f), new(0f, -0.5f, 0f) };
            var triangles = new List<int>();
            for (int i = 0; i < sides; i++)
            {
                float angle = i * Mathf.PI * 2f / sides;
                vertices.Add(new Vector3(Mathf.Cos(angle) * 0.5f, -0.5f, Mathf.Sin(angle) * 0.5f));
                int a = 2 + i, b = 2 + (i + 1) % sides;
                triangles.AddRange(new[] { 0, b, a, 1, a, b });
            }
            var mesh = new Mesh { name = "Topmark" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            return mesh;
        }
    }
}
