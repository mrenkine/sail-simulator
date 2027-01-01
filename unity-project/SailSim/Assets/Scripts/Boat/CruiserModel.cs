using System.Collections.Generic;
using SailSim.Core;
using UnityEngine;

namespace SailSim.Boat
{
    /// <summary>
    /// Builds the 34 ft cruiser from the concept image: a wide stern, twin wheels, a low coachroof with long
    /// windows, a fin keel and the standing rigging. It is only the look of the boat, without any physics.
    /// </summary>
    public sealed class CruiserModel : MonoBehaviour
    {
        private const float SternZ = -5.1f, BowZ = 5.15f;
        private const float CockpitAft = -4.75f, CockpitFore = -1.55f, CockpitHalfWidth = 0.98f;
        public const float CockpitFloor = 0.5f;
        private const float RoofAft = -1.55f, RoofFore = 3.1f;
        public const float WheelRadius = 0.42f;
        /// <summary>Just far enough from the middle for the rim to clear the side of the cockpit.</summary>
        public const float WheelX = 0.53f;
        private const float BootTop = 0.08f, BootTopEnd = 0.17f;

        private static readonly Color White = new(0.93f, 0.94f, 0.95f);
        private static readonly Color DeckGrey = new(0.83f, 0.84f, 0.84f);
        private static readonly Color Navy = new(0.06f, 0.1f, 0.2f);
        private static readonly Color Antifouling = new(0.1f, 0.13f, 0.2f);
        private static readonly Color Teak = new(0.62f, 0.44f, 0.27f);
        private static readonly Color Glass = new(0.05f, 0.06f, 0.08f);
        private static readonly Color Steel = new(0.72f, 0.75f, 0.78f);

        [SerializeField] private Material material;

        private readonly List<Mesh> meshes = new();
        private readonly Transform[] wheels = new Transform[2];
        private readonly Transform[] throttles = new Transform[2];
        private PhysicsEngine physicsEngine;
        private RiggingController rigging;

        private void Awake()
        {
            physicsEngine = GetComponentInParent<PhysicsEngine>();
            rigging = GetComponentInParent<RiggingController>();
            BuildHull();
            BuildDeck();
            BuildCoachroof();
            BuildCockpit();
            BuildRails();
            BuildAnchor();
            BuildRigging();
            BuildUnderwater();
            for (int i = 0; i < wheels.Length; i++) wheels[i] = BuildWheel(i == 0 ? -1f : 1f);
            for (int i = 0; i < throttles.Length; i++) throttles[i] = BuildThrottle(i == 0 ? -1f : 1f);
            var lines = gameObject.AddComponent<RunningRigging>();
            lines.Set(material);
            gameObject.AddComponent<Crew>().Set(material, lines);
        }

        private void OnDestroy()
        {
            foreach (Mesh mesh in meshes) Destroy(mesh);
        }

        private void Update()
        {
            foreach (Transform wheel in wheels) wheel.localRotation = Quaternion.Euler(0f, 0f, WheelAngleDeg(physicsEngine.RudderPosition));
            foreach (Transform lever in throttles) lever.localRotation = ThrottleTilt(rigging.EngineThrottle);
        }

        /// <summary>One and a quarter turns from amidships to hard over, clockwise to starboard.</summary>
        public static float WheelAngleDeg(float rudder) => -450f * rudder;

        public static Vector3 WheelCentre(float side) => new(side * WheelX, 1.32f, -3.93f);
        /// <summary>The engine's lever is on the coaming, next to each wheel. It leans forward to go ahead.</summary>
        private static Vector3 ThrottlePivot(float side) => new(side * 1.065f, 1.4f, -3.86f);
        private static Quaternion ThrottleTilt(float throttle) => Quaternion.Euler(throttle * 40f, 0f, 0f);
        public static Vector3 ThrottleKnob(float side, float throttle) => ThrottlePivot(side) + ThrottleTilt(throttle) * new Vector3(0f, 0.15f, 0f);
        /// <summary>The button that starts and stops the engine.</summary>
        public static Vector3 StartButton(float side) => new(side * 1.065f, 1.42f, -3.76f);
        /// <summary>Winches for the headsail sheets, next to the cockpit.</summary>
        public static Vector3 CoamingWinch(float side) => new(side * 1.07f, 1.47f, -3.1f);
        /// <summary>Winches on the coachroof: the mainsheet to port, and halyards and reefs to starboard.</summary>
        public static Vector3 RoofWinch(float side) => new(side * 0.62f, RoofTop(-1.2f) + 0.07f, -1.2f);

