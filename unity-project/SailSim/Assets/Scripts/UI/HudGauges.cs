using System.Collections.Generic;
using SailSim.Core;
using SailSim.World;
using UnityEngine;
using UnityEngine.UIElements;

namespace SailSim.UI
{
    /// <summary>Base for instruments drawn with vector shapes. Sizes are for a 1920 x 1080 screen.</summary>
    public abstract class Gauge : VisualElement
    {
        public static readonly Color Panel = new(0.04f, 0.09f, 0.15f, 0.78f);
        public static readonly Color Edge = new(0.45f, 0.6f, 0.7f, 0.6f);
        public static readonly Color Text = new(0.88f, 0.94f, 0.97f);
        public static readonly Color Muted = new(0.6f, 0.72f, 0.8f);
        public static readonly Color Blue = new(0.35f, 0.75f, 0.92f);
        public static readonly Color Orange = new(1f, 0.62f, 0.2f);
        public static readonly Color Red = new(1f, 0.36f, 0.3f);

        protected readonly float Width;
        protected readonly float Height;

        protected Gauge(float width, float height)
        {
            Width = width;
            Height = height;
            style.width = width;
            style.height = height;
            style.position = Position.Absolute;
            generateVisualContent += context => Draw(context.painter2D);
        }

        protected abstract void Draw(Painter2D p);

        protected Label AddLabel(float fontSize, Color color, float width = 60f)
        {
            Label label = CreateLabel(fontSize, color);
            label.style.position = Position.Absolute;
            label.style.width = width;
            label.style.height = fontSize * 1.5f;
            label.style.unityTextAlign = TextAnchor.MiddleCenter;
            Add(label);
            return label;
        }

        public static Label CreateLabel(float fontSize, Color color)
        {
            var label = new Label();
            label.style.fontSize = fontSize;
            label.style.color = color;
            label.style.marginLeft = label.style.marginRight = label.style.marginTop = label.style.marginBottom = 0f;
            label.style.paddingLeft = label.style.paddingRight = label.style.paddingTop = label.style.paddingBottom = 0f;
            label.style.whiteSpace = WhiteSpace.NoWrap;
            return label;
        }

        protected static void Center(Label label, Vector2 at)
        {
            label.style.left = at.x - label.style.width.value.value * 0.5f;
            label.style.top = at.y - label.style.height.value.value * 0.5f;
        }

        /// <summary>A point at a clockwise angle from the top.</summary>
        protected static Vector2 Polar(Vector2 center, float angleDeg, float radius)
        {
            float a = angleDeg * Mathf.Deg2Rad;
            return center + new Vector2(Mathf.Sin(a), -Mathf.Cos(a)) * radius;
        }

        protected static void Line(Painter2D p, Vector2 from, Vector2 to, Color color, float width)
        {
            p.strokeColor = color;
            p.lineWidth = width;
            p.BeginPath();
            p.MoveTo(from);
            p.LineTo(to);
            p.Stroke();
        }

        protected static void Shape(Painter2D p, Color fill, Color stroke, params Vector2[] points)
        {
            p.fillColor = fill;
            p.strokeColor = stroke;
            p.lineWidth = 2f;
            p.BeginPath();
            p.MoveTo(points[0]);
            for (int i = 1; i < points.Length; i++) p.LineTo(points[i]);
            p.ClosePath();
            p.Fill();
            p.Stroke();
        }

        protected static void Circle(Painter2D p, Vector2 center, float radius, Color fill, Color stroke, float width = 2f)
        {
            p.fillColor = fill;
            p.strokeColor = stroke;
            p.lineWidth = width;
            p.BeginPath();
            p.Arc(center, radius, 0f, 360f);
            p.ClosePath();
            p.Fill();
            p.Stroke();
        }

