using UnityEngine;

namespace SailSim.Environment
{
    public sealed class WaterSurface : MonoBehaviour
    {
        [SerializeField] private WeatherProvider weatherProvider;
        [SerializeField] private float defaultWaveHeightMeters = 0.8f;
        [SerializeField] private float defaultWavePeriodSeconds = 5.5f;
        [Tooltip("Compass bearing the waves come FROM, like wind direction.")]
        [SerializeField] private float waveDirectionDeg = 45f;
        [SerializeField] private float baseWaterLevelY = 0f;
        private const float Gravity = 9.81f;

        public float SampleHeight(Vector3 worldPosition)
        {
            GetWaveParameters(out float amplitude, out float angularFreq, out float waveNumber, out Vector2 dir);
            float phase = waveNumber * (dir.x * worldPosition.x + dir.y * worldPosition.z) - angularFreq * Time.time;
            return baseWaterLevelY + amplitude * Mathf.Sin(phase);
        }

        public Vector3 SampleNormal(Vector3 worldPosition)
        {
            GetWaveParameters(out float amplitude, out float angularFreq, out float waveNumber, out Vector2 dir);
            float phase = waveNumber * (dir.x * worldPosition.x + dir.y * worldPosition.z) - angularFreq * Time.time;
            float slope = amplitude * waveNumber * Mathf.Cos(phase);
            return new Vector3(-dir.x * slope, 1f, -dir.y * slope).normalized;
        }

        private void GetWaveParameters(out float amplitude, out float angularFreq, out float waveNumber, out Vector2 dir)
        {
            float height = defaultWaveHeightMeters;
            float period = defaultWavePeriodSeconds;
            if (weatherProvider != null && weatherProvider.ActiveSnapshot.waveHeightMeters > 0.01f)
            {
                height = weatherProvider.ActiveSnapshot.waveHeightMeters;
                period = Mathf.Max(2.0f, weatherProvider.ActiveSnapshot.wavePeriodSeconds);
                waveDirectionDeg = weatherProvider.ActiveSnapshot.windDirectionDeg;
            }
            amplitude = height * 0.5f;
            angularFreq = (2f * Mathf.PI) / Mathf.Max(1.0f, period);
            waveNumber = (angularFreq * angularFreq) / Gravity;
            dir = TravelDirection(waveDirectionDeg);
        }

        /// <summary>Unit vector (x = east, y = north) in which waves coming from the given bearing travel.</summary>
        public static Vector2 TravelDirection(float fromDeg)
        {
            float rad = fromDeg * Mathf.Deg2Rad;
            return new Vector2(-Mathf.Sin(rad), -Mathf.Cos(rad));
        }
    }
}
