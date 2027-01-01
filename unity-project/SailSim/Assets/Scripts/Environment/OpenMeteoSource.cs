using System;
using System.Collections;
using System.Globalization;
using Newtonsoft.Json;
using UnityEngine.Networking;

namespace SailSim.Environment
{
    /// <summary>Reads wind from Open-Meteo's forecast API and waves from its marine API. No key is needed.</summary>
    public sealed class OpenMeteoSource : IWeatherSource
    {
        private const int TimeoutSeconds = 10;

        private sealed class Response<T>
        {
            [JsonProperty("current")] public T current;
        }

        private sealed class Wind
        {
            [JsonProperty("time")] public string time;
            [JsonProperty("wind_speed_10m")] public float? speed;
            [JsonProperty("wind_gusts_10m")] public float? gusts;
            [JsonProperty("wind_direction_10m")] public float? direction;
            [JsonProperty("cloud_cover")] public float? cloudCover;
            [JsonProperty("precipitation")] public float? precipitation;
        }

        private sealed class Waves
        {
            [JsonProperty("wave_height")] public float? height;
            [JsonProperty("wave_period")] public float? period;
            [JsonProperty("wave_direction")] public float? direction;
        }

        public IEnumerator Fetch(
            double latitude, double longitude, Action<MarineWeatherCache> onSuccess, Action<string> onError)
        {
            string position = string.Format(
                CultureInfo.InvariantCulture, "latitude={0}&longitude={1}&timezone=auto", latitude, longitude);
            using UnityWebRequest wind = UnityWebRequest.Get(
                "https://api.open-meteo.com/v1/forecast?" + position + "&wind_speed_unit=kn" +
                "&current=wind_speed_10m,wind_gusts_10m,wind_direction_10m,cloud_cover,precipitation");
            using UnityWebRequest waves = UnityWebRequest.Get(
                "https://marine-api.open-meteo.com/v1/marine?" + position +
                "&current=wave_height,wave_period,wave_direction");
            wind.timeout = waves.timeout = TimeoutSeconds;

            UnityWebRequestAsyncOperation windRequest = wind.SendWebRequest();
            yield return waves.SendWebRequest();
            yield return windRequest;

            if (wind.result != UnityWebRequest.Result.Success || waves.result != UnityWebRequest.Result.Success)
            {
                onError(wind.error ?? waves.error);
                yield break;
            }

            MarineWeatherCache weather;
            try
            {
                weather = Parse(wind.downloadHandler.text, waves.downloadHandler.text, DateTime.UtcNow);
            }
            catch (Exception e) when (e is JsonException || e is FormatException)
            {
                onError(e.Message);
                yield break;
            }
            onSuccess(weather);
        }

        public static MarineWeatherCache Parse(string windJson, string wavesJson, DateTime fetchedAtUtc)
        {
            Wind wind = JsonConvert.DeserializeObject<Response<Wind>>(windJson)?.current;
            Waves waves = JsonConvert.DeserializeObject<Response<Waves>>(wavesJson)?.current;
            if (wind?.speed == null || wind.direction == null)
                throw new FormatException("Open-Meteo returned no wind for this position.");
            if (string.IsNullOrEmpty(wind.time)) throw new FormatException("Open-Meteo returned no time.");

            DateTime local = DateTime.Parse(wind.time, CultureInfo.InvariantCulture);
            return new MarineWeatherCache
            {
                cacheId = "open_meteo_marine",
                version = "0.1.0",
                provider = "open_meteo_marine",
                fetchedAtUtc = fetchedAtUtc.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
                ttlSeconds = 900,
                current = new MarineWeatherSnapshot
                {
                    windSpeedKnots = wind.speed.Value,
                    gustSpeedKnots = wind.gusts ?? wind.speed.Value,
                    windDirectionDeg = wind.direction.Value,
                    // The marine model has gaps close to the coast; treat those as flat water.
                    waveHeightMeters = waves?.height ?? 0f,
                    wavePeriodSeconds = waves?.period ?? 0f,
                    waveDirectionDeg = waves?.direction ?? wind.direction.Value,
                    cloudCoverNormalized = (wind.cloudCover ?? 0f) / 100f,
                    // Open-Meteo reports the total for the preceding 15 minutes.
                    precipitationMmPerHour = (wind.precipitation ?? 0f) * 4f,
                    localHourOfDay = local.Hour + local.Minute / 60f
                }
            };
        }
    }
}
