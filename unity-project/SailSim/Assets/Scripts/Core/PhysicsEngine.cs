using SailSim.Boat;
using SailSim.Environment;
using SailSim.Input;
using UnityEngine;

namespace SailSim.Core
{
    /// <summary>Applies sail, hull and rudder forces to the boat and reports how it is sailing.</summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class PhysicsEngine : MonoBehaviour
    {
        [Header("Dependencies")]
        [SerializeField] private WeatherProvider weatherProvider;
        [SerializeField] private RiggingController riggingController;
        [SerializeField] private XboxSailInput sailInput;
        [SerializeField] private TextAsset polarJsonAsset;

        [Header("Vessel Aerodynamics")]
        [SerializeField] private float referenceSailAreaM2 = 62.0f;
        [SerializeField] private float vesselMassKg = 5500.0f;
        [SerializeField] private float rightingMomentPerDegNm = HullDynamics.DefaultRightingMomentPerDegNm;
        [SerializeField] private float keelLateralAreaM2 = 5.8f;

        [Header("Vessel Telemetry")]
        [SerializeField] private float boatSpeedOverGroundKnots;
        [SerializeField] private float apparentWindSpeedKnots;
        [SerializeField] private float apparentWindAngleDeg;
        [SerializeField] private float heelAngleDeg;
        [SerializeField] private float leewayAngleDeg;
        [SerializeField] private bool accidentalJibeRisk;

        private PolarTable polarTable;
        private SailAerodynamics sailAerodynamics;
        private HullDynamics hull;
        private Rigidbody body;
        private AuxiliaryEngine engine;
        private SailAerodynamicState sailState;
        private readonly SailSwing mainSwing = SailSwing.Mainsail();
        private readonly SailSwing headSwing = SailSwing.Headsail();
        private bool goingAmidships;
        private float averageHeelDeg;
        private Vector2 backedMain;
        private Vector2 backedHead;

        // Distance ahead of the keel at which a backed sail pushes.
        private const float HeadsailLeverMeters = 3f;
        private const float MainsailLeverMeters = -1.5f;
        private const float SailHeightMeters = 6.5f;
        // With less hold than this in a working breeze, a small change of course or a roll takes the boom across.
        private const float LooseHold = 0.3f, WorkingBreezeKnots = 6f;
        // Turning the wheel from amidships to hard over takes a little over a second.
        private const float RudderTravelPerSecond = 0.8f;
        // Turning the wheel this fast takes it over from the autopilot. Less than that may be a worn stick.
        private const float TakeOverInput = 0.2f;
        private const float AsternSpeed = -0.2f;
        // Further aft than this the wind keeps a sail on whichever side it is, so the boat can run wing on wing.
        private const float WingOnWingDeg = 140f;
        // Averaged over a few seconds, so that waves don't count.
        private const float OverpoweredDeg = 24f, NoLongerOverpoweredDeg = 21f, HeelAverageSeconds = 3f;

        /// <summary>The sheet has stopped a swinging boom. Gives its speed in degrees per second.</summary>
        public event System.Action<float> BoomStopped;

        public SailTrimState Mainsail { get; private set; }
        public SailTrimState Headsail { get; private set; }
        /// <summary>The side the sails are blown to: 1 is port and -1 is starboard.</summary>
        public int LeewardSide { get; private set; }

        /// <summary>Where the rudder is, from -1 (port) to 1. It stays there until somebody turns the wheel.</summary>
        public float RudderPosition { get; private set; }
        public Autopilot Autopilot { get; } = new();
        public float HeadingDeg => transform.eulerAngles.y;
        public float BoatSpeedOverGroundKnots => boatSpeedOverGroundKnots;
        public float ApparentWindSpeedKnots => apparentWindSpeedKnots;
        public float ApparentWindAngleDeg => apparentWindAngleDeg;
        /// <summary>Positive when heeled to port.</summary>
        public float HeelAngleDeg => heelAngleDeg;
        /// <summary>Positive when drifting to starboard.</summary>
        public float LeewayAngleDeg => leewayAngleDeg;
        public bool AccidentalJibeRisk => accidentalJibeRisk;
        /// <summary>The boat heels so much that it would sail faster with less sail.</summary>
        public bool Overpowered { get; private set; }

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            engine = GetComponent<AuxiliaryEngine>();
            hull = new HullDynamics(keelLateralAreaM2, rightingMomentPerDegNm);
            sailAerodynamics = new SailAerodynamics(referenceSailAreaM2, vesselMassKg, rightingMomentPerDegNm, keelLateralAreaM2);
            if (polarJsonAsset != null && !string.IsNullOrWhiteSpace(polarJsonAsset.text))
                polarTable = PolarTable.FromJson(polarJsonAsset.text);
        }

