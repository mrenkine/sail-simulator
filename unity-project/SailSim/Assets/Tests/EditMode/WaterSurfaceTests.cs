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

        [Test]
        public void Waves_AreAsHighAsTheForecast()
        {
            float squares = 0f;
            foreach (WaterSurface.Wave wave in WaterSurface.Build(1.2f, 6f, 90f, 0f, 0f)) squares += wave.Amplitude * wave.Amplitude / 2f;
            Assert.AreEqual(1.2f, 4f * Mathf.Sqrt(squares), 0.05f);
        }

        [Test]
        public void ShortHighWaves_NeverGetTooSteep()
        {
            foreach (WaterSurface.Wave wave in WaterSurface.Build(8f, 2f, 90f, 60f, 0f))
                Assert.LessOrEqual(wave.Amplitude * wave.WaveNumber, 0.31f);
        }

        [Test]
        public void NaturalPeriod_IsLongEnoughForTheHeight([Values(0.6f, 2f, 5f, 8f)] float height)
        {
            float squares = 0f;
            foreach (WaterSurface.Wave wave in WaterSurface.Build(height, WaterSurface.NaturalPeriod(height), 90f, 0f, 0f))
                squares += wave.Amplitude * wave.Amplitude / 2f;
            Assert.AreEqual(height, 4f * Mathf.Sqrt(squares), height * 0.05f);
        }
    }
}
