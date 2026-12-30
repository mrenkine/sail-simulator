using UnityEngine;

namespace SailSim.Boat
{
    public enum AnchorState
    {
        Raised,
        Holding,
        Dragging,
        /// <summary>The water is too deep for the chain to reach the bottom.</summary>
        Hanging
    }

    /// <summary>Holds the bow to a point on the seabed, and drags when the pull is too strong.</summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class Anchor : MonoBehaviour
    {
        private const float FullHoldingScope = 5f;

        [SerializeField] private RiggingController rigging;
        [SerializeField] private Grounding grounding;
        [SerializeField] private float bowOffsetMeters = 4.9f;
        [SerializeField] private float chainOnBoardMeters = 60f;
        [Tooltip("With chain out for five times the depth. Less chain holds less.")]
        [SerializeField] private float maxHoldingNewtons = 9000f;
        [SerializeField] private float stiffnessNewtonsPerMeter = 1000f;
        [SerializeField] private float dampingNewtonsPerMeterPerSecond = 2000f;

        private Rigidbody body;
        private Vector2 seabedPoint;
        private float swingRadius;
        private float holdingNewtons;

        public AnchorState State { get; private set; }

        private void Awake() => body = GetComponent<Rigidbody>();

        private void FixedUpdate()
        {
            if (!rigging.AnchorDeployed)
            {
                State = AnchorState.Raised;
                return;
            }

            Vector3 bow = transform.TransformPoint(new Vector3(0f, body.centerOfMass.y, bowOffsetMeters));
            // An anchor that hangs free bites once the boat reaches shallower water.
            if (State is AnchorState.Raised or AnchorState.Hanging) Drop(new Vector2(bow.x, bow.z));
            if (State != AnchorState.Hanging) Pull(bow);
        }

        private void Drop(Vector2 position)
        {
            float depth = Mathf.Max(1f, grounding.DepthMeters);
            float chain = ChainLength(depth, chainOnBoardMeters);
            if (chain <= depth)
            {
                State = AnchorState.Hanging;
                return;
            }

            seabedPoint = position;
            swingRadius = Mathf.Sqrt(chain * chain - depth * depth);
            holdingNewtons = maxHoldingNewtons * HoldingFactor(chain / depth);
            State = AnchorState.Holding;
        }

        private void Pull(Vector3 bow)
        {
            State = AnchorState.Holding;
            Vector2 toAnchor = seabedPoint - new Vector2(bow.x, bow.z);
            float stretch = toAnchor.magnitude - swingRadius;
            if (stretch <= 0f) return;

            Vector2 direction = toAnchor.normalized;
            float maxStretch = holdingNewtons / stiffnessNewtonsPerMeter;
            if (stretch > maxStretch)
            {
                State = AnchorState.Dragging;
                seabedPoint -= direction * (stretch - maxStretch);
                stretch = maxStretch;
            }

            Vector3 velocity = body.GetPointVelocity(bow);
            float outwardSpeed = Mathf.Max(0f, -Vector2.Dot(new Vector2(velocity.x, velocity.z), direction));
            float force = Mathf.Min(
                holdingNewtons, stretch * stiffnessNewtonsPerMeter + outwardSpeed * dampingNewtonsPerMeterPerSecond);
            body.AddForceAtPosition(new Vector3(direction.x, 0f, direction.y) * force, bow);
        }

        public static float ChainLength(float depthMeters, float chainOnBoardMeters) =>
            Mathf.Min(depthMeters * FullHoldingScope, chainOnBoardMeters);

        /// <summary>Scope is chain length divided by depth. A short chain pulls the anchor upward and holds less.</summary>
        public static float HoldingFactor(float scope) => Mathf.Clamp01((scope - 1f) / (FullHoldingScope - 1f));
    }
}
