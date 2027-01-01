using SailSim.Boat;
using UnityEngine;

namespace SailSim.World
{
    /// <summary>A simple ship for its size and kind, with the waterline at zero and the bow along z.</summary>
    public static class ShipModel
    {
        private const float SmallBoatMeters = 20f;
        private static readonly Color32 White = new(232, 234, 236, 255), Glass = new(26, 30, 36, 255), Steel = new(150, 155, 160, 255);
        private static readonly Color32[] Boxes =
        {
            new(150, 52, 40, 255), new(34, 78, 130, 255), new(196, 120, 40, 255), new(52, 110, 76, 255), new(186, 190, 194, 255), new(90, 60, 110, 255)
        };

        /// <summary>The number makes ships of the same kind look different, and each one always the same.</summary>
        public static void Add(PartsMesh mesh, ShipKind kind, float length, float beam, int number)
        {
            var random = new System.Random(number);
            if (length < SmallBoatMeters && (kind is ShipKind.Sailing or ShipKind.Pleasure or ShipKind.Unknown))
            {
                MooredBoat.Add(mesh, length, random, kind == ShipKind.Unknown ? null : kind == ShipKind.Sailing, beam);
                Lamps(mesh, length * 0.1f, length * 0.3f, length * (kind == ShipKind.Sailing ? 1.25f : 0.3f), beam * 0.5f);
                return;
            }

            float half = beam * 0.5f, side = Mathf.Clamp(length * 0.05f + 0.7f, 1.3f, 11f);
            float deck = side, house = Mathf.Clamp(length * 0.09f, 2.4f, 16f);
            MooredBoat.Hull(mesh, length, half, side, kind switch
            {
                ShipKind.Passenger => White,
                ShipKind.Tanker => new Color32(120, 36, 32, 255),
                ShipKind.Cargo => random.Next(2) == 0 ? new Color32(28, 44, 78, 255) : new Color32(34, 36, 40, 255),
                ShipKind.Work => new Color32(170, 60, 30, 255),
                _ => new Color32(36, 84, 130, 255)
            });
            switch (kind)
            {
                case ShipKind.Cargo:
                case ShipKind.Tanker:
                    Block(mesh, -0.44f * length, -0.33f * length, half * 0.8f, deck, house);
                    if (kind == ShipKind.Cargo)
                    {
                        float row = Mathf.Max(6.5f, length * 0.07f);
                        for (float z = -0.29f * length; z + row < 0.3f * length; z += row)
                            for (int column = -2; column < 2; column++)
                            {
                                float width = half * 0.42f;
                                mesh.Color = Boxes[random.Next(Boxes.Length)];
                                mesh.Box(new Vector3(column * width, deck, z), new Vector3((column + 0.95f) * width, deck + house * (0.25f + 0.13f * random.Next(4)), z + row * 0.95f));
                            }
                    }
                    else
                    {
                        mesh.Color = Steel;
                        foreach (float x in new[] { -0.25f, 0f, 0.25f })
                            mesh.Tube(new Vector3(x * half, deck + 1f, -0.3f * length), new Vector3(x * half, deck + 1f, 0.36f * length), 0.35f, 5);
                        mesh.Box(new Vector3(-half * 0.7f, deck, -0.01f * length), new Vector3(half * 0.7f, deck + 1.6f, 0.01f * length));
                    }
                    break;
                case ShipKind.Passenger:
                    for (int level = 0; level < 3; level++)
                        Block(mesh, (-0.42f + level * 0.04f) * length, (0.3f - level * 0.06f) * length, half * (0.88f - level * 0.08f), deck + level * house * 0.35f, house * 0.35f);
                    break;
                default:
                    Block(mesh, 0.02f * length, 0.22f * length, half * 0.7f, deck, house);
                    mesh.Color = Steel;
                    // The gear for the nets, or a crane.
                    foreach (float x in new[] { -0.6f, 0.6f })
                        mesh.Tube(new Vector3(x * half, deck, -0.38f * length), new Vector3(x * half, deck + house, -0.38f * length), length * 0.008f, 4);
                    mesh.Tube(new Vector3(-0.6f * half, deck + house, -0.38f * length), new Vector3(0.6f * half, deck + house, -0.38f * length), length * 0.008f, 4);
                    break;
            }
            float top = deck + house * 1.45f, mastZ = kind is ShipKind.Cargo or ShipKind.Tanker ? -0.38f * length : 0.12f * length;
            mesh.Color = Steel;
            mesh.Tube(new Vector3(0f, deck, mastZ), new Vector3(0f, top, mastZ), Mathf.Max(0.06f, length * 0.003f), 4);
            Lamps(mesh, mastZ, mastZ, top, half * 0.75f);
        }

        /// <summary>A white block with a band of windows near its top.</summary>
        private static void Block(PartsMesh mesh, float aft, float fore, float half, float bottom, float height)
        {
            mesh.Color = White;
            mesh.Box(new Vector3(-half, bottom, aft), new Vector3(half, bottom + height, fore));
            mesh.Color = Glass;
            mesh.Box(new Vector3(-half * 1.01f, bottom + height * 0.66f, aft - half * 0.01f), new Vector3(half * 1.01f, bottom + height * 0.86f, fore + half * 0.01f));
        }

        /// <summary>White on the mast, red to port and green to starboard. They shine at night.</summary>
        private static void Lamps(PartsMesh mesh, float mastZ, float sidesZ, float top, float half)
        {
            float size = Mathf.Max(0.09f, top * 0.014f);
            mesh.Detail = new Vector4(0f, 0f, -1f, 0f);
            Lamp(new Vector3(0f, top, mastZ), new Color32(255, 250, 235, 255));
            Lamp(new Vector3(-half, top * 0.5f, sidesZ), new Color32(255, 40, 30, 255));
            Lamp(new Vector3(half, top * 0.5f, sidesZ), new Color32(30, 230, 90, 255));
            mesh.Detail = Vector4.zero;

            void Lamp(Vector3 at, Color32 color)
            {
                mesh.Color = color;
                mesh.Box(at - Vector3.one * size, at + Vector3.one * size);
            }
        }
    }
}
