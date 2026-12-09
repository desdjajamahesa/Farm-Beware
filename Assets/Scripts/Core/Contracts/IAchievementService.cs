using System;
using System.Collections.Generic;

namespace FarmBeware.Core.Runtime
{
    public enum AchievementCategory : byte
    {
        Farming = 0,
        Economy = 1,
        Cooking = 2,
        Combat = 3,
        Boss = 4,
        WeaponUpgrade = 5,
        Survival = 6,
        Special = 7
    }

    public enum AchievementDifficulty : byte
    {
        Easy = 0,
        Medium = 1,
        Hard = 2,
        VeryHard = 3
    }

    public enum AchievementFoodType : byte
    {
        None = 0,
        Recovery = 1,
        Stamina = 2,
        Battle = 3
    }

    /// <summary>
    /// Immutable catalog definition for an achievement entry.
    /// </summary>
    public sealed class AchievementDefinition
    {
        public string Id { get; }
        public string Title { get; }
        public string Requirement { get; }
        public AchievementCategory Category { get; }
        public AchievementDifficulty Difficulty { get; }
        public int TargetProgress { get; }
        public int RewardGold { get; }
        public string RewardCosmeticId { get; }
        public string RewardSummary { get; }

        public AchievementDefinition(
            string id,
            string title,
            string requirement,
            AchievementCategory category,
            AchievementDifficulty difficulty,
            int targetProgress = 1,
            int rewardGold = 0,
            string rewardCosmeticId = "",
            string rewardSummary = "")
        {
            Id = id;
            Title = title;
            Requirement = requirement;
            Category = category;
            Difficulty = difficulty;
            TargetProgress = targetProgress > 0 ? targetProgress : 1;
            RewardGold = rewardGold > 0 ? rewardGold : 0;
            RewardCosmeticId = rewardCosmeticId ?? "";
            RewardSummary = rewardSummary ?? "";
        }
    }

    [Serializable]
    public sealed class AchievementSaveEntry
    {
        public string id;
        public int currentProgress;
        public bool isUnlocked;
        public bool rewardClaimed;
    }

    [Serializable]
    public sealed class AchievementCountersSaveData
    {
        public int totalCropsHarvested;
        public int sweetPotatoHarvested;
        public int taroHarvested;
        public int cornHarvested;
        public int totalCropsSold;
        public int totalGoldEarnedFromFarming;
        public int totalGoldSpentOnUpgrades;
        public int totalGoldEarned;
        public int totalFoodsCooked;
        public int totalMonstersKilled;
        public int tuberMawKilled;
        public int taroBruteKilled;
        public int cornMusketeerKilled;
        public int dodgesCount;
        public int nightsSurvived;
        public int totalWavesCompleted;
        public int consecutiveNightsNoSkip;
        public bool defeatedCyclops;
        public bool defeatedColossus;
        public bool defeatedRanger;
        public bool unlockedSweetPotatoSpec;
        public bool unlockedTaroSpec;
        public bool unlockedCornSpec;
        public int trackedDay;
        public bool harvestedSweetPotatoToday;
        public bool harvestedTaroToday;
        public bool harvestedCornToday;
        public bool farmedToday;
        public bool cookedToday;
        public bool soldCropToday;
        public bool upgradedToday;
        public bool skippedDayWithBed;
        public int highestDayReached;
        public int highestWeaponLevel = 1;
        public int highestArmorLevel = 1;
        public bool runDefeatedCyclops;
        public bool runDefeatedColossus;
        public bool runDefeatedRanger;
        public int sweetPotatoMaxNodeLevel;
        public int taroMaxNodeLevel;
        public int cornMaxNodeLevel;
        public int highestFarmlandPlotsUnlocked = 6;
        public int highestEquippedArmorPieceCount;
    }

    [Serializable]
    public sealed class AchievementSavePayload
    {
        public int schemaVersion = 1;
        public List<AchievementSaveEntry> entries = new List<AchievementSaveEntry>();
        public AchievementCountersSaveData counters = new AchievementCountersSaveData();
        public List<string> unlockedCosmetics = new List<string>();
        public List<string> unreadAchievementIds = new List<string>();
    }

