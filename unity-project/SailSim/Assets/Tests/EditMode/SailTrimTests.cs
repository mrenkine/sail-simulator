using NUnit.Framework;
using SailSim.Core;
using UnityEngine;

namespace SailSim.Tests.EditMode
{
    public sealed class SailTrimTests
    {
        [TestCase(90f, 1)]
        [TestCase(-90f, -1)]
        public void Sail_GoesToLeewardOnEitherTack(float wind, int side)
        {
            Assert.AreEqual(side, SailTrim.LeewardSide(0, wind));
            SailTrimState sail = SailTrim.Evaluate(0.5f, false, wind, side);
            Assert.AreEqual(43f * side, sail.AngleDeg, 0.01f);
            Assert.AreEqual(1f, sail.Fill, 0.01f);
        }

        [TestCase(90f, 1)]
        [TestCase(-90f, -1)]
        public void BackedSail_IsHeldToWindwardAndPushesTheBowToLeeward(float wind, int side)
        {
            SailTrimState sail = SailTrim.Evaluate(0.5f, true, wind, side);
            Assert.AreEqual(-43f * side, sail.AngleDeg, 0.01f);
            Assert.AreEqual(0f, sail.Drive);
            Vector2 push = SailTrim.BackedForce(28f, 0.5f, 15f, wind, side);
            Assert.Less(push.x * side, -100f, "Pushes to leeward.");
            Assert.Less(push.y, -100f, "Stops the boat.");
        }

        [Test]
        public void BackedHeadsail_DrivesWhenRunning() =>
            Assert.AreEqual(1f, SailTrim.Evaluate(1f, true, 175f, 1).Drive);

        [Test]
        public void EasedTooFar_FlogsAndFluttersToWindward()
        {
            SailTrimState sail = SailTrim.Evaluate(0.9f, false, 45f, 1);
            Assert.AreEqual(0f, sail.Fill);
            Assert.AreEqual(1f, sail.WindwardFlutter);
            Assert.AreEqual(0f, sail.LeewardFlutter);
        }

        [Test]
        public void SheetedInTooHard_StaysFullButFluttersToLeeward()
        {
            SailTrimState sail = SailTrim.Evaluate(0f, false, 90f, 1);
            Assert.AreEqual(1f, sail.Fill);
            Assert.AreEqual(0f, sail.WindwardFlutter);
            Assert.AreEqual(1f, sail.LeewardFlutter);
        }

        [Test]
        public void BestTrim_HasBothTelltalesStreamingAndFullDrive([Values(30f, 60f, 90f, 130f, 170f)] float wind)
        {
            SailTrimState sail = SailTrim.Evaluate(SailAerodynamics.OptimalTrim(wind), false, wind, 1);
            Assert.AreEqual(0f, sail.WindwardFlutter, 0.001f);
            Assert.AreEqual(0f, sail.LeewardFlutter, 0.001f);
            Assert.AreEqual(1f, sail.Drive, 0.001f);
        }

        [Test]
        public void Running_TheSailsOnlyChangeSideWellPastDeadAstern()
        {
            Assert.AreEqual(1, SailTrim.LeewardSide(1, -175f));
            Assert.AreEqual(-1, SailTrim.LeewardSide(1, -165f));
        }
    }
}
