using NUnit.Framework;
using SailSim.Boat;
using SailSim.Core;

namespace SailSim.Tests.EditMode
{
    public sealed class SailAerodynamicsTests
    {
        private static float DriveForce(float apparentWindAngleDeg)
        {
            return new SailAerodynamics().Evaluate(
                trueWindSpeedKnots: 12f, trueWindAngleDeg: apparentWindAngleDeg, polarTargetSpeedKnots: 0f,
                apparentWindSpeedKnots: 12f, apparentWindAngleDeg: apparentWindAngleDeg,
                mainsailHoist: 1f, headsailHoist: 1f, trimEfficiency: SailAerodynamics.ComputeTrimEfficiency(apparentWindAngleDeg, 0.1f), reefLevel: 0).driveForceNewtons;
        }

        [Test]
        public void DriveForce_HeadToWind_PushesBackward() => Assert.Less(DriveForce(0f), 0f);

        [Test]
        public void DriveForce_DeadDownwind_PushesForward() => Assert.Greater(DriveForce(180f), 0f);

        [TestCase(40f)]
        [TestCase(-40f)]
        public void DriveForce_CloseHauledAndTrimmed_PushesForward(float angle) => Assert.Greater(DriveForce(angle), 0f);

        [Test]
        public void EstimatedSpeed_FullSailAndPerfectTrim_ReachesPolarSpeed()
        {
            // At 160 degrees the ideal trim is fully eased.
            var state = new SailAerodynamics().Evaluate(
                trueWindSpeedKnots: 14f, trueWindAngleDeg: 165f, polarTargetSpeedKnots: 6f,
                apparentWindSpeedKnots: 9f, apparentWindAngleDeg: 160f,
                mainsailHoist: 1f, headsailHoist: 1f, trimEfficiency: 1f, reefLevel: 0);
            Assert.AreEqual(6f, state.estimatedSpeedKnots, 0.01f);
        }

        [Test]
        public void Heel_CloseHauledInAFreshBreeze_IsRealisticAndReefingReducesIt()
        {
            float full = CloseHauledHeel(0);
            Assert.That(full, Is.InRange(14f, 25f));
            Assert.Less(CloseHauledHeel(2), full * 0.8f);
        }

        private static float CloseHauledHeel(int reefs) => new SailAerodynamics().Evaluate(
            trueWindSpeedKnots: 14.5f, trueWindAngleDeg: 45f, polarTargetSpeedKnots: 6f,
            apparentWindSpeedKnots: 19f, apparentWindAngleDeg: 32f,
            mainsailHoist: 1f, headsailHoist: 1f, trimEfficiency: 1f, reefLevel: reefs).estimatedHeelDeg;

        [Test]
        public void Gennaker_WorksDownwindButNotUpwind()
        {
            Assert.AreEqual(0f, SailAerodynamics.GetHeadsailAreaRatio(SailSelection.GennakerSpinnaker, 35f));
            Assert.Greater(SailAerodynamics.GetHeadsailAreaRatio(SailSelection.GennakerSpinnaker, -120f),
                SailAerodynamics.GenoaAreaRatio);
        }
    }
}
