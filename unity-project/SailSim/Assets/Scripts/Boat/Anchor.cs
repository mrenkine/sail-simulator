using UnityEngine;

namespace SailSim.Boat
{
    public enum AnchorState
    {
        Raised,
        Holding,
        Dragging,
        /// <summary>The water is too deep for the chain to reach the bottom.</summary>
        Hanging,
        /// <summary>On the way down.</summary>
        Lowering,
        /// <summary>On the way up, no longer holding.</summary>
        Weighing
    }

    /// <summary>Holds the bow to a point on the seabed, and drags when the pull is too strong.</summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class Anchor : MonoBehaviour
    {
        private const float FullHoldingScope = 5f;
        /// <summary>From the bow roller down to the water.</summary>
        private const float RollerHeightMeters = 1.4f;

        [SerializeField] private RiggingController rigging;
        [SerializeField] private Grounding grounding;
        [SerializeField] private float bowOffsetMeters = 4.9f;
        [SerializeField] private float chainOnBoardMeters = 60f;
        [Tooltip("With chain out for five times the depth. Less chain holds less.")]
        [SerializeField] private float maxHoldingNewtons = 9000f;
        [SerializeField] private float stiffnessNewtonsPerMeter = 1000f;
        [SerializeField] private float dampingNewtonsPerMeterPerSecond = 2000f;

        private Rigidbody body;
        private float swingRadius;
        private float holdingNewtons;

        public AnchorState State { get; private set; }
        /// <summary>How far the anchor is below the bow roller.</summary>
        public float LoweredMeters { get; private set; }
        /// <summary>Where the anchor lies: x is east and y is north.</summary>
        public Vector2 SeabedPoint { get; private set; }
        /// <summary>0 when the chain hangs slack from the bow and 1 when it is stretched out.</summary>
        public float ChainTension { get; private set; }

        private void Awake() => body = GetComponent<Rigidbody>();

        /// <summary>Puts the anchor back on the bow at once.</summary>
        public void Stow()
        {
            State = AnchorState.Raised;
            LoweredMeters = ChainTension = 0f;
        }

        private void FixedUpdate()
        {
            if (!rigging.AnchorDeployed)
            {
                Move(0f);
                State = LoweredMeters > 0f ? AnchorState.Weighing : AnchorState.Raised;
                return;
            }

            Vector3 bow = transform.TransformPoint(new Vector3(0f, body.centerOfMass.y, bowOffsetMeters));
            if (State is AnchorState.Holding or AnchorState.Dragging) Pull(bow);
            else Lower(new Vector2(bow.x, bow.z));
        }

        /// <summary>Lowers the anchor until it bites. One that hangs free bites in shallower water.</summary>
        private void Lower(Vector2 position)
        {
            float depth = Mathf.Max(1f, grounding.DepthMeters);
            float chain = ChainLength(depth, chainOnBoardMeters);
            bool reaches = chain > depth;
            float lowest = reaches ? depth + RollerHeightMeters : chainOnBoardMeters;
            Move(lowest);
            if (LoweredMeters < lowest)
            {
                State = AnchorState.Lowering;
                return;
            }
            if (!reaches)
            {
                State = AnchorState.Hanging;
                return;
            }

            SeabedPoint = position;
            swingRadius = Mathf.Sqrt(chain * chain - depth * depth);
            holdingNewtons = maxHoldingNewtons * HoldingFactor(chain / depth);
            State = AnchorState.Holding;
        }

        /// <summary>Slow while it can be seen above the water, and faster below so that nobody has to wait.</summary>
        private void Move(float target)
        {
            float speed = LoweredMeters < RollerHeightMeters + 0.5f ? 0.6f : 2.5f;
            LoweredMeters = Mathf.MoveTowards(LoweredMeters, target, speed * Time.fixedDeltaTime);
        }

        private void Pull(Vector3 bow)
        {
            State = AnchorState.Holding;
            Vector2 toAnchor = SeabedPoint - new Vector2(bow.x, bow.z);
            ChainTension = Mathf.Clamp01(toAnchor.magnitude / swingRadius);
            float stretch = toAnchor.magnitude - swingRadius;
            if (stretch <= 0f) return;

            Vector2 direction = toAnchor.normalized;
            float maxStretch = holdingNewtons / stiffnessNewtonsPerMeter;
            if (stretch > maxStretch)
            {
                State = AnchorState.Dragging;
                SeabedPoint -= direction * (stretch - maxStretch);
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