        /// <summary>The boat from above, pointing to an angle.</summary>
        protected static void Boat(Painter2D p, Vector2 center, float angleDeg, float length, Color fill, Color stroke)
        {
            Vector2 ahead = Polar(Vector2.zero, angleDeg, length * 0.5f);
            var side = new Vector2(-ahead.y, ahead.x) * 0.34f;
            Shape(p, fill, stroke,
                center + ahead, center + ahead * 0.35f + side * 0.85f, center - ahead * 0.3f + side, center - ahead + side * 0.75f,
                center - ahead - side * 0.75f, center - ahead * 0.3f - side, center + ahead * 0.35f - side * 0.85f);
        }

        protected static void Panels(Painter2D p, float width, float height)
        {
            const float r = 12f;
            p.fillColor = Panel;
            p.strokeColor = Edge;
            p.lineWidth = 2f;
            p.BeginPath();
            p.MoveTo(new Vector2(r, 0f));
            p.ArcTo(new Vector2(width, 0f), new Vector2(width, height), r);
            p.ArcTo(new Vector2(width, height), new Vector2(0f, height), r);
            p.ArcTo(new Vector2(0f, height), Vector2.zero, r);
            p.ArcTo(Vector2.zero, new Vector2(width, 0f), r);
            p.ClosePath();
            p.Fill();
            p.Stroke();
        }
    }

    /// <summary>The boat points up, the compass card turns, and arrows blow in from each wind.</summary>
    public sealed class WindDial : Gauge
    {
        private readonly Label[] numbers = new Label[12];
        private float heading, apparent, trueWind;

        public WindDial() : base(250f, 250f)
        {
            for (int i = 0; i < numbers.Length; i++)
            {
                numbers[i] = AddLabel(17f, Text, 44f);
                numbers[i].text = (i * 30).ToString();
            }
        }

        public void Set(float headingDeg, float apparentAngleDeg, float trueAngleDeg)
        {
            heading = headingDeg;
            apparent = apparentAngleDeg;
            trueWind = trueAngleDeg;
            for (int i = 0; i < numbers.Length; i++)
                Center(numbers[i], Polar(new Vector2(125f, 125f), i * 30f - heading, 93f));
            MarkDirtyRepaint();
        }

        protected override void Draw(Painter2D p)
        {
            var c = new Vector2(125f, 125f);
            Circle(p, c, 123f, Panel, Edge, 3f);
            for (int a = 0; a < 360; a += 10)
                Line(p, Polar(c, a - heading, a % 30 == 0 ? 107f : 113f), Polar(c, a - heading, 120f), Muted, a % 30 == 0 ? 3f : 1.5f);
            Circle(p, c, 76f, Color.clear, new Color(Edge.r, Edge.g, Edge.b, 0.3f), 1.5f);
            Boat(p, c, 0f, 86f, new Color(0.5f, 0.65f, 0.75f, 0.25f), Muted);
            Arrow(p, c, trueWind, Blue);
            Arrow(p, c, apparent, Orange);
        }

        private static void Arrow(Painter2D p, Vector2 c, float angle, Color color)
        {
            Vector2 tip = Polar(c, angle, 28f);
            Line(p, Polar(c, angle, 118f), Polar(c, angle, 48f), color, 5f);
            Shape(p, color, color, tip, Polar(c, angle - 14f, 54f), Polar(c, angle + 14f, 54f));
        }
    }

    public sealed class HeadingTape : Gauge
    {
        private const float PixelsPerDegree = 5f;
        private readonly Label[] numbers = new Label[12];
        private readonly Label value;
        private float heading;

        public HeadingTape() : base(620f, 100f)
        {
            for (int i = 0; i < numbers.Length; i++) numbers[i] = AddLabel(18f, Muted);
            value = AddLabel(32f, Text, 110f);
            Center(value, new Vector2(310f, 78f));
        }