    /// <summary>
    /// Read-only query and notification event contract for player achievements.
    /// </summary>
    public interface IAchievementQuery
    {
        int TotalCount { get; }
        int UnlockedCount { get; }
        int UnclaimedRewardCount { get; }
        int UnreadCount { get; }
        bool IsUnlocked(string achievementId);
        bool IsRewardClaimed(string achievementId);
        int GetProgress(string achievementId);
        bool IsCosmeticUnlocked(string cosmeticId);
        event Action<string> OnAchievementUnlocked;
        event Action OnAchievementsChanged;
        event Action OnNotificationCountChanged;
    }

    /// <summary>
    /// Command contract for claiming achievement rewards, marking notifications read, and opening UI.
    /// </summary>
    public interface IAchievementRewardActions
    {
        bool TryClaimReward(string achievementId);
        int TryClaimAllRewards();
        void MarkAllRead();
        void ShowAchievements();
    }

    /// <summary>
    /// Persistence contract for exporting, importing, and resetting achievement progress.
    /// </summary>
    public interface IAchievementPersistence
    {
        AchievementSavePayload ExportSavePayload();
        void ImportSavePayload(AchievementSavePayload payload);
        void ResetAchievements();
    }

    /// <summary>
    /// Composite service contract for querying, persisting, and resetting player achievements.
    /// Inherits role-focused ISP sub-interfaces while preserving full backward compatibility.
    /// </summary>
    public interface IAchievementService :
        IAchievementQuery,
        IAchievementRewardActions,
        IAchievementPersistence
    {
    }

    /// <summary>
    /// Decoupled static telemetry bus publishing gameplay events to Achievements without circular ASMDEF dependencies.
    /// </summary>
    public static class AchievementTelemetryHooks
    {
        public static event Action<string, int, float, float> OnCropHarvested;
        public static event Action OnFarmingActivity;
        public static event Action<int, int> OnCropSold;
        public static event Action<int> OnGoldEarned;
        public static event Action<int> OnGoldBalanceChanged;
        public static event Action<int> OnUpgradeGoldSpent;
        public static event Action<bool, int> OnDishCooked;
        public static event Action<AchievementFoodType, int, int, bool> OnFoodConsumed;
        public static event Action<int, int> OnFoodRestoredHealth;
        public static event Action<string, bool, bool> OnEnemyDefeated;
        public static event Action OnPlayerDodgedAttack;
        public static event Action<int, int, int, bool> OnPlayerDamaged;
        public static event Action<int, int> OnPlayerHealthSnapshot;
        public static event Action<bool> OnPlayerDied;
        public static event Action<string> OnBossSpawned;
        public static event Action<string> OnBossStaggered;
        public static event Action<int, int, float> OnWaveCompleted;
        public static event Action<int, float, int, int> OnNightStarted;
        public static event Action<int, int> OnNightSurvived;
        public static event Action<int> OnDayChanged;
        public static event Action OnDaySkippedToNight;
        public static event Action<int, int, bool, bool, bool, int, int> OnEquipmentUpgraded;
        public static event Action<int, int, int, int, int, bool, bool, bool, int> OnEquipmentSnapshotChanged;
        public static event Action<int> OnFarmlandPlotsExpanded;
        public static event Action<string> OnCosmeticUnlocked;

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            OnCropHarvested = null;
            OnFarmingActivity = null;
            OnCropSold = null;
            OnGoldEarned = null;
            OnGoldBalanceChanged = null;
            OnUpgradeGoldSpent = null;
            OnDishCooked = null;
            OnFoodConsumed = null;
            OnFoodRestoredHealth = null;
            OnEnemyDefeated = null;
            OnPlayerDodgedAttack = null;
            OnPlayerDamaged = null;
            OnPlayerHealthSnapshot = null;
            OnPlayerDied = null;
            OnBossSpawned = null;
            OnBossStaggered = null;
            OnWaveCompleted = null;
            OnNightStarted = null;
            OnNightSurvived = null;
            OnDayChanged = null;
            OnDaySkippedToNight = null;
            OnEquipmentUpgraded = null;
            OnEquipmentSnapshotChanged = null;
            OnFarmlandPlotsExpanded = null;
            OnCosmeticUnlocked = null;
        }

        public static void ReportCropHarvested(string cropFamilyId, int count, float secondsSinceMature, float currentHour)
            => OnCropHarvested?.Invoke(cropFamilyId ?? string.Empty, count, secondsSinceMature, currentHour);

        public static void ReportFarmingActivity()
            => OnFarmingActivity?.Invoke();

