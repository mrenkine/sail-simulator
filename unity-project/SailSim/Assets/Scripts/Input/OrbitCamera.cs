using UnityEngine;

namespace SailSim.Input
{
    public sealed class OrbitCamera : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private XboxSailInput sailInput;
        [SerializeField] private float distance = 18f;
        [SerializeField] private float heightOffset = 3.5f;
        [SerializeField] private float yawSpeedDegPerSec = 90f;
        [SerializeField] private float pitchSpeedDegPerSec = 60f;
        [SerializeField] private float minPitchDeg = 8f;
        [SerializeField] private float maxPitchDeg = 70f;

        private float yawDeg;
        private float pitchDeg = 22f;

        private void LateUpdate()
        {
            if (target == null) return;
            if (sailInput != null)
            {
                Vector2 delta = sailInput.CameraOrbitDelta;
                yawDeg += delta.x * yawSpeedDegPerSec * Time.deltaTime;
                pitchDeg = Mathf.Clamp(pitchDeg - delta.y * pitchSpeedDegPerSec * Time.deltaTime, minPitchDeg, maxPitchDeg);
            }
            Quaternion rotation = Quaternion.Euler(pitchDeg, target.eulerAngles.y + yawDeg, 0f);
            Vector3 pivot = target.position + Vector3.up * heightOffset;
            transform.position = pivot - (rotation * Vector3.forward * distance);
            transform.LookAt(pivot);
        }
    }
}
