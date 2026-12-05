using System;
using System.Collections.Generic;
using UnityEngine;
using FarmBeware.Core.Runtime;
using FeaturesAchievements.Core;

namespace FeaturesAchievements.UI
{
    public enum AchievementStateFilter : byte
    {
        All = 0,
        Unlocked = 1,
        Locked = 2
    }

    public readonly struct AchievementEntrySnapshot
    {
        public readonly string Id;
        public readonly string Title;
        public readonly string Requirement;
        public readonly string RewardSummary;
        public readonly AchievementCategory Category;
        public readonly AchievementDifficulty Difficulty;
        public readonly int CurrentProgress;
        public readonly int TargetProgress;
        public readonly bool IsUnlocked;
        public readonly int ProgressPercent;

        public AchievementEntrySnapshot(
            AchievementDefinition definition,
            int currentProgress,
            bool isUnlocked)
        {
            Id = definition.Id;
            Title = definition.Title;
            Requirement = definition.Requirement;
            RewardSummary = definition.RewardSummary;
            Category = definition.Category;
            Difficulty = definition.Difficulty;
            TargetProgress = definition.TargetProgress > 0 ? definition.TargetProgress : 1;
            IsUnlocked = isUnlocked;
            CurrentProgress = isUnlocked
                ? TargetProgress
                : Math.Clamp(currentProgress, 0, TargetProgress);
            ProgressPercent = TargetProgress > 0
                ? Math.Clamp((CurrentProgress * 100) / TargetProgress, 0, 100)
                : 0;
        }
    }

    public readonly struct AchievementSummarySnapshot
    {
        public readonly int TotalCount;
        public readonly int UnlockedCount;
        public readonly int LockedCount;
        public readonly int CompletionPercent;

        public AchievementSummarySnapshot(int totalCount, int unlockedCount)
        {
            TotalCount = totalCount < 0 ? 0 : totalCount;
            UnlockedCount = Math.Clamp(unlockedCount, 0, TotalCount);
            LockedCount = Math.Max(0, TotalCount - UnlockedCount);
            CompletionPercent = TotalCount > 0 ? (UnlockedCount * 100) / TotalCount : 0;
        }
    }

    /// <summary>
    /// Pure-C# view-model snapshot builder and filter utility for all 74 achievements.
    /// Zero-GC when callers reuse destination buffers.
    /// </summary>
    public static class AchievementViewAggregator
    {
        public static AchievementSummarySnapshot BuildEntries(
            IAchievementService service,
            List<AchievementEntrySnapshot> destination)
        {
            if (destination == null)
                return new AchievementSummarySnapshot(0, 0);

            destination.Clear();
            IReadOnlyList<AchievementDefinition> all = AchievementDatabase.All;
            int unlockedCount = 0;

            for (int i = 0; i < all.Count; i++)
            {
                AchievementDefinition def = all[i];
                bool isUnlocked = service != null && service.IsUnlocked(def.Id);
                int currentProgress = service != null ? service.GetProgress(def.Id) : 0;
                if (isUnlocked) unlockedCount++;
                destination.Add(new AchievementEntrySnapshot(def, currentProgress, isUnlocked));
            }

            return new AchievementSummarySnapshot(all.Count, unlockedCount);
        }

        public static void FilterEntries(
            IReadOnlyList<AchievementEntrySnapshot> source,
            AchievementCategory? categoryFilter,
            AchievementStateFilter stateFilter,
            List<AchievementEntrySnapshot> destination)
        {
            if (destination == null) return;
            destination.Clear();
            if (source == null) return;

            for (int i = 0; i < source.Count; i++)
            {
                AchievementEntrySnapshot entry = source[i];
                if (categoryFilter.HasValue && entry.Category != categoryFilter.Value)
                    continue;

                if (stateFilter == AchievementStateFilter.Unlocked && !entry.IsUnlocked)
                    continue;

                if (stateFilter == AchievementStateFilter.Locked && entry.IsUnlocked)
                    continue;

                destination.Add(entry);
            }
        }

        public static string GetCategoryLabel(AchievementCategory category)
        {
            switch (category)
            {
                case AchievementCategory.Farming: return "Farming";
                case AchievementCategory.Economy: return "Economy";
                case AchievementCategory.Cooking: return "Cooking";
                case AchievementCategory.Combat: return "Combat";
                case AchievementCategory.Boss: return "Bosses";
                case AchievementCategory.WeaponUpgrade: return "Upgrades";
                case AchievementCategory.Survival: return "Survival";
                case AchievementCategory.Special: return "Special";
                default: return category.ToString();
            }
        }

        public static string GetDifficultyLabel(AchievementDifficulty difficulty)
        {
            switch (difficulty)
            {
                case AchievementDifficulty.Easy: return "Easy";
                case AchievementDifficulty.Medium: return "Medium";
                case AchievementDifficulty.Hard: return "Hard";
                case AchievementDifficulty.VeryHard: return "Very Hard";
                default: return difficulty.ToString();
            }
        }

        public static Color GetDifficultyColor(AchievementDifficulty difficulty)
        {
            switch (difficulty)
            {
                case AchievementDifficulty.Easy: return new Color(0.50f, 0.90f, 0.52f, 1f);
                case AchievementDifficulty.Medium: return new Color(0.45f, 0.80f, 1.00f, 1f);
                case AchievementDifficulty.Hard: return new Color(1.00f, 0.68f, 0.25f, 1f);
                case AchievementDifficulty.VeryHard: return new Color(1.00f, 0.42f, 0.48f, 1f);
                default: return Color.white;
            }
        }

        public static Color GetCategoryAccentColor(AchievementCategory category)
        {
            switch (category)
            {
                case AchievementCategory.Farming: return new Color(0.45f, 0.88f, 0.42f, 1f);
                case AchievementCategory.Economy: return new Color(1.00f, 0.84f, 0.32f, 1f);
                case AchievementCategory.Cooking: return new Color(1.00f, 0.62f, 0.30f, 1f);
                case AchievementCategory.Combat: return new Color(0.95f, 0.38f, 0.38f, 1f);
                case AchievementCategory.Boss: return new Color(0.84f, 0.42f, 0.98f, 1f);
                case AchievementCategory.WeaponUpgrade: return new Color(0.40f, 0.82f, 1.00f, 1f);
                case AchievementCategory.Survival: return new Color(0.55f, 0.92f, 0.84f, 1f);
                case AchievementCategory.Special: return new Color(1.00f, 0.88f, 0.48f, 1f);
                default: return Color.white;
            }
        }
    }
}
