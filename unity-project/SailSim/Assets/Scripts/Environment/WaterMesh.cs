using System.Collections.Generic;
using UnityEngine;

namespace SailSim.Environment
{
    /// <summary>
    /// Rings of water around the boat, fine close by and coarse at the horizon, and the wake she leaves. The
    /// shaders lift them to the waves of WaterSurface.
    /// </summary>
    [RequireComponent(typeof(MeshFilter))]
    public sealed class WaterMesh : MonoBehaviour
    {
        private const int Spokes = 180;
        private const float InnerRadius = 0.6f, OuterRadius = 6000f, RingGrowth = 1.045f;
        private const float TrailStepMeters = 0.8f, TrailSeconds = 16f;
        private const int TrailAcross = 13;
        private const float SternMeters = -4.6f;

        private static readonly int NoiseId = Shader.PropertyToID("_SeaNoise");
        private static readonly int BoatId = Shader.PropertyToID("_SeaBoat");
        private static readonly int BoatSpeedId = Shader.PropertyToID("_SeaBoatSpeed");

        [SerializeField] private WaterSurface waterSurface;
        [SerializeField] private Transform followTarget;
        [SerializeField] private Material wakeMaterial;

        private struct TrailPoint
        {
            public Vector2 Position;
            public Vector2 Across;
            public float Speed;
            public float Born;
        }

        private readonly List<TrailPoint> trail = new();
        private readonly List<Vector3> wakeVertices = new();
        private readonly List<Vector4> wakeShapes = new();
        private readonly List<int> wakeTriangles = new();
        private Mesh mesh;
        private Mesh wake;
        private Texture2D noise;
        private Rigidbody body;

        /// <summary>How many points of the wake are on the water.</summary>
        public int TrailLength => trail.Count;

        private void Awake()
        {
            noise = SeaNoise.Create();
            Shader.SetGlobalTexture(NoiseId, noise);
            mesh = CreateRings();
            GetComponent<MeshFilter>().sharedMesh = mesh;

            wake = new Mesh { name = "Wake" };
            wake.MarkDynamic();
            var wakeObject = new GameObject("Wake");
            wakeObject.AddComponent<MeshFilter>().sharedMesh = wake;
            var wakeRenderer = wakeObject.AddComponent<MeshRenderer>();
            wakeRenderer.sharedMaterial = wakeMaterial;
            wakeRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (followTarget != null) body = followTarget.GetComponent<Rigidbody>();
        }

        private void OnDestroy()
        {
            Destroy(mesh);
            Destroy(wake);
            Destroy(noise);
        }

        private void LateUpdate()
        {
            if (followTarget == null) return;
            Vector3 position = followTarget.position;
            transform.position = new Vector3(position.x, 0f, position.z);
            Vector3 forward = Vector3.ProjectOnPlane(followTarget.forward, Vector3.up).normalized;
            float speed = body != null ? Vector3.Dot(body.linearVelocity, forward) : 0f;
            Shader.SetGlobalVector(BoatId, new Vector4(position.x, position.z, forward.x, forward.z));
            Shader.SetGlobalFloat(BoatSpeedId, Mathf.Max(0f, speed));
            LeaveTrail(position, forward, speed);
            DrawTrail(position, forward, speed);
        }

        private static TrailPoint At(Vector3 position, Vector3 forward, float speed) => new()
        {
            Position = new Vector2(position.x + forward.x * SternMeters, position.z + forward.z * SternMeters),
            Across = new Vector2(forward.z, -forward.x),
            Speed = speed,
            Born = Time.time
        };

        private void LeaveTrail(Vector3 position, Vector3 forward, float speed)
        {
            trail.RemoveAll(point => Time.time - point.Born > TrailSeconds);
            TrailPoint stern = At(position, forward, speed);
            if (trail.Count > 0)
            {
                float moved = Vector2.Distance(trail[^1].Position, stern.Position);
                // The boat has been put somewhere else.
                if (moved > 30f) trail.Clear();
                else if (moved < TrailStepMeters) return;
            }
            if (speed > 0.3f) trail.Add(stern);
        }

        private void DrawTrail(Vector3 position, Vector3 forward, float speed)
        {
            wakeVertices.Clear();
            wakeShapes.Clear();
            wakeTriangles.Clear();
            for (int i = 0; i <= trail.Count; i++)
            {
                TrailPoint point = i < trail.Count ? trail[i] : At(position, forward, speed);
                float age = Time.time - point.Born;
                float strength = Mathf.Clamp01((point.Speed - 0.4f) / 2.6f) * Mathf.Pow(1f - Mathf.Clamp01(age / TrailSeconds), 1.3f);
                float churned = 0.95f + 0.1f * age;
                // A boat's waves always spread at the same angle, however fast she goes.
                float waves = 1.05f + 0.34f * point.Speed * age;
                float edge = waves * 1.2f + 0.05f + 0.05f * age;
                for (int a = 0; a < TrailAcross; a++)
                {
                    float offset = Mathf.Lerp(-edge, edge, a / (TrailAcross - 1f));
                    Vector2 place = point.Position + point.Across * offset;
                    wakeVertices.Add(new Vector3(place.x, 0f, place.y));
                    wakeShapes.Add(new Vector4(offset, churned, waves, strength));
                    if (i == 0 || a == 0) continue;
                    int v = wakeVertices.Count - 1;
                    wakeTriangles.Add(v - TrailAcross - 1);
                    wakeTriangles.Add(v - 1);
                    wakeTriangles.Add(v);
                    wakeTriangles.Add(v - TrailAcross - 1);
                    wakeTriangles.Add(v);
                    wakeTriangles.Add(v - TrailAcross);
                }
            }
            wake.Clear();
            wake.SetVertices(wakeVertices);
            wake.SetUVs(0, wakeShapes);
            wake.SetTriangles(wakeTriangles, 0, false);
            wake.bounds = new Bounds(position, Vector3.one * 400f);
        }

        private static Mesh CreateRings()
        {
            var vertices = new List<Vector3> { Vector3.zero };
            var triangles = new List<int>();
            for (float radius = InnerRadius; radius < OuterRadius; radius *= RingGrowth)
            {
                int start = vertices.Count;
                for (int s = 0; s < Spokes; s++)
                {
                    float angle = s * Mathf.PI * 2f / Spokes;
                    vertices.Add(new Vector3(Mathf.Sin(angle) * radius, 0f, Mathf.Cos(angle) * radius));
                }
                for (int s = 0; s < Spokes; s++)
                {
                    int next = (s + 1) % Spokes;
                    int outer = start + s, outerNext = start + next;
                    if (start == 1)
                    {
                        triangles.AddRange(new[] { 0, outer, outerNext });
                        continue;
                    }
                    int inner = outer - Spokes, innerNext = outerNext - Spokes;
                    triangles.AddRange(new[] { inner, outer, outerNext, inner, outerNext, innerNext });
                }
            }
            var rings = new Mesh { name = "Water", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            rings.SetVertices(vertices);
            rings.SetTriangles(triangles, 0);
            rings.bounds = new Bounds(Vector3.zero, new Vector3(OuterRadius * 2f, 40f, OuterRadius * 2f));
            return rings;
        }
    }
}
