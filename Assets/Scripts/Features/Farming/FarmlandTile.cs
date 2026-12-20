using System;
using System.Collections;
using UnityEngine;
using FeaturesFarming.Core;
using FeaturesInteraction;
using FeaturesTime;
using FarmBeware.Core.Runtime;
using FarmBeware.Data.Runtime;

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
    /// Interactive farmland tile (IInteractable) acting as a thin Unity lifecycle,
    /// visual, coroutine, and DIP service adapter around <see cref="FarmlandTileStateModel"/>.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    [RequireComponent(typeof(WorldLabel))]
    [RequireComponent(typeof(Highlightable))]
    public class FarmlandTile : MonoBehaviour, IInteractable, IDynamicLabelProvider
    {
        public static event Action<FarmlandTile, SeedItemData> OnAnyCropPlanted;
        public static event Action<FarmlandTile, ItemData, int> OnAnyCropHarvested;

        /// <summary>
        /// Signal dispatched whenever a seed is successfully planted into a farmland tile.
        /// </summary>
        public static event Action<SeedItemData> OnCropPlanted;

        /// <summary>
        /// Signal dispatched whenever a crop is successfully watered.
        /// </summary>
        public static event Action<FarmlandTile> OnCropWatered;

        /// <summary>
        /// Signal dispatched whenever any farmland tile is tilled into arable soil.
        /// </summary>
        public static event Action<FarmlandTile> OnAnySoilTilled;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            OnAnyCropPlanted = null;
            OnAnyCropHarvested = null;
            OnCropPlanted = null;
            OnCropWatered = null;
            OnAnySoilTilled = null;
        }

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

        public const float PerfectTimingWindowSeconds = CropGrowthMath.PerfectTimingWindowSeconds;

        private readonly FarmlandTileStateModel _stateModel = new FarmlandTileStateModel();

        private bool isPlantingAction = false;
        private bool isHarvestingAction = false;
        private float maturedTimestamp = -1f;
        private bool hasMaturedTimestamp = false;
        private int lastVisualStage = -1;
        private bool _ripenedDuringOverdrive = false;

        // Cached lazy service bindings (cleared on disable/destroy to avoid stale scene references)
        private CachedServiceRef<IDayNightClockReader> _clockReader;
        private ITimeService _subscribedTimeService;
        private CachedServiceRef<ITimeService> _timeService;
        private CachedServiceRef<IFarmingService> _farmingService;
        private CachedServiceRef<IFloatingTextService> _floatingTextService;
        private CachedServiceRef<IDailyEconomyService> _dailyEconomyService;
        private CachedServiceRef<INarrativeFactBoard> _factBoard;
        private CachedServiceRef<IOutfitStateService> _outfitStateService;
        private CachedServiceRef<IChestArmorStateProvider> _chestArmorProvider;
        private CachedServiceRef<IItemCatalog> _itemCatalog;
        private CachedServiceRef<IPlayerContext> _playerContext;
        private CachedServiceRef<TimeManager> _legacyTimeRef;
        private CachedServiceRef<FarmlandExpansionManager> _expansionRef;
        private ItemDatabase _fallbackItemDatabase;

        private static readonly Action<FarmlandTile, GameObject, InventoryComponent, IPlayerContext>[] ActionHandlers =
        {
            null, // None
            (tile, _, __, ___) => tile.TillSoil(),
            (tile, _, inv, ctx) => tile.TryPlantSeed(inv, ctx),
            (tile, interactor, _, __) => tile.TryWaterCrop(interactor),
            (tile, _, __, ___) =>
            {
                float rem = CropGrowthMath.CalculateRemainingSeconds(tile.currentTimer, tile.growthDuration);
                Debug.Log($"[FarmlandTile] Crop is growing... ({Mathf.CeilToInt(rem)}s remaining)");
            },
            (tile, _, inv, ctx) => tile.HarvestCrop(inv, ctx)
        };

        private static readonly (string Message, Color TextColor, string WarningLog)[] DenyFeedbackTable =
        {
            (null, Color.white, null), // None
            ("Locked farmland plot! Purchase Land Expansion at the Workbench (2,500 G).", new Color(1f, 0.5f, 0.4f), null),
            ("Rest first. The harvest begins tomorrow.", new Color(1f, 0.8f, 0.4f), null),
            ("Farming is only allowed during the day!", new Color(1f, 0.4f, 0.4f), "[FarmlandTile] Farming is only allowed during the day!"),
            ("Requires Hoe to till soil!", new Color(1f, 0.6f, 0.2f), "[FarmlandTile] Requires a Hoe in hand to till soil!")
        };

        public bool RipenedDuringOverdrive => _ripenedDuringOverdrive;

        public float RemainingPerfectTimingSeconds =>
            CropGrowthMath.CalculateRemainingPerfectTiming(currentState, hasMaturedTimestamp, maturedTimestamp, Time.time);

        private void Awake()
        {
            if (visualController == null) TryGetComponent(out visualController);
            if (worldLabel == null) TryGetComponent(out worldLabel);
            if (highlightable == null) TryGetComponent(out highlightable);
            if (countdownUI == null && !TryGetComponent(out countdownUI))
            {
                countdownUI = gameObject.AddComponent<CropGrowthCountdownUI>();
            }

            SyncModelFromFields();
            EnsureCollider();
        }

        private void OnEnable()
        {
            TimeManager.OnAnyPhaseChanged -= HandleLegacyPhaseChanged;
            TimeManager.OnAnyPhaseChanged += HandleLegacyPhaseChanged;
            EnsureClockEventsSubscribed();
        }

        private void OnDisable() => CleanupSubscriptionsAndCaches();
        private void OnDestroy() => CleanupSubscriptionsAndCaches();

        private void CleanupSubscriptionsAndCaches()
        {
            TimeManager.OnAnyPhaseChanged -= HandleLegacyPhaseChanged;
            UnsubscribeClockEvents();
            ClearCachedServices();
        }

        private void Start()
        {
            EnsureClockEventsSubscribed();
            RefreshLockState();
            UpdateVisuals();
            UpdateLabelText(null);
            UpdateCountdownUI();
        }

        private void HandleLegacyPhaseChanged(TimeManager.DayPhase _) => UpdateLabelText(null);
        private void HandleCorePhaseChanged(int _, DayPhase __) => UpdateLabelText(null);

        public void RefreshLockState()
        {
            if (plotIndex <= 0)
            {
                plotIndex = FarmlandExpansionManager.ParsePlotIndex(gameObject.name);
            }

            var farmingSvc = _farmingService.Resolve();
            if (farmingSvc != null)
            {
                isLocked = plotIndex > farmingSvc.UnlockedPlotCount;
            }
            else
            {
                var expansion = ResolveExpansion();
                isLocked = expansion != null
                    ? !expansion.IsPlotUnlocked(plotIndex)
                    : plotIndex > FarmlandExpansionManager.InitialPlotCount;
            }

            UpdateLabelText(null);
        }

        private void Update()
        {
            if (currentState != TileState.PlantedWatered || plantedSeed == null)
            {
                return;
            }

            SyncModelFromFields();

            bool isNight = ResolveIsNight();
            DayNightTimeManager dn = DayNightTimeManager.Instance;
            float timeMultiplier = dn != null ? dn.FastForwardMultiplier : 1f;
            var brawl = isNight ? FeaturesCombat.NightBrawlManager.Instance : null;
            float nightDelta = isNight
                ? FeaturesCombat.Core.PureLogic.NightOverdriveEvaluator.EvaluateCropNightGrowthDelta(
                    Time.deltaTime, timeMultiplier, brawl != null && brawl.IsOverdriveNightActive)
                : 0f;
            FarmlandExpansionManager expansion = !isNight ? ResolveExpansion() : null;

            TileTickResult tick = _stateModel.TickGrowth(
                Time.deltaTime,
                timeMultiplier,
                isNight,
                !isNight && expansion != null && expansion.IsHarvestMoonActiveToday,
                nightDelta,
                Time.time);

            SyncFieldsFromModel();

            if (tick.VisualStageChanged)
            {
                UpdateVisuals();
            }

            if (countdownUI != null)
            {
                countdownUI.UpdateTileState(currentState, growthProgress, tick.RemainingSeconds, plantedSeed.itemName);
            }

            if (tick.TransitionedToReady)
            {
                UpdateVisuals();
                UpdateLabelText(null);
                UpdateCountdownUI();
            }
        }

        public bool CanInteract(GameObject interactor)
        {
            if (interactor == null) return false;

            SyncModelFromFields();
            TileInteractionInput input = BuildInteractionInput(interactor, includeToolChecks: true);
            return _stateModel.EvaluateCanInteract(in input);
        }

        public void Interact(GameObject interactor)
        {
            if (interactor == null) return;

            SyncModelFromFields();
            TileInteractionInput input = BuildInteractionInput(interactor, includeToolChecks: true);
            TileInteractionDecision decision = _stateModel.EvaluateInteraction(in input);

            if (decision.DenyReason != TileDenyReason.None)
            {
                EmitDenyFeedback(decision.DenyReason);
                return;
            }

            interactor.TryGetComponent(out InventoryComponent playerInventory);
            IPlayerContext playerControl = interactor.TryGetComponent(out IPlayerContext ctx)
                ? ctx
                : _playerContext.Resolve();

            int actionIdx = (int)decision.Action;
            if ((uint)actionIdx < (uint)ActionHandlers.Length && ActionHandlers[actionIdx] != null)
            {
                ActionHandlers[actionIdx](this, interactor, playerInventory, playerControl);
            }

            UpdateLabelText(interactor);
        }

        private void EmitDenyFeedback(TileDenyReason reason)
        {
            int idx = (int)reason;
            if ((uint)idx >= (uint)DenyFeedbackTable.Length) return;

            var entry = DenyFeedbackTable[idx];
            if (!string.IsNullOrEmpty(entry.WarningLog))
            {
                Debug.LogWarning(entry.WarningLog);
            }

            if (!string.IsNullOrEmpty(entry.Message))
            {
                SpawnTileFloatingText(entry.Message, entry.TextColor);
            }
        }

        private void SpawnTileFloatingText(string message, Color color)
        {
            if (_floatingTextService.TryResolve(out IFloatingTextService textService))
            {
                textService.SpawnText(transform.position + Vector3.up * 1.2f, message, color);
            }
        }

        private void TillSoil()
        {
            SyncModelFromFields();
            if (!_stateModel.Till(Time.time)) return;

            SyncFieldsFromModel();
            RefreshPresentationAfterStateChange();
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
            if (playerControl != null) playerControl.TriggerPlantAnimation();

            yield return new WaitForSeconds(0.25f);

            if (inventory != null && seed != null)
            {
                bool success = inventory.RemoveItem(seed, 1, preferredSlotIndex: hotbarIdx);
                if (success)
                {
                    plantedSeed = seed;
                    SyncModelFromFields();
                    _stateModel.Plant(seed.growthDuration, Time.time);
                    SyncFieldsFromModel();
                    RefreshPresentationAfterStateChange();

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
            const float waterRequired = CropGrowthMath.WaterRequiredPerCropLiters;

            if (!IsHoldingPlantWaterer(interactor))
            {
                SpawnTileFloatingText("Requires Plant Waterer in hotbar!", new Color(1f, 0.6f, 0.2f));
                Debug.LogWarning("[FarmlandTile] Requires Plant Waterer in hotbar to water crop!");
                return;
            }

            var waterer = ResolvePlantWaterer(interactor);
            if (waterer != null && waterer.ConsumeWater(waterRequired))
            {
                if (interactor != null && interactor.TryGetComponent<IPlayerActionFeedback>(out var feedback))
                {
                    feedback.TriggerWaterAnimation();
                }

                WaterCrop(interactor);
                SpawnTileFloatingText(
                    $"Watered (-{waterRequired:F0}L Water | {Mathf.FloorToInt(waterer.CurrentWater)}/100L)",
                    new Color(0.35f, 0.75f, 1f));
                return;
            }

            SpawnTileFloatingText($"Need {waterRequired:F0}L Water! Refill at Garden Well.", new Color(1f, 0.5f, 0.2f));
            Debug.LogWarning("[FarmlandTile] Cannot water crop: Plant Waterer is empty or has less than 10L! Refill at Garden Well.");
        }

        private void WaterCrop(GameObject interactor = null)
        {
            SyncModelFromFields();
            float effectiveDuration = growthDuration;
            if (currentTimer <= 0f && plantedSeed != null)
            {
                float baseDuration = CropGrowthMath.ResolveSafeDuration(plantedSeed.growthDuration);
                InventoryComponent inv = interactor != null ? interactor.GetComponent<InventoryComponent>() : null;
                FarmingGearBonuses gearBonuses = ResolvePlayerFarmingGearBonuses(inv, interactor);
                effectiveDuration = FarmingGearBonusEvaluator.CalculateEffectiveGrowthDuration(baseDuration, gearBonuses.GrowthRateBonus);
            }

            _stateModel.Water(effectiveDuration, Time.time);
            SyncFieldsFromModel();
            RefreshPresentationAfterStateChange();
            OnCropWatered?.Invoke(this);
            AchievementTelemetryHooks.ReportFarmingActivity();
            Debug.Log("[FarmlandTile] Crop watered! Growth countdown started.");
        }

        // Invoked directly via reflection by AuditRegressionTests.RC10.PlayMode — preserve exact signature.
        private void HarvestCrop(InventoryComponent inventory, IPlayerContext playerControl)
        {
            if (plantedSeed == null || inventory == null || isHarvestingAction) return;
            StartCoroutine(RoutineHarvestCrop(inventory, playerControl));
        }

        private IEnumerator RoutineHarvestCrop(InventoryComponent inventory, IPlayerContext playerControl)
        {
            isHarvestingAction = true;
            if (playerControl != null) playerControl.TriggerHarvestAnimation();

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
                    int yieldCount = UnityEngine.Random.Range(plantedSeed.minYield, plantedSeed.maxYield + 1);
                    FarmingGearBonuses gearBonuses = ResolvePlayerFarmingGearBonuses(inventory, inventory != null ? inventory.gameObject : null);
                    yieldCount = FarmingGearBonusEvaluator.CalculateBonusHarvestYield(yieldCount, gearBonuses.CropDropBonus, UnityEngine.Random.value);
                    if (yieldCount < 1) yieldCount = 1;

                    int fruitRemainder = inventory.AddItemReturningRemainder(dropItem, yieldCount);
                    bool fruitAdded = fruitRemainder == 0;
                    int fruitBagCount = yieldCount - fruitRemainder;
                    if (fruitRemainder > 0)
                    {
                        FeaturesCombat.WorldItemPickup.Spawn(
                            transform.position + Vector3.up * 0.4f,
                            dropItem,
                            fruitRemainder,
                            Vector3.up + UnityEngine.Random.insideUnitSphere * 0.3f);
                    }

                    int seedBonusCount = CropGrowthMath.CalculateSeedDropCount(plantedSeed.itemId, plantedSeed.itemName, UnityEngine.Random.value);
                    bool seedAdded = false;
                    int seedRemainder = 0;
                    if (seedBonusCount > 0)
                    {
                        seedRemainder = inventory.AddItemReturningRemainder(plantedSeed, seedBonusCount);
                        seedAdded = seedRemainder == 0;
                        if (seedRemainder > 0)
                        {
                            FeaturesCombat.WorldItemPickup.Spawn(
                                transform.position + Vector3.up * 0.4f,
                                plantedSeed,
                                seedRemainder,
                                Vector3.up + UnityEngine.Random.insideUnitSphere * 0.3f);
                        }
                    }

                    if (_dailyEconomyService.TryResolve(out IDailyEconomyService dailyEconomy))
                    {
                        dailyEconomy.RecordCropHarvested(dropItem, yieldCount);
                    }

                    float secondsSinceMature = hasMaturedTimestamp ? Mathf.Max(0f, Time.time - maturedTimestamp) : float.MaxValue;
                    float currentHour = _clockReader.TryResolve(out IDayNightClockReader clk)
                        ? clk.CurrentHour
                        : (_timeService.TryResolve(out ITimeService ts) ? ts.CurrentHour : 12f);
                    string familyKey = CropGrowthMath.ResolveCropFamilyKey(
                        plantedSeed.itemId,
                        plantedSeed.itemName,
                        dropItem.itemId,
                        dropItem.itemName);

                    AchievementTelemetryHooks.ReportFarmingActivity();
                    AchievementTelemetryHooks.ReportCropHarvested(familyKey, yieldCount, secondsSinceMature, currentHour);

                    string harvestMsg = FormatHarvestFloatingMessage(
                        dropItem.itemName, plantedSeed.itemName,
                        yieldCount, fruitBagCount, fruitRemainder, fruitAdded,
                        seedBonusCount, seedRemainder, seedAdded);

                    Debug.Log($"[FarmlandTile] Harvest completed: {yieldCount}x {dropItem.itemName} (in inventory: {fruitAdded}), {seedBonusCount}x seeds (in inventory: {seedAdded})");
                    OnAnyCropHarvested?.Invoke(this, dropItem, yieldCount);
                    if (playerControl != null)
                    {
                        SpawnTileFloatingText(harvestMsg, new Color(0.25f, 0.90f, 0.35f));
                    }
                }
            }

            plantedSeed = null;
            SyncModelFromFields();
            _stateModel.CompleteHarvest(Time.time);
            SyncFieldsFromModel();
            RefreshPresentationAfterStateChange();

            isHarvestingAction = false;
        }

        private static string FormatHarvestFloatingMessage(
            string dropName,
            string seedName,
            int yieldCount,
            int fruitBagCount,
            int fruitRemainder,
            bool fruitAdded,
            int seedBonusCount,
            int seedRemainder,
            bool seedAdded)
        {
            if (fruitAdded && seedAdded && seedBonusCount > 0)
            {
                return $"+{yieldCount} {dropName}, +{seedBonusCount} {seedName}";
            }
            if (fruitBagCount > 0 && seedRemainder > 0)
            {
                return fruitRemainder > 0
                    ? $"+{fruitBagCount} {dropName} (+{fruitRemainder} & {seedRemainder} seeds on ground!)"
                    : $"+{fruitBagCount} {dropName} (+{seedRemainder} seeds on ground!)";
            }
            if (fruitAdded)
            {
                return $"+{yieldCount} {dropName}";
            }
            if (fruitBagCount > 0)
            {
                return $"+{fruitBagCount} {dropName} (+{fruitRemainder} on ground!)";
            }
            return "Inventory full! Harvest dropped on ground.";
        }

        private FarmingGearBonuses ResolvePlayerFarmingGearBonuses(InventoryComponent inventory, GameObject interactor)
        {
            int hoeTier = 0;
            PlantWaterer waterer = ResolvePlantWaterer(interactor);
            int waterCanTier = waterer != null ? waterer.WatererLevel : 0;

            if (inventory != null && inventory.slots != null)
            {
                var expansion = ResolveExpansion();
                int upgradedHoe = expansion != null ? expansion.HoeLevel : 1;

                for (int i = 0; i < inventory.slots.Count; i++)
                {
                    InventorySlot slot = inventory.slots[i];
                    if (slot == null || slot.IsEmpty || slot.item == null) continue;
                    if (slot.item is ToolItemData tool)
                    {
                        if (tool.isHoe)
                        {
                            hoeTier = Math.Max(hoeTier, upgradedHoe);
                        }
                        if (string.Equals(tool.itemId, "tool_plant_waterer", StringComparison.OrdinalIgnoreCase))
                        {
                            waterCanTier = Math.Max(waterCanTier, 1);
                        }
                    }
                }
            }

            IOutfitStateService outfitService = _outfitStateService.Resolve();
            IChestArmorStateProvider chestProvider = _chestArmorProvider.Resolve();
            bool hasHatEquipped = outfitService != null && outfitService.IsHatEquipped;
            bool hasCombatChestArmor = chestProvider != null && chestProvider.HasCombatChestArmorEquipped;
            bool hasFarmerSuitEquipped = outfitService != null
                ? outfitService.IsFarmerSuitEquipped
                : !hasCombatChestArmor;

            return FarmingGearBonusEvaluator.Evaluate(
                hasStrawHat: hasHatEquipped,
                hasFarmerSuit: hasFarmerSuitEquipped,
                hoeUpgradeTier: hoeTier,
                waterCanUpgradeTier: waterCanTier);
        }

        private ItemData ResolveDirtyVariant(ItemData cleanOrDirtyItem)
        {
            if (cleanOrDirtyItem == null) return null;
            if (cleanOrDirtyItem.isDirty) return cleanOrDirtyItem;

            string dirtyId = cleanOrDirtyItem.itemId + "_dirty";
            IItemCatalog catalog = _itemCatalog.Resolve();
            if (catalog != null && catalog.TryGetItem(dirtyId, out ItemData catalogMatch) && catalogMatch != null)
            {
                return catalogMatch;
            }

            if (_fallbackItemDatabase == null)
            {
                _fallbackItemDatabase = Resources.Load<ItemDatabase>("Database/ItemDatabase");
            }
            if (_fallbackItemDatabase != null)
            {
                ItemData found = _fallbackItemDatabase.GetItem(dirtyId);
                if (found != null) return found;
            }

            return cleanOrDirtyItem;
        }

        public void SetState(TileState newState)
        {
            SyncModelFromFields();
            _stateModel.SetState(newState, Time.time);
            SyncFieldsFromModel();
            RefreshPresentationAfterStateChange();
        }

        private void RefreshPresentationAfterStateChange()
        {
            UpdateVisuals();
            UpdateLabelText(null);
            UpdateCountdownUI();
        }

        private void UpdateCountdownUI()
        {
            if (countdownUI != null)
            {
                float remainingSec = CropGrowthMath.CalculateRemainingSeconds(currentTimer, growthDuration);
                countdownUI.UpdateTileState(currentState, growthProgress, remainingSec, plantedSeed != null ? plantedSeed.itemName : string.Empty);
            }
        }

        public void ForceInstantHarvestReady()
        {
            if (plantedSeed == null) return;
            SyncModelFromFields();
            _stateModel.ForceInstantHarvestReady(Time.time);
            SyncFieldsFromModel();
            RefreshPresentationAfterStateChange();
            Debug.Log("[FarmlandTile] [DEBUG] Crop forced to ready for harvest.");
        }

        /// <summary>
        /// Called on new day transition (AdvanceToNextDay) by TimeManager / FarmingManager.
        /// When the player sleeps (including early sleep), watered crops receive daily growth progress.
        /// </summary>
        public void AdvanceDay()
        {
            SyncModelFromFields();
            if (currentState == TileState.PlantedWatered)
            {
                float seedBaseDuration = plantedSeed != null ? plantedSeed.growthDuration : 0f;
                string seedKey = plantedSeed != null
                    ? (!string.IsNullOrEmpty(plantedSeed.itemId) ? plantedSeed.itemId : plantedSeed.name)
                    : string.Empty;

                TileAdvanceDayResult res = _stateModel.AdvanceDay(seedBaseDuration, seedKey, Time.time);
                SyncFieldsFromModel();
                RefreshPresentationAfterStateChange();
            }
            else if (currentState == TileState.PlantedDry)
            {
                Debug.Log("[FarmlandTile] Dry crops did not grow overnight because they were not watered.");
            }
        }

        /// <summary>
        /// Handles withering or destruction of crops on this farmland tile.
        /// Increments DeadCropsCount in NarrativeFactBoard and fires narrative telemetry.
        /// </summary>
        public void WitherCrop()
        {
            SyncModelFromFields();
            if (!_stateModel.TryWither(Time.time)) return;

            plantedSeed = null;
            SyncFieldsFromModel();
            RefreshPresentationAfterStateChange();

            if (_factBoard.TryResolve(out INarrativeFactBoard facts))
            {
                facts.AddFact(NarrativeFactKey.DeadCropsCount, 1);
            }
            NarrativeTelemetryHooks.ReportCropWithered();
            Debug.Log("[FarmlandTile] Crop withered and died. DeadCropsCount updated.");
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
            _stateModel.Reset(Time.time);
            SyncFieldsFromModel();
            RefreshPresentationAfterStateChange();
        }

        /// <summary>
        /// Restores complete crop state (used by Save/Load system).
        /// </summary>
        public void RestoreCropState(TileState state, SeedItemData seed, float progress, float timer, float duration = -1f)
        {
            StopAllCoroutines();
            isPlantingAction = false;
            isHarvestingAction = false;
            plantedSeed = seed;

            float seedBaseDuration = seed != null ? seed.growthDuration : 0f;
            _stateModel.Restore(state, progress, timer, duration, seedBaseDuration);
            SyncFieldsFromModel();
            RefreshPresentationAfterStateChange();
        }

        public void RestorePerfectTimingRemaining(float remainingSeconds)
        {
            SyncModelFromFields();
            _stateModel.RestorePerfectTimingRemaining(remainingSeconds, Time.time);
            SyncFieldsFromModel();
        }

        void IDynamicLabelProvider.UpdateDynamicLabel(GameObject interactor) => UpdateLabelText(interactor);

        public void UpdateLabelText(GameObject interactor)
        {
            if (worldLabel == null) TryGetComponent(out worldLabel);
            if (worldLabel == null) return;

            SyncModelFromFields();
            bool includeToolChecks = currentState == TileState.Untilled
                || currentState == TileState.Tilled
                || currentState == TileState.PlantedDry;

            TileInteractionInput input = BuildInteractionInput(interactor, includeToolChecks);
            SeedItemData heldSeed = (includeToolChecks && currentState == TileState.Tilled) ? GetHeldSeed(interactor) : null;
            string heldSeedName = heldSeed != null ? heldSeed.itemName : null;
            string plantedName = plantedSeed != null ? plantedSeed.itemName : null;

            worldLabel.displayName = _stateModel.FormatLabel(in input, heldSeedName, plantedName);
        }

        private TileInteractionInput BuildInteractionInput(GameObject interactor, bool includeToolChecks)
        {
            int currentDay = ResolveCurrentDay();
            bool isNight = ResolveIsNight();

            if (!includeToolChecks || isLocked || currentDay == 0 || isNight)
            {
                return new TileInteractionInput(isLocked, currentDay, isNight, false, false, false, 0f);
            }

            bool hasHoe = IsHoldingHoe(interactor);
            bool hasSeed = GetHeldSeed(interactor) != null;
            bool hasWaterer = IsHoldingPlantWaterer(interactor);
            PlantWaterer waterer = hasWaterer ? ResolvePlantWaterer(interactor) : null;
            float waterLiters = waterer != null ? waterer.CurrentWater : 0f;

            return new TileInteractionInput(isLocked, currentDay, isNight, hasHoe, hasSeed, hasWaterer, waterLiters);
        }

        private InventorySlot ResolveActiveHotbarSlot(GameObject interactor)
        {
            if (interactor == null)
            {
                IPlayerLocomotionService locomotion = _playerContext.Resolve();
                if (locomotion != null && locomotion.Transform != null)
                {
                    interactor = locomotion.Transform.gameObject;
                }
            }

            if (interactor == null) return null;
            if (!interactor.TryGetComponent(out InventoryComponent inv)) return null;

            int idx = inv.selectedHotbarIndex;
            if (inv.slots == null || idx < 0 || idx >= inv.slots.Count) return null;
            InventorySlot slot = inv.slots[idx];
            return (slot != null && !slot.IsEmpty && slot.item != null) ? slot : null;
        }

        private bool IsHoldingHoe(GameObject interactor)
        {
            InventorySlot slot = ResolveActiveHotbarSlot(interactor);
            if (slot == null) return false;
            bool isHoeFlag = slot.item is ToolItemData tool && tool.isHoe;
            return CropGrowthMath.IsHoeItem(isHoeFlag, slot.item.itemId, slot.item.name);
        }

        private bool IsHoldingPlantWaterer(GameObject interactor)
        {
            InventorySlot slot = ResolveActiveHotbarSlot(interactor);
            if (slot == null) return false;
            return CropGrowthMath.IsPlantWatererItem(slot.item.itemId, slot.item.itemName, slot.item.name);
        }

        private SeedItemData GetHeldSeed(GameObject interactor)
        {
            InventorySlot slot = ResolveActiveHotbarSlot(interactor);
            return slot != null ? slot.item as SeedItemData : null;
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
            if (TryGetComponent(out BoxCollider col))
            {
                col.isTrigger = false;
                if (col.size == Vector3.one || col.size.y > 0.25f)
                {
                    col.size = new Vector3(1.2f, 0.18f, 1.2f);
                    col.center = new Vector3(0f, 0.09f, 0f);
                }
            }
        }

        private void SyncModelFromFields()
        {
            _stateModel.SyncFromSnapshot(
                currentState,
                currentTimer,
                growthDuration,
                growthProgress,
                _ripenedDuringOverdrive,
                maturedTimestamp,
                hasMaturedTimestamp,
                lastVisualStage);
        }

        private void SyncFieldsFromModel()
        {
            currentState = _stateModel.CurrentState;
            currentTimer = _stateModel.CurrentTimer;
            growthDuration = _stateModel.GrowthDuration;
            growthProgress = _stateModel.GrowthProgress;
            _ripenedDuringOverdrive = _stateModel.RipenedDuringOverdrive;
            maturedTimestamp = _stateModel.MaturedTimestamp;
            hasMaturedTimestamp = _stateModel.HasMaturedTimestamp;
            lastVisualStage = _stateModel.LastVisualStage;
        }

        private void EnsureClockEventsSubscribed()
        {
            if (_subscribedTimeService is UnityEngine.Object uObj && uObj == null)
            {
                _subscribedTimeService = null;
            }
            if (_subscribedTimeService != null) return;

            if (ServiceLocator.TryGet(out ITimeService timeSvc) && timeSvc != null)
            {
                _subscribedTimeService = timeSvc;
                _subscribedTimeService.OnPhaseChanged -= HandleCorePhaseChanged;
                _subscribedTimeService.OnPhaseChanged += HandleCorePhaseChanged;
            }
        }

        private void UnsubscribeClockEvents()
        {
            if (_subscribedTimeService != null)
            {
                _subscribedTimeService.OnPhaseChanged -= HandleCorePhaseChanged;
                _subscribedTimeService = null;
            }
        }

        private void ClearCachedServices()
        {
            _clockReader.Clear();
            _timeService.Clear();
            _farmingService.Clear();
            _floatingTextService.Clear();
            _dailyEconomyService.Clear();
            _factBoard.Clear();
            _outfitStateService.Clear();
            _chestArmorProvider.Clear();
            _itemCatalog.Clear();
            _playerContext.Clear();
            _legacyTimeRef.Clear();
            _expansionRef.Clear();
        }

        private int ResolveCurrentDay()
        {
            IDayNightClockReader clock = _clockReader.Resolve();
            if (clock != null) return clock.CurrentDay;

            ITimeService timeSvc = _timeService.Resolve();
            if (timeSvc != null) return timeSvc.CurrentDay;

            TimeManager legacy = ResolveLegacyTime();
            return legacy != null ? legacy.currentDay : 1;
        }

        private bool ResolveIsNight()
        {
            ITimeService timeSvc = _timeService.Resolve();
            if (timeSvc != null && timeSvc.IsNight) return true;

            TimeManager legacy = ResolveLegacyTime();
            return legacy != null && legacy.currentPhase == TimeManager.DayPhase.Night;
        }

        private TimeManager ResolveLegacyTime() => _legacyTimeRef.ResolveOrFallback(static () => TimeManager.Instance);
        private FarmlandExpansionManager ResolveExpansion() => _expansionRef.ResolveOrFallback(static () => FarmlandExpansionManager.Instance);

        private PlantWaterer ResolvePlantWaterer(GameObject interactor)
        {
            if (interactor != null && interactor.TryGetComponent(out PlantWaterer localWaterer))
            {
                return localWaterer;
            }

            IPlayerActionFeedback feedback = _playerContext.Resolve();
            PlantWaterer viaContract = feedback != null ? feedback.GetPlayerComponent<PlantWaterer>() : null;
            if (viaContract != null) return viaContract;

            return PlantWaterer.Instance;
        }
    }
}
