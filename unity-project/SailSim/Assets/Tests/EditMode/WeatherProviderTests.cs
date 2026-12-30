using NUnit.Framework;
using SailSim.Environment;
using UnityEngine;

namespace SailSim.Tests.EditMode
{
    public sealed class WeatherProviderTests
    {
        private GameObject testObject;
        private WeatherProvider weatherProvider;

        [SetUp]
        public void SetUp()
        {
            testObject = new GameObject("WeatherProviderTestObject");
            weatherProvider = testObject.AddComponent<WeatherProvider>();
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(testObject);

        [Test]
        public void LoadFromCacheJson_ValidSnakeCaseJson_PopulatesActiveSnapshot()
        {
            const string sampleJson = @"{
                ""cache_id"": ""open_meteo_marine_torredembarra_sample"",
                ""version"": ""0.1.0"",
                ""provider"": ""open_meteo_marine"",
                ""current"": {
                    ""wind_speed_knots"": 14.5,
                    ""gust_speed_knots"": 19.2,
                    ""wind_direction_deg"": 45.0,
                    ""wave_height_meters"": 1.1,
                    ""wave_period_seconds"": 5.4,
                    ""cloud_cover_normalized"": 0.35,
                    ""precipitation_mm_per_hour"": 0.0,
                    ""local_hour_of_day"": 22.0,
                    ""is_manual_override"": false
                }
            }";
            weatherProvider.LoadFromCacheJson(sampleJson);
            var snapshot = weatherProvider.ActiveSnapshot;
            Assert.AreEqual(14.5f, snapshot.windSpeedKnots, 0.001f);
            Assert.IsFalse(snapshot.isManualOverride);
        }

        [Test]
        public void SetManualOverride_True_MarksActiveSnapshotAsOverride()
        {
            weatherProvider.SetManualOverride(true);
            Assert.IsTrue(weatherProvider.ActiveSnapshot.isManualOverride);
        }
    }
}
