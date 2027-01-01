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

        [Test]
        public void OpenMeteoParse_ReadsRealResponseShape()
        {
            const string wind = @"{""current"":{""time"":""2026-12-30T12:30"",""wind_speed_10m"":5.1,""wind_gusts_10m"":11.7,
                ""wind_direction_10m"":279,""cloud_cover"":91,""precipitation"":0.5}}";
            const string waves = @"{""current"":{""wave_height"":0.14,""wave_period"":3.40,""wave_direction"":107}}";
            var weather = OpenMeteoSource.Parse(wind, waves, System.DateTime.UtcNow).current;
            Assert.AreEqual(5.1f, weather.windSpeedKnots, 0.001f);
            Assert.AreEqual(279f, weather.windDirectionDeg, 0.001f);
            Assert.AreEqual(107f, weather.waveDirectionDeg, 0.001f);
            Assert.AreEqual(0.91f, weather.cloudCoverNormalized, 0.001f);
            Assert.AreEqual(2f, weather.precipitationMmPerHour, 0.001f);
            Assert.AreEqual(12.5f, weather.localHourOfDay, 0.001f);
        }

        [Test]
        public void OpenMeteoParse_WithoutWaves_UsesFlatWater()
        {
            const string wind = @"{""current"":{""time"":""2026-12-30T12:30"",""wind_speed_10m"":5,""wind_direction_10m"":90}}";
            const string waves = @"{""current"":{""wave_height"":null,""wave_period"":null,""wave_direction"":null}}";
            Assert.AreEqual(0f, OpenMeteoSource.Parse(wind, waves, System.DateTime.UtcNow).current.waveHeightMeters);
        }

        [Test]
        public void OpenMeteoParse_WithoutWind_Throws() => Assert.Throws<System.FormatException>(
            () => OpenMeteoSource.Parse(@"{""current"":{}}", @"{""current"":{}}", System.DateTime.UtcNow));

        [Test]
        public void OpenMeteoParse_WithoutTime_Throws() => Assert.Throws<System.FormatException>(
            () => OpenMeteoSource.Parse(
                @"{""current"":{""wind_speed_10m"":5,""wind_direction_10m"":90}}", @"{""current"":{}}", System.DateTime.UtcNow));
    }
}
