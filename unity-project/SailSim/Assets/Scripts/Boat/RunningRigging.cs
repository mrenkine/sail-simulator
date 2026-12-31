using System.Collections.Generic;
using SailSim.Core;
using UnityEngine;

namespace SailSim.Boat
{
    /// <summary>Draws the ropes that move: sheets, halyards, furling line, vang, preventer and the tail in the crew's hands.</summary>
    [DefaultExecutionOrder(50)]
    public sealed class RunningRigging : MonoBehaviour
    {
        private const int SagSteps = 7;
        private static readonly Color Red = new(0.72f, 0.1f, 0.1f);
        private static readonly Color Blue = new(0.12f, 0.25f, 0.65f);
        private static readonly Color Green = new(0.1f, 0.45f, 0.22f);
        private static readonly Color White = new(0.85f, 0.85f, 0.8f);
        private static readonly Color Orange = new(0.9f, 0.45f, 0.08f);

        private readonly List<Vector3> path = new();
        private Material material;
        private SailRigView sails;
        private RiggingController rigging;
        private LineRenderer mainsheet, mainsheetTail, mainHalyard, headHalyard, halyardTail, outhaul, vang, preventer, furlingLine, handTail;
        private readonly LineRenderer[] headsheets = new LineRenderer[2];
        private Vector3? handFrom;
        private Vector3 hand;

        public void Set(Material ropeMaterial)
        {
            material = ropeMaterial;
            sails = GetComponent<SailRigView>();
            rigging = GetComponentInParent<RiggingController>();
            mainsheet = Rope("Mainsheet", Red);
            mainsheetTail = Rope("Mainsheet lead", Red);
            mainHalyard = Rope("Main halyard", Blue);
            headHalyard = Rope("Headsail halyard", White);
            halyardTail = Rope("Halyard lead", Blue);
            outhaul = Rope("Reef line", White);
            vang = Rope("Boom vang", Blue);
            preventer = Rope("Preventer", Orange);
            furlingLine = Rope("Furling line", White);
            handTail = Rope("Tail in hand", White);
            headsheets[0] = Rope("Port headsail sheet", Green);
            headsheets[1] = Rope("Starboard headsail sheet", Green);

            // These never move.
            Vector3 mastFoot = new(0.1f, CruiserModel.RoofTop(0.85f) + 0.04f, 0.85f);
            Lead(mainsheetTail, new Vector3(0f, SheetBase.y, SheetBase.z), CruiserModel.RoofWinch(-1f));
            Lead(halyardTail, new Vector3(0.1f, 2.6f, 0.86f), mastFoot, new Vector3(0.45f, CruiserModel.RoofTop(0.3f) + 0.02f, 0.3f), CruiserModel.RoofWinch(1f));
            Begin(new Vector3(-0.08f, 1.5f, 4.85f));
            foreach (float z in new[] { 3.7f, 2.3f, 0.8f, -0.7f, -2.0f })
                path.Add(new Vector3(-(CruiserModel.HalfBeam(z) - 0.12f), CruiserModel.Sheer(z) + 0.09f, z));
            path.Add(FurlingCleat);
            End(furlingLine);
        }

        private static Vector3 SheetBase => new(0f, CruiserModel.RoofTop(-1.05f) + 0.05f, -1.05f);
        public static Vector3 FurlingCleat => new(-1.07f, 1.4f, -2.3f);

        /// <summary>The rope between a winch and the hand that holds it, in the boat's space, or null for none.</summary>
        public void SetTail(Vector3? from, Vector3 to)
        {
            handFrom = from;
            hand = to;
        }

