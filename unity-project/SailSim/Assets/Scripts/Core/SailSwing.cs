using UnityEngine;

namespace SailSim.Core
{
    /// <summary>
    /// Swings one sail about its luff, from the moments of the wind, gravity and the sheet on the mass of the sail,
    /// its boom and the air that moves with them. Nothing decides when the boom gybes: it crosses once the wind
    /// gets behind the sail, sooner the further in it is sheeted.
    /// </summary>
    public sealed class SailSwing
    {
        private const float AirDensity = 1.225f, Gravity = 9.81f;
        // Normal force of a full sail, square to the wind or stalled.
        private const float NormalForce = 1.2f;
        // By the lee the wind meets the leech first. A flat sail would hold until the wind blew along it, but the belly
        // and the twist let the wind behind the leech at about this share of the sail's angle.
        private const float LeechShare = 0.3f;
        // Friction of the gooseneck and the blocks, in N m per rad/s.
        private const float Friction = 25f;
        private const float HandDegPerSecond = 120f;
        private const float Bounce = 0.2f;
        /// <summary>A sail that bounces less than this far off its sheet is resting against it.</summary>
        private const float RestingDeg = 2f;

        private readonly float fullAreaM2, leverMeters, sparKg, sparMeters, sailInertia;
        private float speed;
        private bool started, resting;

        /// <summary>A 34 m² mainsail on a 4.2 m boom of 35 kg.</summary>
        public static SailSwing Mainsail() => new(34f, 1.5f, 35f, 4.2f, 255f);

        /// <summary>A 28 m² genoa, which has no boom.</summary>
        public static SailSwing Headsail() => new(28f, 1.6f, 0f, 0f, 290f);

        /// <param name="leverMeters">From the luff to the middle of the wind's push.</param>
        /// <param name="sailInertia">In kg m², of the cloth and of the air that has to move with it.</param>
        private SailSwing(float fullAreaM2, float leverMeters, float sparKg, float sparMeters, float sailInertia)
        {
            this.fullAreaM2 = fullAreaM2;
            this.leverMeters = leverMeters;
            this.sparKg = sparKg;
            this.sparMeters = sparMeters;
            this.sailInertia = sailInertia;
        }

        /// <summary>Positive when the sail is out to port.</summary>
        public float AngleDeg { get; private set; }

        /// <summary>How firmly the wind holds the sail out on its side, from 1 to -1, when it takes it across.</summary>
        public float Hold { get; private set; } = 1f;

        /// <summary>Of the last stop against the sheet, in N m s, positive when swinging to port. The boat takes it.</summary>
        public float StopImpulse { get; private set; }

        /// <summary>How hard the wind pushes a sail away from the centreline, from 1 to -1, when it pushes it back.</summary>
        /// <param name="angleDeg">How far the sail is out, from 0.</param>
        /// <param name="windDeg">0 is ahead, 90 abeam on the other side from the sail, 180 astern and 270 abeam on the sail's side.</param>
        public static float Push(float angleDeg, float windDeg)
        {
            if (windDeg > 270f) return -Mathf.Sin(Mathf.Min(360f - windDeg + angleDeg, 90f) * Mathf.Deg2Rad);
            float incidence = windDeg - angleDeg;
            if (incidence <= 90f) return Mathf.Sin(incidence * Mathf.Deg2Rad);
            float crossing = 90f - (1f - LeechShare) * angleDeg;
            return Mathf.Cos(Mathf.Min((incidence - 90f) / crossing, 2f) * 90f * Mathf.Deg2Rad);
        }

        /// <summary>
        /// Moves the sail for one step and returns how it stands now. It draws only once it has crossed over.
        /// </summary>
        /// <param name="areaM2">What is hoisted. A reefed sail is pushed less, and the boom weighs the same.</param>
        /// <param name="heelDeg">Positive to port. The boom falls to the low side.</param>
        /// <param name="held">Made fast, so that the wind can't move it.</param>
        /// <param name="slamDegPerSecond">How fast the sail was swinging when the sheet stopped it, or 0.</param>
        public SailTrimState Step(
            float deltaTime, SailTrimState trim, float sheetLimitDeg, float areaM2, float windKnots, float windAngleDeg, float heelDeg,
            int leewardSide, bool held, out float slamDegPerSecond)
        {
            slamDegPerSecond = StopImpulse = 0f;
            if (!started)
            {
                started = true;
                AngleDeg = trim.AngleDeg;
            }
            if (trim.Backed || held)
            {
                speed = 0f;
                Hold = 1f;
                float target = trim.Backed ? trim.AngleDeg : sheetLimitDeg * leewardSide;
                AngleDeg = Mathf.MoveTowards(AngleDeg, target, HandDegPerSecond * deltaTime);
                return trim.At(AngleDeg, 1f);
            }

            // The push is measured away from the centreline, on the side where the sail is now.
            int side = AngleDeg > 0f || (AngleDeg == 0f && leewardSide >= 0) ? 1 : -1;
            Hold = Push(AngleDeg * side, Mathf.Repeat(windAngleDeg * side, 360f));
            float share = areaM2 / fullAreaM2;
            float inertia = sparKg * sparMeters * sparMeters / 3f + sailInertia * Mathf.Max(0.05f, share);
            float wind = windKnots * HullDynamics.KnotsToMetersPerSecond, sailSpeed = speed * leverMeters;
            // A sail that swings fast leaves part of the wind behind, which is what limits its speed.
            float windMoment = 0.5f * AirDensity * NormalForce * areaM2 * leverMeters *
                               (Hold * side * wind * wind - (wind + Mathf.Abs(sailSpeed)) * sailSpeed);
            float weightMoment = sparKg * Gravity * sparMeters * 0.5f *
                                 Mathf.Sin(heelDeg * Mathf.Deg2Rad) * Mathf.Cos(AngleDeg * Mathf.Deg2Rad);
            speed += (windMoment + weightMoment - Friction * speed) / inertia * deltaTime;
            float angle = AngleDeg + speed * Mathf.Rad2Deg * deltaTime;
            if (Mathf.Abs(angle) > sheetLimitDeg)
            {
                float outwards = speed * Mathf.Sign(angle);
                angle = Mathf.Sign(angle) * sheetLimitDeg;
                if (outwards > 0f)
                {
                    if (!resting)
                    {
                        slamDegPerSecond = outwards * Mathf.Rad2Deg;
                        StopImpulse = inertia * speed * (1f + Bounce);
                    }
                    resting = true;
                    speed *= -Bounce;
                }
            }
            if (Mathf.Abs(angle) < sheetLimitDeg - RestingDeg) resting = false;
            AngleDeg = angle;

            float settled = Mathf.Abs(trim.AngleDeg);
            return trim.At(AngleDeg, settled < 1f ? 1f : Mathf.InverseLerp(-0.2f * settled, 0.7f * settled, angle * leewardSide));
        }
    }
}
