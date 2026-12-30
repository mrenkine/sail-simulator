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
        [Tooltip("The confirmed mapping has no throttle control, so the engine runs at this setting.")]
        [SerializeField, Range(0f, 1f)] private float cruiseThrottle = 0.6f;

        private void Update()
        {
            if (sailInput == null || rigging == null) return;

            if (sailInput.SheetCycleStep != 0) rigging.CycleSheetTarget(sailInput.SheetCycleStep);
            if (sailInput.ReefStep != 0) rigging.SetReefLevel(rigging.ReefLevel + sailInput.ReefStep);
            if (sailInput.EnginePressed) rigging.ToggleEngine();
            if (sailInput.AnchorPressed) rigging.ToggleAnchor();
            rigging.AdjustActiveSheet(sailInput.SheetTrimDelta * sheetSpeedPerSecond * Time.deltaTime);
            rigging.AdjustHalyard(sailInput.HalyardDelta * halyardSpeedPerSecond * Time.deltaTime);

            if (engine == null) return;
            engine.SetEngineRunning(rigging.EngineEngaged);
            engine.SetThrottle(rigging.EngineEngaged ? cruiseThrottle : 0f);
        }
    }
}
