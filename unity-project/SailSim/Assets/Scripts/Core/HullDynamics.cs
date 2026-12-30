using UnityEngine;

namespace SailSim.Core
{
    /// <summary>
    /// Forces on the hull, in newtons and newton-metres. Speeds are in m/s relative to the boat:
    /// positive forward and positive to starboard.
    /// </summary>
    public sealed class HullDynamics
    {
        public const float KnotsToMetersPerSecond = 0.514444f;
        private const float WaterDensityKgPerM3 = 1025f;

        // Tuned so that 3200 N of engine thrust gives about 6.5 knots.
        private const float SurgeResistance = 287f;
        private const float KeelLiftSlope = 2f;
        private const float CrossflowDrag = 1.2f;
        private const float RudderMomentPerSpeedSquared = 1870f;

        private readonly float keelLateralAreaM2;
        private readonly float rightingMomentPerDegNm;

        public HullDynamics(float keelLateralAreaM2 = 5.8f, float rightingMomentPerDegNm = 1850f)
        {
            this.keelLateralAreaM2 = keelLateralAreaM2;
            this.rightingMomentPerDegNm = rightingMomentPerDegNm;
        }

        /// <summary>Sail thrust that balances hull resistance exactly at the given speed.</summary>
        public static float ThrustForSpeed(float targetSpeed) => SurgeResistance * targetSpeed * Mathf.Abs(targetSpeed);

        public static float SurgeDrag(float forwardSpeed) => -SurgeResistance * forwardSpeed * Mathf.Abs(forwardSpeed);

        /// <summary>The keel resists sideways motion, and resists it more the faster the boat moves ahead.</summary>
        public float LateralResistance(float forwardSpeed, float starboardSpeed)
        {
            float halfRhoArea = 0.5f * WaterDensityKgPerM3 * keelLateralAreaM2;
            return -halfRhoArea * starboardSpeed *
                   (KeelLiftSlope * Mathf.Abs(forwardSpeed) + CrossflowDrag * Mathf.Abs(starboardSpeed));
        }

        /// <summary>Heel is positive to port, matching a positive roll around the boat's forward axis.</summary>
        public float RightingMoment(float heelDeg) => -rightingMomentPerDegNm * heelDeg;

        /// <summary>Positive rudder turns to starboard when moving ahead, and to port when moving astern.</summary>
        public static float RudderMoment(float rudder, float forwardSpeed) =>
            Mathf.Clamp(rudder, -1f, 1f) * RudderMomentPerSpeedSquared * forwardSpeed * Mathf.Abs(forwardSpeed);
    }
}
