using System;
using System.Collections.Generic;
using SailSim.Boat;
using SailSim.Environment;
using SailSim.Input;
using UnityEngine;

namespace SailSim.UI
{
    /// <summary>
    /// Controller menu for the port and the weather. Sails and equipment only take effect when casting
    /// off from port, which puts the boat back at its start. Weather can also be changed while sailing.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public sealed class HarborMenu : MonoBehaviour
    {
        private readonly struct Row
        {
            public readonly Func<string> Text;
            public readonly Action<int> Change;
            public Row(Func<string> text, Action<int> change) { Text = text; Change = change; }
        }

        [SerializeField] private XboxSailInput sailInput;
        [SerializeField] private BoatInputController boatInput;
        [SerializeField] private RiggingController rigging;
        [SerializeField] private WeatherProvider weatherProvider;
        [SerializeField] private Rigidbody boat;
        [SerializeField] private HarborLoadoutConfig loadout = new HarborLoadoutConfig();

        private readonly List<Row> rows = new List<Row>();
        private Vector3 startPosition;
        private Quaternion startRotation;
        private int selected;
        private GUIStyle style;

        public bool IsOpen { get; private set; }
        public bool HasSailed { get; private set; }
        public HarborLoadoutConfig Loadout => loadout;

        private void Awake()
        {
            startPosition = boat.position;
            startRotation = boat.rotation;

            rows.Add(new Row(() => "Cast off from port", _ => CastOff()));
            foreach (SailSelection sail in Enum.GetValues(typeof(SailSelection)))
            {
                rows.Add(new Row(
                    () => $"{Label(sail)}: {OnBoard(loadout.HasSail(sail))}",
                    _ => loadout.SetSail(sail, !loadout.HasSail(sail))));
            }
            rows.Add(new Row(() => $"Engine: {OnBoard(loadout.HasInboardEngine)}",
                _ => loadout.HasInboardEngine = !loadout.HasInboardEngine));
            rows.Add(new Row(() => $"Anchor: {OnBoard(loadout.HasAnchor)}",
                _ => loadout.HasAnchor = !loadout.HasAnchor));
            rows.Add(new Row(() => $"Reefs at start: {loadout.InitialReefLevel}",
                step => loadout.InitialReefLevel = (loadout.InitialReefLevel + step + 4) % 4));
            rows.Add(new Row(() => $"Weather: {weatherProvider.Status}", _ =>
            {
                if (weatherProvider.IsManual) weatherProvider.UseLiveWeather();
                else weatherProvider.SetManualWeather(Weather);
            }));
            rows.Add(new Row(() => $"Wind: {Weather.windSpeedKnots:0} kn", step => ChangeWeather(
                (ref MarineWeatherSnapshot w) =>
                {
                    w.windSpeedKnots = Mathf.Clamp(Mathf.Round(w.windSpeedKnots) + step * 2f, 0f, 60f);
                    w.gustSpeedKnots = Mathf.Max(w.gustSpeedKnots, w.windSpeedKnots);
                })));
            rows.Add(new Row(() => $"Wind from: {Weather.windDirectionDeg:000}°", step => ChangeWeather(
                (ref MarineWeatherSnapshot w) =>
                    w.waveDirectionDeg = w.windDirectionDeg = Mathf.Repeat(w.windDirectionDeg + step * 15f, 360f))));
            rows.Add(new Row(() => $"Waves: {Weather.waveHeightMeters:0.0} m", step => ChangeWeather(
                (ref MarineWeatherSnapshot w) => w.waveHeightMeters = Mathf.Clamp(w.waveHeightMeters + step * 0.2f, 0f, 8f))));
        }

        private MarineWeatherSnapshot Weather => weatherProvider.ActiveSnapshot;

        private void Start() => Open();

        private void OnDestroy() => Time.timeScale = 1f;

        private void Update()
        {
            if (sailInput.MenuPressed)
            {
                if (!IsOpen) Open();
                else if (HasSailed) Close();
                return;
            }
            if (!IsOpen) return;

            selected = (selected - sailInput.HalyardStep + rows.Count) % rows.Count;
            if (sailInput.EnginePressed) rows[selected].Change(1);
            // Left and right only change values, so they can't cast off by accident.
            else if (selected != 0 && sailInput.ReefStep != 0) rows[selected].Change(-sailInput.ReefStep);
        }

        public void Open()
        {
            IsOpen = true;
            selected = 0;
            boatInput.enabled = false;
            Time.timeScale = 0f;
        }

        public void Close()
        {
            IsOpen = false;
            boatInput.enabled = true;
            Time.timeScale = 1f;
        }

        public void CastOff()
        {
            rigging.ApplyHarborLoadout(loadout.Clone());
            boat.position = startPosition;
            boat.rotation = startRotation;
            boat.linearVelocity = Vector3.zero;
            boat.angularVelocity = Vector3.zero;
            HasSailed = true;
            Close();
        }

        private delegate void WeatherChange(ref MarineWeatherSnapshot weather);

        private void ChangeWeather(WeatherChange change)
        {
            MarineWeatherSnapshot weather = Weather;
            change(ref weather);
            weatherProvider.SetManualWeather(weather);
        }

        private static string OnBoard(bool value) => value ? "on board" : "ashore";

        private static string Label(SailSelection sail) => sail switch
        {
            SailSelection.GennakerSpinnaker => "Gennaker / spinnaker",
            SailSelection.StormJib => "Storm jib",
            _ => sail.ToString()
        };

        private void OnGUI()
        {
            if (!IsOpen) return;
            style ??= new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, richText = true };
            style.fontSize = Mathf.Max(14, Screen.height / 36);

            var text = new System.Text.StringBuilder("<b>PORT AND WEATHER</b>\n\n");
            for (int i = 0; i < rows.Count; i++)
                text.Append(i == selected ? "<b>> " : "   ").Append(rows[i].Text()).Append(i == selected ? "</b>\n" : "\n");
            text.Append("\nD-pad: choose and change   A: select");
            if (HasSailed) text.Append("   Y: back to sailing");

            text.Append("\n\nDepths: ICGC (CC BY 4.0). Weather: Open-Meteo (CC BY 4.0). Not for navigation.");
            text.Append($"\nVersion {Application.version}");

            var content = new GUIContent(text.ToString());
            Vector2 size = style.CalcSize(content);
            GUI.Box(new Rect((Screen.width - size.x) / 2f, (Screen.height - size.y) / 2f, size.x, size.y), content, style);
        }
    }
}
