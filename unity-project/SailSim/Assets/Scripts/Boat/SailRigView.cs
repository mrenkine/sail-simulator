using SailSim.Core;
using UnityEngine;

namespace SailSim.Boat
{
    /// <summary>
    /// Draws the sails and their telltales from the sheets, reefs, halyards and furler, and from how the wind
    /// fills each sail. It has no effect on the physics.
    /// </summary>
    public sealed class SailRigView : MonoBehaviour
    {
        private const int ChordSteps = 10;
        private const int HeightSteps = 10;
        private const int SideVertexCount = (ChordSteps + 1) * (HeightSteps + 1);
        private const float FullPressureKnots = 8f;

        private static readonly Vector3 Gooseneck = new(0f, 2.35f, 1f);
        private static readonly Vector3 ForestayBottom = new(0f, 1.42f, 4.92f);
        private static readonly Vector3 ForestayTop = new(0f, 12.8f, 1.1f);
        private const float MainLuffMeters = 10.7f;
        private const float BoomLengthMeters = 4.2f;

        // Rows of the sail mesh that carry telltales.
        private static readonly int[] TelltaleRows = { 2, 4, 6 };
        private const int TelltalePoints = 6;
        private const float TelltaleMeters = 0.85f;

        [SerializeField] private RiggingController rigging;
        [SerializeField] private PhysicsEngine physicsEngine;
        [SerializeField] private Transform boom;
        [SerializeField] private Material sailMaterial;
        [SerializeField] private Material telltaleMaterial;

        private sealed class Sail
        {
            public Mesh Mesh;
            public Renderer Renderer;
            public float AngleDeg;
            public float Fill = 1f;
            /// <summary>Which way the belly points, moving smoothly between -1 and 1.</summary>
            public float BellySide;
            public LineRenderer[] Telltales;
        }

        private readonly Vector3[] vertices = new Vector3[SideVertexCount * 2];
        private readonly Vector3[] line = new Vector3[TelltalePoints];
        private Quaternion boomRestRotation;
        private Sail mainsail;
        private Sail headsail;
        private Transform forestay;
        private float flapTime;

        /// <summary>Corners of the sails, for the ropes that hold them.</summary>
        public Vector3 MainClew { get; private set; }
        public Vector3 MainHead { get; private set; }
        public Vector3 HeadsailClew { get; private set; } = ForestayBottom + Vector3.up * 0.5f;
        public Vector3 HeadsailHead { get; private set; } = ForestayBottom;
        public Vector3 BoomPoint(float metersAft) =>
            Gooseneck + Quaternion.Euler(0f, mainsail.AngleDeg, 0f) * new Vector3(0f, -0.07f, -metersAft);

        /// <summary>Positive when the boom is out to port.</summary>
        public float BoomAngleDeg => mainsail.AngleDeg;
        /// <summary>Positive when the headsail is out to port.</summary>
        public float HeadsailAngleDeg => headsail.AngleDeg;

        private void Awake()
        {
            boomRestRotation = boom.localRotation;
            mainsail = CreateSail("Mainsail");
            headsail = CreateSail("Headsail");
            forestay = CreateForestay();
        }

        private void OnDestroy()
        {
            Destroy(mainsail.Mesh);
            Destroy(headsail.Mesh);
        }

