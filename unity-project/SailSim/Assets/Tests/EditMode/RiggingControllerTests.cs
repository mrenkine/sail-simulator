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
            riggingController.CycleSheetTarget(1); // Jib, while the genoa is up.
            riggingController.AdjustHalyard(1f);
            Assert.AreEqual(SailSelection.Genoa, riggingController.SetHeadsail);

            riggingController.CycleSheetTarget(1);
            riggingController.AdjustHalyard(-1f);
            riggingController.CycleSheetTarget(-1);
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
    }
}
