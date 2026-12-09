using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using FeaturesInteraction;
using FarmBeware.Core.Runtime;

namespace FeaturesFarming
{
    public enum TileState
    {
        Untilled,        // Untilled soil (grass/raw dirt)
        Tilled,          // Tilled (loose dry soil), ready for planting
        PlantedDry,      // Seed planted, needs watering
        PlantedWatered,  // Watered, growth timer is running
        ReadyToHarvest   // Mature crop, ready to harvest
    }

    /// <summary>
    /// Interactive farmland tile (IInteractable).
    /// Controls the cycle: Till -> Plant Seed -> Water -> Harvest Dirty Crop.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    [RequireComponent(typeof(WorldLabel))]
    [RequireComponent(typeof(Highlightable))]
    public class FarmlandTile : MonoBehaviour, IInteractable, FarmBeware.Core.Runtime.IDynamicLabelProvider
    {
        public static event System.Action<FarmlandTile, SeedItemData> OnAnyCropPlanted;
        public static event System.Action<FarmlandTile, ItemData, int> OnAnyCropHarvested;

        /// <summary>
        /// Signal dispatched whenever a seed is successfully planted into a farmland tile.
        /// </summary>
        public static event System.Action<SeedItemData> OnCropPlanted;

        /// <summary>
        /// Signal dispatched whenever a crop is successfully watered.
        /// </summary>
        public static event System.Action<FarmlandTile> OnCropWatered;

        /// <summary>
        /// Signal dispatched whenever any farmland tile is tilled into arable soil.
        /// </summary>
        public static event System.Action<FarmlandTile> OnAnySoilTilled;

        /// <summary>
        /// Explicit helper to broadcast soil tilled signal across the game.
        /// </summary>
        public static void InvokeSoilTilled(FarmlandTile tile)
        {
            OnAnySoilTilled?.Invoke(tile);
        }

        [Header("State Petak Tanah")]
        [SerializeField] private TileState currentState = TileState.Untilled;
        public TileState CurrentState => currentState;

        [Header("Plot Progression & Gating")]
        [SerializeField] private int plotIndex = -1;
        [SerializeField] private bool isLocked = false;
        public int PlotIndex => plotIndex;
        public bool IsLocked => isLocked;

        [Header("Data Tanaman")]
        [SerializeField] private SeedItemData plantedSeed;
        public SeedItemData PlantedSeed => plantedSeed;

        [SerializeField] private float growthProgress = 0f;
        public float GrowthProgress => growthProgress;

        [Tooltip("Durasi pertumbuhan tanaman dalam detik (diambil dari SeedItemData bila tersedia).")]
        [SerializeField] private float growthDuration = 30f;
        public float GrowthDuration => growthDuration;

        [SerializeField] private float currentTimer = 0f;
        public float CurrentTimer => currentTimer;

        [Header("Hasil Panen")]
        [Tooltip("Jika dicentang, panen otomatis mengutamakan varian kotor (Dirty) agar harus dicuci di wastafel.")]
        [SerializeField] private bool yieldDirtyVariant = true;

        [Header("Komponen Pendukung")]
        [SerializeField] private CropVisualController visualController;
        [SerializeField] private WorldLabel worldLabel;
        [SerializeField] private Highlightable highlightable;
        [SerializeField] private CropGrowthCountdownUI countdownUI;

        public const float PerfectTimingWindowSeconds = 10f;

        private bool isPlantingAction = false;
        private bool isHarvestingAction = false;
        private float maturedTimestamp = -1f;
        private bool hasMaturedTimestamp = false;

        public float RemainingPerfectTimingSeconds
        {
            get
            {
                if (currentState != TileState.ReadyToHarvest || !hasMaturedTimestamp) return -1f;
                float remaining = PerfectTimingWindowSeconds - Mathf.Max(0f, Time.time - maturedTimestamp);
                return remaining > 0f ? remaining : -1f;
            }
        }

        private void Awake()
        {
            if (visualController == null)
                visualController = GetComponent<CropVisualController>();
            if (worldLabel == null)
                worldLabel = GetComponent<WorldLabel>();
            if (highlightable == null)
                highlightable = GetComponent<Highlightable>();
            if (countdownUI == null)
                countdownUI = GetComponent<CropGrowthCountdownUI>();
            if (countdownUI == null)
                countdownUI = gameObject.AddComponent<CropGrowthCountdownUI>();

            EnsureCollider();
        }

        private void OnEnable()
        {
            if (TimeManager.Instance != null)
            {
                TimeManager.Instance.OnPhaseChanged += HandlePhaseChanged;
            }
        }

        private void OnDisable()
        {
            if (TimeManager.Instance != null)
            {
                TimeManager.Instance.OnPhaseChanged -= HandlePhaseChanged;
            }
        }

        private void HandlePhaseChanged(TimeManager.DayPhase newPhase)
        {
            UpdateLabelText(null);
        }

        private void Start()
        {
            RefreshLockState();
            UpdateVisuals();
            UpdateLabelText(null);
            UpdateCountdownUI();
        }

