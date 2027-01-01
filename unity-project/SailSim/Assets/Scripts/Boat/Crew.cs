using System.Collections.Generic;
using SailSim.Core;
using UnityEngine;

namespace SailSim.Boat
{
    public enum CrewTask
    {
        Resting,
        Mainsheet,
        HeadsailSheet,
        Halyard,
        FurlingLine,
        Anchor,
        MooringLines
    }

    /// <summary>
    /// Two people: one steers from the windward wheel and works the engine, and the other goes to whichever rope is being worked.
    /// They only show what the player does, and never delay it.
    /// </summary>
    [DefaultExecutionOrder(40)]
    public sealed class Crew : MonoBehaviour
    {
        private const float WalkMetersPerSecond = 1.3f;
        private const float RestAfterSeconds = 4f;
        private const float AisleX = 0.33f, CrossingZ = -1.82f, HelmZ = -4.4f;

        private PhysicsEngine boat;
        private RiggingController rigging;
        private Anchor anchor;
        private Mooring mooring;
        private RunningRigging ropes;
        private LineRenderer winchHandle;

        private CrewFigure helm;
        private float helmX = CruiserModel.WheelX, helmWalk, helmSeated, helmReach;
        private bool engineOn;
        private float engineLever, startUntil = -10f, engineUntil = -10f;
        private readonly Vector3[] helmHands = new Vector3[2];

        private CrewFigure deckhand;
        private readonly List<Vector3> route = new();
        private Vector3 feet = new(AisleX, CruiserModel.CockpitFloor, -2.5f);
        private Vector3 leftHand, rightHand;
        private float yaw, walk, seated, lean, work;
        private float side = 1f;
        private float lastWorked = -10f, lastMoved = -10f;
        private bool hauling;
        private float mainTrim, headTrim, mainHoist, headHoist;
        private int reefs;
        private bool mainSecured, headSecured;

        public CrewTask Task { get; private set; }
        /// <summary>In place, with the hands on the job.</summary>
        public bool AtWork => Task != CrewTask.Resting && route.Count == 0;
        /// <summary>Where the deckhand stands, in the boat's space.</summary>
        public Vector3 CrewPosition => feet;
        /// <summary>In the world.</summary>
        public Vector3 HelmHead => helm.HeadPosition;
        public Vector3 DeckhandHead => deckhand.HeadPosition;
        public float HelmHandToRimMeters { get; private set; }
        /// <summary>The autopilot steers, so the person at the wheel has sat down.</summary>
        public bool HelmResting => helmSeated > 0.95f;
        /// <summary>From the hand to the engine's lever or button. Infinite when nobody is using them.</summary>
        public float EngineHandMeters { get; private set; } = float.PositiveInfinity;

        public void Set(Material material, RunningRigging lines)
        {
            boat = GetComponentInParent<PhysicsEngine>();
            rigging = GetComponentInParent<RiggingController>();
            anchor = GetComponentInParent<Anchor>();
            mooring = GetComponentInParent<Mooring>();
            ropes = lines;
            helm = new CrewFigure("Helm", transform, material, new Color(0.72f, 0.08f, 0.08f), new Color(0.08f, 0.1f, 0.18f), new Color(0.1f, 0.14f, 0.28f));
            deckhand = new CrewFigure("Deckhand", transform, material, new Color(0.93f, 0.72f, 0.08f), new Color(0.2f, 0.22f, 0.26f), new Color(0.65f, 0.08f, 0.08f));
            winchHandle = new GameObject("Winch handle").AddComponent<LineRenderer>();
            winchHandle.transform.SetParent(transform, false);
            winchHandle.useWorldSpace = false;
            winchHandle.widthMultiplier = 0.03f;
            winchHandle.sharedMaterial = material;
            winchHandle.generateLightingData = true;
            winchHandle.positionCount = 3;
            engineOn = rigging.EngineEngaged;
            engineLever = rigging.EngineThrottle;
            Remember();
        }

        private void OnDestroy()
        {
            helm?.Destroy();
            deckhand?.Destroy();
        }

        private void LateUpdate()
        {
            // They stay closer to upright than the boat does.
            Vector3 up = Vector3.Slerp(Vector3.up, transform.InverseTransformDirection(Vector3.up), 0.65f);
            if (boat.LeewardSide != 0 && Time.time - lastMoved > 2f) side = boat.LeewardSide;
            if (Mathf.Sign(boat.LeewardSide) == Mathf.Sign(side)) lastMoved = Time.time;
            Steer(up);
            ChooseTask();
            Walk();
            PoseDeckhand(up);
            Remember();
        }

