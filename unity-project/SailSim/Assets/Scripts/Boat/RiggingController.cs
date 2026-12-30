using System.Collections.Generic;
using UnityEngine;

namespace SailSim.Boat
{
    public enum SailSelection
    {
        Mainsail,
        Jib,
        Genoa,
        GennakerSpinnaker,
        StormJib
    }

    public sealed class RiggingController : MonoBehaviour
    {
        private static readonly SailSelection[] SheetCycleOrder =
        {
            SailSelection.Mainsail,
            SailSelection.Jib,
            SailSelection.Genoa,
            SailSelection.GennakerSpinnaker,
            SailSelection.StormJib
        };

        // Its windward sheet holds it about 43 degrees out. Any further and it stands edge-on, without turning the bow.
        private const float FurthestBackedHeadsail = 0.5f;

        [Header("Harbor Loadout")]
        [SerializeField] private HarborLoadoutConfig harborLoadout = new HarborLoadoutConfig();

        [Header("Active Rig State")]
        [SerializeField] private SailSelection activeSheetTarget = SailSelection.Mainsail;
        [Tooltip("The headsail on the forestay. Another one can only go up once this one is down.")]
        [SerializeField] private SailSelection setHeadsail = SailSelection.Genoa;
        [SerializeField, Range(0f, 1f)] private float mainsailHoist = 1f;
        [SerializeField, Range(0f, 1f)] private float headsailHoist = 1f;
        [Tooltip("0 is sheeted in and 1 is fully eased. Negative holds the sail out on the windward side.")]
        [SerializeField, Range(-1f, 1f)] private float mainsailTrim = 0.5f;
        [SerializeField, Range(-1f, 1f)] private float headsailTrim = 0.5f;
        [SerializeField, Range(0, 3)] private int reefLevel;
        [SerializeField] private bool engineEngaged;
        [Tooltip("-1 is full astern, 1 is full ahead.")]
        [SerializeField, Range(-1f, 1f)] private float engineThrottle;
        [SerializeField] private bool anchorDeployed;

        public HarborLoadoutConfig HarborLoadout => harborLoadout;
        public SailSelection ActiveSheetTarget => activeSheetTarget;
        public SailSelection SetHeadsail => setHeadsail;
        public float MainsailHoist => mainsailHoist;
        public float HeadsailHoist => headsailHoist;
        /// <summary>How far the sail is out from the centre, on either side.</summary>
        public float MainsailTrim => Mathf.Abs(mainsailTrim);
        public float HeadsailTrim => Mathf.Abs(headsailTrim);
        /// <summary>True when the sail is held out on the windward side.</summary>
        public bool MainsailBacked => mainsailTrim < 0f;
        public bool HeadsailBacked => headsailTrim < 0f;
        /// <summary>The active sheet from -1, fully to windward, to 1, fully eased to leeward.</summary>
        public float ActiveSheetPosition =>
            HarborLoadoutConfig.IsHeadsail(activeSheetTarget) ? headsailTrim : mainsailTrim;
        /// <summary>Only the genoa rolls up around its stay. The other sails go up and down on a halyard.</summary>
        public static bool IsFurling(SailSelection sail) => sail == SailSelection.Genoa;
        public int ReefLevel => reefLevel;
        public bool EngineEngaged => engineEngaged;
        public float EngineThrottle => engineThrottle;
        /// <summary>True when the triggers control the throttle instead of a sheet.</summary>
        public bool ThrottleSelected { get; private set; }
        public bool AnchorDeployed => anchorDeployed;
        /// <summary>The boom is tied down with a preventer, on whichever side it is.</summary>
        public bool MainsailSecured { get; private set; }
        /// <summary>The headsail is held on its side by both sheets.</summary>
        public bool HeadsailSecured { get; private set; }
        /// <summary>True while a trigger works the active sheet. Only then can a sail be held against the wind.</summary>
        public bool HandOnSheet { get; set; }

        public void ApplyHarborLoadout(HarborLoadoutConfig config)
        {
            if (config == null) return;

            harborLoadout = config;
            reefLevel = config.InitialReefLevel;
            mainsailHoist = config.HasMainsail ? config.InitialMainsailHoist : 0f;
            headsailHoist = HasAnyHeadsail() ? config.InitialHeadsailHoist : 0f;
            if (!config.HasSail(setHeadsail)) setHeadsail = GetFirstAvailableHeadsail();
            SetEngine(false);
            anchorDeployed = false;
            mainsailTrim = config.InitialMainsailTrim;
            headsailTrim = config.InitialHeadsailTrim;
            MainsailSecured = HeadsailSecured = false;

            if (!harborLoadout.HasSail(activeSheetTarget))
            {
                activeSheetTarget = GetFirstAvailableSail();
            }
        }

        /// <summary>Steps through the sails on board, and the throttle while the engine is running.</summary>
        public void CycleSheetTarget(int direction)
        {
            List<SailSelection> available = GetWorkingSails();
            int count = available.Count + (engineEngaged ? 1 : 0);
            if (count == 0) return;

            int currentIndex = ThrottleSelected ? available.Count : available.IndexOf(activeSheetTarget);
            int step = direction >= 0 ? 1 : -1;
            int nextIndex = currentIndex < 0
                ? 0
                : (currentIndex + step + count) % count;

            ThrottleSelected = nextIndex == available.Count;
            if (!ThrottleSelected) activeSheetTarget = available[nextIndex];
        }

