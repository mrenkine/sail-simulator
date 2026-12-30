using System;
using UnityEngine;

namespace SailSim.Sound
{
    /// <summary>Makes the game's sounds from filtered noise, so that no recordings or licences are needed.</summary>
    public static class SoundSynth
    {
        public const int SampleRate = 22050;
        private const float FadeSeconds = 0.25f;

        /// <summary>A soft rush with slow swells.</summary>
        public static float[] Wind() => Loop(9f, 1, (noise, time) =>
        {
            float swell = 0.75f + 0.17f * Mathf.Sin(time * 1.1f) + 0.08f * Mathf.Sin(time * 2.9f + 1f);
            return noise.Low(0.035f + 0.02f * swell) * swell;
        });

        /// <summary>The howl of the rigging in strong wind: noise that rings at a wandering pitch.</summary>
        public static float[] Howl() => Loop(7f, 2, (noise, time) =>
            noise.Ring(430f + 60f * Mathf.Sin(time * 0.9f) + 25f * Mathf.Sin(time * 2.3f), 0.995f));

        /// <summary>A flogging sail: uneven cracks of cloth, about seven a second.</summary>
        public static float[] Flogging()
        {
            float next = 0f, start = 0f, strength = 1f;
            return Loop(5f, 3, (noise, time) =>
            {
                if (time >= next)
                {
                    start = time;
                    strength = 0.55f + 0.45f * noise.Uniform();
                    next = time + 0.09f + 0.11f * noise.Uniform();
                }
                float age = time - start;
                float crack = noise.Low(0.35f) * Mathf.Exp(-age * 45f);
                float thump = Mathf.Sin(age * 2f * Mathf.PI * 85f) * Mathf.Exp(-age * 28f) * 0.35f;
                return strength * Mathf.Clamp01(age * 400f) * (crack + thump);
            });
        }

        /// <summary>The pawls of a winch, clicking as it turns.</summary>
        public static float[] Winch() => Loop(1f, 4, (noise, time) =>
        {
            float age = Mathf.Repeat(time, 0.1f);
            float metal = Mathf.Sin(age * 2f * Mathf.PI * 2300f) + 0.6f * Mathf.Sin(age * 2f * Mathf.PI * 3700f);
            return (metal * 0.5f + noise.White() * 0.5f) * Mathf.Exp(-age * 160f);
        }, fade: false);

        /// <summary>A rope running through blocks.</summary>
        public static float[] Rope() => Loop(3f, 5, (noise, time) =>
            (noise.White() - noise.Low(0.25f)) * (0.7f + 0.3f * Mathf.Sin(time * 2f * Mathf.PI * 11f)));

        /// <summary>A sail filling with a clap, or the boom stopping at the end of its swing.</summary>
        public static float[] Thud()
        {
            var noise = new Noise(6);
            var samples = new float[(int)(0.6f * SampleRate)];
            for (int i = 0; i < samples.Length; i++)
            {
                float age = (float)i / SampleRate;
                samples[i] = Mathf.Clamp01(age * 300f) * (
                    Mathf.Sin(age * 2f * Mathf.PI * (60f + 50f * Mathf.Exp(-age * 20f))) * Mathf.Exp(-age * 9f) +
                    noise.Low(0.3f) * 2f * Mathf.Exp(-age * 35f));
            }
            return Normalize(samples);
        }

        private sealed class Noise
        {
            private readonly System.Random random;
            private float low, ring1, ring2;

            public Noise(int seed) => random = new System.Random(seed);

            public float Uniform() => (float)random.NextDouble();
            public float White() => Uniform() * 2f - 1f;

            /// <summary>Noise without its high part. A smaller amount leaves a deeper sound.</summary>
            public float Low(float amount) => low += amount * (White() - low);

            /// <summary>Noise that resonates at a frequency.</summary>
            public float Ring(float frequency, float sharpness)
            {
                float value = White() + 2f * sharpness * Mathf.Cos(2f * Mathf.PI * frequency / SampleRate) * ring1
                              - sharpness * sharpness * ring2;
                ring2 = ring1;
                ring1 = value;
                return value;
            }
        }

        /// <summary>Blends the end into the start, so that the sound repeats without a click.</summary>
        private static float[] Loop(float seconds, int seed, Func<Noise, float, float> sample, bool fade = true)
        {
            var noise = new Noise(seed);
            int length = (int)(seconds * SampleRate);
            int overlap = fade ? (int)(FadeSeconds * SampleRate) : 0;
            var raw = new float[length + overlap];
            for (int i = 0; i < raw.Length; i++) raw[i] = sample(noise, (float)i / SampleRate);

            var samples = new float[length];
            Array.Copy(raw, samples, length);
            for (int i = 0; i < overlap; i++)
            {
                float mix = (float)i / overlap;
                samples[i] = raw[i] * Mathf.Sqrt(mix) + raw[length + i] * Mathf.Sqrt(1f - mix);
            }
            return Normalize(samples);
        }

        private static float[] Normalize(float[] samples)
        {
            float peak = 0f;
            foreach (float s in samples) peak = Mathf.Max(peak, Mathf.Abs(s));
            for (int i = 0; i < samples.Length; i++) samples[i] *= 0.9f / peak;
            return samples;
        }
    }
}
