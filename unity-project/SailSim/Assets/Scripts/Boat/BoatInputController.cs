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

        private bool heldInNeutral;

        private void Update()
        {
            if (sailInput == null || rigging == null) return;

            if (sailInput.SheetCycleStep != 0) rigging.CycleSheetTarget(sailInput.SheetCycleStep);
            if (sailInput.ReefStep != 0) rigging.SetReefLevel(rigging.ReefLevel + sailInput.ReefStep);
            if (sailInput.EnginePressed) rigging.ToggleEngine();
            if (sailInput.AnchorPressed) rigging.ToggleAnchor();
            if (rigging.ThrottleSelected) AdjustThrottle(sailInput.SheetTrimDelta);
            else rigging.AdjustActiveSheet(sailInput.SheetTrimDelta * sheetSpeedPerSecond * Time.deltaTime);
            rigging.AdjustHalyard(sailInput.HalyardDelta * halyardSpeedPerSecond * Time.deltaTime);

            if (engine == null) return;
            engine.SetEngineRunning(rigging.EngineEngaged);
            engine.SetThrottle(rigging.EngineThrottle);
        }

        /// <summary>RT adds throttle and LT takes it off. It stops at neutral until the trigger is released.</summary>
        private void AdjustThrottle(float trigger)
        {
            if (Mathf.Approximately(trigger, 0f)) heldInNeutral = false;
            if (heldInNeutral) return;

            float before = rigging.EngineThrottle;
            rigging.AdjustThrottle(trigger * throttleSpeedPerSecond * Time.deltaTime);
            if (before * rigging.EngineThrottle < 0f)
            {
                rigging.AdjustThrottle(-rigging.EngineThrottle);
                heldInNeutral = true;
            }
        }
    }
}
