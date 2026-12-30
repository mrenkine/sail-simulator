using SailSim.Core;
using UnityEngine;

namespace SailSim.Boat
{
    /// <summary>Draws the sails from their hoist, reefs and sheets, blown to leeward. It has no effect on the physics.</summary>
    public sealed class SailRigView : MonoBehaviour
    {
        private const int ChordSteps = 8;
        private const int HeightSteps = 10;
        private const int SideVertexCount = (ChordSteps + 1) * (HeightSteps + 1);
        private const float LuffingAngleDeg = 20f;

        private static readonly Vector3 Gooseneck = new(0f, 1.9f, 1f);
        private static readonly Vector3 ForestayBottom = new(0f, 0.9f, 4.9f);
        private static readonly Vector3 ForestayTop = new(0f, 12.8f, 1.1f);
        private const float MainLuffMeters = 11.2f;
        private const float BoomLengthMeters = 4.2f;

        [SerializeField] private RiggingController rigging;
        [SerializeField] private PhysicsEngine physicsEngine;
        [SerializeField] private Transform boom;
        [SerializeField] private Material sailMaterial;
        [SerializeField] private float swingDegPerSecond = 90f;

        private readonly Vector3[] vertices = new Vector3[SideVertexCount * 2];
        private Quaternion boomRestRotation;
        private Mesh mainsail;
        private Mesh headsail;
        private Renderer mainsailRenderer;
        private Renderer headsailRenderer;

        /// <summary>Positive when the boom is out to port.</summary>
        public float BoomAngleDeg { get; private set; }
        /// <summary>Positive when the headsail is out to port.</summary>
        public float HeadsailAngleDeg { get; private set; }

        private void Awake()
        {
            boomRestRotation = boom.localRotation;
            mainsail = CreateSail("Mainsail", out mainsailRenderer);
            headsail = CreateSail("Headsail", out headsailRenderer);
        }

        private void OnDestroy()
        {
            Destroy(mainsail);
            Destroy(headsail);
        }

        private void LateUpdate()
        {
            float wind = physicsEngine.ApparentWindAngleDeg;
            float step = swingDegPerSecond * Time.deltaTime;
            BoomAngleDeg = Mathf.MoveTowards(BoomAngleDeg, SheetedAngle(rigging.MainsailTrim, wind), step);
            HeadsailAngleDeg = Mathf.MoveTowards(HeadsailAngleDeg, SheetedAngle(rigging.HeadsailTrim, wind), step);

            Quaternion boomSwing = Quaternion.Euler(0f, BoomAngleDeg, 0f);
            boom.localPosition = Gooseneck + boomSwing * new Vector3(0f, 0f, -BoomLengthMeters * 0.5f);
            boom.localRotation = boomSwing * boomRestRotation;

            mainsailRenderer.enabled = rigging.MainsailHoist > 0.02f;
            if (mainsailRenderer.enabled)
            {
                // Scaling both edges by the square root keeps the drawn area equal to the reefed area.
                float reef = Mathf.Sqrt(SailAerodynamics.GetReefAreaMultiplier(rigging.ReefLevel));
                Vector3 clew = Gooseneck + boomSwing * new Vector3(0f, 0f, -BoomLengthMeters * reef);
                Vector3 head = Gooseneck + Vector3.up * (MainLuffMeters * reef * rigging.MainsailHoist);
                Shape(mainsail, Gooseneck, head, clew, 0.1f, BoomAngleDeg, wind);
            }

            headsailRenderer.enabled = rigging.HeadsailHoist > 0.02f;
            if (headsailRenderer.enabled)
            {
                GetHeadsailShape(rigging.SetHeadsail, out float luff, out float foot, out float camber);
                Vector3 clew = ForestayBottom + Vector3.up * 0.5f +
                               Quaternion.Euler(0f, HeadsailAngleDeg, 0f) * new Vector3(0f, 0f, -foot);
                Vector3 head = Vector3.Lerp(ForestayBottom, ForestayTop, luff * rigging.HeadsailHoist);
                Shape(headsail, ForestayBottom, head, clew, camber, HeadsailAngleDeg, wind);
            }
        }

        /// <summary>
        /// The sheet sets how far out a sail can go, and the wind blows it out to that limit or until it
        /// streams downwind. Positive is to port, for wind over the starboard side.
        /// </summary>
        public static float SheetedAngle(float trim, float apparentWindAngleDeg)
        {
            float limit = Mathf.Lerp(6f, 80f, trim);
            return Mathf.Clamp(apparentWindAngleDeg, -limit, limit);
        }

        private static void GetHeadsailShape(SailSelection sail, out float luff, out float foot, out float camber)
        {
            (luff, foot, camber) = sail switch
            {
                SailSelection.Jib => (0.9f, 3.7f, 0.1f),
                SailSelection.GennakerSpinnaker => (1f, 6.5f, 0.25f),
                SailSelection.StormJib => (0.42f, 2.2f, 0.06f),
                _ => (1f, 5f, 0.13f)
            };
        }

        private Mesh CreateSail(string sailName, out Renderer sailRenderer)
        {
            var sail = new GameObject(sailName, typeof(MeshFilter), typeof(MeshRenderer));
            sail.transform.SetParent(transform, false);
            sailRenderer = sail.GetComponent<MeshRenderer>();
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
            sail.GetComponent<MeshFilter>().sharedMesh = mesh;
            return mesh;
        }

        private void Shape(Mesh mesh, Vector3 tack, Vector3 head, Vector3 clew, float camber, float angleDeg, float wind)
        {
            Vector3 leeward = Quaternion.Euler(0f, angleDeg, 0f) * Vector3.left;
            // The belly flattens as the sail swings through the middle, and flaps when head to wind.
            float belly = camber * Mathf.Clamp(angleDeg / 5f, -1f, 1f);
            bool luffing = Mathf.Abs(wind) < LuffingAngleDeg;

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
                    float bulge = luffing
                        ? 0.06f * along * Mathf.Sin(along * 9f - Time.time * 14f + height * 3f)
                        : belly * Mathf.Sin(Mathf.PI * Mathf.Pow(along, 0.8f));
                    vertices[i] = Vector3.Lerp(luff, leech, along) + leeward * (bulge * chord);
                    vertices[i + SideVertexCount] = vertices[i];
                }
            }

            mesh.vertices = vertices;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }
    }
}
