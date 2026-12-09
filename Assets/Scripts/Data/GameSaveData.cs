using System;
using System.Collections.Generic;
using FarmBeware.Core.Runtime;

namespace FeaturesSaveSystem
{
    /// <summary>
    /// Lightweight metadata stored in the manifest and at the top of each save file.
    /// Allows the UI to render the slot list instantly without reading heavy game state payloads.
    /// </summary>
    [Serializable]
    public class SaveMetadata
    {
        public string saveId;              // Unique identifier (UUID or clean key)
        public string displayName;         // Player-entered custom name (e.g. "Chapter 1 - Forest")
        public string fileName;            // Disk file name (e.g. "save_20260930_215500.json")
        public string timestamp;           // Sortable ISO timestamp (yyyy-MM-dd HH:mm:ss)
        public string formattedDate;       // Pretty human-readable date
        public int dayNumber = 1;          // In-game day number
        public string phaseName = "Day";   // "Day" or "Night"
        public int gold = 0;               // Player currency
        public int currentHealth = 100;
        public int maxHealth = 100;
        public string locationName = "House"; // Room / area description
        public long fileSizeBytes = 0;
    }

    /// <summary>
    /// Fast-reading index manifest keeping track of all available save slots.
    /// </summary>
    [Serializable]
    public class SaveManifest
    {
        public int manifestVersion = 1;
        public List<SaveMetadata> slots = new List<SaveMetadata>();
        public string lastPlayedSaveId;
    }

    /// <summary>
    /// Complete game state payload serialized to disk for a single save file.
    /// </summary>
    [Serializable]
    public class GameSaveData
    {
        public int saveVersion = 1;
        public SaveMetadata metadata = new SaveMetadata();

        // Player Transform
        public float playerPosX;
        public float playerPosY;
        public float playerPosZ;
        public float playerRotY;

        // Player Stats
        public int health;
        public float stamina;
        public float hunger;
        public float thirst;

        // Economy & Daily Market
        public int gold;
        public int sweetPotatoPrice;
        public int taroPrice;
        public int cornPrice;
        public int dailyCropsHarvested;
        public int dailyCropsSold;
        public int dailyGoldEarnedTrading;
        public int dailyMonstersSlain;
        public int dailyGoldEarnedCombat;

        // Water Bottle & Plant Waterer (V0.4 upgrade levels backward-safe defaults = 1)
        public float waterBottleAmount = -1f;
        public float plantWatererAmount = -1f;
        public int waterBottleLevel = 1;
        public int plantWatererLevel = 1;
        public int hoeLevel = 1;
        public int kitchenSinkLevel = 1;
        public int kitchenStoveLevel = 1;
        public bool hasWellRestedBuff = false;
        public int activeGastronomyBuff = 0;
        public float activeGastronomyBuffRemaining = -1f;

        // Garden Water Well Station
        public bool wellHasWaterer;
        public bool wellWatererReady;
        public float wellWatererProgress;
        public float wellWatererStartAmount;
        public float wellRefillsUsedToday;

        // Time System
        public int currentDay;
        public int currentPhase; // 0 = Day, 1 = Night
        public float currentHour; // 0.0f - 24.0f continuous clock
        public bool isNightEncounterCleared;

        // Inventory
        public int selectedHotbarIndex = 0;
        public List<SavedInventorySlot> inventorySlots = new List<SavedInventorySlot>();
        public List<SavedContainerInventory> containerInventories = new List<SavedContainerInventory>();

        // Farmland Crops & Capacity
        public int unlockedFarmlandPlots = 6;
        public bool isHarvestMoonNextDay = false;
        public bool isHarvestMoonActiveToday = false;
        public List<SavedFarmlandTile> farmlandTiles = new List<SavedFarmlandTile>();

        // Wardrobe
        public string outfitName;
        public bool isHatEquipped = true;

        // Weapon & Armor Upgrades
        public int weaponLevel = 1;
        public int armorLevel = 1;
        public int activeSpecialization = 0; // 0=None, 1=SweetPotato, 2=Taro, 3=Corn
        public int specializationNodeLevel = 0;
        public int totalBossesDefeated = 0;
        public bool sweetPotatoPathUnlocked;
        public bool taroPathUnlocked;
        public bool cornPathUnlocked;
        public bool hasEverUnlockedSweetPotato;
        public bool hasEverUnlockedTaro;
        public bool hasEverUnlockedCorn;
        public List<SavedEquippedSlot> equippedSlots = new List<SavedEquippedSlot>();

        // Combat & Night Brawl
        public int nightCurrentWave;
        public int nightTotalWaves;
        public bool isNightBrawlActive;
        public List<SavedEnemyData> activeEnemies = new List<SavedEnemyData>();
        public List<int> nightBrawlPendingWaveEnemies = new List<int>();

        // Active Food Buffs (BUG 014)
        public List<SavedActiveBuff> activeBuffs = new List<SavedActiveBuff>();

        // Kitchen Sink Washing & Bottle Refill State (BUG 016, BUG 017, BUG 018, TE-51)
        public string sinkInputItemId;
        public int sinkInputQuantity;
        public string sinkOutputItemId;
        public int sinkOutputQuantity;
        public bool sinkIsWashing;
        public float sinkWashProgress;
        public bool sinkHasBottle;
        public bool sinkIsRefillingBottle;
        public bool sinkBottleReady;
        public float sinkBottleProgress;
        public int sinkBottleRefillsUsedToday;

        // Kitchen Stove Active Burner State (BUG 020, BUG 021)
        public List<SavedStoveBurnerSlot> stoveBurnerSlots = new List<SavedStoveBurnerSlot>();

        // Storyline Progression
        public int storyChapter = 1;
        public List<string> triggeredStoryBeats = new List<string>();
        public List<string> unlockedJournalEntries = new List<string>();
        public bool isStoryComplete = false;
        public int[] narrativeFacts;
        public List<string> lastPlayedBeatKeys = new List<string>();
        public List<int> lastPlayedDays = new List<int>();
        public List<string> pendingModalBeatIds = new List<string>();
        public List<string> readJournalIds = new List<string>();
        public bool hasCompletedDay100Ending = false;

        // Quest Progress Persistence
        public QuestSavePayload questPayload;

        // Achievement Progress Persistence
        public AchievementSavePayload achievementPayload;
    }

    [Serializable]
    public class SavedEquippedSlot
    {
        public int slotType;
        public string itemId;
    }

    [Serializable]
    public class SavedContainerInventory
    {
        public string containerId;
        public List<SavedInventorySlot> slots = new List<SavedInventorySlot>();
    }

    [Serializable]
    public class SavedEnemyData
    {
        public int enemyType;
        public int currentHealth;
        public int maxHealth;
        public float posX;
        public float posY;
        public float posZ;
        public float rotY;
    }

    [Serializable]
    public class SavedInventorySlot
    {
        public int slotIndex;
        public string itemId;
        public int quantity;
    }

    [Serializable]
    public class SavedFarmlandTile
    {
        public string tileName;
        public int tileState;
        public string seedItemId;
        public float growthProgress;
        public float currentTimer;
        public float growthDuration;
        public float remainingPerfectTimingSeconds = -1f;
    }

    [Serializable]
    public class SavedActiveBuff
    {
        public string buffName;
        public int buffType;
        public float value;
        public float duration;
        public float remainingDuration;
        public string description;
    }

    [Serializable]
    public class SavedStoveBurnerSlot
    {
        public int slotIndex;
        public int state;
        public string recipeName;
        public float remainingTime;
        public float totalDuration;
        public string outputItemId;
        public int outputQuantity;
    }
}
