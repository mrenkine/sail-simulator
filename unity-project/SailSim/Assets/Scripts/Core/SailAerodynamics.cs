using System;
using UnityEngine;

namespace SailSim.Core
{
    [Serializable]
    public struct SailAerodynamicState
    {
        public float effectiveSailAreaRatio;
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
        private const float MetersPerSecondToKnots = 1.943844f;

        private readonly float referenceSailAreaM2;
        private readonly float vesselMassKg;
        private readonly float rightingMomentPerDegNm;
        private readonly float keelLateralAreaM2;

        public SailAerodynamics(
            float referenceSailAreaM2 = 62.0f,
            float vesselMassKg = 5500.0f,
            float rightingMomentPerDegNm = 1850.0f,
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

        public static float ComputeEffectiveSailAreaRatio(
            float mainsailHoist,
            float headsailHoist,
            int reefLevel,
            bool hasMainsail = true,
            bool hasHeadsail = true)
        {
            float mainFactor = hasMainsail
                ? Mathf.Clamp01(mainsailHoist) * GetReefAreaMultiplier(reefLevel) * 0.55f
                : 0f;
            float headFactor = hasHeadsail
                ? Mathf.Clamp01(headsailHoist) * 0.45f
                : 0f;
            return Mathf.Clamp01(mainFactor + headFactor);
        }

        public static float ComputeTrimEfficiency(float apparentWindAngleDeg, float sheetTrim)
        {
            float awa = Mathf.Abs(apparentWindAngleDeg);
            if (awa < 20f) return 0f;
            float optimalTrim = Mathf.Clamp01((awa - 25f) / 135f);
            float trimError = Mathf.Abs(Mathf.Clamp01(sheetTrim) - optimalTrim);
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
            float averageSheetTrim,
            int reefLevel,
            float jibeTwsThresholdKnots = 22f,
            float jibeMinAngleDeg = 155f,
            float jibeMaxAngleDeg = 180f)
        {
            float areaRatio = ComputeEffectiveSailAreaRatio(mainsailHoist, headsailHoist, reefLevel);
            float trimEfficiency = ComputeTrimEfficiency(apparentWindAngleDeg, averageSheetTrim);
            float effectiveAreaM2 = referenceSailAreaM2 * areaRatio;
            float awaRad = Mathf.Abs(apparentWindAngleDeg) * Mathf.Deg2Rad;
            float awSpeedMs = Mathf.Max(0f, apparentWindSpeedKnots) * KnotsToMetersPerSecond;

            float liftCoeff = Mathf.Sin(Mathf.Clamp(awaRad * 1.35f, 0f, Mathf.PI * 0.9f)) * (0.45f + 0.95f * trimEfficiency);
            float dragCoeff = 0.08f + 0.85f * Mathf.Pow(Mathf.Sin(awaRad * 0.5f), 2f);
            float dynamicPressure = 0.5f * AirDensityKgPerM3 * awSpeedMs * awSpeedMs * effectiveAreaM2;

            // Drag acts downwind: it slows the boat when the wind is ahead and pushes it when astern.
            float driveForce = dynamicPressure * (liftCoeff * Mathf.Sin(awaRad) - dragCoeff * Mathf.Cos(awaRad));
            float sideForce = dynamicPressure * (liftCoeff * Mathf.Cos(awaRad) * 0.65f + dragCoeff * Mathf.Sin(awaRad) * 0.45f);

            float reefArmScale = 1f - Mathf.Clamp(reefLevel, 0, 3) * 0.08f;
            float heelingMoment = sideForce * 4.2f * reefArmScale;
            float estimatedHeelDeg = Mathf.Clamp(heelingMoment / rightingMomentPerDegNm, -42f, 42f);
            float estimatedLeewayDeg = Mathf.Clamp(sideForce / (vesselMassKg * keelLateralAreaM2 * 0.25f), 0f, 18f);

            float polarContribution = polarTargetSpeedKnots * areaRatio * (0.35f + 0.65f * trimEfficiency);
            float aeroDriveKnots = Mathf.Max(0f, driveForce / Mathf.Max(1f, vesselMassKg * 0.35f)) * MetersPerSecondToKnots;
            float estimatedSpeedKnots = Mathf.Max(0f, polarContribution * 0.75f + aeroDriveKnots * 0.25f);

            float absTwa = Mathf.Abs(trueWindAngleDeg);
            bool accidentalJibeRisk =
                trueWindSpeedKnots >= jibeTwsThresholdKnots &&
                absTwa >= jibeMinAngleDeg &&
                absTwa <= jibeMaxAngleDeg;

            return new SailAerodynamicState
            {
                effectiveSailAreaRatio = areaRatio,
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