        private void FixedUpdate()
        {
            MeasureMotion(out Vector3 forward, out Vector3 starboard, out float forwardSpeed, out float starboardSpeed);
            EvaluateSails(forwardSpeed);
            SteerByAutopilot(forwardSpeed);
            ApplyForces(forward, starboard, forwardSpeed, starboardSpeed);
        }

        private void MeasureMotion(out Vector3 forward, out Vector3 starboard, out float forwardSpeed, out float starboardSpeed)
        {
            forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            starboard = Vector3.Cross(Vector3.up, forward);
            Vector3 velocity = body.linearVelocity;
            forwardSpeed = Vector3.Dot(velocity, forward);
            starboardSpeed = Vector3.Dot(velocity, starboard);

            boatSpeedOverGroundKnots =
                new Vector2(velocity.x, velocity.z).magnitude / HullDynamics.KnotsToMetersPerSecond;
            heelAngleDeg = Mathf.Asin(Mathf.Clamp(transform.right.y, -1f, 1f)) * Mathf.Rad2Deg;
            averageHeelDeg = Mathf.Lerp(averageHeelDeg, Mathf.Abs(heelAngleDeg), Time.fixedDeltaTime / HeelAverageSeconds);
            // The angle means nothing when the boat is barely moving.
            leewayAngleDeg = forwardSpeed > 0.25f ? Mathf.Atan2(starboardSpeed, forwardSpeed) * Mathf.Rad2Deg : 0f;
        }

        private void EvaluateSails(float forwardSpeed)
        {
            sailState = default;
            if (weatherProvider == null) return;
            float windKnots = weatherProvider.WindSpeedKnots, windFromDeg = weatherProvider.WindDirectionDeg;
            float heading = transform.eulerAngles.y;
            ApparentWind.Compute(
                windKnots, windFromDeg, heading,
                forwardSpeed / HullDynamics.KnotsToMetersPerSecond,
                out apparentWindSpeedKnots, out apparentWindAngleDeg);

            float trueWindAngleDeg = Mathf.DeltaAngle(heading, windFromDeg);
            float polarTargetSpeedKnots = polarTable != null
                ? polarTable.EvaluateTargetSpeedKnots(windKnots, trueWindAngleDeg)
                : 0f;

            int reefLevel = riggingController != null ? riggingController.ReefLevel : 0;
            float mainsailHoist = riggingController != null ? riggingController.MainsailHoist : 1f;
            float headsailHoist = riggingController != null ? riggingController.HeadsailHoist : 1f;
            float headsailAreaRatio = SailAerodynamics.GetHeadsailAreaRatio(
                riggingController != null ? riggingController.SetHeadsail : SailSelection.Genoa, apparentWindAngleDeg);

            float mainArea = mainsailHoist * SailAerodynamics.GetReefAreaMultiplier(reefLevel) * SailAerodynamics.MainsailAreaRatio;
            float headArea = headsailHoist * headsailAreaRatio;
            UpdateTrim(mainArea * referenceSailAreaM2, headArea * referenceSailAreaM2);
            backedMain = BackedForce(Mainsail, mainArea, riggingController != null ? riggingController.MainsailTrim : 0f);
            backedHead = BackedForce(Headsail, headArea, riggingController != null ? riggingController.HeadsailTrim : 0f);

            // Only the area that the wind fills drives the boat, and each sheet counts in proportion to its sail.
            mainsailHoist *= Mainsail.Drive;
            headsailHoist *= Headsail.Drive;
            mainArea *= Mainsail.Drive;
            headArea *= Headsail.Drive;
            float efficiency = riggingController != null && mainArea + headArea > 0f
                ? (Efficiency(riggingController.MainsailTrim) * mainArea + Efficiency(riggingController.HeadsailTrim) * headArea) / (mainArea + headArea)
                : 0f;

            float jibeThreshold = polarTable?.SafetyLimits?.accidentalJibeTwsThresholdKnots ?? 22f;
            var jibeRange = polarTable?.SafetyLimits?.accidentalJibeTwaRangeDeg;
            float jibeMin = (jibeRange != null && jibeRange.Length >= 2) ? jibeRange[0] : 155f;
            float jibeMax = (jibeRange != null && jibeRange.Length >= 2) ? jibeRange[1] : 180f;

            sailState = sailAerodynamics.Evaluate(
                windKnots, trueWindAngleDeg, polarTargetSpeedKnots,
                apparentWindSpeedKnots, apparentWindAngleDeg, mainsailHoist, headsailHoist,
                efficiency, reefLevel, jibeThreshold, jibeMin, jibeMax, headsailAreaRatio);
            Overpowered = sailState.effectiveSailAreaRatio > 0f &&
                averageHeelDeg > (Overpowered ? NoLongerOverpoweredDeg : OverpoweredDeg);
            // Only a mainsail that is up and free to swing can gybe.
            bool barelyHeld = mainSwing.Hold < LooseHold && Mathf.Abs(apparentWindAngleDeg) > 90f && apparentWindSpeedKnots > WorkingBreezeKnots;
            accidentalJibeRisk = (sailState.accidentalJibeRisk || barelyHeld) &&
                (riggingController == null || (riggingController.MainsailHoist > 0.1f && !riggingController.MainsailSecured));
        }

