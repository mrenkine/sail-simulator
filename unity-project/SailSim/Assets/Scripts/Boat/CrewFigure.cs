using System.Collections.Generic;
using UnityEngine;

namespace SailSim.Boat
{
    /// <summary>
    /// One jointed person made of simple parts, about 1.75 m tall. It is told where the feet, hips and hands go
    /// and bends the elbows and knees to reach. Everything is in the boat's space.
    /// </summary>
    public sealed class CrewFigure
    {
        public const float StandingHips = 0.92f;
        private const float SpineLength = 0.5f, UpperArm = 0.3f, Forearm = 0.33f, Thigh = 0.45f, Shin = 0.46f;

        private readonly Transform parent;
        private readonly Material material;
        private readonly List<Mesh> meshes = new();
        private readonly Transform torso, head;
        private readonly Transform[] upperArms = new Transform[2], forearms = new Transform[2], thighs = new Transform[2], shins = new Transform[2];

        /// <summary>Where the hands really are, port first.</summary>
        public Vector3[] Hands { get; } = new Vector3[2];

        /// <summary>In the world.</summary>
        public Vector3 HeadPosition => head.position;

        public CrewFigure(string figureName, Transform boat, Material partMaterial, Color jacket, Color trousers, Color lifejacket)
        {
            parent = boat;
            material = partMaterial;
            Color skin = new(0.8f, 0.58f, 0.45f), dark = new(0.09f, 0.09f, 0.11f);

            var body = new PartsMesh();
            body.Turned(Vector3.zero, 1f, 0.66f, new Vector2(0f, -0.13f), new Vector2(0.13f, -0.12f), new Vector2(0.18f, -0.03f), new Vector2(0.17f, 0.12f),
                new Vector2(0.2f, 0.32f), new Vector2(0.21f, 0.43f), new Vector2(0.16f, 0.51f), new Vector2(0.075f, 0.55f), new Vector2(0.07f, 0.61f), new Vector2(0f, 0.62f));
            torso = Part(figureName + " torso", body, jacket);
            var vest = new PartsMesh();
            foreach (float side in new[] { -1f, 1f })
                vest.Path(0.042f, new Vector3(side * 0.09f, 0.1f, 0.115f), new Vector3(side * 0.1f, 0.38f, 0.14f), new Vector3(side * 0.1f, 0.53f, 0.02f), new Vector3(0f, 0.53f, -0.1f));
            vest.Tube(new Vector3(-0.1f, 0.18f, 0.13f), new Vector3(0.1f, 0.18f, 0.13f), 0.02f);
            Part(figureName + " lifejacket", vest, lifejacket).SetParent(torso, false);

            var face = new PartsMesh();
            face.Ball(new Vector3(0f, 0.12f, 0.01f), new Vector3(0.078f, 0.115f, 0.095f));
            face.Ball(new Vector3(0f, 0.11f, 0.105f), new Vector3(0.014f, 0.022f, 0.02f));
            head = Part(figureName + " head", face, skin);
            var cap = new PartsMesh();
            cap.Turned(new Vector3(0f, 0.15f, 0f), 1f, 1.18f, new Vector2(0.086f, -0.02f), new Vector2(0.088f, 0.03f), new Vector2(0.07f, 0.075f), new Vector2(0.035f, 0.098f), new Vector2(0f, 0.102f));
            cap.Box(new Vector3(-0.06f, 0.145f, 0.08f), new Vector3(0.06f, 0.157f, 0.18f));
            Part(figureName + " cap", cap, lifejacket).SetParent(head, false);

            for (int i = 0; i < 2; i++)
            {
                upperArms[i] = Limb(figureName + " upper arm", UpperArm, 0.062f, 0.05f, jacket);
                forearms[i] = Limb(figureName + " forearm", Forearm - 0.05f, 0.05f, 0.038f, jacket);
                var glove = new PartsMesh();
                glove.Ball(new Vector3(0f, Forearm, 0f), new Vector3(0.036f, 0.06f, 0.044f));
                Part(figureName + " hand", glove, skin).SetParent(forearms[i], false);
                thighs[i] = Limb(figureName + " thigh", Thigh, 0.088f, 0.064f, trousers);
                shins[i] = Limb(figureName + " shin", Shin - 0.04f, 0.066f, 0.05f, trousers);
                var boot = new PartsMesh();
                boot.Ball(new Vector3(0f, Shin - 0.03f, 0.05f), new Vector3(0.05f, 0.05f, 0.135f));
                Part(figureName + " boot", boot, dark).SetParent(shins[i], false);
            }
        }

