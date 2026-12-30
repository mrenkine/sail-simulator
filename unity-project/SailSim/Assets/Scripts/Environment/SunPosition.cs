using UnityEngine;

namespace SailSim.Environment
{
    public static class SunPosition
    {
        private const float LatitudeDeg = 41.13f;
        private const float LongitudeDeg = 1.4f;

        /// <summary>Unit vector towards the sun over Torredembarra: x east, y up, z north. Good to about a degree.</summary>
        public static Vector3 Direction(float clockHour, int dayOfYear)
        {
            // Spain is one hour ahead of Greenwich, and two from the end of March to the end of October.
            bool summerTime = dayOfYear >= 88 && dayOfYear < 299;
            float solarHour = clockHour - (summerTime ? 2f : 1f) + LongitudeDeg / 15f;
            float hourAngle = (solarHour - 12f) * 15f * Mathf.Deg2Rad;
            float declination = -23.44f * Mathf.Deg2Rad * Mathf.Cos(2f * Mathf.PI * (dayOfYear + 10) / 365f);
            const float latitude = LatitudeDeg * Mathf.Deg2Rad;

            return new Vector3(
                -Mathf.Cos(declination) * Mathf.Sin(hourAngle),
                Mathf.Sin(latitude) * Mathf.Sin(declination) + Mathf.Cos(latitude) * Mathf.Cos(declination) * Mathf.Cos(hourAngle),
                Mathf.Cos(latitude) * Mathf.Sin(declination) - Mathf.Sin(latitude) * Mathf.Cos(declination) * Mathf.Cos(hourAngle));
        }

        public static float ElevationDeg(Vector3 direction) => Mathf.Asin(Mathf.Clamp(direction.y, -1f, 1f)) * Mathf.Rad2Deg;
    }
}
