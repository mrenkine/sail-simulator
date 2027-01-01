using UnityEngine;

namespace SailSim.Core
{
    /// <summary>
    /// Swings one sail about its luff. The wind blows it to leeward until the sheet stops it, and with the
    /// sheet slack it streams with the wind like a flag.
    /// </summary>
    public sealed class SailSwing
    {
        // Crosses the boat in about a second in 15 knots of wind, and slams across in a strong one.
        private const float PushPerKnotSquared = 0.9f;
        private const float Damping = 1.5f;
        private const float FastestDegPerSecond = 400f;
        private const float HandDegPerSecond = 120f;
        private const float Bounce = 0.2f;
        /// <summary>A sail that bounces less than this far off its sheet is resting against it.</summary>
        private const float RestingDeg = 2f;

        private float speed;
        private bool started, resting;

        /// <summary>Positive when the sail is out to port.</summary>
        public float AngleDeg { get; private set; }

        /// <summary>
        /// Moves the sail for one step and returns how it stands now. It draws only once it has crossed over.
        /// </summary>
        /// <param name="held">Made fast, so that the wind can't move it.</param>
        /// <param name="slamDegPerSecond">How fast the sail was swinging when the sheet stopped it, or 0.</param>
        public SailTrimState Step(
            float deltaTime, SailTrimState trim, float sheetLimitDeg, float windKnots, float windAngleDeg, int leewardSide,
            bool held, out float slamDegPerSecond)
        {
            slamDegPerSecond = 0f;
            if (!started)
            {
                started = true;
                AngleDeg = trim.AngleDeg;
            }
            if (trim.Backed || held)
            {
                speed = 0f;
                float target = trim.Backed ? trim.AngleDeg : sheetLimitDeg * leewardSide;
                AngleDeg = Mathf.MoveTowards(AngleDeg, target, HandDegPerSecond * deltaTime);
                return trim.At(AngleDeg, 1f);
            }

            // Measured towards leeward from here on.
            float wind = windAngleDeg * leewardSide;
            if (wind < 0f) wind += 360f;
            float angle = AngleDeg * leewardSide;
            float velocity = speed * leewardSide;
            float push = Mathf.Sin(Mathf.Min(wind - angle, 90f) * Mathf.Deg2Rad);
            velocity += (PushPerKnotSquared * windKnots * windKnots * push - Damping * velocity) * deltaTime;
            velocity = Mathf.Clamp(velocity, -FastestDegPerSecond, FastestDegPerSecond);
            angle += velocity * deltaTime;
            if (angle > sheetLimitDeg)
            {
                angle = sheetLimitDeg;
                if (!resting) slamDegPerSecond = Mathf.Max(0f, velocity);
                resting = true;
                velocity *= -Bounce;
            }
            else if (angle < -sheetLimitDeg)
            {
                angle = -sheetLimitDeg;
                velocity = Mathf.Max(0f, velocity);
            }
            if (angle < sheetLimitDeg - RestingDeg) resting = false;
            AngleDeg = angle * leewardSide;
            speed = velocity * leewardSide;

            float settled = Mathf.Abs(trim.AngleDeg);
            return trim.At(AngleDeg, settled < 1f ? 1f : Mathf.InverseLerp(-0.2f * settled, 0.7f * settled, angle));
        }
    }
}
