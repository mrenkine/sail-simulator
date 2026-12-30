using UnityEngine;

namespace SailSim.Boat
{
    /// <summary>Draws the anchor and its chain: stowed on the bow roller, on its way, or holding on the seabed.</summary>
    public sealed class AnchorView : MonoBehaviour
    {
        private const int ChainPoints = 20;
        // The anchor tips over the roller during the first part of the way down.
        private const float TipOverMeters = 0.5f;

        private static readonly Vector3 Stowed = new(0f, 1.46f, 4.72f);
        private static readonly Quaternion StowedRotation = Quaternion.Euler(-90f, 0f, 0f);
        /// <summary>Where the chain leaves the boat.</summary>
        private static readonly Vector3 Roller = new(0f, 1.42f, 5.38f);

        private readonly Vector3[] points = new Vector3[ChainPoints];
        private Anchor anchor;
        private Transform model;
        private LineRenderer chain;
        private Vector3 aside;

        /// <summary>The anchor in world space.</summary>
        public Vector3 AnchorPosition => model.position;

        public void Set(Anchor source, Transform anchorModel, Material material)
        {
            anchor = source;
            model = anchorModel;
            chain = new GameObject("Anchor chain").AddComponent<LineRenderer>();
            chain.transform.SetParent(transform, false);
            chain.positionCount = ChainPoints;
            chain.widthMultiplier = 0.045f;
            chain.sharedMaterial = material;
            chain.generateLightingData = true;
            var properties = new MaterialPropertyBlock();
            properties.SetColor("_Color", new Color(0.55f, 0.57f, 0.6f));
            chain.SetPropertyBlock(properties);
        }

        private void LateUpdate()
        {
            float lowered = anchor.LoweredMeters;
            float tipped = Mathf.SmoothStep(0f, 1f, lowered / TipOverMeters);
            Vector3 roller = transform.TransformPoint(Roller);
            bool onBottom = anchor.State is AnchorState.Holding or AnchorState.Dragging;

            // Once it has bitten, the boat swings and the anchor stays behind.
            Vector3 target = onBottom
                ? new Vector3(anchor.SeabedPoint.x - roller.x, 0f, anchor.SeabedPoint.y - roller.z)
                : Vector3.zero;
            aside = onBottom ? target : Vector3.MoveTowards(aside, target, 12f * Time.deltaTime);

            Vector3 hanging = roller + aside + Vector3.down * Mathf.Max(0f, lowered - TipOverMeters);
            Quaternion upright = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
            model.SetPositionAndRotation(
                Vector3.Lerp(transform.TransformPoint(Stowed), hanging, tipped),
                Quaternion.Slerp(transform.rotation * StowedRotation, upright, tipped));

            chain.enabled = lowered > TipOverMeters;
            if (!chain.enabled) return;
            // A slack chain drops straight down from the bow, and a tight one leads towards the anchor.
            float bend = Mathf.Lerp(8f, 1.5f, anchor.ChainTension);
            for (int i = 0; i < ChainPoints; i++)
            {
                // Closer together by the bow, where the chain can be seen.
                float along = Mathf.Pow((float)i / (ChainPoints - 1), 2f);
                Vector3 point = Vector3.Lerp(roller, model.position, along);
                point.y = Mathf.Lerp(model.position.y, roller.y, Mathf.Pow(1f - along, bend));
                points[i] = aside.sqrMagnitude > 0.25f ? point : Vector3.Lerp(roller, model.position, along);
            }
            chain.SetPositions(points);
        }
    }
}
