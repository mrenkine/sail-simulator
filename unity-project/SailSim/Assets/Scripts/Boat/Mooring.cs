using System.Collections.Generic;
using SailSim.World;
using UnityEngine;

namespace SailSim.Boat
{
    /// <summary>
    /// Ties the boat to a pontoon with a bow line, a stern line and two springs, and hangs the fenders out in port.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class Mooring : MonoBehaviour
    {
        private const float MaxSpeed = 0.9f, MaxGapMeters = 3.5f, MaxAngleDeg = 30f;
        private const float Stiffness = 9000f, Damping = 5000f, MaxTension = 15000f, HaulMetersPerSecond = 0.35f;
        private const float WorkSeconds = 5f, RefusalSeconds = 4f;
        private const int LineCount = 4, LinePoints = 9;

        [SerializeField] private Harbour harbour;
        [SerializeField] private Material ropeMaterial;
        [SerializeField] private Material fenderMaterial;

        // On board: along the boat, and how far ahead of that the line is made fast ashore.
        private static readonly (float z, float ahead)[] Lines = { (3.9f, 1.6f), (-4.3f, -1.6f), (0.6f, -4.2f), (-0.6f, 4.2f) };

        private readonly Vector2[] ashore = new Vector2[LineCount];
        private readonly float[] wanted = new float[LineCount];
        private readonly float[] lengths = new float[LineCount];
        private readonly LineRenderer[] ropes = new LineRenderer[LineCount];
        private readonly List<Renderer> fenders = new();
        private Mesh fenderMesh;
        private Rigidbody body;
        private float side = 1f;
        private float lastWork = -100f, lastRefusal = -100f;

        public bool IsMoored { get; private set; }
        /// <summary>Close, slow and parallel enough to tie up.</summary>
        public bool CanMoor { get; private set; }
        /// <summary>The player has just tried to tie up too far away or too fast.</summary>
        public bool JustRefused => Time.time - lastRefusal < RefusalSeconds;
        /// <summary>The lines are being passed or taken in.</summary>
        public bool HandlingLines => Time.time - lastWork < WorkSeconds;
        /// <summary>1 when the pontoon is to starboard and -1 when it is to port.</summary>
        public float Side => side;
        public bool FendersOut => fenders.Count > 0 && fenders[0].enabled;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            for (int i = 0; i < LineCount; i++)
            {
                LineRenderer rope = new GameObject("Mooring line").AddComponent<LineRenderer>();
                rope.transform.SetParent(transform, false);
                rope.widthMultiplier = 0.04f;
                rope.positionCount = LinePoints;
                rope.sharedMaterial = ropeMaterial;
                rope.generateLightingData = true;
                rope.enabled = false;
                var properties = new MaterialPropertyBlock();
                properties.SetColor("_Color", new Color(0.12f, 0.16f, 0.3f));
                rope.SetPropertyBlock(properties);
                ropes[i] = rope;
            }

            var shape = new PartsMesh { Color = new Color32(222, 226, 232, 255) };
            shape.Turned(Vector3.zero, 1f, 1f,
                new Vector2(0f, -0.34f), new Vector2(0.09f, -0.3f), new Vector2(0.125f, -0.2f), new Vector2(0.125f, 0.2f), new Vector2(0.09f, 0.3f), new Vector2(0f, 0.34f));
            shape.Color = new Color32(30, 44, 84, 255);
            shape.Tube(new Vector3(0f, 0.3f, 0f), new Vector3(0f, 0.8f, 0f), 0.012f, 3);
            fenderMesh = shape.Build("Fender");
            foreach (float x in new[] { -1f, 1f })
                foreach (float z in new[] { -3f, -0.4f, 2f })
                {
                    var fender = new GameObject("Fender");
                    fender.transform.SetParent(transform, false);
                    fender.transform.localPosition = new Vector3(x * (CruiserModel.HalfBeam(z) + 0.1f), CruiserModel.Sheer(z) - 0.68f, z);
                    fender.AddComponent<MeshFilter>().sharedMesh = fenderMesh;
                    var fenderRenderer = fender.AddComponent<MeshRenderer>();
                    fenderRenderer.sharedMaterial = fenderMaterial;
                    fenderRenderer.enabled = false;
                    fenders.Add(fenderRenderer);
                }
        }

        private void OnDestroy() => Destroy(fenderMesh);

        /// <summary>False when the harbour's file is missing.</summary>
        public bool HasBerth => harbour.HasBerth;

        /// <summary>Puts the boat in the visitors' berth, already tied up.</summary>
        public void PlaceInBerth()
        {
            harbour.Berth(LyingOff, out Vector2 position, out Vector2 heading);
            Quaternion rotation = Quaternion.LookRotation(new Vector3(heading.x, 0f, heading.y));
            body.position = transform.position = new Vector3(position.x, 0f, position.y);
            body.rotation = transform.rotation = rotation;
            body.linearVelocity = body.angularVelocity = Vector3.zero;
            IsMoored = false;
            Moor();
            lastWork = -100f;
        }

