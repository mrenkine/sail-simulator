using NUnit.Framework;
using SailSim.Core;

namespace SailSim.Tests.EditMode
{
    public sealed class PolarTableTests
    {
        private const string SamplePolarJson = @"{
            ""vessel_id"": ""monohull_34ft_test"",
            ""true_wind_speeds_knots"": [6, 10, 14],
            ""true_wind_angles_deg"": [0, 45, 90, 180],
            ""boat_speed_knots_matrix"": [
                [0.0, 0.0, 0.0],
                [3.0, 4.6, 6.2],
                [4.0, 6.3, 8.1],
                [2.0, 2.8, 4.0]
            ]
        }";

        [Test]
        public void EvaluateTargetSpeedKnots_ExactGridPoint_ReturnsExpectedSpeed()
        {
            var table = PolarTable.FromJson(SamplePolarJson);
            Assert.AreEqual(6.3f, table.EvaluateTargetSpeedKnots(10f, 90f), 0.001f);
        }

        [Test]
        public void EvaluateTargetSpeedKnots_NoGoZone_ReturnsZero()
        {
            var table = PolarTable.FromJson(SamplePolarJson);
            Assert.AreEqual(0.0f, table.EvaluateTargetSpeedKnots(10f, 0f), 0.001f);
        }

        [Test]
        public void EvaluateTargetSpeedKnots_Midpoint_InterpolatesBilinearly()
        {
            var table = PolarTable.FromJson(SamplePolarJson);
            float speed = table.EvaluateTargetSpeedKnots(12f, 90f);
            Assert.AreEqual(7.2f, speed, 0.001f);
        }

        [TestCase(0f, 0f)]
        [TestCase(3f, 2f)]
        [TestCase(6f, 4f)]
        public void EvaluateTargetSpeedKnots_LighterThanTheTable_FadesToNothing(float wind, float expected) =>
            Assert.AreEqual(expected, PolarTable.FromJson(SamplePolarJson).EvaluateTargetSpeedKnots(wind, 90f), 0.001f);

        [Test]
        public void EvaluateTargetSpeedKnots_StrongerThanTheTable_StaysAtTheLastColumn() =>
            Assert.AreEqual(8.1f, PolarTable.FromJson(SamplePolarJson).EvaluateTargetSpeedKnots(40f, 90f), 0.001f);

        [Test]
        public void EvaluateTargetSpeedKnots_IsTheSameOnBothTacks()
        {
            var table = PolarTable.FromJson(SamplePolarJson);
            Assert.AreEqual(table.EvaluateTargetSpeedKnots(11f, 70f), table.EvaluateTargetSpeedKnots(11f, -70f));
        }
    }
}
