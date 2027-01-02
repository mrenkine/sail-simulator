using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SailSim.Boat;
using SailSim.Career;
using SailSim.Core;
using SailSim.Environment;
using SailSim.Sound;
using SailSim.UI;
using SailSim.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace SailSim.Tests.PlayMode
{
    /// <summary>Sails the real prototype scene, which starts with 14.5 knots of wind on the starboard beam.</summary>
    public sealed class SailingPrototypeTests
    {
        private Gamepad pad;
        private PhysicsEngine boat;
        private RiggingController rigging;
        private HarborMenu menu;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            pad = InputSystem.AddDevice<Gamepad>();
            yield return SceneManager.LoadSceneAsync("SailingPrototype");
            boat = Object.FindAnyObjectByType<PhysicsEngine>();
            rigging = boat.GetComponent<RiggingController>();
            menu = boat.GetComponent<HarborMenu>();
            yield return null;
        }

        private static WeatherProvider Weather => Object.FindAnyObjectByType<WeatherProvider>();

        private void StartSailing()
        {
            // Steady wind, so that the results don't depend on when a gust arrives.
            MarineWeatherSnapshot steady = Weather.ActiveSnapshot;
            steady.gustSpeedKnots = steady.windSpeedKnots;
            Weather.SetManualWeather(steady);
            menu.StartAtBerth = false;
            menu.GoAboard();
            Time.timeScale = 10f;
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            InputSystem.RemoveDevice(pad);
        }

        [UnityTest]
        public IEnumerator BeamReach_SailsForwardUprightAndMakesLeewayDownwind()
        {
            StartSailing();
            yield return new WaitForSeconds(60f);
            Report("beam reach");
            Assert.That(boat.BoatSpeedOverGroundKnots, Is.InRange(3f, 9f));
            Assert.That(boat.HeelAngleDeg, Is.InRange(8f, 20f), "Should heel to port, away from the wind.");
            Assert.That(boat.LeewayAngleDeg, Is.InRange(-12f, -0.1f), "Should drift to port, away from the wind.");
            Assert.That(boat.transform.position.y, Is.InRange(-1.5f, 1.5f), "Should float.");
        }

        [UnityTest]
        public IEnumerator Rudder_TurnsTowardTheStick()
        {
            StartSailing();
            yield return new WaitForSeconds(30f);
            float before = boat.HeadingDeg;
            InputSystem.QueueStateEvent(pad, new GamepadState { leftStick = new Vector2(1f, 0f) });
            yield return new WaitForSeconds(3f);
            Report("after 3 s of starboard rudder, turned " + Mathf.DeltaAngle(before, boat.HeadingDeg));
            Assert.That(Mathf.DeltaAngle(before, boat.HeadingDeg), Is.InRange(5f, 120f));
        }

        [UnityTest]
        public IEnumerator Sails_SwingToLeewardWithTheSheetsAndDisappearWhenLowered()
        {
            var view = boat.GetComponentInChildren<SailRigView>();
            var headsail = view.transform.Find("Headsail").GetComponent<Renderer>();
            StartSailing();
            yield return new WaitForSeconds(10f);
            float before = view.BoomAngleDeg;
            Assert.Greater(before, 10f, "Wind from starboard should push the boom to port.");
            Assert.IsTrue(headsail.enabled);
            rigging.AdjustActiveSheet(-0.4f);
            yield return new WaitForSeconds(5f);
            Assert.Less(view.BoomAngleDeg, before - 10f, "Sheeting in should bring the boom in.");

            LowerSails();
            yield return null;
            yield return null;
            Assert.IsFalse(headsail.enabled);
        }

        [UnityTest]
        public IEnumerator HoldingTheTrigger_TakesTheBoomAcrossAndTheWindBringsItBack()
        {
            StartSailing();
            Time.timeScale = 1f;
            rigging.AdjustActiveSheet(-0.45f);
            InputSystem.QueueStateEvent(pad, new GamepadState { leftTrigger = 1f });
            yield return new WaitForSeconds(2.5f);
            Assert.IsTrue(rigging.MainsailBacked, "Should not get stuck amidships.");
            Assert.Less(boat.Mainsail.AngleDeg, -20f, "Should be out to starboard, against the wind.");

            InputSystem.QueueStateEvent(pad, new GamepadState());
            yield return new WaitForSeconds(2.5f);
            Assert.IsFalse(rigging.MainsailBacked);
            Assert.Greater(boat.Mainsail.AngleDeg, 20f, "The wind should swing it back to port.");
        }

        [UnityTest]
        public IEnumerator ViewButton_KeepsTheBoomToWindwardUntilPressedAgain()
        {
            StartSailing();
            Time.timeScale = 1f;
            rigging.AdjustActiveSheet(-0.45f);
            InputSystem.QueueStateEvent(pad, new GamepadState { leftTrigger = 1f });
            yield return new WaitForSeconds(2.5f);
            InputSystem.QueueStateEvent(pad, new GamepadState { leftTrigger = 1f }.WithButton(GamepadButton.Select));
            yield return new WaitForSeconds(0.1f);
            InputSystem.QueueStateEvent(pad, new GamepadState());
            yield return new WaitForSeconds(3f);
            Assert.IsTrue(rigging.MainsailSecured);
            Assert.Less(boat.Mainsail.AngleDeg, -20f, "Should stay against the wind.");
            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.Select));
            yield return new WaitForSeconds(3f);
            Assert.Greater(boat.Mainsail.AngleDeg, 20f, "The wind should take it back.");
        }

        [UnityTest]
        public IEnumerator Turning_CarriesOnWhenTheBoatIsSlowAndTheHelmIsReleased()
        {
            StartSailing();
            LowerSails();
            Time.timeScale = 5f;
            var body = boat.GetComponent<Rigidbody>();
            body.linearVelocity = boat.transform.forward * 1f;
            float before = boat.HeadingDeg;
            InputSystem.QueueStateEvent(pad, new GamepadState { leftStick = new Vector2(1f, 0f) });
            yield return new WaitForSeconds(6f);
            float turned = Mathf.DeltaAngle(before, boat.HeadingDeg);
            InputSystem.QueueStateEvent(pad, new GamepadState());
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(1f, boat.RudderPosition, 0.01f, "The rudder should stay where it was left.");
            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.LeftStick));
            yield return new WaitForSeconds(3.5f);
            Assert.AreEqual(0f, boat.RudderPosition, "Pressing the stick brings it amidships.");
            float after = Mathf.DeltaAngle(before, boat.HeadingDeg);
            Report($"slow turn {turned:0.0}, then {after:0.0}");
            Assert.Greater(turned, 6f);
            Assert.Greater(after, turned + 1.5f, "Should keep swinging for a while.");
        }

        [UnityTest]
        public IEnumerator Sheet_NeverStopsBetweenBothSides()
        {
            StartSailing();
            Time.timeScale = 1f;
            // Close to the wind the sail can't fill the whole sheet, which leaves a lot of slack.
            boat.GetComponent<Rigidbody>().rotation = Quaternion.Euler(0f, Weather.WindDirectionDeg - 40f, 0f);
            rigging.AdjustActiveSheet(1f);
            yield return new WaitForSeconds(2f);
            InputSystem.QueueStateEvent(pad, new GamepadState { leftTrigger = 1f });
            yield return new WaitForSeconds(0.4f);
            float last = boat.Mainsail.AngleDeg;
            for (int i = 0; i < 8; i++)
            {
                yield return new WaitForSeconds(0.25f);
                Assert.Less(boat.Mainsail.AngleDeg, last - 2f, $"Should keep moving, step {i}.");
                last = boat.Mainsail.AngleDeg;
            }
            Assert.Less(last, -20f);
        }

        [UnityTest]
        public IEnumerator Crew_SteersAndGoesToTheRopeInUse()
        {
            var crew = boat.GetComponentInChildren<Crew>();
            StartSailing();
            Time.timeScale = 1f;
            InputSystem.QueueStateEvent(pad, new GamepadState { leftStick = new Vector2(1f, 0f) });
            Transform wheel = boat.GetComponentsInChildren<Transform>().First(t => t.name == "Wheel");
            Quaternion before = wheel.localRotation;
            yield return new WaitForSeconds(0.3f);
            Assert.Greater(Quaternion.Angle(before, wheel.localRotation), 20f, "The wheel should turn.");
            Assert.Less(crew.HelmHandToRimMeters, 0.25f, "Hands on the wheel.");

            InputSystem.QueueStateEvent(pad, new GamepadState { leftTrigger = 0.3f });
            yield return new WaitForSeconds(4f);
            Assert.AreEqual(CrewTask.Mainsheet, crew.Task);
            Assert.IsTrue(crew.AtWork, "Should have reached the winch.");
            InputSystem.QueueStateEvent(pad, new GamepadState());
            Time.timeScale = 5f;
            rigging.ToggleAnchor();
            yield return new WaitForSeconds(9f);
            Assert.AreEqual(CrewTask.Anchor, crew.Task);
            Assert.Greater(crew.CrewPosition.z, 3.5f, "Should be on the bow.");
            yield return new WaitForSeconds(25f);
            Assert.Less(crew.CrewPosition.z, -1f, "Should be back in the cockpit.");
        }

        [UnityTest]
        public IEnumerator WingOnWing_StaysWithoutHolding()
        {
            StartSailing();
            boat.GetComponent<Rigidbody>().rotation = Quaternion.Euler(0f, Weather.WindDirectionDeg + 180f, 0f);
            Time.timeScale = 1f;
            rigging.CycleSheetTarget(1);
            Assert.AreEqual(SailSelection.Genoa, rigging.ActiveSheetTarget, "Should skip the jib while the genoa is out.");
            rigging.AdjustActiveSheet(-1.3f);
            yield return new WaitForSeconds(2f);
            Assert.IsTrue(rigging.HeadsailBacked);
            Assert.Less(boat.Headsail.AngleDeg * boat.Mainsail.AngleDeg, 0f, "One sail on each side.");
        }

        [UnityTest]
        public IEnumerator BackedGenoa_TurnsTheBowAwayFromTheWind()
        {
            StartSailing();
            LowerSails();
            rigging.AdjustHalyard(1f);
            rigging.AdjustActiveSheet(-0.4f);
            // At full speed a slow frame would haul the sail right across, where it hardly pushes.
            Time.timeScale = 1f;
            yield return null;
            InputSystem.QueueStateEvent(pad, new GamepadState { leftTrigger = 1f });
            // Close to the wind, where a backed headsail is used to bear away.
            boat.GetComponent<Rigidbody>().rotation = Quaternion.Euler(0f, Weather.WindDirectionDeg - 40f, 0f);
            yield return new WaitForFixedUpdate();
            yield return null;
            // By the sail and not by the clock, because the first frames can be slow.
            for (float giveUp = Time.time + 6f; !(rigging.HeadsailBacked && rigging.HeadsailTrim > 0.45f) && Time.time < giveUp;) yield return null;
            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.Select));
            yield return null;
            yield return null;
            Assert.IsTrue(rigging.HeadsailSecured);
            Time.timeScale = 10f;
            float before = boat.HeadingDeg;
            yield return new WaitForSeconds(15f);
            Report($"genoa backed {rigging.HeadsailTrim:0.00} at {boat.Headsail.AngleDeg:0} deg, turned " + Mathf.DeltaAngle(before, boat.HeadingDeg));
            Assert.Less(Mathf.DeltaAngle(before, boat.HeadingDeg), -30f, "Wind from starboard should push the bow to port.");
        }

        [UnityTest]
        public IEnumerator Tacking_TakesTheSailsToTheOtherSide()
        {
            var view = boat.GetComponentInChildren<SailRigView>();
            StartSailing();
            yield return new WaitForSeconds(5f);
            Assert.Greater(view.BoomAngleDeg, 5f);
            Assert.Greater(view.HeadsailAngleDeg, 5f);
            boat.GetComponent<Rigidbody>().rotation = Quaternion.identity;
            yield return new WaitForSeconds(5f);
            Assert.Less(view.BoomAngleDeg, -5f);
            Assert.Less(view.HeadsailAngleDeg, -5f);
        }

        [UnityTest]
        public IEnumerator Sounds_FollowTheWindAndTheSails()
        {
            var sounds = boat.GetComponentInChildren<SailingSounds>();
            Assert.AreEqual(0f, sounds.WindVolume);
            StartSailing();
            Time.timeScale = 1f;
            yield return new WaitForSeconds(1f);
            Assert.Greater(sounds.WindVolume, 0.1f);
            Assert.Less(sounds.FloggingVolume, 0.01f, "Full sails are quiet.");

            InputSystem.QueueStateEvent(pad, new GamepadState { rightTrigger = 1f });
            yield return new WaitForSeconds(0.4f);
            Assert.Greater(sounds.RopeVolume, 0.1f);
            InputSystem.QueueStateEvent(pad, new GamepadState { leftTrigger = 1f });
            yield return new WaitForSeconds(0.4f);
            Assert.Greater(sounds.WinchVolume, 0.1f);

            InputSystem.QueueStateEvent(pad, new GamepadState());
            rigging.AdjustActiveSheet(1f);
            boat.GetComponent<Rigidbody>().rotation = Quaternion.Euler(0f, 220f, 0f);
            yield return new WaitForSeconds(1f);
            Assert.Greater(sounds.FloggingVolume, 0.1f, "An eased sail flogs close to the wind.");
        }

        [UnityTest]
        public IEnumerator Masthead_VanePointsIntoTheWindAndTheCupsTurn()
        {
            var masthead = boat.GetComponentInChildren<MastheadInstruments>();
            StartSailing();
            yield return new WaitForSeconds(20f);
            Assert.AreEqual(0f, Mathf.DeltaAngle(masthead.VaneAngleDeg, boat.ApparentWindAngleDeg), 5f);
            float before = masthead.CupsAngleDeg;
            yield return null;
            Assert.AreNotEqual(before, masthead.CupsAngleDeg);
        }

        [UnityTest]
        public IEnumerator Gusts_ReachTheBoat()
        {
            menu.StartAtBerth = false;
            menu.GoAboard();
            Time.timeScale = 10f;
            float least = 100f, most = 0f;
            for (float until = Time.time + 90f; Time.time < until;)
            {
                least = Mathf.Min(least, boat.HeelAngleDeg);
                if (Time.timeSinceLevelLoad > 20f) most = Mathf.Max(most, boat.HeelAngleDeg);
                yield return null;
            }
            Report($"gusts, most heel {most:0.0}");
            Assert.Greater(most, 12.5f, "Gusts should heel the boat more than the steady wind does.");
        }

        [UnityTest]
        public IEnumerator Night_TurnsOnTheRightLights()
        {
            var dayNight = Object.FindAnyObjectByType<DayNight>();
            Renderer Lamp(string name) => boat.GetComponentsInChildren<Renderer>(true).Single(r => r.name == name);
            StartSailing();
            Time.timeScale = 1f;
            yield return null;
            Assert.IsFalse(dayNight.IsNight);
            Assert.IsFalse(Lamp("Stern light").enabled);

            MarineWeatherSnapshot night = Weather.ActiveSnapshot;
            night.localHourOfDay = 0f;
            Weather.SetManualWeather(night);
            yield return null;
            yield return null;
            Assert.IsTrue(dayNight.IsNight);
            Assert.IsTrue(Lamp("Stern light").enabled, "The camera starts astern.");
            Assert.IsFalse(Lamp("Port light").enabled, "Can't be seen from astern.");

            rigging.ToggleAnchor();
            Time.timeScale = 10f;
            yield return new WaitForSeconds(10f);
            Assert.IsTrue(Lamp("Anchor light").enabled);
            Assert.IsFalse(Lamp("Stern light").enabled);
        }

        [UnityTest]
        public IEnumerator Anchor_HoldsTheBoatHeadToWindAndLetsGoWhenRaised()
        {
            var anchor = boat.GetComponent<Anchor>();
            StartSailing();
            LowerSails();
            yield return new WaitForSeconds(5f);
            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.East));
            yield return new WaitForSeconds(1f);
            Vector3 dropped = boat.transform.position;
            float depth = boat.GetComponent<Grounding>().DepthMeters;
            yield return new WaitForSeconds(300f);
            Report($"at anchor in {depth:0.0} m, {Vector3.Distance(dropped, boat.transform.position):0} m from the drop");
            Assert.AreEqual(AnchorState.Holding, anchor.State);
            Assert.Less(boat.BoatSpeedOverGroundKnots, 0.5f);
            Assert.Less(Vector3.Distance(dropped, boat.transform.position), depth * 5f + 12f);
            Assert.Less(Mathf.Abs(boat.ApparentWindAngleDeg), 45f, "Should lie head to wind.");

            rigging.ToggleAnchor();
            yield return new WaitForSeconds(60f);
            Report("drifting after raising the anchor");
            Assert.AreEqual(AnchorState.Raised, anchor.State);
            Assert.Greater(boat.BoatSpeedOverGroundKnots, 0.2f, "Should drift downwind.");
        }

        [UnityTest]
        public IEnumerator Anchor_IsSeenGoingDownAndComingUp()
        {
            var anchor = boat.GetComponent<Anchor>();
            var view = boat.GetComponentInChildren<AnchorView>();
            StartSailing();
            LowerSails();
            Time.timeScale = 1f;
            yield return null;
            float stowed = view.AnchorPosition.y - boat.transform.position.y;
            Assert.Greater(stowed, 1f, "Should start on the bow.");
            rigging.ToggleAnchor();
            yield return new WaitForSeconds(1.5f);
            Assert.AreEqual(AnchorState.Lowering, anchor.State);
            Assert.That(view.AnchorPosition.y - boat.transform.position.y, Is.InRange(0f, stowed - 0.2f), "Should hang above the water.");
            Time.timeScale = 10f;
            yield return new WaitForSeconds(15f);
            Assert.AreEqual(AnchorState.Holding, anchor.State);
            Assert.Less(view.AnchorPosition.y, -4f, "Should lie on the bottom.");

            rigging.ToggleAnchor();
            yield return new WaitForSeconds(1f);
            Assert.AreEqual(AnchorState.Weighing, anchor.State);
            yield return new WaitForSeconds(20f);
            Assert.AreEqual(AnchorState.Raised, anchor.State);
            Assert.AreEqual(stowed, view.AnchorPosition.y - boat.transform.position.y, 0.6f, "Should be back on the bow.");
        }

        private void LowerSails()
        {
            while (rigging.ActiveSheetTarget != SailSelection.Mainsail) rigging.CycleSheetTarget(1);
            rigging.AdjustHalyard(-1f);
            while (rigging.ActiveSheetTarget != rigging.SetHeadsail) rigging.CycleSheetTarget(1);
            rigging.AdjustHalyard(-1f);
        }

        [UnityTest]
        public IEnumerator Triggers_TrimAndEaseTheMainsheet()
        {
            StartSailing();
            float start = rigging.MainsailTrim;
            InputSystem.QueueStateEvent(pad, new GamepadState { rightTrigger = 1f });
            yield return new WaitForSeconds(0.5f);
            float eased = rigging.MainsailTrim;
            Assert.Greater(eased, start);
            InputSystem.QueueStateEvent(pad, new GamepadState { leftTrigger = 1f });
            yield return new WaitForSeconds(1f);
            Assert.Less(rigging.MainsailTrim, eased);
        }

        [UnityTest]
        public IEnumerator EngineButton_MotorsWithSailsDown()
        {
            StartSailing();
            rigging.AdjustHalyard(-1f);
            while (rigging.ActiveSheetTarget != rigging.SetHeadsail) rigging.CycleSheetTarget(1);
            rigging.AdjustHalyard(-1f);
            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.South));
            yield return new WaitForSeconds(1f);
            Assert.IsTrue(rigging.EngineEngaged);
            Assert.AreEqual(0f, rigging.EngineThrottle, "Should start in neutral.");

            InputSystem.QueueStateEvent(pad, new GamepadState { rightTrigger = 1f });
            yield return new WaitForSeconds(60f);
            Report("motoring");
            Assert.AreEqual(1f, rigging.EngineThrottle, 0.001f);
            Assert.That(boat.BoatSpeedOverGroundKnots, Is.InRange(5.5f, 7.5f));

            InputSystem.QueueStateEvent(pad, new GamepadState { leftTrigger = 1f });
            yield return new WaitForSeconds(8f);
            Assert.AreEqual(0f, rigging.EngineThrottle, "Should stop at neutral.");
            InputSystem.QueueStateEvent(pad, new GamepadState());
            yield return new WaitForSeconds(0.5f);
            InputSystem.QueueStateEvent(pad, new GamepadState { leftTrigger = 1f });
            yield return new WaitForSeconds(4f);
            Assert.Less(rigging.EngineThrottle, 0f, "Should go astern after releasing the trigger.");
        }

        [UnityTest]
        public IEnumerator Menu_ChoosesSailsWithTheControllerAndGoesAboard()
        {
            Assert.IsTrue(menu.IsOpen);
            Assert.AreEqual(0f, Time.timeScale);

            // Down to "Mainsail" and leave it ashore, then back up to go aboard.
            yield return Press(GamepadButton.DpadDown);
            yield return Press(GamepadButton.DpadDown);
            yield return Press(GamepadButton.South);
            yield return Press(GamepadButton.DpadUp);
            yield return Press(GamepadButton.DpadUp);
            yield return Press(GamepadButton.South);

            Assert.IsFalse(menu.IsOpen);
            Assert.AreEqual(1f, Time.timeScale);
            Assert.IsFalse(rigging.HarborLoadout.HasMainsail);
            Assert.AreEqual(0f, rigging.MainsailHoist);
            Assert.IsFalse(rigging.EngineEngaged, "Confirming the menu must not also start the engine.");
        }

        [UnityTest]
        public IEnumerator Menu_SwitchesLanguageWithTheController()
        {
            Language before = Localization.Current;
            try
            {
                Localization.Current = Language.English;
                var hud = Object.FindAnyObjectByType<SailingHudController>();
                StringAssert.Contains("Go aboard", menu.BuildMenuText());
                StringAssert.Contains("Heel", hud.ReadText());

                // The language is the last row, one step up from the first.
                yield return Press(GamepadButton.DpadUp);
                yield return Press(GamepadButton.South);
                Assert.AreEqual(Language.Spanish, Localization.Current);
                StringAssert.Contains("Embarcar", menu.BuildMenuText());
                StringAssert.Contains("cazar / lascar", HarborMenu.BuildControlsText());
                StringAssert.Contains("Escora", hud.ReadText());
                StringAssert.Contains("Escota de mayor", hud.ReadText());
                StringAssert.Contains("Driza", hud.ReadText());
                StringAssert.Contains("Enrollador", hud.ReadText());
                StringAssert.Contains("Catavientos", hud.ReadText());
            }
            finally
            {
                Localization.Current = before;
            }
        }

        [UnityTest]
        public IEnumerator Hud_ShowsTheInstrumentsOnlyWhileSailing()
        {
            var hud = Object.FindAnyObjectByType<SailingHudController>();
            VisualElement root = hud.GetComponent<UIDocument>().rootVisualElement;
            yield return null;
            Assert.AreEqual(DisplayStyle.None, root.style.display.value, "The menu needs the space.");
            StartSailing();
            yield return new WaitForSeconds(20f);
            Assert.AreEqual(DisplayStyle.Flex, root.style.display.value);
            string speed = Localization.Format(
                $"{boat.BoatSpeedOverGroundKnots:0.0} kn", $"{boat.BoatSpeedOverGroundKnots:0.0} kn");
            StringAssert.Contains(speed, hud.ReadText());
        }

        [UnityTest]
        public IEnumerator Seamarks_StandOnTheRealHarbour()
        {
            var seamarks = Object.FindAnyObjectByType<Seamarks>();
            var depth = Object.FindAnyObjectByType<BathymetryLoader>();
            yield return null;
            Assert.AreEqual(4, seamarks.Marks.Count);
            SeamarkData lighthouse = seamarks.Marks.Single(m => m.type == "light_major");
            Assert.That(depth.SampleDepthMeters(lighthouse.Position), Is.InRange(-30f, -10f), "Should stand on the cliffs.");
            SeamarkData entrance = seamarks.Marks.Single(m => m.lightColour == "green");
            Assert.Less(Vector2.Distance(entrance.Position, new Vector2(217f, 203f)), 100f, "Should be by the entrance.");
        }

        [UnityTest]
        public IEnumerator RealBathymetry_MatchesTheHarbour()
        {
            var depth = Object.FindAnyObjectByType<BathymetryLoader>();
            Assert.That(depth.SampleDepthMeters(new Vector2(280f, 406f)), Is.InRange(2f, 6f), "Basin");
            Assert.That(depth.SampleDepthMeters(new Vector2(217f, 203f)), Is.InRange(3f, 9f), "Entrance");
            Assert.Less(depth.SampleDepthMeters(new Vector2(350f, 308f)), 0f, "Breakwater");
            Assert.Greater(depth.SampleDepthMeters(new Vector2(770f, -154f)), 15f, "Open sea");
            yield return null;
            Assert.Greater(Object.FindAnyObjectByType<CoastMesh>().VertexCount, 10000);
        }

        private IEnumerator Press(GamepadButton button)
        {
            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(button));
            yield return null;
            InputSystem.QueueStateEvent(pad, new GamepadState());
            yield return null;
        }

        private void Report(string label) => Debug.Log(
            $"[sail test] {label}: {boat.BoatSpeedOverGroundKnots:0.00} kn, heel {boat.HeelAngleDeg:0.0}, " +
            $"leeway {boat.LeewayAngleDeg:0.0}, AWS {boat.ApparentWindSpeedKnots:0.0}, AWA {boat.ApparentWindAngleDeg:0}, " +
            $"y {boat.transform.position.y:0.00}, pitch {Mathf.DeltaAngle(0f, boat.transform.eulerAngles.x):0.0}");

        [UnityTest]
        public IEnumerator ShallowWater_StopsTheBoat()
        {
            StartSailing();
            yield return new WaitForSeconds(20f);
            float sailing = boat.BoatSpeedOverGroundKnots;
            Object.FindAnyObjectByType<BathymetryLoader>().LoadBathymetry(
                @"{""hazards"": [{ ""position_xz"": [0, 0], ""radius_meters"": 5000, ""depth_meters"": 1 }]}");
            yield return new WaitForSeconds(10f);
            Report("aground");
            Assert.IsTrue(boat.GetComponent<Grounding>().IsAground);
            Assert.Less(boat.BoatSpeedOverGroundKnots, sailing * 0.3f);
        }

        [UnityTest]
        public IEnumerator GoingAboardAgain_StowsTheAnchorAndCentresTheWheel()
        {
            var anchor = boat.GetComponent<Anchor>();
            StartSailing();
            rigging.ToggleAnchor();
            InputSystem.QueueStateEvent(pad, new GamepadState { leftStick = new Vector2(1f, 0f) });
            yield return new WaitForSeconds(15f);
            Assert.AreEqual(AnchorState.Holding, anchor.State);
            Assert.AreEqual(1f, boat.RudderPosition, 0.01f);

            InputSystem.QueueStateEvent(pad, new GamepadState());
            yield return null;
            yield return null;
            menu.StartAtBerth = true;
            menu.GoAboard();
            Assert.AreEqual(AnchorState.Raised, anchor.State);
            Assert.AreEqual(0f, anchor.LoweredMeters);
            Assert.AreEqual(0f, boat.RudderPosition);
        }

        [UnityTest]
        public IEnumerator GybeRisk_NeedsAMainsailThatCanSwing()
        {
            StartSailing();
            Time.timeScale = 1f;
            MarineWeatherSnapshot strong = Weather.ActiveSnapshot;
            strong.windSpeedKnots = strong.gustSpeedKnots = 24f;
            Weather.SetManualWeather(strong);
            boat.GetComponent<Rigidbody>().rotation = Quaternion.Euler(0f, strong.windDirectionDeg + 180f, 0f);
            yield return new WaitForSeconds(0.2f);
            Assert.IsTrue(boat.AccidentalJibeRisk);

            rigging.ToggleSecured();
            yield return new WaitForSeconds(0.1f);
            Assert.IsFalse(boat.AccidentalJibeRisk, "The preventer holds the boom.");

            rigging.ToggleSecured();
            rigging.AdjustHalyard(-1f);
            yield return new WaitForSeconds(0.1f);
            Assert.IsFalse(boat.AccidentalJibeRisk, "The mainsail is down.");
        }

        [UnityTest]
        public IEnumerator StrongWind_ShowsThatThereIsTooMuchSailUntilReefed()
        {
            StartSailing();
            MarineWeatherSnapshot strong = Weather.ActiveSnapshot;
            strong.windSpeedKnots = strong.gustSpeedKnots = 26f;
            Weather.SetManualWeather(strong);
            boat.GetComponent<Rigidbody>().rotation = Quaternion.Euler(0f, strong.windDirectionDeg - 60f, 0f);
            rigging.AdjustActiveSheet(-0.4f);
            rigging.CycleSheetTarget(1);
            rigging.AdjustActiveSheet(-0.4f);
            yield return new WaitForSeconds(20f);
            Report("full sail in 26 knots");
            Assert.IsTrue(boat.Overpowered);

            rigging.SetReefLevel(3);
            rigging.AdjustHalyard(-0.6f);
            yield return new WaitForSeconds(20f);
            Report("reefed in 26 knots");
            Assert.IsFalse(boat.Overpowered);
        }

        [UnityTest]
        public IEnumerator Time_PassesWhileSailingAndStopsInTheMenu()
        {
            var dayNight = Object.FindAnyObjectByType<DayNight>();
            MarineWeatherSnapshot evening = Weather.ActiveSnapshot;
            evening.localHourOfDay = 16f;
            Weather.SetManualWeather(evening);
            Weather.TimeSpeed = 60f;
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.AreEqual(16f, Weather.ActiveSnapshot.localHourOfDay, "The menu pauses the game.");
            StartSailing();
            yield return null;
            float before = dayNight.SunElevationDeg;
            yield return new WaitForSeconds(60f);
            Assert.That(Weather.ActiveSnapshot.localHourOfDay, Is.InRange(16.9f, 17.2f));
            Assert.Less(dayNight.SunElevationDeg, before - 5f, "The sun should go down.");
        }

        [UnityTest]
        public IEnumerator Rudder_StaysAtASmallAngleWhenTheStickIsReleased()
        {
            StartSailing();
            Time.timeScale = 1f;
            InputSystem.QueueStateEvent(pad, new GamepadState { leftStick = new Vector2(0.3f, 0f) });
            yield return new WaitUntil(() => boat.RudderPosition > 0.005f);
            InputSystem.QueueStateEvent(pad, new GamepadState());
            yield return null;
            yield return null;
            float left = boat.RudderPosition;
            Assert.Greater(left, 0f);
            yield return new WaitForSeconds(1f);
            Assert.AreEqual(left, boat.RudderPosition);
        }

        [UnityTest]
        public IEnumerator Autopilot_KeepsTheHeadingAndThenTheWindAndLetsThePlayerTakeOver()
        {
            string Hud() => Object.FindAnyObjectByType<SailingHudController>().ReadText();
            StartSailing();
            yield return new WaitForSeconds(20f);
            yield return Press(GamepadButton.RightStick);
            Assert.AreEqual(AutopilotMode.Heading, boat.Autopilot.Mode);
            float course = boat.Autopilot.TargetDeg;
            StringAssert.Contains(Localization.Pick("Autopilot: heading", "Piloto automático: rumbo"), Hud());
            yield return new WaitForSeconds(60f);
            Report($"autopilot, {Mathf.DeltaAngle(course, boat.HeadingDeg):0.0} off course");
            Assert.Less(Mathf.Abs(Mathf.DeltaAngle(course, boat.HeadingDeg)), 4f);

            yield return Press(GamepadButton.RightStick);
            Assert.AreEqual(AutopilotMode.Wind, boat.Autopilot.Mode);
            float before = boat.HeadingDeg;
            MarineWeatherSnapshot shifted = Weather.ActiveSnapshot;
            shifted.windDirectionDeg += 25f;
            Weather.SetManualWeather(shifted);
            yield return new WaitForSeconds(60f);
            Report($"wind shifted 25, turned {Mathf.DeltaAngle(before, boat.HeadingDeg):0.0}");
            Assert.That(Mathf.DeltaAngle(before, boat.HeadingDeg), Is.InRange(18f, 32f));
            Assert.AreEqual(boat.Autopilot.TargetDeg, boat.ApparentWindAngleDeg, 5f);

            InputSystem.QueueStateEvent(pad, new GamepadState { leftStick = new Vector2(1f, 0f) });
            yield return new WaitForSeconds(3f);
            Assert.AreEqual(AutopilotMode.Off, boat.Autopilot.Mode);
            Assert.AreEqual(1f, boat.RudderPosition, 0.01f);
            StringAssert.Contains(Localization.Pick("35° starboard", "35° estribor"), Hud());
            StringAssert.Contains(Localization.Pick("Autopilot: off", "Piloto automático: apagado"), Hud());
        }

        /// <summary>Two minutes in the worst of the weather, with the reefs that it asks for.</summary>
        [UnityTest]
        public IEnumerator Autopilot_KeepsTheCourseInRoughWeather(
            [Values(AutopilotMode.Heading, AutopilotMode.Wind)] AutopilotMode mode,
            [Values("gusts", "storm")] string conditions,
            [Values(60f, 135f)] float windAngle)
        {
            bool storm = conditions == "storm";
            const float heading = 180f;
            StartSailing();
            MarineWeatherSnapshot rough = Weather.ActiveSnapshot;
            rough.windSpeedKnots = storm ? 42f : 18f;
            rough.gustSpeedKnots = storm ? 58f : 28f;
            rough.windDirectionDeg = rough.waveDirectionDeg = Mathf.Repeat(heading + windAngle, 360f);
            rough.waveHeightMeters = storm ? 5f : 1.5f;
            rough.wavePeriodSeconds = WaterSurface.NaturalPeriod(rough.waveHeightMeters);
            Weather.SetManualWeather(rough);
            boat.GetComponent<Rigidbody>().rotation = Quaternion.Euler(0f, heading, 0f);
            rigging.SetReefLevel(storm ? 3 : 2);
            float trim = SailAerodynamics.OptimalTrim(windAngle * 0.75f);
            rigging.AdjustActiveSheet(trim - rigging.ActiveSheetPosition);
            rigging.CycleSheetTarget(1);
            rigging.AdjustActiveSheet(trim - rigging.ActiveSheetPosition);
            rigging.AdjustHalyard(storm ? -0.7f : -0.4f);

            yield return Press(GamepadButton.RightStick);
            yield return new WaitForSeconds(20f);
            if (mode == AutopilotMode.Wind) yield return Press(GamepadButton.RightStick);
            Assert.AreEqual(mode, boat.Autopilot.Mode);

            float target = boat.Autopilot.TargetDeg, total = 0f, most = 0f, heel = 0f, rudder = 0f, seconds = 0f, lost = 0f;
            bool crossedTheWind = false;
            for (float until = Time.time + 120f; Time.time < until;)
            {
                yield return new WaitForFixedUpdate();
                float now = mode == AutopilotMode.Heading ? boat.HeadingDeg : boat.ApparentWindAngleDeg;
                float off = Mathf.Abs(Mathf.DeltaAngle(target, now));
                float step = Time.fixedDeltaTime;
                seconds += step;
                total += off * step;
                rudder += Mathf.Abs(boat.RudderPosition) * step;
                if (boat.Autopilot.OffCourse) lost += step;
                most = Mathf.Max(most, off);
                heel = Mathf.Max(heel, Mathf.Abs(boat.HeelAngleDeg));
                crossedTheWind |= boat.ApparentWindAngleDeg < 0f;
            }
            Report($"autopilot {mode}, {conditions} at {windAngle:0}: off {total / seconds:0.0} on average and {most:0.0} at most, " +
                   $"rudder {rudder / seconds:0.00}, most heel {heel:0}, lost for {lost:0} s");
            Assert.AreEqual(mode, boat.Autopilot.Mode, "Should not switch off by itself.");
            Assert.IsFalse(boat.GetComponent<Grounding>().IsAground);
            Assert.IsFalse(crossedTheWind, "Should neither tack nor gybe.");
            Assert.AreEqual(0f, lost, "Should not lose the course.");
            // Gusts also shift the wind by up to 9 degrees, faster than the pilot follows it.
            Assert.Less(total / seconds, mode == AutopilotMode.Heading ? 3f : 8f);
            Assert.Less(most, mode == AutopilotMode.Heading ? 12f : 30f);
        }

        [UnityTest]
        public IEnumerator Crew_LetsTheAutopilotSteerAndTakesTheWheelAgain()
        {
            var crew = boat.GetComponentInChildren<Crew>();
            StartSailing();
            Time.timeScale = 1f;
            yield return new WaitForSeconds(2f);
            Assert.IsFalse(crew.HelmResting);
            Assert.Less(crew.HelmHandToRimMeters, 0.25f, "Hands on the wheel.");
            yield return Press(GamepadButton.RightStick);
            yield return new WaitForSeconds(2f);
            Assert.IsTrue(crew.HelmResting);
            Assert.Greater(crew.HelmHandToRimMeters, 0.35f, "Hands off the wheel.");

            InputSystem.QueueStateEvent(pad, new GamepadState { leftStick = new Vector2(0.5f, 0f) });
            yield return new WaitForSeconds(1.5f);
            Assert.IsFalse(crew.HelmResting);
            Assert.Less(crew.HelmHandToRimMeters, 0.25f, "Hands back on the wheel.");
        }

        [UnityTest]
        public IEnumerator Crew_WorksTheEngine([Values(false, true)] bool autopilot)
        {
            var crew = boat.GetComponentInChildren<Crew>();
            Transform lever = boat.GetComponentsInChildren<Transform>().First(t => t.name == "Throttle");
            StartSailing();
            Time.timeScale = 1f;
            if (autopilot) yield return Press(GamepadButton.RightStick);
            yield return new WaitForSeconds(2f);
            Assert.AreEqual(autopilot, crew.HelmResting);
            Assert.IsTrue(float.IsInfinity(crew.EngineHandMeters));

            yield return Press(GamepadButton.South);
            yield return new WaitForSeconds(1.3f);
            Assert.Less(crew.EngineHandMeters, 0.06f, "Should press the button.");
            InputSystem.QueueStateEvent(pad, new GamepadState { rightTrigger = 1f });
            yield return new WaitForSeconds(2.5f);
            Assert.AreEqual(1f, rigging.EngineThrottle, 0.01f);
            Assert.Less(crew.EngineHandMeters, 0.06f, "Should hold the lever all the way.");
            Assert.Greater((lever.localRotation * Vector3.up).z, 0.5f, "The lever should lean forward.");

            InputSystem.QueueStateEvent(pad, new GamepadState());
            yield return new WaitForSeconds(3f);
            Assert.IsTrue(float.IsInfinity(crew.EngineHandMeters));
            Assert.AreEqual(autopilot, crew.HelmResting, "Should go back to what it was doing.");
            if (!autopilot) Assert.Less(crew.HelmHandToRimMeters, 0.25f);
        }

        [UnityTest]
        public IEnumerator Crew_TalksAboutWhatThePlayerDoes()
        {
            string Hud() => Object.FindAnyObjectByType<SailingHudController>().ReadText();
            string skipper = Localization.Pick("Skipper:", "Capitán:"), deckhand = Localization.Pick("Crew:", "Tripulante:");
            StartSailing();
            Time.timeScale = 1f;
            yield return new WaitForSeconds(0.5f);
            StringAssert.DoesNotContain(skipper, Hud(), "What is chosen in the menu isn't an order.");

            InputSystem.QueueStateEvent(pad, new GamepadState { leftTrigger = 0.5f });
            yield return new WaitForSeconds(0.5f);
            StringAssert.Contains(skipper, Hud());
            StringAssert.Contains(Localization.Pick("Trim the main!", "¡Caza mayor!"), Hud());
            InputSystem.QueueStateEvent(pad, new GamepadState());
            yield return new WaitForSeconds(2f);
            StringAssert.Contains(deckhand, Hud());
            StringAssert.Contains(Localization.Pick("Trimming!", "¡Cazando!"), Hud());
            yield return new WaitForSeconds(2.5f);
            StringAssert.DoesNotContain(deckhand, Hud());

            rigging.ToggleAnchor();
            yield return new WaitForSeconds(0.3f);
            StringAssert.Contains(Localization.Pick("Let go the anchor!", "¡Fondo!"), Hud());
        }

        private sealed class FakeShips : IShipSource
        {
            public readonly Queue<string> Messages = new();
            public ShipSourceStatus Status => ShipSourceStatus.Connected;
            public bool TryRead(out string json) => Messages.TryDequeue(out json);
            public void Dispose() { }
        }

        [UnityTest]
        public IEnumerator RealShips_AppearWhereTheyAreAndMoveOn()
        {
            string Hud() => Object.FindAnyObjectByType<SailingHudController>().ReadText();
            var ships = Object.FindAnyObjectByType<LiveShips>();
            var source = new FakeShips();
            ships.Source = source;
            StartSailing();
            Time.timeScale = 1f;
            // 41.1265 N 1.4010 E is open water, and the other one is inland.
            const string position = @"{{""MessageType"":""PositionReport"",""MetaData"":{{""ShipName"":""MAR BLAVA   ""}},""Message"":{{""PositionReport"":{{""UserID"":{0},""Latitude"":{1},""Longitude"":1.401,""Sog"":10,""Cog"":90,""TrueHeading"":511}}}}}}";
            source.Messages.Enqueue(string.Format(position, 224000001, "41.1265"));
            source.Messages.Enqueue(string.Format(position, 224000002, "41.16"));
            source.Messages.Enqueue(@"{""MessageType"":""ShipStaticData"",""Message"":{""ShipStaticData"":{""UserID"":224000001,""Name"":""MAR BLAVA"",""Type"":70,""Dimension"":{""A"":70,""B"":20,""C"":7,""D"":7}}}}");
            yield return null;
            yield return null;
            Assert.AreEqual(1, ships.Visible.Count, "Nobody sails inland.");
            LiveShip ship = ships.Visible[0];
            Vector2 start = ship.Position;
            float startedAt = Time.realtimeSinceStartup;
            Assert.AreEqual(90f, ship.HeadingDeg, 1f);
            Assert.AreEqual(90f, ship.Length, 0.1f);
            Assert.Less(Vector2.Distance(start, GeoPosition.ToWorld(41.1265, 1.401)), 40f);
            Bounds size = Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Single(r => r.name == "Live ship").bounds;
            Assert.AreEqual(90f, size.size.x, 8f, "It lies east and west.");

            // Next to our boat, to read its name.
            boat.GetComponent<Rigidbody>().position = new Vector3(start.x, 0f, start.y + 200f);
            yield return new WaitForSecondsRealtime(4f);
            Assert.AreEqual((Time.realtimeSinceStartup - startedAt) * 5.14f, ship.Position.x - start.x, 3f, "Should carry on at 10 knots.");
            Camera.main.transform.LookAt(new Vector3(ship.Position.x, 5f, ship.Position.y));
            StringAssert.Contains("Mar Blava", Hud());

            ships.Source = null;
            yield return null;
            Assert.AreEqual(0, ships.Visible.Count);
        }

        [UnityTest]
        public IEnumerator Gybing_IsGentleWithTheMainSheetedInAndSlamsWithItOut([Values(false, true)] bool sheetedIn)
        {
            StartSailing();
            Time.timeScale = 1f;
            MarineWeatherSnapshot wind = Weather.ActiveSnapshot;
            wind.windSpeedKnots = wind.gustSpeedKnots = 20f;
            wind.waveHeightMeters = 0f;
            Weather.SetManualWeather(wind);
            var body = boat.GetComponent<Rigidbody>();
            // Broad reaching with the wind over the starboard quarter.
            body.rotation = Quaternion.Euler(0f, wind.windDirectionDeg - 160f, 0f);
            rigging.AdjustActiveSheet(sheetedIn ? -0.42f : 0.5f);
            yield return new WaitForSeconds(5f);
            Assert.AreEqual(1, boat.LeewardSide);
            float hardest = 0f, mostHeel = 0f;
            boat.BoomStopped += speed => hardest = Mathf.Max(hardest, speed);
            // Turns slowly through the wind, as a helmsman would.
            float heading = body.rotation.eulerAngles.y;
            for (float t = 0f; t < 10f; t += Time.fixedDeltaTime)
            {
                heading -= 6f * Time.fixedDeltaTime;
                body.MoveRotation(Quaternion.Euler(body.rotation.eulerAngles.x, heading, body.rotation.eulerAngles.z));
                mostHeel = Mathf.Max(mostHeel, Mathf.Abs(boat.HeelAngleDeg));
                yield return new WaitForFixedUpdate();
            }
            Report($"gybe, sheeted in {sheetedIn}: boom stopped at {hardest:0} deg/s, most heel {mostHeel:0}");
            Assert.AreEqual(-1, boat.LeewardSide, "Should be on the other tack.");
            if (sheetedIn) Assert.Less(hardest, 70f);
            else Assert.Greater(hardest, 110f);
        }

        [UnityTest]
        public IEnumerator Logbook_CountsTheMilesAndRemembersThem()
        {
            LogbookKeeper.FilePath = System.IO.Path.Combine(Application.temporaryCachePath, "test_logbook.json");
            try
            {
                foreach (string end in new[] { "", ".bak" }) System.IO.File.Delete(LogbookKeeper.FilePath + end);
                yield return SetUpAgain();
                var keeper = boat.GetComponent<LogbookKeeper>();
                Assert.AreEqual(0.0, keeper.Book.total.Miles);
                StartSailing();
                Vector3 from = boat.transform.position;
                yield return new WaitForSeconds(60f);
                double straight = Vector3.Distance(from, boat.transform.position) / 1852.0;
                Assert.AreEqual(straight, keeper.Book.current.Miles, straight * 0.1 + 0.002);
                Assert.AreEqual(0.0, keeper.Book.current.motorMiles);
                Report($"logbook {keeper.Book.current.Miles:0.000} M, straight {straight:0.000} M");

                rigging.ToggleEngine();
                rigging.AdjustThrottle(0.8f);
                yield return new WaitForSeconds(20f);
                Assert.Greater(keeper.Book.current.motorMiles, 0.01);
                menu.Open();
                StringAssert.Contains(Localization.Pick("CONTROLS", "CONTROLES"), menu.BuildSidePanelText());
                double miles = keeper.Book.total.Miles;
                yield return SetUpAgain();
                Assert.AreEqual(miles, boat.GetComponent<LogbookKeeper>().Book.total.Miles, 0.02);
                Assert.AreEqual(1, boat.GetComponent<LogbookKeeper>().Book.trips.Count);
            }
            finally
            {
                LogbookKeeper.FilePath = null;
            }
        }

        [UnityTest]
        public IEnumerator Keyboard_SailsTheBoatWithoutAController()
        {
            InputSystem.RemoveDevice(pad);
            var keys = InputSystem.AddDevice<Keyboard>();
            try
            {
                InputSystem.QueueStateEvent(keys, new KeyboardState(Key.Enter));
                yield return null;
                yield return null;
                Assert.IsFalse(menu.IsOpen);
                Assert.IsFalse(rigging.EngineEngaged);
                InputSystem.QueueStateEvent(keys, new KeyboardState(Key.M));
                yield return null;
                yield return null;
                Assert.IsTrue(rigging.EngineEngaged);
                InputSystem.QueueStateEvent(keys, new KeyboardState(Key.D, Key.E));
                yield return new WaitForSeconds(0.5f);
                Assert.Greater(boat.RudderPosition, 0.2f);
                Assert.Greater(rigging.EngineThrottle, 0.1f);
                InputSystem.QueueStateEvent(keys, new KeyboardState(Key.Escape));
                yield return null;
                yield return null;
                Assert.IsTrue(menu.IsOpen);
            }
            finally
            {
                InputSystem.RemoveDevice(keys);
                pad = InputSystem.AddDevice<Gamepad>();
            }
        }

        private IEnumerator SetUpAgain()
        {
            Time.timeScale = 1f;
            yield return SceneManager.LoadSceneAsync("SailingPrototype");
            boat = Object.FindAnyObjectByType<PhysicsEngine>();
            rigging = boat.GetComponent<RiggingController>();
            menu = boat.GetComponent<HarborMenu>();
            yield return null;
        }
    }
}