        private void Steer(Vector3 up)
        {
            WatchEngine();
            bool atEngine = Time.time < engineUntil;
            bool piloted = boat.Autopilot.Mode != AutopilotMode.Off;
            float target = side * CruiserModel.WheelX;
            bool walking = Mathf.Abs(helmX - target) > 0.02f;
            // Sits down while the autopilot steers, and gets up for everything else.
            helmSeated = Mathf.MoveTowards(helmSeated, piloted && !atEngine && !walking ? 1f : 0f, 1.8f * Time.deltaTime);
            if (walking && helmSeated < 0.05f)
            {
                float before = helmX;
                helmX = Mathf.MoveTowards(helmX, target, 0.8f * Time.deltaTime);
                helmWalk += Mathf.Abs(helmX - before);
            }
            float wheelSide = Mathf.Sign(helmX);
            bool reaching = atEngine && !walking && helmSeated < 0.3f;
            helmReach = Mathf.MoveTowards(helmReach, reaching ? 1f : 0f, 3f * Time.deltaTime);

            float sit = Mathf.SmoothStep(0f, 1f, helmSeated), reach = Mathf.SmoothStep(0f, 1f, helmReach);
            float lift = Mathf.Sin(helmWalk * 9f);
            Vector3 stand = new(helmX, CruiserModel.CockpitFloor, HelmZ);
            // The left foot stands a little ahead of the right one.
            Vector3 Foot(float x, float step) =>
                stand + new Vector3(x, walking ? Mathf.Max(0f, step) * 0.08f : 0f, x < 0f ? 0.06f : -0.06f);
            Vector3 leftFoot = Foot(-0.16f, lift), rightFoot = Foot(0.16f, -lift);
            Vector3 hips = Vector3.Lerp(
                stand + up * (CrewFigure.StandingHips - 0.05f) + Vector3.right * (wheelSide * 0.1f * reach),
                new Vector3(helmX, 1.45f, -4.68f), sit);

            Vector3 centre = CruiserModel.WheelCentre(wheelSide);
            float angle = CruiserModel.WheelAngleDeg(boat.RudderPosition);
            int engineHand = wheelSide > 0f ? 1 : 0;
            HelmHandToRimMeters = 0f;
            for (int i = 0; i < 2; i++)
            {
                // Each hand goes round with the wheel for a while and then takes a new grip, one after the other.
                float grip = Mathf.Repeat(angle + i * 40f + 40f, 80f) - 40f;
                float at = ((i == 0 ? 150f : 30f) + grip) * Mathf.Deg2Rad;
                Vector3 rim = centre + new Vector3(Mathf.Cos(at), Mathf.Sin(at), 0f) * CruiserModel.WheelRadius;
                bool onEngine = reaching && i == engineHand;
                Vector3 goal = rim;
                if (walking) goal = stand + new Vector3(i == 0 ? -0.25f : 0.25f, 1.15f, 0.25f);
                else if (onEngine) goal = Time.time < startUntil
                    ? CruiserModel.StartButton(wheelSide) + Vector3.up * 0.03f
                    : CruiserModel.ThrottleKnob(wheelSide, rigging.EngineThrottle);
                // On the knees.
                else if (piloted || helmSeated > 0.5f) goal = Vector3.Lerp(hips, i == 0 ? leftFoot : rightFoot, 0.45f) + new Vector3(0f, 0.26f, 0f);
                if (helmHands[i] == Vector3.zero) helmHands[i] = goal;
                if (!walking && !onEngine)
                    HelmHandToRimMeters = Mathf.Max(HelmHandToRimMeters, Vector3.Distance(helmHands[i], rim));
                helmHands[i] = Vector3.MoveTowards(helmHands[i], goal, 3.2f * Time.deltaTime);
            }

            float effort = Mathf.Clamp(boat.RudderPosition, -1f, 1f);
            // Keeps a lookout while there is nothing else to do.
            float look = Mathf.Lerp(effort * 28f, Mathf.Sin(Time.time * 0.4f) * 50f, sit);
            helm.Pose(hips, leftFoot, rightFoot, 0f, Mathf.Lerp(9f + 15f * reach, 2f, sit), look, up, helmHands[0], helmHands[1]);
            EngineHandMeters = reaching
                ? Vector3.Distance(helm.Hands[engineHand], Time.time < startUntil
                    ? CruiserModel.StartButton(wheelSide) + Vector3.up * 0.03f
                    : CruiserModel.ThrottleKnob(wheelSide, rigging.EngineThrottle))
                : float.PositiveInfinity;
        }

