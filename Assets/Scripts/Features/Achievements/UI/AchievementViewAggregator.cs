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
        Claimable = 2,
        Locked = 3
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
        public readonly bool HasReward;
        public readonly bool RewardClaimed;
        public readonly bool IsClaimable;
        public readonly int ProgressPercent;

        public AchievementEntrySnapshot(
            AchievementDefinition definition,
            int currentProgress,
            bool isUnlocked,
            bool rewardClaimed = false)
        {
            Id = definition.Id;
            Title = definition.Title;
            Requirement = definition.Requirement;
            RewardSummary = definition.RewardSummary;
            Category = definition.Category;
            Difficulty = definition.Difficulty;
            TargetProgress = definition.TargetProgress > 0 ? definition.TargetProgress : 1;
            IsUnlocked = isUnlocked;
            HasReward = AchievementEngine.HasClaimableReward(definition);
            RewardClaimed = isUnlocked && (rewardClaimed || !HasReward);
            IsClaimable = isUnlocked && HasReward && !RewardClaimed;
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
        public readonly int UnclaimedRewardCount;
        public readonly int BossTrophyBitmask;
        public readonly int BossTrophiesUnlockedCount;

        public AchievementSummarySnapshot(
            int totalCount,
            int unlockedCount,
            int unclaimedRewardCount = 0,
            int bossTrophyBitmask = 0)
        {
            TotalCount = totalCount < 0 ? 0 : totalCount;
            UnlockedCount = Math.Clamp(unlockedCount, 0, TotalCount);
            LockedCount = Math.Max(0, TotalCount - UnlockedCount);
            CompletionPercent = TotalCount > 0 ? (UnlockedCount * 100) / TotalCount : 0;
            UnclaimedRewardCount = unclaimedRewardCount < 0 ? 0 : unclaimedRewardCount;
            BossTrophyBitmask = bossTrophyBitmask & 0x7;

            int trophyCount = 0;
            if ((BossTrophyBitmask & 1) != 0) trophyCount++;
            if ((BossTrophyBitmask & 2) != 0) trophyCount++;
            if ((BossTrophyBitmask & 4) != 0) trophyCount++;
            BossTrophiesUnlockedCount = trophyCount;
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
            int unclaimedCount = 0;

            for (int i = 0; i < all.Count; i++)
            {
                AchievementDefinition def = all[i];
                bool isUnlocked = service != null && service.IsUnlocked(def.Id);
                int currentProgress = service != null ? service.GetProgress(def.Id) : 0;
                bool rewardClaimed = service != null && service.IsRewardClaimed(def.Id);
                if (isUnlocked) unlockedCount++;

                var entry = new AchievementEntrySnapshot(def, currentProgress, isUnlocked, rewardClaimed);
                if (entry.IsClaimable) unclaimedCount++;
                destination.Add(entry);
            }

            int bossTrophyBitmask = 0;
            if (service != null)
            {
                if (service.IsUnlocked(AchievementIds.BossCyclopsSlayer)) bossTrophyBitmask |= 1;
                if (service.IsUnlocked(AchievementIds.BossColossusSlayer)) bossTrophyBitmask |= 2;
                if (service.IsUnlocked(AchievementIds.BossRangerSlayer)) bossTrophyBitmask |= 4;
            }

            var facts = ServiceLocator.Resolve<INarrativeFactBoard>();
            if (facts != null)
            {
                bossTrophyBitmask |= facts.GetFact(NarrativeFactKey.TrophyUnlockedBitmask) & 0x7;
            }

            return new AchievementSummarySnapshot(all.Count, unlockedCount, unclaimedCount, bossTrophyBitmask);
        }

        public static int GetDisplaySortRank(in AchievementEntrySnapshot entry)
        {
            if (entry.IsClaimable)
                return 0;
            if (entry.HasReward && entry.RewardClaimed)
                return 2;
            return 1;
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

            for (int targetRank = 0; targetRank <= 2; targetRank++)
            {
                for (int i = 0; i < source.Count; i++)
                {
                    AchievementEntrySnapshot entry = source[i];
                    if (GetDisplaySortRank(in entry) != targetRank)
                        continue;

                    if (categoryFilter.HasValue && entry.Category != categoryFilter.Value)
                        continue;

                    if (stateFilter == AchievementStateFilter.Unlocked && !entry.IsUnlocked)
                        continue;

                    if (stateFilter == AchievementStateFilter.Claimable && !entry.IsClaimable)
                        continue;

                    if (stateFilter == AchievementStateFilter.Locked && entry.IsUnlocked)
                        continue;

                    destination.Add(entry);
                }
            }
        }

        /// <summary>
        /// Populates per-category unlocked and total counts into preallocated buffers of length >= 8 (Zero-GC).
        /// </summary>
        public static void ComputeCategoryCounts(
            IReadOnlyList<AchievementEntrySnapshot> source,
            int[] unlockedOut,
            int[] totalOut)
        {
            if (unlockedOut == null || totalOut == null) return;
            int len = Math.Min(unlockedOut.Length, totalOut.Length);
            for (int i = 0; i < len; i++)
            {
                unlockedOut[i] = 0;
                totalOut[i] = 0;
            }

            if (source == null) return;
            for (int i = 0; i < source.Count; i++)
            {
                AchievementEntrySnapshot entry = source[i];
                int catIdx = (int)entry.Category;
                if (catIdx < 0 || catIdx >= len) continue;
                totalOut[catIdx]++;
                if (entry.IsUnlocked)
                {
                    unlockedOut[catIdx]++;
                }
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