        public void AdjustThrottle(float delta)
        {
            if (engineEngaged) engineThrottle = Mathf.Clamp(engineThrottle + delta, -1f, 1f);
        }

        public void AdjustActiveSheet(float delta)
        {
            if (ThrottleSelected) return;
            if (HarborLoadoutConfig.IsHeadsail(activeSheetTarget))
            {
                if (activeSheetTarget != setHeadsail) return;
                headsailTrim = Mathf.Clamp(headsailTrim + delta, -1f, 1f);
            }
            else
            {
                mainsailTrim = Mathf.Clamp(mainsailTrim + delta, -1f, 1f);
            }
        }

        /// <summary>Makes the active sail fast where it is, also against the wind, or lets it go again.</summary>
        public void ToggleSecured()
        {
            if (ThrottleSelected) return;
            if (!HarborLoadoutConfig.IsHeadsail(activeSheetTarget)) MainsailSecured = !MainsailSecured;
            else if (activeSheetTarget == setHeadsail) HeadsailSecured = !HeadsailSecured;
        }

        /// <summary>
        /// The wind now blows over the other side. A sail that was held to windward is on its normal side, and
        /// one that is made fast stays where it is, which is now to windward.
        /// </summary>
        public void WindCrossed()
        {
            mainsailTrim = MainsailSecured ? -mainsailTrim : Mathf.Abs(mainsailTrim);
            headsailTrim = HeadsailSecured ? -headsailTrim : Mathf.Abs(headsailTrim);
        }

        /// <summary>Unless running, the wind takes back every sail that nobody is holding to windward.</summary>
        public void LetGoOfBackedSails()
        {
            bool holding = HandOnSheet && !ThrottleSelected;
            bool head = HarborLoadoutConfig.IsHeadsail(activeSheetTarget);
            if (!MainsailSecured && (!holding || head)) mainsailTrim = Mathf.Abs(mainsailTrim);
            if (!HeadsailSecured && (!holding || !head)) headsailTrim = Mathf.Abs(headsailTrim);
            headsailTrim = Mathf.Max(headsailTrim, -FurthestBackedHeadsail);
        }

        /// <summary>Hoists or lowers the active sail, or unrolls or furls the genoa.</summary>
        public void AdjustHalyard(float delta)
        {
            if (ThrottleSelected) return;
            if (HarborLoadoutConfig.IsHeadsail(activeSheetTarget))
            {
                if (!HasAnyHeadsail()) return;
                if (activeSheetTarget != setHeadsail)
                {
                    if (headsailHoist > 0f || delta <= 0f) return;
                    setHeadsail = activeSheetTarget;
                }
                headsailHoist = Mathf.Clamp01(headsailHoist + delta);
            }
            else
            {
                if (harborLoadout == null || !harborLoadout.HasMainsail) return;
                mainsailHoist = Mathf.Clamp01(mainsailHoist + delta);
            }
        }

        public void SetReefLevel(int level)
        {
            reefLevel = Mathf.Clamp(level, 0, 3);
        }

        public void ToggleEngine()
        {
            if (harborLoadout == null || !harborLoadout.HasInboardEngine) return;
            SetEngine(!engineEngaged);
        }

        /// <summary>The engine starts in neutral with the triggers on the throttle.</summary>
        private void SetEngine(bool running)
        {
            engineEngaged = running;
            engineThrottle = 0f;
            ThrottleSelected = running;
        }

        public void ToggleAnchor()
        {
            if (harborLoadout == null || !harborLoadout.HasAnchor) return;
            anchorDeployed = !anchorDeployed;
        }

        /// <summary>The sails with something to do: another headsail only once the one on the forestay is down.</summary>
        private List<SailSelection> GetWorkingSails()
        {
            List<SailSelection> sails = GetAvailableSails();
            if (headsailHoist > 0f) sails.RemoveAll(sail => HarborLoadoutConfig.IsHeadsail(sail) && sail != setHeadsail);
            return sails;
        }

        private List<SailSelection> GetAvailableSails()
        {
            var result = new List<SailSelection>(SheetCycleOrder.Length);
            if (harborLoadout == null) return result;

            foreach (SailSelection sail in SheetCycleOrder)
            {
                if (harborLoadout.HasSail(sail))
                {
                    result.Add(sail);
                }
            }
            return result;
        }

        private SailSelection GetFirstAvailableHeadsail()
        {
            if (harborLoadout.HasGenoa) return SailSelection.Genoa;
            return GetAvailableSails().Find(HarborLoadoutConfig.IsHeadsail);
        }

        private SailSelection GetFirstAvailableSail()
        {
            List<SailSelection> available = GetAvailableSails();
            return available.Count > 0 ? available[0] : SailSelection.Mainsail;
        }

        private bool HasAnyHeadsail()
        {
            if (harborLoadout == null) return false;
            return harborLoadout.HasJib
                || harborLoadout.HasGenoa
                || harborLoadout.HasGennakerSpinnaker
                || harborLoadout.HasStormJib;
        }
    }
}