        public void Set(float headingDeg)
        {
            heading = headingDeg;
            value.text = $"{Mathf.RoundToInt(heading) % 360:000}°";
            for (int i = 0; i < numbers.Length; i++)
            {
                float offset = Mathf.DeltaAngle(heading, i * 30f) * PixelsPerDegree;
                numbers[i].style.display = Mathf.Abs(offset) < 285f ? DisplayStyle.Flex : DisplayStyle.None;
                numbers[i].text = i switch
                {
                    0 => "N",
                    3 => "E",
                    6 => "S",
                    9 => Localization.Pick("W", "O"),
                    _ => (i * 30).ToString()
                };
                Center(numbers[i], new Vector2(310f + offset, 40f));
            }
            MarkDirtyRepaint();
        }

        protected override void Draw(Painter2D p)
        {
            Panels(p, Width, 58f);
            Shape(p, Panel, Edge, new Vector2(250f, 58f), new Vector2(370f, 58f), new Vector2(370f, 98f), new Vector2(250f, 98f));
            for (int a = 0; a < 360; a += 5)
            {
                float offset = Mathf.DeltaAngle(heading, a) * PixelsPerDegree;
                if (Mathf.Abs(offset) > 300f) continue;
                Line(p, new Vector2(310f + offset, 5f), new Vector2(310f + offset, a % 30 == 0 ? 24f : a % 10 == 0 ? 17f : 12f), Muted, 2f);
            }
            Shape(p, Orange, Orange, new Vector2(310f, 26f), new Vector2(301f, 2f), new Vector2(319f, 2f));
        }
    }

    /// <summary>Which way the rudder turns the boat and by how much, with the autopilot underneath.</summary>
    public sealed class RudderGauge : Gauge
    {
        private static readonly Color Green = new(0.3f, 0.9f, 0.45f);
        private const float Middle = 230f, ScaleY = 48f, HalfScale = 190f;
        private readonly Label title, value, autopilot;
        private float rudder;

        public RudderGauge() : base(460f, 104f)
        {
            title = AddLabel(19f, Muted, 130f);
            title.style.unityTextAlign = TextAnchor.MiddleLeft;
            Center(title, new Vector2(85f, 18f));
            value = AddLabel(24f, Text, 180f);
            Center(value, new Vector2(Middle, 18f));
            autopilot = AddLabel(20f, Muted, 440f);
            Center(autopilot, new Vector2(Middle, 87f));
        }

        /// <summary>Rudder goes from -1, hard to port, to 1.</summary>
        public void Set(float rudderPosition, string autopilotText, Color autopilotColor)
        {
            rudder = rudderPosition;
            int degrees = Mathf.RoundToInt(Mathf.Abs(rudder) * HullDynamics.RudderMaxDeg);
            title.text = Localization.Pick("RUDDER", "TIMÓN");
            value.text = degrees == 0 ? Localization.Pick("amidships", "a la vía")
                : $"{degrees}° " + (rudder < 0f ? Localization.Pick("port", "babor") : Localization.Pick("starboard", "estribor"));
            value.style.color = degrees == 0 ? Text : rudder < 0f ? Red : Green;
            autopilot.text = autopilotText;
            autopilot.style.color = autopilotColor;
            MarkDirtyRepaint();
        }

        protected override void Draw(Painter2D p)
        {
            Panels(p, Width, Height);
            var centre = new Vector2(Middle, ScaleY);
            Line(p, centre + Vector2.left * HalfScale, centre + Vector2.right * HalfScale, new Color(Muted.r, Muted.g, Muted.b, 0.35f), 10f);
            Color side = rudder < 0f ? Red : Green;
            Vector2 tip = centre + Vector2.right * (rudder * HalfScale);
            Line(p, centre, tip, side, 10f);
            for (int a = -30; a <= 30; a += 10)
            {
                Vector2 at = centre + Vector2.right * (a / HullDynamics.RudderMaxDeg * HalfScale);
                Line(p, at + Vector2.up * (a == 0 ? 12f : 8f), at + Vector2.down * (a == 0 ? 12f : 8f), a == 0 ? Text : Muted, a == 0 ? 3f : 2f);
            }
            Shape(p, Text, Text, tip + Vector2.up * 5f, tip + new Vector2(-9f, 20f), tip + new Vector2(9f, 20f));
        }
    }