        public void RefreshLockState()
        {
            if (plotIndex <= 0)
            {
                plotIndex = FarmlandExpansionManager.ParsePlotIndex(gameObject.name);
            }

            if (FarmlandExpansionManager.Instance != null)
            {
                isLocked = !FarmlandExpansionManager.Instance.IsPlotUnlocked(plotIndex);
            }
            else
            {
                isLocked = plotIndex > FarmlandExpansionManager.InitialPlotCount;
            }

            UpdateLabelText(null);
        }

        private int lastVisualStage = -1;
        private bool _ripenedDuringOverdrive = false;
        public bool RipenedDuringOverdrive => _ripenedDuringOverdrive;

        private void Update()
        {
            // Per MVP Version Guideline V0.1:
            // "Crop growth: Only counts during the Day phase (night does not count)."
            // Module C Exception: Bio-Catalyst Night Overdrive allows 50% nocturnal growth + Clean Harvest purification.
            var timeService = ServiceLocator.Resolve<ITimeService>();
            bool isNight = (timeService != null && timeService.IsNight) ||
                           (TimeManager.Instance != null && TimeManager.Instance.currentPhase == TimeManager.DayPhase.Night);

            // 1. Growth logic when the soil is watered
            if (currentState == TileState.PlantedWatered && plantedSeed != null)
            {
                float timeMultiplier = FeaturesTime.DayNightTimeManager.Instance != null
                    ? FeaturesTime.DayNightTimeManager.Instance.FastForwardMultiplier
                    : 1f;

                if (!isNight)
                {
                    float harvestMoonMult = (FarmlandExpansionManager.Instance != null && FarmlandExpansionManager.Instance.IsHarvestMoonActiveToday)
                        ? 1.25f
                        : 1.0f;
                    currentTimer += Time.deltaTime * timeMultiplier * harvestMoonMult;
                }
                else
                {
                    bool isOverdrive = FeaturesCombat.NightBrawlManager.Instance != null &&
                                       FeaturesCombat.NightBrawlManager.Instance.IsOverdriveNightActive;
                    float nightDelta = FeaturesCombat.Core.PureLogic.NightOverdriveEvaluator.EvaluateCropNightGrowthDelta(
                        Time.deltaTime, timeMultiplier, isOverdrive);
                    if (nightDelta > 0f)
                    {
                        currentTimer += nightDelta;
                        _ripenedDuringOverdrive = true;
                    }
                }
                growthProgress = Mathf.Clamp01(currentTimer / Mathf.Max(1f, growthDuration));

                // Update visuals ONLY when transitioning growth stages (saves 99.9% CPU/GC)
                int currentStage = (growthProgress >= 1f) ? 2 : (growthProgress >= 0.5f ? 1 : 0);
                if (currentStage != lastVisualStage)
                {
                    lastVisualStage = currentStage;
                    if (visualController != null)
                        visualController.UpdateVisuals(currentState, plantedSeed, growthProgress);
                }

                // Update the circular countdown UI above the crop
                if (countdownUI != null)
                {
                    float remainingSec = Mathf.Max(0f, growthDuration - currentTimer);
                    countdownUI.UpdateTileState(currentState, growthProgress, remainingSec, plantedSeed.itemName);
                }

                if (currentTimer >= growthDuration)
                {
                    growthProgress = 1f;
                    SetState(TileState.ReadyToHarvest);
                }
            }
        }

        public bool CanInteract(GameObject interactor)
        {
            if (interactor == null) return false;
            if (isLocked) return false;

            int currentDay = FeaturesTime.DayNightTimeManager.Instance != null 
                ? FeaturesTime.DayNightTimeManager.Instance.CurrentDay 
                : (TimeManager.Instance != null ? TimeManager.Instance.currentDay : 1);
            if (currentDay == 0) return false;

            // Farming is only allowed during daytime
            if (TimeManager.Instance != null && TimeManager.Instance.currentPhase == TimeManager.DayPhase.Night)
                return false;

            var timeService = ServiceLocator.Resolve<ITimeService>();
            if (timeService != null && timeService.IsNight)
                return false;

            switch (currentState)
            {
                case TileState.Untilled:
                    return IsHoldingHoe(interactor);

                case TileState.Tilled:
                    return GetHeldSeed(interactor) != null;

                case TileState.PlantedDry:
                    return IsHoldingPlantWaterer(interactor) && (PlantWaterer.Instance != null && PlantWaterer.Instance.CurrentWater >= 10f);

                case TileState.PlantedWatered:
                    return false; // Crop is actively growing; cannot interact

                case TileState.ReadyToHarvest:
                    return true;

                default:
                    return false;
            }
        }

