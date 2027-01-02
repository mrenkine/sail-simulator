using NUnit.Framework;
using SailSim.Boat;
using SailSim.World;
using UnityEngine;

namespace SailSim.Tests.EditMode
{
    public sealed class MooredBoatTests
    {
        [Test]
        public void Hull_ShowsItsDeckFromAboveAndItsSidesFromOutside()
        {
            var parts = new PartsMesh();
            MooredBoat.Hull(parts, 10f, 1.6f, 1f, new Color32(255, 255, 255, 255));
            Mesh mesh = parts.Build("Hull");
            Vector3[] corners = mesh.vertices;
            int[] triangles = mesh.triangles;
            float deck = 0f, port = 0f, starboard = 0f;
            for (int i = 0; i < triangles.Length; i += 3)
            {
                Vector3 a = corners[triangles[i]], b = corners[triangles[i + 1]], c = corners[triangles[i + 2]];
                Vector3 front = Vector3.Cross(b - a, c - a) * 0.5f;
                Vector3 middle = (a + b + c) / 3f;
                if (Mathf.Min(a.y, Mathf.Min(b.y, c.y)) > 0.9f) deck += front.y;
                else if (middle.x < -0.5f && a.x < 0f && b.x < 0f && c.x < 0f) port += front.x;
                else if (middle.x > 0.5f && a.x > 0f && b.x > 0f && c.x > 0f) starboard += front.x;
            }
            Object.DestroyImmediate(mesh);
            Assert.Greater(deck, 15f);
            Assert.Less(port, -5f);
            Assert.Greater(starboard, 5f);
        }
    }
}
