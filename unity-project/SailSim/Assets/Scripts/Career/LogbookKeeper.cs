using System;
using System.IO;
using SailSim.Boat;
using SailSim.Core;
using SailSim.Environment;
using UnityEngine;

namespace SailSim.Career
{
    /// <summary>Writes up the logbook while sailing and keeps it on the console.</summary>
    public sealed class LogbookKeeper : MonoBehaviour
    {
        private const float SaveEverySeconds = 30f;

        /// <summary>Tests use another one.</summary>
        public static string FilePath { get; set; }

        private PhysicsEngine boat;
        private RiggingController rigging;
        private Mooring mooring;
        private WeatherProvider weather;
        private DayNight dayNight;
        private string savePath;
        private float sinceSaved;
        private bool wasMoored;

        /// <summary>Gives the miles in all.</summary>
        public event Action<int> MilestoneReached;
        public Logbook Book { get; private set; }

        private void Awake()
        {
            boat = GetComponent<PhysicsEngine>();
            rigging = GetComponent<RiggingController>();
            mooring = GetComponent<Mooring>();
            weather = FindAnyObjectByType<WeatherProvider>();
            dayNight = FindAnyObjectByType<DayNight>();
            savePath = FilePath ?? Path.Combine(Application.persistentDataPath, "logbook.json");
            try
            {
                Book = SaveFile.Read(savePath, Logbook.FromJson);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Debug.LogWarning($"Could not read the logbook: {e.Message}");
            }
            Book ??= new Logbook();
            // The game was closed at sea.
            Book.End(false);
        }

        /// <summary>The boat has been put at its start.</summary>
        public void GoAboard()
        {
            Book.End(false);
            wasMoored = mooring.IsMoored;
            if (!wasMoored) Book.Begin(DateTime.Now);
            Save();
        }

        private void FixedUpdate()
        {
            if (mooring.IsMoored != wasMoored)
            {
                wasMoored = mooring.IsMoored;
                if (wasMoored) Book.End(true);
                else Book.Begin(DateTime.Now);
                Save();
            }
            if (Book.current == null) return;
            bool sailing = rigging.MainsailHoist > 0.1f || rigging.HeadsailHoist > 0.1f;
            bool motoring = !sailing || (rigging.EngineEngaged && Mathf.Abs(rigging.EngineThrottle) > 0.05f);
            bool anchored = rigging.AnchorDeployed;
            int milestone = Book.Sail(
                Time.fixedDeltaTime, anchored ? 0f : boat.BoatSpeedOverGroundKnots, motoring,
                boat.Autopilot.Mode != AutopilotMode.Off, dayNight.IsNight, weather.WindSpeedKnots);
            if (milestone > 0) MilestoneReached?.Invoke(milestone);
            sinceSaved += Time.fixedUnscaledDeltaTime;
            if (sinceSaved > SaveEverySeconds) Save();
        }

        private void OnApplicationPause(bool paused)
        {
            // The console may close a game in the background without telling it.
            if (paused) Save();
        }

        private void OnDestroy() => Save();

        public void Save()
        {
            sinceSaved = 0f;
            if (Book == null) return;
            try
            {
                SaveFile.Write(savePath, Book.ToJson());
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Debug.LogWarning($"Could not save the logbook: {e.Message}");
            }
        }
    }
}
