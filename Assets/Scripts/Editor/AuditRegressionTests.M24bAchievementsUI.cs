using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using FarmBeware.Core.Runtime;
using FeaturesAchievements.Core;
using FeaturesAchievements.UI;
using NUnit.Framework;
using UnityEngine;

namespace FarmBeware.EditorTests
{
    [TestFixture]
    public class AuditRegressionTests_M24bAchievementsUI
    {
        private static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        private sealed class FakeAchievementBackend : IAchievementQuery, IAchievementRewardActions
        {
            public readonly HashSet<string> Unlocked = new HashSet<string>(StringComparer.Ordinal);
            public readonly HashSet<string> Claimed = new HashSet<string>(StringComparer.Ordinal);
            public readonly Dictionary<string, int> Progress = new Dictionary<string, int>(StringComparer.Ordinal);
            public int SingleClaimCalls { get; private set; }
            public int ClaimAllCalls { get; private set; }

            public int TotalCount => AchievementDatabase.All.Count;
            public int UnlockedCount => Unlocked.Count;
            public int UnclaimedRewardCount
            {
                get
                {
                    int count = 0;
                    IReadOnlyList<AchievementDefinition> all = AchievementDatabase.All;
                    for (int i = 0; i < all.Count; i++)
                    {
                        AchievementDefinition def = all[i];
                        if (Unlocked.Contains(def.Id) &&
                            AchievementEngine.HasClaimableReward(def) &&
                            !Claimed.Contains(def.Id))
                        {
                            count++;
                        }
                    }
                    return count;
                }
            }

            public int UnreadCount => 0;
            public bool IsUnlocked(string achievementId) => Unlocked.Contains(achievementId);
            public bool IsRewardClaimed(string achievementId) => Claimed.Contains(achievementId);
            public int GetProgress(string achievementId) => Progress.TryGetValue(achievementId, out int v) ? v : 0;
            public bool IsCosmeticUnlocked(string cosmeticId) => false;

            public event Action<string> OnAchievementUnlocked;
            public event Action OnAchievementsChanged;
            public event Action OnNotificationCountChanged;

            public bool TryClaimReward(string achievementId)
            {
                SingleClaimCalls++;
                if (!Unlocked.Contains(achievementId) || Claimed.Contains(achievementId))
                    return false;
                Claimed.Add(achievementId);
                return true;
            }

            public int TryClaimAllRewards()
            {
                ClaimAllCalls++;
                int claimedNow = 0;
                IReadOnlyList<AchievementDefinition> all = AchievementDatabase.All;
                for (int i = 0; i < all.Count; i++)
                {
                    AchievementDefinition def = all[i];
                    if (Unlocked.Contains(def.Id) &&
                        AchievementEngine.HasClaimableReward(def) &&
                        Claimed.Add(def.Id))
                    {
                        claimedNow++;
                    }
                }
                return claimedNow;
            }

            public void MarkAllRead() { }
            public void ShowAchievements() { }

            public void ClearUnusedWarnings()
            {
                OnAchievementUnlocked?.Invoke(string.Empty);
                OnAchievementsChanged?.Invoke();
                OnNotificationCountChanged?.Invoke();
            }
        }

        private sealed class EmptyFactBoard : INarrativeFactBoard
        {
            public int GetFact(NarrativeFactKey key) => 0;
            public void SetFact(NarrativeFactKey key, int value) { }
            public void AddFact(NarrativeFactKey key, int delta) { }
            public void MaxFact(NarrativeFactKey key, int candidate) { }
            public bool EvaluateConditions(ReadOnlySpan<NarrativeFactCondition> conditions, out int specificityScore)
            {
                specificityScore = 0;
                return false;
            }
            public void ApplyMutation(NarrativeFactMutation mutation) { }
            public void CopyRawFacts(int[] destination) { }
            public void LoadRawFacts(int[] source) { }
            public void ResetFacts() { }
            public event Action<NarrativeFactKey, int> OnFactChanged;

            public void ClearUnusedWarnings()
            {
                OnFactChanged?.Invoke(default, 0);
            }
        }

