using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using SailSim.World;
using UnityEngine;

namespace SailSim.Tests.EditMode
{
    public sealed class LiveShipsTests
    {
        private static string Message(string type, string body, string name = "SHIP") =>
            $@"{{""MessageType"":""{type}"",""MetaData"":{{""ShipName"":""{name}""}},""Message"":{{""{type}"":{body}}}}}";

        // Worked out with PROJ, from EPSG:4326 to EPSG:25831.
        [TestCase(41.133, 1.404, 390.8f, 155.0f)]
        [TestCase(41.05, 1.25, -12720.6f, -8811.2f)]
        [TestCase(41.24, 1.6, 17033.4f, 11750.8f)]
        public void ToWorld_MatchesTheChart(double latitude, double longitude, float x, float z)
        {
            Vector2 world = GeoPosition.ToWorld(latitude, longitude);
            Assert.AreEqual(x, world.x, 0.3f);
            Assert.AreEqual(z, world.y, 0.3f);
        }

        [TestCase("PositionReport")]
        [TestCase("StandardClassBPositionReport")]
        public void Parse_ReadsAPosition(string type)
        {
            ShipReport report = AisMessages.Parse(Message(type,
                @"{""UserID"":224123456,""Latitude"":41.1,""Longitude"":1.4,""Sog"":7.5,""Cog"":182.5,""TrueHeading"":180}", "MAR BLAVA@@@"));
            Assert.AreEqual(224123456, report.Mmsi);
            Assert.AreEqual("Mar Blava", report.Name);
            Assert.AreEqual(41.1, report.Latitude);
            Assert.AreEqual(1.4, report.Longitude);
            Assert.AreEqual(7.5f, report.SpeedKnots);
            Assert.AreEqual(182.5f, report.CourseDeg);
            Assert.AreEqual(180f, report.HeadingDeg);
            Assert.IsNull(report.Kind);
        }

        [Test]
        public void Parse_LeavesOutWhatTheShipDoesNotKnow()
        {
            ShipReport report = AisMessages.Parse(Message("PositionReport",
                @"{""UserID"":1,""Latitude"":91,""Longitude"":181,""Sog"":102.3,""Cog"":360,""TrueHeading"":511}", ""));
            Assert.IsNull(report.Name);
            Assert.IsNull(report.Latitude);
            Assert.IsNull(report.SpeedKnots);
            Assert.IsNull(report.CourseDeg);
            Assert.IsNull(report.HeadingDeg);
        }

        [Test]
        public void Parse_ReadsTheSizeAndKindOfBothClasses()
        {
            ShipReport large = AisMessages.Parse(Message("ShipStaticData",
                @"{""UserID"":1,""Name"":""BIG ONE"",""Type"":82,""Dimension"":{""A"":150,""B"":30,""C"":10,""D"":18}}"));
            Assert.AreEqual(ShipKind.Tanker, large.Kind);
            Assert.AreEqual("Big One", large.Name);
            Assert.AreEqual(150f, large.ToBow);
            Assert.AreEqual(18f, large.ToStarboard);
            ShipReport small = AisMessages.Parse(Message("StaticDataReport",
                @"{""UserID"":2,""ReportA"":{""Valid"":false,""Name"":""""},""ReportB"":{""Valid"":true,""ShipType"":36,""Dimension"":{""A"":8,""B"":3,""C"":2,""D"":2}}}"));
            Assert.AreEqual(ShipKind.Sailing, small.Kind);
            Assert.AreEqual("Ship", small.Name);
            Assert.AreEqual(3f, small.ToStern);
        }

        [TestCase("")]
        [TestCase("not json")]
        [TestCase("[]")]
        [TestCase(@"{""MessageType"":""PositionReport""}")]
        [TestCase(@"{""MessageType"":""PositionReport"",""Message"":{""PositionReport"":{""UserID"":""x""}}}")]
        [TestCase(@"{""MessageType"":""BaseStationReport"",""Message"":{""BaseStationReport"":{""UserID"":5}}}")]
        public void Parse_IgnoresWhatItDoesNotUnderstand(string json) => Assert.IsNull(AisMessages.Parse(json));

        [Test]
        public void Subscription_AsksForTheAreaAndErrorsAreRecognised()
        {
            JObject asked = JObject.Parse(AisMessages.Subscription("secret", 41, 1.2, 41.3, 1.6));
            Assert.AreEqual("secret", (string)asked["APIKey"]);
            // A list of areas, each with two corners.
            Assert.AreEqual("[[[41.0,1.2],[41.3,1.6]]]", asked["BoundingBoxes"].ToString(Newtonsoft.Json.Formatting.None));
            CollectionAssert.Contains(asked["FilterMessageTypes"].Select(v => (string)v), "PositionReport");
            Assert.IsTrue(AisMessages.IsError(@"{""error"":""Api Key Is Not Valid""}"));
            Assert.IsFalse(AisMessages.IsError(Message("PositionReport", "{}")));
        }
    }
}
