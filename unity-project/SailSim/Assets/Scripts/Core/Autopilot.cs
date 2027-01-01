using UnityEngine;

namespace SailSim.Core
{
    public enum AutopilotMode
    {
        Off,
        /// <summary>Keeps the compass heading.</summary>
        Heading,
        /// <summary>Keeps the angle to the apparent wind, so the sails stay trimmed when the wind shifts.</summary>
        Wind
    }

    /// <summary>Works out where to put the rudder to stay on course.</summary>
    public sealed class Autopilot
    {
        // Share of the full rudder for each degree off course, for each degree per second of turn and for the error
        // that builds up when something keeps pushing the bow to one side.
        private const float RudderPerDeg = 0.04f, RudderPerDegPerSecond = 0.04f, RudderPerDegSecond = 0.003f;
        private const float MaxTrim = 0.4f, TrimWithinDeg = 15f;
        // Gusts and waves move the wind vane, so the pilot follows its average.
        private const float WindAverageSeconds = 4f;
        private const float OffCourseDeg = 20f, OffCourseSeconds = 10f;

        private float trim;
        private float windFromDeg;
        private bool windKnown;
        private float offCourseFor;

        public AutopilotMode Mode { get; private set; }
        /// <summary>The heading to keep, or the apparent wind angle in Wind mode: positive when it comes from starboard.</summary>
        public float TargetDeg { get; private set; }
        /// <summary>The boat has been far from the course for a while, for example because she is too slow to steer.</summary>
        public bool OffCourse => offCourseFor > OffCourseSeconds;

        /// <summary>Takes the present course in the next mode: heading, wind and off.</summary>
        public void Cycle(float headingDeg, float apparentWindAngleDeg)
        {
            switch (Mode)
            {
                case AutopilotMode.Off:
                    Engage(AutopilotMode.Heading, headingDeg);
                    break;
                case AutopilotMode.Heading:
                    Engage(AutopilotMode.Wind, windKnown ? Mathf.DeltaAngle(headingDeg, windFromDeg) : apparentWindAngleDeg);
                    break;
                default:
                    Disengage();
                    break;
            }
        }

        public void Disengage() => Engage(AutopilotMode.Off, 0f);

        private void Engage(AutopilotMode mode, float targetDeg)
        {
            Mode = mode;
            TargetDeg = targetDeg;
            trim = offCourseFor = 0f;
        }

        /// <summary>
        /// Call it in every step, even when it is off, so that it knows the wind. Gives the rudder from -1 (port) to 1.
        /// </summary>
        public float Step(float seconds, float headingDeg, float turnDegPerSecond, float apparentWindAngleDeg, bool goingAstern)
        {
            // Averages where the wind comes from and not its angle to the boat, which changes as the boat turns.
            float vane = headingDeg + apparentWindAngleDeg;
            windFromDeg = windKnown
                ? Mathf.LerpAngle(windFromDeg, vane, seconds / WindAverageSeconds)
                : vane;
            windKnown = true;
            if (Mode == AutopilotMode.Off) return 0f;

            float course = Mode == AutopilotMode.Heading ? TargetDeg : windFromDeg - TargetDeg;
            float error = Mathf.DeltaAngle(headingDeg, course);
            offCourseFor = Mathf.Abs(error) > OffCourseDeg ? offCourseFor + seconds : 0f;
            if (Mathf.Abs(error) < TrimWithinDeg)
                trim = Mathf.Clamp(trim + error * RudderPerDegSecond * seconds, -MaxTrim, MaxTrim);
            float rudder = Mathf.Clamp(error * RudderPerDeg + trim - turnDegPerSecond * RudderPerDegPerSecond, -1f, 1f);
            return goingAstern ? -rudder : rudder;
        }
    }
}
