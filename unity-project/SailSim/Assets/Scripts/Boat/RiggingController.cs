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

        [Header("Harbor Loadout")]
        [SerializeField] private HarborLoadoutConfig harborLoadout = new HarborLoadoutConfig();

        [Header("Active Rig State")]
        [SerializeField] private SailSelection activeSheetTarget = SailSelection.Mainsail;
        [Tooltip("The headsail on the forestay. Another one can only go up once this one is down.")]
        [SerializeField] private SailSelection setHeadsail = SailSelection.Genoa;
        [SerializeField, Range(0f, 1f)] private float mainsailHoist = 1f;
        [SerializeField, Range(0f, 1f)] private float headsailHoist = 1f;
        [SerializeField, Range(0f, 1f)] private float mainsailTrim = 0.5f;
        [SerializeField, Range(0f, 1f)] private float headsailTrim = 0.5f;
        [SerializeField, Range(0, 3)] private int reefLevel;
        [SerializeField] private bool engineEngaged;
        [SerializeField] private bool anchorDeployed;

        public HarborLoadoutConfig HarborLoadout => harborLoadout;
        public SailSelection ActiveSheetTarget => activeSheetTarget;
        public SailSelection SetHeadsail => setHeadsail;
        public float MainsailHoist => mainsailHoist;
        public float HeadsailHoist => headsailHoist;
        public float MainsailTrim => mainsailTrim;
        public float HeadsailTrim => headsailTrim;
        public int ReefLevel => reefLevel;
        public bool EngineEngaged => engineEngaged;
        public bool AnchorDeployed => anchorDeployed;

        public void ApplyHarborLoadout(HarborLoadoutConfig config)
        {
            if (config == null) return;

            harborLoadout = config;
            reefLevel = config.InitialReefLevel;
            mainsailHoist = config.HasMainsail ? config.InitialMainsailHoist : 0f;
            headsailHoist = HasAnyHeadsail() ? config.InitialHeadsailHoist : 0f;
            if (!config.HasSail(setHeadsail)) setHeadsail = GetFirstAvailableHeadsail();
            engineEngaged = false;
            anchorDeployed = false;
            mainsailTrim = config.InitialMainsailTrim;
            headsailTrim = config.InitialHeadsailTrim;

            if (!harborLoadout.HasSail(activeSheetTarget))
            {
                activeSheetTarget = GetFirstAvailableSail();
            }
        }

        public void CycleSheetTarget(int direction)
        {
            List<SailSelection> available = GetAvailableSails();
            if (available.Count == 0) return;

            int currentIndex = available.IndexOf(activeSheetTarget);
            int step = direction >= 0 ? 1 : -1;
            int nextIndex = currentIndex < 0
                ? 0
                : (currentIndex + step + available.Count) % available.Count;

            activeSheetTarget = available[nextIndex];
        }

        public void AdjustActiveSheet(float delta)
        {
            if (HarborLoadoutConfig.IsHeadsail(activeSheetTarget))
            {
                if (activeSheetTarget != setHeadsail) return;
                headsailTrim = Mathf.Clamp01(headsailTrim + delta);
            }
            else
            {
                mainsailTrim = Mathf.Clamp01(mainsailTrim + delta);
            }
        }

        public void AdjustHalyard(float delta)
        {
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
            engineEngaged = !engineEngaged;
        }

        public void ToggleAnchor()
        {
            if (harborLoadout == null || !harborLoadout.HasAnchor) return;
            anchorDeployed = !anchorDeployed;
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
