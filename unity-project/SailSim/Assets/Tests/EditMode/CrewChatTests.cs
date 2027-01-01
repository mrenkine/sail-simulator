using NUnit.Framework;
using SailSim.UI;

namespace SailSim.Tests.EditMode
{
    public sealed class CrewChatTests
    {
        private CrewChat chat;

        [SetUp]
        public void SetUp() => chat = new CrewChat();

        private void AssertSays(string text, bool skipper, float now)
        {
            Assert.AreEqual(text, chat.Speaking(now, out bool isSkipper));
            Assert.AreEqual(skipper, isSkipper);
        }

        [Test]
        public void Order_IsAnsweredAndThenItIsQuiet()
        {
            AssertSays("", false, 0f);
            chat.Order("trim", "trimming", 10f);
            AssertSays("trim", true, 10.5f);
            AssertSays("trimming", false, 12.5f);
            AssertSays("", false, 15f);
        }

        [Test]
        public void Order_IsNotRepeatedWhileItIsCarriedOut()
        {
            for (float now = 0f; now < 20f; now += 0.1f) chat.Order("trim", "trimming", now);
            AssertSays("", false, 20f);
            chat.Order("trim", "trimming", 26f);
            AssertSays("trim", true, 26f);
        }

        [Test]
        public void Order_InterruptsTheOneBefore()
        {
            chat.Order("trim", "trimming", 0f);
            chat.Order("ease", "easing", 2f);
            AssertSays("ease", true, 2.1f);
            AssertSays("easing", false, 4f);
        }

        [Test]
        public void Warning_WaitsForItsTurnAndIsNotRepeatedAtOnce()
        {
            chat.Order("trim", "trimming", 0f);
            chat.Warn("shallow", 1f);
            AssertSays("trim", true, 1f);
            chat.Warn("shallow", 5f);
            AssertSays("shallow", false, 5f);
            chat.Warn("shallow", 10f);
            AssertSays("", false, 10f);
            chat.Warn("shallow", 50f);
            AssertSays("shallow", false, 50f);
        }
    }
}
