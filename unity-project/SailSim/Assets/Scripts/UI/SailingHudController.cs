using System.Collections.Generic;
using SailSim.Boat;
using SailSim.Career;
using SailSim.Core;
using SailSim.Environment;
using SailSim.Input;
using SailSim.World;
using UnityEngine;
using UnityEngine.UIElements;

namespace SailSim.UI
{
    /// <summary>The instruments shown while sailing, laid out as in the concept image.</summary>
    [RequireComponent(typeof(UIDocument))]
    // After the camera and the crew, to put what they say over their heads.
    [DefaultExecutionOrder(50)]
    public sealed class SailingHudController : MonoBehaviour
    {
        // Televisions can crop the edges, so keep a 5% margin.
        private const float MarginX = 96f;
        private const float MarginY = 54f;
        private const float ShallowMarginMeters = 1f;
        // Slower than this is a gentle touch of the fenders.
        private const float HardBumpSpeed = 0.5f;
        private const float BumpShownSeconds = 2.5f;

        [SerializeField] private PhysicsEngine physicsEngine;
        [SerializeField] private RiggingController rigging;
        [SerializeField] private Grounding grounding;
        [SerializeField] private Anchor anchor;
        [SerializeField] private XboxSailInput sailInput;
        [SerializeField] private WeatherProvider weatherProvider;
        [SerializeField] private BathymetryLoader bathymetry;
        [SerializeField] private Seamarks seamarks;
        [SerializeField] private Harbour harbour;
        [SerializeField] private Mooring mooring;
        [SerializeField] private HullContact hullContact;

        private VisualElement root;
        private WindDial windDial;
        private HeadingTape headingTape;
        private Inclinometer inclinometer;
        private ChartView chart;
        private Texture2D chartTexture;
        private Vector2 chartPosition;
        private Label apparentWind, trueWind, depthTitle, depth, speedTitle, speed, warnings;
        private Label mainsail, headsail, engine, triggers;
        private BarRow mainHoist, mainSheet, headHoist, headSheet, throttle;
        private TelltaleRow mainTelltales, headTelltales;
        private Label windTitle, gusts, clock;
        private RudderGauge rudder;
        private Crew crew;
        private CrewTalk talk;
        private Label bubble;
        // Names are only shown close by, and for a few ships.
        private const float NameWithinMeters = 1500f, ShipCloseMeters = 250f;
        private readonly Label[] shipNames = new Label[4];
        private LiveShips liveShips;
        private LogbookKeeper logbook;
        private Label trip;

        private void Start()
        {
            root = GetComponent<UIDocument>().rootVisualElement;
            root.pickingMode = PickingMode.Ignore;
            BathymetryGridData grid = bathymetry.Dataset?.grid;
            if (grid?.depthsMeters != null) chartTexture = ChartView.DrawChart(grid);

            for (int i = 0; i < shipNames.Length; i++)
            {
                shipNames[i] = Gauge.CreateLabel(18f, Gauge.Text);
                shipNames[i].style.textShadow = new TextShadow { offset = new Vector2(0f, 1f), blurRadius = 3f, color = Color.black };
                shipNames[i].style.translate = new Translate(Length.Percent(-50f), Length.Percent(-100f));
                Place(shipNames[i]);
            }
            liveShips = FindAnyObjectByType<LiveShips>();
            crew = physicsEngine.GetComponentInChildren<Crew>();
            talk = new CrewTalk(physicsEngine, rigging, anchor, mooring, grounding);
            logbook = physicsEngine.GetComponent<LogbookKeeper>();
            logbook.MilestoneReached += talk.Celebrate;
            bubble = Gauge.CreateLabel(24f, Gauge.Text);
            bubble.style.backgroundColor = Gauge.Panel;
            bubble.style.paddingLeft = bubble.style.paddingRight = 14f;
            bubble.style.paddingTop = bubble.style.paddingBottom = 7f;
            bubble.style.borderTopLeftRadius = bubble.style.borderTopRightRadius =
                bubble.style.borderBottomLeftRadius = bubble.style.borderBottomRightRadius = 12f;
            bubble.style.translate = new Translate(Length.Percent(-50f), Length.Percent(-100f));
            Place(bubble);

            Place(windDial = new WindDial(), left: MarginX, top: MarginY);
            VisualElement winds = Box(300f);
            Place(winds, left: MarginX, top: MarginY + 262f);
            winds.Add(windTitle = Gauge.CreateLabel(17f, Gauge.Muted));
            winds.Add(apparentWind = Gauge.CreateLabel(21f, Gauge.Orange));
            winds.Add(trueWind = Gauge.CreateLabel(21f, Gauge.Blue));
            winds.Add(gusts = Gauge.CreateLabel(19f, Gauge.Muted));
            winds.Add(clock = Gauge.CreateLabel(19f, Gauge.Muted));
            winds.Add(trip = Gauge.CreateLabel(19f, Gauge.Muted));

            Place(headingTape = new HeadingTape(), left: 960f - 310f, top: MarginY);
            warnings = Gauge.CreateLabel(32f, Gauge.Red);
            warnings.style.width = 900f;
            warnings.style.unityTextAlign = TextAnchor.MiddleCenter;
            warnings.style.textShadow = new TextShadow { offset = new Vector2(0f, 2f), blurRadius = 4f, color = Color.black };
            Place(warnings, left: 960f - 450f, top: MarginY + 112f);

            Place(BuildSailPanel(), right: MarginX, top: MarginY);
            Place(BuildNumber(out speedTitle, out speed), left: MarginX, bottom: MarginY);
            Place(BuildNumber(out depthTitle, out depth), left: MarginX, bottom: MarginY + 110f);
            Place(inclinometer = new Inclinometer(), left: 960f + 4f, bottom: MarginY);
            // Side by side, so that they don't cover the helm.
            Place(rudder = new RudderGauge(), left: 960f - 464f, bottom: MarginY);
            Place(chart = new ChartView(chartTexture, grid, seamarks.Marks, harbour.Data), right: MarginX, bottom: MarginY);
        }