        public void Interact(GameObject interactor)
        {
            if (interactor == null) return;

            if (isLocked)
            {
                ServiceLocator.Resolve<IFloatingTextService>()?.SpawnText(
                    transform.position + Vector3.up * 1.2f,
                    "Locked farmland plot! Purchase Land Expansion at the Workbench (2,500 G).",
                    new Color(1f, 0.5f, 0.4f));
                return;
            }

            int currentDay = FeaturesTime.DayNightTimeManager.Instance != null 
                ? FeaturesTime.DayNightTimeManager.Instance.CurrentDay 
                : (TimeManager.Instance != null ? TimeManager.Instance.currentDay : 1);
            if (currentDay == 0)
            {
                ServiceLocator.Resolve<IFloatingTextService>()?.SpawnText(
                    transform.position + Vector3.up * 1.2f,
                    "Rest first. The harvest begins tomorrow.",
                    new Color(1f, 0.8f, 0.4f));
                return;
            }

            // Gameplay rule: Farming is only allowed during the daytime (Day Phase).
            if (TimeManager.Instance != null && TimeManager.Instance.currentPhase == TimeManager.DayPhase.Night)
            {
                Debug.LogWarning("[FarmlandTile] Farming is only allowed during the day!");
                ServiceLocator.Resolve<IFloatingTextService>()?.SpawnText(
                    transform.position + Vector3.up * 1.2f,
                    "Farming is only allowed during the day!",
                    new Color(1f, 0.4f, 0.4f));
                return;
            }

            InventoryComponent playerInventory = interactor.GetComponent<InventoryComponent>();
            IPlayerContext playerControl = interactor.GetComponent<IPlayerContext>() ?? ServiceLocator.Resolve<IPlayerContext>();

            switch (currentState)
            {
                case TileState.Untilled:
                    if (!IsHoldingHoe(interactor))
                    {
                        Debug.LogWarning("[FarmlandTile] Requires a Hoe in hand to till soil!");
                        ServiceLocator.Resolve<IFloatingTextService>()?.SpawnText(
                            transform.position + Vector3.up * 1.2f,
                            "Requires Hoe to till soil!",
                            new Color(1f, 0.6f, 0.2f));
                        return;
                    }
                    TillSoil();
                    break;

                case TileState.Tilled:
                    TryPlantSeed(playerInventory, playerControl);
                    break;

                case TileState.PlantedDry:
                    TryWaterCrop(interactor);
                    break;

                case TileState.PlantedWatered:
                    float remainingSec = Mathf.Max(0f, growthDuration - currentTimer);
                    Debug.Log($"[FarmlandTile] Crop is growing... ({Mathf.CeilToInt(remainingSec)}s remaining)");
                    break;

                case TileState.ReadyToHarvest:
                    HarvestCrop(playerInventory, playerControl);
                    break;
            }

            UpdateLabelText(interactor);
        }

        private void TillSoil()
        {
            SetState(TileState.Tilled);
            OnAnySoilTilled?.Invoke(this);
            AchievementTelemetryHooks.ReportFarmingActivity();
            Debug.Log("[FarmlandTile] Soil tilled. Ready for seeds.");
        }

        private void TryPlantSeed(InventoryComponent inventory, IPlayerContext playerControl)
        {
            if (inventory == null || isPlantingAction) return;

            int hotbarIdx = inventory.selectedHotbarIndex;
            InventorySlot activeSlot = (hotbarIdx >= 0 && hotbarIdx < inventory.slots.Count) ? inventory.slots[hotbarIdx] : null;

            if (activeSlot == null || activeSlot.IsEmpty || activeSlot.item is not SeedItemData seed)
            {
                Debug.LogWarning("[FarmlandTile] Please select a seed (Sweet Potato / Taro Seed) in your active hotbar slot!");
                return;
            }

            StartCoroutine(RoutinePlantSeedToTile(inventory, seed, hotbarIdx, playerControl));
        }

        private IEnumerator RoutinePlantSeedToTile(InventoryComponent inventory, SeedItemData seed, int hotbarIdx, IPlayerContext playerControl)
        {
            isPlantingAction = true;

            if (playerControl != null)
            {
                playerControl.TriggerPlantAnimation();
            }

            // Sync seed spawn with the player's hand bending toward the soil (snappy ~0.25s)
            yield return new WaitForSeconds(0.25f);

            if (inventory != null && seed != null)
            {
                bool success = inventory.RemoveItem(seed, 1, preferredSlotIndex: hotbarIdx);
                if (success)
                {
                    plantedSeed = seed;
                    float baseDuration = seed.growthDuration > 0f ? seed.growthDuration : 30f;
                    growthDuration = baseDuration;
                    currentTimer = 0f;
                    growthProgress = 0f;
                    _ripenedDuringOverdrive = false;

                    SetState(TileState.PlantedDry);
                    OnAnyCropPlanted?.Invoke(this, seed);
                    OnCropPlanted?.Invoke(seed);
                    AchievementTelemetryHooks.ReportFarmingActivity();
                    Debug.Log($"[FarmlandTile] Successfully planted {seed.itemName}. Requires watering!");
                }
                else
                {
                    Debug.LogWarning($"[FarmlandTile] Aborting plant: insufficient {seed.itemName} in inventory!");
                }
            }

            isPlantingAction = false;
        }

