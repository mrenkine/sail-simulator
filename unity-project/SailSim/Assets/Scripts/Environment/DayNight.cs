using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace SailSim.Environment
{
    /// <summary>Lights the scene for the hour and the clouds: sun, moon, stars, sky and reflections.</summary>
    public sealed class DayNight : MonoBehaviour
    {
        private const int StarCount = 700;
        private const float StarDistance = 11000f;

        private static readonly int NightLightsId = Shader.PropertyToID("_NightLights");

        [SerializeField] private WeatherProvider weatherProvider;
        [SerializeField] private Light sun;
        [SerializeField] private Material skyMaterial;
        [SerializeField] private Material starMaterial;

        private Material sky;
        private Light moon;
        private ReflectionProbe reflections;
        private Mesh starMesh;
        private Renderer stars;
        private MaterialPropertyBlock starColor;
        private int dayOfYear;
        private float shownHour = -1f;
        private float shownClouds = -1f;
        private float reflectedHour = -1f;
        private float reflectedClouds = -1f;
        // The sun moves a tenth of a degree in the first one. Reflections are slow to draw, so they wait longer.
        private const float HourStep = 0.006f, ReflectionHourStep = 0.03f;

        public float SunElevationDeg { get; private set; } = 45f;
        /// <summary>Boats must show their lights from sunset to sunrise.</summary>
        public bool IsNight => SunElevationDeg < 0f;

        private void Awake()
        {
            dayOfYear = DateTime.Now.DayOfYear;
            sky = new Material(skyMaterial);
            RenderSettings.skybox = sky;
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;

            moon = new GameObject("Moon").AddComponent<Light>();
            moon.transform.SetParent(transform, false);
            moon.transform.rotation = Quaternion.Euler(42f, -35f, 0f);
            moon.type = LightType.Directional;
            moon.color = new Color(0.62f, 0.74f, 1f);
            moon.shadows = LightShadows.Soft;

            reflections = new GameObject("Sky reflections").AddComponent<ReflectionProbe>();
            reflections.transform.SetParent(transform, false);
            reflections.mode = ReflectionProbeMode.Realtime;
            reflections.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            reflections.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            reflections.clearFlags = ReflectionProbeClearFlags.Skybox;
            reflections.cullingMask = 0;
            reflections.resolution = 64;
            reflections.size = Vector3.one * 20000f;

            stars = CreateStars();
            starColor = new MaterialPropertyBlock();
        }

        private void OnDestroy()
        {
            Destroy(sky);
            Destroy(starMesh);
        }

        private void LateUpdate()
        {
            Camera view = Camera.main;
            if (view != null) stars.transform.position = view.transform.position;

            MarineWeatherSnapshot weather = weatherProvider.ActiveSnapshot;
            if (Mathf.Abs(weather.localHourOfDay - shownHour) < HourStep &&
                Mathf.Approximately(weather.cloudCoverNormalized, shownClouds)) return;
            shownHour = weather.localHourOfDay;
            shownClouds = weather.cloudCoverNormalized;
            Show(shownHour, shownClouds);
        }

        private void Show(float hour, float clouds)
        {
            Vector3 toSun = SunPosition.Direction(hour, dayOfYear);
            SunElevationDeg = SunPosition.ElevationDeg(toSun);
            float height = SunElevationDeg;
            float day = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-11f, 12f, height));
            float dark = 1f - Mathf.InverseLerp(-10f, -2f, height);

            Shader.SetGlobalFloat(NightLightsId, Mathf.InverseLerp(1f, -4f, height));
            sun.transform.rotation = Quaternion.LookRotation(-toSun);
            sun.intensity = Mathf.InverseLerp(-1f, 14f, height) * 1.05f * (1f - 0.7f * clouds);
            sun.color = Color.Lerp(new Color(1f, 0.5f, 0.24f), new Color(1f, 0.96f, 0.87f), Mathf.InverseLerp(0f, 22f, height));
            sun.shadowStrength = 1f - 0.6f * clouds;
            moon.intensity = 0.38f * dark * (1f - 0.7f * clouds);
            moon.enabled = dark > 0f;

            float light = Mathf.InverseLerp(-9f, 12f, height);
            var overcast = Color.Lerp(new Color(0.03f, 0.035f, 0.045f), new Color(0.66f, 0.69f, 0.72f), light);
            Color zenith = Blend(height, new Color(0.012f, 0.022f, 0.06f), new Color(0.13f, 0.19f, 0.38f), new Color(0.17f, 0.37f, 0.69f));
            Color horizon = Blend(height, new Color(0.035f, 0.055f, 0.12f), new Color(0.72f, 0.46f, 0.36f), new Color(0.7f, 0.82f, 0.92f));
            float grey = Mathf.SmoothStep(0f, 1f, clouds) * 0.95f;
            horizon = Color.Lerp(horizon, overcast, grey);
            sky.SetColor("_Zenith", Color.Lerp(zenith, overcast * 0.82f, grey));
            sky.SetColor("_Horizon", horizon);
            sky.SetColor("_Ground", horizon * 0.5f);
            sky.SetColor("_Glow", Blend(height, Color.black, new Color(0.75f, 0.3f, 0.08f), new Color(0.3f, 0.27f, 0.2f)) * (1f - grey));
            sky.SetColor("_Disk", sun.color * (1f - Mathf.InverseLerp(0.5f, 0.9f, clouds)));
            sky.SetVector("_SunDirection", toSun);
            // A covered sky is already grey, and the clouds only give it some relief.
            Color lightCloud = Blend(height, new Color(0.05f, 0.06f, 0.09f), new Color(0.95f, 0.6f, 0.45f), new Color(0.97f, 0.98f, 1f));
            Color darkCloud = Blend(height, new Color(0.02f, 0.025f, 0.04f), new Color(0.3f, 0.25f, 0.32f), new Color(0.6f, 0.66f, 0.74f));
            sky.SetFloat("_CloudCover", clouds);
            sky.SetColor("_CloudLight", Color.Lerp(lightCloud, overcast * 1.1f, grey));
            sky.SetColor("_CloudShade", Color.Lerp(darkCloud, overcast * 0.78f, grey));

            RenderSettings.ambientSkyColor = Color.Lerp(new Color(0.1f, 0.13f, 0.21f), new Color(0.5f, 0.58f, 0.68f), day);
            RenderSettings.ambientEquatorColor = Color.Lerp(new Color(0.08f, 0.1f, 0.16f), new Color(0.46f, 0.5f, 0.54f), day);
            RenderSettings.ambientGroundColor = Color.Lerp(new Color(0.02f, 0.03f, 0.045f), new Color(0.2f, 0.27f, 0.32f), day);

            float starlight = dark * (1f - clouds);
            stars.enabled = starlight > 0.05f;
            starColor.SetColor("_Color", Color.white * starlight);
            stars.SetPropertyBlock(starColor);

            // Renews what the water reflects.
            if (Mathf.Abs(hour - reflectedHour) < ReflectionHourStep && Mathf.Approximately(clouds, reflectedClouds)) return;
            reflectedHour = hour;
            reflectedClouds = clouds;
            reflections.RenderProbe();
        }

        /// <summary>Goes from the night colour through the one at sunset to the day colour.</summary>
        private static Color Blend(float sunHeight, Color night, Color sunset, Color day) => sunHeight < -2f
            ? Color.Lerp(night, sunset, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-13f, -2f, sunHeight)))
            : Color.Lerp(sunset, day, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-2f, 14f, sunHeight)));

        private Renderer CreateStars()
        {
            var random = new System.Random(34);
            var vertices = new Vector3[StarCount * 4];
            var triangles = new int[StarCount * 6];
            for (int s = 0; s < StarCount; s++)
            {
                float up = 0.03f + 0.97f * (float)random.NextDouble();
                float around = (float)random.NextDouble() * Mathf.PI * 2f;
                float flat = Mathf.Sqrt(1f - up * up);
                var direction = new Vector3(Mathf.Cos(around) * flat, up, Mathf.Sin(around) * flat);
                // Few bright stars and many faint ones.
                float size = 0.9f + 1.9f * Mathf.Pow((float)random.NextDouble(), 5f);
                size *= StarDistance / 1800f;
                Vector3 right = Vector3.Cross(Vector3.up, direction).normalized * size;
                Vector3 above = Vector3.Cross(direction, right);
                Vector3 centre = direction * StarDistance;
                int v = s * 4, t = s * 6;
                vertices[v] = centre - right;
                vertices[v + 1] = centre + above;
                vertices[v + 2] = centre + right;
                vertices[v + 3] = centre - above;
                triangles[t] = v;
                triangles[t + 1] = v + 1;
                triangles[t + 2] = v + 2;
                triangles[t + 3] = v;
                triangles[t + 4] = v + 2;
                triangles[t + 5] = v + 3;
            }

            starMesh = new Mesh { name = "Stars", vertices = vertices, triangles = triangles };
            starMesh.RecalculateBounds();
            var sphere = new GameObject("Stars");
            sphere.transform.SetParent(transform, false);
            sphere.AddComponent<MeshFilter>().sharedMesh = starMesh;
            var starRenderer = sphere.AddComponent<MeshRenderer>();
            starRenderer.sharedMaterial = starMaterial;
            starRenderer.shadowCastingMode = ShadowCastingMode.Off;
            return starRenderer;
        }
    }
}
