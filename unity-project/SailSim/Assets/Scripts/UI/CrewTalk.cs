using SailSim.Boat;
using SailSim.Core;
using UnityEngine;

namespace SailSim.UI
{
    /// <summary>Turns what the player does into orders from the skipper, who is at the wheel, and answers from the deckhand.</summary>
    public sealed class CrewTalk
    {
        private const float ShallowMarginMeters = 1f;

        private readonly PhysicsEngine boat;
        private readonly RiggingController rigging;
        private readonly Anchor anchor;
        private readonly Mooring mooring;
        private readonly Grounding grounding;
        private readonly CrewChat chat = new();

        private float mainTrim, headTrim, mainHoist, headHoist;
        private int reefs, leeward;
        private bool mainSecured, headSecured, anchorDown, moored, engine;
        private AutopilotMode pilot;
        private AnchorState anchorState;
        private bool paused = true;
        private bool shipClose;

        public CrewTalk(PhysicsEngine boat, RiggingController rigging, Anchor anchor, Mooring mooring, Grounding grounding)
        {
            this.boat = boat;
            this.rigging = rigging;
            this.anchor = anchor;
            this.mooring = mooring;
            this.grounding = grounding;
        }

        /// <summary>The logbook has reached a round number of miles.</summary>
        public void Celebrate(int miles) => Warn(
            miles == 1 ? "Our first mile, skipper!" : $"{miles} miles in the logbook, skipper!",
            miles == 1 ? "¡Nuestra primera milla, capitán!" : $"¡{miles} millas en la bitácora, capitán!");

        public string Speaking(out bool skipper) => chat.Speaking(Time.time, out skipper);

        /// <summary>The menu is open. What changes there isn't an order.</summary>
        public void Pause() => paused = true;

        public void Update(bool closeToAShip)
        {
            shipClose = closeToAShip;
            if (paused)
            {
                chat.Silence();
                leeward = 0;
            }
            else
            {
                GiveOrders();
                LookOut();
            }
            paused = false;
            Remember();
        }

        private void GiveOrders()
        {
            SailSelection head = rigging.SetHeadsail;
            if (rigging.HandOnSheet)
            {
                Sheet(SailSelection.Mainsail, rigging.MainsailTrim - mainTrim, rigging.MainsailBacked);
                Sheet(head, rigging.HeadsailTrim - headTrim, rigging.HeadsailBacked);
            }
            if (rigging.MainsailSecured && !mainSecured) MakeFast(SailSelection.Mainsail);
            if (rigging.HeadsailSecured && !headSecured) MakeFast(head);
            Hoist(SailSelection.Mainsail, rigging.MainsailHoist - mainHoist);
            Hoist(head, rigging.HeadsailHoist - headHoist);
            if (rigging.ReefLevel > reefs)
                Order("Take in a reef!", "¡Toma un rizo!", "Reefing!", "¡Tomando rizo!");
            else if (rigging.ReefLevel < reefs)
                Order("Shake out a reef!", "¡Larga un rizo!", "Shaking it out!", "¡Largando rizo!");

            // The wind has crossed over the bow or the stern.
            if (leeward != 0 && boat.LeewardSide != leeward && !moored && !anchorDown && Mathf.Max(mainHoist, headHoist) > 0.1f)
            {
                if (Mathf.Abs(boat.ApparentWindAngleDeg) < 90f) Order("Tacking!", "¡Viramos!", "Changing sheets!", "¡Cambiando escotas!");
                else Order("Gybing!", "¡Trasluchamos!", "Mind the boom!", "¡Ojo a la botavara!");
            }
            if (rigging.AnchorDeployed != anchorDown)
            {
                if (anchorDown) Order("Weigh anchor!", "¡Leva el ancla!", "Coming up!", "¡Levando!");
                else Order("Let go the anchor!", "¡Fondo!", "Anchor away!", "¡Ancla al agua!");
            }
            if (mooring.IsMoored != moored)
            {
                if (moored) Order("Cast off!", "¡Larga amarras!", "All clear!", "¡Amarras dentro!");
                else Order("Make fast!", "¡Amarra!", "Making fast!", "¡Amarrando!");
            }
            if (rigging.EngineEngaged != engine)
            {
                if (engine) Order("Stopping the engine", "Paro el motor", "Aye!", "¡Enterado!");
                else Order("Starting the engine", "Arranco el motor", "Aye!", "¡Enterado!");
            }
            if (boat.Autopilot.Mode != pilot)
            {
                switch (boat.Autopilot.Mode)
                {
                    case AutopilotMode.Heading:
                        Order("Autopilot on, keeping this heading", "Pongo el piloto, a rumbo", "Aye!", "¡Enterado!");
                        break;
                    case AutopilotMode.Wind:
                        Order("Autopilot on the wind", "Piloto a viento", "Aye!", "¡Enterado!");
                        break;
                    default:
                        Order("I have the wheel", "Cojo la rueda", "Aye!", "¡Enterado!");
                        break;
                }
            }
        }