        public static void ReportCropSold(int count, int goldEarned)
            => OnCropSold?.Invoke(count, goldEarned);

        public static void ReportGoldEarned(int goldEarned)
            => OnGoldEarned?.Invoke(goldEarned);

        public static void ReportGoldBalanceChanged(int currentGold)
            => OnGoldBalanceChanged?.Invoke(currentGold);

        public static void ReportUpgradeGoldSpent(int goldSpent)
            => OnUpgradeGoldSpent?.Invoke(goldSpent);

        public static void ReportDishCooked(bool isBattleFood, int count = 1)
            => OnDishCooked?.Invoke(isBattleFood, count);

        public static void ReportFoodConsumed(AchievementFoodType foodType, int healAmount, int maxHealth, bool isInCombat)
            => OnFoodConsumed?.Invoke(foodType, healAmount, maxHealth, isInCombat);

        public static void ReportFoodRestoredHealth(int cumulativeFoodHeal, int maxHealth)
            => OnFoodRestoredHealth?.Invoke(cumulativeFoodHeal, maxHealth);

        public static void ReportEnemyDefeated(string enemyTypeId, bool isBoss, bool killedBySpecEffect)
            => OnEnemyDefeated?.Invoke(enemyTypeId ?? string.Empty, isBoss, killedBySpecEffect);

        public static void ReportPlayerDodgedAttack()
            => OnPlayerDodgedAttack?.Invoke();

        public static void ReportPlayerDamaged(int damageAmount, int currentHealth, int maxHealth, bool isCombatHit)
            => OnPlayerDamaged?.Invoke(damageAmount, currentHealth, maxHealth, isCombatHit);

        public static void ReportPlayerHealthSnapshot(int currentHealth, int maxHealth)
            => OnPlayerHealthSnapshot?.Invoke(currentHealth, maxHealth);

        public static void ReportPlayerDied(bool isDuringNight)
            => OnPlayerDied?.Invoke(isDuringNight);

        public static void ReportBossSpawned(string bossTypeId)
            => OnBossSpawned?.Invoke(bossTypeId ?? string.Empty);

        public static void ReportBossStaggered(string bossTypeId)
            => OnBossStaggered?.Invoke(bossTypeId ?? string.Empty);

        public static void ReportWaveCompleted(int waveIndex, int totalWaves, float remainingHpRatio)
            => OnWaveCompleted?.Invoke(waveIndex, totalWaves, remainingHpRatio);

        public static void ReportNightStarted(int dayNumber, float currentHpRatio, int distinctFoodTypesCarried, int totalFoodsCarried)
            => OnNightStarted?.Invoke(dayNumber, currentHpRatio, distinctFoodTypesCarried, totalFoodsCarried);

        public static void ReportNightSurvived(int dayNumber, int totalWavesClearedInNight)
            => OnNightSurvived?.Invoke(dayNumber, totalWavesClearedInNight);

        public static void ReportDayChanged(int newDay)
            => OnDayChanged?.Invoke(newDay);

        public static void ReportDaySkippedToNight()
            => OnDaySkippedToNight?.Invoke();

        public static void ReportEquipmentUpgraded(
            int weaponLevel,
            int armorLevel,
            bool spUnlocked,
            bool taroUnlocked,
            bool cornUnlocked,
            int activeSpecNodeLevel,
            int goldSpent)
            => OnEquipmentUpgraded?.Invoke(weaponLevel, armorLevel, spUnlocked, taroUnlocked, cornUnlocked, activeSpecNodeLevel, goldSpent);

        public static void ReportEquipmentSnapshot(
            int weaponLevel,
            int armorLevel,
            int equippedArmorPieceCount,
            int activeSpecPath,
            int activeSpecNodeLevel,
            bool spUnlocked,
            bool taroUnlocked,
            bool cornUnlocked,
            int goldSpent)
            => OnEquipmentSnapshotChanged?.Invoke(weaponLevel, armorLevel, equippedArmorPieceCount, activeSpecPath, activeSpecNodeLevel, spUnlocked, taroUnlocked, cornUnlocked, goldSpent);

        public static void ReportFarmlandPlotsExpanded(int unlockedPlotCount)
            => OnFarmlandPlotsExpanded?.Invoke(unlockedPlotCount);

        public static void ReportCosmeticUnlocked(string cosmeticId)
            => OnCosmeticUnlocked?.Invoke(cosmeticId ?? string.Empty);
    }
}
