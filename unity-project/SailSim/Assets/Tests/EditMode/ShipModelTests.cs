using NUnit.Framework;
using SailSim.Boat;
using SailSim.World;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SailSim.Tests.EditMode
{
    public sealed class ShipModelTests
    {
        [Test]
        public void EveryKind_HasTheSizeOfTheShip([Values] ShipKind kind, [Values(6f, 15f, 30f, 200f)] float length)
        {
            float beam = Mathf.Max(2f, length * 0.16f);
            var parts = new PartsMesh();
            ShipModel.Add(parts, kind, length, beam, 224000001);
            Mesh mesh = parts.Build("Ship");
            try
            {
                Assert.AreEqual(length, mesh.bounds.size.z, length * 0.12f);
                Assert.That(mesh.bounds.size.x, Is.InRange(beam * 0.7f, beam * 1.3f + 0.3f));
                Assert.Less(mesh.triangles.Length / 3, 4000, "Many can be in sight.");
                Assert.AreEqual(mesh.vertexCount, mesh.colors32.Length);
            }
            finally
            {
                Object.DestroyImmediate(mesh);
            }
        }
    }
}