        private void LookOut()
        {
            if (moored) return;
            if (boat.AccidentalJibeRisk) Warn("Careful, she may gybe!", "¡Cuidado, podemos trasluchar!");
            if (boat.Overpowered) Warn("Too much sail, skipper!", "¡Vamos pasados de trapo, capitán!");
            if (grounding.DepthMeters < grounding.DraftMeters + ShallowMarginMeters) Warn("It's shallow here!", "¡Hay poco fondo!");
            if (shipClose) Warn("Watch out, a ship close by!", "¡Ojo, barco cerca!");
            if (anchor.State == anchorState) return;
            if (anchor.State == AnchorState.Holding) Warn("The anchor is holding!", "¡El ancla ha agarrado!");
            else if (anchor.State == AnchorState.Dragging) Warn("She's dragging!", "¡Garreamos!");
        }

        private void Sheet(SailSelection sail, float change, bool backed)
        {
            if (Mathf.Approximately(change, 0f)) return;
            // Hauling on a backed sail takes it further out, to windward.
            if (change < 0f != backed)
                Order($"Trim the {English(sail)}!", $"¡Caza {Spanish(sail)}!", "Trimming!", "¡Cazando!");
            else
                Order($"Ease the {English(sail)}!", $"¡Lasca {Spanish(sail)}!", "Easing!", "¡Lascando!");
        }

        private void MakeFast(SailSelection sail) =>
            Order($"Make the {English(sail)} fast!", $"¡Haz firme {Spanish(sail)}!", "Made fast!", "¡Firme!");

        private void Hoist(SailSelection sail, float change)
        {
            if (Mathf.Approximately(change, 0f)) return;
            bool furling = RiggingController.IsFurling(sail);
            if (change > 0f && furling) Order($"Unroll the {English(sail)}!", $"¡Desenrolla {Spanish(sail)}!", "Unrolling!", "¡Desenrollando!");
            else if (furling) Order($"Furl the {English(sail)}!", $"¡Enrolla {Spanish(sail)}!", "Furling!", "¡Enrollando!");
            else if (change > 0f) Order($"Hoist the {English(sail)}!", $"¡Iza {Spanish(sail)}!", "Hoisting!", "¡Izando!");
            else Order($"Lower the {English(sail)}!", $"¡Arría {Spanish(sail)}!", "Coming down!", "¡Arriando!");
        }

        private void Order(string english, string spanish, string englishReply, string spanishReply) =>
            chat.Order(Localization.Pick(english, spanish), Localization.Pick(englishReply, spanishReply), Time.time);

        private void Warn(string english, string spanish) => chat.Warn(Localization.Pick(english, spanish), Time.time);

        private static string English(SailSelection sail) => sail switch
        {
            SailSelection.Mainsail => "main",
            SailSelection.Jib => "jib",
            SailSelection.StormJib => "storm jib",
            SailSelection.GennakerSpinnaker => "gennaker",
            _ => "genoa"
        };

        private static string Spanish(SailSelection sail) => sail switch
        {
            SailSelection.Mainsail => "mayor",
            SailSelection.Jib => "foque",
            SailSelection.StormJib => "tormentín",
            SailSelection.GennakerSpinnaker => "gennaker",
            _ => "génova"
        };

        private void Remember()
        {
            mainTrim = rigging.MainsailTrim;
            headTrim = rigging.HeadsailTrim;
            mainHoist = rigging.MainsailHoist;
            headHoist = rigging.HeadsailHoist;
            reefs = rigging.ReefLevel;
            mainSecured = rigging.MainsailSecured;
            headSecured = rigging.HeadsailSecured;
            anchorDown = rigging.AnchorDeployed;
            anchorState = anchor.State;
            moored = mooring.IsMoored;
            engine = rigging.EngineEngaged;
            pilot = boat.Autopilot.Mode;
            leeward = boat.LeewardSide;
        }
    }
}
