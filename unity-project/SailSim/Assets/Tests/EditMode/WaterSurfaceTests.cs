using NUnit.Framework;
using SailSim.Environment;
using UnityEngine;

namespace SailSim.Tests.EditMode
{
    public sealed class WaterSurfaceTests
    {
        [TestCase(0f, 0f, -1f, TestName = "WavesFromNorth_TravelSouth")]
        [TestCase(90f, -1f, 0f, TestName = "WavesFromEast_TravelWest")]
        [TestCase(225f, 0.7071f, 0.7071f, TestName = "WavesFromSouthwest_TravelNortheast")]
        public void TravelDirection_PointsAwayFromSource(float fromDeg, float expectedEast, float expectedNorth)
        {
            Vector2 direction = WaterSurface.TravelDirection(fromDeg);
            Assert.AreEqual(expectedEast, direction.x, 0.001f);
            Assert.AreEqual(expectedNorth, direction.y, 0.001f);
        }
    }
}
