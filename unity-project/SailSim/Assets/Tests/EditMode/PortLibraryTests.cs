using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Newtonsoft.Json;
using NUnit.Framework;
using SailSim.World;

namespace SailSim.Tests.EditMode
{
    public sealed class PortLibraryTests
    {
        private readonly Dictionary<PortFile, byte[]> contents = new();
        private string folder;

        [SetUp]
        public void SetUp()
        {
            folder = Path.Combine(Path.GetTempPath(), $"ports_{Guid.NewGuid():N}");
            PortLibrary.Folder = folder;
        }

        [TearDown]
        public void TearDown()
        {
            PortLibrary.Current = PortLibrary.Torredembarra;
            PortLibrary.Folder = null;
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }

        private PortInfo Port(string id = "roda", string version = "1")
        {
            var port = new PortInfo { id = id, name = "Roda", version = version, origin = new double[] { 370000, 4558000 }, startXZ = new[] { 10f, 20f } };
            foreach (PortFile file in Enum.GetValues(typeof(PortFile)))
            {
                contents[file] = Encoding.UTF8.GetBytes($"{{\"{file}\": \"{version}\"}}");
                port.files[PortInfo.NameOf(file)] = new PortFileInfo { sha256 = PortLibrary.Sha256(contents[file]), bytes = contents[file].Length };
            }
            return port;
        }

        [Test]
        public void Torredembarra_IsAlwaysThere()
        {
            Assert.AreEqual(1, PortLibrary.Installed().Count);
            Assert.AreEqual("torredembarra", PortLibrary.Current.id);
            StringAssert.EndsWith("torredembarra_hills.json", PortLibrary.PathOf(PortFile.Hills));
        }

        [Test]
        public void InstalledPort_IsFoundAndUsed()
        {
            PortInfo port = Port();
            Assert.IsTrue(PortLibrary.Install(port, contents));
            Assert.IsTrue(PortLibrary.Install(Port(version: "2"), contents), "Replaces the older one.");
            Assert.AreEqual(2, PortLibrary.Installed().Count);
            Assert.AreEqual("2", PortLibrary.Installed()[1].version);
            PortLibrary.Current = PortLibrary.Installed()[1];
            StringAssert.Contains("\"2\"", File.ReadAllText(PortLibrary.PathOf(PortFile.Seamarks)));
            // The origins are 4349 m and 3406 m apart.
            PortLibrary.Current = port;
            float x = GeoPosition.ToWorld(41.133, 1.404).x;
            PortLibrary.Current = PortLibrary.Torredembarra;
            Assert.AreEqual(4349f, GeoPosition.ToWorld(41.133, 1.404).x - x, 0.1f);
        }

        [Test]
        public void DamagedDownload_IsRefused()
        {
            PortInfo port = Port();
            contents[PortFile.Harbour] = Encoding.UTF8.GetBytes("cut sho");
            Assert.IsFalse(PortLibrary.Install(port, contents));
            Assert.AreEqual(1, PortLibrary.Installed().Count);
        }

        [TestCase("../evil")]
        [TestCase("a/b")]
        [TestCase("")]
        [TestCase("torredembarra")]
        public void Index_LeavesOutBadNames(string id)
        {
            string json = JsonConvert.SerializeObject(new PortIndex { ports = { Port(id), Port() } });
            List<PortInfo> ports = PortIndex.Parse(json);
            Assert.AreEqual(1, ports.Count);
            Assert.AreEqual("roda", ports[0].id);
        }

        [Test]
        public void Index_ThatIsNotOneIsAnError() => Assert.Catch<JsonException>(() => PortIndex.Parse("<html>"));
    }
}
