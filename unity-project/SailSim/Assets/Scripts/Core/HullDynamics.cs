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
        private const float RudderDragPerSpeedSquared = 90f;
        // Turning sweeps the ends of the hull sideways through the water. The first part grows with speed, just as
        // the rudder's grip does, so the turning circle stays about 35 m wide at any speed. The second part is all
        // that slows a turn when the boat has stopped, which is why she keeps swinging for a while.
        private const float YawDampingPerSpeed = 22000f;
        private const float YawDampingPerRate = 187000f;
        /// <summary>Aft of the point the boat turns about.</summary>
        public const float RudderLeverMeters = 4.2f;
        /// <summary>Angle of the rudder when it is hard over.</summary>
        public const float RudderMaxDeg = 35f;
        // Share of the thrust that a hard-over rudder turns sideways.
        private const float PropWashDeflection = 0.35f;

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

        /// <summary>
        /// The propeller blows water over the rudder, so the boat answers the helm before she moves. Going astern
        /// it blows the other way and doesn't help.
        /// </summary>
        public static float PropWashMoment(float rudder, float thrustNewtons) =>
            Mathf.Clamp(rudder, -1f, 1f) * Mathf.Max(0f, thrustNewtons) * PropWashDeflection * RudderLeverMeters;

        /// <summary>Resistance of the hull to turning. The rate is in radians per second.</summary>
        public static float YawDamping(float yawRate, float forwardSpeed) =>
            -yawRate * (YawDampingPerSpeed * Mathf.Abs(forwardSpeed) + YawDampingPerRate * Mathf.Abs(yawRate));

        /// <summary>A rudder that is hard over brakes the boat.</summary>
        public static float RudderDrag(float rudder, float forwardSpeed) =>
            -rudder * rudder * RudderDragPerSpeedSquared * forwardSpeed * Mathf.Abs(forwardSpeed);
    }
}
