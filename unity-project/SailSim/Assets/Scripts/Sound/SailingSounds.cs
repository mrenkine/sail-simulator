using SailSim.Boat;
using SailSim.Core;
using UnityEngine;

namespace SailSim.Sound
{
    /// <summary>Plays the wind, the sails and the ropes according to what the boat is doing.</summary>
    public sealed class SailingSounds : MonoBehaviour
    {
        [SerializeField] private PhysicsEngine physicsEngine;
        [SerializeField] private RiggingController rigging;
        [SerializeField, Range(0f, 1f)] private float masterVolume = 0.8f;

        private AudioSource wind, howl, mainFlogging, headFlogging, winch, rope, thud;
        private float mainTrim, headTrim, mainHoist, headHoist;
        private int leewardSide;
        private bool mainWasFlogging, headWasFlogging;

        public float WindVolume => wind.volume;
        public float FloggingVolume => Mathf.Max(mainFlogging.volume, headFlogging.volume);
        public float WinchVolume => winch.volume;
        public float RopeVolume => rope.volume;

        private void Awake()
        {
            wind = Play("Wind", SoundSynth.Wind());
            howl = Play("Howl", SoundSynth.Howl());
            float[] flogging = SoundSynth.Flogging();
            mainFlogging = Play("Mainsail flogging", flogging);
            headFlogging = Play("Headsail flogging", flogging);
            headFlogging.pitch = 1.2f;
            headFlogging.time = 1.7f;
            winch = Play("Winch", SoundSynth.Winch());
            rope = Play("Rope", SoundSynth.Rope());
            thud = Play("Thud", SoundSynth.Thud(), loop: false);
        }

        private void Start() => Remember();

        private void OnDestroy()
        {
            AudioListener.pause = false;
            foreach (AudioSource source in new[] { wind, howl, mainFlogging, headFlogging, winch, rope, thud })
                if (source != null) Destroy(source.clip);
        }

        private void Update()
        {
            // The menu pauses the game.
            AudioListener.pause = Time.timeScale == 0f;
            if (Time.timeScale == 0f)
            {
                Remember();
                return;
            }

            float knots = physicsEngine.ApparentWindSpeedKnots;
            Fade(wind, 0.75f * Mathf.Pow(Mathf.Clamp01(knots / 35f), 1.2f));
            wind.pitch = Mathf.Lerp(0.7f, 1.5f, knots / 45f);
            Fade(howl, 0.35f * Mathf.InverseLerp(16f, 40f, knots));
            howl.pitch = Mathf.Lerp(0.8f, 1.5f, knots / 45f);

            float mainFlog = Flogging(physicsEngine.Mainsail, rigging.MainsailHoist, knots);
            float headFlog = Flogging(physicsEngine.Headsail, rigging.HeadsailHoist, knots);
            Fade(mainFlogging, mainFlog);
            Fade(headFlogging, headFlog);
            mainFlogging.pitch = Mathf.Lerp(0.75f, 1.25f, knots / 35f);

            // Hauling a sheet turns the winch. Easing one, or moving a halyard or the furler, runs rope.
            bool hauling = rigging.MainsailTrim < mainTrim || rigging.HeadsailTrim < headTrim;
            bool running = rigging.MainsailTrim > mainTrim || rigging.HeadsailTrim > headTrim ||
                           !Mathf.Approximately(rigging.MainsailHoist, mainHoist) ||
                           !Mathf.Approximately(rigging.HeadsailHoist, headHoist);
            Fade(winch, hauling ? 0.35f : 0f, 12f);
            Fade(rope, running ? 0.25f : 0f, 12f);

            // The boom slams across, or a flogging sail suddenly fills.
            bool mainFlogs = mainFlog > 0.15f, headFlogs = headFlog > 0.15f;
            bool crossed = leewardSide != 0 && leewardSide != physicsEngine.LeewardSide && rigging.MainsailHoist > 0.1f;
            bool filled = (mainWasFlogging && physicsEngine.Mainsail.Fill > 0.9f) ||
                          (headWasFlogging && physicsEngine.Headsail.Fill > 0.9f);
            if (crossed || filled)
            {
                thud.pitch = Random.Range(0.85f, 1.1f);
                thud.PlayOneShot(thud.clip, masterVolume * Mathf.Clamp01(knots / 25f) * (crossed ? 1f : 0.5f));
            }
            // Keep waiting until the sail has filled completely.
            mainWasFlogging = mainFlogs || (mainWasFlogging && physicsEngine.Mainsail.Fill <= 0.9f);
            headWasFlogging = headFlogs || (headWasFlogging && physicsEngine.Headsail.Fill <= 0.9f);
            Remember();
        }

        private void Remember()
        {
            mainTrim = rigging.MainsailTrim;
            headTrim = rigging.HeadsailTrim;
            mainHoist = rigging.MainsailHoist;
            headHoist = rigging.HeadsailHoist;
            leewardSide = physicsEngine.LeewardSide;
        }

        private static float Flogging(SailTrimState sail, float hoist, float knots) =>
            0.7f * (1f - sail.Fill) * Mathf.Sqrt(hoist) * Mathf.Clamp01(knots / 22f);

        private void Fade(AudioSource source, float volume, float speed = 3f) =>
            source.volume = Mathf.MoveTowards(source.volume, volume * masterVolume, speed * Time.unscaledDeltaTime);

        private AudioSource Play(string sourceName, float[] samples, bool loop = true)
        {
            AudioClip clip = AudioClip.Create(sourceName, samples.Length, 1, SoundSynth.SampleRate, false);
            clip.SetData(samples, 0);
            var source = new GameObject(sourceName).AddComponent<AudioSource>();
            source.transform.SetParent(transform, false);
            source.clip = clip;
            source.loop = loop;
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.volume = loop ? 0f : 1f;
            if (loop) source.Play();
            return source;
        }
    }
}
