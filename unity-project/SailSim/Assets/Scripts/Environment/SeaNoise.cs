using UnityEngine;

namespace SailSim.Environment
{
    /// <summary>A seamless texture for the sea and sky: ripple slopes in red and green, foam in blue, clouds in alpha.</summary>
    public static class SeaNoise
    {
        private const int Size = 256;

        public static Texture2D Create()
        {
            float[] ripples = Fractal(seed: 3, cells: 8, octaves: 4, fade: 0.55f);
            float[] foam = Fractal(seed: 11, cells: 10, octaves: 4, fade: 0.7f);
            float[] clouds = Fractal(seed: 23, cells: 4, octaves: 6, fade: 0.52f);
            var pixels = new Color32[Size * Size];
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    int i = y * Size + x;
                    float slopeX = ripples[y * Size + (x + 1) % Size] - ripples[y * Size + (x + Size - 1) % Size];
                    float slopeY = ripples[(y + 1) % Size * Size + x] - ripples[(y + Size - 1) % Size * Size + x];
                    pixels[i] = new Color(0.5f + slopeX * 4f, 0.5f + slopeY * 4f, foam[i], clouds[i]);
                }
            }
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, true, true)
            {
                name = "Sea noise", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8
            };
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }

        /// <summary>Layers of smooth noise from coarse to fine, stretched to fill 0 to 1.</summary>
        private static float[] Fractal(int seed, int cells, int octaves, float fade)
        {
            var random = new System.Random(seed);
            var result = new float[Size * Size];
            float weight = 1f;
            for (int octave = 0; octave < octaves; octave++, cells *= 2, weight *= fade)
            {
                var grid = new float[cells * cells];
                for (int i = 0; i < grid.Length; i++) grid[i] = (float)random.NextDouble();
                for (int y = 0; y < Size; y++)
                {
                    float gy = (float)y * cells / Size;
                    int y0 = (int)gy, y1 = (y0 + 1) % cells;
                    float ty = Mathf.SmoothStep(0f, 1f, gy - y0);
                    for (int x = 0; x < Size; x++)
                    {
                        float gx = (float)x * cells / Size;
                        int x0 = (int)gx, x1 = (x0 + 1) % cells;
                        float tx = Mathf.SmoothStep(0f, 1f, gx - x0);
                        result[y * Size + x] += weight * Mathf.Lerp(
                            Mathf.Lerp(grid[y0 * cells + x0], grid[y0 * cells + x1], tx),
                            Mathf.Lerp(grid[y1 * cells + x0], grid[y1 * cells + x1], tx), ty);
                    }
                }
            }
            float min = Mathf.Min(result), max = Mathf.Max(result);
            for (int i = 0; i < result.Length; i++) result[i] = Mathf.InverseLerp(min, max, result[i]);
            return result;
        }
    }
}
