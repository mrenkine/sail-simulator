using SailSim.Core;
using SailSim.Input;
using UnityEngine;

namespace SailSim.Boat
{
    /// <summary>Turns controller input into rigging and engine commands.</summary>
    public sealed class BoatInputController : MonoBehaviour
    {
        [SerializeField] private XboxSailInput sailInput;
        [SerializeField] private RiggingController rigging;
        [SerializeField] private AuxiliaryEngine engine;
        [SerializeField] private float sheetSpeedPerSecond = 0.4f;
        [Tooltip("The wind helps to run the sheet out.")]
        [SerializeField] private float easeSpeedPerSecond = 0.8f;
        [SerializeField] private float slackSpeedPerSecond = 3f;
        [SerializeField] private float halyardSpeedPerSecond = 0.25f;
        [SerializeField] private float throttleSpeedPerSecond = 0.5f;

        private bool heldAtNeutral;
        private PhysicsEngine boat;
        private Mooring mooring;

        private void Awake()
        {
            boat = GetComponent<PhysicsEngine>();
            mooring = GetComponent<Mooring>();
        }

        private void Update()
        {
            if (sailInput == null || rigging == null) return;

            if (sailInput.SheetCycleStep != 0) rigging.CycleSheetTarget(sailInput.SheetCycleStep);
            if (sailInput.ReefStep != 0) rigging.SetReefLevel(rigging.ReefLevel + sailInput.ReefStep);
            if (sailInput.EnginePressed) rigging.ToggleEngine();
            if (sailInput.AnchorPressed)
            {
                rigging.ToggleAnchor();
                if (rigging.AnchorDeployed) boat.Autopilot.Disengage();
            }
            if (sailInput.SecurePressed) rigging.ToggleSecured();
            if (sailInput.MooringPressed && mooring != null) mooring.Toggle();
            // There is no course to keep while the boat is tied up.
            if (mooring != null && mooring.IsMoored) boat.Autopilot.Disengage();
            else if (sailInput.AutopilotPressed) boat.CycleAutopilot();
            AdjustWithTriggers(sailInput.SheetTrimDelta);
            rigging.AdjustHalyard(sailInput.HalyardDelta * halyardSpeedPerSecond * Time.deltaTime);

            if (engine == null) return;
            engine.SetEngineRunning(rigging.EngineEngaged);
            engine.SetThrottle(rigging.EngineThrottle);
        }

        private void AdjustWithTriggers(float trigger)
        {
            bool idle = Mathf.Approximately(trigger, 0f);
            rigging.HandOnSheet = !idle && !rigging.ThrottleSelected;
            if (idle)
            {
                heldAtNeutral = false;
            }
            else if (rigging.ThrottleSelected) AdjustThrottle(trigger);
            else AdjustSheet(trigger);
        }

        /// <summary>Stops at neutral until the trigger is released. Pressing again goes past it.</summary>
        private void AdjustThrottle(float trigger)
        {
            if (heldAtNeutral) return;
            float before = rigging.EngineThrottle;
            float after = before + trigger * throttleSpeedPerSecond * Time.deltaTime;
            if (before * after < 0f)
            {
                after = 0f;
                heldAtNeutral = true;
            }
            rigging.AdjustThrottle(after - before);
        }

        /// <summary>
        /// Hauls or eases the sheet. Hauling on past the centre pushes the sail out to windward. Rope that the
        /// sail isn't pulling on comes in at once, so the sail always answers the trigger.
        /// </summary>
        private void AdjustSheet(float trigger)
        {
            float position = rigging.ActiveSheetPosition;
            float change = trigger * (trigger > 0f ? easeSpeedPerSecond : sheetSpeedPerSecond) * Time.deltaTime;
            if (trigger < 0f && boat != null)
            {
                bool head = HarborLoadoutConfig.IsHeadsail(rigging.ActiveSheetTarget);
                float slack = position - SailTrim.TautTrim((head ? boat.Headsail : boat.Mainsail).AngleDeg);
                if (slack > 0.01f) change = -Mathf.Min(slack, slackSpeedPerSecond * -trigger * Time.deltaTime);
            }
            rigging.AdjustActiveSheet(change);
        }
    }
}
