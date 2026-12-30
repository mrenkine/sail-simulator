using NUnit.Framework;
using SailSim.Environment;
using UnityEngine;

namespace SailSim.Tests.EditMode
{
    public sealed class WindAndSunTests
    {
        [Test]
        public void Gusts_StayWithinTheForecastAndAverageNearTheWind()
        {
            float sum = 0f, most = 0f, least = 100f, shift = 0f;
            const int seconds = 3600;
            for (int t = 0; t < seconds; t++)
            {
                GustModel.Evaluate(15f, 22f, t, out float knots, out float shiftDeg);
                sum += knots;
                most = Mathf.Max(most, knots);
                least = Mathf.Min(least, knots);
                shift = Mathf.Max(shift, Mathf.Abs(shiftDeg));
            }
            Assert.AreEqual(15f, sum / seconds, 1.2f);
            Assert.That(most, Is.InRange(20f, 22.01f));
            Assert.That(least, Is.InRange(11.4f, 13.5f));
            Assert.That(shift, Is.InRange(4f, 9.01f));
        }

        [Test]
        public void SteadyWind_HasNoGustsOrShifts()
        {
            GustModel.Evaluate(15f, 15f, 123f, out float knots, out float shiftDeg);
            Assert.AreEqual(15f, knots);
            Assert.AreEqual(0f, shiftDeg);
        }

        // Tarragona, from almanac rules: noon height is 90 minus the latitude plus the sun's declination.
        [TestCase(172, 13.9f, 72.3f)]
        [TestCase(355, 12.9f, 25.4f)]
        public void Sun_IsAtTheRightHeightAtNoonAndDueSouth(int day, float hour, float height)
        {
            Vector3 sun = SunPosition.Direction(hour, day);
            Assert.AreEqual(height, SunPosition.ElevationDeg(sun), 1f);
            Assert.Less(sun.z, 0f);
            Assert.AreEqual(0f, sun.x, 0.05f);
        }

        [Test]
        public void Sun_RisesInTheEastAndIsDownAtMidnight()
        {
            Assert.Greater(SunPosition.Direction(9f, 80).x, 0f);
            Assert.Less(SunPosition.ElevationDeg(SunPosition.Direction(0f, 172)), -10f);
        }
    }
}
