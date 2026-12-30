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
    }
}