        private void TryWaterCrop(GameObject interactor)
        {
            const float waterRequired = 10f;

            if (!IsHoldingPlantWaterer(interactor))
            {
                ServiceLocator.Resolve<IFloatingTextService>()?.SpawnText(
                    transform.position + Vector3.up * 1.2f,
                    "Requires Plant Waterer in hotbar!",
                    new Color(1f, 0.6f, 0.2f));
                Debug.LogWarning("[FarmlandTile] Requires Plant Waterer in hotbar to water crop!");
                return;
            }

            var waterer = PlantWaterer.Instance;
            if (waterer != null && waterer.ConsumeWater(waterRequired))
            {
                if (interactor != null && interactor.TryGetComponent<IPlayerContext>(out var playerContext))
                {
                    playerContext.TriggerWaterAnimation();
                }
                WaterCrop(interactor);
                ServiceLocator.Resolve<IFloatingTextService>()?.SpawnText(
                    transform.position + Vector3.up * 1.2f,
                    $"Watered (-{waterRequired:F0}L Water | {Mathf.FloorToInt(waterer.CurrentWater)}/100L)",
                    new Color(0.35f, 0.75f, 1f));
                return;
            }

            // Warning if Plant Waterer is empty or has less than 10L
            ServiceLocator.Resolve<IFloatingTextService>()?.SpawnText(
                transform.position + Vector3.up * 1.2f,
                $"Need {waterRequired:F0}L Water! Refill at Garden Well.",
                new Color(1f, 0.5f, 0.2f));
            Debug.LogWarning("[FarmlandTile] Cannot water crop: Plant Waterer is empty or has less than 10L! Refill at Garden Well.");
        }

        private void WaterCrop(GameObject interactor = null)
        {
            if (currentTimer <= 0f && plantedSeed != null)
            {
                float baseDuration = plantedSeed.growthDuration > 0f ? plantedSeed.growthDuration : 30f;
                var inv = interactor != null ? interactor.GetComponent<InventoryComponent>() : null;
                var gearBonuses = ResolvePlayerFarmingGearBonuses(inv);
                growthDuration = Core.FarmingGearBonusEvaluator.CalculateEffectiveGrowthDuration(baseDuration, gearBonuses.GrowthRateBonus);
            }

            SetState(TileState.PlantedWatered);
            OnCropWatered?.Invoke(this);
            AchievementTelemetryHooks.ReportFarmingActivity();
            Debug.Log("[FarmlandTile] Crop watered! Growth countdown started.");
        }

        private void HarvestCrop(InventoryComponent inventory, IPlayerContext playerControl)
        {
            if (plantedSeed == null || inventory == null || isHarvestingAction) return;
            StartCoroutine(RoutineHarvestCrop(inventory, playerControl));
        }

