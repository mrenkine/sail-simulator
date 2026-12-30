using NUnit.Framework;
using SailSim.Boat;

namespace SailSim.Tests.EditMode
{
    public sealed class AnchorAndSailViewTests
    {
        [Test]
        public void Chain_IsFiveTimesTheDepthUntilItRunsOut()
        {
            Assert.AreEqual(25f, Anchor.ChainLength(5f, 60f), 0.001f);
            Assert.AreEqual(60f, Anchor.ChainLength(30f, 60f), 0.001f);
        }

        [Test]
        public void Holding_GrowsWithScope()
        {
            Assert.AreEqual(0f, Anchor.HoldingFactor(1f));
            Assert.AreEqual(0.5f, Anchor.HoldingFactor(3f), 0.001f);
            Assert.AreEqual(1f, Anchor.HoldingFactor(5f));
        }

        [TestCase(1f, 90f, 80f)]
        [TestCase(1f, -90f, -80f)]
        [TestCase(0f, 90f, 6f)]
        [TestCase(1f, 30f, 30f)]
        public void SheetedAngle_IsLimitedByTheSheetAndTheWind(float trim, float wind, float expected) =>
            Assert.AreEqual(expected, SailRigView.SheetedAngle(trim, wind), 0.001f);
    }
}