        private void OnDestroy()
        {
            if (chartTexture != null) Destroy(chartTexture);
        }

        private void LateUpdate()
        {
            // The menu pauses the game and needs the space.
            bool visible = Time.timeScale > 0f;
            root.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (!visible)
            {
                talk.Pause();
                return;
            }
            talk.Update(CloseToAShip());
            Refresh();
        }

        private IReadOnlyList<LiveShip> Ships => liveShips != null ? liveShips.Visible : System.Array.Empty<LiveShip>();

        private float MetersTo(LiveShip ship)
        {
            Vector3 position = physicsEngine.transform.position;
            return Vector2.Distance(ship.Position, new Vector2(position.x, position.z));
        }

        private bool CloseToAShip()
        {
            foreach (LiveShip ship in Ships)
                if (MetersTo(ship) < ShipCloseMeters + ship.Length * 0.5f) return true;
            return false;
        }

        private void RefreshShipNames()
        {
            Camera view = Camera.main;
            int used = 0;
            if (view != null && root.panel != null)
                foreach (LiveShip ship in Ships)
                {
                    float meters = MetersTo(ship);
                    if (used == shipNames.Length) break;
                    var top = new Vector3(ship.Position.x, ship.Length * 0.2f + 4f, ship.Position.y);
                    if (meters > NameWithinMeters || view.WorldToViewportPoint(top).z <= 0f) continue;
                    Label label = shipNames[used++];
                    label.style.display = DisplayStyle.Flex;
                    string shipName = ship.Name ?? Localization.Pick("Unknown ship", "Barco sin nombre");
                    label.text = Localization.Format(
                        $"{shipName}  ·  {meters:0} m  ·  {ship.SpeedKnots:0.0} kn", $"{shipName}  ·  {meters:0} m  ·  {ship.SpeedKnots:0.0} kn");
                    Vector2 at = RuntimePanelUtils.CameraTransformWorldToPanel(root.panel, top, view);
                    label.style.left = at.x;
                    label.style.top = at.y;
                }
            for (; used < shipNames.Length; used++)
            {
                shipNames[used].style.display = DisplayStyle.None;
                shipNames[used].text = "";
            }
        }

