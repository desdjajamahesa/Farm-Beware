using System;
using System.Collections.Generic;
using FarmBeware.Core.Runtime;
using FeaturesCombat;
using FeaturesCombat.Wave;

namespace FeaturesStoryline.Core
{
    public enum StoryCropKind
    {
        None = 0,
        SweetPotato = 1,
        Taro = 2,
        Corn = 3
    }

    public readonly struct DailyObjectiveSpec
    {
        public readonly int MinDay;
        public readonly int MaxDay;
        public readonly string ObjectiveId;
        public readonly string Title;
        public readonly string Description;
        public readonly int TargetCount;
        public readonly NarrativeFactKey FactKey;
        public readonly bool SyncFactProgress;
        public readonly bool CompleteWhenTargetReached;
        public readonly bool UseBitmaskCheck;
        public readonly int CompletionBitmask;
        public readonly bool RefreshPlantedCropCounts;

        public DailyObjectiveSpec(
            int minDay,
            int maxDay,
            string objectiveId,
            string title,
            string description,
            int targetCount,
            NarrativeFactKey factKey,
            bool syncFactProgress = false,
            bool completeWhenTargetReached = false,
            bool useBitmaskCheck = false,
            int completionBitmask = 0,
            bool refreshPlantedCropCounts = false)
        {
            MinDay = minDay;
            MaxDay = maxDay;
            ObjectiveId = objectiveId;
            Title = title;
            Description = description;
            TargetCount = targetCount;
            FactKey = factKey;
            SyncFactProgress = syncFactProgress;
            CompleteWhenTargetReached = completeWhenTargetReached;
            UseBitmaskCheck = useBitmaskCheck;
            CompletionBitmask = completionBitmask;
            RefreshPlantedCropCounts = refreshPlantedCropCounts;
        }

        public bool MatchesDay(int day) => day >= MinDay && day <= MaxDay;
    }

    public readonly struct MilestoneBeatObjectiveLink
    {
        public readonly string BeatId;
        public readonly string ObjectiveId;

        public MilestoneBeatObjectiveLink(string beatId, string objectiveId)
        {
            BeatId = beatId;
            ObjectiveId = objectiveId;
        }
    }

    public readonly struct BossKillDirective
    {
        public readonly bool Matched;
        public readonly int TrophyBit;
        public readonly string ObjectiveId;
        public readonly bool IsFinalEndingKill;

        public BossKillDirective(bool matched, int trophyBit, string objectiveId, bool isFinalEndingKill)
        {
            Matched = matched;
            TrophyBit = trophyBit;
            ObjectiveId = objectiveId;
            IsFinalEndingKill = isFinalEndingKill;
        }
    }

