using UnityEngine;

namespace SailSim.Environment
{
    /// <summary>Makes the wind breathe between lulls and gusts, and swing a few degrees, around the forecast.</summary>
    public static class GustModel
    {
        private const float MaxShiftDeg = 9f;

        /// <summary>
        /// Speed in knots and direction change in degrees at a time. The speed reaches the forecast gusts at the
        /// peaks, drops by about half as much in the lulls, and averages close to the forecast wind.
        /// </summary>
        public static void Evaluate(float meanKnots, float gustKnots, float timeSeconds, out float knots, out float shiftDeg)
        {
            float range = Mathf.Max(0f, gustKnots - meanKnots);
            // Long swells of about half a minute with shorter puffs on top.
            float slow = Noise(timeSeconds / 28f, 3.7f);
            float quick = Noise(timeSeconds / 8f, 41.3f);
            float strength = Mathf.Clamp(slow * 0.75f + quick * 0.45f, -1f, 1f);
            knots = Mathf.Max(0f, meanKnots + range * (strength > 0f ? strength : strength * 0.5f));

            // Steady wind doesn't swing either.
            float unsteady = Mathf.Clamp01(range / Mathf.Max(1f, meanKnots * 0.3f));
            shiftDeg = MaxShiftDeg * unsteady *
                       Mathf.Clamp(Noise(timeSeconds / 55f, 77.1f) * 0.8f + Noise(timeSeconds / 13f, 12.9f) * 0.3f, -1f, 1f);
        }

        /// <summary>Smooth noise between about -1 and 1.</summary>
        private static float Noise(float x, float row) => Mathf.Clamp((Mathf.PerlinNoise(x, row) - 0.5f) * 2.6f, -1f, 1f);
    }
}