        /// <summary>Half the beam at the deck. The widest point is just aft of the middle, and the stern stays wide.</summary>
        public static float HalfBeam(float z)
        {
            const float widest = -0.8f;
            if (z < widest) return Mathf.Lerp(1.67f, 1.42f, Mathf.Pow((widest - z) / (widest - SternZ), 1.8f));
            return 1.67f * Mathf.Pow(Mathf.Clamp01(1f - Mathf.Pow((z - widest) / (BowZ - widest), 2.1f)), 0.8f);
        }

        /// <summary>Height of the deck edge, which rises towards the bow.</summary>
        public static float Sheer(float z) => 1.08f + 0.3f * Mathf.Pow(Mathf.InverseLerp(-2f, BowZ, z), 1.6f);

        /// <summary>Depth of the hull without the keel.</summary>
        private static float Depth(float z)
        {
            float t = Mathf.InverseLerp(SternZ, BowZ, z);
            return 0.02f + 0.46f * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Clamp01(0.06f + t * 0.92f)), 0.85f);
        }

        /// <summary>A point on the port or starboard side of the hull at a height.</summary>
        private static Vector3 HullPoint(float z, float y, float side)
        {
            float depth = Depth(z);
            float up = Mathf.Clamp01((y + depth) / (Sheer(z) + depth));
            float cos = 1f - up;
            return new Vector3(side * HalfBeam(z) * Mathf.Pow(1f - cos * cos, 0.36f), y, z);
        }

        private void BuildHull()
        {
            var topsides = new PartsMesh();
            var bottom = new PartsMesh();
            var stripe = new PartsMesh();
            foreach (float side in new[] { -1f, 1f })
            {
                HullBand(bottom, side, z => -Depth(z), _ => BootTop, 8);
                HullBand(stripe, side, _ => BootTop, _ => BootTopEnd, 1);
                HullBand(topsides, side, _ => BootTopEnd, Sheer, 8);
                // The thin line under the deck edge, just outside the hull.
                HullBand(stripe, side, z => Sheer(z) - 0.2f, z => Sheer(z) - 0.17f, 1, 0.006f);
                for (float z = -2.2f; z < 3f; z += 2.1f) Window(side, z, 0.62f);
            }

            // The transom is a flat plate with a line around the folding bathing platform.
            const int steps = 12;
            var outline = new List<Vector3[]>();
            for (int i = 0; i <= steps; i++)
            {
                float y = Mathf.Lerp(-Depth(SternZ), Sheer(SternZ), (float)i / steps);
                outline.Add(new[] { HullPoint(SternZ, y, -1f), HullPoint(SternZ, y, 1f) });
            }
            topsides.Surface(outline);
            stripe.Path(0.012f, new Vector3(-0.85f, 1.0f, SternZ - 0.005f), new Vector3(-0.8f, 0.3f, SternZ - 0.005f),
                new Vector3(0.8f, 0.3f, SternZ - 0.005f), new Vector3(0.85f, 1.0f, SternZ - 0.005f));

            Add("Topsides", topsides, White);
            Add("Bottom", bottom, Antifouling);
            Add("Stripes", stripe, Navy);

            void Window(float side, float z, float length)
            {
                var glass = new PartsMesh();
                Vector3 outward = Vector3.right * (side * 0.012f);
                glass.Quad(HullPoint(z, 0.62f, side) + outward, HullPoint(z + length, 0.65f, side) + outward,
                    HullPoint(z + length, 0.8f, side) + outward, HullPoint(z, 0.77f, side) + outward);
                Add("Hull window", glass, Glass);
            }
        }

        private static void HullBand(
            PartsMesh mesh, float side, System.Func<float, float> from, System.Func<float, float> to, int heightSteps, float outward = 0f)
        {
            const int lengthSteps = 48;
            var rows = new List<Vector3[]>();
            for (int h = 0; h <= heightSteps; h++)
            {
                var row = new Vector3[lengthSteps + 1];
                for (int l = 0; l <= lengthSteps; l++)
                {
                    // Closer together at the bow, where the shape changes fastest.
                    float z = Mathf.Lerp(SternZ, BowZ, Mathf.Sin((float)l / lengthSteps * Mathf.PI * 0.5f));
                    float y = Mathf.Lerp(from(z), to(z), (float)h / heightSteps);
                    row[l] = HullPoint(z, y, side) + Vector3.right * (side * outward);
                }
                rows.Add(row);
            }
            mesh.Surface(rows, flip: side < 0f);
        }

        /// <summary>Height of the deck, which curves up a little in the middle.</summary>
        public static float Deck(float x, float z)
        {
            float beam = Mathf.Max(0.05f, HalfBeam(z));
            return Sheer(z) + 0.07f * (1f - x * x / (beam * beam));
        }

        private void BuildDeck()
        {
            var deck = new PartsMesh();
            var toeRail = new PartsMesh();
            DeckPart(SternZ, CockpitAft, 0f);
            DeckPart(CockpitAft, CockpitFore, CockpitHalfWidth);
            DeckPart(CockpitFore, BowZ, 0f);
            Add("Deck", deck, DeckGrey);

            foreach (float side in new[] { -1f, 1f })
            {
                Vector3 previous = Edge(SternZ, side);
                for (int i = 1; i <= 40; i++)
                {
                    Vector3 next = Edge(Mathf.Lerp(SternZ, BowZ, Mathf.Sin(i / 40f * Mathf.PI * 0.5f)), side);
                    toeRail.Tube(previous, next, 0.03f, 4);
                    previous = next;
                }
            }
            Add("Toe rail", toeRail, Teak);

            static Vector3 Edge(float z, float side) => new(side * HalfBeam(z), Sheer(z) + 0.02f, z);

            void DeckPart(float from, float to, float opening)
            {
                foreach (float side in new[] { -1f, 1f })
                {
                    const int lengthSteps = 24, widthSteps = 5;
                    var rows = new List<Vector3[]>();
                    for (int l = 0; l <= lengthSteps; l++)
                    {
                        float z = Mathf.Lerp(from, to, (float)l / lengthSteps);
                        var row = new Vector3[widthSteps + 1];
                        for (int w = 0; w <= widthSteps; w++)
                        {
                            float x = side * Mathf.Lerp(opening, HalfBeam(z), (float)w / widthSteps);
                            row[w] = new Vector3(x, Deck(x, z), z);
                        }
                        rows.Add(row);
                    }
                    deck.Surface(rows, flip: side < 0f);
                }
            }
        }

        private void BuildCoachroof()
        {
            var roof = new PartsMesh();
            var glass = new PartsMesh();
            var teak = new PartsMesh();
            const int steps = 26;
            var rows = new List<Vector3[]>();
            for (int i = 0; i <= steps; i++) rows.Add(RoofSection(Mathf.Lerp(RoofAft, RoofFore, (float)i / steps)));
            roof.Surface(rows);

            // The bulkhead at the aft end, with the companionway in it.
            Vector3[] aft = rows[0];
            for (int i = 0; i < aft.Length / 2; i++) roof.Quad(aft[i], aft[i + 1], aft[^(i + 2)], aft[^(i + 1)]);
            const float bulkhead = RoofAft - 0.01f;
            teak.Quad(new Vector3(-0.36f, 0.6f, bulkhead), new Vector3(-0.36f, 1.58f, bulkhead),
                new Vector3(0.36f, 1.58f, bulkhead), new Vector3(0.36f, 0.6f, bulkhead));
            glass.Quad(new Vector3(-0.28f, 1.05f, bulkhead - 0.01f), new Vector3(-0.28f, 1.52f, bulkhead - 0.01f),
                new Vector3(0.28f, 1.52f, bulkhead - 0.01f), new Vector3(0.28f, 1.05f, bulkhead - 0.01f));
            glass.Box(new Vector3(-0.38f, 1.62f, RoofAft - 0.02f), new Vector3(0.38f, 1.68f, -0.6f));
            glass.Box(new Vector3(-0.27f, RoofTop(2.1f) - 0.03f, 1.85f), new Vector3(0.27f, RoofTop(1.85f) + 0.02f, 2.4f));
            glass.Box(new Vector3(-0.25f, Deck(0f, 3.5f), 3.35f), new Vector3(0.25f, Deck(0f, 3.5f) + 0.05f, 3.85f));

            foreach (float side in new[] { -1f, 1f })
            {
                // Long windows that follow the side of the roof.
                const float from = -1.2f, to = 1.9f;
                for (int i = 0; i < 12; i++)
                {
                    float z0 = Mathf.Lerp(from, to, i / 12f), z1 = Mathf.Lerp(from, to, (i + 1) / 12f);
                    glass.Quad(RoofSide(z0, 0.3f, side), RoofSide(z1, 0.3f, side), RoofSide(z1, 0.9f, side), RoofSide(z0, 0.9f, side));
                }
                teak.Path(0.02f, HandRail(-0.9f, side), HandRail(0.3f, side), HandRail(1.6f, side));
            }

            Add("Coachroof", roof, White);
            Add("Windows", glass, Glass);
            Add("Companionway", teak, Teak);

            static Vector3 HandRail(float z, float side) => new(side * RoofHalfWidth(z) * 0.72f, RoofTop(z) + 0.05f, z);
        }

        private static float RoofHalfWidth(float z) =>
            Mathf.Min(Mathf.Lerp(1.12f, 0.42f, Mathf.Pow(Mathf.InverseLerp(RoofAft, RoofFore, z), 1.8f)), HalfBeam(z) - 0.38f);

        private static float RoofHeight(float z) => 0.5f * Mathf.Pow(1f - Mathf.Pow(Mathf.InverseLerp(RoofAft, RoofFore, z), 2.4f), 0.75f) + 0.01f;

        public static float RoofTop(float z) => Deck(0f, z) + RoofHeight(z);

        private static Vector3 RoofSide(float z, float up, float side)
        {
            float width = RoofHalfWidth(z), foot = Deck(width, z);
            return new Vector3(side * (Mathf.Lerp(width, width * 0.9f, up) + 0.012f), foot + RoofHeight(z) * 0.72f * up, z);
        }

        /// <summary>Across the roof from port to starboard.</summary>
        private static Vector3[] RoofSection(float z)
        {
            float width = RoofHalfWidth(z), height = RoofHeight(z), foot = Deck(width, z) - 0.03f, top = RoofTop(z);
            var half = new[]
            {
                new Vector2(width, foot), new Vector2(width * 0.9f, foot + 0.03f + height * 0.72f),
                new Vector2(width * 0.82f, Mathf.Lerp(foot, top, 0.92f)), new Vector2(width * 0.45f, Mathf.Lerp(foot, top, 0.985f))
            };
            var section = new Vector3[half.Length * 2 + 1];
            for (int i = 0; i < half.Length; i++)
            {
                section[i] = new Vector3(-half[i].x, half[i].y, z);
                section[^(i + 1)] = new Vector3(half[i].x, half[i].y, z);
            }
            section[half.Length] = new Vector3(0f, top, z);
            return section;
        }

        private void BuildCockpit()
        {
            var shell = new PartsMesh();
            var teak = new PartsMesh();
            var steel = new PartsMesh();
            var dark = new PartsMesh();
            const float w = CockpitHalfWidth, seat = 0.92f, inner = 0.52f;

            teak.Quad(new Vector3(-w, CockpitFloor, CockpitAft), new Vector3(-w, CockpitFloor, CockpitFore),
                new Vector3(w, CockpitFloor, CockpitFore), new Vector3(w, CockpitFloor, CockpitAft));
            shell.Quad(new Vector3(-w, CockpitFloor, CockpitAft), new Vector3(-w, 1.2f, CockpitAft), new Vector3(w, 1.2f, CockpitAft), new Vector3(w, CockpitFloor, CockpitAft));
            shell.Quad(new Vector3(-w, CockpitFloor, CockpitFore), new Vector3(-w, 1.2f, CockpitFore), new Vector3(w, 1.2f, CockpitFore), new Vector3(w, CockpitFloor, CockpitFore));

            foreach (float side in new[] { -1f, 1f })
            {
                shell.Quad(new Vector3(side * w, CockpitFloor, CockpitAft), new Vector3(side * w, 1.2f, CockpitAft),
                    new Vector3(side * w, 1.2f, CockpitFore), new Vector3(side * w, CockpitFloor, CockpitFore));
                SideBox(shell, side, inner, w, CockpitFloor, seat, -3.35f, CockpitFore);
                SideBox(teak, side, inner + 0.02f, w, seat, seat + 0.03f, -3.33f, CockpitFore - 0.02f);
                // Coamings, winches and the helmsman's seats at the stern.
                SideBox(shell, side, w, w + 0.17f, 1.05f, 1.36f, -3.9f, CockpitFore);
                SideBox(shell, side, 0.35f, 1.15f, 0.9f, 1.32f, SternZ + 0.05f, CockpitAft + 0.12f);
                SideBox(teak, side, 0.37f, 1.13f, 1.32f, 1.35f, SternZ + 0.07f, CockpitAft + 0.1f);
                steel.Tube(new Vector3(side * 1.07f, 1.36f, -3.1f), new Vector3(side * 1.07f, 1.52f, -3.1f), 0.085f, 12);
                dark.Tube(new Vector3(side * 1.07f, 1.42f, -3.1f), new Vector3(side * 1.07f, 1.48f, -3.1f), 0.09f, 12);
                steel.Tube(new Vector3(side * 0.62f, RoofTop(-1.2f) - 0.02f, -1.2f), new Vector3(side * 0.62f, RoofTop(-1.2f) + 0.13f, -1.2f), 0.075f, 12);
                // The pedestal of each wheel.
                shell.Box(new Vector3(side * WheelX - 0.11f, CockpitFloor, -3.86f), new Vector3(side * WheelX + 0.11f, 1.35f, -3.66f));
                dark.Box(new Vector3(side * WheelX - 0.13f, 1.35f, -3.88f), new Vector3(side * WheelX + 0.13f, 1.42f, -3.64f));
            }
            // The table between the seats.
            teak.Box(new Vector3(-0.14f, 0.72f, -3.0f), new Vector3(0.14f, 1.12f, -2.0f));

            Add("Cockpit", shell, White);
            Add("Cockpit teak", teak, Teak);
            Add("Winches", steel, Steel);
            Add("Cockpit fittings", dark, Glass);

            static void SideBox(PartsMesh mesh, float side, float x0, float x1, float y0, float y1, float z0, float z1) => mesh.Box(
                new Vector3(Mathf.Min(side * x0, side * x1), y0, z0), new Vector3(Mathf.Max(side * x0, side * x1), y1, z1));
        }

        private Transform BuildWheel(float side)
        {
            const float radius = WheelRadius;
            var mesh = new PartsMesh();
            Vector3 Rim(float angle) => new(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0f);
            for (int i = 0; i < 24; i++) mesh.Tube(Rim(i * Mathf.PI / 12f), Rim((i + 1) * Mathf.PI / 12f), 0.02f);
            for (int i = 0; i < 6; i++) mesh.Tube(Vector3.zero, Rim(i * Mathf.PI / 3f), 0.013f);
            Transform wheel = Add("Wheel", mesh, Glass);
            wheel.localPosition = WheelCentre(side);
            // The turk's head knot marks the spoke that is up when the rudder is amidships.
            var knot = new PartsMesh();
            knot.Tube(Rim(Mathf.PI * 0.46f), Rim(Mathf.PI * 0.54f), 0.034f, 8);
            Add("Wheel mark", knot, new Color(0.95f, 0.85f, 0.5f)).SetParent(wheel, false);
            return wheel;
        }

        private Transform BuildThrottle(float side)
        {
            Vector3 pivot = ThrottlePivot(side);
            var plate = new PartsMesh();
            plate.Box(new Vector3(pivot.x - 0.05f, 1.36f, -3.9f), new Vector3(pivot.x + 0.05f, 1.4f, -3.7f));
            Add("Throttle plate", plate, Glass);
            var button = new PartsMesh();
            Vector3 top = StartButton(side);
            button.Tube(top + Vector3.down * 0.03f, top, 0.018f, 10);
            Add("Start button", button, new Color(0.1f, 0.55f, 0.2f));
            var mesh = new PartsMesh();
            mesh.Tube(Vector3.zero, new Vector3(0f, 0.15f, 0f), 0.011f);
            mesh.Ball(new Vector3(0f, 0.15f, 0f), new Vector3(0.024f, 0.028f, 0.024f));
            Transform lever = Add("Throttle", mesh, new Color(0.75f, 0.1f, 0.08f));
            lever.localPosition = pivot;
            return lever;
        }

        private void BuildRails()
        {
            var steel = new PartsMesh();
            const float height = 0.62f, tube = 0.016f, wire = 0.006f;
            float[] posts = { -3.7f, -2.2f, -0.7f, 0.8f, 2.3f, 3.7f };
            foreach (float side in new[] { -1f, 1f })
            {
                Vector3 previous = Post(-4.4f, side);
                foreach (float z in posts)
                {
                    Vector3 foot = Post(z, side);
                    steel.Tube(foot, foot + Vector3.up * height, tube);
                    Wires(previous, foot);
                    previous = foot;
                }

                // Pushpit, open in the middle to reach the bathing platform.
                Vector3 corner = Post(-4.4f, side), aft = new(side * 1.2f, Sheer(SternZ), SternZ + 0.08f), gate = new(side * 0.42f, Sheer(SternZ), SternZ + 0.08f);
                steel.Path(tube, corner, corner + Vector3.up * height, aft + Vector3.up * height, gate + Vector3.up * height, gate);
                steel.Path(tube, corner + Vector3.up * 0.33f, aft + Vector3.up * 0.33f, gate + Vector3.up * 0.33f);
                steel.Tube(aft, aft + Vector3.up * height, tube);

                // Pulpit.
                Vector3 bowPost = Post(4.35f, side), tip = new(side * 0.16f, Sheer(BowZ) + height, BowZ + 0.02f);
                Wires(previous, bowPost);
                steel.Path(tube, bowPost, bowPost + Vector3.up * height, tip, new Vector3(side * 0.1f, Sheer(4.8f), 4.8f));
            }
            // The roller that carries the anchor.
            foreach (float side in new[] { -0.07f, 0.07f })
                steel.Tube(new Vector3(side, Sheer(BowZ) + 0.03f, 4.8f), new Vector3(side, Sheer(BowZ) + 0.03f, BowZ + 0.24f), 0.025f);
            Add("Rails", steel, Steel);

            static Vector3 Post(float z, float side) => new(side * (HalfBeam(z) - 0.06f), Sheer(z), z);

            void Wires(Vector3 a, Vector3 b)
            {
                steel.Tube(a + Vector3.up * height, b + Vector3.up * height, wire, 3);
                steel.Tube(a + Vector3.up * height * 0.5f, b + Vector3.up * height * 0.5f, wire, 3);
            }
        }

        /// <summary>A plough anchor that hangs down from its ring.</summary>
        private void BuildAnchor()
        {
            var mesh = new PartsMesh();
            Vector3 neck = new(0f, -0.78f, 0f), point = new(0f, -0.62f, -0.42f), heel = new(0f, -0.95f, 0.06f);
            mesh.Tube(Vector3.zero, neck, 0.035f);
            foreach (float side in new[] { -1f, 1f })
            {
                var wing = new Vector3(side * 0.24f, -0.74f, 0.1f);
                Vector3 middle = Vector3.Lerp(point, heel, 0.5f);
                mesh.Quad(point, wing, heel, middle);
                mesh.Quad(point, middle, heel, wing);
                mesh.Tube(wing, point, 0.02f);
                mesh.Tube(wing, heel, 0.02f);
            }
            mesh.Tube(heel, point, 0.03f);
            Transform anchorModel = Add("Anchor", mesh, Steel);
            gameObject.AddComponent<AnchorView>().Set(GetComponentInParent<Anchor>(), anchorModel, material);
        }

        private void BuildRigging()
        {
            var wires = new PartsMesh();
            var spars = new PartsMesh();
            const float mastZ = 1f, wire = 0.012f;
            var masthead = new Vector3(0f, 13.2f, mastZ);
            foreach (float side in new[] { -1f, 1f })
            {
                // Swept-back spreaders hold the cap shroud away from the mast.
                Vector3 lower = new(side * 0.95f, 5.6f, mastZ - 0.35f), upper = new(side * 0.68f, 9.3f, mastZ - 0.25f);
                Vector3 plate = new(side * (HalfBeam(0.5f) - 0.08f), Sheer(0.5f), 0.5f);
                spars.Tube(new Vector3(0f, 5.55f, mastZ), lower, 0.035f);
                spars.Tube(new Vector3(0f, 9.25f, mastZ), upper, 0.03f);
                wires.Path(wire, plate, lower, upper, masthead);
                wires.Tube(plate, new Vector3(0f, 5.45f, mastZ), wire);
                wires.Tube(lower, new Vector3(0f, 9.15f, mastZ), wire);
                wires.Tube(new Vector3(side * 1.2f, Sheer(SternZ), SternZ + 0.1f), new Vector3(0f, 4.6f, -3.55f), wire);
            }
            wires.Tube(new Vector3(0f, 4.6f, -3.55f), masthead, wire);
            Add("Standing rigging", wires, new Color(0.35f, 0.37f, 0.4f));
            Add("Spreaders", spars, Steel);
        }

        private void BuildUnderwater()
        {
            var keel = new PartsMesh();
            Fin(keel, 0.95f, -0.75f, -0.4f, 0.6f, -0.55f, -1.75f, 0.12f);
            Fin(keel, -3.95f, -4.4f, -0.12f, -4.02f, -4.32f, -1.45f, 0.05f);
            // The lead bulb at the foot of the keel.
            for (int i = 0; i < 10; i++)
                keel.Tube(new Vector3(0f, -1.8f, Mathf.Lerp(-0.95f, 0.85f, i / 10f)), new Vector3(0f, -1.8f, Mathf.Lerp(-0.95f, 0.85f, (i + 1) / 10f)),
                    0.17f * Mathf.Sin(Mathf.PI * (i + 0.7f) / 10.6f), 10);
            Add("Keel and rudder", keel, Antifouling);

            static void Fin(PartsMesh mesh, float topFore, float topAft, float top, float footFore, float footAft, float foot, float half)
            {
                Vector3 a = new(0f, top, topFore), b = new(0f, foot, footFore), c = new(0f, foot, footAft), d = new(0f, top, topAft);
                foreach (float side in new[] { -1f, 1f })
                {
                    Vector3 topMiddle = Vector3.Lerp(a, d, 0.35f) + Vector3.right * (side * half);
                    Vector3 footMiddle = Vector3.Lerp(b, c, 0.35f) + Vector3.right * (side * half * 0.7f);
                    mesh.Quad(a, b, footMiddle, topMiddle);
                    mesh.Quad(topMiddle, footMiddle, c, d);
                }
            }
        }

        private Transform Add(string partName, PartsMesh parts, Color color)
        {
            Mesh mesh = parts.Build(partName);
            meshes.Add(mesh);
            var part = new GameObject(partName);
            part.transform.SetParent(transform, false);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            var partRenderer = part.AddComponent<MeshRenderer>();
            partRenderer.sharedMaterial = material;
            var properties = new MaterialPropertyBlock();
            properties.SetColor("_Color", color);
            partRenderer.SetPropertyBlock(properties);
            return part.transform;
        }
    }
}
