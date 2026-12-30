using NUnit.Framework;
using SailSim.UI;
using SailSim.World;
using UnityEngine;

namespace SailSim.Tests.EditMode
{
    public sealed class SeamarkTests
    {
        [TestCase(0.1f, true)]
        [TestCase(1f, false)]
        [TestCase(5.1f, true)]
        [TestCase(12f, false)]
        [TestCase(30.1f, true)]
        public void Light_FlashesAndRepeats(float time, bool lit)
        {
            var mark = new SeamarkData { lightSequenceSeconds = new[] { 0.2f, 4.8f, 0.2f, 24.8f } };
            Assert.AreEqual(lit, mark.IsLit(time));
        }

        [Test]
        public void Chart_ShowsLandAndShallowsDifferentlyFromDeepWater()
        {
            Color land = ChartView.DepthColor(-3f), shallow = ChartView.DepthColor(1f), deep = ChartView.DepthColor(40f);
            Assert.AreNotEqual(land, shallow);
            Assert.Greater(shallow.grayscale, deep.grayscale + 0.2f);
        }
    }
}
