using System;

namespace FeaturesFarming.Core
{
    /// <summary>
    /// Immutable value-type snapshot of farming growth rate and crop drop bonuses
    /// granted by starter farm gear (Straw Hat, Farmer Suit, Hoe, Watering Can).
    /// </summary>
    public readonly struct FarmingGearBonuses
    {
        public readonly float GrowthRateBonus;
        public readonly float CropDropBonus;

        public FarmingGearBonuses(float growthRateBonus, float cropDropBonus)
        {
            GrowthRateBonus = growthRateBonus;
            CropDropBonus = cropDropBonus;
        }
    }

    /// <summary>
    /// Pure C# POCO evaluator for MVP Guideline V0.1 starter farm gear bonuses:
    /// - Straw Hat: +5% growing rate
    /// - Farmer Suit: +10% crop drops
    /// - Hoe: +2% / +4% / +6% growing rate & +1% / +3% / +6% crop drops (tier 1..3)
    /// - Watering Can: +4% / +8% / +10% growing rate (tier 1..3)
    /// </summary>
    public static class FarmingGearBonusEvaluator
    {
        public const float StrawHatGrowthBonus = 0.05f;
        public const float FarmerSuitDropBonus = 0.10f;

        private static readonly float[] HoeGrowthByTier = { 0f, 0.02f, 0.04f, 0.06f };
        private static readonly float[] HoeDropByTier = { 0f, 0.01f, 0.03f, 0.06f };
        private static readonly float[] WaterCanGrowthByTier = { 0f, 0.04f, 0.08f, 0.10f };

        public static FarmingGearBonuses Evaluate(
            bool hasStrawHat,
            bool hasFarmerSuit,
            int hoeUpgradeTier,
            int waterCanUpgradeTier)
        {
            int clampedHoe = Math.Clamp(hoeUpgradeTier, 0, 3);
            int clampedCan = Math.Clamp(waterCanUpgradeTier, 0, 3);

            float growth = (hasStrawHat ? StrawHatGrowthBonus : 0f)
                         + HoeGrowthByTier[clampedHoe]
                         + WaterCanGrowthByTier[clampedCan];

            float drop = (hasFarmerSuit ? FarmerSuitDropBonus : 0f)
                       + HoeDropByTier[clampedHoe];

            return new FarmingGearBonuses(growth, drop);
        }

        public static float CalculateEffectiveGrowthDuration(float baseDuration, float growthRateBonus)
        {
            if (baseDuration <= 0f) return 0f;
            float rate = 1f + Math.Max(0f, growthRateBonus);
            return baseDuration / rate;
        }

        public static int CalculateBonusHarvestYield(int baseYield, float cropDropBonus, float roll01)
        {
            int safeYield = Math.Max(1, baseYield);
            if (cropDropBonus > 0f && roll01 < cropDropBonus)
            {
                return safeYield + 1;
            }
            return safeYield;
        }
    }
}
