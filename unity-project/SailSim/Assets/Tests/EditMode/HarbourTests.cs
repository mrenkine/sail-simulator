using NUnit.Framework;
using SailSim.Boat;
using SailSim.Environment;
using SailSim.World;
using UnityEngine;

namespace SailSim.Tests.EditMode
{
    public sealed class HarbourTests
    {
        [Test]
        public void Shelter_FadesBetweenPointsAndIsOpenOutside()
        {
            var shelter = new ShelterMap(new Vector2(100f, 200f), 10f, new[] { "AZ", "AZ" });
            Assert.AreEqual(0f, shelter.Sample(new Vector2(100f, 205f)), 0.01f);
            Assert.AreEqual(0.5f, shelter.Sample(new Vector2(105f, 205f)), 0.01f);
            Assert.AreEqual(1f, shelter.Sample(new Vector2(110f, 205f)), 0.01f);
            Assert.AreEqual(1f, shelter.Sample(new Vector2(95f, 205f)), 0.01f);
        }

        [Test]
        public void Obstacle_PushesOutThroughTheNearestSide()
        {
            var pontoon = new Obstacle(Vector2.zero, Vector2.up, 50f, 1f);
            Assert.IsTrue(pontoon.Contains(new Vector2(0.8f, 10f), out Vector2 wayOut, out float depth));
            Assert.AreEqual(1f, wayOut.x, 0.001f);
            Assert.AreEqual(0.2f, depth, 0.001f);
            Assert.IsTrue(pontoon.Contains(new Vector2(0f, -49.9f), out wayOut, out _));
            Assert.AreEqual(-1f, wayOut.y, 0.001f);
            Assert.IsFalse(pontoon.Contains(new Vector2(1.5f, 0f), out _, out _));
        }

        [Test]
        public void Triangulate_CoversAnOutlineWithAnInwardCorner()
        {
            var ring = new Vector2[] { new(0f, 0f), new(4f, 0f), new(4f, 2f), new(2f, 2f), new(2f, 4f), new(0f, 4f) };
            float area = 0f;
            foreach ((int a, int b, int c) in TownModels.Triangulate(ring))
            {
                Vector2 p = ring[b] - ring[a], q = ring[c] - ring[a];
                float piece = (p.x * q.y - p.y * q.x) * 0.5f;
                Assert.Greater(piece, 0f);
                area += piece;
            }
            Assert.AreEqual(12f, area, 0.001f);
        }

        [Test]
        public void PartsMesh_GivesEachShapeItsPlaceAndColour()
        {
            var parts = new PartsMesh { Color = Color.red };
            parts.Box(Vector3.zero, Vector3.one);
            parts.Color = Color.green;
            parts.Place = Matrix4x4.Translate(Vector3.right * 10f);
            parts.Box(Vector3.zero, Vector3.one);
            Mesh mesh = parts.Build("Test");
            Assert.AreEqual(new Color32(255, 0, 0, 255), mesh.colors32[0]);
            Assert.AreEqual(new Color32(0, 255, 0, 255), mesh.colors32[^1]);
            Assert.LessOrEqual(mesh.vertices[0].x, 1f);
            Assert.GreaterOrEqual(mesh.vertices[^1].x, 10f);
            Object.DestroyImmediate(mesh);
        }
    }
}