    /// <summary>
    /// Stateless pure C# OCP catalog for Greenhollow daily objectives, milestone beat links,
    /// crop classification, and boss-kill narrative directives. Zero-GC on all lookups.
    /// </summary>
    public static class StoryObjectiveCatalog
    {
        public static readonly DailyObjectiveSpec[] DailyObjectives =
        {
            // Early-arc preparation & mechanic introduction windows
            new DailyObjectiveSpec(
                4, 5,
                "OBJ_D4_WORKBENCH_UPGRADE",
                "Workbench: Harden Weapon",
                "Upgrade weapon to Level 2 at the Workbench before Dusk",
                2,
                NarrativeFactKey.WeaponBaseLevel,
                syncFactProgress: true,
                completeWhenTargetReached: true),
            new DailyObjectiveSpec(
                11, 12,
                "OBJ_D11_WASH_TARO",
                "Armored Harvest: Clean Taro",
                "Harvest Taro and wash 3 roots at the Kitchen Sink",
                3,
                NarrativeFactKey.WashedCount_Taro,
                syncFactProgress: true,
                completeWhenTargetReached: true),
            new DailyObjectiveSpec(
                35, 39,
                "OBJ_D35_SIEGE_COOKING",
                "Siege Prep: Cook Battle Food",
                "Cook 3 combat buff dishes at the Kitchen Stove before Day 40",
                3,
                NarrativeFactKey.MealsCookedCount,
                syncFactProgress: true,
                completeWhenTargetReached: true),

            // Specific campaign milestone days
            new DailyObjectiveSpec(
                1, 1,
                "OBJ_D1_FIRST_STEPS",
                "First Steps: Till & Plant",
                "Till 1 plot, draw well water, and plant Sweet Potato",
                1,
                NarrativeFactKey.PlantedCount_SweetPotato,
                syncFactProgress: true,
                refreshPlantedCropCounts: true),
            new DailyObjectiveSpec(
                10, 10,
                "OBJ_D10_THE_RETURN",
                "The Return: Hold Ten Nights",
                "Endure the tenth night in Greenhollow as surface anomalies intensify",
                1,
                NarrativeFactKey.CurrentDay),
            new DailyObjectiveSpec(
                20, 20,
                "OBJ_D20_CORRUPTED_SOIL",
                "Corrupted Soil: Grandfather's Research",
                "Uncover subterranean soil telemetry and cleanse Taro harvests",
                1,
                NarrativeFactKey.DirtyCropsWashedCount),
            new DailyObjectiveSpec(
                30, 30,
                "OBJ_D30_THREE_SEEDS",
                "The Three Seeds: Balanced Harvest",
                "Grow Sweet Potato, Taro, and Corn on Greenhollow terraces",
                3,
                NarrativeFactKey.PlantedCount_Corn,
                refreshPlantedCropCounts: true),
            new DailyObjectiveSpec(
                50, 50,
                "OBJ_D50_THE_UNDERGROUND",
                "The Underground: Trace the Heartroot",
                "Follow the south sinkhole passage to the living Heartroot",
                1,
                NarrativeFactKey.NexaPhytoTruthLevel),
            new DailyObjectiveSpec(
                60, 60,
                "OBJ_D60_BROKEN_REGULATOR",
                "The Broken Regulator: Inspect Core",
                "Examine Grandfather's schematics for the cracked Heartroot Regulator",
                1,
                NarrativeFactKey.NexaPhytoTruthLevel),
            new DailyObjectiveSpec(
                80, 80,
                "OBJ_D80_DEEPENING_CORRUPTION",
                "Deepening Corruption: Stabilize Terraces",
                "Weather escalating Heartroot surges and stockpile rations",
                1,
                NarrativeFactKey.NexaPhytoCorruptionLevel),
            new DailyObjectiveSpec(
                90, 90,
                "OBJ_D90_FINAL_PREPARATION",
                "Final Preparation: Forge Regulator Seals",
                "Prepare workbench gear and supplies before Arc 10 begins",
                1,
                NarrativeFactKey.CurrentDay),

            // Boss countdown arcs
            new DailyObjectiveSpec(
                31, 40,
                "OBJ_D40_FIRST_GUARDIAN",
                "The First Guardian: Cyclops Tuber Maw",
                "Defeat Cyclops Tuber Maw on Day 40 to breach the underground cavern",
                1,
                NarrativeFactKey.TrophyUnlockedBitmask,
                syncFactProgress: true,
                useBitmaskCheck: true,
                completionBitmask: 1),
            new DailyObjectiveSpec(
                61, 70,
                "OBJ_D70_TARO_COLOSSUS",
                "The Colossus: Shatter the Warden",
                "Defeat Taro Colossus on Day 70 to clear the Regulator chamber",
                1,
                NarrativeFactKey.TrophyUnlockedBitmask,
                syncFactProgress: true,
                useBitmaskCheck: true,
                completionBitmask: 2),
            new DailyObjectiveSpec(
                91, int.MaxValue,
                "OBJ_D100_HEARTROOT_REGULATOR",
                "The Last Harvest: Repair Heartroot Regulator",
                "Defeat The Ranger on Day 100 and stabilize the Heartroot Regulator",
                1,
                NarrativeFactKey.TheRangerSlayed,
                syncFactProgress: true,
                completeWhenTargetReached: true)
        };

