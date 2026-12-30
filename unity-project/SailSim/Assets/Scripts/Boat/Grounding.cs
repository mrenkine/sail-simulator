using SailSim.World;
using UnityEngine;

namespace SailSim.Boat
{
    /// <summary>Measures the depth under the boat and holds it back when the keel touches the bottom.</summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class Grounding : MonoBehaviour
    {
        [SerializeField] private BathymetryLoader bathymetry;
        [SerializeField] private float draftMeters = 1.95f;
        [Tooltip("Share of speed lost per second for each metre the keel is into the bottom, plus one.")]
        [SerializeField] private float bottomDragPerSecond = 4f;

        private Rigidbody body;

        public float DepthMeters { get; private set; }
        public float DraftMeters => draftMeters;
        public bool IsAground => DepthMeters < draftMeters;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            Measure();
        }

        private void FixedUpdate()
        {
            Measure();
            if (!IsAground) return;
            Vector3 velocity = body.linearVelocity;
            velocity.y = 0f;
            // Capped so that a single physics step can stop the boat but never reverse it.
            float drag = Mathf.Min(bottomDragPerSecond * (1f + draftMeters - DepthMeters), 1f / Time.fixedDeltaTime);
            body.AddForce(-velocity * drag, ForceMode.Acceleration);
        }

        private void Measure() =>
            DepthMeters = bathymetry.SampleDepthMeters(new Vector2(transform.position.x, transform.position.z));
    }
}
