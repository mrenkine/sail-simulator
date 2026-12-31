using UnityEngine;

namespace SailSim.Core
{
    /// <summary>How one sail stands to the wind. The physics, the drawing, the telltales and the sounds all use it.</summary>
    public readonly struct SailTrimState
    {
        /// <summary>Angle from the centreline, positive when the sail is out to port.</summary>
        public readonly float AngleDeg;
        /// <summary>0 when the sail flogs and 1 when the wind fills it.</summary>
        public readonly float Fill;
        /// <summary>Held out on the windward side.</summary>
        public readonly bool Backed;
        /// <summary>Share of the area that drives the boat. A backed sail only drives when running.</summary>
        public readonly float Drive;
        /// <summary>Flutter of the windward telltale, from 0 to 1: the sail is eased too far.</summary>
        public readonly float WindwardFlutter;
        /// <summary>Flutter of the leeward telltale, from 0 to 1: the sail is sheeted in too hard.</summary>
        public readonly float LeewardFlutter;

        public SailTrimState(float angleDeg, float fill, bool backed, float drive, float windwardFlutter, float leewardFlutter)
        {
            AngleDeg = angleDeg;
            Fill = fill;
            Backed = backed;
            Drive = drive;
            WindwardFlutter = windwardFlutter;
            LeewardFlutter = leewardFlutter;
        }

        /// <summary>The same sail part of the way there: <paramref name="arrived"/> goes from 0 to 1.</summary>
        public SailTrimState At(float angleDeg, float arrived) => new(
            angleDeg, Fill * arrived, Backed, Drive * arrived, Mathf.Max(WindwardFlutter, 1f - arrived), LeewardFlutter * arrived);
    }

    public static class SailTrim
    {
        public const float ClosestAngleDeg = 6f;
        public const float WidestAngleDeg = 80f;
        /// <summary>A sail stays on its side until the wind is this far past dead astern.</summary>
        private const float ByTheLeeDeg = 10f;

        /// <summary>How far out from the centreline the sheet lets the sail go.</summary>
        public static float SheetLimitDeg(float trim) => Mathf.Lerp(ClosestAngleDeg, WidestAngleDeg, trim);

        /// <summary>The sheet that is just tight with the sail at this angle.</summary>
        public static float TautTrim(float angleDeg) => Mathf.InverseLerp(ClosestAngleDeg, WidestAngleDeg, Mathf.Abs(angleDeg));

        /// <summary>
        /// Which side the sails belong on: 1 is port, for wind over the starboard side, and -1 is starboard.
        /// </summary>
        public static int LeewardSide(int currentSide, float apparentWindAngleDeg)
        {
            int side = apparentWindAngleDeg >= 0f ? 1 : -1;
            bool byTheLee = Mathf.Abs(apparentWindAngleDeg) > 180f - ByTheLeeDeg;
            return currentSide != 0 && byTheLee ? currentSide : side;
        }

        /// <summary>The sheet sets how far out the sail can go, and the wind blows it out to that limit.</summary>
        public static SailTrimState Evaluate(float trim, bool backed, float apparentWindAngleDeg, int leewardSide)
        {
            // 0 is head to wind on the sail's own tack, 90 is abeam and 180 is astern.
            float wind = apparentWindAngleDeg * leewardSide;
            if (wind < 0f) wind += 360f;
            float limit = SheetLimitDeg(trim);

            if (backed)
            {
                float filled = Mathf.Clamp01(Mathf.Sin(Mathf.Min(wind + limit, 180f) * Mathf.Deg2Rad) * 2f);
                float drive = Mathf.InverseLerp(120f, 150f, wind);
                return new SailTrimState(-leewardSide * limit, Mathf.Max(filled, drive), true, drive, 0f, 0f);
            }

            float fill = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2f, 14f, wind - limit));
            float error = trim - SailAerodynamics.OptimalTrim(wind);
            float windward = Mathf.Max(
                Mathf.InverseLerp(0.06f, 0.2f, error), Mathf.InverseLerp(28f, 20f, wind), 1f - fill);
            float leeward = Mathf.InverseLerp(0.06f, 0.2f, -error);
            return new SailTrimState(leewardSide * Mathf.Min(limit, wind), fill, false, fill, windward, leeward);
        }

        /// <summary>
        /// Push on a sail held to windward, in newtons: x to starboard, y forward. It acts square to the sail,
        /// so it stops the boat and pushes that end of it to leeward.
        /// </summary>
        public static Vector2 BackedForce(float areaM2, float trim, float apparentWindSpeedKnots, float apparentWindAngleDeg, int leewardSide)
        {
            float wind = apparentWindAngleDeg * leewardSide;
            if (wind < 0f) wind += 360f;
            float angle = SheetLimitDeg(trim) * Mathf.Deg2Rad;
            float speed = apparentWindSpeedKnots * HullDynamics.KnotsToMetersPerSecond;
            float push = 0.5f * 1.225f * speed * speed * areaM2 * 1.1f * Mathf.Max(0f, Mathf.Sin(wind * Mathf.Deg2Rad + angle));
            return push * new Vector2(-leewardSide * Mathf.Cos(angle), -Mathf.Sin(angle));
        }
    }
}