        private float Efficiency(float trim) => SailAerodynamics.ComputeTrimEfficiency(apparentWindAngleDeg, trim);

        private void UpdateTrim(float mainAreaM2, float headAreaM2)
        {
            int side = SailTrim.LeewardSide(LeewardSide, apparentWindAngleDeg);
            // With the wind aft, the boat is on the other tack once the boom has crossed and not before.
            bool boomSwings = mainAreaM2 > 1f && riggingController != null && !riggingController.MainsailSecured && !riggingController.MainsailBacked;
            if (boomSwings && LeewardSide != 0 && Mathf.Abs(apparentWindAngleDeg) > 90f)
                side = Mathf.Abs(mainSwing.AngleDeg) < 2f ? LeewardSide : mainSwing.AngleDeg > 0f ? 1 : -1;
            if (riggingController == null)
            {
                LeewardSide = side;
                Mainsail = Headsail = SailTrim.Evaluate(0.5f, false, apparentWindAngleDeg, side);
                return;
            }
            if (LeewardSide != 0 && side != LeewardSide) riggingController.WindCrossed();
            LeewardSide = side;
            if (Mathf.Abs(apparentWindAngleDeg) < WingOnWingDeg) riggingController.LetGoOfBackedSails();
            Mainsail = Swing(mainSwing, mainAreaM2, riggingController.MainsailTrim, riggingController.MainsailBacked, riggingController.MainsailSecured, out float boomSpeed);
            Headsail = Swing(headSwing, headAreaM2, riggingController.HeadsailTrim, riggingController.HeadsailBacked, riggingController.HeadsailSecured, out _);
            if (boomSpeed <= 0f) return;
            // The sheet passes the swing on to the boat and turns it.
            body.AddTorque(Vector3.up * mainSwing.StopImpulse, ForceMode.Impulse);
            BoomStopped?.Invoke(boomSpeed);
        }

        private SailTrimState Swing(SailSwing sail, float areaM2, float trim, bool backed, bool held, out float stoppedAt)
        {
            // Rolling carries the sails through the air, so in a seaway the wind comes and goes from side to side.
            float rolling = Vector3.Dot(body.angularVelocity, transform.forward) * SailHeightMeters / HullDynamics.KnotsToMetersPerSecond;
            float angle = apparentWindAngleDeg * Mathf.Deg2Rad;
            float ahead = apparentWindSpeedKnots * Mathf.Cos(angle), starboard = apparentWindSpeedKnots * Mathf.Sin(angle) - rolling;
            return sail.Step(
                Time.fixedDeltaTime, SailTrim.Evaluate(trim, backed, apparentWindAngleDeg, LeewardSide), SailTrim.SheetLimitDeg(trim), areaM2,
                Mathf.Sqrt(ahead * ahead + starboard * starboard), Mathf.Atan2(starboard, ahead) * Mathf.Rad2Deg, heelAngleDeg,
                LeewardSide, held, out stoppedAt);
        }

        private Vector2 BackedForce(SailTrimState sail, float areaRatio, float trim) => sail.Backed
            ? SailTrim.BackedForce(
                areaRatio * (1f - sail.Drive) * referenceSailAreaM2, trim, apparentWindSpeedKnots, apparentWindAngleDeg, LeewardSide)
            : Vector2.zero;

