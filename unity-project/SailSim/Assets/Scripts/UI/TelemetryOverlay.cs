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
            // The menu pauses the game and needs the space.
            if (Time.timeScale == 0f) return;
            if (physicsEngine == null || rigging == null || grounding == null) return;
            style ??= new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft };
            style.fontSize = Mathf.Max(12, Screen.height / 45);

            string text = BuildText();
            Vector2 size = style.CalcSize(new GUIContent(text));
            // Consoles can crop the screen edges, so keep a 5% margin.
            GUI.Box(new Rect(Screen.width * 0.05f, Screen.height * 0.05f, size.x, size.y), text, style);
        }

        public string BuildText()
        {
            PhysicsEngine p = physicsEngine;
            RiggingController r = rigging;
            string headsail = Localization.SailName(r.SetHeadsail);
            string triggers = r.ThrottleSelected
                ? Localization.Pick("Throttle", "Gas")
                : Localization.SheetName(r.ActiveSheetTarget);
            string aground = grounding.IsAground ? Localization.Pick("   AGROUND", "   VARADO") : "";
            string engine = r.EngineEngaged
                ? Localization.Format($"{r.EngineThrottle:P0}", $"{r.EngineThrottle:P0}")
                : Localization.Pick("off", "parado");
            string gybe = p.AccidentalJibeRisk ? Localization.Pick("   GYBE RISK", "   RIESGO DE TRASLUCHADA") : "";

            return string.Join("\n",
                Localization.Format(
                    $"Heading {p.HeadingDeg:000}°   Speed {p.BoatSpeedOverGroundKnots:0.0} kn",
                    $"Rumbo {p.HeadingDeg:000}°   Velocidad {p.BoatSpeedOverGroundKnots:0.0} kn"),
                Localization.Format(
                    $"Apparent wind {p.ApparentWindSpeedKnots:0.0} kn at {p.ApparentWindAngleDeg:0}°",
                    $"Viento aparente {p.ApparentWindSpeedKnots:0.0} kn a {p.ApparentWindAngleDeg:0}°"),
                Localization.Format(
                    $"Heel {p.HeelAngleDeg:0}°   Leeway {p.LeewayAngleDeg:0.0}°",
                    $"Escora {p.HeelAngleDeg:0}°   Abatimiento {p.LeewayAngleDeg:0.0}°"),
                Localization.Format(
                    $"Depth {grounding.DepthMeters:0.0} m{aground}",
                    $"Sonda {grounding.DepthMeters:0.0} m{aground}"),
                Localization.Format(
                    $"Triggers: {triggers}",
                    $"Gatillos: {triggers}"),
                Localization.Format(
                    $"Eased: Mainsail {r.MainsailTrim:P0}   {headsail} {r.HeadsailTrim:P0}",
                    $"Lascado: Mayor {r.MainsailTrim:P0}   {headsail} {r.HeadsailTrim:P0}"),
                Localization.Format(
                    $"Hoisted: Mainsail {r.MainsailHoist:P0}   {headsail} {r.HeadsailHoist:P0}   Reefs {r.ReefLevel}",
                    $"Izado: Mayor {r.MainsailHoist:P0}   {headsail} {r.HeadsailHoist:P0}   Rizos {r.ReefLevel}"),
                Localization.Format(
                    $"Engine {engine}{AnchorText()}{gybe}",
                    $"Motor {engine}{AnchorText()}{gybe}"));
        }

        private string AnchorText() => (anchor != null ? anchor.State : AnchorState.Raised) switch
        {
            AnchorState.Holding => Localization.Pick("   Anchor holding", "   Fondeado"),
            AnchorState.Dragging => Localization.Pick("   ANCHOR DRAGGING", "   GARREANDO"),
            AnchorState.Hanging => Localization.Pick("   Anchor off the bottom", "   El ancla no toca fondo"),
            _ => ""
        };
    }
}
