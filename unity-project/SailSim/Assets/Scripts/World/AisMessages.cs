using System;
using System.Globalization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace SailSim.World
{
    public enum ShipKind
    {
        Unknown,
        Sailing,
        Pleasure,
        Fishing,
        Passenger,
        Cargo,
        Tanker,
        Work
    }

    /// <summary>What one AIS message says about a ship. Anything that it doesn't say is null.</summary>
    public sealed class ShipReport
    {
        public long Mmsi;
        public string Name;
        public double? Latitude, Longitude;
        public float? SpeedKnots, CourseDeg, HeadingDeg;
        public ShipKind? Kind;
        /// <summary>Metres from the antenna to the bow and the stern, and to port and starboard.</summary>
        public float? ToBow, ToStern, ToPort, ToStarboard;
    }

    /// <summary>Reads the messages of aisstream.io. Their fields are those of github.com/aisstream/ais-message-models.</summary>
    public static class AisMessages
    {
        // AIS sends these values for "not available".
        private const float NoSpeed = 102.3f, NoCourse = 360f, NoHeading = 511f;

        public static readonly string[] Types =
        {
            "PositionReport", "StandardClassBPositionReport", "ExtendedClassBPositionReport", "ShipStaticData", "StaticDataReport"
        };

        /// <summary>The corners are given as latitude and longitude.</summary>
        public static string Subscription(string key, double south, double west, double north, double east)
        {
            var box = new JArray { new JArray(south, west), new JArray(north, east) };
            return new JObject
            {
                ["APIKey"] = key,
                ["BoundingBoxes"] = new JArray { box },
                ["FilterMessageTypes"] = new JArray(Types)
            }.ToString(Formatting.None);
        }

        /// <summary>The service refuses a subscription with a message that only has an error.</summary>
        public static bool IsError(string json)
        {
            try
            {
                return JObject.Parse(json)["error"] != null;
            }
            catch (JsonException)
            {
                return false;
            }
        }

        /// <summary>Returns null for messages that are damaged or don't describe a ship.</summary>
        public static ShipReport Parse(string json)
        {
            try
            {
                JObject message = JObject.Parse(json);
                var type = (string)message["MessageType"];
                if (type == null || Array.IndexOf(Types, type) < 0 || message["Message"]?[type] is not JObject body) return null;
                var report = new ShipReport
                {
                    Mmsi = (long?)body["UserID"] ?? 0,
                    Name = Clean((string)message["MetaData"]?["ShipName"])
                };
                if (report.Mmsi == 0) return null;
                if (type == "StaticDataReport")
                {
                    report.Name = Clean((string)body["ReportA"]?["Name"]) ?? report.Name;
                    if (body["ReportB"] is JObject details && ((bool?)details["Valid"] ?? true))
                        ReadShip(report, details["ShipType"], details["Dimension"]);
                    return report;
                }
                report.Name = Clean((string)body["Name"]) ?? report.Name;
                if (body["Type"] != null) ReadShip(report, body["Type"], body["Dimension"]);
                if (type != "ShipStaticData") ReadPosition(report, body);
                return report;
            }
            catch (Exception e) when (e is JsonException or FormatException or ArgumentException or InvalidCastException or OverflowException)
            {
                return null;
            }
        }

        private static void ReadPosition(ShipReport report, JObject body)
        {
            double? latitude = (double?)body["Latitude"], longitude = (double?)body["Longitude"];
            // 91 and 181 degrees mean that the position isn't known.
            if (latitude is >= -90 and <= 90 && longitude is >= -180 and <= 180)
            {
                report.Latitude = latitude;
                report.Longitude = longitude;
            }
            float? speed = (float?)body["Sog"], course = (float?)body["Cog"], heading = (float?)body["TrueHeading"];
            if (speed is >= 0f and < NoSpeed - 0.05f) report.SpeedKnots = speed;
            if (course is >= 0f and < NoCourse) report.CourseDeg = course;
            if (heading is >= 0f and < NoHeading and < 360f) report.HeadingDeg = heading;
        }

        private static void ReadShip(ShipReport report, JToken type, JToken size)
        {
            report.Kind = KindOf((int?)type ?? 0);
            float bow = (float?)size?["A"] ?? 0f, stern = (float?)size?["B"] ?? 0f;
            float port = (float?)size?["C"] ?? 0f, starboard = (float?)size?["D"] ?? 0f;
            if (bow + stern < 2f) return;
            report.ToBow = bow;
            report.ToStern = stern;
            report.ToPort = port;
            report.ToStarboard = starboard;
        }

        public static ShipKind KindOf(int type) => type switch
        {
            30 => ShipKind.Fishing,
            36 => ShipKind.Sailing,
            37 => ShipKind.Pleasure,
            (>= 31 and <= 35) or (>= 50 and <= 59) => ShipKind.Work,
            >= 40 and <= 49 => ShipKind.Passenger,
            >= 60 and <= 69 => ShipKind.Passenger,
            >= 70 and <= 79 => ShipKind.Cargo,
            >= 80 and <= 89 => ShipKind.Tanker,
            _ => ShipKind.Unknown
        };

        /// <summary>Names come in capitals and filled up with spaces or @.</summary>
        private static string Clean(string name)
        {
            name = name?.Replace('@', ' ').Trim();
            return string.IsNullOrEmpty(name) ? null : CultureInfo.InvariantCulture.TextInfo.ToTitleCase(name.ToLowerInvariant());
        }
    }
}
