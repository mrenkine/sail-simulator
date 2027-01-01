using System;
using Newtonsoft.Json;
using UnityEngine;

namespace SailSim.Core
{
    [Serializable]
    public sealed class PolarDataset
    {
        [JsonProperty("vessel_id")] public string vesselId;
        [JsonProperty("true_wind_speeds_knots")] public float[] trueWindSpeedsKnots;
        [JsonProperty("true_wind_angles_deg")] public float[] trueWindAnglesDeg;
        [JsonProperty("boat_speed_knots_matrix")] public float[][] boatSpeedKnotsMatrix;
        [JsonProperty("safety_limits")] public PolarSafetyLimits safetyLimits;
    }

    [Serializable]
    public sealed class PolarSafetyLimits
    {
        [JsonProperty("optimal_beat_angle_deg")] public float optimalBeatAngleDeg;
        [JsonProperty("accidental_jibe_tws_threshold_knots")] public float accidentalJibeTwsThresholdKnots;
        [JsonProperty("accidental_jibe_twa_range_deg")] public float[] accidentalJibeTwaRangeDeg;
    }

    public sealed class PolarTable
    {
        private readonly PolarDataset dataset;
        public PolarSafetyLimits SafetyLimits => dataset?.safetyLimits;

        public PolarTable(PolarDataset dataset)
        {
            this.dataset = dataset ?? throw new ArgumentNullException(nameof(dataset));
        }

        public static PolarTable FromJson(string json)
        {
            var data = JsonConvert.DeserializeObject<PolarDataset>(json);
            return new PolarTable(data);
        }

        public float EvaluateTargetSpeedKnots(float trueWindSpeedKnots, float trueWindAngleDeg)
        {
            float[] twsAxis = dataset.trueWindSpeedsKnots;
            float[] twaAxis = dataset.trueWindAnglesDeg;
            float[][] matrix = dataset.boatSpeedKnotsMatrix;

            if (twsAxis == null || twaAxis == null || matrix == null || twsAxis.Length < 2 || twaAxis.Length < 2)
                return 0f;

            float tws = Mathf.Clamp(trueWindSpeedKnots, twsAxis[0], twsAxis[^1]);
            float twa = Mathf.Clamp(Mathf.Abs(trueWindAngleDeg), twaAxis[0], twaAxis[^1]);

            int twsLow = FindLowerIndex(twsAxis, tws);
            int twsHigh = Mathf.Min(twsLow + 1, twsAxis.Length - 1);
            int twaLow = FindLowerIndex(twaAxis, twa);
            int twaHigh = Mathf.Min(twaLow + 1, twaAxis.Length - 1);

            float twsT = twsHigh == twsLow ? 0f : (tws - twsAxis[twsLow]) / (twsAxis[twsHigh] - twsAxis[twsLow]);
            float twaT = twaHigh == twaLow ? 0f : (twa - twaAxis[twaLow]) / (twaAxis[twaHigh] - twaAxis[twaLow]);

            float q00 = matrix[twaLow][twsLow];
            float q01 = matrix[twaLow][twsHigh];
            float q10 = matrix[twaHigh][twsLow];
            float q11 = matrix[twaHigh][twsHigh];

            float r0 = Mathf.Lerp(q00, q01, twsT);
            float r1 = Mathf.Lerp(q10, q11, twsT);
            float speed = Mathf.Lerp(r0, r1, twaT);
            // Lighter than the table covers, the speed fades away with the wind.
            return trueWindSpeedKnots < twsAxis[0] ? speed * Mathf.Max(0f, trueWindSpeedKnots) / twsAxis[0] : speed;
        }

        private static int FindLowerIndex(float[] sortedAxis, float value)
        {
            for (int i = 0; i < sortedAxis.Length - 1; i++)
            {
                if (value >= sortedAxis[i] && value <= sortedAxis[i + 1])
                    return i;
            }
            return sortedAxis.Length - 2;
        }
    }
}