        public static readonly MilestoneBeatObjectiveLink[] MilestoneLinks =
        {
            new MilestoneBeatObjectiveLink("D10_ARC1_MILESTONE", "OBJ_D10_THE_RETURN"),
            new MilestoneBeatObjectiveLink("D20_ARC2_MILESTONE", "OBJ_D20_CORRUPTED_SOIL"),
            new MilestoneBeatObjectiveLink("D50_HEARTROOT_DISCOVERY", "OBJ_D50_THE_UNDERGROUND"),
            new MilestoneBeatObjectiveLink("D60_REGULATOR_TRUTH", "OBJ_D60_BROKEN_REGULATOR"),
            new MilestoneBeatObjectiveLink("D80_CORRUPTION_PEAK", "OBJ_D80_DEEPENING_CORRUPTION"),
            new MilestoneBeatObjectiveLink("D90_FINAL_PREP_MILESTONE", "OBJ_D90_FINAL_PREPARATION")
        };

        /// <summary>
        /// Populates caller-provided buffer with all story objective descriptors active on <paramref name="day"/>.
        /// </summary>
        public static void CollectObjectivesForDay(int day, List<DailyObjectiveSpec> results)
        {
            if (results == null) return;
            results.Clear();
            if (day < 1) return;

            for (int i = 0; i < DailyObjectives.Length; i++)
            {
                if (DailyObjectives[i].MatchesDay(day))
                {
                    results.Add(DailyObjectives[i]);
                }
            }
        }

        /// <summary>
        /// Resolves the objective ID to complete when a campaign milestone beat is triggered.
        /// </summary>
        public static bool TryGetMilestoneObjective(string beatId, out string objectiveId)
        {
            objectiveId = null;
            if (string.IsNullOrEmpty(beatId)) return false;

            for (int i = 0; i < MilestoneLinks.Length; i++)
            {
                if (string.Equals(MilestoneLinks[i].BeatId, beatId, StringComparison.OrdinalIgnoreCase))
                {
                    objectiveId = MilestoneLinks[i].ObjectiveId;
                    return !string.IsNullOrEmpty(objectiveId);
                }
            }

            return false;
        }

        /// <summary>
        /// Classifies planted crop item names into narrative crop counter categories without regex or allocations.
        /// </summary>
        public static StoryCropKind ClassifyCropName(string itemName)
        {
            if (string.IsNullOrEmpty(itemName)) return StoryCropKind.None;

            if (itemName.IndexOf("SweetPotato", StringComparison.OrdinalIgnoreCase) >= 0 ||
                itemName.IndexOf("Sweet Potato", StringComparison.OrdinalIgnoreCase) >= 0 ||
                itemName.IndexOf("sweet_potato", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return StoryCropKind.SweetPotato;
            }

            if (itemName.IndexOf("Taro", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return StoryCropKind.Taro;
            }

            if (itemName.IndexOf("Corn", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return StoryCropKind.Corn;
            }

            return StoryCropKind.None;
        }

        /// <summary>
        /// Resolves trophy bitmask, objective completion, and Day 100 ending state for boss defeats.
        /// </summary>
        public static BossKillDirective ResolveBossKill(int currentDay, EnemyType enemyType)
        {
            if (enemyType == EnemyType.CyclopsTuberMaw)
            {
                return new BossKillDirective(true, 1, "OBJ_D40_FIRST_GUARDIAN", false);
            }

            if (enemyType == EnemyType.TaroColossus)
            {
                return new BossKillDirective(true, 2, "OBJ_D70_TARO_COLOSSUS", false);
            }

            if (BossNarrativeEvaluator.IsFinalEndingBossKill(currentDay, enemyType))
            {
                return new BossKillDirective(true, 4, "OBJ_D100_HEARTROOT_REGULATOR", true);
            }

            return default;
        }
    }
}