        private void LateUpdate()
        {
            float wind = physicsEngine.ApparentWindSpeedKnots;
            // A sail flogs faster the harder it blows.
            flapTime += Time.deltaTime * Mathf.Lerp(5f, 20f, wind / 30f);
            Follow(mainsail, physicsEngine.Mainsail);
            Follow(headsail, physicsEngine.Headsail);

            Quaternion boomSwing = Quaternion.Euler(0f, mainsail.AngleDeg, 0f);
            boom.localPosition = Gooseneck + boomSwing * new Vector3(0f, 0f, -BoomLengthMeters * 0.5f);
            boom.localRotation = boomSwing * boomRestRotation;

            Show(mainsail, rigging.MainsailHoist > 0.02f);
            if (mainsail.Renderer.enabled)
            {
                // Scaling both edges by the square root keeps the drawn area equal to the reefed area.
                float reef = Mathf.Sqrt(SailAerodynamics.GetReefAreaMultiplier(rigging.ReefLevel));
                Vector3 clew = Gooseneck + boomSwing * new Vector3(0f, 0f, -BoomLengthMeters * reef);
                Vector3 head = Gooseneck + Vector3.up * (MainLuffMeters * reef * rigging.MainsailHoist);
                Shape(mainsail, Gooseneck, head, clew, 0.16f, wind);
                MainClew = clew;
                MainHead = head;
                PlaceTelltales(mainsail, physicsEngine.Mainsail);
            }

            bool furling = RiggingController.IsFurling(rigging.SetHeadsail);
            float roll = furling ? 0.1f + 0.22f * Mathf.Sqrt(1f - rigging.HeadsailHoist) : 0.04f;
            forestay.localScale = new Vector3(roll, forestay.localScale.y, roll);

            Show(headsail, rigging.HeadsailHoist > 0.02f);
            if (headsail.Renderer.enabled)
            {
                GetHeadsailShape(rigging.SetHeadsail, out float luff, out float foot, out float camber);
                float bottom = 0f, top = luff * rigging.HeadsailHoist;
                if (furling)
                {
                    // Rolling up leaves a smaller triangle of the same shape, with its clew higher up.
                    float scale = Mathf.Sqrt(rigging.HeadsailHoist);
                    foot *= scale;
                    bottom = luff * 0.35f * (1f - scale);
                    top = bottom + luff * scale;
                }
                Vector3 tack = Vector3.Lerp(ForestayBottom, ForestayTop, bottom);
                Vector3 head = Vector3.Lerp(ForestayBottom, ForestayTop, top);
                Vector3 clew = tack + Vector3.up * 0.5f + Quaternion.Euler(0f, headsail.AngleDeg, 0f) * new Vector3(0f, 0f, -foot);
                Shape(headsail, tack, head, clew, camber, wind);
                HeadsailClew = clew;
                HeadsailHead = head;
                PlaceTelltales(headsail, physicsEngine.Headsail);
            }
        }

        private void Follow(Sail sail, SailTrimState trim)
        {
            // Smooths the steps of the physics.
            sail.AngleDeg = Mathf.Lerp(sail.AngleDeg, trim.AngleDeg, 1f - Mathf.Exp(-25f * Time.deltaTime));
            sail.Fill = Mathf.MoveTowards(sail.Fill, trim.Fill, 2.5f * Time.deltaTime);
            // The wind always pushes the belly to leeward, also when the sail is held to windward.
            sail.BellySide = Mathf.MoveTowards(sail.BellySide, physicsEngine.LeewardSide, 4f * Time.deltaTime);
        }

        /// <summary>The bellies are a little deeper than real ones, so that they show on a television.</summary>
        private static void GetHeadsailShape(SailSelection sail, out float luff, out float foot, out float camber)
        {
            (luff, foot, camber) = sail switch
            {
                SailSelection.Jib => (0.9f, 3.7f, 0.15f),
                SailSelection.GennakerSpinnaker => (1f, 6.5f, 0.27f),
                SailSelection.StormJib => (0.42f, 2.2f, 0.07f),
                _ => (1f, 5f, 0.19f)
            };
        }

        private static void Show(Sail sail, bool visible)
        {
            sail.Renderer.enabled = visible;
            foreach (LineRenderer telltale in sail.Telltales) telltale.enabled = visible;
        }

        private Sail CreateSail(string sailName)
        {
            var sailObject = new GameObject(sailName, typeof(MeshFilter), typeof(MeshRenderer));
            sailObject.transform.SetParent(transform, false);
            var sailRenderer = sailObject.GetComponent<MeshRenderer>();
            sailRenderer.sharedMaterial = sailMaterial;

            // Each side has its own vertices, so that both are lit correctly.
            var triangles = new int[ChordSteps * HeightSteps * 12];
            int t = 0;
            for (int h = 0; h < HeightSteps; h++)
            {
                for (int c = 0; c < ChordSteps; c++)
                {
                    int a = h * (ChordSteps + 1) + c, b = a + 1, d = a + ChordSteps + 1, e = d + 1;
                    foreach (int i in new[] { a, d, b, b, d, e }) triangles[t++] = i;
                    foreach (int i in new[] { a, b, d, b, e, d }) triangles[t++] = i + SideVertexCount;
                }
            }

            var mesh = new Mesh { name = sailName };
            mesh.MarkDynamic();
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            sailObject.GetComponent<MeshFilter>().sharedMesh = mesh;

            var telltales = new LineRenderer[TelltaleRows.Length * 2];
            for (int i = 0; i < telltales.Length; i++) telltales[i] = CreateTelltale(sailObject.transform, port: i % 2 == 0);
            return new Sail { Mesh = mesh, Renderer = sailRenderer, Telltales = telltales };
        }