        /// <summary>The person at the wheel also works the engine: the button to start and stop it, and its lever.</summary>
        private void WatchEngine()
        {
            if (rigging.EngineEngaged != engineOn)
            {
                // Enough to get up first.
                startUntil = Time.time + 1.6f;
                engineUntil = startUntil;
            }
            else if (!Mathf.Approximately(rigging.EngineThrottle, engineLever)) engineUntil = Mathf.Max(engineUntil, Time.time + 1.2f);
            engineOn = rigging.EngineEngaged;
            engineLever = rigging.EngineThrottle;
        }

        /// <summary>Works out from what has changed which rope the player is using.</summary>
        private void ChooseTask()
        {
            CrewTask? wanted = null;
            bool haul = false;
            if (anchor != null && anchor.State is AnchorState.Lowering or AnchorState.Weighing) wanted = CrewTask.Anchor;
            if (mooring != null && mooring.HandlingLines) wanted = CrewTask.MooringLines;
            if (!Mathf.Approximately(rigging.HeadsailHoist, headHoist))
            {
                wanted = RiggingController.IsFurling(rigging.SetHeadsail) ? CrewTask.FurlingLine : CrewTask.Halyard;
                // The furling line is hauled to roll the genoa up, and a halyard to hoist.
                haul = wanted == CrewTask.FurlingLine ? rigging.HeadsailHoist < headHoist : rigging.HeadsailHoist > headHoist;
            }
            if (!Mathf.Approximately(rigging.MainsailHoist, mainHoist) || rigging.ReefLevel != reefs)
            {
                wanted = CrewTask.Halyard;
                haul = rigging.MainsailHoist >= mainHoist;
            }
            if (!Mathf.Approximately(rigging.HeadsailTrim, headTrim) || rigging.HeadsailSecured != headSecured)
            {
                wanted = CrewTask.HeadsailSheet;
                haul = rigging.HeadsailTrim < headTrim || rigging.HeadsailBacked;
            }
            if (!Mathf.Approximately(rigging.MainsailTrim, mainTrim) || rigging.MainsailSecured != mainSecured)
            {
                wanted = CrewTask.Mainsheet;
                haul = rigging.MainsailTrim < mainTrim || rigging.MainsailBacked;
            }

            if (wanted.HasValue)
            {
                hauling = haul;
                lastWorked = Time.time;
                if (Task != wanted.Value) Go(wanted.Value);
            }
            else if (Task != CrewTask.Resting && Time.time - lastWorked > RestAfterSeconds) Go(CrewTask.Resting);
            // The other sheet takes the load after a tack, and the best seat is on the high side.
            else if (route.Count == 0 && Vector3.Distance(feet, Station(Task)) > 0.3f) Go(Task);
        }

        private void Remember()
        {
            mainTrim = rigging.MainsailTrim;
            headTrim = rigging.HeadsailTrim;
            mainHoist = rigging.MainsailHoist;
            headHoist = rigging.HeadsailHoist;
            reefs = rigging.ReefLevel;
            mainSecured = rigging.MainsailSecured;
            headSecured = rigging.HeadsailSecured;
        }

        private float SheetSide => boat.Headsail.AngleDeg >= 0f ? -1f : 1f;

        private Vector3 Station(CrewTask task) => task switch
        {
            CrewTask.Mainsheet => Floor(-AisleX, -1.95f),
            CrewTask.Halyard => Floor(AisleX, -1.95f),
            CrewTask.HeadsailSheet => Floor(SheetSide * AisleX, -2.85f),
            CrewTask.FurlingLine => Floor(-AisleX, -2.3f),
            CrewTask.Anchor => OnDeck(0.12f, 4.1f),
            CrewTask.MooringLines => OnDeck(mooring.Side * 0.45f, 3.6f),
            _ => Floor(side * AisleX, -2.55f)
        };

        private static Vector3 Floor(float x, float z) => new(x, CruiserModel.CockpitFloor, z);

        private static Vector3 OnDeck(float x, float z) => new(x, CruiserModel.Deck(x, z) + 0.01f, z);

