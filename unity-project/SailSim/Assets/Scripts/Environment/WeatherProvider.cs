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

        [Header("Time of day")]
        [Tooltip("How many times faster than real time the hour goes by. 0 stops it.")]
        [SerializeField] private float timeSpeed = 12f;

        /// <summary>Choices for TimeSpeed: stopped, real time, an hour in five minutes and an hour in one minute.</summary>
        public static readonly float[] TimeSpeeds = { 0f, 1f, 12f, 60f };

        private float secondsToAdd;
        private string cachePath;

        public IWeatherSource Source { get; set; } = new OpenMeteoSource();
        /// <summary>Where the last download is kept for offline use.</summary>
        public string CachePath
        {
            get => cachePath ??= Path.Combine(Application.persistentDataPath, "weather_cache.json");
            set => cachePath = value;
        }

        /// <summary>The forecast or the weather chosen in the menu. Its wind is an average.</summary>
        public MarineWeatherSnapshot ActiveSnapshot => activeSnapshot;
        /// <summary>The wind at this moment, with its gusts, lulls and shifts.</summary>
        public float WindSpeedKnots
        {
            get
            {
                GustModel.Evaluate(activeSnapshot.windSpeedKnots, activeSnapshot.gustSpeedKnots, Time.time, out float knots, out _);
                return knots;
            }
        }
        public float WindDirectionDeg
        {
            get
            {
                GustModel.Evaluate(activeSnapshot.windSpeedKnots, activeSnapshot.gustSpeedKnots, Time.time, out _, out float shift);
                return Mathf.Repeat(activeSnapshot.windDirectionDeg + shift, 360f);
            }
        }
        public bool IsManual => useManualOverride;
        public float TimeSpeed { get => timeSpeed; set => timeSpeed = Mathf.Max(0f, value); }
        public WeatherStatus Status { get; private set; } = WeatherStatus.Manual;
        /// <summary>When the weather was downloaded, if Status is OfflineSaved.</summary>
        public string SavedAtUtc { get; private set; }

        private static string SamplePath =>
            Path.Combine(Application.streamingAssetsPath, "Weather", "open_meteo_marine_cache.json");

        private void Awake() => RefreshWeather();

        private void Update() => PassTime(Time.deltaTime);

        /// <summary>Moves the clock on. It stands still while the game is paused.</summary>
        public void PassTime(float realSeconds)
        {
            secondsToAdd += realSeconds * timeSpeed;
            // Less than a second would get lost in the rounding of the hour.
            if (secondsToAdd < 1f) return;
            activeSnapshot.localHourOfDay = Mathf.Repeat(activeSnapshot.localHourOfDay + secondsToAdd / 3600f, 24f);
            secondsToAdd = 0f;
        }

        /// <summary>Switches to real weather, falling back to the last download and then to the bundled sample.</summary>
        public void UseLiveWeather()
        {
            useManualOverride = false;
            Status = WeatherStatus.Downloading;
            StopAllCoroutines();
            StartCoroutine(Source.Fetch(latitude, longitude, OnFetched, OnFetchFailed));
        }

        private void OnFetched(MarineWeatherCache weather)
        {
            activeSnapshot = weather.current;
            Status = WeatherStatus.Live;
            try
            {
                File.WriteAllText(CachePath, JsonConvert.SerializeObject(weather));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Debug.LogWarning($"Could not save the weather for offline use: {e.Message}");
            }
        }

        private void OnFetchFailed(string error)
        {
            Debug.LogWarning($"Live weather failed: {error}");
            if (TryLoadFile(CachePath, out MarineWeatherCache saved))
            {
                activeSnapshot = saved.current;
                SavedAtUtc = saved.fetchedAtUtc;
                Status = WeatherStatus.OfflineSaved;
            }
            else if (TryLoadFile(SamplePath, out MarineWeatherCache sample))
            {
                activeSnapshot = sample.current;
                Status = WeatherStatus.OfflineSample;
            }
            else
            {
                Status = WeatherStatus.OfflineUnchanged;
            }
        }

        /// <summary>A damaged file, for example after a power cut while saving, counts as missing.</summary>
        private static bool TryLoadFile(string path, out MarineWeatherCache weather)
        {
            weather = null;
            try
            {
                if (File.Exists(path)) weather = JsonConvert.DeserializeObject<MarineWeatherCache>(File.ReadAllText(path));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
            {
                Debug.LogWarning($"Could not read the weather in {path}: {e.Message}");
            }
            return weather != null;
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
