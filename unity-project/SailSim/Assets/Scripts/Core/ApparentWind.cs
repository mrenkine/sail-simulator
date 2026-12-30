using UnityEngine;

namespace SailSim.Core
{
    public static class ApparentWind
    {
        /// <summary>
        /// Wind direction is the compass bearing the wind blows FROM. The returned angle is
        /// relative to the bow: 0 is head to wind, positive is wind over the starboard side.
        /// </summary>
        public static void Compute(
            float trueWindSpeedKnots, float trueWindFromDeg, float headingDeg, float boatSpeedKnots,
            out float apparentWindSpeedKnots, out float apparentWindAngleDeg)
        {
            float trueWindAngleRad = Mathf.DeltaAngle(headingDeg, trueWindFromDeg) * Mathf.Deg2Rad;

            // Vectors point toward the wind's source, so the boat's own headwind adds to the bow component.
            float ahead = trueWindSpeedKnots * Mathf.Cos(trueWindAngleRad) + boatSpeedKnots;
            float starboard = trueWindSpeedKnots * Mathf.Sin(trueWindAngleRad);

            apparentWindSpeedKnots = Mathf.Sqrt(ahead * ahead + starboard * starboard);
            apparentWindAngleDeg = Mathf.Atan2(starboard, ahead) * Mathf.Rad2Deg;
        }
    }
}
