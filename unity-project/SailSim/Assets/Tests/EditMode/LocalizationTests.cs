using NUnit.Framework;
using SailSim.Boat;
using SailSim.UI;

namespace SailSim.Tests.EditMode
{
    public sealed class LocalizationTests
    {
        private Language before;

        [SetUp]
        public void SetUp() => before = Localization.Current;

        [TearDown]
        public void TearDown() => Localization.Current = before;

        [TestCase(Language.English, "Mainsheet", "Storm jib sheet")]
        [TestCase(Language.Spanish, "Escota de mayor", "Escota de tormentín")]
        public void SheetNames_UseTheSelectedLanguage(Language language, string main, string storm)
        {
            Localization.Current = language;
            Assert.AreEqual(main, Localization.SheetName(SailSelection.Mainsail));
            Assert.AreEqual(storm, Localization.SheetName(SailSelection.StormJib));
        }

        [TestCase(Language.English, "6.9 50% -50%")]
        [TestCase(Language.Spanish, "6,9 50 % -50 %")]
        public void Numbers_FollowTheSelectedLanguage(Language language, string expected)
        {
            Localization.Current = language;
            Assert.AreEqual(expected, Localization.Format(
                $"{6.9f:0.0} {0.5f:P0} {-0.5f:P0}", $"{6.9f:0.0} {0.5f:P0} {-0.5f:P0}"));
        }
    }
}