        public void Destroy()
        {
            foreach (Mesh mesh in meshes) Object.Destroy(mesh);
        }

        /// <param name="lean">How far the back bends forward, in degrees.</param>
        /// <param name="up">Which way the person stands, which is not quite the mast's when the boat heels.</param>
        public void Pose(Vector3 hips, Vector3 leftFoot, Vector3 rightFoot, float yawDeg, float lean, float headYawDeg, Vector3 up, Vector3 leftHand, Vector3 rightHand)
        {
            Quaternion facing = Quaternion.FromToRotation(Vector3.up, up) * Quaternion.Euler(0f, yawDeg, 0f);
            Quaternion back = facing * Quaternion.Euler(lean, 0f, 0f);
            torso.SetLocalPositionAndRotation(hips, back);
            head.SetLocalPositionAndRotation(hips + back * new Vector3(0f, 0.59f, 0.01f), facing * Quaternion.Euler(lean * 0.3f, headYawDeg, 0f));

            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                Vector3 shoulder = hips + back * new Vector3(side * 0.2f, SpineLength - 0.05f, 0f);
                Hands[i] = Bend(upperArms[i], forearms[i], shoulder, i == 0 ? leftHand : rightHand, UpperArm, Forearm,
                    back * new Vector3(side * 0.7f, -1f, -0.4f), back * Vector3.forward);
                Vector3 hip = hips + facing * new Vector3(side * 0.095f, -0.06f, 0f);
                Bend(thighs[i], shins[i], hip, (i == 0 ? leftFoot : rightFoot) + up * 0.07f, Thigh, Shin - 0.03f,
                    facing * new Vector3(side * 0.15f, 0f, 1f), facing * Vector3.forward);
            }
        }

        /// <summary>Places two bones from a joint to a target, with the middle joint towards the hint. Returns where they end.</summary>
        private static Vector3 Bend(Transform upper, Transform lower, Vector3 root, Vector3 target, float upperLength, float lowerLength, Vector3 hint, Vector3 front)
        {
            Vector3 toTarget = target - root;
            float distance = Mathf.Clamp(toTarget.magnitude, Mathf.Abs(upperLength - lowerLength) + 0.02f, (upperLength + lowerLength) * 0.995f);
            Vector3 direction = toTarget.sqrMagnitude > 1e-6f ? toTarget.normalized : Vector3.down;
            float along = (upperLength * upperLength - lowerLength * lowerLength + distance * distance) / (2f * distance);
            float bulge = Mathf.Sqrt(Mathf.Max(0f, upperLength * upperLength - along * along));
            Vector3 middle = root + direction * along + Vector3.ProjectOnPlane(hint, direction).normalized * bulge;
            Vector3 end = root + direction * distance;
            Aim(upper, root, middle, front);
            Aim(lower, middle, end, front);
            return end;
        }

        private static void Aim(Transform bone, Vector3 from, Vector3 to, Vector3 front)
        {
            Vector3 along = (to - from).normalized;
            Vector3 forward = Vector3.ProjectOnPlane(front, along);
            if (forward.sqrMagnitude < 1e-4f) forward = Vector3.ProjectOnPlane(Vector3.up, along);
            bone.SetLocalPositionAndRotation(from, Quaternion.LookRotation(forward, along));
        }

        private Transform Limb(string partName, float length, float from, float to, Color color)
        {
            var limb = new PartsMesh();
            limb.Turned(Vector3.zero, 1f, 1f, new Vector2(0f, -from * 0.9f), new Vector2(from * 0.75f, -from * 0.6f), new Vector2(from, 0f),
                new Vector2(to, length), new Vector2(to * 0.75f, length + to * 0.6f), new Vector2(0f, length + to * 0.9f));
            return Part(partName, limb, color);
        }

        private Transform Part(string partName, PartsMesh parts, Color color)
        {
            Mesh mesh = parts.Build(partName);
            meshes.Add(mesh);
            var part = new GameObject(partName);
            part.transform.SetParent(parent, false);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            var partRenderer = part.AddComponent<MeshRenderer>();
            partRenderer.sharedMaterial = material;
            var properties = new MaterialPropertyBlock();
            properties.SetColor("_Color", color);
            partRenderer.SetPropertyBlock(properties);
            return part.transform;
        }
    }
}