        private static bool IsAtTheBow(CrewTask task) => task is CrewTask.Anchor or CrewTask.MooringLines;

        /// <summary>From the cockpit over the seat and along the side deck to the bow.</summary>
        private static Vector3[] WayForward(float x) => new[]
        {
            Floor(x * AisleX, CrossingZ), new Vector3(x * 0.78f, 0.95f, CrossingZ), new Vector3(x * 1.05f, 1.36f, CrossingZ),
            OnDeck(x * 1.4f, -1.4f), OnDeck(x * 1.36f, 0f), OnDeck(x * 1.05f, 2f), OnDeck(x * 0.42f, 3.5f)
        };

        private void Go(CrewTask task)
        {
            Task = task;
            Vector3 to = Station(task);
            route.Clear();
            bool onDeck = feet.y > 0.8f;
            bool toTheBow = IsAtTheBow(task);
            if (toTheBow || onDeck)
            {
                Vector3[] way = WayForward(onDeck ? Mathf.Sign(feet.x) : side);
                int nearest = 0;
                for (int i = 1; i < way.Length; i++)
                    if (Vector3.Distance(feet, way[i]) < Vector3.Distance(feet, way[nearest])) nearest = i;
                if (toTheBow)
                {
                    if (!onDeck) Cross(feet, way[0]);
                    for (int i = onDeck ? nearest : 0; i < way.Length; i++) route.Add(way[i]);
                }
                else
                {
                    for (int i = nearest; i >= 0; i--) route.Add(way[i]);
                    Cross(way[0], to);
                }
            }
            else Cross(feet, to);
            route.Add(to);
        }

        /// <summary>Round the front of the cockpit table when it is in the way.</summary>
        private void Cross(Vector3 from, Vector3 to)
        {
            if (from.x * to.x >= 0f) return;
            route.Add(Floor(from.x, CrossingZ));
            route.Add(Floor(to.x, CrossingZ));
        }

        private void Walk()
        {
            float step = WalkMetersPerSecond * Time.deltaTime;
            bool sitting = Task == CrewTask.Resting && route.Count == 0;
            seated = Mathf.MoveTowards(seated, sitting ? 1f : 0f, 1.8f * Time.deltaTime);
            // Gets up first.
            if (route.Count > 0 && seated > 0.05f) return;
            while (route.Count > 0 && step > 0f)
            {
                Vector3 to = route[0] - feet;
                if (to.magnitude <= step)
                {
                    step -= to.magnitude;
                    feet = route[0];
                    route.RemoveAt(0);
                    continue;
                }
                feet += to.normalized * step;
                walk += step;
                step = 0f;
                TurnTo(to);
            }
        }

        private void TurnTo(Vector3 towards)
        {
            float wanted = Mathf.Atan2(towards.x, towards.z) * Mathf.Rad2Deg;
            yaw = Mathf.MoveTowardsAngle(yaw, wanted, 360f * Time.deltaTime);
        }

