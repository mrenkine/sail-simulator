using SailSim.Boat;
using SailSim.Core;
using UnityEngine;

namespace SailSim.UI
{
    /// <summary>Plain text readout for testing the prototype, until the real HUD exists.</summary>
    public sealed class TelemetryOverlay : MonoBehaviour
    {
        [SerializeField] private PhysicsEngine physicsEngine;
        [SerializeField] private RiggingController rigging;
        [SerializeField] private Grounding grounding;

        [SerializeField] private Anchor anchor;

        private GUIStyle style;

        private void OnGUI()
        {
            if (physicsEngine == null || rigging == null || grounding == null) return;
            style ??= new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft };
            style.fontSize = Mathf.Max(12, Screen.height / 45);

            string text =
                $"Heading {physicsEngine.HeadingDeg:000}°   Speed {physicsEngine.BoatSpeedOverGroundKnots:0.0} kn\n" +
                $"Apparent wind {physicsEngine.ApparentWindSpeedKnots:0.0} kn at {physicsEngine.ApparentWindAngleDeg:0}°\n" +
                $"Heel {physicsEngine.HeelAngleDeg:0}°   Leeway {physicsEngine.LeewayAngleDeg:0.0}°\n" +
                $"Depth {grounding.DepthMeters:0.0} m{(grounding.IsAground ? "   AGROUND" : "")}\n" +
                $"Triggers: {(rigging.ThrottleSelected ? "Throttle" : rigging.ActiveSheetTarget)}   Main {rigging.MainsailTrim:P0}   Head {rigging.HeadsailTrim:P0} eased\n" +
                $"Hoist: Main {rigging.MainsailHoist:P0}   {rigging.SetHeadsail} {rigging.HeadsailHoist:P0}   Reefs {rigging.ReefLevel}\n" +
                $"Engine {(rigging.EngineEngaged ? $"{rigging.EngineThrottle:P0}" : "off")}" +
                (anchor != null && anchor.State != AnchorState.Raised ? $"   Anchor {anchor.State.ToString().ToLowerInvariant()}" : "") +
                (physicsEngine.AccidentalJibeRisk ? "   GYBE RISK" : "");
            Vector2 size = style.CalcSize(new GUIContent(text));
            // Consoles can crop the screen edges, so keep a 5% margin.
            GUI.Box(new Rect(Screen.width * 0.05f, Screen.height * 0.05f, size.x, size.y), text, style);
        }
    }
}
