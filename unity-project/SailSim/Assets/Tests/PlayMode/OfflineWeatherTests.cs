using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using SailSim.Environment;
using UnityEngine;
using UnityEngine.TestTools;

namespace SailSim.Tests.PlayMode
{
    public sealed class OfflineWeatherTests
    {
        private sealed class FakeSource : IWeatherSource
        {
            public MarineWeatherCache Weather;

            public IEnumerator Fetch(double latitude, double longitude, Action<MarineWeatherCache> onSuccess, Action<string> onError)
            {
                yield return null;
                if (Weather != null) onSuccess(Weather);
                else onError("no connection");
            }
        }

        private readonly FakeSource source = new();
        private WeatherProvider weather;

        [SetUp]
        public void SetUp()
        {
            source.Weather = null;
            weather = new GameObject("Weather").AddComponent<WeatherProvider>();
            weather.Source = source;
            weather.CachePath = Path.Combine(Application.temporaryCachePath, "test_weather_cache.json");
            File.Delete(weather.CachePath);
        }

        [TearDown]
        public void TearDown()
        {
            File.Delete(weather.CachePath);
            UnityEngine.Object.Destroy(weather.gameObject);
        }

        private IEnumerator Refresh()
        {
            weather.UseLiveWeather();
            Assert.AreEqual(WeatherStatus.Downloading, weather.Status);
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator Offline_ReusesTheLastDownload()
        {
            source.Weather = new MarineWeatherCache
            {
                fetchedAtUtc = "2026-12-30T12:00:00Z",
                current = new MarineWeatherSnapshot { windSpeedKnots = 23f }
            };
            yield return Refresh();
            Assert.AreEqual(WeatherStatus.Live, weather.Status);

            weather.SetManualWeather(new MarineWeatherSnapshot { windSpeedKnots = 5f });
            source.Weather = null;
            yield return Refresh();
            Assert.AreEqual(WeatherStatus.OfflineSaved, weather.Status);
            Assert.AreEqual(23f, weather.ActiveSnapshot.windSpeedKnots);
            Assert.IsFalse(string.IsNullOrEmpty(weather.SavedAtUtc));
        }

        [UnityTest]
        public IEnumerator OfflineTheFirstTime_UsesTheBundledSample()
        {
            yield return Refresh();
            Assert.AreEqual(WeatherStatus.OfflineSample, weather.Status);
            Assert.AreEqual(14.5f, weather.ActiveSnapshot.windSpeedKnots);
        }

        [UnityTest]
        public IEnumerator OfflineWithADamagedDownload_UsesTheBundledSample()
        {
            File.WriteAllText(weather.CachePath, "{\"current\": {\"wind_spe");
            yield return Refresh();
            Assert.AreEqual(WeatherStatus.OfflineSample, weather.Status);
        }
    }
}
