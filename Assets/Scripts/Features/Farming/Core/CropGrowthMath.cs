using System;

namespace FeaturesFarming.Core
{
    /// <summary>
    /// Stateless, Zero-GC pure C# math and classification helpers for crop growth,
    /// overnight progression, seed yield rolls, perfect timing windows, and tool checks.
    /// </summary>
    public static class CropGrowthMath
    {
        public const float DefaultGrowthDurationSeconds = 30f;
        public const float WaterRequiredPerCropLiters = 10f;
        public const float HarvestMoonGrowthMultiplier = 1.25f;
        public const float PerfectTimingWindowSeconds = 10f;

        /// <summary>
        /// Returns a positive duration using <paramref name="fallbackDuration"/> when candidate is non-positive.
        /// </summary>
        public static float ResolveSafeDuration(float candidateDuration, float fallbackDuration = DefaultGrowthDurationSeconds)
        {
            if (candidateDuration > 0f) return candidateDuration;
            return fallbackDuration > 0f ? fallbackDuration : DefaultGrowthDurationSeconds;
        }

        /// <summary>
        /// Computes clamped [0, 1] crop growth progress.
        /// </summary>
        public static float CalculateProgress(float currentTimer, float growthDuration)
        {
            float safeDuration = growthDuration > 1f ? growthDuration : 1f;
            float ratio = currentTimer / safeDuration;
            if (ratio <= 0f) return 0f;
            if (ratio >= 1f) return 1f;
            return ratio;
        }

        /// <summary>
        /// Returns remaining growth seconds clamped to zero.
        /// </summary>
        public static float CalculateRemainingSeconds(float currentTimer, float growthDuration)
        {
            float remaining = growthDuration - currentTimer;
            return remaining > 0f ? remaining : 0f;
        }

        /// <summary>
        /// Computes daytime growth delta scaled by fast-forward and Harvest Moon multipliers.
        /// </summary>
        public static float CalculateDayGrowthDelta(float deltaTime, float timeMultiplier, bool isHarvestMoonActive)
        {
            if (deltaTime <= 0f || timeMultiplier <= 0f) return 0f;
            float harvestMoonMult = isHarvestMoonActive ? HarvestMoonGrowthMultiplier : 1f;
            return deltaTime * timeMultiplier * harvestMoonMult;
        }

        /// <summary>
        /// Maps [0, 1] growth progress into coarse 3-bucket visual transition stage (0, 1, 2).
        /// </summary>
        public static int EvaluateVisualStage(float growthProgress)
        {
            if (growthProgress >= 1f) return 2;
            if (growthProgress >= 0.5f) return 1;
            return 0;
        }

        /// <summary>
        /// Returns nominal growth days required for overnight sleep credit by crop ID or name.
        /// </summary>
        public static float ResolveDaysRequired(string seedIdOrName)
        {
            if (string.IsNullOrEmpty(seedIdOrName)) return 1f;
            if (seedIdOrName.IndexOf("corn", StringComparison.OrdinalIgnoreCase) >= 0) return 3f;
            if (seedIdOrName.IndexOf("taro", StringComparison.OrdinalIgnoreCase) >= 0) return 2f;
            return 1f;
        }

        /// <summary>
        /// Calculates the timer credit granted when advancing a watered crop overnight.
        /// </summary>
        public static float CalculateOvernightGrowthCredit(float seedBaseDuration, float currentDuration, string seedIdOrName)
        {
            if (seedBaseDuration <= 0f) return currentDuration;
            float daysRequired = ResolveDaysRequired(seedIdOrName);
            return seedBaseDuration / daysRequired;
        }

        /// <summary>
        /// Evaluates remaining seconds inside the post-maturation perfect-harvest window (-1 if inactive or expired).
        /// </summary>
        public static float CalculateRemainingPerfectTiming(
            TileState state,
            bool hasMaturedTimestamp,
            float maturedTimestamp,
            float currentTime)
        {
            if (state != TileState.ReadyToHarvest || !hasMaturedTimestamp) return -1f;
            float elapsed = currentTime - maturedTimestamp;
            if (elapsed < 0f) elapsed = 0f;
            float remaining = PerfectTimingWindowSeconds - elapsed;
            return remaining > 0f ? remaining : -1f;
        }

        /// <summary>
        /// Reconstructs the matured timestamp from a saved remaining perfect-timing window.
        /// </summary>
        public static float CalculateMaturedTimestampFromRemaining(
            TileState state,
            float remainingSeconds,
            float currentTime,
            out bool hasMatured)
        {
            if (state == TileState.ReadyToHarvest && remainingSeconds > 0f && remainingSeconds <= PerfectTimingWindowSeconds)
            {
                hasMatured = true;
                return currentTime - (PerfectTimingWindowSeconds - remainingSeconds);
            }

            hasMatured = false;
            return -1f;
        }

