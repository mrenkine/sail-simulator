using System;

namespace SailSim.World
{
    public enum ShipSourceStatus
    {
        Connecting,
        Connected,
        /// <summary>It tries again by itself after a while.</summary>
        Offline,
        /// <summary>The service didn't accept the key.</summary>
        Refused
    }

    /// <summary>Where the positions of real ships come from.</summary>
    public interface IShipSource : IDisposable
    {
        ShipSourceStatus Status { get; }
        /// <summary>Takes the next message, if there is one. Call it from the main thread.</summary>
        bool TryRead(out string json);
    }
}
