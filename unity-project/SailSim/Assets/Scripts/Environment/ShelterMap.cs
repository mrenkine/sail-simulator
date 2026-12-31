using System;
using UnityEngine;

namespace SailSim.Environment
{
    /// <summary>How high the waves are compared with the open sea, on a grid. Outside the grid they are the same.</summary>
    public sealed class ShelterMap : IDisposable
    {
        private static readonly int TextureId = Shader.PropertyToID("_SeaShelter");
        private static readonly int AreaId = Shader.PropertyToID("_SeaShelterArea");

        private readonly Vector2 origin;
        private readonly float cell;
        private readonly int columns, rows;
        private readonly byte[] shares;
        private Texture2D texture;

        /// <param name="lines">One text for each row, running north, from A (no waves) to Z (as high as outside).</param>
        public ShelterMap(Vector2 origin, float cell, string[] lines)
        {
            this.origin = origin;
            this.cell = cell;
            rows = lines.Length;
            columns = lines[0].Length;
            shares = new byte[rows * columns];
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < columns; c++)
                    shares[r * columns + c] = (byte)Mathf.RoundToInt((lines[r][c] - 'A') / 25f * 255f);
        }

        public float Sample(Vector2 position)
        {
            float column = (position.x - origin.x) / cell, row = (position.y - origin.y) / cell;
            if (column < 0f || row < 0f || column > columns - 1 || row > rows - 1) return 1f;
            int c0 = (int)column, r0 = (int)row;
            int c1 = Mathf.Min(c0 + 1, columns - 1), r1 = Mathf.Min(r0 + 1, rows - 1);
            return Mathf.Lerp(
                Mathf.Lerp(shares[r0 * columns + c0], shares[r0 * columns + c1], column - c0),
                Mathf.Lerp(shares[r1 * columns + c0], shares[r1 * columns + c1], column - c0),
                row - r0) / 255f;
        }

        public void ShowToShaders()
        {
            if (texture == null)
            {
                texture = new Texture2D(columns, rows, TextureFormat.R8, false, true)
                {
                    name = "Shelter", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
                };
                texture.SetPixelData(shares, 0);
                texture.Apply(false, false);
            }
            Shader.SetGlobalTexture(TextureId, texture);
            Shader.SetGlobalVector(AreaId, new Vector4(
                origin.x - cell * 0.5f, origin.y - cell * 0.5f, 1f / (columns * cell), 1f / (rows * cell)));
        }

        public static void ShowNone() => Shader.SetGlobalVector(AreaId, Vector4.zero);

        public void Dispose()
        {
            if (texture == null) return;
            ShowNone();
            UnityEngine.Object.Destroy(texture);
        }
    }
}