        [Test]
        public void M24b_ViewAggregator_OcpLookupTables_CoverAllCategoriesAndDifficulties()
        {
            Array categories = Enum.GetValues(typeof(AchievementCategory));
            for (int i = 0; i < categories.Length; i++)
            {
                var cat = (AchievementCategory)categories.GetValue(i);
                string label = AchievementViewAggregator.GetCategoryLabel(cat);
                Color color = AchievementViewAggregator.GetCategoryAccentColor(cat);
                string hex = AchievementViewAggregator.GetCategoryAccentHex(cat);

                Assert.IsFalse(string.IsNullOrEmpty(label), $"Empty label for category {cat}");
                Assert.AreNotEqual(Color.white, color, $"Fallback color returned for {cat}");
                Assert.AreEqual(6, hex.Length, $"Hex length mismatch for {cat}");
                Assert.AreEqual(ColorUtility.ToHtmlStringRGB(color), hex, $"Precomputed hex mismatch for {cat}");
            }

            Array diffs = Enum.GetValues(typeof(AchievementDifficulty));
            for (int i = 0; i < diffs.Length; i++)
            {
                var diff = (AchievementDifficulty)diffs.GetValue(i);
                string label = AchievementViewAggregator.GetDifficultyLabel(diff);
                Color color = AchievementViewAggregator.GetDifficultyColor(diff);

                Assert.IsFalse(string.IsNullOrEmpty(label), $"Empty label for difficulty {diff}");
                Assert.AreNotEqual(Color.white, color, $"Fallback color returned for {diff}");
            }
        }

        [Test]
        public void M24b_ViewAggregator_AggregationFilteringPrioritySortAndProgress()
        {
            IReadOnlyList<AchievementDefinition> allDefs = AchievementDatabase.All;
            Assert.GreaterOrEqual(allDefs.Count, 74);

            AchievementDefinition rewardClaimableDef = null;
            AchievementDefinition rewardClaimedDef = null;
            AchievementDefinition lockedDef = null;
            for (int i = 0; i < allDefs.Count; i++)
            {
                AchievementDefinition d = allDefs[i];
                if (AchievementEngine.HasClaimableReward(d))
                {
                    if (rewardClaimableDef == null) rewardClaimableDef = d;
                    else if (rewardClaimedDef == null) rewardClaimedDef = d;
                }
                else if (lockedDef == null && d.TargetProgress > 1)
                {
                    lockedDef = d;
                }
            }
            if (lockedDef == null) lockedDef = allDefs[allDefs.Count - 1];

            Assert.IsNotNull(rewardClaimableDef);
            Assert.IsNotNull(rewardClaimedDef);

            var backend = new FakeAchievementBackend();
            backend.Unlocked.Add(rewardClaimableDef.Id);
            backend.Unlocked.Add(rewardClaimedDef.Id);
            backend.Claimed.Add(rewardClaimedDef.Id);
            if (lockedDef.TargetProgress > 1)
            {
                backend.Progress[lockedDef.Id] = Math.Max(1, lockedDef.TargetProgress / 2);
            }

            var allBuf = new List<AchievementEntrySnapshot>(74);
            AchievementSummarySnapshot summary = AchievementViewAggregator.BuildEntries(backend, allBuf, new EmptyFactBoard());
            Assert.AreEqual(allDefs.Count, summary.TotalCount);
            Assert.AreEqual(2, summary.UnlockedCount);
            Assert.AreEqual(1, summary.UnclaimedRewardCount);

            var filtered = new List<AchievementEntrySnapshot>(74);
            AchievementViewAggregator.FilterEntries(allBuf, null, AchievementStateFilter.All, filtered);
            Assert.AreEqual(allDefs.Count, filtered.Count);
            Assert.AreEqual(rewardClaimableDef.Id, filtered[0].Id, "Claimable achievement must appear first (rank 0).");
            Assert.AreEqual(rewardClaimedDef.Id, filtered[filtered.Count - 1].Id, "Claimed achievement must sort after in-progress/locked (rank 2).");

            AchievementViewAggregator.FilterEntries(allBuf, null, AchievementStateFilter.Claimable, filtered);
            Assert.AreEqual(1, filtered.Count);
            Assert.AreEqual(rewardClaimableDef.Id, filtered[0].Id);

            AchievementViewAggregator.SortEntriesByPriority(allBuf);
            Assert.AreEqual(rewardClaimableDef.Id, allBuf[0].Id);
            Assert.AreEqual(rewardClaimedDef.Id, allBuf[allBuf.Count - 1].Id);

            if (lockedDef.TargetProgress > 1)
            {
                var snap = new AchievementEntrySnapshot(lockedDef, backend.GetProgress(lockedDef.Id), isUnlocked: false, rewardClaimed: false);
                Assert.Greater(snap.ProgressPercent, 0);
                Assert.LessOrEqual(snap.ProgressPercent, 100);
            }
        }