        private IEnumerator RoutineHarvestCrop(InventoryComponent inventory, IPlayerContext playerControl)
        {
            isHarvestingAction = true;

            if (playerControl != null)
            {
                playerControl.TriggerHarvestAnimation();
            }

            // Wait ~0.6s while the player's hand reaches the crop on the ground
            yield return new WaitForSeconds(0.6f);

            if (plantedSeed != null)
            {
                ItemData dropItem = plantedSeed.cropYield;

                if (yieldDirtyVariant && !_ripenedDuringOverdrive)
                {
                    ItemData dirtyVariant = ResolveDirtyVariant(dropItem);
                    if (dirtyVariant != null)
                    {
                        dropItem = dirtyVariant;
                    }
                }
                _ripenedDuringOverdrive = false;

                if (dropItem != null)
                {
                    int yieldCount = Random.Range(plantedSeed.minYield, plantedSeed.maxYield + 1);
                    var gearBonuses = ResolvePlayerFarmingGearBonuses(inventory);
                    yieldCount = Core.FarmingGearBonusEvaluator.CalculateBonusHarvestYield(yieldCount, gearBonuses.CropDropBonus, Random.value);
                    if (yieldCount < 1) yieldCount = 1;

                    int fruitRemainder = inventory.AddItemReturningRemainder(dropItem, yieldCount);
                    bool fruitAdded = fruitRemainder == 0;
                    int fruitBagCount = yieldCount - fruitRemainder;
                    if (fruitRemainder > 0)
                    {
                        // Drop only the unadded crop remainder onto the ground (never duplicate partial stacks)
                        FeaturesCombat.WorldItemPickup.Spawn(
                            transform.position + Vector3.up * 0.4f,
                            dropItem,
                            fruitRemainder,
                            Vector3.up + Random.insideUnitSphere * 0.3f);
                    }

                    // Drop bonus seeds per the MVP economy specification table
                    int seedBonusCount = CalculateSeedDrop(plantedSeed);
                    bool seedAdded = false;
                    int seedRemainder = 0;
                    if (seedBonusCount > 0)
                    {
                        seedRemainder = inventory.AddItemReturningRemainder(plantedSeed, seedBonusCount);
                        seedAdded = seedRemainder == 0;
                        if (seedRemainder > 0)
                        {
                            // Drop only the unadded seed remainder onto the ground so they are neither lost nor duplicated
                            FeaturesCombat.WorldItemPickup.Spawn(
                                transform.position + Vector3.up * 0.4f,
                                plantedSeed,
                                seedRemainder,
                                Vector3.up + Random.insideUnitSphere * 0.3f);
                        }
                    }

                    // Record harvest yield to DailyEconomyManager via service
                    ServiceLocator.Resolve<IDailyEconomyService>()?.RecordCropHarvested(dropItem, yieldCount);

                    float secondsSinceMature = hasMaturedTimestamp ? Mathf.Max(0f, Time.time - maturedTimestamp) : float.MaxValue;
                    var timeSvc = ServiceLocator.Resolve<ITimeService>();
                    float currentHour = FeaturesTime.DayNightTimeManager.Instance != null
                        ? FeaturesTime.DayNightTimeManager.Instance.CurrentHour
                        : (timeSvc != null ? timeSvc.CurrentHour : 12f);
                    AchievementTelemetryHooks.ReportFarmingActivity();
                    AchievementTelemetryHooks.ReportCropHarvested(
                        ResolveCropFamilyKey(plantedSeed, dropItem),
                        yieldCount,
                        secondsSinceMature,
                        currentHour);

                    string harvestMsg;
                    if (fruitAdded && seedAdded && seedBonusCount > 0)
                    {
                        harvestMsg = $"+{yieldCount} {dropItem.itemName}, +{seedBonusCount} {plantedSeed.itemName}";
                    }
                    else if (fruitBagCount > 0 && seedRemainder > 0)
                    {
                        harvestMsg = fruitRemainder > 0
                            ? $"+{fruitBagCount} {dropItem.itemName} (+{fruitRemainder} & {seedRemainder} seeds on ground!)"
                            : $"+{fruitBagCount} {dropItem.itemName} (+{seedRemainder} seeds on ground!)";
                    }
                    else if (fruitAdded)
                    {
                        harvestMsg = $"+{yieldCount} {dropItem.itemName}";
                    }
                    else if (fruitBagCount > 0)
                    {
                        harvestMsg = $"+{fruitBagCount} {dropItem.itemName} (+{fruitRemainder} on ground!)";
                    }
                    else
                    {
                        harvestMsg = "Inventory full! Harvest dropped on ground.";
                    }

                    Debug.Log($"[FarmlandTile] Harvest completed: {yieldCount}x {dropItem.itemName} (in inventory: {fruitAdded}), {seedBonusCount}x seeds (in inventory: {seedAdded})");
                    OnAnyCropHarvested?.Invoke(this, dropItem, yieldCount);
                    if (playerControl != null)
                    {
                        ServiceLocator.Resolve<IFloatingTextService>()?.SpawnText(
                            transform.position + Vector3.up * 1.2f,
                            harvestMsg,
                            new Color(0.25f, 0.90f, 0.35f));
                    }
                }
            }

            // Reset tile back to Tilled state
            plantedSeed = null;
            currentTimer = 0f;
            growthProgress = 0f;
            SetState(TileState.Tilled);

            isHarvestingAction = false;
        }

        private static Core.FarmingGearBonuses ResolvePlayerFarmingGearBonuses(InventoryComponent inventory)
        {
            int hoeTier = 0;
            int waterCanTier = PlantWaterer.Instance != null ? PlantWaterer.Instance.WatererLevel : 0;

            if (inventory != null && inventory.slots != null)
            {
                for (int i = 0; i < inventory.slots.Count; i++)
                {
                    var slot = inventory.slots[i];
                    if (slot == null || slot.IsEmpty || slot.item == null) continue;
                    if (slot.item is ToolItemData tool)
                    {
                        if (tool.isHoe)
                        {
                            int upgradedHoe = FarmlandExpansionManager.Instance != null
                                ? FarmlandExpansionManager.Instance.HoeLevel
                                : 1;
                            hoeTier = System.Math.Max(hoeTier, upgradedHoe);
                        }
                        if (string.Equals(tool.itemId, "tool_plant_waterer", System.StringComparison.OrdinalIgnoreCase))
                            waterCanTier = System.Math.Max(waterCanTier, 1);
                    }
                }
            }

            var outfitService = ServiceLocator.Resolve<IOutfitStateService>();
            bool hasHatEquipped = outfitService != null && outfitService.IsHatEquipped;
            bool hasCombatChestArmor = ServiceLocator.TryResolve<IChestArmorStateProvider>(out var chestProvider)
                && chestProvider != null
                && chestProvider.HasCombatChestArmorEquipped;
            bool hasFarmerSuitEquipped = outfitService != null
                ? outfitService.IsFarmerSuitEquipped
                : !hasCombatChestArmor;

            return Core.FarmingGearBonusEvaluator.Evaluate(
                hasStrawHat: hasHatEquipped,
                hasFarmerSuit: hasFarmerSuitEquipped,
                hoeUpgradeTier: hoeTier,
                waterCanUpgradeTier: waterCanTier);
        }

