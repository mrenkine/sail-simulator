using System;
using System.IO;
using Newtonsoft.Json;
using UnityEngine;

namespace SailSim.Environment
{
    [Serializable]
    public struct MarineWeatherSnapshot
    {
        [JsonProperty("wind_speed_knots")] public float windSpeedKnots;
        [JsonProperty("gust_speed_knots")] public float gustSpeedKnots;
        [JsonProperty("wind_direction_deg")] public float windDirectionDeg;
        [JsonProperty("wave_height_meters")] public float waveHeightMeters;
        [JsonProperty("wave_period_seconds")] public float wavePeriodSeconds;
        [JsonProperty("wave_direction_deg")] public float waveDirectionDeg;
        [JsonProperty("cloud_cover_normalized")] public float cloudCoverNormalized;
        [JsonProperty("precipitation_mm_per_hour")] public float precipitationMmPerHour;
        [JsonProperty("local_hour_of_day")] public float localHourOfDay;
        [JsonProperty("is_manual_override")] public bool isManualOverride;
    }

    [Serializable]
    public sealed class MarineWeatherCache
    {
        [JsonProperty("cache_id")] public string cacheId;
        [JsonProperty("version")] public string version;
        [JsonProperty("provider")] public string provider;
        [JsonProperty("fetched_at_utc")] public string fetchedAtUtc;
        [JsonProperty("ttl_seconds")] public int ttlSeconds;
        [JsonProperty("frozen_for_offline_testing")] public bool frozenForOfflineTesting;
        [JsonProperty("current")] public MarineWeatherSnapshot current;
    }

    public sealed class WeatherProvider : MonoBehaviour
    {
        [SerializeField] private bool useManualOverride;
        [SerializeField] private MarineWeatherSnapshot manualSnapshot;
        [SerializeField] private MarineWeatherSnapshot activeSnapshot;

        [Header("Live weather (default: Port de Torredembarra)")]
        [SerializeField] private double latitude = 41.133;
        [SerializeField] private double longitude = 1.404;

        private readonly IWeatherSource source = new OpenMeteoSource();

        public MarineWeatherSnapshot ActiveSnapshot => activeSnapshot;
        public bool IsManual => useManualOverride;
        /// <summary>Where the current weather came from, to show to the player.</summary>
        public string Status { get; private set; } = "manual";

        private static string CachePath => Path.Combine(Application.persistentDataPath, "weather_cache.json");
        private static string SamplePath =>
            Path.Combine(Application.streamingAssetsPath, "Weather", "open_meteo_marine_cache.json");

        private void Awake() => RefreshWeather();

        /// <summary>Switches to real weather, falling back to the last download and then to the bundled sample.</summary>
        public void UseLiveWeather()
        {
            useManualOverride = false;
            Status = "downloading";
            StopAllCoroutines();
            StartCoroutine(source.Fetch(latitude, longitude, OnFetched, OnFetchFailed));
        }

        private void OnFetched(MarineWeatherCache weather)
        {
            activeSnapshot = weather.current;
            Status = "live";
            try
            {
                File.WriteAllText(CachePath, JsonConvert.SerializeObject(weather));
            }
            catch (IOException e)
            {
                Debug.LogWarning($"Could not save the weather for offline use: {e.Message}");
            }
        }

        private void OnFetchFailed(string error)
        {
            Debug.LogWarning($"Live weather failed: {error}");
            bool hasCache = File.Exists(CachePath);
            string path = hasCache ? CachePath : SamplePath;
            if (!File.Exists(path))
            {
                Status = "offline, unchanged";
                return;
            }
            string json = File.ReadAllText(path);
            LoadFromCacheJson(json);
            Status = hasCache
                ? $"offline, saved {JsonConvert.DeserializeObject<MarineWeatherCache>(json)?.fetchedAtUtc}"
                : "offline, sample";
        }

        public void SetManualOverride(bool enabled)
        {
            useManualOverride = enabled;
            RefreshWeather();
        }

        public void SetManualWeather(MarineWeatherSnapshot weather)
        {
            manualSnapshot = weather;
            SetManualOverride(true);
        }

        public void LoadFromCacheJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return;
            var cache = JsonConvert.DeserializeObject<MarineWeatherCache>(json);
            if (cache != null) activeSnapshot = cache.current;
        }

        public void RefreshWeather()
        {
            if (useManualOverride)
            {
                StopAllCoroutines();
                Status = "manual";
                activeSnapshot = manualSnapshot;
                activeSnapshot.isManualOverride = true;
            }
        }
    }
}
