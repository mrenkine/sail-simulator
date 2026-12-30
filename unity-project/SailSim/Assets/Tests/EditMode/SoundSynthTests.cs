using System.Linq;
using NUnit.Framework;
using SailSim.Sound;
using UnityEngine;

namespace SailSim.Tests.EditMode
{
    public sealed class SoundSynthTests
    {
        [Test]
        public void Sounds_AreAudibleAndNeverClip()
        {
            foreach (float[] sound in new[]
                     { SoundSynth.Wind(), SoundSynth.Howl(), SoundSynth.Flogging(), SoundSynth.Winch(), SoundSynth.Rope(), SoundSynth.Thud() })
            {
                Assert.IsFalse(sound.Any(s => float.IsNaN(s) || Mathf.Abs(s) > 0.901f));
                Assert.Greater(Mathf.Sqrt(sound.Average(s => s * s)), 0.03f);
            }
        }

        [Test]
        public void Wind_RepeatsWithoutAClick()
        {
            float[] sound = SoundSynth.Wind();
            float largestStep = 0f;
            for (int i = 1; i < sound.Length; i++) largestStep = Mathf.Max(largestStep, Mathf.Abs(sound[i] - sound[i - 1]));
            Assert.LessOrEqual(Mathf.Abs(sound[0] - sound[^1]), largestStep);
        }
    }
}
