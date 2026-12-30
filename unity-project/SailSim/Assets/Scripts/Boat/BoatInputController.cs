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
        [SerializeField] private float halyardSpeedPerSecond = 0.25f;
        [SerializeField] private float throttleSpeedPerSecond = 0.5f;

        private bool heldAtCentre;

        private void Update()
        {
            if (sailInput == null || rigging == null) return;

            if (sailInput.SheetCycleStep != 0) rigging.CycleSheetTarget(sailInput.SheetCycleStep);
            if (sailInput.ReefStep != 0) rigging.SetReefLevel(rigging.ReefLevel + sailInput.ReefStep);
            if (sailInput.EnginePressed) rigging.ToggleEngine();
            if (sailInput.AnchorPressed) rigging.ToggleAnchor();
            AdjustWithTriggers(sailInput.SheetTrimDelta);
            rigging.AdjustHalyard(sailInput.HalyardDelta * halyardSpeedPerSecond * Time.deltaTime);

            if (engine == null) return;
            engine.SetEngineRunning(rigging.EngineEngaged);
            engine.SetThrottle(rigging.EngineThrottle);
        }

        /// <summary>
        /// The triggers move the throttle or the active sheet. Both stop in the middle, at neutral or with the
        /// sail amidships, until the trigger is released. Pressing again goes astern or holds the sail to windward.
        /// </summary>
        private void AdjustWithTriggers(float trigger)
        {
            if (Mathf.Approximately(trigger, 0f)) heldAtCentre = false;
            if (heldAtCentre) return;

            bool throttle = rigging.ThrottleSelected;
            float speed = throttle ? throttleSpeedPerSecond : sheetSpeedPerSecond;
            float before = throttle ? rigging.EngineThrottle : rigging.ActiveSheetPosition;
            float after = before + trigger * speed * Time.deltaTime;
            if (before * after < 0f)
            {
                after = 0f;
                heldAtCentre = true;
            }
            if (throttle) rigging.AdjustThrottle(after - before);
            else rigging.AdjustActiveSheet(after - before);
        }
    }
}
