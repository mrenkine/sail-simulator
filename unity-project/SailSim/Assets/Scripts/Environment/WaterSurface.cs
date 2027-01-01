using System;
using UnityEngine;

namespace SailSim.Environment
{
    /// <summary>
    /// The waves: a swell of several lengths and directions with a short chop raised by the wind. The physics
    /// samples them here and the sea shader draws the same ones.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class WaterSurface : MonoBehaviour
    {
        /// <summary>One train of waves. Must match SeaWaves.cginc.</summary>
        public struct Wave
        {
            public Vector2 Direction;
            public float WaveNumber;
            public float Amplitude;
            public float AngularFrequency;
        }

        private const float Gravity = 9.81f;
        private static readonly int WavesId = Shader.PropertyToID("_SeaWaves");
        private static readonly int PhasesId = Shader.PropertyToID("_SeaPhases");
        private static readonly int WindId = Shader.PropertyToID("_SeaWind");

        // Period compared with the forecast one, angle from the main direction, and share of the energy.
        private static readonly (float period, float angle, float energy)[] Swell =
        {
            (1f, 0f, 0.4f), (1.17f, 13f, 0.18f), (0.86f, -17f, 0.18f), (0.71f, 27f, 0.12f), (0.6f, -36f, 0.08f), (1.34f, -7f, 0.04f)
        };
        // Length in metres, angle from the wind, and height compared with the chop.
        private static readonly (float length, float angle, float height)[] Chop =
        {
            (6.8f, 9f, 1f), (4.7f, -24f, 0.8f), (3.1f, 31f, 0.55f), (2.2f, -8f, 0.4f)
        };

        [SerializeField] private WeatherProvider weatherProvider;
        [SerializeField] private float defaultWaveHeightMeters = 0.8f;
        [SerializeField] private float defaultWavePeriodSeconds = 5.5f;
        [Tooltip("Compass bearing the waves come FROM, like wind direction.")]
        [SerializeField] private float waveDirectionDeg = 45f;
        [SerializeField] private float baseWaterLevelY = 0f;

        private readonly Wave[] waves = new Wave[Swell.Length + Chop.Length];
        private readonly Vector4[] shaderWaves = new Vector4[Swell.Length + Chop.Length];
        private readonly float[] shaderPhases = new float[Swell.Length + Chop.Length];
        private Vector4 builtFor = new(-1f, 0f, 0f, 0f);
        private float builtForWindFrom;
        private float rippleDrift;
        private ShelterMap shelter;

        /// <summary>Where harbour walls keep the waves out. None means open sea everywhere.</summary>
        public ShelterMap Shelter
        {
            get => shelter;
            set
            {
                shelter = value;
                if (value != null) value.ShowToShaders();
                else ShelterMap.ShowNone();
            }
        }

        private void Awake()
        {
            if (shelter == null) ShelterMap.ShowNone();
        }

        private void OnDestroy() => shelter?.Dispose();

        private void Update()
        {
            Refresh();
            for (int i = 0; i < waves.Length; i++)
            {
                Wave wave = waves[i];
                shaderWaves[i] = new Vector4(wave.Direction.x, wave.Direction.y, wave.WaveNumber, wave.Amplitude);
                shaderPhases[i] = Phase(wave);
            }
            float knots = 0f, from = waveDirectionDeg;
            if (weatherProvider != null)
            {
                knots = weatherProvider.WindSpeedKnots;
                from = weatherProvider.ActiveSnapshot.windDirectionDeg;
            }
            // The noise repeats, but the drift is kept small so that it stays precise.
            rippleDrift = Mathf.Repeat(rippleDrift + (0.4f + knots * 0.06f) * Time.deltaTime, 20000f);
            Vector2 downwind = TravelDirection(from);
            Shader.SetGlobalVectorArray(WavesId, shaderWaves);
            Shader.SetGlobalFloatArray(PhasesId, shaderPhases);
            Shader.SetGlobalVector(WindId, new Vector4(downwind.x, downwind.y, knots, rippleDrift));
        }

        public float SampleHeight(Vector3 worldPosition)
        {
            Refresh();
            float height = 0f;
            foreach (Wave wave in waves)
            {
                float phase = wave.WaveNumber * (wave.Direction.x * worldPosition.x + wave.Direction.y * worldPosition.z) - Phase(wave);
                height += wave.Amplitude * (Mathf.Sin(phase) - 0.5f * wave.Amplitude * wave.WaveNumber * Mathf.Cos(2f * phase));
            }
            return baseWaterLevelY + height * (shelter?.Sample(new Vector2(worldPosition.x, worldPosition.z)) ?? 1f);
        }

        private static float Phase(Wave wave) =>
            (float)Math.IEEERemainder(wave.AngularFrequency * Time.timeAsDouble, 2.0 * Math.PI);

        /// <summary>Works the waves out again when the weather has changed.</summary>
        private void Refresh()
        {
            float height = defaultWaveHeightMeters, period = defaultWavePeriodSeconds, from = waveDirectionDeg;
            float windKnots = 0f, windFrom = waveDirectionDeg;
            if (weatherProvider != null)
            {
                MarineWeatherSnapshot weather = weatherProvider.ActiveSnapshot;
                height = weather.waveHeightMeters;
                period = weather.wavePeriodSeconds;
                from = weather.waveDirectionDeg;
                windKnots = weather.windSpeedKnots;
                windFrom = weather.windDirectionDeg;
            }
            var wanted = new Vector4(height, period, from, windKnots);
            if (wanted == builtFor && Mathf.Approximately(windFrom, builtForWindFrom)) return;
            builtFor = wanted;
            builtForWindFrom = windFrom;
            Build(waves, height, period, from, windKnots, windFrom);
        }

        public static Wave[] Build(float height, float period, float from, float windKnots, float windFrom)
        {
            var result = new Wave[Swell.Length + Chop.Length];
            Build(result, height, period, from, windKnots, windFrom);
            return result;
        }

        private static void Build(Wave[] result, float height, float period, float from, float windKnots, float windFrom)
        {
            int i = 0;
            // The forecast height is the mean of the highest third, which is four times the spread of the surface.
            float amplitudeSquared = height * height / 8f;
            foreach ((float ratio, float angle, float energy) in Swell)
            {
                float frequency = 2f * Mathf.PI / (Mathf.Max(2f, period) * ratio);
                float waveNumber = frequency * frequency / Gravity;
                // Steeper than this, a wave breaks.
                float amplitude = Mathf.Min(Mathf.Sqrt(amplitudeSquared * energy), 0.3f / waveNumber);
                result[i++] = Create(from + angle, waveNumber, amplitude);
            }
            float chop = Mathf.Min(0.004f * windKnots, 0.1f);
            foreach ((float length, float angle, float share) in Chop)
                result[i++] = Create(windFrom + angle, 2f * Mathf.PI / length, chop * share);
        }

        private static Wave Create(float from, float waveNumber, float amplitude) => new()
        {
            Direction = TravelDirection(from),
            WaveNumber = waveNumber,
            Amplitude = amplitude,
            AngularFrequency = Mathf.Sqrt(Gravity * waveNumber)
        };

        /// <summary>The period in seconds of waves this high raised by wind. In shorter ones they would break.</summary>
        public static float NaturalPeriod(float heightMeters) => 3.9f * Mathf.Sqrt(Mathf.Max(0f, heightMeters));

        /// <summary>Unit vector (x = east, y = north) in which waves coming from the given bearing travel.</summary>
        public static Vector2 TravelDirection(float fromDeg)
        {
            float rad = fromDeg * Mathf.Deg2Rad;
            return new Vector2(-Mathf.Sin(rad), -Mathf.Cos(rad));
        }
    }
}