        /// <summary>
        /// Normalizes seed/crop identifiers into canonical crop family telemetry keys.
        /// </summary>
        public static string ResolveCropFamilyKey(string seedId, string seedName, string harvestedId, string harvestedName)
        {
            if (ContainsAnyIgnoreCase(seedId, seedName, "sweet", "ubi") ||
                ContainsAnyIgnoreCase(harvestedId, harvestedName, "sweet", "ubi"))
            {
                return "sweet_potato";
            }

            if (ContainsAnyIgnoreCase(seedId, seedName, "taro", "talas") ||
                ContainsAnyIgnoreCase(harvestedId, harvestedName, "taro", "talas"))
            {
                return "taro";
            }

            if (ContainsAnyIgnoreCase(seedId, seedName, "corn", "jagung") ||
                ContainsAnyIgnoreCase(harvestedId, harvestedName, "corn", "jagung"))
            {
                return "corn";
            }

            if (!string.IsNullOrEmpty(seedId)) return seedId;
            return harvestedId ?? string.Empty;
        }

        /// <summary>
        /// Evaluates bonus seed drop count from normalized roll [0, 1] using calibrated crop drop tables.
        /// </summary>
        public static int CalculateSeedDropCount(string seedId, string seedName, float roll01)
        {
            if (string.IsNullOrEmpty(seedId) && string.IsNullOrEmpty(seedName)) return 0;

            if (ContainsTokenIgnoreCase(seedName, "sweet potato") ||
                ContainsTokenIgnoreCase(seedId, "sweetpotato") ||
                ContainsTokenIgnoreCase(seedId, "sweet_potato"))
            {
                if (roll01 < 0.60f) return 1;
                if (roll01 < 0.80f) return 2;
                if (roll01 < 0.90f) return 3;
                return 4;
            }

            if (ContainsTokenIgnoreCase(seedName, "taro") || ContainsTokenIgnoreCase(seedId, "taro"))
            {
                if (roll01 < 0.70f) return 1;
                if (roll01 < 0.90f) return 2;
                return 3;
            }

            if (ContainsTokenIgnoreCase(seedName, "corn") ||
                ContainsTokenIgnoreCase(seedId, "corn") ||
                ContainsTokenIgnoreCase(seedName, "jagung"))
            {
                if (roll01 < 0.70f) return 1;
                if (roll01 < 0.90f) return 2;
                return 3;
            }

            return roll01 < 0.75f ? 1 : 2;
        }

        /// <summary>
        /// Formats remaining crop growth duration for world hover labels.
        /// </summary>
        public static string FormatGrowthRemainingLabel(string cropName, float remainingSeconds)
        {
            string safeName = string.IsNullOrEmpty(cropName) ? "Crop" : cropName;
            float clamped = remainingSeconds > 0f ? remainingSeconds : 0f;
            if (clamped >= 60f)
            {
                int m = (int)(clamped / 60f);
                int s = (int)Math.Ceiling(clamped % 60f);
                return $"{safeName} ({m}m {s:D2}s)";
            }

            return $"{safeName} ({(int)Math.Ceiling(clamped)}s)";
        }

        /// <summary>
        /// Identifies whether an inventory item represents a Hoe tool.
        /// </summary>
        public static bool IsHoeItem(bool isHoeFlag, string itemId, string assetName)
        {
            if (isHoeFlag) return true;
            if (string.Equals(itemId, "tool_hoe", StringComparison.Ordinal)) return true;
            return ContainsTokenIgnoreCase(assetName, "hoe") || ContainsTokenIgnoreCase(assetName, "cangkul");
        }

        /// <summary>
        /// Identifies whether an inventory item represents a Plant Waterer / Watering Can.
        /// </summary>
        public static bool IsPlantWatererItem(string itemId, string itemName, string assetName)
        {
            if (string.Equals(itemId, "tool_plant_waterer", StringComparison.OrdinalIgnoreCase)) return true;
            string effectiveName = !string.IsNullOrEmpty(itemName) ? itemName : assetName;
            return ContainsTokenIgnoreCase(effectiveName, "plant waterer") ||
                   ContainsTokenIgnoreCase(effectiveName, "waterer") ||
                   ContainsTokenIgnoreCase(effectiveName, "watering can");
        }

        private static bool ContainsTokenIgnoreCase(string source, string token)
        {
            return !string.IsNullOrEmpty(source) &&
                   source.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool ContainsAnyIgnoreCase(string primary, string secondary, string tokenA, string tokenB)
        {
            return ContainsTokenIgnoreCase(primary, tokenA) ||
                   ContainsTokenIgnoreCase(primary, tokenB) ||
                   ContainsTokenIgnoreCase(secondary, tokenA) ||
                   ContainsTokenIgnoreCase(secondary, tokenB);
        }
    }
}