        /// <summary>Distance from the edge of the pontoon to the middle of the boat.</summary>
        private static float LyingOff => CruiserModel.HalfBeam(-0.8f) + HullContact.FenderMeters + 0.03f;

        public void Toggle()
        {
            if (IsMoored) CastOff();
            else if (!Moor()) lastRefusal = Time.time;
        }

        public void CastOff()
        {
            if (!IsMoored) return;
            IsMoored = false;
            lastWork = Time.time;
        }

        /// <summary>Forgets the lines without anybody handling them.</summary>
        public void Reset()
        {
            IsMoored = false;
            lastWork = lastRefusal = -100f;
        }

        public bool Moor()
        {
            if (IsMoored || !FindQuay(out Quay quay, out float along)) return false;
            Vector2 heading = Flat(transform.forward).normalized;
            float direction = Mathf.Sign(Vector2.Dot(heading, quay.Along));
            side = Vector2.Dot(new Vector2(heading.y, -heading.x), quay.Out) < 0f ? 1f : -1f;
            for (int i = 0; i < LineCount; i++)
            {
                float cleat = Mathf.Clamp(along + direction * (Lines[i].z + Lines[i].ahead), 0.4f, quay.Length - 0.4f);
                ashore[i] = quay.At(cleat, -0.15f);
                // As long as they are when the boat lies against the fenders.
                Vector2 cleatOnBoard = quay.At(along + direction * Lines[i].z, LyingOff - CruiserModel.HalfBeam(Lines[i].z));
                wanted[i] = Vector2.Distance(cleatOnBoard, ashore[i]);
                lengths[i] = Mathf.Max(wanted[i], Vector2.Distance(OnBoard(i), ashore[i]));
            }
            IsMoored = true;
            lastWork = Time.time;
            return true;
        }

        private static Vector2 Flat(Vector3 v) => new(v.x, v.z);

        private Vector3 Cleat(int line) => new(side * (CruiserModel.HalfBeam(Lines[line].z) - 0.08f), CruiserModel.Sheer(Lines[line].z) + 0.08f, Lines[line].z);

        private Vector2 OnBoard(int line) => Flat(transform.TransformPoint(Cleat(line)));

        private bool FindQuay(out Quay best, out float bestAlong)
        {
            best = default;
            bestAlong = 0f;
            if (Flat(body.linearVelocity).magnitude > MaxSpeed) return false;
            Vector2 here = Flat(transform.position), heading = Flat(transform.forward).normalized;
            float nearest = LyingOff + MaxGapMeters;
            foreach (Quay quay in harbour.Quays)
            {
                Vector2 offset = here - quay.From;
                float along = Vector2.Dot(offset, quay.Along), away = Vector2.Dot(offset, quay.Out);
                if (away < 0f || away > nearest || along < 1f || along > quay.Length - 1f) continue;
                if (Mathf.Abs(Vector2.Dot(heading, quay.Along)) < Mathf.Cos(MaxAngleDeg * Mathf.Deg2Rad)) continue;
                nearest = away;
                best = quay;
                bestAlong = along;
            }
            return best.Length > 0f;
        }

        private void FixedUpdate()
        {
            CanMoor = !IsMoored && FindQuay(out _, out _);
            if (!IsMoored) return;
            for (int i = 0; i < LineCount; i++)
            {
                lengths[i] = Mathf.MoveTowards(lengths[i], wanted[i], HaulMetersPerSecond * Time.fixedDeltaTime);
                Vector3 cleat = transform.TransformPoint(Cleat(i));
                Vector2 pull = ashore[i] - Flat(cleat);
                float stretch = pull.magnitude - lengths[i];
                if (stretch <= 0f) continue;
                pull.Normalize();
                // Pulls at the height of the centre of mass, so that the lines don't make the boat roll.
                var at = new Vector3(cleat.x, body.worldCenterOfMass.y, cleat.z);
                float opening = -Vector2.Dot(Flat(body.GetPointVelocity(at)), pull);
                Vector2 force = pull * Mathf.Clamp(Stiffness * stretch + Damping * opening, 0f, MaxTension);
                body.AddForceAtPosition(new Vector3(force.x, 0f, force.y), at);
            }
        }

        private void LateUpdate()
        {
            bool inPort = harbour.IsInside(Flat(transform.position));
            foreach (Renderer fender in fenders) fender.enabled = IsMoored || inPort;
            for (int i = 0; i < LineCount; i++)
            {
                ropes[i].enabled = IsMoored;
                if (!IsMoored) continue;
                Vector3 from = transform.TransformPoint(Cleat(i));
                var to = new Vector3(ashore[i].x, Harbour.QuayHeight + 0.1f, ashore[i].y);
                float slack = Mathf.Max(0f, lengths[i] - Vector2.Distance(Flat(from), ashore[i]));
                float sag = 0.04f + Mathf.Min(0.35f, slack * 0.8f);
                for (int p = 0; p < LinePoints; p++)
                {
                    float t = p / (LinePoints - 1f);
                    ropes[i].SetPosition(p, Vector3.Lerp(from, to, t) + Vector3.down * (sag * 4f * t * (1f - t)));
                }
            }
        }
    }
}
