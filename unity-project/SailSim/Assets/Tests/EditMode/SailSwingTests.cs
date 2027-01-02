using NUnit.Framework;
using SailSim.Core;
using UnityEngine;

namespace SailSim.Tests.EditMode
{
    public sealed class SailSwingTests
    {
        private const float Step = 0.02f;

        /// <summary>Lets the sail swing and returns the hardest stop against the sheet.</summary>
        private static float Run(SailSwing sail, float seconds, float trim, float knots, float wind, int side, float area = 34f)
        {
            float hardest = 0f;
            for (float t = 0f; t < seconds; t += Step)
            {
                sail.Step(Step, SailTrim.Evaluate(trim, false, wind, side), SailTrim.SheetLimitDeg(trim), area, knots, wind, 0f, side, false, out float slam);
                hardest = Mathf.Max(hardest, slam);
            }
            return hardest;
        }

        [TestCase(5f)]
        [TestCase(15f)]
        [TestCase(30f)]
        public void Wind_CarriesTheSailAcrossUntilTheSheetStopsIt(float knots)
        {
            var sail = SailSwing.Mainsail();
            Run(sail, 1f, 0.5f, knots, 90f, 1);
            Assert.AreEqual(43f, sail.AngleDeg, 2f);
            Run(sail, 8f, 0.5f, knots, -90f, -1);
            Assert.AreEqual(-43f, sail.AngleDeg, 2f);
        }

        /// <summary>Gybes with the sheet where it is. Returns how fast the boom was going when the sheet stopped it.</summary>
        private static float Gybe(float knots, float trim, float area = 34f)
        {
            var sail = SailSwing.Mainsail();
            Run(sail, 2f, trim, knots, 170f, 1, area);
            float slam = Run(sail, 10f, trim, knots, -140f, -1, area);
            Assert.Less(sail.AngleDeg, 0f, "Should have crossed.");
            return slam;
        }

        [Test]
        public void Gybe_SlamsHarderInMoreWindAndWithMoreSail()
        {
            TestContext.WriteLine($"boom, deg/s: 8 kn {Gybe(8f, 1f):0}, 15 kn {Gybe(15f, 1f):0}, 25 kn {Gybe(25f, 1f):0}, 25 kn reefed {Gybe(25f, 1f, 15f):0}, 25 kn sheeted in {Gybe(25f, 0.05f):0}");
            Assert.Greater(Gybe(25f, 1f), Gybe(8f, 1f) * 2f);
            Assert.Less(Gybe(25f, 1f, 15f), Gybe(25f, 1f) * 0.9f);
            Assert.That(Gybe(25f, 1f), Is.InRange(120f, 400f));
        }

        [Test]
        public void Gybe_IsGentleWithTheMainSheetedIn([Values(12f, 20f, 25f)] float knots) =>
            Assert.Less(Gybe(knots, 0.05f), Gybe(knots, 1f) * 0.5f);

        [Test]
        public void ByTheLee_ABoomFarOutHoldsLongerThanOneSheetedIn()
        {
            bool Crosses(float trim, float byTheLee)
            {
                var sail = SailSwing.Mainsail();
                Run(sail, 2f, trim, 15f, 170f, 1);
                Run(sail, 10f, trim, 15f, byTheLee - 180f, 1);
                return sail.AngleDeg < 0f;
            }
            Assert.IsFalse(Crosses(1f, 0f));
            Assert.IsFalse(Crosses(1f, 15f));
            Assert.IsTrue(Crosses(1f, 30f));
            Assert.IsFalse(Crosses(0.1f, 0f));
            Assert.IsTrue(Crosses(0.1f, 15f));
        }

        [Test]
        public void Push_IsTheSameSeenFromEitherSide([NUnit.Framework.Range(95f, 265f, 10f)] float wind) =>
            Assert.AreEqual(SailSwing.Push(0f, wind), -SailSwing.Push(0f, 360f - wind), 0.001f);

        [Test]
        public void NoWind_TheBoomFallsToTheLowSide()
        {
            var sail = SailSwing.Mainsail();
            for (int i = 0; i < 1000; i++)
                sail.Step(Step, SailTrim.Evaluate(0.3f, false, 90f, 1), SailTrim.SheetLimitDeg(0.3f), 34f, 0f, 90f, i < 10 ? 0f : -10f, 1, false, out _);
            Assert.AreEqual(-SailTrim.SheetLimitDeg(0.3f), sail.AngleDeg, 1f);
        }

        [Test]
        public void SlackSheet_LetsTheSailStreamWithTheWind()
        {
            var sail = SailSwing.Mainsail();
            Run(sail, 20f, 1f, 15f, 30f, 1);
            Assert.AreEqual(30f, sail.AngleDeg, 2f);
        }

        [Test]
        public void MadeFast_StaysPutWhenTheWindEasesIt()
        {
            var sail = SailSwing.Mainsail();
            for (int i = 0; i < 200; i++)
                sail.Step(Step, SailTrim.Evaluate(1f, false, 20f, 1), SailTrim.SheetLimitDeg(1f), 34f, 15f, 20f, 0f, 1, true, out _);
            Assert.AreEqual(80f, sail.AngleDeg, 0.1f);
        }

        [Test]
        public void Sail_DoesNotDrawUntilItHasCrossed()
        {
            var sail = SailSwing.Mainsail();
            Run(sail, 1f, 0.5f, 15f, 90f, 1);
            SailTrimState crossing = sail.Step(
                Step, SailTrim.Evaluate(0.5f, false, -90f, -1), SailTrim.SheetLimitDeg(0.5f), 34f, 15f, -90f, 0f, -1, false, out _);
            Assert.AreEqual(0f, crossing.Drive);
        }

        [Test]
        public void Storm_ASailThatRestsOnItsSheetDoesNotKeepSlamming([Values(50f, 60f, 80f)] float knots)
        {
            var sail = SailSwing.Mainsail();
            Run(sail, 5f, 0.5f, knots, 90f, 1);
            Assert.AreEqual(0f, Run(sail, 5f, 0.5f, knots, 90f, 1));
        }
    }
}
