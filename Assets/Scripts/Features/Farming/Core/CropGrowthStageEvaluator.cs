using System;

namespace FeaturesFarming.Core
{
    /// <summary>
    /// Six canonical crop growth stages from MVP Version Guideline V0.1 visual sheets (b4461ee1 / f5d9fb8e):
    /// 0: Seed/Tuber Mound, 1: Sprout, 2: Seedling, 3: Vegetative, 4: Flowering/Tassel, 5: Harvest-Ready Mature.
    /// </summary>
    public enum CropGrowthStage
    {
        SeedMound = 0,
        Sprout = 1,
        Seedling = 2,
        Vegetative = 3,
        Flowering = 4,
        Mature = 5
    }

    /// <summary>
    /// Pure C# POCO evaluator mapping normalized growth progress [0..1] to the 6 visual crop stages
    /// and deterministic procedural scale factors when dedicated per-stage meshes are not assigned.
    /// </summary>
    public static class CropGrowthStageEvaluator
    {
        public const int TotalStages = 6;

        public static CropGrowthStage EvaluateStage(float normalizedProgress, bool isReadyToHarvest)
        {
            if (isReadyToHarvest || normalizedProgress >= 1.0f)
            {
                return CropGrowthStage.Mature;
            }

            float clamped = Math.Clamp(normalizedProgress, 0f, 1f);
            if (clamped < 0.20f) return CropGrowthStage.SeedMound;
            if (clamped < 0.40f) return CropGrowthStage.Sprout;
            if (clamped < 0.60f) return CropGrowthStage.Seedling;
            if (clamped < 0.80f) return CropGrowthStage.Vegetative;
            return CropGrowthStage.Flowering;
        }

        public static float EvaluateFallbackScale(CropGrowthStage stage, float normalizedProgress)
        {
            float clamped = Math.Clamp(normalizedProgress, 0f, 1f);
            return stage switch
            {
                CropGrowthStage.SeedMound => 0.35f + (clamped / 0.20f) * 0.20f,
                CropGrowthStage.Sprout => 0.55f + ((clamped - 0.20f) / 0.20f) * 0.25f,
                CropGrowthStage.Seedling => 0.60f + ((clamped - 0.40f) / 0.20f) * 0.15f,
                CropGrowthStage.Vegetative => 0.75f + ((clamped - 0.60f) / 0.20f) * 0.17f,
                CropGrowthStage.Flowering => 0.92f + ((clamped - 0.80f) / 0.20f) * 0.18f,
                _ => 1.0f
            };
        }
    }
}