        private void LateUpdate()
        {
            // Four parts between the boom and the coachroof.
            Vector3 onBoom = sails.BoomPoint(2.3f), onRoof = SheetBase;
            Vector3 apart = Vector3.right * 0.05f;
            Lead(mainsheet, onRoof - apart, onBoom - apart, onRoof - apart * 0.3f, onBoom + apart * 0.3f, onRoof + apart, onBoom + apart);
            Lead(vang, new Vector3(0f, CruiserModel.RoofTop(0.85f) + 0.06f, 0.9f), sails.BoomPoint(1.2f));

            bool mainUp = rigging.MainsailHoist > 0.02f;
            mainHalyard.enabled = true;
            Lead(mainHalyard, mainUp ? sails.MainHead : new Vector3(0f, 2.45f, 0.9f), new Vector3(0f, 13.15f, 0.92f));
            outhaul.enabled = mainUp;
            if (mainUp) Lead(outhaul, sails.MainClew, sails.BoomPoint(4.15f));

            bool furling = RiggingController.IsFurling(rigging.SetHeadsail);
            bool headUp = rigging.HeadsailHoist > 0.02f;
            furlingLine.enabled = furling;
            headHalyard.enabled = !furling;
            if (!furling) Lead(headHalyard, headUp ? sails.HeadsailHead : new Vector3(0f, 1.6f, 4.85f), new Vector3(0f, 12.85f, 1.12f));

            preventer.enabled = rigging.MainsailSecured && mainUp;
            if (preventer.enabled)
            {
                float side = sails.BoomAngleDeg >= 0f ? -1f : 1f;
                const float z = 1.7f;
                Lead(preventer, sails.BoomPoint(3f), new Vector3(side * (CruiserModel.HalfBeam(z) - 0.08f), CruiserModel.Sheer(z) + 0.06f, z));
            }

            // The sheet on the side of the sail is tight, and the other one hangs loose around the mast.
            float tight = sails.HeadsailAngleDeg >= 0f ? -1f : 1f;
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                headsheets[i].enabled = headUp || furling;
                if (!headsheets[i].enabled) continue;
                Vector3 car = new(side * 1.27f, CruiserModel.Deck(1.27f, -0.2f) + 0.1f, -0.2f);
                Begin(sails.HeadsailClew);
                if (side == tight || !headUp) Sag(car, headUp ? 0.02f : 0.25f);
                else
                {
                    Sag(new Vector3(side * 0.2f, Mathf.Min(sails.HeadsailClew.y, 2.2f), 1.25f), 0.15f);
                    Sag(car, 0.35f);
                }
                Sag(new Vector3(side * 1.25f, 1.28f, -2.3f), 0.02f);
                path.Add(CruiserModel.CoamingWinch(side));
                End(headsheets[i]);
            }

            handTail.enabled = handFrom.HasValue;
            if (!handFrom.HasValue) return;
            Begin(handFrom.Value);
            Sag(hand, 0.03f);
            Sag(new Vector3(hand.x * 0.7f, CruiserModel.CockpitFloor + 0.05f, hand.z - 0.15f), -0.05f);
            End(handTail);
        }

        private LineRenderer Rope(string ropeName, Color color)
        {
            var rope = new GameObject(ropeName).AddComponent<LineRenderer>();
            rope.transform.SetParent(transform, false);
            rope.useWorldSpace = false;
            // Thicker than real ones, so that they show on a television.
            rope.widthMultiplier = 0.032f;
            rope.numCornerVertices = 2;
            rope.sharedMaterial = material;
            rope.generateLightingData = true;
            var properties = new MaterialPropertyBlock();
            properties.SetColor("_Color", color);
            rope.SetPropertyBlock(properties);
            return rope;
        }

        private void Begin(Vector3 from)
        {
            path.Clear();
            path.Add(from);
        }

        /// <summary>Hangs from the last point to the next one.</summary>
        private void Sag(Vector3 to, float depth)
        {
            Vector3 from = path[^1];
            for (int i = 1; i <= SagSteps; i++)
            {
                float t = (float)i / SagSteps;
                path.Add(Vector3.Lerp(from, to, t) + Vector3.down * (depth * 4f * t * (1f - t)));
            }
        }

        private void End(LineRenderer rope)
        {
            rope.positionCount = path.Count;
            for (int i = 0; i < path.Count; i++) rope.SetPosition(i, path[i]);
        }

        private static void Lead(LineRenderer rope, params Vector3[] points)
        {
            rope.positionCount = points.Length;
            rope.SetPositions(points);
        }
    }
}
