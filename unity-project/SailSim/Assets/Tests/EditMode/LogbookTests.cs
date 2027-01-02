using System;
using System.IO;
using NUnit.Framework;
using SailSim.Career;

namespace SailSim.Tests.EditMode
{
    public sealed class LogbookTests
    {
        private static readonly DateTime Today = new(2027, 1, 2, 10, 30, 0);

        private static int Sail(Logbook book, float hours, float knots, bool motoring = false, bool autopilot = false, bool night = false)
        {
            int milestone = 0;
            for (int i = 0; i < hours * 3600f; i++) milestone = Math.Max(milestone, book.Sail(1f, knots, motoring, autopilot, night, 12f));
            return milestone;
        }

        [Test]
        public void Miles_AreKnotsTimesHours()
        {
            var book = new Logbook();
            book.Begin(Today);
            Sail(book, 0.5f, 6f);
            Sail(book, 0.25f, 4f, motoring: true, autopilot: true, night: true);
            Assert.AreEqual(3.0, book.current.sailMiles, 0.01);
            Assert.AreEqual(1.0, book.current.motorMiles, 0.01);
            Assert.AreEqual(1.0, book.current.autopilotMiles, 0.01);
            Assert.AreEqual(1.0, book.current.nightMiles, 0.01);
            Assert.AreEqual(4.0, book.total.Miles, 0.01);
            Assert.AreEqual(0.75, book.total.hours, 0.01);
            Assert.AreEqual(6f, book.total.topSpeedKnots, 0.1f);
        }

        [Test]
        public void InPortOrDrifting_NothingCounts()
        {
            var book = new Logbook();
            Sail(book, 0.1f, 5f);
            Assert.AreEqual(0.0, book.total.Miles);
            book.Begin(Today);
            Sail(book, 0.1f, 0.2f);
            Assert.AreEqual(0.0, book.total.Miles);
            book.End(true);
            Assert.AreEqual(0, book.trips.Count, "Not a trip.");
        }

        [Test]
        public void Trips_EndMooredOrNot()
        {
            var book = new Logbook();
            book.Begin(Today);
            Sail(book, 0.1f, 5f);
            book.End(true);
            book.Begin(Today);
            Sail(book, 0.1f, 5f);
            book.Begin(Today);
            Assert.AreEqual(2, book.trips.Count);
            Assert.IsTrue(book.trips[0].moored);
            Assert.IsFalse(book.trips[1].moored);
            Assert.AreEqual("2027-01-02 10:30", book.trips[0].started);
        }

        [Test]
        public void Milestones_ComeOnce()
        {
            var book = new Logbook();
            book.Begin(Today);
            Assert.AreEqual(1, book.NextMilestone());
            Assert.AreEqual(0, Sail(book, 0.15f, 6f));
            Assert.AreEqual(1, Sail(book, 0.05f, 6f));
            Assert.AreEqual(0, Sail(book, 0.1f, 6f));
            Assert.AreEqual(5, book.NextMilestone());
        }

        [Test]
        public void SavedLogbook_ComesBackEvenIfTheFileIsDamaged()
        {
            string path = Path.Combine(Path.GetTempPath(), $"logbook_{Guid.NewGuid():N}.json");
            try
            {
                Assert.IsNull(SaveFile.Read(path, Logbook.FromJson));
                var book = new Logbook();
                book.Begin(Today);
                Sail(book, 0.5f, 6f);
                book.End(true);
                SaveFile.Write(path, book.ToJson());
                SaveFile.Write(path, book.ToJson());
                Assert.AreEqual(3.0, SaveFile.Read(path, Logbook.FromJson).trips[0].Miles, 0.01);

                File.WriteAllText(path, "{\"total\": {\"sail_mi");
                Assert.AreEqual(3.0, SaveFile.Read(path, Logbook.FromJson).total.Miles, 0.01);
                Assert.IsTrue(File.Exists(path + ".damaged"));
            }
            finally
            {
                foreach (string end in new[] { "", ".bak", ".new", ".damaged" }) File.Delete(path + end);
            }
        }
    }
}
