using System;

namespace FarmBeware.Core.Runtime
{
    /// <summary>
    /// Pure C# POCO evaluator governing V0.4 Homestead & Logistics progression:
    /// progressive Land Expansion Deeds, Kitchen Sink Lv 1-4, Kitchen Stove Lv 1-3,
    /// Water Bottle Lv 1-4, and Plant Waterer Lv 1-3.
    /// Zero UnityEngine dependencies so every feature assembly (Farming, Kitchen, Workbench, Economy)
    /// shares one single source of truth without circular assembly references.
    /// </summary>
    public static class HomesteadLogisticsEvaluator
    {
        public const int MaxKitchenSinkLevel = 4;
        public const int MaxKitchenStoveLevel = 3;
        public const int MaxWaterBottleLevel = 4;
        public const int MaxPlantWatererLevel = 3;
        public const int MaxHoeLevel = 3;

        // Progressive Land Expansion Deed Costs (6->8, 8->10, 10->12, 12->14, 14->16)
        private static readonly int[] LandExpansionDeedCosts = { 8000, 20000, 45000, 85000, 140000 };

        private static readonly int[] KitchenSinkUpgradeCosts = { 12000, 35000, 75000 };
        private static readonly int[] KitchenSinkBatchSizes = { 1, 3, 5, 8 };
        private static readonly float[] KitchenSinkWashDurations = { 10f, 6f, 4f, 2.5f };

        private static readonly int[] KitchenStoveUpgradeCosts = { 25000, 65000 };
        private static readonly float[] KitchenStoveDurationMultipliers = { 1.00f, 0.75f, 0.55f };
        private static readonly int[] KitchenStoveBurnerCounts = { 3, 3, 4 };

        private static readonly int[] WaterBottleUpgradeCosts = { 15000, 35000, 55000 };
        private static readonly float[] WaterBottleMaxLiters = { 100f, 150f, 225f, 300f };
        private static readonly int[] WaterBottleDailyRefills = { 2, 3, 3, 4 };

        private static readonly int[] PlantWatererUpgradeCosts = { 18000, 37000 };
        private static readonly float[] PlantWatererMaxLiters = { 100f, 200f, 350f };
        private static readonly int[] PlantWatererDailyRefills = { 2, 3, 4 };

        private static readonly int[] HoeUpgradeCosts = { 10000, 25000 };

        public static int GetLandExpansionCost(int currentUnlockedPlots)
        {
            if (currentUnlockedPlots >= 16) return 0;
            int deedIndex = Math.Clamp((currentUnlockedPlots - 6) / 2, 0, LandExpansionDeedCosts.Length - 1);
            return LandExpansionDeedCosts[deedIndex];
        }

        public static int GetKitchenSinkUpgradeCost(int currentLevel)
        {
            if (currentLevel < 1 || currentLevel >= MaxKitchenSinkLevel) return 0;
            return KitchenSinkUpgradeCosts[currentLevel - 1];
        }

        public static int GetKitchenSinkBatchSize(int level)
        {
            int clamped = Math.Clamp(level, 1, MaxKitchenSinkLevel);
            return KitchenSinkBatchSizes[clamped - 1];
        }

        public static float GetKitchenSinkWashDuration(int level)
        {
            int clamped = Math.Clamp(level, 1, MaxKitchenSinkLevel);
            return KitchenSinkWashDurations[clamped - 1];
        }

        public static int GetKitchenStoveUpgradeCost(int currentLevel)
        {
            if (currentLevel < 1 || currentLevel >= MaxKitchenStoveLevel) return 0;
            return KitchenStoveUpgradeCosts[currentLevel - 1];
        }

        public static float GetKitchenStoveDurationMultiplier(int level)
        {
            int clamped = Math.Clamp(level, 1, MaxKitchenStoveLevel);
            return KitchenStoveDurationMultipliers[clamped - 1];
        }

        public static int GetKitchenStoveBurnerCount(int level)
        {
            int clamped = Math.Clamp(level, 1, MaxKitchenStoveLevel);
            return KitchenStoveBurnerCounts[clamped - 1];
        }

        public static int GetWaterBottleUpgradeCost(int currentLevel)
        {
            if (currentLevel < 1 || currentLevel >= MaxWaterBottleLevel) return 0;
            return WaterBottleUpgradeCosts[currentLevel - 1];
        }

        public static float GetWaterBottleMaxLiters(int level)
        {
            int clamped = Math.Clamp(level, 1, MaxWaterBottleLevel);
            return WaterBottleMaxLiters[clamped - 1];
        }

        public static int GetWaterBottleDailyRefills(int level)
        {
            int clamped = Math.Clamp(level, 1, MaxWaterBottleLevel);
            return WaterBottleDailyRefills[clamped - 1];
        }

        public static int GetPlantWatererUpgradeCost(int currentLevel)
        {
            if (currentLevel < 1 || currentLevel >= MaxPlantWatererLevel) return 0;
            return PlantWatererUpgradeCosts[currentLevel - 1];
        }

        public static float GetPlantWatererMaxLiters(int level)
        {
            int clamped = Math.Clamp(level, 1, MaxPlantWatererLevel);
            return PlantWatererMaxLiters[clamped - 1];
        }

        public static int GetPlantWatererDailyRefills(int level)
        {
            int clamped = Math.Clamp(level, 1, MaxPlantWatererLevel);
            return PlantWatererDailyRefills[clamped - 1];
        }

        public static int GetHoeUpgradeCost(int currentLevel)
        {
            if (currentLevel < 1 || currentLevel >= MaxHoeLevel) return 0;
            return HoeUpgradeCosts[currentLevel - 1];
        }
    }
}
