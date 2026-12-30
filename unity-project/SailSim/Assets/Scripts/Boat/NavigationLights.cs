using SailSim.Environment;
using UnityEngine;

namespace SailSim.Boat
{
    /// <summary>
    /// The lights a boat this size must show at night. Each one is only seen from the side it shines to:
    /// red to port, green to starboard and white astern, a white light ahead under engine, and a single
    /// white light all round at anchor.
    /// </summary>
    public sealed class NavigationLights : MonoBehaviour
    {
        private const float SideSectorDeg = 112.5f;

        [SerializeField] private DayNight dayNight;
        [SerializeField] private RiggingController rigging;
        [SerializeField] private Anchor anchor;
        [SerializeField] private Material lampMaterial;

        private Renderer port, starboard, stern, steaming, anchorLight;

        private void Awake()
        {
            var white = new Color(1f, 0.98f, 0.9f);
            port = CreateLamp("Port light", new Vector3(-0.22f, 1.75f, 4.95f), new Color(1f, 0.12f, 0.08f));
            starboard = CreateLamp("Starboard light", new Vector3(0.22f, 1.75f, 4.95f), new Color(0.1f, 1f, 0.35f));
            stern = CreateLamp("Stern light", new Vector3(0f, 1.75f, -5.15f), white);
            steaming = CreateLamp("Steaming light", new Vector3(0f, 8.4f, 1.15f), white);
            anchorLight = CreateLamp("Anchor light", new Vector3(0f, 13.75f, 0.9f), white);
        }

        private void LateUpdate()
        {
            Camera view = Camera.main;
            bool night = dayNight.IsNight && view != null;
            bool anchored = anchor.State is AnchorState.Holding or AnchorState.Dragging;
            float bearing = 0f, size = 0.12f;
            if (night)
            {
                Vector3 toView = transform.InverseTransformPoint(view.transform.position);
                bearing = Mathf.Atan2(toView.x, toView.z) * Mathf.Rad2Deg;
                size = Mathf.Max(size, toView.magnitude * 0.006f);
            }

            bool underWay = night && !anchored;
            Show(port, underWay && IsVisible(bearing, -SideSectorDeg, 0f), size);
            Show(starboard, underWay && IsVisible(bearing, 0f, SideSectorDeg), size);
            Show(stern, underWay && Mathf.Abs(bearing) >= SideSectorDeg, size);
            Show(steaming, underWay && rigging.EngineEngaged && Mathf.Abs(bearing) <= SideSectorDeg, size);
            Show(anchorLight, night && anchored, size);
        }

        private static bool IsVisible(float bearingDeg, float fromDeg, float toDeg) => bearingDeg >= fromDeg && bearingDeg <= toDeg;

        private static void Show(Renderer lamp, bool on, float size)
        {
            lamp.enabled = on;
            lamp.transform.localScale = Vector3.one * size;
        }

        private Renderer CreateLamp(string lampName, Vector3 position, Color color)
        {
            GameObject lamp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            lamp.name = lampName;
            Collider unwanted = lamp.GetComponent<Collider>();
            if (unwanted != null)
            {
                unwanted.enabled = false;
                Destroy(unwanted);
            }
            lamp.transform.SetParent(transform, false);
            lamp.transform.localPosition = position;
            var lampRenderer = lamp.GetComponent<Renderer>();
            lampRenderer.sharedMaterial = lampMaterial;
            lampRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var properties = new MaterialPropertyBlock();
            properties.SetColor("_Color", color);
            lampRenderer.SetPropertyBlock(properties);
            return lampRenderer;
        }
    }
}
