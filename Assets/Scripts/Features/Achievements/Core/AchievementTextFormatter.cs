using System;
using FarmBeware.Core.Runtime;

namespace FeaturesAchievements.Core
{
    /// <summary>
    /// Stateless formatting and idempotent reward claim guard helpers for the Achievements modal UI.
    /// Operates strictly against narrow ISP contracts (IAchievementQuery / IAchievementRewardActions).
    /// </summary>
    public static class AchievementTextFormatter
    {
        public static string FormatSummaryText(int unlockedCount, int totalCount, int completionPercent, int lockedCount)
        {
            return
                $"Unlocked: <color=#FFD54F><b>{unlockedCount} / {totalCount}</b></color> ({completionPercent}%)\n" +
                $"Remaining: <b>{lockedCount}</b>";
        }

        public static string FormatClaimAllLabel(int unclaimedRewardCount)
        {
            return unclaimedRewardCount > 0
                ? $"CLAIM ALL ({unclaimedRewardCount})"
                : "ALL REWARDS CLAIMED";
        }

        public static string FormatBossTrophyStripText(int bossTrophiesUnlockedCount, int bossTrophyBitmask)
        {
            bool hasCyclops = (bossTrophyBitmask & 1) != 0;
            bool hasColossus = (bossTrophyBitmask & 2) != 0;
            bool hasRanger = (bossTrophyBitmask & 4) != 0;

            string c1 = hasCyclops ? "<color=#81C784>[OK Cyclops]</color>" : "<color=#B0A590>[- Cyclops]</color>";
            string c2 = hasColossus ? "<color=#81C784>[OK Colossus]</color>" : "<color=#B0A590>[- Colossus]</color>";
            string c3 = hasRanger ? "<color=#81C784>[OK The Ranger]</color>" : "<color=#B0A590>[- The Ranger]</color>";

            return $"<color=#FFD54F><b>BOSS TROPHIES: {bossTrophiesUnlockedCount} / 3</b></color>    {c1}   {c2}   {c3}";
        }

        public static string FormatAllCategoriesLabel(int unlockedCount, int totalCount)
        {
            return $"All Categories ({unlockedCount}/{totalCount})";
        }

        public static string FormatCategoryTabLabel(
            string categoryLabel,
            string categoryHex,
            int unlockedCount,
            int totalCount,
            bool isActive)
        {
            string dotHex = isActive ? "241408" : categoryHex;
            return $"<color=#{dotHex}>•</color> {categoryLabel} ({unlockedCount}/{totalCount})";
        }

        public static string FormatCardHeader(
            string categoryLabel,
            string categoryHex,
            string title,
            bool isClaimable,
            bool isUnlocked)
        {
            string statusTag = isClaimable
                ? "<color=#FFD54F>[CLAIMABLE]</color> "
                : (isUnlocked ? "<color=#81C784>[UNLOCKED]</color> " : string.Empty);
            return $"{statusTag}<color=#{categoryHex}>[{categoryLabel}]</color>  <b>{title}</b>";
        }

        public static string FormatClaimButtonLabel(string rewardSummary, bool isClaimable)
        {
            return isClaimable ? $"CLAIM ({rewardSummary})" : "[OK] CLAIMED";
        }

        public static string FormatProgressText(int currentProgress, int targetProgress, int progressPercent)
        {
            return $"{currentProgress:N0}/{targetProgress:N0} ({progressPercent}%)";
        }

        /// <summary>
        /// Verifies that an achievement exists, is unlocked, and has not already been claimed before invoking claim actions.
        /// </summary>
        public static bool CanClaimSingle(IAchievementQuery query, string achievementId)
        {
            if (query == null || string.IsNullOrEmpty(achievementId))
            {
                return false;
            }

            return query.IsUnlocked(achievementId) && !query.IsRewardClaimed(achievementId);
        }

        /// <summary>
        /// Idempotently claims a single unlocked reward, guarding against duplicate or premature claims.
        /// </summary>
        public static bool TryClaimSingleIdempotent(
            IAchievementQuery query,
            IAchievementRewardActions actions,
            string achievementId)
        {
            if (actions == null || !CanClaimSingle(query, achievementId))
            {
                return false;
            }

            return actions.TryClaimReward(achievementId);
        }

        /// <summary>
        /// Idempotently claims all currently claimable rewards when at least one unclaimed reward exists.
        /// </summary>
        public static int TryClaimAllIdempotent(IAchievementQuery query, IAchievementRewardActions actions)
        {
            if (query == null || actions == null || query.UnclaimedRewardCount <= 0)
            {
                return 0;
            }

            return actions.TryClaimAllRewards();
        }
    }
}