        private int CalculateSeedDrop(SeedItemData seed)
        {
            if (seed == null) return 0;
            string seedName = (seed.itemName ?? "").ToLower();
            string id = (seed.itemId ?? "").ToLower();
            float roll = Random.value;

            // Sweet Potato: 1-4 Seeds (60% / 20% / 10% / 10%)
            if (seedName.Contains("sweet potato") || id.Contains("sweetpotato") || id.Contains("sweet_potato"))
            {
                if (roll < 0.60f) return 1;
                if (roll < 0.80f) return 2;
                if (roll < 0.90f) return 3;
                return 4;
            }

            // Taro: 1-3 Seeds (70% / 20% / 10%)
            if (seedName.Contains("taro") || id.Contains("taro"))
            {
                if (roll < 0.70f) return 1;
                if (roll < 0.90f) return 2;
                return 3;
            }

            // Corn: 1-3 Seeds (70% / 20% / 10%)
            if (seedName.Contains("corn") || id.Contains("corn") || seedName.Contains("jagung"))
            {
                if (roll < 0.70f) return 1;
                if (roll < 0.90f) return 2;
                return 3;
            }

            // Fallback: 1 seed
            return roll < 0.75f ? 1 : 2;
        }

        private ItemData ResolveDirtyVariant(ItemData cleanOrDirtyItem)
        {
            if (cleanOrDirtyItem == null) return null;

            // If the item is already dirty, use it directly
            if (cleanOrDirtyItem.isDirty) return cleanOrDirtyItem;

            // If clean, try finding the _dirty variant from the database
            var db = Resources.Load<ItemDatabase>("Database/ItemDatabase");
            if (db != null)
            {
                var found = db.GetItem(cleanOrDirtyItem.itemId + "_dirty");
                if (found != null) return found;
            }

            return cleanOrDirtyItem;
        }

        public void SetState(TileState newState)
        {
            if (newState == TileState.ReadyToHarvest && currentState != TileState.ReadyToHarvest)
            {
                maturedTimestamp = Time.time;
                hasMaturedTimestamp = true;
            }
            else if (newState != TileState.ReadyToHarvest)
            {
                maturedTimestamp = -1f;
                hasMaturedTimestamp = false;
            }

            currentState = newState;
            lastVisualStage = -1;
            UpdateVisuals();
            UpdateLabelText(null);
            UpdateCountdownUI();
        }

        private static string ResolveCropFamilyKey(SeedItemData seed, ItemData harvested)
        {
            string id = (seed != null ? seed.itemId : null) ?? (harvested != null ? harvested.itemId : null) ?? string.Empty;
            string name = (seed != null ? seed.itemName : null) ?? (harvested != null ? harvested.itemName : null) ?? string.Empty;
            string combined = (id + " " + name).ToLowerInvariant();
            if (combined.Contains("sweet") || combined.Contains("ubi")) return "sweet_potato";
            if (combined.Contains("taro") || combined.Contains("talas")) return "taro";
            if (combined.Contains("corn") || combined.Contains("jagung")) return "corn";
            return id;
        }

        private void UpdateCountdownUI()
        {
            if (countdownUI != null)
            {
                float remainingSec = Mathf.Max(0f, growthDuration - currentTimer);
                countdownUI.UpdateTileState(currentState, growthProgress, remainingSec, plantedSeed != null ? plantedSeed.itemName : "");
            }
        }

        public void ForceInstantHarvestReady()
        {
            if (plantedSeed == null) return;
            currentTimer = growthDuration;
            growthProgress = 1f;
            SetState(TileState.ReadyToHarvest);
            Debug.Log("[FarmlandTile] [DEBUG] Crop forced to ready for harvest.");
        }

        /// <summary>
        /// Called on new day transition (AdvanceToNextDay) by TimeManager / FarmingManager.
        /// When the player sleeps (including early sleep), watered crops receive daily growth progress.
        /// </summary>
        public void AdvanceDay()
        {
            if (currentState == TileState.PlantedWatered)
            {
                float daysRequired = 1f;
                if (plantedSeed != null)
                {
                    string id = (plantedSeed.itemId ?? plantedSeed.name).ToLower();
                    if (id.Contains("corn")) daysRequired = 3f;
                    else if (id.Contains("taro")) daysRequired = 2f;
                    else daysRequired = 1f;
                }

                float growthCredit = (plantedSeed != null && plantedSeed.growthDuration > 0f)
                    ? (plantedSeed.growthDuration / daysRequired)
                    : growthDuration;

                currentTimer += growthCredit;
                growthProgress = Mathf.Clamp01(currentTimer / Mathf.Max(1f, growthDuration));

                if (currentTimer >= growthDuration)
                {
                    growthProgress = 1f;
                    currentTimer = growthDuration;
                    SetState(TileState.ReadyToHarvest);
                }
                else
                {
                    // Soil dries overnight, requiring watering on the new day to continue growth
                    SetState(TileState.PlantedDry);
                }

                int currentStage = (growthProgress >= 1f) ? 2 : (growthProgress >= 0.5f ? 1 : 0);
                lastVisualStage = currentStage;
                if (visualController != null)
                {
                    visualController.UpdateVisuals(currentState, plantedSeed, growthProgress);
                }

                if (countdownUI != null)
                {
                    float remainingSec = Mathf.Max(0f, growthDuration - currentTimer);
                    countdownUI.UpdateTileState(currentState, growthProgress, remainingSec, plantedSeed != null ? plantedSeed.itemName : "");
                }
            }
            else if (currentState == TileState.PlantedDry)
            {
                // Not watered, did not grow overnight
                Debug.Log("[FarmlandTile] Dry crops did not grow overnight because they were not watered.");
            }
        }