        private void PoseDeckhand(Vector3 up)
        {
            bool walking = route.Count > 0;
            bool working = Time.time - lastWorked < 0.25f && !walking;
            if (working) work += Time.deltaTime * (hauling ? 9f : 5f);
            Quaternion facing = Quaternion.Euler(0f, yaw, 0f);
            Vector3 left = feet + facing * new Vector3(-0.25f, 0.95f, 0.18f), right = feet + facing * new Vector3(0.25f, 0.95f, 0.18f);
            float wantedLean = 6f, crouch = 0.04f, headYaw = 0f;
            Vector3? winch = null;
            winchHandle.enabled = false;

            if (walking)
            {
                float swing = Mathf.Sin(walk * 6f) * 0.16f;
                left += facing * new Vector3(0f, 0f, -swing);
                right += facing * new Vector3(0f, 0f, swing);
            }
            else if (Task == CrewTask.Anchor)
            {
                yaw = Mathf.MoveTowardsAngle(yaw, 0f, 360f * Time.deltaTime);
                wantedLean = 28f;
                crouch = 0.22f;
                float pull = working ? Mathf.Sin(work * 1.2f) * 0.1f : 0f;
                left = new Vector3(-0.1f, 1.72f, 4.62f + pull);
                right = new Vector3(0.14f, 1.72f, 4.62f - pull);
            }
            else if (Task == CrewTask.MooringLines)
            {
                // Hand over hand with the bow line, towards the pontoon.
                var cleat = new Vector3(mooring.Side * (CruiserModel.HalfBeam(3.9f) - 0.08f), CruiserModel.Sheer(3.9f) + 0.15f, 3.9f);
                TurnTo(cleat - feet);
                wantedLean = 30f;
                crouch = 0.25f;
                float pull = working ? Mathf.Sin(work) * 0.12f : 0f;
                Vector3 inboard = Vector3.ProjectOnPlane(feet - cleat, Vector3.up).normalized;
                left = cleat + inboard * (0.2f + pull) + Vector3.up * 0.12f;
                right = cleat + inboard * (0.2f - pull) + Vector3.up * 0.2f;
            }
            else if (Task != CrewTask.Resting)
            {
                Vector3 at = Task switch
                {
                    CrewTask.Mainsheet => CruiserModel.RoofWinch(-1f),
                    CrewTask.Halyard => CruiserModel.RoofWinch(1f),
                    CrewTask.HeadsailSheet => CruiserModel.CoamingWinch(SheetSide),
                    _ => RunningRigging.FurlingCleat
                };
                winch = at;
                TurnTo(at - feet);
                Vector3 inward = Vector3.ProjectOnPlane(feet - at, Vector3.up).normalized;
                wantedLean = 26f;
                crouch = 0.08f;
                bool byHand = Task == CrewTask.FurlingLine || !hauling;
                if (byHand)
                {
                    // Hand over hand along the rope.
                    left = at + inward * (0.26f + 0.13f * Mathf.Sin(work)) + Vector3.up * 0.05f;
                    right = at + inward * (0.26f - 0.13f * Mathf.Sin(work)) + Vector3.up * 0.1f;
                }
                else
                {
                    // One hand turns the handle and the other keeps the tail tight.
                    right = at + new Vector3(Mathf.Cos(work) * 0.15f, 0.17f, Mathf.Sin(work) * 0.15f);
                    left = at + inward * (0.32f + 0.05f * Mathf.Sin(work * 0.5f)) + Vector3.up * 0.02f;
                    winchHandle.enabled = true;
                    winchHandle.SetPosition(0, at + Vector3.up * 0.04f);
                    winchHandle.SetPosition(1, at + Vector3.up * 0.1f);
                    winchHandle.SetPosition(2, right - Vector3.up * 0.05f);
                }
            }
            else
            {
                // Sits on the high side, looking up at the sails.
                TurnTo(new Vector3(-side, 0f, 0.9f));
                headYaw = side * 25f;
            }

            lean = Mathf.MoveTowards(lean, Mathf.Lerp(wantedLean, 2f, seated), 60f * Time.deltaTime);
            facing = Quaternion.Euler(0f, yaw, 0f);
            Vector3 hips = feet + up * (CrewFigure.StandingHips - crouch);
            Vector3 seat = new(Mathf.Sign(feet.x) * 0.78f, 1.07f, feet.z - 0.1f);
            float sit = Mathf.SmoothStep(0f, 1f, seated);
            hips = Vector3.Lerp(hips, seat, sit);
            float stride = walking ? Mathf.Sin(walk * 6f) : 0f, stance = walking ? 0.09f : 0.13f;
            Vector3 Foot(float x, float s) => feet + facing * new Vector3(x, walking ? Mathf.Max(0f, s) * 0.09f : 0f, s * 0.2f);
            Vector3 leftFoot = Foot(-stance, stride), rightFoot = Foot(stance, -stride);
            if (seated > 0f)
            {
                left = Vector3.Lerp(left, Vector3.Lerp(hips, leftFoot, 0.45f) + new Vector3(0f, 0.26f, 0f), sit);
                right = Vector3.Lerp(right, Vector3.Lerp(hips, rightFoot, 0.45f) + new Vector3(0f, 0.26f, 0f), sit);
            }
            // The hands never jump from one place to the next.
            leftHand = Follow(leftHand, left);
            rightHand = Follow(rightHand, right);
            deckhand.Pose(hips, leftFoot, rightFoot, yaw, lean, headYaw, up, leftHand, rightHand);
            ropes.SetTail(winch, deckhand.Hands[0]);
        }

        private static Vector3 Follow(Vector3 from, Vector3 to) =>
            from == Vector3.zero ? to : Vector3.Lerp(from, to, 1f - Mathf.Exp(-16f * Time.deltaTime));
    }
}
