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
        private Anchor anchor;
        private Mooring mooring;
        private HullContact hullContact;
        private float mainTrim, headTrim, mainHoist, headHoist;
        private bool mainWasFlogging, headWasFlogging;

        public float WindVolume => wind.volume;
        public float FloggingVolume => Mathf.Max(mainFlogging.volume, headFlogging.volume);
        public float WinchVolume => winch.volume;
        public float RopeVolume => rope.volume;

        private void Awake()
        {
            anchor = physicsEngine.GetComponent<Anchor>();
            mooring = physicsEngine.GetComponent<Mooring>();
            hullContact = physicsEngine.GetComponent<HullContact>();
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

        private void OnEnable()
        {
            physicsEngine.BoomStopped += OnBoomStopped;
            hullContact.Bumped += OnBumped;
        }

        private void OnDisable()
        {
            if (physicsEngine != null) physicsEngine.BoomStopped -= OnBoomStopped;
            if (hullContact != null) hullContact.Bumped -= OnBumped;
        }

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
            // The windlass sounds like the winch, and the chain runs out like rope.
            bool hauling = rigging.MainsailTrim < mainTrim || rigging.HeadsailTrim < headTrim ||
                           anchor.State == AnchorState.Weighing;
            bool running = anchor.State == AnchorState.Lowering || mooring.HandlingLines || rigging.MainsailTrim > mainTrim || rigging.HeadsailTrim > headTrim ||
                           !Mathf.Approximately(rigging.MainsailHoist, mainHoist) ||
                           !Mathf.Approximately(rigging.HeadsailHoist, headHoist);
            Fade(winch, hauling ? 0.35f : 0f, 12f);
            Fade(rope, running ? 0.25f : 0f, 12f);

            // A flogging sail suddenly fills. The boom makes its own thud when the sheet stops it.
            bool mainFlogs = mainFlog > 0.15f, headFlogs = headFlog > 0.15f;
            bool filled = (mainWasFlogging && physicsEngine.Mainsail.Fill > 0.9f) ||
                          (headWasFlogging && physicsEngine.Headsail.Fill > 0.9f);
            if (filled) Thud(0.5f * Mathf.Clamp01(knots / 25f));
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
        }

        private void OnBoomStopped(float degPerSecond)
        {
            if (degPerSecond > 40f && rigging.MainsailHoist > 0.1f) Thud(Mathf.Clamp01(degPerSecond / 200f));
        }

        private void OnBumped(float metersPerSecond) => Thud(Mathf.Clamp01(metersPerSecond / 1.5f));

        private void Thud(float volume)
        {
            thud.pitch = Random.Range(0.85f, 1.1f);
            thud.PlayOneShot(thud.clip, masterVolume * volume);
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