        private void ApplyForces(Vector3 forward, Vector3 starboard, float forwardSpeed, float starboardSpeed)
        {
            // Thrust comes from the polar speed, so a well-trimmed boat settles at its polar unless it heels too much.
            float thrust = HullDynamics.ThrustForSpeed(
                sailState.estimatedSpeedKnots * SailAerodynamics.HeelSpeedFactor(heelAngleDeg) * HullDynamics.KnotsToMetersPerSecond);
            body.AddForce(forward * (thrust + HullDynamics.SurgeDrag(forwardSpeed)));

            // Wind over the starboard side (positive angle) pushes and heels the boat to port.
            float windSide = Mathf.Sign(apparentWindAngleDeg) * HullDynamics.HeeledSailFactor(heelAngleDeg);
            body.AddForce(starboard * (
                -windSide * sailState.sideForceNewtons + hull.LateralResistance(forwardSpeed, starboardSpeed)));
            body.AddTorque(forward * (
                windSide * sailState.heelingMomentNm + hull.RightingMoment(heelAngleDeg)));

            // The polar speeds already include windage, so only add it when there is too little sail.
            Vector2 windage = HullDynamics.Windage(apparentWindSpeedKnots, apparentWindAngleDeg) *
                              (1f - sailState.powerShare);
            body.AddForce(starboard * windage.x + forward * windage.y);

            Vector2 backed = backedMain + backedHead;
            body.AddForce(starboard * backed.x + forward * backed.y);
            body.AddTorque(forward * (-backed.x * SailHeightMeters * HullDynamics.HeeledSailFactor(heelAngleDeg)));
            body.AddTorque(Vector3.up * (backedHead.x * HeadsailLeverMeters + backedMain.x * MainsailLeverMeters));

            Steer(forward, starboard, forwardSpeed);
        }

        private void Update()
        {
            // The menu uses the same controller while the game is paused.
            if (sailInput == null || Time.timeScale == 0f) return;
            if (sailInput.AmidshipsPressed || Mathf.Abs(sailInput.RudderInput) > TakeOverInput) Autopilot.Disengage();
            if (Autopilot.Mode != AutopilotMode.Off) return;
            float helm = sailInput.RudderInput, step = RudderTravelPerSecond * Time.deltaTime;
            if (sailInput.AmidshipsPressed) goingAmidships = true;
            else if (helm != 0f) goingAmidships = false;
            if (helm != 0f) RudderPosition = Mathf.Clamp(RudderPosition + helm * step, -1f, 1f);
            else if (goingAmidships) RudderPosition = Mathf.MoveTowards(RudderPosition, 0f, step);
            if (RudderPosition == 0f) goingAmidships = false;
        }

        /// <summary>Goes through the autopilot's modes: keep this heading, keep this angle to the wind, and off.</summary>
        public void CycleAutopilot()
        {
            Autopilot.Cycle(HeadingDeg, apparentWindAngleDeg);
            goingAmidships = false;
        }

        private void SteerByAutopilot(float forwardSpeed)
        {
            float rudder = Autopilot.Step(
                Time.fixedDeltaTime, HeadingDeg, body.angularVelocity.y * Mathf.Rad2Deg, apparentWindAngleDeg, forwardSpeed < AsternSpeed);
            if (Autopilot.Mode != AutopilotMode.Off)
                RudderPosition = Mathf.MoveTowards(RudderPosition, rudder, RudderTravelPerSecond * Time.fixedDeltaTime);
        }

        /// <summary>Puts the wheel amidships at once, without the autopilot.</summary>
        public void CentreHelm()
        {
            Autopilot.Disengage();
            RudderPosition = 0f;
            goingAmidships = false;
        }

        private void Steer(Vector3 forward, Vector3 starboard, float forwardSpeed)
        {
            float moment = HullDynamics.RudderMoment(RudderPosition, forwardSpeed) +
                           HullDynamics.PropWashMoment(RudderPosition, engine != null ? engine.ThrustNewtons : 0f);
            body.AddTorque(Vector3.up * (moment + HullDynamics.YawDamping(body.angularVelocity.y, forwardSpeed)));
            // The rudder turns the bow by pushing the stern the other way.
            body.AddForce(starboard * (-moment / HullDynamics.RudderLeverMeters) +
                          forward * HullDynamics.RudderDrag(RudderPosition, forwardSpeed));
        }
    }
}