        [Test]
        public void M24b_ClaimGuard_IdempotencyAndPreconditionChecks()
        {
            AchievementDefinition rewardDef = null;
            IReadOnlyList<AchievementDefinition> all = AchievementDatabase.All;
            for (int i = 0; i < all.Count; i++)
            {
                if (AchievementEngine.HasClaimableReward(all[i]))
                {
                    rewardDef = all[i];
                    break;
                }
            }
            Assert.IsNotNull(rewardDef);

            var backend = new FakeAchievementBackend();

            // Locked achievement cannot be claimed
            Assert.IsFalse(AchievementTextFormatter.TryClaimSingleIdempotent(backend, backend, rewardDef.Id));
            Assert.AreEqual(0, backend.SingleClaimCalls);

            // Unlock and claim once -> second claim is blocked by guard before calling action
            backend.Unlocked.Add(rewardDef.Id);
            Assert.IsTrue(AchievementTextFormatter.CanClaimSingle(backend, rewardDef.Id));
            Assert.IsTrue(AchievementTextFormatter.TryClaimSingleIdempotent(backend, backend, rewardDef.Id));
            Assert.AreEqual(1, backend.SingleClaimCalls);

            Assert.IsFalse(AchievementTextFormatter.TryClaimSingleIdempotent(backend, backend, rewardDef.Id));
            Assert.AreEqual(1, backend.SingleClaimCalls, "Already claimed reward must not invoke TryClaimReward again.");

            // ClaimAll guard returns 0 immediately when no unclaimed rewards remain
            Assert.AreEqual(0, AchievementTextFormatter.TryClaimAllIdempotent(backend, backend));
            Assert.AreEqual(0, backend.ClaimAllCalls);

            // Unlock another rewardable achievement -> ClaimAll succeeds once, then subsequent calls short-circuit
            AchievementDefinition secondReward = null;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].Id != rewardDef.Id && AchievementEngine.HasClaimableReward(all[i]))
                {
                    secondReward = all[i];
                    break;
                }
            }
            Assert.IsNotNull(secondReward);
            backend.Unlocked.Add(secondReward.Id);
            Assert.AreEqual(1, AchievementTextFormatter.TryClaimAllIdempotent(backend, backend));
            Assert.AreEqual(1, backend.ClaimAllCalls);
            Assert.AreEqual(0, AchievementTextFormatter.TryClaimAllIdempotent(backend, backend));
            Assert.AreEqual(1, backend.ClaimAllCalls);
        }

        [Test]
        public void M24b_AchievementsUI_And_Aggregator_StaticSolidIspLinqGuard()
        {
            string uiPath = Path.Combine(ProjectRoot, "Assets/Scripts/Features/Achievements/UI/AchievementsUI.cs");
            string aggPath = Path.Combine(ProjectRoot, "Assets/Scripts/Features/Achievements/UI/AchievementViewAggregator.cs");
            string fmtPath = Path.Combine(ProjectRoot, "Assets/Scripts/Features/Achievements/Core/AchievementTextFormatter.cs");

            Assert.IsTrue(File.Exists(uiPath));
            Assert.IsTrue(File.Exists(aggPath));
            Assert.IsTrue(File.Exists(fmtPath));

            string uiSrc = File.ReadAllText(uiPath);
            string aggSrc = File.ReadAllText(aggPath);
            string fmtSrc = File.ReadAllText(fmtPath);

            Assert.IsFalse(Regex.IsMatch(uiSrc, @"\busing\s+System\.Linq\s*;"));
            Assert.IsFalse(Regex.IsMatch(aggSrc, @"\busing\s+System\.Linq\s*;"));
            Assert.IsFalse(Regex.IsMatch(fmtSrc, @"\busing\s+System\.Linq\s*;"));

            Assert.AreEqual(0, Regex.Matches(aggSrc, @"\bswitch\b").Count, "AchievementViewAggregator must have 0 switch statements (OCP).");
            Assert.AreEqual(0, Regex.Matches(uiSrc, @"\bswitch\b").Count, "AchievementsUI must have 0 switch statements.");

            // Strict ISP enforcement: no fat IAchievementService, IAchievementPersistence, or IPlayerContext in AchievementsUI / Aggregator
            Assert.IsFalse(uiSrc.Contains("IAchievementService"), "AchievementsUI must depend only on narrow IAchievementQuery / IAchievementRewardActions.");
            Assert.IsFalse(uiSrc.Contains("IAchievementPersistence"), "AchievementsUI must not depend on IAchievementPersistence.");
            Assert.IsFalse(uiSrc.Contains("IPlayerContext"), "AchievementsUI must use narrow IPlayerInputLockService instead of fat IPlayerContext.");
            Assert.IsFalse(aggSrc.Contains("IAchievementService"), "AchievementViewAggregator must use IAchievementQuery instead of fat IAchievementService.");
            Assert.IsFalse(aggSrc.Contains("IAchievementPersistence"));

            int uiInstances = Regex.Matches(uiSrc, @"\.Instance\b").Count;
            Assert.LessOrEqual(uiInstances, 4, $"AchievementsUI.cs .Instance refs must stay <=4 (down from 10); actual={uiInstances}.");
        }
    }
}
