using System;
using UnityEngine;

namespace SailSim.Boat
{
    [Serializable]
    public sealed class HarborLoadoutConfig
    {
        [Header("Sails")]
        [SerializeField] private bool hasMainsail = true;
        [SerializeField] private bool hasJib = true;
        [SerializeField] private bool hasGenoa = true;
        [SerializeField] private bool hasGennakerSpinnaker;
        [SerializeField] private bool hasStormJib;

        [Header("Systems & Ground Tackle")]
        [SerializeField] private bool hasInboardEngine = true;
        [SerializeField] private bool hasAnchor = true;

        [Header("Initial Rigging State")]
        [SerializeField, Range(0, 3)] private int initialReefLevel;
        [SerializeField, Range(0f, 1f)] private float initialMainsailHoist = 1f;
        [SerializeField, Range(0f, 1f)] private float initialHeadsailHoist = 1f;
        [SerializeField, Range(0f, 1f)] private float initialMainsailTrim = 0.5f;
        [SerializeField, Range(0f, 1f)] private float initialHeadsailTrim = 0.5f;

        public bool HasMainsail => hasMainsail;
        public bool HasJib => hasJib;
        public bool HasGenoa => hasGenoa;
        public bool HasGennakerSpinnaker => hasGennakerSpinnaker;
        public bool HasStormJib => hasStormJib;
        public bool HasInboardEngine { get => hasInboardEngine; set => hasInboardEngine = value; }
        public bool HasAnchor { get => hasAnchor; set => hasAnchor = value; }

        public int InitialReefLevel
        {
            get => Mathf.Clamp(initialReefLevel, 0, 3);
            set => initialReefLevel = Mathf.Clamp(value, 0, 3);
        }
        public float InitialMainsailHoist => Mathf.Clamp01(initialMainsailHoist);
        public float InitialHeadsailHoist => Mathf.Clamp01(initialHeadsailHoist);
        public float InitialMainsailTrim => Mathf.Clamp01(initialMainsailTrim);
        public float InitialHeadsailTrim => Mathf.Clamp01(initialHeadsailTrim);

        public HarborLoadoutConfig Clone() => (HarborLoadoutConfig)MemberwiseClone();

        /// <summary>With the sails down, ready to leave a berth under engine.</summary>
        public HarborLoadoutConfig WithSailsDown()
        {
            HarborLoadoutConfig copy = Clone();
            copy.initialMainsailHoist = copy.initialHeadsailHoist = 0f;
            // Nothing should swing over the pontoon.
            copy.initialMainsailTrim = 0.05f;
            return copy;
        }

        public void SetSail(SailSelection sail, bool onBoard)
        {
            switch (sail)
            {
                case SailSelection.Mainsail: hasMainsail = onBoard; break;
                case SailSelection.Jib: hasJib = onBoard; break;
                case SailSelection.Genoa: hasGenoa = onBoard; break;
                case SailSelection.GennakerSpinnaker: hasGennakerSpinnaker = onBoard; break;
                case SailSelection.StormJib: hasStormJib = onBoard; break;
            }
        }

        public bool HasSail(SailSelection sail)
        {
            return sail switch
            {
                SailSelection.Mainsail => hasMainsail,
                SailSelection.Jib => hasJib,
                SailSelection.Genoa => hasGenoa,
                SailSelection.GennakerSpinnaker => hasGennakerSpinnaker,
                SailSelection.StormJib => hasStormJib,
                _ => false
            };
        }

        public static bool IsHeadsail(SailSelection sail)
        {
            return sail is SailSelection.Jib
                or SailSelection.Genoa
                or SailSelection.GennakerSpinnaker
                or SailSelection.StormJib;
        }
    }
}
