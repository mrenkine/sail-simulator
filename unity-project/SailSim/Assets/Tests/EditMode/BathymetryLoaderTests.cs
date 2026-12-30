using NUnit.Framework;
using SailSim.World;
using UnityEngine;

namespace SailSim.Tests.EditMode
{
    public sealed class BathymetryLoaderTests
    {
        private GameObject testObject;
        private BathymetryLoader bathymetryLoader;

        [SetUp]
        public void SetUp()
        {
            testObject = new GameObject("BathymetryLoaderTestObject");
            bathymetryLoader = testObject.AddComponent<BathymetryLoader>();
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(testObject);

        [Test]
        public void LoadBathymetry_ValidNestedArrayJson_DoesNotThrow()
        {
            const string sampleJson = @"{
                ""dataset_id"": ""port_de_torredembarra_bathymetry_sample"",
                ""version"": ""0.1.0"",
                ""grid"": {
                    ""origin_xz"": [-500.0, -500.0],
                    ""cell_size_meters"": 50.0,
                    ""columns"": 2,
                    ""rows"": 2,
                    ""depths_meters"": [[1.8, 2.5], [2.2, 3.6]]
                }
            }";
            Assert.DoesNotThrow(() => bathymetryLoader.LoadBathymetry(sampleJson));
        }

        [Test]
        public void HasDraftClearance_DefaultDepth_ReturnsExpectedResult()
        {
            Assert.IsTrue(bathymetryLoader.HasDraftClearance(Vector2.zero, 1.95f, 0.5f));
            Assert.IsFalse(bathymetryLoader.HasDraftClearance(Vector2.zero, 12.0f, 0.5f));
        }

        [TestCase(0f, 0f, 2f, TestName = "Depth_AtGridPoint")]
        [TestCase(5f, 0f, 3f, TestName = "Depth_BetweenColumns")]
        [TestCase(0f, 5f, 4f, TestName = "Depth_BetweenRows")]
        [TestCase(10f, 10f, 0.5f, TestName = "Depth_OnHazard")]
        [TestCase(500f, 0f, 12f, TestName = "Depth_OutsideGrid_UsesDefault")]
        public void SampleDepthMeters_ReadsGridAndHazards(float x, float z, float expected)
        {
            bathymetryLoader.LoadBathymetry(@"{
                ""grid"": { ""origin_xz"": [0, 0], ""cell_size_meters"": 10, ""columns"": 2, ""rows"": 2,
                            ""depths_meters"": [[2, 4], [6, 8]] },
                ""hazards"": [{ ""id"": ""rock"", ""position_xz"": [10, 10], ""radius_meters"": 1, ""depth_meters"": 0.5 }]
            }");
            Assert.AreEqual(expected, bathymetryLoader.SampleDepthMeters(new Vector2(x, z)), 0.001f);
        }
    }
}
