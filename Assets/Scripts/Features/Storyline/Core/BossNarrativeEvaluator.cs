using System;
using FeaturesCombat;

namespace FeaturesStoryline.Core
{
    /// <summary>
    /// Visual delivery category for a boss encounter narrative beat.
    /// </summary>
    public enum BossNarrativeDeliveryKind : byte
    {
        None = 0,
        ClimaxTitleCard = 1,
        CombatBark = 2
    }

    /// <summary>
    /// Readonly narrative plan describing how a specific boss encounter should be presented
    /// and whether defeating it can trigger the main campaign ending.
    /// </summary>
    public readonly struct BossEncounterNarrativePlan
    {
        public readonly int Day;
        public readonly EnemyType BossType;
        public readonly BossNarrativeDeliveryKind DeliveryKind;
        public readonly string SpawnBeatId;
        public readonly string DefeatBeatId;
        public readonly bool IsFinalEndingEncounter;

        public BossEncounterNarrativePlan(
            int day,
            EnemyType bossType,
            BossNarrativeDeliveryKind deliveryKind,
            string spawnBeatId,
            string defeatBeatId,
            bool isFinalEndingEncounter)
        {
            Day = day;
            BossType = bossType;
            DeliveryKind = deliveryKind;
            SpawnBeatId = spawnBeatId;
            DefeatBeatId = defeatBeatId;
            IsFinalEndingEncounter = isFinalEndingEncounter;
        }
    }

    /// <summary>
    /// Pure C# Zero-GC evaluator mapping all 18 V0.4 boss encounters across the 100-day campaign
    /// (plus endless Day 101+ encounters) to canonical V0.5 narrative beats and ending guards.
    /// </summary>
    public static class BossNarrativeEvaluator
    {
        public const int TotalCampaignBossEncounters = 18;

        public static int GetTotalCampaignBossEncounters() => TotalCampaignBossEncounters;

        /// <summary>
        /// True only for the 3 major narrative climax boss encounters: Day 40 Cyclops, Day 70 Colossus, and Day 100 The Ranger.
        /// </summary>
        public static bool IsClimaxBossEncounter(int day, EnemyType bossType)
        {
            return (day == 40 && bossType == EnemyType.CyclopsTuberMaw) ||
                   (day == 70 && bossType == EnemyType.TaroColossus) ||
                   (day == 100 && bossType == EnemyType.TheRanger);
        }

        /// <summary>
        /// True only when killing The Ranger on Day 100 or later completes the main Heartroot Regulator storyline.
        /// </summary>
        public static bool IsFinalEndingBossKill(int day, EnemyType bossType)
        {
            return bossType == EnemyType.TheRanger && day >= 100;
        }

        /// <summary>
        /// True when The Ranger appears before Day 100 (Days 78-96 Vanguard raids), which must NOT finish the campaign.
        /// </summary>
        public static bool IsRangerVanguardEncounter(int day, EnemyType bossType)
        {
            return bossType == EnemyType.TheRanger && day > 0 && day < 100;
        }

