using NUnit.Framework;
using SailSim.Core;
using UnityEngine;

namespace SailSim.Tests.EditMode
{
    public sealed class SailSwingTests
    {
        private const float Step = 0.02f;

        /// <summary>Lets the sail swing and returns the hardest stop against the sheet.</summary>
        private static float Run(SailSwing sail, float seconds, float trim, float knots, float wind, int side)
        {
            float hardest = 0f;
            for (float t = 0f; t < seconds; t += Step)
            {
                sail.Step(Step, SailTrim.Evaluate(trim, false, wind, side), SailTrim.SheetLimitDeg(trim), knots, wind, side, false, out float slam);
                hardest = Mathf.Max(hardest, slam);
            }
            return hardest;
        }

        [TestCase(5f)]
        [TestCase(15f)]
        [TestCase(30f)]
        public void Wind_CarriesTheSailAcrossUntilTheSheetStopsIt(float knots)
        {
            var sail = new SailSwing();
            Run(sail, 1f, 0.5f, knots, 90f, 1);
            Assert.AreEqual(43f, sail.AngleDeg, 2f);
            Run(sail, 8f, 0.5f, knots, -90f, -1);
            Assert.AreEqual(-43f, sail.AngleDeg, 2f);
        }

        [Test]
        public void StrongWind_SlamsHarder()
        {
            float Gybe(float knots)
            {
                var sail = new SailSwing();
                Run(sail, 1f, 1f, knots, 170f, 1);
                return Run(sail, 8f, 1f, knots, -165f, -1);
            }
            Assert.Greater(Gybe(25f), Gybe(8f) * 1.5f);
        }

        [Test]
        public void SlackSheet_LetsTheSailStreamWithTheWind()
        {
            var sail = new SailSwing();
            Run(sail, 20f, 1f, 15f, 30f, 1);
            Assert.AreEqual(30f, sail.AngleDeg, 2f);
        }

        [Test]
        public void MadeFast_StaysPutWhenTheWindEasesIt()
        {
            var sail = new SailSwing();
            for (int i = 0; i < 200; i++)
                sail.Step(Step, SailTrim.Evaluate(1f, false, 20f, 1), SailTrim.SheetLimitDeg(1f), 15f, 20f, 1, true, out _);
            Assert.AreEqual(80f, sail.AngleDeg, 0.1f);
        }

        [Test]
        public void Sail_DoesNotDrawUntilItHasCrossed()
        {
            var sail = new SailSwing();
            Run(sail, 1f, 0.5f, 15f, 90f, 1);
            SailTrimState crossing = sail.Step(
                Step, SailTrim.Evaluate(0.5f, false, -90f, -1), SailTrim.SheetLimitDeg(0.5f), 15f, -90f, -1, false, out _);
            Assert.AreEqual(0f, crossing.Drive);
        }

        [Test]
        public void Storm_ASailThatRestsOnItsSheetDoesNotKeepSlamming([Values(50f, 60f, 80f)] float knots)
        {
            var sail = new SailSwing();
            Run(sail, 5f, 0.5f, knots, 90f, 1);
            Assert.AreEqual(0f, Run(sail, 5f, 0.5f, knots, 90f, 1));
        }
    }
}
