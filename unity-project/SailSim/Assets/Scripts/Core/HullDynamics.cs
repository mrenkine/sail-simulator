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
        private const float AirDensityKgPerM3 = 1.225f;

        /// <summary>Total for a 5.5 t cruiser with a metacentric height of about 1.2 m.</summary>
        public const float DefaultRightingMomentPerDegNm = 1150f;
        /// <summary>The part of the total that BuoyancyBody's floaters already provide.</summary>
        private const float BuoyancyRightingMomentPerDegNm = 450f;

        // Hull, cabin and mast area times drag coefficient.
        private const float FrontalWindageM2 = 6f;
        private const float SideWindageM2 = 18f;

        // Tuned so that 3200 N of engine thrust gives about 6.5 knots.
        private const float SurgeResistance = 287f;
        private const float KeelLiftSlope = 2f;
        private const float CrossflowDrag = 1.2f;
        private const float RudderMomentPerSpeedSquared = 1870f;

        private readonly float keelLateralAreaM2;
        private readonly float rightingMomentPerDegNm;

        public HullDynamics(float keelLateralAreaM2 = 5.8f, float rightingMomentPerDegNm = DefaultRightingMomentPerDegNm)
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

        /// <summary>
        /// Righting moment to add to what buoyancy provides.
        /// Heel is positive to port, matching a positive roll around the boat's forward axis.
        /// </summary>
        public float RightingMoment(float heelDeg) =>
            -Mathf.Max(0f, rightingMomentPerDegNm - BuoyancyRightingMomentPerDegNm) * heelDeg;

        /// <summary>A heeled rig shows less area to the wind and spills some of it.</summary>
        public static float HeeledSailFactor(float heelDeg)
        {
            float cos = Mathf.Cos(heelDeg * Mathf.Deg2Rad);
            return cos * cos;
        }

        /// <summary>Wind force on the hull and bare mast: x to starboard, y forward.</summary>
        public static Vector2 Windage(float apparentWindSpeedKnots, float apparentWindAngleDeg)
        {
            float speed = apparentWindSpeedKnots * KnotsToMetersPerSecond;
            float pressure = 0.5f * AirDensityKgPerM3 * speed * speed;
            float angle = apparentWindAngleDeg * Mathf.Deg2Rad;
            return -pressure * new Vector2(SideWindageM2 * Mathf.Sin(angle), FrontalWindageM2 * Mathf.Cos(angle));
        }

        /// <summary>Positive rudder turns to starboard when moving ahead, and to port when moving astern.</summary>
        public static float RudderMoment(float rudder, float forwardSpeed) =>
            Mathf.Clamp(rudder, -1f, 1f) * RudderMomentPerSpeedSquared * forwardSpeed * Mathf.Abs(forwardSpeed);
    }
}