        private LineRenderer CreateTelltale(Transform parent, bool port)
        {
            var telltale = new GameObject(port ? "Telltale port" : "Telltale starboard").AddComponent<LineRenderer>();
            telltale.transform.SetParent(parent, false);
            telltale.useWorldSpace = false;
            telltale.positionCount = TelltalePoints;
            telltale.widthMultiplier = 0.07f;
            telltale.sharedMaterial = telltaleMaterial;
            telltale.generateLightingData = true;
            telltale.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var properties = new MaterialPropertyBlock();
            properties.SetColor("_Color", port ? new Color(0.9f, 0.1f, 0.1f) : new Color(0f, 0.6f, 0.2f));
            telltale.SetPropertyBlock(properties);
            return telltale;
        }

        /// <summary>The forestay, or the rolled-up part of the genoa around it.</summary>
        private Transform CreateForestay()
        {
            GameObject stay = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            stay.name = "Forestay";
            Collider unwanted = stay.GetComponent<Collider>();
            if (unwanted != null)
            {
                unwanted.enabled = false;
                Destroy(unwanted);
            }
            stay.transform.SetParent(transform, false);
            stay.transform.localPosition = (ForestayBottom + ForestayTop) * 0.5f;
            stay.transform.localRotation = Quaternion.FromToRotation(Vector3.up, ForestayTop - ForestayBottom);
            stay.transform.localScale = new Vector3(0.04f, Vector3.Distance(ForestayBottom, ForestayTop) * 0.5f, 0.04f);
            stay.GetComponent<Renderer>().sharedMaterial = sailMaterial;
            return stay.transform;
        }

        private void Shape(Sail sail, Vector3 tack, Vector3 head, Vector3 clew, float camber, float windKnots)
        {
            Vector3 port = Quaternion.Euler(0f, sail.AngleDeg, 0f) * Vector3.left;
            float pressure = Mathf.Clamp01(windKnots / FullPressureKnots);
            float belly = camber * sail.BellySide * sail.Fill * Mathf.Lerp(0.35f, 1f, pressure);
            float flog = 0.13f * (1f - sail.Fill) * pressure;

            int i = 0;
            for (int h = 0; h <= HeightSteps; h++)
            {
                float height = (float)h / HeightSteps;
                Vector3 luff = Vector3.Lerp(tack, head, height);
                Vector3 leech = Vector3.Lerp(clew, head, height);
                float chord = Vector3.Distance(luff, leech);
                for (int c = 0; c <= ChordSteps; c++, i++)
                {
                    float along = (float)c / ChordSteps;
                    // Waves run from the luff to the leech and grow on the way, but the clew is held by the sheet.
                    float held = Mathf.Lerp(1f - along * along, 1f, Mathf.Clamp01(height * 4f));
                    float bulge = belly * Mathf.Sin(Mathf.PI * Mathf.Pow(along, 0.75f)) +
                                  flog * held * along * (Mathf.Sin(along * 9f - flapTime + height * 4f) +
                                                         0.4f * Mathf.Sin(along * 17f - flapTime * 1.7f - height * 7f));
                    vertices[i] = Vector3.Lerp(luff, leech, along) + port * (bulge * chord);
                    vertices[i + SideVertexCount] = vertices[i];
                }
            }

            sail.Mesh.vertices = vertices;
            sail.Mesh.RecalculateNormals();
            sail.Mesh.RecalculateBounds();
        }

        /// <summary>Uses the vertices that Shape has just written for the same sail.</summary>
        private void PlaceTelltales(Sail sail, SailTrimState trim)
        {
            Vector3 port = Quaternion.Euler(0f, sail.AngleDeg, 0f) * Vector3.left;
            for (int i = 0; i < sail.Telltales.Length; i++)
            {
                bool onPort = i % 2 == 0;
                int start = TelltaleRows[i / 2] * (ChordSteps + 1) + 1;
                Vector3 side = onPort ? port : -port;
                Vector3 aft = (vertices[start + 2] - vertices[start]).normalized;
                bool onLeeward = onPort == physicsEngine.LeewardSide > 0;
                float flutter = trim.Backed ? 1f : onLeeward ? trim.LeewardFlutter : trim.WindwardFlutter;

                Vector3 point = vertices[start] + side * 0.05f;
                line[0] = point;
                for (int p = 1; p < TelltalePoints; p++)
                {
                    // Steady air holds a telltale flat along the sail, and disturbed air makes it droop and twirl.
                    float phase = flapTime * 1.3f - p * 1.4f + i * 2f;
                    Vector3 twirl = Vector3.up * (Mathf.Sin(phase) - 0.5f) + side * (0.5f + 0.5f * Mathf.Cos(phase * 0.8f));
                    point += Vector3.Lerp(aft, (aft * 0.35f + twirl).normalized, flutter) * (TelltaleMeters / (TelltalePoints - 1));
                    line[p] = point;
                }
                sail.Telltales[i].SetPositions(line);
            }
        }
    }
}