    /// <summary>Heel with the boat seen from behind.</summary>
    public sealed class Inclinometer : Gauge
    {
        private static readonly Vector2 Pivot = new(230f, 18f);
        private const float Radius = 98f;
        private readonly Label caption;
        private readonly Label leeway;
        private float heel;

        public Inclinometer() : base(460f, 154f)
        {
            foreach (int mark in new[] { -45, -30, -15, 0, 15, 30, 45 })
            {
                Label label = AddLabel(16f, Muted);
                label.text = Mathf.Abs(mark) + "°";
                Center(label, Polar(Pivot, 180f + mark, Radius + 20f));
            }
            caption = AddLabel(22f, Text, 130f);
            Center(caption, new Vector2(72f, 28f));
            leeway = AddLabel(22f, Text, 130f);
            Center(leeway, new Vector2(388f, 28f));
            caption.style.height = leeway.style.height = 60f;
        }

        /// <summary>Heel is positive to port.</summary>
        public void Set(float heelDeg, float leewayDeg)
        {
            heel = heelDeg;
            caption.text = Localization.Pick("Heel", "Escora") + $"\n<b>{Mathf.Abs(heelDeg):0}°</b>";
            leeway.text = Localization.Pick("Leeway", "Abatimiento") + $"\n<b>{Mathf.Abs(leewayDeg):0}°</b>";
            MarkDirtyRepaint();
        }

        protected override void Draw(Painter2D p)
        {
            Panels(p, Width, Height);
            for (int a = -45; a <= 45; a += 5)
                Line(p, Polar(Pivot, 180f + a, a % 15 == 0 ? Radius - 12f : Radius - 6f), Polar(Pivot, 180f + a, Radius), Muted, 2f);

            // Seen from behind, heel to port leans the mast left, so the keel points right.
            float shown = Mathf.Clamp(heel, -50f, 50f);
            Color color = Mathf.Abs(heel) > 30f ? Red : Blue;
            Vector2 keel = Polar(Pivot, 180f - shown, Radius - 16f);
            Vector2 up = (Pivot - keel).normalized, right = new(-up.y, up.x);
            Vector2 deck = Pivot - up * 34f;
            Line(p, deck, deck + up * 44f, Text, 3f);
            Line(p, deck, keel, color, 4f);
            Shape(p, Text, Text, deck + right * 26f, deck + right * 14f - up * 17f, deck - right * 14f - up * 17f, deck - right * 26f);
        }
    }

    /// <summary>One line of the sails panel: a name, a bar and a value.</summary>
    public sealed class BarRow : Gauge
    {
        private readonly Label title;
        private readonly Label value;
        private float amount;
        private bool active;
        private bool centred;

        public BarRow() : base(330f, 34f)
        {
            style.position = Position.Relative;
            title = AddLabel(19f, Muted, 120f);
            title.style.unityTextAlign = TextAnchor.MiddleLeft;
            title.style.left = 0f;
            value = AddLabel(19f, Text, 70f);
            value.style.unityTextAlign = TextAnchor.MiddleRight;
            value.style.left = 260f;
        }

        /// <summary>Negative amounts, such as the engine going astern, are drawn in red.</summary>
        public void Set(string name, float newAmount, string text, bool isActive)
        {
            title.text = name;
            value.text = text;
            title.style.color = isActive ? Orange : Muted;
            amount = newAmount;
            active = isActive;
            centred = false;
            MarkDirtyRepaint();
        }

        /// <summary>A sheet: the bar starts in the middle and grows to the side the sail is on.</summary>
        public void SetSheet(string name, float trim, bool toPort, string text, bool isActive)
        {
            Set(name, toPort ? -trim : trim, text, isActive);
            centred = true;
        }