        /// <summary>
        /// Handles withering or destruction of crops on this farmland tile.
        /// Increments DeadCropsCount in NarrativeFactBoard and fires narrative telemetry.
        /// </summary>
        public void WitherCrop()
        {
            if (currentState == TileState.PlantedDry || currentState == TileState.PlantedWatered || currentState == TileState.ReadyToHarvest)
            {
                plantedSeed = null;
                growthProgress = 0f;
                currentTimer = 0f;
                SetState(TileState.Untilled);

                var facts = ServiceLocator.Resolve<INarrativeFactBoard>();
                facts?.AddFact(NarrativeFactKey.DeadCropsCount, 1);
                NarrativeTelemetryHooks.ReportCropWithered();

                Debug.Log("[FarmlandTile] Crop withered and died. DeadCropsCount updated.");
            }
        }

        /// <summary>Alias method for crop withering / death.</summary>
        public void OnCropWithered() => WitherCrop();

        /// <summary>
        /// Resets the farmland tile back to clean initial Untilled state (used on New Game / full state rollback).
        /// </summary>
        public void ResetTileState()
        {
            StopAllCoroutines();
            isPlantingAction = false;
            isHarvestingAction = false;
            plantedSeed = null;
            growthProgress = 0f;
            currentTimer = 0f;
            growthDuration = 30f;
            _ripenedDuringOverdrive = false;
            maturedTimestamp = -1f;
            hasMaturedTimestamp = false;
            lastVisualStage = -1;
            SetState(TileState.Untilled);
        }

        /// <summary>
        /// Restores complete crop state (used by Save/Load system).
        /// </summary>
        public void RestoreCropState(TileState state, SeedItemData seed, float progress, float timer, float duration = -1f)
        {
            StopAllCoroutines();
            isPlantingAction = false;
            isHarvestingAction = false;
            currentState = state;
            plantedSeed = seed;

            if (duration > 0f)
            {
                growthDuration = duration;
            }
            else
            {
                growthDuration = (seed != null && seed.growthDuration > 0f) ? seed.growthDuration : 30f;
            }

            growthProgress = Mathf.Clamp01(progress);
            currentTimer = Mathf.Clamp(timer, 0f, growthDuration);
            maturedTimestamp = -1f;
            hasMaturedTimestamp = false;
            lastVisualStage = -1;
            UpdateVisuals();
            UpdateLabelText(null);
            UpdateCountdownUI();
        }

        public void RestorePerfectTimingRemaining(float remainingSeconds)
        {
            if (currentState == TileState.ReadyToHarvest && remainingSeconds > 0f && remainingSeconds <= PerfectTimingWindowSeconds)
            {
                maturedTimestamp = Time.time - (PerfectTimingWindowSeconds - remainingSeconds);
                hasMaturedTimestamp = true;
            }
            else
            {
                maturedTimestamp = -1f;
                hasMaturedTimestamp = false;
            }
        }

        void FarmBeware.Core.Runtime.IDynamicLabelProvider.UpdateDynamicLabel(GameObject interactor) => UpdateLabelText(interactor);

