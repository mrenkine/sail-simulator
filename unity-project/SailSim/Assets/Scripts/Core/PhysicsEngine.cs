using SailSim.Boat;
using SailSim.Environment;
using UnityEngine;

namespace SailSim.Core
{
    public sealed class PhysicsEngine : MonoBehaviour
    {
        private const float KnotsToMetersPerSecond = 0.514444f;

        [Header("Dependencies")]
        [SerializeField] private WeatherProvider weatherProvider;
        [SerializeField] private RiggingController riggingController;
        [SerializeField] private TextAsset polarJsonAsset;

        [Header("Vessel Aerodynamics")]
        [SerializeField] private float referenceSailAreaM2 = 62.0f;
        [SerializeField] private float vesselMassKg = 5500.0f;
        [SerializeField] private float rightingMomentPerDegNm = 1850.0f;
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
        private float polarTargetSpeedKnots;

        public float BoatSpeedOverGroundKnots => boatSpeedOverGroundKnots;
        public float ApparentWindSpeedKnots => apparentWindSpeedKnots;
        public float ApparentWindAngleDeg => apparentWindAngleDeg;
        public float HeelAngleDeg => heelAngleDeg;
        public float LeewayAngleDeg => leewayAngleDeg;
        public bool AccidentalJibeRisk => accidentalJibeRisk;

        private void Awake()
        {
            sailAerodynamics = new SailAerodynamics(referenceSailAreaM2, vesselMassKg, rightingMomentPerDegNm, keelLateralAreaM2);
            if (polarJsonAsset != null && !string.IsNullOrWhiteSpace(polarJsonAsset.text))
                polarTable = PolarTable.FromJson(polarJsonAsset.text);
        }

        private void FixedUpdate()
        {
            ComputeApparentWind();
            EvaluatePolarPerformance();
            UpdateHydrodynamics(Time.fixedDeltaTime);
        }

        private void ComputeApparentWind()
        {
            if (weatherProvider == null) return;
            var weather = weatherProvider.ActiveSnapshot;
            float trueWindMs = weather.windSpeedKnots * KnotsToMetersPerSecond;
            float windRad = weather.windDirectionDeg * Mathf.Deg2Rad;
            Vector2 trueWindVec = new Vector2(Mathf.Sin(windRad), Mathf.Cos(windRad)) * trueWindMs;

            float headingRad = transform.eulerAngles.y * Mathf.Deg2Rad;
            Vector2 boatForward = new Vector2(Mathf.Sin(headingRad), Mathf.Cos(headingRad));
            Vector2 boatVelVec = boatForward * (boatSpeedOverGroundKnots * KnotsToMetersPerSecond);

            Vector2 apparentWindVec = trueWindVec - boatVelVec;
            apparentWindSpeedKnots = apparentWindVec.magnitude / KnotsToMetersPerSecond;
            float awHeadingDeg = Mathf.Atan2(apparentWindVec.x, apparentWindVec.y) * Mathf.Rad2Deg;
            apparentWindAngleDeg = Mathf.DeltaAngle(transform.eulerAngles.y, awHeadingDeg);
        }

        private void EvaluatePolarPerformance()
        {
            if (weatherProvider == null) return;
            var weather = weatherProvider.ActiveSnapshot;
            float trueWindAngleDeg = Mathf.DeltaAngle(transform.eulerAngles.y, weather.windDirectionDeg);
            polarTargetSpeedKnots = polarTable != null
                ? polarTable.EvaluateTargetSpeedKnots(weather.windSpeedKnots, trueWindAngleDeg)
                : 0f;

            int reefLevel = riggingController != null ? riggingController.ReefLevel : 0;
            float mainsailHoist = riggingController != null ? riggingController.MainsailHoist : 1f;
            float headsailHoist = riggingController != null ? riggingController.HeadsailHoist : 1f;
            float avgTrim = riggingController != null
                ? (riggingController.MainsailTrim + riggingController.HeadsailTrim) * 0.5f
                : 0.5f;

            float jibeThreshold = polarTable?.SafetyLimits?.accidentalJibeTwsThresholdKnots ?? 22f;
            var jibeRange = polarTable?.SafetyLimits?.accidentalJibeTwaRangeDeg;
            float jibeMin = (jibeRange != null && jibeRange.Length >= 2) ? jibeRange[0] : 155f;
            float jibeMax = (jibeRange != null && jibeRange.Length >= 2) ? jibeRange[1] : 180f;

            var aeroState = sailAerodynamics.Evaluate(
                weather.windSpeedKnots, trueWindAngleDeg, polarTargetSpeedKnots,
                apparentWindSpeedKnots, apparentWindAngleDeg, mainsailHoist, headsailHoist,
                avgTrim, reefLevel, jibeThreshold, jibeMin, jibeMax);

            boatSpeedOverGroundKnots = aeroState.estimatedSpeedKnots;
            heelAngleDeg = aeroState.estimatedHeelDeg;
            leewayAngleDeg = aeroState.estimatedLeewayDeg;
            accidentalJibeRisk = aeroState.accidentalJibeRisk;
        }

        private void UpdateHydrodynamics(float deltaTime)
        {
            _ = deltaTime;
        }
    }
}
