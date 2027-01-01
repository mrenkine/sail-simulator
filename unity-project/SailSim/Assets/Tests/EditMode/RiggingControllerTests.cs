using NUnit.Framework;
using SailSim.Boat;
using UnityEngine;

namespace SailSim.Tests.EditMode
{
    public sealed class RiggingControllerTests
    {
        private GameObject testObject;
        private RiggingController riggingController;

        [SetUp]
        public void SetUp()
        {
            testObject = new GameObject("RiggingControllerTestObject");
            riggingController = testObject.AddComponent<RiggingController>();
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(testObject);

        [Test]
        public void SetReefLevel_ClampsBetweenZeroAndThree()
        {
            riggingController.SetReefLevel(-2);
            Assert.AreEqual(0, riggingController.ReefLevel);
            riggingController.SetReefLevel(2);
            Assert.AreEqual(2, riggingController.ReefLevel);
            riggingController.SetReefLevel(5);
            Assert.AreEqual(3, riggingController.ReefLevel);
        }

        [Test]
        public void ActiveSheetTarget_DefaultsToMainsail()
        {
            Assert.AreEqual(SailSelection.Mainsail, riggingController.ActiveSheetTarget);
        }

        [Test]
        public void AdjustHalyard_ChangesHeadsailOnlyAfterLoweringTheOldOne()
        {
            riggingController.CycleSheetTarget(1);
            Assert.AreEqual(SailSelection.Genoa, riggingController.ActiveSheetTarget, "Skips the jib while the genoa is up.");
            riggingController.AdjustHalyard(-1f);
            riggingController.CycleSheetTarget(-1);
            Assert.AreEqual(SailSelection.Jib, riggingController.ActiveSheetTarget);
            riggingController.AdjustHalyard(1f);
            Assert.AreEqual(SailSelection.Jib, riggingController.SetHeadsail);
            Assert.AreEqual(1f, riggingController.HeadsailHoist);
        }

        [Test]
        public void ApplyHarborLoadout_WithOnlyStormJib_SetsThatSail()
        {
            var config = new HarborLoadoutConfig();
            foreach (SailSelection sail in System.Enum.GetValues(typeof(SailSelection)))
                config.SetSail(sail, sail == SailSelection.StormJib);
            riggingController.ApplyHarborLoadout(config);
            Assert.AreEqual(SailSelection.StormJib, riggingController.SetHeadsail);
            Assert.AreEqual(SailSelection.StormJib, riggingController.ActiveSheetTarget);
            Assert.AreEqual(0f, riggingController.MainsailHoist);
        }

        private static HarborLoadoutConfig Loadout(params SailSelection[] sails)
        {
            var config = new HarborLoadoutConfig();
            foreach (SailSelection sail in System.Enum.GetValues(typeof(SailSelection)))
                config.SetSail(sail, System.Array.IndexOf(sails, sail) >= 0);
            return config;
        }

        [Test]
        public void ApplyHarborLoadout_HeadsailWorksAgainAfterATripWithoutOne()
        {
            riggingController.ApplyHarborLoadout(Loadout(SailSelection.Mainsail));
            Assert.IsTrue(HarborLoadoutConfig.IsHeadsail(riggingController.SetHeadsail), "The mainsail can't be on the forestay.");
            Assert.AreEqual(0f, riggingController.HeadsailHoist);

            riggingController.ApplyHarborLoadout(Loadout(SailSelection.Mainsail, SailSelection.Jib));
            Assert.AreEqual(SailSelection.Jib, riggingController.SetHeadsail);
            riggingController.CycleSheetTarget(1);
            Assert.AreEqual(SailSelection.Jib, riggingController.ActiveSheetTarget);
        }

        [Test]
        public void WindCrossed_OnlyAMadeFastSailEndsUpToWindward()
        {
            riggingController.ToggleSecured();
            riggingController.WindCrossed();
            Assert.IsTrue(riggingController.MainsailBacked);
            Assert.IsFalse(riggingController.HeadsailBacked);
        }

        [Test]
        public void Engine_TakesTheTriggersAndGivesThemBack()
        {
            riggingController.ToggleEngine();
            riggingController.AdjustThrottle(5f);
            Assert.IsTrue(riggingController.ThrottleSelected);
            Assert.AreEqual(1f, riggingController.EngineThrottle);
            riggingController.ToggleEngine();
            Assert.IsFalse(riggingController.ThrottleSelected);
            Assert.AreEqual(0f, riggingController.EngineThrottle);
        }
    }
}
