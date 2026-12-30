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

    /// <summary>Where the current weather came from.</summary>
    public enum WeatherStatus
    {
        Manual,
        Downloading,
        Live,
        OfflineSaved,
        OfflineSample,
        OfflineUnchanged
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
        public WeatherStatus Status { get; private set; } = WeatherStatus.Manual;
        /// <summary>When the weather was downloaded, if Status is OfflineSaved.</summary>
        public string SavedAtUtc { get; private set; }

        private static string CachePath => Path.Combine(Application.persistentDataPath, "weather_cache.json");
        private static string SamplePath =>
            Path.Combine(Application.streamingAssetsPath, "Weather", "open_meteo_marine_cache.json");

        private void Awake() => RefreshWeather();

        /// <summary>Switches to real weather, falling back to the last download and then to the bundled sample.</summary>
        public void UseLiveWeather()
        {
            useManualOverride = false;
            Status = WeatherStatus.Downloading;
            StopAllCoroutines();
            StartCoroutine(source.Fetch(latitude, longitude, OnFetched, OnFetchFailed));
        }

        private void OnFetched(MarineWeatherCache weather)
        {
            activeSnapshot = weather.current;
            Status = WeatherStatus.Live;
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
                Status = WeatherStatus.OfflineUnchanged;
                return;
            }
            string json = File.ReadAllText(path);
            LoadFromCacheJson(json);
            SavedAtUtc = hasCache ? JsonConvert.DeserializeObject<MarineWeatherCache>(json)?.fetchedAtUtc : null;
            Status = hasCache ? WeatherStatus.OfflineSaved : WeatherStatus.OfflineSample;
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
                Status = WeatherStatus.Manual;
                activeSnapshot = manualSnapshot;
                activeSnapshot.isManualOverride = true;
            }
        }
    }
}
