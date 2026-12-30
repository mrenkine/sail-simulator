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
    }
}
