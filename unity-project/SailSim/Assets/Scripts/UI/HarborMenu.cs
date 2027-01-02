using System;
using System.Collections.Generic;
using SailSim.Boat;
using SailSim.Career;
using SailSim.Core;
using SailSim.Environment;
using SailSim.Input;
using SailSim.World;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SailSim.UI
{
    /// <summary>
    /// Controller menu for the port and the weather. Sails and equipment only take effect when going
    /// aboard, which puts the boat back at its start. Weather can also be changed while sailing.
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
        private Mooring mooring;
        private LiveShips liveShips;
        private LogbookKeeper logbook;
        private PortDownloader portServer;
        private PortInfo chosenPort;
        // What was chosen for the trip, kept while the scene of another port is loaded.
        private static HarborLoadoutConfig carriedLoadout;
        private bool showLogbook;
        private Vector3 startPosition;
        private Quaternion startRotation;
        private int selected;
        private GUIStyle style;

        public bool IsOpen { get; private set; }
        public bool HasSailed { get; private set; }
        public HarborLoadoutConfig Loadout => loadout;
        /// <summary>Start tied up in port with the sails down, instead of already sailing in open water.</summary>
        public bool StartAtBerth { get; set; } = true;

        private void Awake()
        {
            mooring = boat.GetComponent<Mooring>();
            logbook = boat.gameObject.AddComponent<LogbookKeeper>();
            portServer = gameObject.AddComponent<PortDownloader>();
            chosenPort = PortLibrary.Current;
            if (carriedLoadout != null) loadout = carriedLoadout;
            carriedLoadout = null;
            if (chosenPort.startXZ != null)
                boat.position = boat.transform.position = new Vector3(chosenPort.startXZ[0], boat.position.y, chosenPort.startXZ[1]);
            startPosition = boat.position;
            startRotation = boat.rotation;

            rows.Add(new Row(GoText, _ => Go()));
            rows.Add(new Row(() => $"{Localization.Pick("Start", "Salida")}: " + (StartAtBerth
                    ? Localization.Pick("berth in ", "amarre en ") + PortLibrary.Current.name
                    : Localization.Pick("open water, sails up", "mar abierto, a vela")),
                _ => StartAtBerth = !StartAtBerth));
            foreach (SailSelection sail in Enum.GetValues(typeof(SailSelection)))
            {
                rows.Add(new Row(
                    () => $"{Localization.SailName(sail)}: {OnBoard(loadout.HasSail(sail))}",
                    _ => loadout.SetSail(sail, !loadout.HasSail(sail))));
            }
            rows.Add(new Row(() => $"{Localization.Pick("Engine", "Motor")}: {OnBoard(loadout.HasInboardEngine)}",
                _ => loadout.HasInboardEngine = !loadout.HasInboardEngine));
            rows.Add(new Row(() => $"{Localization.Pick("Anchor", "Ancla")}: {OnBoard(loadout.HasAnchor)}",
                _ => loadout.HasAnchor = !loadout.HasAnchor));
            rows.Add(new Row(() => $"{Localization.Pick("Reefs at start", "Rizos al zarpar")}: {loadout.InitialReefLevel}",
                step => loadout.InitialReefLevel = (loadout.InitialReefLevel + step + 4) % 4));
            rows.Add(new Row(() => $"{Localization.Pick("Weather", "Meteo")}: {WeatherSource()}", _ =>
            {
                if (weatherProvider.IsManual) weatherProvider.UseLiveWeather();
                else weatherProvider.SetManualWeather(Weather);
            }));
            rows.Add(new Row(() => $"{Localization.Pick("Wind", "Viento")}: {Weather.windSpeedKnots:0} kn", step => ChangeWeather(
                (ref MarineWeatherSnapshot w) =>
                {
                    // Keep the gusts as far above the wind as they were.
                    float extra = Mathf.Max(0f, w.gustSpeedKnots - w.windSpeedKnots);
                    w.windSpeedKnots = Mathf.Clamp(Mathf.Round(w.windSpeedKnots) + step * 2f, 0f, 60f);
                    w.gustSpeedKnots = w.windSpeedKnots + extra;
                })));
            rows.Add(new Row(() => $"{Localization.Pick("Gusts", "Rachas")}: {Weather.gustSpeedKnots:0} kn", step => ChangeWeather(
                (ref MarineWeatherSnapshot w) =>
                    w.gustSpeedKnots = Mathf.Clamp(Mathf.Round(w.gustSpeedKnots) + step * 2f, w.windSpeedKnots, 80f))));
            rows.Add(new Row(() => $"{Localization.Pick("Wind from", "Viento de")}: {Weather.windDirectionDeg:000}°", step => ChangeWeather(
                (ref MarineWeatherSnapshot w) =>
                    w.waveDirectionDeg = w.windDirectionDeg = Mathf.Repeat(w.windDirectionDeg + step * 15f, 360f))));
            rows.Add(new Row(() => Localization.Format(
                $"Waves: {Weather.waveHeightMeters:0.0} m", $"Olas: {Weather.waveHeightMeters:0.0} m"), step => ChangeWeather(
                (ref MarineWeatherSnapshot w) =>
                {
                    w.waveHeightMeters = Mathf.Clamp(w.waveHeightMeters + step * 0.2f, 0f, 8f);
                    // Waves too short for their height would break and stay low.
                    w.wavePeriodSeconds = Mathf.Max(w.wavePeriodSeconds, WaterSurface.NaturalPeriod(w.waveHeightMeters));
                })));
            rows.Add(new Row(() => $"{Localization.Pick("Clouds", "Nubes")}: {Mathf.RoundToInt(Weather.cloudCoverNormalized * 100f)} %", step => ChangeWeather(
                (ref MarineWeatherSnapshot w) =>
                    w.cloudCoverNormalized = Mathf.Clamp01(Mathf.Round(w.cloudCoverNormalized * 10f) / 10f + step * 0.1f))));
            rows.Add(new Row(() => $"{Localization.Pick("Time", "Hora")}: {Clock(Weather.localHourOfDay)}", step => ChangeWeather(
                (ref MarineWeatherSnapshot w) =>
                    w.localHourOfDay = Mathf.Repeat(Mathf.Round(w.localHourOfDay * 2f) / 2f + step * 0.5f, 24f))));
            rows.Add(new Row(() => $"{Localization.Pick("Time passes", "El tiempo pasa")}: {TimeSpeedName(weatherProvider.TimeSpeed)}", step =>
            {
                int count = WeatherProvider.TimeSpeeds.Length;
                int current = Mathf.Max(0, Array.IndexOf(WeatherProvider.TimeSpeeds, weatherProvider.TimeSpeed));
                weatherProvider.TimeSpeed = WeatherProvider.TimeSpeeds[(current + step + count) % count];
            }));
            rows.Add(new Row(() => $"{Localization.Pick("Real ships", "Barcos reales")}: {ShipsText()}", _ =>
            {
                // Without a key it looks for the file again.
                if (Ships != null) Ships.Shown = !Ships.Shown || Ships.Status == null;
            }));
            if (PcSettings.IsPc) AddPcRows();
            rows.Add(new Row(() => $"{Localization.Pick("Logbook", "Bitácora")}: {LogbookText.Miles(logbook.Book.total.Miles)}",
                _ => showLogbook = !showLogbook));
            rows.Add(new Row(() => $"{Localization.Pick("Port", "Puerto")}: {chosenPort.name}{PortNote()}", ChoosePort));
            // Named in both languages, so that it can be found from the wrong one.
            rows.Add(new Row(() => $"Language / Idioma: {Localization.Pick("English", "Español")}",
                _ => Localization.Current = Localization.Current == Language.English ? Language.Spanish : Language.English));
        }

        private void AddPcRows()
        {
            rows.Add(new Row(() => $"{Localization.Pick("Graphics", "Gráficos")}: {PcSettings.QualityName}", PcSettings.ChangeQuality));
            rows.Add(new Row(() => $"{Localization.Pick("Screen", "Pantalla")}: " + (Screen.fullScreen
                    ? Localization.Pick("full", "completa") : Localization.Pick("window", "ventana")),
                _ => PcSettings.ToggleFullScreen()));
            rows.Add(new Row(() => Localization.Pick("Quit the game", "Salir del juego"), _ => Application.Quit()));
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
            // Left and right only change values, so they can't leave the menu by accident.
            else if (selected != 0 && sailInput.ReefStep != 0) rows[selected].Change(-sailInput.ReefStep);
        }

        public void Open()
        {
            IsOpen = true;
            selected = 0;
            showLogbook = false;
            logbook.Save();
            boatInput.enabled = false;
            Time.timeScale = 0f;
        }

        public void Close()
        {
            IsOpen = false;
            boatInput.enabled = true;
            Time.timeScale = 1f;
        }

        public void GoAboard()
        {
            bool atBerth = StartAtBerth && mooring.HasBerth;
            rigging.ApplyHarborLoadout(atBerth ? loadout.WithSailsDown() : loadout.Clone());
            mooring.Reset();
            boat.GetComponent<Anchor>().Stow();
            boat.GetComponent<PhysicsEngine>().CentreHelm();
            boat.linearVelocity = Vector3.zero;
            boat.angularVelocity = Vector3.zero;
            if (atBerth) mooring.PlaceInBerth();
            else
            {
                boat.position = startPosition;
                boat.rotation = startRotation;
            }
            logbook.GoAboard();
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

        private static string OnBoard(bool value) =>
            value ? Localization.Pick("on board", "a bordo") : Localization.Pick("ashore", "en tierra");

        private string WeatherSource() => weatherProvider.Status switch
        {
            WeatherStatus.Downloading => Localization.Pick("downloading", "descargando"),
            WeatherStatus.Live => Localization.Pick("live", "en directo"),
            WeatherStatus.OfflineSaved => Localization.Pick("offline, saved ", "sin conexión, guardada ") + SavedAt(),
            WeatherStatus.OfflineSample => Localization.Pick("offline, sample", "sin conexión, de ejemplo"),
            WeatherStatus.OfflineUnchanged => Localization.Pick("offline, unchanged", "sin conexión, sin cambios"),
            _ => "manual"
        };

        /// <summary>The ports on the console and then the ones that the server adds.</summary>
        private List<PortInfo> Ports()
        {
            List<PortInfo> ports = PortLibrary.Installed();
            foreach (PortInfo offered in portServer.Offered)
                if (!ports.Exists(port => port.id == offered.id)) ports.Add(offered);
            return ports;
        }

        private void ChoosePort(int step)
        {
            if (portServer.Progress != null) return;
            List<PortInfo> ports = Ports();
            int at = Mathf.Max(0, ports.FindIndex(port => port.id == chosenPort.id));
            chosenPort = ports[(at + step + ports.Count) % ports.Count];
        }

        /// <summary>The one on the server if the console lacks it or has an older version.</summary>
        private PortInfo ToDownload()
        {
            foreach (PortInfo offered in portServer.Offered)
                if (offered.id == chosenPort.id)
                    return PortLibrary.Installed().Exists(port => port.id == offered.id && port.version == offered.version) ? null : offered;
            return null;
        }

        private string PortNote()
        {
            if (portServer.Progress is { } progress) return Localization.Pick("  downloading ", "  descargando ") + $"{progress * 100f:0} %";
            if (portServer.LastFailed) return Localization.Pick("  download failed", "  no se pudo descargar");
            if (ToDownload() is { } port) return Localization.Format($"  to download, {port.Bytes / 1e6:0.0} MB", $"  por descargar, {port.Bytes / 1e6:0.0} MB");
            return portServer.Status switch
            {
                PortServerStatus.Connecting => Localization.Pick("  looking for more...", "  buscando más..."),
                PortServerStatus.Unreachable => Localization.Pick("  server not found", "  servidor no encontrado"),
                _ => ""
            };
        }

        private bool Travelling => chosenPort.id != PortLibrary.Current.id || ToDownload() != null;

        private string GoText() => Travelling
            ? Localization.Pick("Go to ", "Ir a ") + chosenPort.name
            : Localization.Pick("Go aboard", "Embarcar");

        private void Go()
        {
            if (portServer.Progress != null) return;
            if (!Travelling) GoAboard();
            else if (ToDownload() is { } port) portServer.Download(port, () => Travel(port));
            else Travel(chosenPort);
        }

        private void Travel(PortInfo port)
        {
            PortLibrary.Current = port;
            carriedLoadout = loadout;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        private LiveShips Ships => liveShips != null ? liveShips : liveShips = FindAnyObjectByType<LiveShips>();

        private string ShipsText()
        {
            if (Ships == null || !Ships.Shown) return Localization.Pick("hidden", "ocultos");
            return Ships.Status switch
            {
                null => Localization.Pick("no key (see README)", "sin clave (ver README)"),
                ShipSourceStatus.Connected => Localization.Pick($"live, {Ships.Visible.Count} in sight", $"en directo, {Ships.Visible.Count} a la vista"),
                ShipSourceStatus.Connecting => Localization.Pick("connecting...", "conectando..."),
                ShipSourceStatus.Refused => Localization.Pick("key refused", "clave rechazada"),
                _ => Localization.Pick("no connection", "sin conexión")
            };
        }

        private static string TimeSpeedName(float speed) => speed switch
        {
            0f => Localization.Pick("stopped", "parado"),
            1f => Localization.Pick("real time", "tiempo real"),
            _ => Localization.Pick($"1 h every {60f / speed:0} min", $"1 h cada {60f / speed:0} min")
        };

        public static string Clock(float hour)
        {
            int minutes = Mathf.RoundToInt(hour * 60f) % 1440;
            return $"{minutes / 60:00}:{minutes % 60:00}";
        }

        private string SavedAt() => DateTime.TryParse(
            weatherProvider.SavedAtUtc, System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal,
            out DateTime saved)
            ? saved.ToLocalTime().ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture)
            : "?";

        private void OnGUI()
        {
            if (!IsOpen) return;
            style ??= new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, richText = true };
            style.fontSize = Mathf.Max(14, Screen.height / 42);

            var menu = new GUIContent(BuildMenuText());
            var controls = new GUIContent(BuildSidePanelText());
            Vector2 menuSize = style.CalcSize(menu);
            Vector2 controlsSize = style.CalcSize(controls);
            float tooLarge = Mathf.Max(menuSize.y / (Screen.height * 0.97f), (menuSize.x + controlsSize.x) / (Screen.width * 0.95f));
            if (tooLarge > 1f)
            {
                style.fontSize = Mathf.FloorToInt(style.fontSize / tooLarge);
                menuSize = style.CalcSize(menu);
                controlsSize = style.CalcSize(controls);
            }
            float gap = style.fontSize;
            float height = Mathf.Max(menuSize.y, controlsSize.y);
            float left = (Screen.width - menuSize.x - gap - controlsSize.x) / 2f;
            float top = (Screen.height - height) / 2f;
            GUI.Box(new Rect(left, top, menuSize.x, height), menu, style);
            GUI.Box(new Rect(left + menuSize.x + gap, top, controlsSize.x, height), controls, style);
        }

        public string BuildMenuText()
        {
            var text = new System.Text.StringBuilder(Localization.Pick(
                "<b>PORT AND WEATHER</b>\n\n", "<b>PUERTO Y METEO</b>\n\n"));
            for (int i = 0; i < rows.Count; i++)
                text.Append(i == selected ? "<b>> " : "   ").Append(rows[i].Text()).Append(i == selected ? "</b>\n" : "\n");
            bool keyboard = PcSettings.UsesKeyboard;
            text.Append(keyboard
                ? Localization.Pick("\nArrows: choose and change   Enter: select", "\nFlechas: elegir y cambiar   Intro: aceptar")
                : Localization.Pick("\nD-pad: choose and change   A: select", "\nCruceta: elegir y cambiar   A: aceptar"));
            if (HasSailed) text.Append(keyboard ? "\nEsc" : "\nY").Append(Localization.Pick(": back to sailing", ": seguir navegando"));
            text.Append(Localization.Pick(
                "\n\nDepths: ICGC (CC BY 4.0)\nHarbour, town and lights: © OpenStreetMap contributors (ODbL)\nHills: produced using Copernicus WorldDEM-30 © DLR e.V. 2010-2014\n   and © Airbus Defence and Space GmbH 2014-2018, provided under\n   COPERNICUS by the European Union and ESA; all rights reserved\nWeather: Open-Meteo (CC BY 4.0)  Ships: aisstream.io\nNot for navigation.  Version ",
                "\n\nProfundidades: ICGC (CC BY 4.0)\nPuerto, pueblo y luces: © colaboradores de OpenStreetMap (ODbL)\nRelieve: producido con Copernicus WorldDEM-30 © DLR e.V. 2010-2014\n   y © Airbus Defence and Space GmbH 2014-2018, facilitado por\n   COPERNICUS (Unión Europea y ESA); todos los derechos reservados\nMeteo: Open-Meteo (CC BY 4.0)  Barcos: aisstream.io\nNo apto para la navegación real.  Versión "));
            return text.Append(Application.version).ToString();
        }

        /// <summary>The logbook if it has been opened, and the controls otherwise.</summary>
        public string BuildSidePanelText() => showLogbook ? LogbookText.Build(logbook.Book)
            : PcSettings.UsesKeyboard ? PcSettings.BuildKeyboardText() : BuildControlsText();

        public static string BuildControlsText() => Localization.Pick(
            "<b>CONTROLS</b>\n\n" +
            "Left stick: turn the wheel (press: amidships)\n" +
            "Right stick: camera (press: autopilot, to keep the\n" +
            "   heading, the angle to the wind, or off)\n" +
            "LT / RT: trim in / ease the sheet\n" +
            "   keep LT held: push the sail to windward\n" +
            "   or less / more throttle\n" +
            "View: make the sail fast where it is / let it go\n" +
            "LB / RB: choose a sheet or the throttle\n" +
            "D-pad up / down: hoist / lower, or unroll / furl\n" +
            "D-pad left / right: take in / shake out a reef\n" +
            "A: start / stop the engine\n" +
            "B: drop / weigh anchor\n" +
            "Menu: make fast to the pontoon / cast off\n" +
            "X: camera zoom\n" +
            "Y: port and weather menu",
            "<b>CONTROLES</b>\n\n" +
            "Stick izquierdo: girar la rueda (pulsar: a la vía)\n" +
            "Stick derecho: cámara (pulsar: piloto automático,\n" +
            "   a rumbo, a viento o apagado)\n" +
            "LT / RT: cazar / lascar la escota\n" +
            "   mantener LT: acuartelar a barlovento\n" +
            "   o menos / más gas\n" +
            "Vista: hacer firme la vela donde está / soltarla\n" +
            "LB / RB: elegir escota o gas\n" +
            "Cruceta arriba / abajo: izar / arriar la driza,\n" +
            "   o desenrollar / enrollar la génova\n" +
            "Cruceta izq. / der.: tomar / largar un rizo\n" +
            "A: arrancar / parar el motor\n" +
            "B: fondear / levar el ancla\n" +
            "Menú: amarrar al pantalán / soltar amarras\n" +
            "X: zoom de la cámara\n" +
            "Y: menú de puerto y meteo");
    }
}
