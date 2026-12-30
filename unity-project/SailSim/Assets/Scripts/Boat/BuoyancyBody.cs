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
        [SerializeField] private float waterDrag = 0.9f;
        [SerializeField] private float waterAngularDrag = 1.2f;

        private Rigidbody body;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            body.mass = 5500f;
            body.centerOfMass = new Vector3(0f, -0.7f, 0f);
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
                    body.AddForceAtPosition(buoyantForce, point.position, ForceMode.Force);
                }
            }

            body.linearDamping = submergedCount > 0 ? waterDrag : 0.05f;
            body.angularDamping = submergedCount > 0 ? waterAngularDrag : 0.05f;
        }
    }
}
