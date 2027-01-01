using System.IO;
using System.Linq;
using Newtonsoft.Json;
using NUnit.Framework;
using SailSim.Core;
using SailSim.World;
using UnityEngine;

namespace SailSim.Tests.EditMode
{
    /// <summary>Checks the data files that the game ships, which can be edited by hand or rebuilt by the tools.</summary>
    public sealed class ShippedDataTests
    {
        private static T Load<T>(string path) =>
            JsonConvert.DeserializeObject<T>(File.ReadAllText(Path.Combine(Application.dataPath, path)));

        [Test]
        public void Polar_IsCompleteAndSailsInEveryWind()
        {
            var polar = Load<PolarDataset>("Data/Polars/monohull_34ft_polars.json");
            CollectionAssert.IsOrdered(polar.trueWindSpeedsKnots);
            CollectionAssert.IsOrdered(polar.trueWindAnglesDeg);
            Assert.AreEqual(polar.trueWindAnglesDeg.Length, polar.boatSpeedKnotsMatrix.Length);
            for (int a = 0; a < polar.trueWindAnglesDeg.Length; a++)
            {
                float[] speeds = polar.boatSpeedKnotsMatrix[a];
                Assert.AreEqual(polar.trueWindSpeedsKnots.Length, speeds.Length);
                CollectionAssert.IsOrdered(speeds, "More wind never makes the boat slower.");
                if (polar.trueWindAnglesDeg[a] < 35f) continue;
                Assert.Greater(speeds[0], 0f, $"Should sail at {polar.trueWindAnglesDeg[a]} degrees in light wind.");
            }
        }

        [TestCase("StreamingAssets/Bathymetry/torredembarra_bathymetry.json")]
        public void Chart_HasEveryDepth(string path) => AssertFull(Load<BathymetryDataset>(path).grid);

        [TestCase("StreamingAssets/Harbour/torredembarra_hills.json")]
        public void Hills_HaveEveryHeight(string path) => AssertFull(Load<BathymetryGridData>(path));

        private static void AssertFull(BathymetryGridData grid)
        {
            Assert.Greater(grid.cellSizeMeters, 0f);
            Assert.AreEqual(grid.rows, grid.depthsMeters.Length);
            Assert.IsTrue(grid.depthsMeters.All(row => row.Length == grid.columns));
        }

        [Test]
        public void Harbour_MatchesTheChartAndHasABerth()
        {
            var harbour = Load<HarbourData>("StreamingAssets/Harbour/torredembarra_harbour.json");
            BathymetryGridData chart = Load<BathymetryDataset>("StreamingAssets/Bathymetry/torredembarra_bathymetry.json").grid;
            Assert.AreEqual(chart.rows, harbour.ground.rows.Length);
            Assert.IsTrue(harbour.ground.rows.All(row => row.Length == chart.columns));
            Assert.IsTrue(harbour.shelter.rows.All(row => row.Length == harbour.shelter.rows[0].Length && row.All(c => c is >= 'A' and <= 'Z')));
            Assert.Greater(harbour.pontoons.Length, 0);
            foreach (float[] line in harbour.pontoons.Concat(harbour.jetties))
                Assert.Greater(Vector2.Distance(new Vector2(line[0], line[1]), new Vector2(line[2], line[3])), 1f);
        }

        [Test]
        public void Seamarks_AllFlash()
        {
            var marks = Load<SeamarkDataset>("StreamingAssets/Seamarks/torredembarra_seamarks.json").marks;
            Assert.Greater(marks.Count, 0);
            foreach (SeamarkData mark in marks)
            {
                Assert.AreEqual(0, mark.lightSequenceSeconds.Length % 2, $"{mark.name} should alternate on and off.");
                Assert.IsTrue(mark.IsLit(0f), mark.name);
            }
        }
    }
}
