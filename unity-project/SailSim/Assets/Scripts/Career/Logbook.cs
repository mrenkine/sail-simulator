using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace SailSim.Career
{
    /// <summary>What has been sailed, on one trip or in all.</summary>
    [Serializable]
    public sealed class SailedLog
    {
        [JsonProperty("started")] public string started;
        /// <summary>False when the boat didn't come back to a berth.</summary>
        [JsonProperty("moored")] public bool moored;
        [JsonProperty("sail_miles")] public double sailMiles;
        [JsonProperty("motor_miles")] public double motorMiles;
        /// <summary>Included in the other two.</summary>
        [JsonProperty("autopilot_miles")] public double autopilotMiles;
        [JsonProperty("night_miles")] public double nightMiles;
        [JsonProperty("hours")] public double hours;
        [JsonProperty("top_speed_knots")] public float topSpeedKnots;
        [JsonProperty("top_wind_knots")] public float topWindKnots;

        [JsonIgnore] public double Miles => sailMiles + motorMiles;

        internal void Add(double miles, double addedHours, bool motoring, bool autopilot, bool night, float speedKnots, float windKnots)
        {
            if (motoring) motorMiles += miles;
            else sailMiles += miles;
            if (autopilot) autopilotMiles += miles;
            if (night) nightMiles += miles;
            hours += addedHours;
            topSpeedKnots = Math.Max(topSpeedKnots, speedKnots);
            topWindKnots = Math.Max(topWindKnots, windKnots);
        }
    }

    /// <summary>The boat's logbook: every trip, from casting off to mooring again, and the totals.</summary>
    [Serializable]
    public sealed class Logbook
    {
        public static readonly int[] MilestoneMiles = { 1, 5, 10, 25, 50, 100, 250, 500, 1000 };
        private const int MostTrips = 200;
        // Shorter than this is only manoeuvring, which still counts in the totals.
        private const double ShortestTripMiles = 0.05;
        // A moored or drifting boat is moved by the sea without going anywhere.
        private const float SlowestKnots = 0.3f, AverageSeconds = 3f;

        [JsonProperty("version")] public int version = 1;
        [JsonProperty("total")] public SailedLog total = new();
        /// <summary>The oldest first.</summary>
        [JsonProperty("trips")] public List<SailedLog> trips = new();
        /// <summary>Null in port.</summary>
        [JsonProperty("current")] public SailedLog current;

        private float averageKnots;

        public void Begin(DateTime now)
        {
            End(false);
            averageKnots = 0f;
            current = new SailedLog { started = now.ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture) };
        }

        public void End(bool moored)
        {
            if (current == null) return;
            current.moored = moored;
            if (current.Miles >= ShortestTripMiles) trips.Add(current);
            if (trips.Count > MostTrips) trips.RemoveRange(0, trips.Count - MostTrips);
            current = null;
        }

        /// <summary>Returns the milestone in miles that has just been reached, or 0.</summary>
        public int Sail(float seconds, float speedKnots, bool motoring, bool autopilot, bool night, float windKnots)
        {
            if (current == null || seconds <= 0f) return 0;
            // A wave can push the boat faster for a moment.
            averageKnots += (speedKnots - averageKnots) * Math.Min(1f, seconds / AverageSeconds);
            double hours = seconds / 3600.0, miles = speedKnots < SlowestKnots ? 0.0 : speedKnots * hours, before = total.Miles;
            current.Add(miles, hours, motoring, autopilot, night, averageKnots, windKnots);
            total.Add(miles, hours, motoring, autopilot, night, averageKnots, windKnots);
            foreach (int milestone in MilestoneMiles)
                if (before < milestone && total.Miles >= milestone) return milestone;
            return 0;
        }

        /// <summary>The next one to reach, or 0 after the last.</summary>
        public int NextMilestone()
        {
            foreach (int milestone in MilestoneMiles)
                if (total.Miles < milestone) return milestone;
            return 0;
        }

        public string ToJson() => JsonConvert.SerializeObject(this, Formatting.Indented);

        /// <summary>Returns null if the text isn't a logbook.</summary>
        public static Logbook FromJson(string json)
        {
            try
            {
                var book = JsonConvert.DeserializeObject<Logbook>(json);
                return book?.total == null || book.trips == null ? null : book;
            }
            catch (JsonException)
            {
                return null;
            }
        }
    }
}