        /// <summary>
        /// Resolves the canonical spawn/defeat beat IDs and delivery mode for any boss encounter.
        /// </summary>
        public static BossEncounterNarrativePlan ResolveEncounter(int day, EnemyType bossType)
        {
            switch (day)
            {
                case 40 when bossType == EnemyType.CyclopsTuberMaw:
                    return new BossEncounterNarrativePlan(day, bossType, BossNarrativeDeliveryKind.ClimaxTitleCard, "D40_CYCLOPS_SPAWN", "D40_CYCLOPS_VICTORY", false);
                case 45 when bossType == EnemyType.CyclopsTuberMaw:
                    return new BossEncounterNarrativePlan(day, bossType, BossNarrativeDeliveryKind.CombatBark, "D45_CYCLOPS_BARK", null, false);
                case 50 when bossType == EnemyType.CyclopsTuberMaw:
                    return new BossEncounterNarrativePlan(day, bossType, BossNarrativeDeliveryKind.CombatBark, "D50_CYCLOPS_BARK", null, false);
                case 55 when bossType == EnemyType.CyclopsTuberMaw:
                    return new BossEncounterNarrativePlan(day, bossType, BossNarrativeDeliveryKind.CombatBark, "D55_CYCLOPS_BARK", null, false);
                case 60 when bossType == EnemyType.CyclopsTuberMaw:
                    return new BossEncounterNarrativePlan(day, bossType, BossNarrativeDeliveryKind.CombatBark, "D60_CYCLOPS_BARK", null, false);

                case 70 when bossType == EnemyType.TaroColossus:
                    return new BossEncounterNarrativePlan(day, bossType, BossNarrativeDeliveryKind.ClimaxTitleCard, "D70_COLOSSUS_SPAWN", "D70_COLOSSUS_VICTORY", false);
                case 75 when bossType == EnemyType.TaroColossus:
                    return new BossEncounterNarrativePlan(day, bossType, BossNarrativeDeliveryKind.CombatBark, "D75_COLOSSUS_BARK", null, false);
                case 78 when bossType == EnemyType.TheRanger:
                    return new BossEncounterNarrativePlan(day, bossType, BossNarrativeDeliveryKind.CombatBark, "D78_RANGER_VANGUARD_SPAWN", "D78_RANGER_VANGUARD_RETREAT", false);
                case 80 when bossType == EnemyType.TaroColossus:
                    return new BossEncounterNarrativePlan(day, bossType, BossNarrativeDeliveryKind.CombatBark, "D80_COLOSSUS_BARK", null, false);
                case 82 when bossType == EnemyType.TheRanger:
                    return new BossEncounterNarrativePlan(day, bossType, BossNarrativeDeliveryKind.CombatBark, "D82_RANGER_VANGUARD_BARK", "D78_RANGER_VANGUARD_RETREAT", false);

                case 85 when bossType == EnemyType.CyclopsTuberMaw:
                    return new BossEncounterNarrativePlan(day, bossType, BossNarrativeDeliveryKind.CombatBark, "D85_DUAL_GUARDIAN_BARK", null, false);
                case 85 when bossType == EnemyType.TaroColossus:
                    return new BossEncounterNarrativePlan(day, bossType, BossNarrativeDeliveryKind.CombatBark, "D85_DUAL_COLOSSUS_BARK", null, false);

                case 86 when bossType == EnemyType.TheRanger:
                    return new BossEncounterNarrativePlan(day, bossType, BossNarrativeDeliveryKind.CombatBark, "D86_RANGER_VANGUARD_BARK", "D78_RANGER_VANGUARD_RETREAT", false);
                case 90 when bossType == EnemyType.TaroColossus:
                    return new BossEncounterNarrativePlan(day, bossType, BossNarrativeDeliveryKind.CombatBark, "D90_COLOSSUS_BARK", null, false);
                case 92 when bossType == EnemyType.TheRanger:
                    return new BossEncounterNarrativePlan(day, bossType, BossNarrativeDeliveryKind.CombatBark, "D92_RANGER_VANGUARD_BARK", "D78_RANGER_VANGUARD_RETREAT", false);
                case 95 when bossType == EnemyType.TaroColossus:
                    return new BossEncounterNarrativePlan(day, bossType, BossNarrativeDeliveryKind.CombatBark, "D95_COLOSSUS_BARK", null, false);
                case 96 when bossType == EnemyType.TheRanger:
                    return new BossEncounterNarrativePlan(day, bossType, BossNarrativeDeliveryKind.CombatBark, "D96_RANGER_VANGUARD_BARK", "D78_RANGER_VANGUARD_RETREAT", false);

                case 100 when bossType == EnemyType.TheRanger:
                    return new BossEncounterNarrativePlan(day, bossType, BossNarrativeDeliveryKind.ClimaxTitleCard, "D100_RANGER_SPAWN", "D100_VICTORY", true);
            }

            if (bossType == EnemyType.CyclopsTuberMaw)
            {
                return new BossEncounterNarrativePlan(day, bossType, BossNarrativeDeliveryKind.CombatBark, "ENDLESS_CYCLOPS_BARK", null, false);
            }
            if (bossType == EnemyType.TaroColossus)
            {
                return new BossEncounterNarrativePlan(day, bossType, BossNarrativeDeliveryKind.CombatBark, "ENDLESS_COLOSSUS_BARK", null, false);
            }
            if (bossType == EnemyType.TheRanger)
            {
                bool isEndingDay = day >= 100;
                return new BossEncounterNarrativePlan(
                    day,
                    bossType,
                    BossNarrativeDeliveryKind.CombatBark,
                    isEndingDay ? "ENDLESS_RANGER_BARK" : "D78_RANGER_VANGUARD_SPAWN",
                    isEndingDay ? null : "D78_RANGER_VANGUARD_RETREAT",
                    isEndingDay);
            }

            return new BossEncounterNarrativePlan(day, bossType, BossNarrativeDeliveryKind.None, null, null, false);
        }
    }
}
