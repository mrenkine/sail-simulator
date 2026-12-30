using UnityEngine;

namespace SailSim.Boat
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed class AuxiliaryEngine : MonoBehaviour
    {
        [SerializeField] private bool engineRunning;
        [SerializeField] private float maxThrustNewtons = 3200f;
        [SerializeField, Range(-1f, 1f)] private float throttle;

        private Rigidbody body;
        public bool EngineRunning => engineRunning;
        public float Throttle => throttle;
        public float ThrustNewtons => engineRunning ? throttle * maxThrustNewtons : 0f;

        private void Awake() => body = GetComponent<Rigidbody>();
        public void SetEngineRunning(bool running) => engineRunning = running;
        public void SetThrottle(float value) => throttle = Mathf.Clamp(value, -1f, 1f);

        private void FixedUpdate()
        {
            if (engineRunning)
                body.AddForce(Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized * ThrustNewtons);
        }
    }
}
