using NUnit.Framework;
using SailSim.Input;

namespace SailSim.Tests.EditMode
{
    public sealed class XboxSailInputTests
    {
        [TestCase(0.1f, 0f)]
        [TestCase(0.12f, 0f)]
        [TestCase(0.56f, 0.5f)]
        [TestCase(-0.56f, -0.5f)]
        [TestCase(1f, 1f)]
        [TestCase(-1f, -1f)]
        public void ApplyDeadzone_RescalesInput(float value, float expected) =>
            Assert.AreEqual(expected, XboxSailInput.ApplyDeadzone(value, 0.12f), 0.001f);
    }
}
