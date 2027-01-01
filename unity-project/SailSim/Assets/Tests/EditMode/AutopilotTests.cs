using NUnit.Framework;
using SailSim.Core;
using UnityEngine;

namespace SailSim.Tests.EditMode
{
    public sealed class AutopilotTests
    {
        private const float Step = 0.02f;
        private const float YawInertia = 40000f;

        private Autopilot pilot;
        private float heading, turnRate, rudder, pushNm, mostRudderLater;

        [SetUp]
        public void SetUp()
        {
            pilot = new Autopilot();
            heading = turnRate = rudder = pushNm = 0f;
        }

        /// <summary>Turns a boat with the real rudder and yaw damping. The wheel takes time to turn, as in the game.</summary>
        private void Sail(float seconds, float windFromDeg, float speed = 3.3f)
        {
            mostRudderLater = 0f;
            for (float t = 0f; t < seconds; t += Step)
            {
                float wanted = pilot.Step(Step, heading, turnRate * Mathf.Rad2Deg, Mathf.DeltaAngle(heading, windFromDeg), speed < 0f);
                if (pilot.Mode != AutopilotMode.Off) rudder = Mathf.MoveTowards(rudder, wanted, 0.8f * Step);
                float moment = HullDynamics.RudderMoment(rudder, speed) + HullDynamics.YawDamping(turnRate, speed) + pushNm;
                turnRate += moment / YawInertia * Step;
                heading = Mathf.Repeat(heading + turnRate * Mathf.Rad2Deg * Step, 360f);
                if (t > seconds / 2f) mostRudderLater = Mathf.Max(mostRudderLater, Mathf.Abs(rudder));
            }
        }

        private float OffBy(float course) => Mathf.Abs(Mathf.DeltaAngle(heading, course));

        [Test]
        public void Cycle_GoesThroughHeadingWindAndOff()
        {
            Assert.AreEqual(AutopilotMode.Off, pilot.Mode);
            pilot.Cycle(123f, -45f);
            Assert.AreEqual(AutopilotMode.Heading, pilot.Mode);
            Assert.AreEqual(123f, pilot.TargetDeg);
            pilot.Cycle(123f, -45f);
            Assert.AreEqual(AutopilotMode.Wind, pilot.Mode);
            Assert.AreEqual(-45f, pilot.TargetDeg);
            pilot.Cycle(123f, -45f);
            Assert.AreEqual(AutopilotMode.Off, pilot.Mode);
        }

        [TestCase(1.5f)]
        [TestCase(3.3f)]
        [TestCase(4.5f)]
        [TestCase(-1.5f)]
        public void Heading_ComesBackAcrossNorthAndSettles(float speed)
        {
            pilot.Cycle(350f, 60f);
            heading = 20f;
            Sail(60f, 80f, speed);
            Assert.Less(OffBy(350f), 1.5f);
            Assert.Less(mostRudderLater, 0.15f, "The rudder should calm down.");
        }

        [Test]
        public void Heading_IsKeptWhenSomethingPushesTheBowAside()
        {
            heading = 90f;
            pilot.Cycle(90f, 60f);
            pushNm = 4000f;
            Sail(120f, 150f);
            Assert.Less(OffBy(90f), 1f);
        }

        [Test]
        public void Wind_TurnsWithAShiftAndKeepsTheAngle()
        {
            heading = 90f;
            Sail(20f, 140f);
            pilot.Cycle(heading, 50f);
            pilot.Cycle(heading, 50f);
            Sail(60f, 165f);
            Assert.Less(OffBy(115f), 1.5f);
        }

        [Test]
        public void OffCourse_WarnsWhenTheBoatIsTooSlowToSteer()
        {
            heading = 90f;
            pilot.Cycle(0f, 60f);
            Sail(5f, 150f, 0f);
            Assert.IsFalse(pilot.OffCourse, "Turning takes a while.");
            Sail(10f, 150f, 0f);
            Assert.IsTrue(pilot.OffCourse);
            pilot.Disengage();
            Assert.IsFalse(pilot.OffCourse);
        }
    }
}