        private void RefreshBubble()
        {
            string line = talk.Speaking(out bool skipper);
            bubble.style.display = line == "" ? DisplayStyle.None : DisplayStyle.Flex;
            bubble.text = line == "" ? "" : (skipper
                ? "<color=#FF9E33>" + Localization.Pick("Skipper", "Capitán")
                : "<color=#F2C230>" + Localization.Pick("Crew", "Tripulante")) + ":</color> " + line;
            Camera view = Camera.main;
            if (line == "" || view == null || root.panel == null) return;
            Vector3 head = (skipper ? crew.HelmHead : crew.DeckhandHead) + Vector3.up * 0.4f;
            Vector2 at = RuntimePanelUtils.CameraTransformWorldToPanel(root.panel, head, view);
            // Between the warnings and the instruments at the bottom.
            bubble.style.left = Mathf.Clamp(at.x, 620f, 1300f);
            bubble.style.top = Mathf.Clamp(at.y, 330f, 740f);
        }

        /// <summary>All the text on screen, for tests.</summary>
        public string ReadText()
        {
            Refresh();
            var text = new System.Text.StringBuilder();
            root.Query<Label>().ForEach(label => text.AppendLine(label.text));
            return text.ToString();
        }

        private void Refresh()
        {
            float heading = physicsEngine.HeadingDeg;
            MarineWeatherSnapshot weather = weatherProvider.ActiveSnapshot;
            float trueAngle = Mathf.DeltaAngle(heading, weatherProvider.WindDirectionDeg);

            windDial.Set(heading, physicsEngine.ApparentWindAngleDeg, trueAngle);
            windTitle.text = Localization.Pick("WIND VANE AND ANEMOMETER", "VELETA Y ANEMÓMETRO");
            apparentWind.text = Localization.Pick("Apparent", "Aparente") +
                Wind(physicsEngine.ApparentWindSpeedKnots, physicsEngine.ApparentWindAngleDeg);
            trueWind.text = Localization.Pick("True", "Real") + Wind(weatherProvider.WindSpeedKnots, trueAngle);
            gusts.text = Localization.Format(
                $"Gusts to {weather.gustSpeedKnots:0} kn", $"Rachas de {weather.gustSpeedKnots:0} kn");
            clock.text = Localization.Pick("Time", "Hora") + "  " + HarborMenu.Clock(weather.localHourOfDay);
            trip.text = Localization.Pick("Trip", "Salida") + "  " + LogbookText.Miles(logbook.Book.current?.Miles ?? 0.0);
            headingTape.Set(heading);
            inclinometer.Set(physicsEngine.HeelAngleDeg, physicsEngine.LeewayAngleDeg);
            bool steering = physicsEngine.Autopilot.Mode != AutopilotMode.Off;
            rudder.Set(physicsEngine.RudderPosition, AutopilotText(physicsEngine.Autopilot), steering ? Gauge.Blue : Gauge.Muted);
            Vector3 position = physicsEngine.transform.position;
            chartPosition = new Vector2(position.x, position.z);
            chart.Set(chartPosition, heading, Ships);

            speedTitle.text = Localization.Pick("SPEED", "VELOCIDAD");
            speed.text = Number(physicsEngine.BoatSpeedOverGroundKnots) + " kn";
            depthTitle.text = Localization.Pick("DEPTH", "SONDA");
            depth.text = Number(grounding.DepthMeters) + " m";
            depth.style.color = grounding.IsAground ? Gauge.Red
                : grounding.DepthMeters < grounding.DraftMeters + ShallowMarginMeters ? Gauge.Orange
                : Gauge.Text;

            RefreshSails();
            RefreshBubble();
            RefreshShipNames();
            warnings.text = Warnings(out bool danger);
            warnings.style.color = danger ? Gauge.Red : Gauge.Text;
        }

