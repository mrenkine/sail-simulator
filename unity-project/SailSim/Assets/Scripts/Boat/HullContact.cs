using SailSim.World;
using UnityEngine;

namespace SailSim.Boat
{
    /// <summary>Stops the hull against pontoons, other boats and the shore.</summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class HullContact : MonoBehaviour
    {
        /// <summary>Room that the fenders keep between the hull and what it lies against.</summary>
        public const float FenderMeters = 0.25f;
        private const float Stiffness = 120000f, Damping = 14000f, Friction = 0.12f;
        private const float ReachMeters = 14f;
        private const float QuietSeconds = 0.8f;
        private const int Stations = 9;

        [SerializeField] private Harbour harbour;
        [SerializeField] private BathymetryLoader bathymetry;

        private readonly Vector2[] outline = new Vector2[Stations * 2];
        private readonly Vector2[] corners = new Vector2[4];
        private Rigidbody body;
        private bool touched;
        private float lastTouch = -10f;

        /// <summary>The hull has hit something. Gives the speed in metres per second.</summary>
        public event System.Action<float> Bumped;

        public bool Touching => Time.time - lastTouch < 0.2f;
        public float LastBumpSpeed { get; private set; }
        public float LastBumpTime { get; private set; } = -100f;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            for (int i = 0; i < Stations; i++)
            {
                float z = Mathf.Lerp(-5f, 5.05f, i / (Stations - 1f));
                outline[i * 2] = new Vector2(-CruiserModel.HalfBeam(z) - FenderMeters, z);
                outline[i * 2 + 1] = new Vector2(CruiserModel.HalfBeam(z) + FenderMeters, z);
            }
        }

        private void FixedUpdate()
        {
            touched = false;
            Vector3 position = transform.position;
            var here = new Vector2(position.x, position.z);
            Vector3 ahead = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            var forward = new Vector2(ahead.x, ahead.z);
            var starboard = new Vector2(forward.y, -forward.x);

            foreach (Vector2 point in outline)
            {
                Vector2 at = here + starboard * point.x + forward * point.y;
                float height = -bathymetry.SampleDepthMeters(at);
                if (height > 0f) Push(at, AwayFromShore(at), Mathf.Min(height * 0.3f, 0.6f));
            }

            foreach (Obstacle obstacle in harbour.Obstacles)
            {
                if ((obstacle.Centre - here).magnitude > obstacle.HalfLength + ReachMeters) continue;
                foreach (Vector2 point in outline)
                {
                    Vector2 at = here + starboard * point.x + forward * point.y;
                    if (obstacle.Contains(at, out Vector2 wayOut, out float depth)) Push(at, wayOut, depth);
                }
                // The corner of a pontoon can poke the hull between two of its points.
                Vector2 along = obstacle.Along * obstacle.HalfLength, across = obstacle.Across * obstacle.HalfWidth;
                corners[0] = obstacle.Centre + along + across;
                corners[1] = obstacle.Centre + along - across;
                corners[2] = obstacle.Centre - along + across;
                corners[3] = obstacle.Centre - along - across;
                foreach (Vector2 corner in corners)
                {
                    float x = Vector2.Dot(corner - here, starboard), z = Vector2.Dot(corner - here, forward);
                    if (z < -5f || z > 5.05f) continue;
                    float depth = CruiserModel.HalfBeam(z) + FenderMeters - Mathf.Abs(x);
                    if (depth > 0f) Push(corner, starboard * -Mathf.Sign(x), depth);
                }
            }
            if (touched) lastTouch = Time.time;
        }

        private Vector2 AwayFromShore(Vector2 at)
        {
            const float step = 4f;
            var slope = new Vector2(
                bathymetry.SampleDepthMeters(at + Vector2.right * step) - bathymetry.SampleDepthMeters(at + Vector2.left * step),
                bathymetry.SampleDepthMeters(at + Vector2.up * step) - bathymetry.SampleDepthMeters(at + Vector2.down * step));
            return slope.normalized;
        }

        /// <summary>Pushes at the height of the centre of mass, so that a bump doesn't make the boat roll.</summary>
        private void Push(Vector2 at, Vector2 wayOut, float depth)
        {
            var point = new Vector3(at.x, body.worldCenterOfMass.y, at.y);
            Vector3 velocity = body.GetPointVelocity(point);
            var moving = new Vector2(velocity.x, velocity.z);
            float outwards = Vector2.Dot(moving, wayOut);
            float force = Mathf.Max(0f, Stiffness * depth - Damping * outwards);
            Vector2 sliding = moving - wayOut * outwards;
            Vector2 push = wayOut * force - Vector2.ClampMagnitude(sliding * (Damping * 0.1f), force * Friction);
            body.AddForceAtPosition(new Vector3(push.x, 0f, push.y), point);

            touched = true;
            if (outwards > -0.25f || Time.time - lastTouch < QuietSeconds) return;
            lastTouch = Time.time;
            LastBumpSpeed = -outwards;
            LastBumpTime = Time.time;
            Bumped?.Invoke(-outwards);
        }
    }
}
