using System;
using System.Collections.Generic;
using System.IO;
using SailSim.Boat;
using SailSim.Core;
using SailSim.Environment;
using UnityEngine;

namespace SailSim.World
{
    /// <summary>A real ship near the port, placed where it should be now after its last report.</summary>
    public sealed class LiveShip
    {
        private const float JumpMeters = 300f, CatchUpSeconds = 4f, LongestGuessSeconds = 180f;

        internal GameObject View;
        internal Mesh Mesh;
        internal bool ModelOutOfDate = true;
        internal float ReportedAt;
        private Vector2 reported;
        private Vector2 antennaToMiddle;
        private bool placed;
        private float? course, compass;

        public long Mmsi { get; }
        public string Name { get; private set; }
        public ShipKind Kind { get; private set; }
        public float Length { get; private set; } = 11f;
        public float Beam { get; private set; } = 3.6f;
        public Vector2 Position { get; private set; }
        public float HeadingDeg { get; private set; }
        public float SpeedKnots { get; private set; }
        /// <summary>Hidden ships are ashore, or in the port among the boats of the game.</summary>
        public bool Visible => View != null && View.activeSelf;

        public LiveShip(long mmsi) => Mmsi = mmsi;

        private static Vector2 Forward(float degrees) =>
            new(Mathf.Sin(degrees * Mathf.Deg2Rad), Mathf.Cos(degrees * Mathf.Deg2Rad));

        internal void Apply(ShipReport report, float now)
        {
            Name = report.Name ?? Name;
            if (report.Kind is { } kind && kind != Kind)
            {
                Kind = kind;
                ModelOutOfDate = true;
            }
            if (report.ToBow is { } bow && report.ToStern is { } stern)
            {
                float length = Mathf.Clamp(bow + stern, 4f, 400f);
                float across = report.ToPort.GetValueOrDefault() + report.ToStarboard.GetValueOrDefault();
                float beam = Mathf.Clamp(across, length * 0.12f, length * 0.4f);
                ModelOutOfDate |= !Mathf.Approximately(length, Length) || !Mathf.Approximately(beam, Beam);
                Length = length;
                Beam = beam;
                antennaToMiddle = new Vector2(
                    (report.ToStarboard.GetValueOrDefault() - report.ToPort.GetValueOrDefault()) * 0.5f, (bow - stern) * 0.5f);
            }
            if (report.Latitude is not { } latitude || report.Longitude is not { } longitude) return;
            reported = GeoPosition.ToWorld(latitude, longitude);
            ReportedAt = now;
            HasPosition = true;
            SpeedKnots = report.SpeedKnots ?? 0f;
            course = report.CourseDeg;
            // At anchor the course is only noise.
            compass = report.HeadingDeg ?? (SpeedKnots > 0.5f ? report.CourseDeg : compass);
        }

        internal void Move(float now, float seconds)
        {
            float wanted = compass ?? (float)(Mmsi % 360);
            HeadingDeg = placed ? Mathf.LerpAngle(HeadingDeg, wanted, 1f - Mathf.Exp(-seconds / CatchUpSeconds)) : wanted;
            Vector2 forward = Forward(HeadingDeg), starboard = new(forward.y, -forward.x);
            Vector2 middle = reported + starboard * antennaToMiddle.x + forward * antennaToMiddle.y;
            float sinceReport = now - ReportedAt;
            Vector2 velocity = course is { } way && SpeedKnots > 0.3f
                ? Forward(way) * (SpeedKnots * HullDynamics.KnotsToMetersPerSecond)
                : Vector2.zero;
            middle += velocity * Mathf.Min(sinceReport, LongestGuessSeconds);
            // Moves with the ship first, so that only what the last report corrects is smoothed and it doesn't trail behind.
            if (sinceReport < LongestGuessSeconds) Position += velocity * seconds;
            Position = placed && Vector2.Distance(Position, middle) < JumpMeters
                ? Vector2.Lerp(Position, middle, 1f - Mathf.Exp(-seconds / CatchUpSeconds))
                : middle;
            placed = true;
        }

        internal bool HasPosition { get; private set; }
    }

    /// <summary>Shows the ships that are really sailing near Torredembarra, from their AIS reports.</summary>
    public sealed class LiveShips : MonoBehaviour
    {
        public const string KeyFileName = "aisstream_key.txt";
        private const float ForgetAfterSeconds = 600f, FarthestMeters = 12000f;
        private const int MostShips = 150, MessagesPerFrame = 50;

