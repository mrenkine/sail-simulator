using SailSim.Environment;
using UnityEngine;

namespace SailSim.Boat
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed class BuoyancyBody : MonoBehaviour
    {
        [SerializeField] private WaterSurface waterSurface;
        [SerializeField] private Transform[] floaterPoints;
        [SerializeField] private float depthBeforeSubmergedMeters = 0.8f;
        [SerializeField] private float displacementAmount = 1.6f;
        [Tooltip("Damps bobbing only. PhysicsEngine handles resistance to moving through the water.")]
        [SerializeField] private float heaveDampingPerSecond = 2f;
        [SerializeField] private float waterAngularDrag = 1.2f;

        private Rigidbody body;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            body.mass = 5500f;
            body.centerOfMass = new Vector3(0f, -0.7f, 0f);
            // Pitch, yaw and roll inertia, including some of the water that moves with the hull.
            body.inertiaTensor = new Vector3(50000f, 50000f, 15000f);
            body.inertiaTensorRotation = Quaternion.identity;
            body.linearDamping = 0f;
        }

        private void FixedUpdate()
        {
            if (waterSurface == null || floaterPoints == null || floaterPoints.Length == 0) return;

            float pointCount = floaterPoints.Length;
            int submergedCount = 0;

            foreach (Transform point in floaterPoints)
            {
                if (point == null) continue;
                float waveHeight = waterSurface.SampleHeight(point.position);
                if (point.position.y < waveHeight)
                {
                    submergedCount++;
                    float displacementMultiplier = Mathf.Clamp01((waveHeight - point.position.y) / depthBeforeSubmergedMeters) * displacementAmount;
                    Vector3 buoyantForce = Vector3.up * (Mathf.Abs(Physics.gravity.y) * body.mass / pointCount * displacementMultiplier);
                    float damping = body.GetPointVelocity(point.position).y * heaveDampingPerSecond * body.mass / pointCount;
                    body.AddForceAtPosition(buoyantForce + Vector3.down * damping, point.position, ForceMode.Force);
                }
            }

            // Only pitching and rolling. HullDynamics works out how the water resists turning.
            body.angularDamping = 0f;
            if (submergedCount == 0) return;
            Vector3 rate = transform.InverseTransformDirection(body.angularVelocity);
            Vector3 inertia = body.inertiaTensor;
            body.AddRelativeTorque(-waterAngularDrag * new Vector3(rate.x * inertia.x, 0f, rate.z * inertia.z));
        }
    }
}
