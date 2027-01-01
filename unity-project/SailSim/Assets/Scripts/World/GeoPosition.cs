using System;
using UnityEngine;

namespace SailSim.World
{
    /// <summary>Turns latitude and longitude into the game's coordinates, which are metres of UTM zone 31 from the chart's origin.</summary>
    public static class GeoPosition
    {
        // The same origin as in tools/import_bathymetry.py.
        private const double OriginEast = 365651, OriginNorth = 4554594;
        private const double Radius = 6378137, Flattening = 1 / 298.257222101, Scale = 0.9996, CentralLongitude = 3;

        public static Vector2 ToWorld(double latitude, double longitude)
        {
            const double e2 = Flattening * (2 - Flattening), e4 = e2 * e2, e6 = e4 * e2, ep2 = e2 / (1 - e2);
            double lat = latitude * Math.PI / 180, sin = Math.Sin(lat), cos = Math.Cos(lat), tan = sin / cos;
            double n = Radius / Math.Sqrt(1 - e2 * sin * sin), t = tan * tan, c = ep2 * cos * cos;
            double a = cos * (longitude - CentralLongitude) * Math.PI / 180;
            double m = Radius * ((1 - e2 / 4 - 3 * e4 / 64 - 5 * e6 / 256) * lat
                - (3 * e2 / 8 + 3 * e4 / 32 + 45 * e6 / 1024) * Math.Sin(2 * lat)
                + (15 * e4 / 256 + 45 * e6 / 1024) * Math.Sin(4 * lat) - 35 * e6 / 3072 * Math.Sin(6 * lat));
            double a2 = a * a, a3 = a2 * a, a4 = a2 * a2;
            double east = 500000 + Scale * n * (a + (1 - t + c) * a3 / 6 + (5 - 18 * t + t * t + 72 * c - 58 * ep2) * a4 * a / 120);
            double north = Scale * (m + n * tan * (a2 / 2 + (5 - t + 9 * c + 4 * c * c) * a4 / 24 +
                (61 - 58 * t + t * t + 600 * c - 330 * ep2) * a4 * a2 / 720));
            return new Vector2((float)(east - OriginEast), (float)(north - OriginNorth));
        }
    }
}