        public void UpdateLabelText(GameObject interactor)
        {
            if (worldLabel == null) worldLabel = GetComponent<WorldLabel>();
            if (worldLabel == null) return;

            if (isLocked)
            {
                worldLabel.displayName = "[Locked Plot] Expand at Workbench (2,500 G)";
                return;
            }

            int currentDay = FeaturesTime.DayNightTimeManager.Instance != null 
                ? FeaturesTime.DayNightTimeManager.Instance.CurrentDay 
                : (TimeManager.Instance != null ? TimeManager.Instance.currentDay : 1);
            if (currentDay == 0)
            {
                worldLabel.displayName = "Farmland (Rest First)";
                return;
            }

            // At night, display that farming activities are only permitted during daytime
            if (TimeManager.Instance != null && TimeManager.Instance.currentPhase == TimeManager.DayPhase.Night)
            {
                worldLabel.displayName = "Can only farm during the day";
                return;
            }

            switch (currentState)
            {
                case TileState.Untilled:
                    if (IsHoldingHoe(interactor))
                        worldLabel.displayName = "Till Soil";
                    else
                        worldLabel.displayName = "Wild Soil (Requires Hoe)";
                    break;

                case TileState.Tilled:
                    SeedItemData heldSeed = GetHeldSeed(interactor);
                    if (heldSeed != null)
                        worldLabel.displayName = $"Plant {heldSeed.itemName}";
                    else
                        worldLabel.displayName = "Tilled Soil (Select Seed in Hotbar)";
                    break;

                case TileState.PlantedDry:
                    bool holdingWaterer = IsHoldingPlantWaterer(interactor);
                    float currentLitre = PlantWaterer.Instance != null ? PlantWaterer.Instance.CurrentWater : 0f;
                    if (holdingWaterer)
                        worldLabel.displayName = $"Water {plantedSeed?.itemName ?? "Crop"} (10L | {Mathf.FloorToInt(currentLitre)}/100L)";
                    else
                        worldLabel.displayName = $"Dry {plantedSeed?.itemName ?? "Crop"} (Hold Plant Waterer)";
                    break;

                case TileState.PlantedWatered:
                    float remaining = Mathf.Max(0f, growthDuration - currentTimer);
                    if (remaining >= 60f)
                    {
                        int m = Mathf.FloorToInt(remaining / 60f);
                        int s = Mathf.CeilToInt(remaining % 60f);
                        worldLabel.displayName = $"{plantedSeed?.itemName ?? "Crop"} ({m}m {s:D2}s)";
                    }
                    else
                    {
                        worldLabel.displayName = $"{plantedSeed?.itemName ?? "Crop"} ({Mathf.CeilToInt(remaining)}s)";
                    }
                    break;

                case TileState.ReadyToHarvest:
                    worldLabel.displayName = $"Harvest {plantedSeed?.itemName ?? "Crop"}!";
                    break;
            }
        }

        private bool IsHoldingHoe(GameObject interactor)
        {
            if (interactor == null)
            {
                // Fallback: find active player in scene
                var player = ServiceLocator.Resolve<IPlayerContext>();
                if (player != null) interactor = player.Transform.gameObject;
            }

            if (interactor == null) return false;
            var inv = interactor.GetComponent<InventoryComponent>();
            if (inv == null) return false;

            int idx = inv.selectedHotbarIndex;
            if (idx >= 0 && idx < inv.slots.Count)
            {
                var slot = inv.slots[idx];
                if (slot != null && !slot.IsEmpty && slot.item != null)
                {
                    if (slot.item is ToolItemData tool && tool.isHoe)
                        return true;
                    if (slot.item.itemId == "tool_hoe" || slot.item.name.ToLower().Contains("hoe") || slot.item.name.ToLower().Contains("cangkul"))
                        return true;
                }
            }
            return false;
        }

        private bool IsHoldingPlantWaterer(GameObject interactor)
        {
            if (interactor == null)
            {
                var player = ServiceLocator.Resolve<IPlayerContext>();
                if (player != null) interactor = player.Transform.gameObject;
            }

            if (interactor == null) return false;
            var inv = interactor.GetComponent<InventoryComponent>();
            if (inv == null) return false;

            int idx = inv.selectedHotbarIndex;
            if (idx >= 0 && idx < inv.slots.Count)
            {
                var slot = inv.slots[idx];
                if (slot != null && !slot.IsEmpty && slot.item != null)
                {
                    string id = (slot.item.itemId ?? "").ToLower();
                    string name = (slot.item.itemName ?? slot.item.name ?? "").ToLower();
                    if (id == "tool_plant_waterer" || name.Contains("plant waterer") || name.Contains("waterer") || name.Contains("watering can"))
                        return true;
                }
            }
            return false;
        }

        private SeedItemData GetHeldSeed(GameObject interactor)
        {
            if (interactor == null)
            {
                // Fallback: find active player in scene
                var player = ServiceLocator.Resolve<IPlayerContext>();
                if (player != null) interactor = player.Transform.gameObject;
            }

            if (interactor == null) return null;
            var inv = interactor.GetComponent<InventoryComponent>();
            if (inv == null) return null;

            int idx = inv.selectedHotbarIndex;
            if (idx >= 0 && idx < inv.slots.Count)
            {
                var slot = inv.slots[idx];
                if (slot != null && !slot.IsEmpty && slot.item is SeedItemData seed)
                    return seed;
            }
            return null;
        }

        private void UpdateVisuals()
        {
            if (visualController != null)
            {
                visualController.UpdateVisuals(currentState, plantedSeed, growthProgress);
            }
        }

        private void EnsureCollider()
        {
            var col = GetComponent<BoxCollider>();
            if (col != null)
            {
                col.isTrigger = false;
                // Tile collider size: 1.2 x 0.18 x 1.2 to fit the soil bed without blocking movement
                if (col.size == Vector3.one || col.size.y > 0.25f)
                {
                    col.size = new Vector3(1.2f, 0.18f, 1.2f);
                    col.center = new Vector3(0f, 0.09f, 0f);
                }
            }
        }
    }
}
