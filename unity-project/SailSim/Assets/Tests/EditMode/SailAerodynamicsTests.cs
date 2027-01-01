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

        /// <summary>Settled speed close-hauled at 45 degrees to the true wind, with perfect trim.</summary>
        private static float CloseHauledSpeed(float windKnots, int reefs)
        {
            var sails = new SailAerodynamics();
            float speed = 3f, heel = 0f;
            for (int i = 0; i < 400; i++)
            {
                ApparentWind.Compute(windKnots, 45f, 0f, speed, out float apparent, out float angle);
                SailAerodynamicState state = sails.Evaluate(windKnots, 45f, 7f, apparent, angle, 1f, 1f, 1f, reefs);
                heel += 0.1f * (state.heelingMomentNm * HullDynamics.HeeledSailFactor(heel) / HullDynamics.DefaultRightingMomentPerDegNm - heel);
                speed += 0.1f * (state.estimatedSpeedKnots * SailAerodynamics.HeelSpeedFactor(heel) - speed);
            }
            return speed;
        }

        [Test]
        public void Reefing_SlowsTheBoatInAModerateBreezeAndSpeedsItUpInAStrongOne()
        {
            Assert.Greater(CloseHauledSpeed(13f, 0), CloseHauledSpeed(13f, 1));
            Assert.Greater(CloseHauledSpeed(20f, 1), CloseHauledSpeed(20f, 0) + 0.2f);
            Assert.Greater(CloseHauledSpeed(27f, 3), CloseHauledSpeed(27f, 1) + 0.2f);
        }

        [Test]
        public void PowerShare_NeedsLessSailInMoreWind()
        {
            Assert.AreEqual(0.5f, SailAerodynamics.PowerShare(0.5f, 12f), 0.001f);
            Assert.Greater(SailAerodynamics.PowerShare(0.5f, 24f), 0.6f);
            Assert.AreEqual(1f, SailAerodynamics.PowerShare(1.5f, 12f));
            Assert.AreEqual(0f, SailAerodynamics.PowerShare(0f, 40f));
        }

        [Test]
        public void HeelSpeedFactor_OnlySlowsABoatThatHeelsTooMuch()
        {
            Assert.AreEqual(1f, SailAerodynamics.HeelSpeedFactor(15f));
            Assert.Less(SailAerodynamics.HeelSpeedFactor(35f), 0.8f);
            Assert.AreEqual(SailAerodynamics.HeelSpeedFactor(35f), SailAerodynamics.HeelSpeedFactor(-35f));
        }
    }
}
