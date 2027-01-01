using System;
using SailSim.Boat;
using UnityEngine;

namespace SailSim.Core
{
    [Serializable]
    public struct SailAerodynamicState
    {
        public float effectiveSailAreaRatio;
        /// <summary>1 when there is enough sail up to reach the polar speed in this wind.</summary>
        public float powerShare;
        public float trimEfficiency;
        public float driveForceNewtons;
        public float sideForceNewtons;
        public float heelingMomentNm;
        public float estimatedSpeedKnots;
        public float estimatedHeelDeg;
        public float estimatedLeewayDeg;
        public bool accidentalJibeRisk;
    }

    public sealed class SailAerodynamics
    {
        private const float AirDensityKgPerM3 = 1.225f;
        private const float KnotsToMetersPerSecond = 0.514444f;
        public const float MainsailAreaRatio = 0.55f;
        public const float GenoaAreaRatio = 0.45f;
        /// <summary>From the middle of the keel's side force up to the middle of the sails.</summary>
        private const float HeelingArmMeters = 6.5f;
        // In more apparent wind than this the boat no longer needs all of its sail.
        private const float FullSailKnots = 20f;
        private const float SmallestNeededArea = 0.3f;
        // Heeled further than the first angle, the hull drags and the rudder fights the boat.
        private const float UprightEnoughDeg = 20f, FarOverDeg = 45f, SpeedLostFarOver = 0.6f;

        private readonly float referenceSailAreaM2;
        private readonly float vesselMassKg;
        private readonly float rightingMomentPerDegNm;
        private readonly float keelLateralAreaM2;

        public SailAerodynamics(
            float referenceSailAreaM2 = 62.0f,
            float vesselMassKg = 5500.0f,
            float rightingMomentPerDegNm = HullDynamics.DefaultRightingMomentPerDegNm,
            float keelLateralAreaM2 = 5.8f)
        {
            this.referenceSailAreaM2 = Mathf.Max(1.0f, referenceSailAreaM2);
            this.vesselMassKg = Mathf.Max(100.0f, vesselMassKg);
            this.rightingMomentPerDegNm = Mathf.Max(100.0f, rightingMomentPerDegNm);
            this.keelLateralAreaM2 = Mathf.Max(0.5f, keelLateralAreaM2);
        }

        public static float GetReefAreaMultiplier(int reefLevel)
        {
            return Mathf.Clamp(reefLevel, 0, 3) switch
            {
                0 => 1.00f,
                1 => 0.82f,
                2 => 0.64f,
                _ => 0.45f
            };
        }

        /// <summary>
        /// Useful headsail area compared with the reference area (full mainsail plus genoa).
        /// A gennaker collapses when the apparent wind comes from too far ahead.
        /// </summary>
        public static float GetHeadsailAreaRatio(SailSelection headsail, float apparentWindAngleDeg)
        {
            return headsail switch
            {
                SailSelection.Jib => 0.32f,
                SailSelection.Genoa => GenoaAreaRatio,
                SailSelection.GennakerSpinnaker =>
                    1.25f * Mathf.InverseLerp(50f, 80f, Mathf.Abs(apparentWindAngleDeg)),
                SailSelection.StormJib => 0.09f,
                _ => 0f
            };
        }

        /// <summary>Sail area in use compared with the reference area. A gennaker can take it above 1.</summary>
        public static float ComputeEffectiveSailAreaRatio(
            float mainsailHoist,
            float headsailHoist,
            int reefLevel,
            float headsailAreaRatio = GenoaAreaRatio)
        {
            return Mathf.Clamp01(mainsailHoist) * GetReefAreaMultiplier(reefLevel) * MainsailAreaRatio +
                   Mathf.Clamp01(headsailHoist) * headsailAreaRatio;
        }

        /// <summary>
        /// How much of the polar speed a sail area can give, from 0 to 1. The force of the wind grows with its
        /// square, so a reefed boat still reaches it in a strong wind.
        /// </summary>
        public static float PowerShare(float areaRatio, float apparentWindSpeedKnots)
        {
            float lighter = FullSailKnots / Mathf.Max(FullSailKnots, apparentWindSpeedKnots);
            return Mathf.Clamp01(areaRatio / Mathf.Max(SmallestNeededArea, lighter * lighter));
        }