        private readonly Dictionary<long, LiveShip> ships = new();
        private readonly List<LiveShip> visible = new();
        private readonly List<long> old = new();
        private Harbour harbour;
        private BathymetryLoader bathymetry;
        private WaterSurface water;
        private Material material;
        private IShipSource source;
        private bool shown = true;

        public static string KeyPath => Path.Combine(Application.persistentDataPath, KeyFileName);

        /// <summary>The ones that can be seen.</summary>
        public IReadOnlyList<LiveShip> Visible => visible;
        /// <summary>Null without a key.</summary>
        public ShipSourceStatus? Status => source?.Status;

        /// <summary>Setting another one forgets the ships of the one before.</summary>
        public IShipSource Source
        {
            get => source;
            set
            {
                source?.Dispose();
                source = value;
                Clear();
            }
        }

        public bool Shown
        {
            get => shown;
            set
            {
                shown = value;
                Source = value ? Connect() : null;
            }
        }

        public void Set(Harbour port, BathymetryLoader chart, WaterSurface sea, Material land)
        {
            harbour = port;
            bathymetry = chart;
            water = sea;
            material = land;
            Source = Connect();
        }

        /// <summary>Each player needs a key of their own, so it is in a file on the console and never in the game.</summary>
        private static IShipSource Connect()
        {
            try
            {
                string key = File.Exists(KeyPath) ? File.ReadAllText(KeyPath).Trim() : "";
                return key == "" ? null : new AisStreamSource(key);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Debug.LogWarning($"Could not read {KeyFileName}: {e.Message}");
                return null;
            }
        }

        private void OnDestroy() => Source = null;

        private void Clear()
        {
            foreach (LiveShip ship in ships.Values) Remove(ship);
            ships.Clear();
            visible.Clear();
        }

        private static void Remove(LiveShip ship)
        {
            if (ship.View != null) Destroy(ship.View);
            if (ship.Mesh != null) Destroy(ship.Mesh);
        }

        private void Update()
        {
            if (source == null) return;
            // Real ships don't wait for the menu.
            float now = Time.realtimeSinceStartup;
            for (int i = 0; i < MessagesPerFrame && source.TryRead(out string json); i++)
            {
                ShipReport report = AisMessages.Parse(json);
                if (report == null) continue;
                if (!ships.TryGetValue(report.Mmsi, out LiveShip ship))
                {
                    if (ships.Count >= MostShips) continue;
                    ships.Add(report.Mmsi, ship = new LiveShip(report.Mmsi) { ReportedAt = now });
                }
                ship.Apply(report, now);
            }

            visible.Clear();
            old.Clear();
            foreach (LiveShip ship in ships.Values)
            {
                if (now - ship.ReportedAt > ForgetAfterSeconds)
                {
                    old.Add(ship.Mmsi);
                    continue;
                }
                if (ship.HasPosition) Show(ship, now);
            }
            foreach (long mmsi in old)
            {
                Remove(ships[mmsi]);
                ships.Remove(mmsi);
            }
        }

        private void Show(LiveShip ship, float now)
        {
            ship.Move(now, Time.unscaledDeltaTime);
            Vector2 at = ship.Position;
            bool show = at.magnitude < FarthestMeters && !harbour.IsInside(at) && bathymetry.SampleDepthMeters(at) > 0.5f;
            if (show && ship.ModelOutOfDate) Build(ship);
            if (ship.View == null) return;
            ship.View.SetActive(show);
            if (!show) return;
            visible.Add(ship);
            // Big ships hardly move with the waves.
            float height = ship.Length < 40f ? water.SampleHeight(new Vector3(at.x, 0f, at.y)) : 0f;
            ship.View.transform.SetPositionAndRotation(new Vector3(at.x, height, at.y), Quaternion.Euler(0f, ship.HeadingDeg, 0f));
        }

        private void Build(LiveShip ship)
        {
            Remove(ship);
            var parts = new PartsMesh();
            ShipModel.Add(parts, ship.Kind, ship.Length, ship.Beam, (int)(ship.Mmsi % int.MaxValue));
            ship.Mesh = parts.Build("Live ship");
            ship.View = new GameObject("Live ship");
            ship.View.transform.SetParent(transform, false);
            ship.View.AddComponent<MeshFilter>().sharedMesh = ship.Mesh;
            ship.View.AddComponent<MeshRenderer>().sharedMaterial = material;
            ship.ModelOutOfDate = false;
        }
    }
}
