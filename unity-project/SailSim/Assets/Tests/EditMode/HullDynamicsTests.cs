using NUnit.Framework;
using SailSim.Core;

namespace SailSim.Tests.EditMode
{
    public sealed class HullDynamicsTests
    {
        [Test]
        public void ThrustForSpeed_BalancesDragAtThatSpeed() =>
            Assert.AreEqual(0f, HullDynamics.ThrustForSpeed(3f) + HullDynamics.SurgeDrag(3f), 0.001f);

        [Test]
        public void LateralResistance_OpposesDriftAndGrowsWithSpeed()
        {
            var hull = new HullDynamics();
            Assert.Less(hull.LateralResistance(0f, 0.2f), 0f);
            Assert.Greater(hull.LateralResistance(0f, -0.2f), 0f);
            Assert.Less(hull.LateralResistance(3f, 0.2f), hull.LateralResistance(0f, 0.2f));
        }

        [Test]
        public void RightingMoment_OpposesHeel()
        {
            Assert.Less(new HullDynamics().RightingMoment(10f), 0f);
            Assert.Greater(new HullDynamics().RightingMoment(-10f), 0f);
        }

        [Test]
        public void Windage_BlowsTheBoatDownwind()
        {
            Assert.Less(HullDynamics.Windage(15f, 0f).y, 0f, "Wind ahead pushes back.");
            Assert.Greater(HullDynamics.Windage(15f, 180f).y, 0f, "Wind astern pushes ahead.");
            Assert.Less(HullDynamics.Windage(15f, 90f).x, 0f, "Wind from starboard pushes to port.");
        }

        [Test]
        public void RudderMoment_NeedsSpeedAndReversesAstern()
        {
            Assert.AreEqual(0f, HullDynamics.RudderMoment(1f, 0f));
            Assert.Greater(HullDynamics.RudderMoment(1f, 3f), 0f);
            Assert.Less(HullDynamics.RudderMoment(1f, -1f), 0f);
        }

        /// <summary>A keelboat turns in about the same circle at any speed.</summary>
        [Test]
        public void TurningCircle_IsAboutFourBoatLengthsWideAtAnySpeed([Values(0.5f, 1f, 2f, 3.4f)] float speed)
        {
            float rate = 0f;
            for (int i = 0; i < 6000; i++)
                rate += (HullDynamics.RudderMoment(1f, speed) + HullDynamics.YawDamping(rate, speed)) / 50000f * 0.02f;
            Assert.That(2f * speed / rate, Is.InRange(28f, 45f));
        }

        [Test]
        public void PropWash_SteersAStoppedBoatOnlyGoingAhead()
        {
            Assert.Greater(HullDynamics.PropWashMoment(1f, 3000f), 1000f);
            Assert.AreEqual(0f, HullDynamics.PropWashMoment(1f, -3000f));
        }
    }
}