        protected override void Draw(Painter2D p)
        {
            Line(p, new Vector2(125f, 15f), new Vector2(255f, 15f), new Color(Muted.r, Muted.g, Muted.b, 0.3f), 8f);
            if (centred)
            {
                Line(p, new Vector2(190f, 15f), new Vector2(190f + 65f * amount, 15f), active ? Orange : Blue, 8f);
                Line(p, new Vector2(190f, 7f), new Vector2(190f, 23f), Text, 2f);
                return;
            }
            if (Mathf.Abs(amount) < 0.005f) return;
            Line(p, new Vector2(125f, 15f), new Vector2(125f + 130f * Mathf.Abs(amount), 15f),
                amount < 0f ? Red : active ? Orange : Blue, 8f);
        }
    }

    /// <summary>The two telltales of a sail, and what to do with the sheet to make both stream aft.</summary>
    public sealed class TelltaleRow : Gauge
    {
        private static readonly Color Green = new(0.3f, 0.9f, 0.45f);
        private readonly Label title;
        private readonly Label advice;
        private float port, starboard;

        public TelltaleRow() : base(330f, 34f)
        {
            style.position = Position.Relative;
            title = AddLabel(19f, Muted, 120f);
            title.style.unityTextAlign = TextAnchor.MiddleLeft;
            title.style.left = 0f;
            advice = AddLabel(19f, Text, 80f);
            advice.style.unityTextAlign = TextAnchor.MiddleRight;
            advice.style.left = 250f;
        }

        /// <summary>Flutter goes from 0, streaming aft, to 1.</summary>
        public void Set(string name, float portFlutter, float starboardFlutter, string text)
        {
            title.text = name;
            advice.text = text;
            port = portFlutter;
            starboard = starboardFlutter;
            MarkDirtyRepaint();
        }

        protected override void Draw(Painter2D p)
        {
            Ribbon(p, 9f, port, Red);
            Ribbon(p, 22f, starboard, Green);
        }

        private static void Ribbon(Painter2D p, float y, float flutter, Color color)
        {
            p.strokeColor = color;
            p.lineWidth = 3f;
            p.BeginPath();
            p.MoveTo(new Vector2(130f, y));
            for (int i = 1; i <= 16; i++)
            {
                float along = i / 16f;
                float wave = Mathf.Sin(along * 11f - Time.time * 13f + y) * 6f * along * flutter;
                p.LineTo(new Vector2(130f + along * Mathf.Lerp(105f, 75f, flutter), y + wave));
            }
            p.Stroke();
        }
    }

    /// <summary>A round chart, north up, of the kilometre around the boat.</summary>
    public sealed class ChartView : Gauge
    {
        private const float Size = 290f;
        private const float PixelsPerMeter = Size / 1000f;

        private sealed class Overlay : Gauge
        {
            public Vector2 Position;
            public float Heading;
            public IReadOnlyList<SeamarkData> Marks;
            public float[][] Pontoons;
            public IReadOnlyList<LiveShip> Ships = System.Array.Empty<LiveShip>();

            public Overlay() : base(Size, Size) { }

            private Vector2 OnChart(Vector2 centre, Vector2 place) =>
                centre + new Vector2(place.x - Position.x, Position.y - place.y) * PixelsPerMeter;

            protected override void Draw(Painter2D p)
            {
                var c = new Vector2(Size, Size) * 0.5f;
                Circle(p, c, Size * 0.25f, Color.clear, new Color(1f, 1f, 1f, 0.25f), 1.5f);
                Line(p, c, Polar(c, Heading, Size * 0.4f), new Color(1f, 1f, 1f, 0.5f), 2f);
                foreach (float[] line in Pontoons)
                {
                    Vector2 from = OnChart(c, new Vector2(line[0], line[1])), to = OnChart(c, new Vector2(line[2], line[3]));
                    if (Mathf.Max((from - c).magnitude, (to - c).magnitude) < Size * 0.5f - 4f)
                        Line(p, from, to, new Color(0.9f, 0.86f, 0.74f), 1.5f);
                }
                foreach (SeamarkData mark in Marks)
                {
                    Vector2 offset = (mark.Position - Position) * PixelsPerMeter;
                    offset.y = -offset.y;
                    if (offset.magnitude > Size * 0.5f - 8f) continue;
                    Circle(p, c + offset, mark.IsLit(Time.time) ? 7f : 4f, mark.LightColor, Color.black, 1.5f);
                }
                foreach (LiveShip ship in Ships)
                {
                    Vector2 at = OnChart(c, ship.Position);
                    if ((at - c).magnitude < Size * 0.5f - 10f)
                        Boat(p, at, ship.HeadingDeg, Mathf.Clamp(ship.Length * PixelsPerMeter, 16f, 60f), Blue, Color.black);
                }
                Boat(p, c, Heading, 26f, Orange, Color.black);
                Circle(p, c, Size * 0.5f - 2f, Color.clear, Edge, 3f);
            }
        }

