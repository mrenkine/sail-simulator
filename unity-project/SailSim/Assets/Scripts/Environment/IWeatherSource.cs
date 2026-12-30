using System;
using System.Collections;

namespace SailSim.Environment
{
    /// <summary>A provider of current conditions. Copernicus or NOAA can be added by implementing this.</summary>
    public interface IWeatherSource
    {
        /// <summary>Coroutine that calls exactly one of the callbacks when it finishes.</summary>
        IEnumerator Fetch(double latitude, double longitude, Action<MarineWeatherCache> onSuccess, Action<string> onError);
    }
}
