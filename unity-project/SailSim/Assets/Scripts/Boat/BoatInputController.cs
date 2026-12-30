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
        [Tooltip("Pause amidships, so that it is easy to stop there.")]
        [SerializeField] private float centrePauseSeconds = 0.35f;
        [SerializeField] private float halyardSpeedPerSecond = 0.25f;
        [SerializeField] private float throttleSpeedPerSecond = 0.5f;

        private bool heldAtNeutral;
        private float centrePause;

        private void Update()
        {
            if (sailInput == null || rigging == null) return;

            if (sailInput.SheetCycleStep != 0) rigging.CycleSheetTarget(sailInput.SheetCycleStep);
            if (sailInput.ReefStep != 0) rigging.SetReefLevel(rigging.ReefLevel + sailInput.ReefStep);
            if (sailInput.EnginePressed) rigging.ToggleEngine();
            if (sailInput.AnchorPressed) rigging.ToggleAnchor();
            if (sailInput.SecurePressed) rigging.ToggleSecured();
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
                centrePause = 0f;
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

        /// <summary>Hauls or eases the sheet. Hauling on past the centre pushes the sail out to windward.</summary>
        private void AdjustSheet(float trigger)
        {
            if (trigger > 0f) centrePause = 0f;
            if (centrePause > 0f)
            {
                centrePause -= Time.deltaTime;
                return;
            }
            float before = rigging.ActiveSheetPosition;
            float speed = trigger > 0f ? easeSpeedPerSecond : sheetSpeedPerSecond;
            float after = before + trigger * speed * Time.deltaTime;
            if (before > 0f && after <= 0f)
            {
                after = 0f;
                centrePause = centrePauseSeconds;
            }
            rigging.AdjustActiveSheet(after - before);
        }
    }
}
