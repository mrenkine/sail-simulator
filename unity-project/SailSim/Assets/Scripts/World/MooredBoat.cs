using SailSim.Boat;
using UnityEngine;

namespace SailSim.World
{
    /// <summary>Simple boats to fill the berths: they are only seen in passing, so they have few faces.</summary>
    public static class MooredBoat
    {
        private static readonly Color32[] Hulls =
        {
            new(236, 238, 240, 255), new(236, 238, 240, 255), new(228, 230, 228, 255), new(28, 44, 84, 255), new(120, 26, 30, 255), new(204, 214, 220, 255)
        };
        private static readonly Color32[] Covers =
        {
            new(30, 58, 112, 255), new(24, 34, 60, 255), new(120, 28, 34, 255), new(40, 92, 82, 255), new(186, 176, 152, 255)
        };
        private static readonly Color32 White = new(232, 234, 236, 255), Glass = new(26, 30, 36, 255), Metal = new(178, 184, 190, 255);
        // From the stern to the bow: place along the length and share of the greatest beam.
        private static readonly Vector2[] Shape =
        {
            new(-0.5f, 0.78f), new(-0.25f, 0.95f), new(0f, 1f), new(0.22f, 0.82f), new(0.39f, 0.42f), new(0.5f, 0.03f)
        };

        /// <summary>Adds one with its bow along z, with or without a mast, or either, and with the usual beam if none is given. Returns half its beam.</summary>
        public static float Add(PartsMesh mesh, float length, System.Random random, bool? sailing = null, float? beam = null)
        {
            Color32 Pick(Color32[] from) => from[random.Next(from.Length)];
            bool sails = random.NextDouble() < 0.6;
            sails = sailing ?? sails;
            float halfBeam = beam * 0.5f ?? length * (sails ? 0.16f : 0.17f);
            float side = sails ? 0.55f + length * 0.045f : 0.6f + length * 0.055f;
            mesh.Detail = new Vector4(0f, 0f, 0f, 0.1f + 6f * (float)random.NextDouble());
            Color32 hull = Pick(Hulls), cover = Pick(Covers);
            Hull(mesh, length, halfBeam, side, hull);

            if (sails)
            {
                mesh.Color = White;
                mesh.Box(new Vector3(-halfBeam * 0.55f, side, -length * 0.08f), new Vector3(halfBeam * 0.55f, side + 0.42f, length * 0.2f));
                mesh.Color = Glass;
                mesh.Box(new Vector3(-halfBeam * 0.56f, side + 0.14f, -length * 0.04f), new Vector3(halfBeam * 0.56f, side + 0.3f, length * 0.16f));
                mesh.Color = cover;
                mesh.Box(new Vector3(-halfBeam * 0.6f, side + 0.35f, -length * 0.17f), new Vector3(halfBeam * 0.6f, side + 0.95f, -length * 0.08f));
                // Mast, spreaders, boom with the covered mainsail, and the rolled headsail.
                float mast = length * 1.25f + side, at = length * 0.08f;
                mesh.Color = Metal;
                mesh.Tube(new Vector3(0f, side, at), new Vector3(0f, mast, at), 0.075f, 4);
                mesh.Tube(new Vector3(-halfBeam * 0.6f, mast * 0.55f, at), new Vector3(halfBeam * 0.6f, mast * 0.55f, at), 0.035f, 3);
                foreach (float x in new[] { -1f, 1f })
                    mesh.Tube(new Vector3(x * halfBeam * 0.92f, side, at - 0.1f), new Vector3(x * halfBeam * 0.6f, mast * 0.55f, at), 0.014f, 3);
                mesh.Tube(new Vector3(0f, side + 0.2f, -length * 0.49f), new Vector3(0f, mast, at), 0.014f, 3);
                mesh.Color = cover;
                mesh.Tube(new Vector3(0f, side + 1.1f, at - 0.1f), new Vector3(0f, side + 1.1f, at - length * 0.38f), 0.16f, 5);
                if (random.NextDouble() < 0.7) mesh.Color = White;
                mesh.Tube(new Vector3(0f, side + 0.3f, length * 0.48f), new Vector3(0f, mast * 0.93f, at + 0.12f), 0.07f, 4);
            }
            else
            {
                float roof = side + 1.25f;
                mesh.Color = White;
                mesh.Box(new Vector3(-halfBeam * 0.68f, side, -length * 0.16f), new Vector3(halfBeam * 0.68f, side + 0.55f, length * 0.24f));
                mesh.Color = Glass;
                mesh.Box(new Vector3(-halfBeam * 0.62f, side + 0.55f, -length * 0.13f), new Vector3(halfBeam * 0.62f, roof, length * 0.14f));
                mesh.Color = White;
                mesh.Box(new Vector3(-halfBeam * 0.7f, roof, -length * 0.24f), new Vector3(halfBeam * 0.7f, roof + 0.1f, length * 0.14f));
                if (length > 9.5f)
                {
                    mesh.Box(new Vector3(-halfBeam * 0.55f, roof + 0.1f, -length * 0.1f), new Vector3(halfBeam * 0.55f, roof + 0.55f, length * 0.06f));
                    mesh.Color = Metal;
                    mesh.Box(new Vector3(-halfBeam * 0.55f, roof + 1f, -length * 0.13f), new Vector3(halfBeam * 0.55f, roof + 1.1f, -length * 0.1f));
                    foreach (float x in new[] { -0.55f, 0.55f })
                        mesh.Tube(new Vector3(x * halfBeam, roof, -length * 0.11f), new Vector3(x * halfBeam, roof + 1f, -length * 0.11f), 0.04f, 3);
                }
                else
                {
                    mesh.Color = new Color32(34, 36, 40, 255);
                    mesh.Box(new Vector3(-0.22f, side - 0.5f, -length * 0.55f), new Vector3(0.22f, side + 0.45f, -length * 0.5f));
                }
            }
            mesh.Detail = Vector4.zero;
            return halfBeam;
        }

        public static void Hull(PartsMesh mesh, float length, float halfBeam, float side, Color32 color)
        {
            Vector3[] Row(float x, float height, float share)
            {
                var row = new Vector3[Shape.Length];
                for (int i = 0; i < row.Length; i++)
                {
                    // The bow is higher and leans forward.
                    float bow = Mathf.Clamp01(Shape[i].x * 2f);
                    row[i] = new Vector3(
                        x * halfBeam * Shape[i].y * share, height * (1f + 0.22f * bow * bow),
                        Shape[i].x * length * (height > 0.2f ? 1f : 1f - 0.07f * bow));
                }
                return row;
            }

            foreach (float x in new[] { -1f, 1f })
            {
                mesh.Color = new Color32(40, 48, 70, 255);
                mesh.Surface(new[] { Row(x, -0.5f, 0.6f), Row(x, 0.12f, 0.92f) }, x < 0f);
                mesh.Color = color;
                mesh.Surface(new[] { Row(x, 0.12f, 0.92f), Row(x, side, 1f) }, x < 0f);
            }
            Vector3[] port = Row(-1f, side, 1f), starboard = Row(1f, side, 1f), low = Row(-1f, -0.5f, 0.6f), lowOther = Row(1f, -0.5f, 0.6f);
            mesh.Quad(low[0], port[0], starboard[0], lowOther[0]);
            mesh.Color = new Color32(206, 200, 186, 255);
            mesh.Surface(new[] { port, starboard }, true);
        }
    }
}
