using SailSim.Core;
using UnityEngine;

namespace SailSim.Boat
{
    /// <summary>The wind vane and the spinning cups of the anemometer at the top of the mast.</summary>
    public sealed class MastheadInstruments : MonoBehaviour
    {
        private const float CupRadiusMeters = 0.42f;

        [SerializeField] private PhysicsEngine physicsEngine;
        [SerializeField] private Material metalMaterial;
        [Tooltip("Unlit, so that the vane shows against the sky.")]
        [SerializeField] private Material vaneMaterial;
        [SerializeField] private Vector3 mastheadPosition = new(0f, 13.5f, 1f);

        private Transform vane;
        private Transform cups;

        /// <summary>The direction the vane points, compared with the bow. It points into the wind.</summary>
        public float VaneAngleDeg => Mathf.DeltaAngle(0f, vane.localEulerAngles.y);
        public float CupsAngleDeg => cups.localEulerAngles.y;

        private void Awake()
        {
            var red = new Color(0.95f, 0.15f, 0.1f);
            var black = new Color(0.08f, 0.08f, 0.08f);

            Part(transform, PrimitiveType.Cylinder, mastheadPosition + Vector3.up * 0.3f, Vector3.up, 0.05f, 0.6f, metalMaterial, null);
            vane = Pivot("Wind vane", mastheadPosition + Vector3.up * 0.6f);
            Part(vane, PrimitiveType.Cylinder, Vector3.zero, Vector3.forward, 0.05f, 1.3f, vaneMaterial, black);
            Part(vane, PrimitiveType.Sphere, Vector3.forward * 0.65f, Vector3.forward, 0.16f, 0.4f, vaneMaterial, red);
            Transform tail = Part(vane, PrimitiveType.Sphere, Vector3.back * 0.55f, Vector3.up, 0.04f, 0.45f, vaneMaterial, red);
            tail.localScale = new Vector3(0.04f, 0.4f, 0.5f);

            // The cups stand on their own arm, ahead of the mast.
            Vector3 arm = mastheadPosition + Vector3.forward * 0.8f;
            Part(transform, PrimitiveType.Cylinder, mastheadPosition + Vector3.forward * 0.4f, Vector3.forward, 0.04f, 0.8f, metalMaterial, null);
            Part(transform, PrimitiveType.Cylinder, arm + Vector3.up * 0.12f, Vector3.up, 0.04f, 0.25f, metalMaterial, null);
            cups = Pivot("Anemometer cups", arm + Vector3.up * 0.25f);
            for (int i = 0; i < 3; i++)
            {
                Vector3 direction = Quaternion.Euler(0f, i * 120f, 0f) * Vector3.forward;
                Part(cups, PrimitiveType.Cylinder, direction * (CupRadiusMeters * 0.5f), direction, 0.03f, CupRadiusMeters, metalMaterial, null);
                Part(cups, PrimitiveType.Sphere, direction * CupRadiusMeters, direction, 0.2f, 0.2f, vaneMaterial, i == 0 ? red : black);
            }
        }

        private void LateUpdate()
        {
            float knots = physicsEngine.ApparentWindSpeedKnots;
            // The vane settles faster in more wind.
            vane.localRotation = Quaternion.Slerp(vane.localRotation, Quaternion.Euler(0f, physicsEngine.ApparentWindAngleDeg, 0f),
                1f - Mathf.Exp(-(0.5f + knots * 0.4f) * Time.deltaTime));
            // Real cups turn too fast to follow on a screen, so these turn slower but in proportion to the wind.
            cups.Rotate(0f, knots * 25f * Time.deltaTime, 0f, Space.Self);
        }

        private Transform Pivot(string pivotName, Vector3 position)
        {
            Transform pivot = new GameObject(pivotName).transform;
            pivot.SetParent(transform, false);
            pivot.localPosition = position;
            return pivot;
        }

        private static Transform Part(
            Transform parent, PrimitiveType shape, Vector3 position, Vector3 axis, float width, float length, Material material, Color? color)
        {
            GameObject part = GameObject.CreatePrimitive(shape);
            Collider unwanted = part.GetComponent<Collider>();
            if (unwanted != null)
            {
                unwanted.enabled = false;
                Destroy(unwanted);
            }
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localRotation = Quaternion.FromToRotation(Vector3.up, axis);
            // A cylinder is two units tall and a sphere is one.
            part.transform.localScale = new Vector3(width, shape == PrimitiveType.Cylinder ? length * 0.5f : length, width);
            var partRenderer = part.GetComponent<Renderer>();
            partRenderer.sharedMaterial = material;
            if (color is { } tint)
            {
                var properties = new MaterialPropertyBlock();
                properties.SetColor("_Color", tint);
                partRenderer.SetPropertyBlock(properties);
            }
            return part.transform;
        }
    }
}