        private void RefreshSails()
        {
            string halyard = Localization.Pick("Halyard", "Driza");
            string furler = Localization.Pick("Furler", "Enrollador");
            bool sheets = !rigging.ThrottleSelected;
            bool mainActive = sheets && rigging.ActiveSheetTarget == SailSelection.Mainsail;
            bool headActive = sheets && rigging.ActiveSheetTarget == rigging.SetHeadsail;
            int reefs = rigging.ReefLevel;

            mainsail.text = Localization.SailName(SailSelection.Mainsail) + (reefs == 0 ? "" : "  ·  " +
                Localization.Pick(reefs == 1 ? "1 reef" : $"{reefs} reefs", reefs == 1 ? "1 rizo" : $"{reefs} rizos"));
            mainHoist.Set(halyard, rigging.MainsailHoist, Percent(rigging.MainsailHoist), mainActive);
            ShowSheet(mainSheet, mainTelltales, physicsEngine.Mainsail, rigging.MainsailTrim, rigging.MainsailHoist, mainActive, rigging.MainsailSecured);
            headsail.text = Localization.SailName(rigging.SetHeadsail);
            headHoist.Set(RiggingController.IsFurling(rigging.SetHeadsail) ? furler : halyard, rigging.HeadsailHoist, Percent(rigging.HeadsailHoist), headActive);
            ShowSheet(headSheet, headTelltales, physicsEngine.Headsail, rigging.HeadsailTrim, rigging.HeadsailHoist, headActive, rigging.HeadsailSecured);
            engine.text = Localization.Pick("Engine", "Motor");
            throttle.Set(Localization.Pick("Throttle", "Gas"), rigging.EngineThrottle,
                rigging.EngineEngaged ? Percent(rigging.EngineThrottle) : Localization.Pick("off", "parado"),
                rigging.ThrottleSelected);
            triggers.text = (PcSettings.UsesKeyboard ? "Q / E:  " : "LT / RT:  ") + (rigging.ThrottleSelected
                ? Localization.Pick("Throttle", "Gas")
                : Localization.SheetName(rigging.ActiveSheetTarget));
        }

        private void ShowSheet(BarRow sheet, TelltaleRow telltales, SailTrimState sail, float trim, float hoist, bool active, bool secured)
        {
            bool toPort = sail.AngleDeg >= 0f;
            string side = toPort ? Localization.Pick("P", "Br") : Localization.Pick("S", "Er");
            sheet.SetSheet(
                secured ? Localization.Pick("Made fast", "Firme")
                    : sail.Backed ? Localization.Pick("Backed", "Acuartelada") : Localization.Pick("Eased", "Lascado"),
                trim, toPort, $"{Percent(trim)} {side}", active);

            bool up = hoist > 0.02f;
            // The windward telltale is on the side the sail is not on.
            float windward = up && !sail.Backed ? sail.WindwardFlutter : 1f;
            float leeward = up && !sail.Backed ? sail.LeewardFlutter : 1f;
            string advice = !up || sail.Backed ? "–"
                : windward > 0.3f ? Localization.Pick("trim in", "cazar")
                : leeward > 0.3f ? Localization.Pick("ease", "lascar")
                : Localization.Pick("good", "bien");
            bool leewardIsPort = physicsEngine.LeewardSide > 0;
            telltales.Set(Localization.Pick("Telltales", "Catavientos"),
                leewardIsPort ? leeward : windward, leewardIsPort ? windward : leeward, advice);
        }

        private string Warnings(out bool danger)
        {
            string text = "";
            if (grounding.IsAground) text += Localization.Pick("AGROUND\n", "VARADO\n");
            if (physicsEngine.AccidentalJibeRisk) text += Localization.Pick("GYBE RISK\n", "RIESGO DE TRASLUCHADA\n");
            if (hullContact.LastBumpSpeed > HardBumpSpeed && Time.time - hullContact.LastBumpTime < BumpShownSeconds)
                text += Localization.Pick("COLLISION\n", "GOLPE\n");
            danger = text != "" || anchor.State is AnchorState.Dragging or AnchorState.Hanging;
            // Advice, not a danger.
            if (physicsEngine.Autopilot.OffCourse)
                text += Localization.Pick("Autopilot: can't keep the course\n", "Piloto: no puede mantener el rumbo\n");
            if (physicsEngine.Overpowered) text += Localization.Pick("Too much sail: take in a reef\n", "Demasiada vela: toma un rizo\n");
            return text + MooringText() + anchor.State switch
            {
                AnchorState.Holding => Localization.Pick("Anchor holding", "Fondeado"),
                AnchorState.Dragging => Localization.Pick("ANCHOR DRAGGING", "GARREANDO"),
                AnchorState.Lowering => Localization.Format(
                    $"Lowering anchor: {anchor.LoweredMeters:0} m", $"Fondeando: {anchor.LoweredMeters:0} m"),
                AnchorState.Weighing => Localization.Format(
                    $"Weighing anchor: {anchor.LoweredMeters:0} m", $"Levando el ancla: {anchor.LoweredMeters:0} m"),
                AnchorState.Hanging => Localization.Pick("Anchor off the bottom", "El ancla no toca fondo"),
                _ => ""
            };
        }

