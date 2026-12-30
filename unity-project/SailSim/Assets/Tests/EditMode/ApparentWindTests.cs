using NUnit.Framework;
using SailSim.Core;
using UnityEngine;

namespace SailSim.Tests.EditMode
{
    public sealed class ApparentWindTests
    {
        // true wind speed, wind from, heading, boat speed, expected AWS, expected AWA
        [TestCase(10f, 0f, 0f, 5f, 15f, 0f, TestName = "HeadToWind_AddsBoatSpeed")]
        [TestCase(10f, 180f, 0f, 5f, 5f, 180f, TestName = "DeadDownwind_SubtractsBoatSpeed")]
        [TestCase(10f, 90f, 0f, 5f, 11.1803f, 63.4349f, TestName = "StarboardBeam_MovesForward")]
        [TestCase(10f, 270f, 0f, 5f, 11.1803f, -63.4349f, TestName = "PortBeam_MovesForward")]
        [TestCase(10f, 20f, 335f, 5f, 13.9897f, 30.3612f, TestName = "CloseHauledAcrossNorth_IncreasesAndMovesForward")]
        [TestCase(10f, 45f, 0f, 0f, 10f, 45f, TestName = "Stationary_EqualsTrueWind")]
        public void Compute_ReturnsExpectedWind(
            float trueWindSpeed, float windFrom, float heading, float boatSpeed, float expectedSpeed, float expectedAngle)
        {
            ApparentWind.Compute(trueWindSpeed, windFrom, heading, boatSpeed, out float speed, out float angle);
            Assert.AreEqual(expectedSpeed, speed, 0.01f);
            Assert.AreEqual(0f, Mathf.DeltaAngle(expectedAngle, angle), 0.01f);
        }
    }
}
