using System.Collections;
using NUnit.Framework;
using SailSim.Boat;
using SailSim.Core;
using SailSim.Environment;
using SailSim.UI;
using SailSim.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace SailSim.Tests.PlayMode
{
    /// <summary>Leaves the berth in the real harbour, hits things and ties up again.</summary>
    public sealed class HarbourPlayTests
    {
        private Gamepad pad;
        private PhysicsEngine boat;
        private Rigidbody body;
        private RiggingController rigging;
        private Mooring mooring;
        private HullContact contact;
        private Harbour harbour;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            pad = InputSystem.AddDevice<Gamepad>();
            float before = Time.realtimeSinceStartup;
            yield return SceneManager.LoadSceneAsync("SailingPrototype");
            yield return null;
            Debug.Log($"[sail test] scene loaded in {Time.realtimeSinceStartup - before:0.0} s");
            boat = Object.FindAnyObjectByType<PhysicsEngine>();
            body = boat.GetComponent<Rigidbody>();
            rigging = boat.GetComponent<RiggingController>();
            mooring = boat.GetComponent<Mooring>();
            contact = boat.GetComponent<HullContact>();
            harbour = Object.FindAnyObjectByType<Harbour>();
            yield return null;
            boat.GetComponent<HarborMenu>().GoAboard();
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            InputSystem.RemoveDevice(pad);
        }

        private Vector2 Here => new(boat.transform.position.x, boat.transform.position.z);

        private IEnumerator Press(GamepadButton button)
        {
            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(button));
            yield return null;
            InputSystem.QueueStateEvent(pad, new GamepadState());
            yield return null;
        }

        [UnityTest]
        public IEnumerator Berth_HoldsTheBoatQuietlyEvenInAStrongWind()
        {
            Assert.IsTrue(mooring.IsMoored);
            Assert.AreEqual(0f, rigging.MainsailHoist, "The sails are down in port.");
            Assert.Greater(harbour.MooredBoats, 150);
            long triangles = 0;
            int parts = 0;
            foreach (MeshFilter part in Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
            {
                if (part.sharedMesh == null) continue;
                triangles += part.sharedMesh.GetIndexCount(0) / 3;
                parts++;
            }
            Debug.Log($"[sail test] scene: {harbour.MooredBoats} moored boats, {triangles / 1000}k triangles in {parts} meshes");
            Assert.Less(triangles, 1500000, "Keep it light enough for the console.");
            StringAssert.Contains(Localization.Pick("Moored", "Amarrado"), Object.FindAnyObjectByType<SailingHudController>().ReadText());
            Vector2 start = Here;
            var weather = Object.FindAnyObjectByType<WeatherProvider>();
            MarineWeatherSnapshot storm = weather.ActiveSnapshot;
            storm.windSpeedKnots = storm.gustSpeedKnots = 30f;
            storm.waveHeightMeters = 2f;
            // Off the pontoon, which is to port.
            storm.windDirectionDeg = 30f;
            weather.SetManualWeather(storm);
            Time.timeScale = 10f;
            float highest = 0f;
            for (float end = Time.time + 60f; Time.time < end;)
            {
                highest = Mathf.Max(highest, Mathf.Abs(boat.HeelAngleDeg));
                yield return null;
            }
            Debug.Log($"[sail test] berth: moved {Vector2.Distance(start, Here):0.00} m, speed {boat.BoatSpeedOverGroundKnots:0.00} kn, most heel {highest:0.0}, depth {boat.GetComponent<Grounding>().DepthMeters:0.0}");
            Assert.Less(Vector2.Distance(start, Here), 1.5f);
            Assert.Less(boat.BoatSpeedOverGroundKnots, 0.3f);
            Assert.IsFalse(boat.GetComponent<Grounding>().IsAground);
        }

        [UnityTest]
        public IEnumerator Boat_MotorsFromTheBerthToTheOpenSeaWithoutHittingAnything()
        {
            var depth = boat.GetComponent<Grounding>();
            yield return Press(GamepadButton.Start);
            Assert.IsFalse(mooring.IsMoored);
            yield return Press(GamepadButton.South);
            Assert.IsTrue(rigging.EngineEngaged);
            rigging.AdjustThrottle(0.35f);
            Time.timeScale = 5f;
            float shallowest = 100f;
            float hardest = 0f;
            contact.Bumped += speed => hardest = Mathf.Max(hardest, speed);
            foreach (Vector2 mark in new Vector2[] { new(300f, 300f), new(262f, 258f), new(219f, 226f), new(196f, 186f), new(140f, 172f), new(80f, 110f), new(40f, 0f) })
            {
                float giveUp = Time.time + 150f;
                while (Vector2.Distance(Here, mark) > 11f)
                {
                    Assert.Less(Time.time, giveUp, $"Stuck at {Here} on the way to {mark}, {boat.BoatSpeedOverGroundKnots:0.0} kn.");
                    shallowest = Mathf.Min(shallowest, depth.DepthMeters);
                    Vector2 way = mark - Here;
                    float turn = Mathf.DeltaAngle(boat.HeadingDeg, Mathf.Atan2(way.x, way.y) * Mathf.Rad2Deg);
                    float wanted = Mathf.Clamp(turn / 25f, -1f, 1f) - boat.RudderPosition;
                    InputSystem.QueueStateEvent(pad, new GamepadState { leftStick = new Vector2(Mathf.Clamp(wanted * 4f, -1f, 1f), 0f) });
                    yield return null;
                }
            }
            Debug.Log($"[sail test] left port: shallowest {shallowest:0.0} m, hardest touch {hardest:0.00} m/s, wave share {Object.FindAnyObjectByType<WaterSurface>().Shelter.Sample(Here):0.00}");
            Assert.Greater(shallowest, 1.95f);
            Assert.Less(hardest, 0.5f);
            Assert.IsFalse(harbour.IsInside(Here));
        }

        [UnityTest]
        public IEnumerator Pontoon_StopsTheBoat()
        {
            mooring.CastOff();
            Quay quay = harbour.Quays[0];
            // Straight at it from ten metres away, at three knots.
            Vector2 from = quay.At(quay.Length - 20f, 15f);
            boat.transform.SetPositionAndRotation(new Vector3(from.x, 0f, from.y), Quaternion.LookRotation(new Vector3(-quay.Out.x, 0f, -quay.Out.y)));
            body.position = boat.transform.position;
            body.rotation = boat.transform.rotation;
            body.linearVelocity = new Vector3(-quay.Out.x, 0f, -quay.Out.y) * 1.8f;
            Time.timeScale = 5f;
            float nearest = 100f;
            for (float end = Time.time + 25f; Time.time < end;)
            {
                nearest = Mathf.Min(nearest, Vector2.Dot(Here - quay.From, quay.Out));
                yield return null;
            }
            Debug.Log($"[sail test] hit the pontoon: nearest {nearest:0.00} m, bump {contact.LastBumpSpeed:0.00} m/s");
            Assert.Greater(contact.LastBumpSpeed, 0.5f, "Should notice the collision.");
            Assert.Greater(nearest, 4.4f, "The bow must not go through the pontoon.");
        }

        [UnityTest]
        public IEnumerator Boat_TiesUpWhenItLiesSlowlyAlongside()
        {
            mooring.CastOff();
            Quay quay = harbour.Quays[0];
            Vector2 off = quay.At(quay.Length - 16f, 9f);
            boat.transform.position = body.position = new Vector3(off.x, 0f, off.y);
            body.linearVelocity = Vector3.zero;
            yield return new WaitForFixedUpdate();
            yield return Press(GamepadButton.Start);
            Assert.IsFalse(mooring.IsMoored, "Too far away.");
            Assert.IsTrue(mooring.JustRefused);

            Vector2 near = quay.At(quay.Length - 16f, 4.5f);
            boat.transform.position = body.position = new Vector3(near.x, 0f, near.y);
            body.linearVelocity = Vector3.zero;
            yield return new WaitForFixedUpdate();
            yield return Press(GamepadButton.Start);
            Assert.IsTrue(mooring.IsMoored);
            Assert.IsTrue(mooring.FendersOut);
            yield return null;
            Assert.AreEqual(CrewTask.MooringLines, boat.GetComponentInChildren<Crew>().Task);
            Time.timeScale = 5f;
            yield return new WaitForSeconds(40f);
            float gap = Vector2.Dot(Here - quay.From, quay.Out);
            Debug.Log($"[sail test] tied up: {gap:0.00} m from the pontoon, speed {boat.BoatSpeedOverGroundKnots:0.00} kn");
            Assert.Less(gap, 2.6f, "The lines should bring it alongside.");
            Assert.Less(boat.BoatSpeedOverGroundKnots, 0.2f);
        }
    }
}