        private static string AutopilotText(Autopilot pilot)
        {
            string name = Localization.Pick("Autopilot: ", "Piloto automático: ");
            switch (pilot.Mode)
            {
                case AutopilotMode.Heading:
                    return name + Localization.Pick("heading", "rumbo") + $" {Mathf.RoundToInt(pilot.TargetDeg) % 360:000}°";
                case AutopilotMode.Wind:
                    string side = pilot.TargetDeg >= 0f ? Localization.Pick("stbd", "Er") : Localization.Pick("port", "Br");
                    return name + Localization.Pick("wind", "viento") + $" {Mathf.Abs(pilot.TargetDeg):0}° {side}";
                default:
                    return name + Localization.Pick("off", "apagado");
            }
        }

        private string MooringText()
        {
            string button = PcSettings.UsesKeyboard ? "T" : Localization.Pick("Menu", "Menú");
            if (mooring.IsMoored) return Localization.Pick($"Moored  ·  {button}: cast off\n", $"Amarrado  ·  {button}: soltar amarras\n");
            if (mooring.CanMoor && harbour.IsInside(chartPosition))
                return Localization.Pick($"{button}: make fast to the pontoon\n", $"{button}: amarrar al pantalán\n");
            return mooring.JustRefused
                ? Localization.Pick("To moor, lie slowly alongside a pontoon\n", "Para amarrar, abarlóate despacio a un pantalán\n")
                : "";
        }

        private static string Wind(float knots, float angleDeg)
        {
            string side = angleDeg >= 0f ? Localization.Pick("stbd", "Er") : Localization.Pick("port", "Br");
            float angle = Mathf.Abs(angleDeg);
            return Localization.Format($"  {knots:0.0} kn  {angle:0}° {side}", $"  {knots:0.0} kn  {angle:0}° {side}");
        }

        private static string Number(float value) => Localization.Format($"{value:0.0}", $"{value:0.0}");

        private static string Percent(float value) => Localization.Format($"{value:P0}", $"{value:P0}");

        private VisualElement BuildSailPanel()
        {
            VisualElement panel = Box(360f);
            void Title(out Label label)
            {
                label = Gauge.CreateLabel(23f, Gauge.Text);
                label.style.unityFontStyleAndWeight = FontStyle.Bold;
                label.style.marginBottom = 3f;
                panel.Add(label);
            }
            BarRow Row()
            {
                var row = new BarRow();
                panel.Add(row);
                return row;
            }

            Title(out mainsail);
            mainHoist = Row();
            mainSheet = Row();
            panel.Add(mainTelltales = new TelltaleRow());
            Title(out headsail);
            headHoist = Row();
            headSheet = Row();
            panel.Add(headTelltales = new TelltaleRow());
            Title(out engine);
            throttle = Row();
            triggers = Gauge.CreateLabel(20f, Gauge.Orange);
            triggers.style.marginTop = 4f;
            panel.Add(triggers);
            return panel;
        }

        private static VisualElement BuildNumber(out Label title, out Label value)
        {
            VisualElement box = Box(210f);
            box.Add(title = Gauge.CreateLabel(18f, Gauge.Muted));
            box.Add(value = Gauge.CreateLabel(44f, Gauge.Text));
            return box;
        }

        private static VisualElement Box(float width)
        {
            var box = new VisualElement();
            IStyle s = box.style;
            s.width = width;
            s.backgroundColor = Gauge.Panel;
            s.paddingLeft = s.paddingRight = 14f;
            s.paddingTop = s.paddingBottom = 9f;
            s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = 12f;
            s.borderLeftWidth = s.borderRightWidth = s.borderTopWidth = s.borderBottomWidth = 2f;
            s.borderLeftColor = s.borderRightColor = s.borderTopColor = s.borderBottomColor = Gauge.Edge;
            return box;
        }

        private void Place(VisualElement element, float? left = null, float? top = null, float? right = null, float? bottom = null)
        {
            element.style.position = Position.Absolute;
            if (left is { } l) element.style.left = l;
            if (top is { } t) element.style.top = t;
            if (right is { } r) element.style.right = r;
            if (bottom is { } b) element.style.bottom = b;
            root.Add(element);
        }
    }
}
