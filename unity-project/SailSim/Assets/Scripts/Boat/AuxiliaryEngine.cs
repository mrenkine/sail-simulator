using SailSim.Input;
using UnityEngine;

namespace SailSim.Boat
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed class AuxiliaryEngine : MonoBehaviour
    {
        [SerializeField] private XboxSailInput sailInput;
        [SerializeField] private bool engineRunning = true;
        [SerializeField] private float maxThrustNewtons = 3200f;
        [SerializeField] private float rudderTorque = 1800f;
        [SerializeField, Range(-1f, 1f)] private float throttle;

        private Rigidbody body;
        public bool EngineRunning => engineRunning;
        public float Throttle => throttle;

        private void Awake() => body = GetComponent<Rigidbody>();
        public void SetEngineRunning(bool running) => engineRunning = running;
        public void SetThrottle(float value) => throttle = Mathf.Clamp(value, -1f, 1f);

        private void FixedUpdate()
        {
            float rudder = sailInput != null ? sailInput.RudderInput : 0f;
            if (engineRunning && Mathf.Abs(throttle) > 0.01f)
                body.AddForce(transform.forward * (throttle * maxThrustNewtons), ForceMode.Force);
            if (Mathf.Abs(rudder) > 0.01f)
                body.AddTorque(Vector3.up * (rudder * rudderTorque), ForceMode.Force);
        }
    }
}