        /// <summary>Share of the speed that is left when the boat heels.</summary>
        public static float HeelSpeedFactor(float heelDeg) =>
            1f - SpeedLostFarOver * Mathf.InverseLerp(UprightEnoughDeg, FarOverDeg, Mathf.Abs(heelDeg));

        public static float OptimalTrim(float apparentWindAngleDeg) =>
            Mathf.Clamp01((Mathf.Abs(apparentWindAngleDeg) - 25f) / 135f);

        public static float ComputeTrimEfficiency(float apparentWindAngleDeg, float sheetTrim)
        {
            float awa = Mathf.Abs(apparentWindAngleDeg);
            if (awa < 20f) return 0f;
            float trimError = Mathf.Abs(Mathf.Clamp01(sheetTrim) - OptimalTrim(awa));
            return Mathf.Clamp01(1f - trimError * 1.15f);
        }

        public SailAerodynamicState Evaluate(
            float trueWindSpeedKnots,
            float trueWindAngleDeg,
            float polarTargetSpeedKnots,
            float apparentWindSpeedKnots,
            float apparentWindAngleDeg,
            float mainsailHoist,
            float headsailHoist,
            float trimEfficiency,
            int reefLevel,
            float jibeTwsThresholdKnots = 22f,
            float jibeMinAngleDeg = 155f,
            float jibeMaxAngleDeg = 180f,
            float headsailAreaRatio = GenoaAreaRatio)
        {
            float areaRatio = ComputeEffectiveSailAreaRatio(
                mainsailHoist, headsailHoist, reefLevel, headsailAreaRatio);
            float effectiveAreaM2 = referenceSailAreaM2 * areaRatio;
            float awaRad = Mathf.Abs(apparentWindAngleDeg) * Mathf.Deg2Rad;
            float awSpeedMs = Mathf.Max(0f, apparentWindSpeedKnots) * KnotsToMetersPerSecond;

            float liftCoeff = Mathf.Sin(Mathf.Clamp(awaRad * 1.35f, 0f, Mathf.PI * 0.9f)) * (0.45f + 0.95f * trimEfficiency);
            float dragCoeff = 0.08f + 0.85f * Mathf.Pow(Mathf.Sin(awaRad * 0.5f), 2f);
            float dynamicPressure = 0.5f * AirDensityKgPerM3 * awSpeedMs * awSpeedMs * effectiveAreaM2;

            // Drag acts downwind: it slows the boat when the wind is ahead and pushes it when astern.
            float driveForce = dynamicPressure * (liftCoeff * Mathf.Sin(awaRad) - dragCoeff * Mathf.Cos(awaRad));
            float sideForce = dynamicPressure * (liftCoeff * Mathf.Cos(awaRad) + dragCoeff * Mathf.Sin(awaRad));

            float reefArmScale = 1f - Mathf.Clamp(reefLevel, 0, 3) * 0.08f;
            float heelingMoment = sideForce * HeelingArmMeters * reefArmScale;
            float estimatedHeelDeg = Mathf.Clamp(heelingMoment / rightingMomentPerDegNm, -42f, 42f);
            float estimatedLeewayDeg = Mathf.Clamp(sideForce / (vesselMassKg * keelLateralAreaM2 * 0.25f), 0f, 18f);

            // Enough sail and perfect trim reach the polar speed, and more area doesn't exceed it.
            float powerShare = PowerShare(areaRatio, apparentWindSpeedKnots);
            float estimatedSpeedKnots = Mathf.Max(0f, polarTargetSpeedKnots * powerShare * (0.35f + 0.65f * trimEfficiency));

            float absTwa = Mathf.Abs(trueWindAngleDeg);
            bool accidentalJibeRisk =
                trueWindSpeedKnots >= jibeTwsThresholdKnots &&
                absTwa >= jibeMinAngleDeg &&
                absTwa <= jibeMaxAngleDeg;

            return new SailAerodynamicState
            {
                effectiveSailAreaRatio = areaRatio,
                powerShare = powerShare,
                trimEfficiency = trimEfficiency,
                driveForceNewtons = driveForce,
                sideForceNewtons = sideForce,
                heelingMomentNm = heelingMoment,
                estimatedSpeedKnots = estimatedSpeedKnots,
                estimatedHeelDeg = estimatedHeelDeg,
                estimatedLeewayDeg = estimatedLeewayDeg,
                accidentalJibeRisk = accidentalJibeRisk
            };
        }
    }
}