        private readonly VisualElement map = new();
        private readonly Overlay overlay = new();
        private Vector2 origin;
        private float mapHeight;

        public ChartView(Texture2D texture, BathymetryGridData grid, IReadOnlyList<SeamarkData> marks, HarbourData harbour) : base(Size, Size)
        {
            var window = new VisualElement();
            window.style.position = Position.Absolute;
            window.style.width = window.style.height = Size;
            window.style.overflow = Overflow.Hidden;
            window.style.backgroundColor = DepthColor(100f);
            window.style.borderTopLeftRadius = window.style.borderTopRightRadius =
                window.style.borderBottomLeftRadius = window.style.borderBottomRightRadius = Size * 0.5f;
            Add(window);

            if (texture != null)
            {
                origin = new Vector2(grid.originXZ[0], grid.originXZ[1]);
                mapHeight = texture.height * grid.cellSizeMeters * PixelsPerMeter;
                map.style.position = Position.Absolute;
                map.style.width = texture.width * grid.cellSizeMeters * PixelsPerMeter;
                map.style.height = mapHeight;
                map.style.backgroundImage = texture;
                map.style.backgroundSize = new BackgroundSize(Length.Percent(100f), Length.Percent(100f));
                window.Add(map);
            }

            overlay.Marks = marks;
            overlay.Pontoons = harbour?.pontoons ?? System.Array.Empty<float[]>();
            Add(overlay);
            Label north = AddLabel(20f, Text, 40f);
            north.text = "<b>N</b>";
            Center(north, new Vector2(Size * 0.5f, 20f));
        }

        public void Set(Vector2 position, float headingDeg, IReadOnlyList<LiveShip> ships)
        {
            overlay.Ships = ships;
            Vector2 offset = (position - origin) * PixelsPerMeter;
            map.style.translate = new Translate(Size * 0.5f - offset.x, Size * 0.5f - (mapHeight - offset.y));
            overlay.Position = position;
            overlay.Heading = headingDeg;
            overlay.MarkDirtyRepaint();
        }

        protected override void Draw(Painter2D p) { }

        public static Texture2D DrawChart(BathymetryGridData grid)
        {
            var texture = new Texture2D(grid.columns, grid.rows, TextureFormat.RGBA32, false)
            {
                name = "Chart",
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color32[grid.columns * grid.rows];
            for (int r = 0; r < grid.rows; r++)
                for (int c = 0; c < grid.columns; c++)
                    pixels[r * grid.columns + c] = DepthColor(grid.depthsMeters[r][c]);
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        /// <summary>Like a paper chart, the shallower the water the more it stands out.</summary>
        public static Color DepthColor(float depth) => depth switch
        {
            < 0f => new Color(0.72f, 0.64f, 0.44f),
            < 2f => new Color(0.45f, 0.68f, 0.5f),
            < 5f => new Color(0.38f, 0.66f, 0.8f),
            < 10f => new Color(0.2f, 0.45f, 0.62f),
            < 20f => new Color(0.11f, 0.29f, 0.44f),
            _ => new Color(0.05f, 0.16f, 0.27f)
        };
    }
}
