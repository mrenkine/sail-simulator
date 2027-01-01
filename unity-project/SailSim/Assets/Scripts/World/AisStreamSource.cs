using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace SailSim.World
{
    /// <summary>Listens to aisstream.io, a free service that needs a key, without holding up the game.</summary>
    public sealed class AisStreamSource : IShipSource
    {
        private const string Service = "wss://stream.aisstream.io/v0/stream";
        // From Tarragona's anchorage to beyond Calafell, which is about as far as the camera sees.
        private const double South = 41.00, West = 1.22, North = 41.25, East = 1.60;
        private const int MostWaiting = 2000, FirstRetrySeconds = 15, LastRetrySeconds = 300;

        private readonly string key;
        private readonly Uri address;
        private readonly ConcurrentQueue<string> messages = new();
        private readonly CancellationTokenSource stop = new();
        private volatile ShipSourceStatus status = ShipSourceStatus.Connecting;

        public ShipSourceStatus Status => status;

        /// <summary>The address is only given in tests.</summary>
        public AisStreamSource(string key, string address = Service)
        {
            this.key = key;
            this.address = new Uri(address);
            Task.Run(Listen);
        }

        public bool TryRead(out string json) => messages.TryDequeue(out json);

        public void Dispose() => stop.Cancel();

        private async Task Listen()
        {
            int wait = FirstRetrySeconds;
            while (!stop.IsCancellationRequested)
            {
                try
                {
                    using var socket = new ClientWebSocket();
                    await socket.ConnectAsync(address, stop.Token);
                    byte[] hello = Encoding.UTF8.GetBytes(AisMessages.Subscription(key, South, West, North, East));
                    await socket.SendAsync(new ArraySegment<byte>(hello), WebSocketMessageType.Text, true, stop.Token);
                    while (await Receive(socket) is { } json)
                    {
                        if (status != ShipSourceStatus.Connected && AisMessages.IsError(json))
                        {
                            // Asking again with the same key would be refused again.
                            status = ShipSourceStatus.Refused;
                            return;
                        }
                        status = ShipSourceStatus.Connected;
                        wait = FirstRetrySeconds;
                        if (messages.Count < MostWaiting) messages.Enqueue(json);
                    }
                }
                catch (Exception) when (!stop.IsCancellationRequested)
                {
                    // No connection. The menu shows it.
                }
                catch (Exception)
                {
                    return;
                }
                status = ShipSourceStatus.Offline;
                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(wait), stop.Token);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                wait = Math.Min(wait * 2, LastRetrySeconds);
            }
        }

        /// <summary>A whole message, or null when the service closes the connection.</summary>
        private async Task<string> Receive(ClientWebSocket socket)
        {
            var part = new ArraySegment<byte>(new byte[8192]);
            using var whole = new MemoryStream();
            WebSocketReceiveResult result;
            do
            {
                result = await socket.ReceiveAsync(part, stop.Token);
                if (result.MessageType == WebSocketMessageType.Close) return null;
                whole.Write(part.Array, 0, result.Count);
            }
            while (!result.EndOfMessage);
            return Encoding.UTF8.GetString(whole.ToArray());
        }
    }
}
