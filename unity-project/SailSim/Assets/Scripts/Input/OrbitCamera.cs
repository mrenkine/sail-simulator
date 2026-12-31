using SailSim.Environment;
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

        [Tooltip("The view button steps through these distances.")]
        [SerializeField] private float[] zoomDistances = { 18f, 30f, 12f };

        private WaterSurface water;
        private int zoomIndex;
        private float yawDeg;
        private float pitchDeg = 22f;

        private void Awake() => water = FindAnyObjectByType<WaterSurface>();

        private void LateUpdate()
        {
            if (target == null) return;
            if (sailInput != null)
            {
                if (sailInput.ViewPressed && zoomDistances.Length > 0)
                {
                    zoomIndex = (zoomIndex + 1) % zoomDistances.Length;
                    distance = zoomDistances[zoomIndex];
                }
                Vector2 delta = sailInput.CameraOrbitDelta;
                yawDeg += delta.x * yawSpeedDegPerSec * Time.deltaTime;
                pitchDeg = Mathf.Clamp(pitchDeg - delta.y * pitchSpeedDegPerSec * Time.deltaTime, minPitchDeg, maxPitchDeg);
            }
            Quaternion rotation = Quaternion.Euler(pitchDeg, target.eulerAngles.y + yawDeg, 0f);
            Vector3 pivot = target.position + Vector3.up * heightOffset;
            Vector3 position = pivot - (rotation * Vector3.forward * distance);
            if (water != null) position.y = Mathf.Max(position.y, water.SampleHeight(position) + 1f);
            transform.position = position;
            transform.LookAt(pivot);
        }
    }
}
