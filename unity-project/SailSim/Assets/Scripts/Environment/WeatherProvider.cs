using System;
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

        public MarineWeatherSnapshot ActiveSnapshot => activeSnapshot;

        private void Awake() => RefreshWeather();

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
                activeSnapshot = manualSnapshot;
                activeSnapshot.isManualOverride = true;
            }
        }
    }
}
