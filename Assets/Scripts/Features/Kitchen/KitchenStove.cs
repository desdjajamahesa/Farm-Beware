using System;
using System.Collections.Generic;
using System.Collections;
using UnityEngine;
using FeaturesInteraction;
using FeaturesKitchen;
using FeaturesInventory;
using FarmBeware.Core.Runtime;

/// <summary>
/// State machine status for the stove cooking process.
/// </summary>
public enum CookingState
{
    Idle,
    Cooking,
    Completed,
    Cancelled
}

/// <summary>
/// Represents 1 cooking slot / burner on the stove.
/// </summary>
[Serializable]
public class CookingSlot
{
    public int slotIndex;
    public CookingState state = CookingState.Idle;
    public KitchenRecipe activeRecipe;
    public float remainingTime;
    public float totalDuration;
    public InventoryComponent activeInventory;
    public CookingEscrowContainer escrowContainer = new CookingEscrowContainer();
    public InventoryTransactionScope transactionScope;
    public Coroutine coroutine;
    public InventorySlot outputSlot = new InventorySlot();

    public bool IsIdle => state == CookingState.Idle && (outputSlot == null || outputSlot.IsEmpty);
    public bool IsCooking => state == CookingState.Cooking;
    public bool HasOutput => outputSlot != null && !outputSlot.IsEmpty && outputSlot.quantity > 0;
    public float Progress01 => totalDuration > 0f ? Mathf.Clamp01(1f - remainingTime / totalDuration) : 0f;
}

/// <summary>
/// Cooking stove (Kitchen Cooking Controller):
/// Supports 3 simultaneous cooking slots/burners (Concurrent 3-Burner Stove).
/// Runs independently in the background scene even when the UI panel is closed.
/// </summary>
[DisallowMultipleComponent]
public class KitchenStove : MonoBehaviour, IInteractable
{
    #region Serialized Fields

    [Header("Resep Masak")]
    [Tooltip("Semua resep yang tersedia di kompor ini.")]
    [SerializeField] private KitchenRecipe[] recipes;

    [Header("UI Reference")]
    [Tooltip("StoveUIManager yang mengontrol Panel_Stove. Jika kosong, cari di scene.")]
    [SerializeField] private StoveUIManager stoveUI;

    [Header("Audio & Visual Feedback")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip cookingLoopSound;
    [SerializeField] private AudioClip cookingCompleteSound;
    [SerializeField] private ParticleSystem cookingParticleSystem;

    [Header("Multi-Slot Burners (3 base, 4 at Stove Lv 3)")]
    [Range(1, 3)]
    [SerializeField] private int stoveLevel = 1;
    [SerializeField] private CookingSlot[] cookingSlots;

    #endregion

    #region State & Transactions

    public const int MaxCookingSlots = 4;
    public int StoveLevel => stoveLevel;
    public int ActiveBurnerCount => HomesteadLogisticsEvaluator.GetKitchenStoveBurnerCount(stoveLevel);
    public float CookingDurationMultiplier => HomesteadLogisticsEvaluator.GetKitchenStoveDurationMultiplier(stoveLevel);

    public void SetStoveLevel(int level)
    {
        stoveLevel = Mathf.Clamp(level, 1, HomesteadLogisticsEvaluator.MaxKitchenStoveLevel);
        InitCookingSlots();
        if (stoveUI != null) stoveUI.UpdateAllBurnerCards();
    }

    public bool TryUpgradeStove(IWalletService wallet = null)
    {
        if (stoveLevel >= HomesteadLogisticsEvaluator.MaxKitchenStoveLevel) return false;
        int cost = HomesteadLogisticsEvaluator.GetKitchenStoveUpgradeCost(stoveLevel);
        if (wallet == null) wallet = ServiceLocator.Resolve<IWalletService>();
        if (wallet == null || cost <= 0 || !wallet.SpendGold(cost)) return false;

        AchievementTelemetryHooks.ReportUpgradeGoldSpent(cost);
        SetStoveLevel(stoveLevel + 1);
        return true;
    }

    public CookingSlot[] CookingSlots => cookingSlots;
    public CookingSlot GetSlot(int index) => (cookingSlots != null && index >= 0 && index < cookingSlots.Length) ? cookingSlots[index] : null;
    public bool IsSlotCooking(int index) => (cookingSlots != null && index >= 0 && index < cookingSlots.Length && cookingSlots[index] != null && cookingSlots[index].IsCooking);

    public int ActiveCookingCount
    {
        get
        {
            if (cookingSlots == null) return 0;
            int count = 0;
            int limit = Mathf.Min(cookingSlots.Length, MaxCookingSlots);
            for (int i = 0; i < limit; i++)
            {
                if (cookingSlots[i] != null && cookingSlots[i].IsCooking)
                    count++;
            }
            return count;
        }
    }

    public int AvailableSlotCount
    {
        get
        {
            if (cookingSlots == null) return 0;
            int count = 0;
            int limit = Mathf.Min(cookingSlots.Length, ActiveBurnerCount);
            for (int i = 0; i < limit; i++)
            {
                if (cookingSlots[i] != null && cookingSlots[i].IsIdle)
                    count++;
            }
            return count;
        }
    }

    public int GetNextAvailableSlotIndex()
    {
        if (cookingSlots == null) return -1;
        int limit = Mathf.Min(cookingSlots.Length, ActiveBurnerCount);
        for (int i = 0; i < limit; i++)
        {
            if (cookingSlots[i] != null && cookingSlots[i].IsIdle)
                return i;
        }
        return -1;
    }

    public bool HasAnyCookedOutput
    {
        get
        {
            if (cookingSlots == null) return false;
            for (int i = 0; i < cookingSlots.Length; i++)
            {
                if (cookingSlots[i] != null && cookingSlots[i].HasOutput)
                    return true;
            }
            return false;
        }
    }

    // ── Backward-compatible properties ──
    public CookingState CurrentState => ActiveCookingCount > 0 ? CookingState.Cooking : (HasAnyCookedOutput ? CookingState.Completed : CookingState.Idle);
    public KitchenRecipe ActiveRecipe
    {
        get
        {
            for (int i = 0; i < MaxCookingSlots; i++)
            {
                if (cookingSlots != null && i < cookingSlots.Length && cookingSlots[i] != null && cookingSlots[i].activeRecipe != null)
                    return cookingSlots[i].activeRecipe;
            }
            return null;
        }
    }
    public InventoryComponent ActiveInventory
    {
        get
        {
            for (int i = 0; i < MaxCookingSlots; i++)
            {
                if (cookingSlots != null && i < cookingSlots.Length && cookingSlots[i] != null && cookingSlots[i].activeInventory != null)
                    return cookingSlots[i].activeInventory;
            }
            return null;
        }
    }

    public KitchenRecipe[] Recipes => recipes;
    public KitchenRecipe[] availableRecipes => recipes;

    [Header("Cooked Output Slot")]
    [Tooltip("Dedicated slot holding cooked dishes until player collects them.")]
    [SerializeField] private InventorySlot cookedOutputSlot = new InventorySlot();
    public InventorySlot CookedOutputSlot => GetFirstOutputSlot() ?? cookedOutputSlot;
    public bool HasCookedOutput => HasAnyCookedOutput || (cookedOutputSlot != null && !cookedOutputSlot.IsEmpty && cookedOutputSlot.quantity > 0);

    [Serializable]
    public struct PendingOverflowEntry
    {
        public ItemData item;
        public int count;

        public PendingOverflowEntry(ItemData item, int count)
        {
            this.item = item;
            this.count = count;
        }
    }

    public ItemData PendingOutputItem => _pendingOverflowItems.Count > 0 ? _pendingOverflowItems[0].item : null;
    public int PendingOutputCount => _pendingOverflowItems.Count > 0 ? _pendingOverflowItems[0].count : 0;
    public bool HasPendingOutput => _pendingOverflowItems.Count > 0;
    public IReadOnlyList<PendingOverflowEntry> PendingOverflowItems => _pendingOverflowItems;

    private readonly List<PendingOverflowEntry> _pendingOverflowItems = new List<PendingOverflowEntry>();

    #endregion

    #region Events

    public event Action<CookingState> OnCookingStateChanged;
    public event Action<KitchenRecipe, float> OnCookingStarted;   // (recipe, duration)
    public event Action<float, float> OnCookingProgress;         // (progress01, remainingSeconds)
    public event Action<KitchenRecipe> OnCookingCompleted;       // (recipe)
    public static event Action<KitchenRecipe> OnAnyCookingCompleted; // Static decoupled event for quest/narrative systems

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    internal static void ResetStaticState()
    {
        OnAnyCookingCompleted = null;
        _instance = null;
    }
    public event Action<KitchenRecipe> OnCookingCancelled;       // (recipe)
    public event Action<ItemData, int> OnCookedOutputChanged;    // (item, count)
    public event Action<ItemData, int> OnPendingOutputChanged;   // (item, count)

    // Slot-specific events
    public event Action<int, KitchenRecipe, float> OnSlotCookingStarted;   // (slotIndex, recipe, duration)
    public event Action<int, float, float> OnSlotCookingProgress;         // (slotIndex, progress01, remainingSeconds)
    public event Action<int, KitchenRecipe> OnSlotCookingCompleted;       // (slotIndex, recipe)
    public event Action<int, KitchenRecipe> OnSlotCookingCancelled;       // (slotIndex, recipe)
    public event Action<int, ItemData, int> OnSlotOutputChanged;          // (slotIndex, item, count)

    #endregion

    #region Singleton Accessor

    private static KitchenStove _instance;
    public static KitchenStove Instance
    {
        get
        {
            if (_instance == null)
            {
                var found = FindObjectsByType<KitchenStove>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                if (found != null && found.Length > 0)
                    _instance = found[0];
            }
            return _instance;
        }
        private set => _instance = value;
    }

    #endregion

    #region Unity Lifecycle

    private void Awake()
    {
        if (_instance == null)
            _instance = this;

        InitCookingSlots();

        if (cookedOutputSlot == null)
            cookedOutputSlot = new InventorySlot();

        if (stoveUI == null)
        {
            stoveUI = StoveUIManager.Instance;
            if (stoveUI == null) stoveUI = FindFirstObjectByType<StoveUIManager>(FindObjectsInactive.Include);
        }

        if (audioSource == null)
            audioSource = GetComponent<AudioSource>();
    }

    private void InitCookingSlots()
    {
        if (cookingSlots == null || cookingSlots.Length != MaxCookingSlots)
        {
            var old = cookingSlots;
            cookingSlots = new CookingSlot[MaxCookingSlots];
            for (int i = 0; i < MaxCookingSlots; i++)
            {
                cookingSlots[i] = (old != null && i < old.Length && old[i] != null)
                    ? old[i]
                    : new CookingSlot();
            }
        }

        for (int i = 0; i < MaxCookingSlots; i++)
        {
            if (cookingSlots[i] == null)
                cookingSlots[i] = new CookingSlot();
            cookingSlots[i].slotIndex = i;
            if (cookingSlots[i].outputSlot == null)
                cookingSlots[i].outputSlot = new InventorySlot();
            if (cookingSlots[i].escrowContainer == null)
                cookingSlots[i].escrowContainer = new CookingEscrowContainer();
        }
    }

    private void Start()
    {
        // Migrate single legacy pending output into cooked output slot if empty
        if (_pendingOverflowItems.Count == 1 && (cookedOutputSlot == null || cookedOutputSlot.IsEmpty))
        {
            if (cookedOutputSlot == null) cookedOutputSlot = new InventorySlot();
            cookedOutputSlot.item = _pendingOverflowItems[0].item;
            cookedOutputSlot.quantity = _pendingOverflowItems[0].count;
            _pendingOverflowItems.Clear();
            OnCookedOutputChanged?.Invoke(cookedOutputSlot.item, cookedOutputSlot.quantity);
            OnPendingOutputChanged?.Invoke(null, 0);
        }
    }

    private void OnDestroy()
    {
        if (_instance == this)
            _instance = null;
    }

    private void OnDisable()
    {
        // Background cooking is preserved; do not cancel on scene deactivate
    }

    #endregion

    #region IInteractable Implementation

    public void Interact(GameObject interactor)
    {
        InventoryComponent playerInv = interactor != null ? interactor.GetComponent<InventoryComponent>() : null;

        // Try claiming legacy pending output if space allows
        if (playerInv != null && HasPendingOutput)
        {
            TryClaimPendingOutput(playerInv);
        }

        if (stoveUI == null)
        {
            stoveUI = StoveUIManager.Instance;
            if (stoveUI == null) stoveUI = FindFirstObjectByType<StoveUIManager>(FindObjectsInactive.Include);
        }

        if (stoveUI == null)
        {
            Debug.LogWarning("[KitchenStove] StoveUIManager not found in scene!");
            return;
        }

        if (playerInv == null)
        {
            Debug.LogWarning("[KitchenStove] Interactor does not have an InventoryComponent!");
            return;
        }

        stoveUI.Open(this, playerInv);
    }

    #endregion

    #region Validation & Transaction Logic

    public static bool HasWaterBottleInInventory(InventoryComponent inventory)
    {
        if (inventory == null || inventory.slots == null) return false;
        for (int i = 0; i < inventory.slots.Count; i++)
        {
            var slot = inventory.slots[i];
            if (slot != null && !slot.IsEmpty && slot.item != null &&
                string.Equals(slot.item.itemId, "food_bottle_water", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    public bool CanCook(KitchenRecipe recipe, InventoryComponent inventory, out string failReason)
    {
        return CanCookSlot(recipe, inventory, -1, out failReason);
    }

    public bool CanCook(KitchenRecipe recipe, InventoryComponent inventory)
    {
        return CanCookSlot(recipe, inventory, -1, out _);
    }

    public bool CanCookSlot(KitchenRecipe recipe, InventoryComponent inventory, int targetSlotIndex, out string failReason)
    {
        if (recipe == null)
        {
            failReason = "No recipe selected.";
            return false;
        }

        if (inventory == null)
        {
            failReason = "Player inventory not found.";
            return false;
        }

        InitCookingSlots();

        int activeLimit = ActiveBurnerCount;
        int slotIdx = targetSlotIndex >= 0 ? targetSlotIndex : GetNextAvailableSlotIndex();
        if (slotIdx < 0 || slotIdx >= activeLimit)
        {
            failReason = $"All {activeLimit} stove burners are busy or holding food!";
            return false;
        }

        var slot = cookingSlots[slotIdx];
        if (slot.IsCooking)
        {
            failReason = $"Burner {slotIdx + 1} is currently cooking.";
            return false;
        }

        if (slot.HasOutput)
        {
            failReason = $"Burner {slotIdx + 1} holds '{slot.outputSlot.item.itemName}'! Collect it first.";
            return false;
        }

        if (recipe.output == null)
        {
            failReason = "Recipe has no output item configured.";
            return false;
        }

        // 1. Validate clean water explicitly via WaterLitersRequired (independent of ingredients[])
        float requiredWater = recipe.WaterLitersRequired;
        if (requiredWater > 0f)
        {
            if (!HasWaterBottleInInventory(inventory))
            {
                failReason = "Requires Bottle of Water in inventory.";
                return false;
            }

            var bottle = PlayerWaterBottle.Instance;
            if (bottle == null || !bottle.HasWater(requiredWater))
            {
                float currentWater = bottle != null ? bottle.CurrentWater : 0f;
                failReason = $"Not enough clean water (requires {requiredWater:F0}L, has {Mathf.FloorToInt(currentWater)}L).";
                return false;
            }
        }

        // 2. Validate ingredients
        if (!TryAggregateRequirements(recipe, out var aggregatedRequirements, out failReason))
            return false;

        foreach (var kvp in aggregatedRequirements)
        {
            int owned = inventory.CountItem(kvp.Key);
            if (owned < kvp.Value)
            {
                failReason = $"Missing ingredient: {kvp.Key.itemName} ({owned}/{kvp.Value}).";
                return false;
            }
        }

        failReason = string.Empty;
        return true;
    }

    public bool StartCooking(KitchenRecipe recipe, InventoryComponent inventory)
    {
        return StartCookingSlot(recipe, inventory, -1);
    }

    public bool StartCookingSlot(KitchenRecipe recipe, InventoryComponent inventory, int targetSlotIndex = -1)
    {
        InitCookingSlots();

        int slotIdx = targetSlotIndex >= 0 ? targetSlotIndex : GetNextAvailableSlotIndex();
        if (!CanCookSlot(recipe, inventory, slotIdx, out string failReason))
        {
            Debug.LogWarning($"[KitchenStove] Cannot start cooking on burner {slotIdx + 1}: {failReason}");
            return false;
        }

        var slot = cookingSlots[slotIdx];
        if (slot.coroutine != null)
        {
            StopCoroutine(slot.coroutine);
            slot.coroutine = null;
        }

        slot.activeRecipe = recipe;
        slot.activeInventory = inventory;
        slot.escrowContainer.Clear();
        slot.transactionScope = InventoryTransactionScope.Begin(inventory);

        // 1. Consume clean water explicitly via WaterLitersRequired
        float requiredWater = recipe.WaterLitersRequired;
        if (requiredWater > 0f)
        {
            var bottle = PlayerWaterBottle.Instance;
            if (bottle == null || !bottle.ConsumeWater(requiredWater))
            {
                Debug.LogWarning("[KitchenStove] Failed to consume water from PlayerWaterBottle! Aborting.");
                slot.activeRecipe = null;
                slot.activeInventory = null;
                slot.transactionScope?.Dispose();
                slot.transactionScope = null;
                return false;
            }
            slot.escrowContainer.HoldWater(requiredWater);
        }

        // 2. Consume ingredients
        TryAggregateRequirements(recipe, out var aggregatedRequirements, out _);

        foreach (var kvp in aggregatedRequirements)
        {
            inventory.RemoveItem(kvp.Key, kvp.Value);
            slot.escrowContainer.HoldIngredient(kvp.Key, kvp.Value);
            slot.transactionScope.EscrowItem(kvp.Key, kvp.Value);
        }

        // 3. Audio & visual feedback
        PlayCookingFeedback();

        // 4. Enter Cooking state and start slot timer (scaled by StoveLevel speed multiplier)
        slot.state = CookingState.Cooking;
        float baseDur = recipe.processTime > 0f ? recipe.processTime : 1f;
        float duration = Mathf.Max(1f, baseDur * CookingDurationMultiplier);
        slot.remainingTime = duration;
        slot.totalDuration = duration;

        OnSlotCookingStarted?.Invoke(slotIdx, recipe, duration);
        OnCookingStarted?.Invoke(recipe, duration);
        OnCookingStateChanged?.Invoke(CurrentState);

        slot.coroutine = StartCoroutine(SlotCookingTimerRoutine(slot, recipe, inventory, duration, 0f));
        return true;
    }

    private static bool TryAggregateRequirements(KitchenRecipe recipe, out Dictionary<ItemData, int> requirements, out string failReason)
    {
        requirements = new Dictionary<ItemData, int>();
        foreach (var ingredient in recipe.GetAllIngredients())
        {
            if (ingredient == null || ingredient.item == null)
            {
                failReason = "Recipe contains missing or corrupted ingredient data.";
                return false;
            }
            if (ingredient.item.itemId == "food_bottle_water" && recipe.waterRequired > 0f) continue;
            requirements[ingredient.item] = requirements.TryGetValue(ingredient.item, out int existing)
                ? existing + ingredient.quantity
                : ingredient.quantity;
        }
        failReason = string.Empty;
        return true;
    }

    private static void CommitAndDisposeSlotTransaction(CookingSlot slot)
    {
        if (slot == null || slot.transactionScope == null) return;
        slot.transactionScope.Commit();
        slot.transactionScope.Dispose();
        slot.transactionScope = null;
    }

    private IEnumerator SlotCookingTimerRoutine(CookingSlot slot, KitchenRecipe recipe, InventoryComponent inventory, float duration, float initialElapsed = 0f)
    {
        float elapsed = Mathf.Clamp(initialElapsed, 0f, duration);

        while (elapsed < duration)
        {
            float timeMultiplier = FeaturesTime.DayNightTimeManager.Instance != null
                ? FeaturesTime.DayNightTimeManager.Instance.FastForwardMultiplier
                : 1f;
            elapsed += Time.deltaTime * timeMultiplier;
            slot.remainingTime = Mathf.Max(0f, duration - elapsed);
            float progress01 = Mathf.Clamp01(elapsed / duration);

            OnSlotCookingProgress?.Invoke(slot.slotIndex, progress01, slot.remainingTime);
            OnCookingProgress?.Invoke(progress01, slot.remainingTime);
            yield return null;
        }

        // Commit transaction scope and clear escrow
        CommitAndDisposeSlotTransaction(slot);
        slot.escrowContainer.Clear();

        // Deposit dish into slot's output slot
        if (recipe != null && recipe.output != null)
        {
            if (slot.outputSlot == null) slot.outputSlot = new InventorySlot();
            slot.outputSlot.item = recipe.output;
            slot.outputSlot.quantity = recipe.outputCount;

            // Mirror to legacy cookedOutputSlot if empty
            if (cookedOutputSlot == null || cookedOutputSlot.IsEmpty)
            {
                if (cookedOutputSlot == null) cookedOutputSlot = new InventorySlot();
                cookedOutputSlot.item = recipe.output;
                cookedOutputSlot.quantity = recipe.outputCount;
            }

            OnSlotOutputChanged?.Invoke(slot.slotIndex, slot.outputSlot.item, slot.outputSlot.quantity);
            OnCookedOutputChanged?.Invoke(slot.outputSlot.item, slot.outputSlot.quantity);
        }

        slot.remainingTime = 0f;
        slot.coroutine = null;
        slot.state = CookingState.Completed;

        // Feedback audio
        if (ActiveCookingCount == 0)
        {
            StopCookingFeedback(playCompleteSound: true);
        }
        else if (audioSource != null && cookingCompleteSound != null)
        {
            audioSource.PlayOneShot(cookingCompleteSound);
        }

        // World floating alert
        var floatText = ServiceLocator.Resolve<IFloatingTextService>();
        if (floatText != null && recipe != null && recipe.output != null)
        {
            Vector3 pos = transform.position + Vector3.up * 1.8f;
            floatText.SpawnText(pos, $"Burner {slot.slotIndex + 1}: {recipe.output.itemName} is ready!", new Color(1f, 0.85f, 0.3f));
        }

        OnSlotCookingCompleted?.Invoke(slot.slotIndex, recipe);
        OnCookingCompleted?.Invoke(recipe);
        OnAnyCookingCompleted?.Invoke(recipe);
        bool isBattleFood = recipe != null && recipe.output is FoodItemData cookedFood && FoodAchievementClassifier.IsBattleFood(cookedFood);
        int cookedCount = recipe != null ? Mathf.Max(1, recipe.outputCount) : 1;
        FarmBeware.Core.Runtime.AchievementTelemetryHooks.ReportDishCooked(isBattleFood, cookedCount);
        var narrativeFacts = ServiceLocator.Resolve<INarrativeFactBoard>();
        if (narrativeFacts != null) narrativeFacts.AddFact(NarrativeFactKey.MealsCookedCount, 1);
        NarrativeTelemetryHooks.ReportCookingCompleted();
        OnCookingStateChanged?.Invoke(CurrentState);
    }

    public void CancelSlotCooking(int slotIndex, bool refundIngredients = true)
    {
        if (slotIndex < 0 || slotIndex >= MaxCookingSlots) return;
        var slot = cookingSlots[slotIndex];
        if (slot.state != CookingState.Cooking) return;

        if (slot.coroutine != null)
        {
            StopCoroutine(slot.coroutine);
            slot.coroutine = null;
        }

        KitchenRecipe cancelledRecipe = slot.activeRecipe;
        InventoryComponent targetInventory = slot.activeInventory;

        if (refundIngredients)
        {
            slot.escrowContainer.ReleaseHold(targetInventory, (overflowItem, overflowCount) =>
            {
                EnqueuePendingOverflow(overflowItem, overflowCount);
                Debug.LogWarning($"[KitchenStove] Inventory full during rollback! {overflowCount}x {overflowItem.itemName} held on stove.");
            });
        }
        else
        {
            slot.escrowContainer.Clear();
        }

        CommitAndDisposeSlotTransaction(slot);

        slot.state = CookingState.Idle;
        slot.remainingTime = 0f;
        slot.totalDuration = 0f;
        slot.activeRecipe = null;
        slot.activeInventory = null;

        if (ActiveCookingCount == 0)
            StopCookingFeedback();

        OnSlotCookingCancelled?.Invoke(slotIndex, cancelledRecipe);
        OnCookingCancelled?.Invoke(cancelledRecipe);
        OnCookingStateChanged?.Invoke(CurrentState);
    }

    public void CancelCooking(bool refundIngredients = true)
    {
        CancelAllCooking(refundIngredients);
    }

    public void CancelAllCooking(bool refundIngredients = true)
    {
        for (int i = 0; i < MaxCookingSlots; i++)
        {
            if (cookingSlots[i] != null && cookingSlots[i].IsCooking)
                CancelSlotCooking(i, refundIngredients);
        }
    }

    public bool CollectSlotOutput(int slotIndex, InventoryComponent targetInventory, out string failReason)
    {
        if (slotIndex < 0 || slotIndex >= MaxCookingSlots)
        {
            failReason = "Invalid slot index.";
            return false;
        }

        var slot = cookingSlots[slotIndex];
        if (targetInventory == null)
        {
            failReason = "Player inventory not available.";
            return false;
        }

        if (slot.outputSlot == null || slot.outputSlot.IsEmpty || slot.outputSlot.quantity <= 0)
        {
            failReason = "Burner has no cooked dish.";
            return false;
        }

        ItemData dish = slot.outputSlot.item;
        int countToTransfer = slot.outputSlot.quantity;

        int added = targetInventory.AddItemAmount(dish, countToTransfer);
        if (added <= 0)
        {
            failReason = $"Inventory is full! Cannot take {dish.itemName}.";
            return false;
        }

        slot.outputSlot.quantity -= added;
        if (slot.outputSlot.quantity <= 0)
        {
            slot.outputSlot.item = null;
            slot.outputSlot.quantity = 0;
            slot.state = CookingState.Idle;
        }

        if (cookedOutputSlot != null && cookedOutputSlot.item == dish)
        {
            cookedOutputSlot.quantity = Mathf.Max(0, cookedOutputSlot.quantity - added);
            if (cookedOutputSlot.quantity == 0) cookedOutputSlot.item = null;
        }

        OnSlotOutputChanged?.Invoke(slotIndex, slot.outputSlot.item, slot.outputSlot.quantity);
        OnCookedOutputChanged?.Invoke(cookedOutputSlot != null ? cookedOutputSlot.item : null, cookedOutputSlot != null ? cookedOutputSlot.quantity : 0);
        OnCookingStateChanged?.Invoke(CurrentState);

        if (slot.outputSlot.quantity > 0)
        {
            failReason = $"Collected {added}x {dish.itemName}. Inventory full, {slot.outputSlot.quantity} remaining on stove.";
            return true;
        }

        failReason = string.Empty;
        return true;
    }

    public bool CollectCookedOutput(InventoryComponent targetInventory, out string failReason)
    {
        return CollectAllOutput(targetInventory, out failReason);
    }

    public bool CollectAllOutput(InventoryComponent targetInventory, out string failReason)
    {
        bool anyCollected = false;
        failReason = string.Empty;

        for (int i = 0; i < MaxCookingSlots; i++)
        {
            if (cookingSlots[i] != null && cookingSlots[i].HasOutput)
            {
                if (CollectSlotOutput(i, targetInventory, out string err))
                    anyCollected = true;
                else
                    failReason = err;
            }
        }

        if (!anyCollected && string.IsNullOrEmpty(failReason))
            failReason = "No cooked dishes to collect on stove.";

        return anyCollected;
    }

    private InventorySlot GetFirstOutputSlot()
    {
        if (cookingSlots == null) return null;
        for (int i = 0; i < cookingSlots.Length; i++)
        {
            if (cookingSlots[i] != null && cookingSlots[i].HasOutput)
                return cookingSlots[i].outputSlot;
        }
        return null;
    }

    private void EnqueuePendingOverflow(ItemData item, int count)
    {
        if (item == null || count <= 0) return;

        for (int i = 0; i < _pendingOverflowItems.Count; i++)
        {
            if (_pendingOverflowItems[i].item == item)
            {
                var updated = _pendingOverflowItems[i];
                updated.count += count;
                _pendingOverflowItems[i] = updated;
                OnPendingOutputChanged?.Invoke(PendingOutputItem, PendingOutputCount);
                return;
            }
        }

        _pendingOverflowItems.Add(new PendingOverflowEntry(item, count));
        OnPendingOutputChanged?.Invoke(PendingOutputItem, PendingOutputCount);
    }

    public bool TryClaimPendingOutput(InventoryComponent inventory)
    {
        if (!HasPendingOutput || inventory == null) return false;

        int totalAdded = 0;
        for (int i = 0; i < _pendingOverflowItems.Count; i++)
        {
            var entry = _pendingOverflowItems[i];
            if (entry.item == null || entry.count <= 0)
            {
                _pendingOverflowItems.RemoveAt(i);
                i--;
                continue;
            }

            int remainder = inventory.AddItemReturningRemainder(entry.item, entry.count);
            int added = entry.count - remainder;
            totalAdded += added;

            if (remainder <= 0)
            {
                _pendingOverflowItems.RemoveAt(i);
                i--;
            }
            else if (added > 0)
            {
                entry.count = remainder;
                _pendingOverflowItems[i] = entry;
            }
        }

        OnPendingOutputChanged?.Invoke(PendingOutputItem, PendingOutputCount);
        return totalAdded > 0;
    }

    public void PlayCookingFeedback()
    {
        if (cookingParticleSystem != null && !cookingParticleSystem.isPlaying)
            cookingParticleSystem.Play();

        if (audioSource != null && cookingLoopSound != null)
        {
            audioSource.clip = cookingLoopSound;
            audioSource.loop = true;
            if (!audioSource.isPlaying)
                audioSource.Play();
        }
    }

    public void StopCookingFeedback(bool playCompleteSound = false)
    {
        if (ActiveCookingCount > 0)
            return; // Other slots are still cooking

        if (cookingParticleSystem != null && cookingParticleSystem.isPlaying)
            cookingParticleSystem.Stop();

        if (audioSource != null)
        {
            audioSource.loop = false;
            audioSource.Stop();

            if (playCompleteSound && cookingCompleteSound != null)
            {
                audioSource.PlayOneShot(cookingCompleteSound);
            }
        }
    }

    public void SetRecipes(KitchenRecipe[] newRecipes)
    {
        recipes = newRecipes;
    }

    /// <summary>
    /// Stops all active cooking coroutines and clears stove burner slots without refunding escrow ingredients.
    /// Prevents cooking processes and food duplication from leaking across save/load or new game sessions.
    /// </summary>
    public void ResetStoveState()
    {
        InitCookingSlots();

        for (int i = 0; i < MaxCookingSlots; i++)
        {
            var slot = cookingSlots[i];
            if (slot == null) continue;

            if (slot.coroutine != null)
            {
                StopCoroutine(slot.coroutine);
                slot.coroutine = null;
            }

            CommitAndDisposeSlotTransaction(slot);

            slot.escrowContainer?.Clear();
            slot.state = CookingState.Idle;
            slot.activeRecipe = null;
            slot.activeInventory = null;
            slot.remainingTime = 0f;
            slot.totalDuration = 0f;

            if (slot.outputSlot == null) slot.outputSlot = new InventorySlot();
            slot.outputSlot.item = null;
            slot.outputSlot.quantity = 0;

            OnSlotOutputChanged?.Invoke(i, null, 0);
        }

        if (cookedOutputSlot == null) cookedOutputSlot = new InventorySlot();
        cookedOutputSlot.item = null;
        cookedOutputSlot.quantity = 0;

        _pendingOverflowItems.Clear();

        StopCookingFeedback();
        OnCookedOutputChanged?.Invoke(null, 0);
        OnPendingOutputChanged?.Invoke(null, 0);
        OnCookingStateChanged?.Invoke(CurrentState);

        if (stoveUI != null)
        {
            stoveUI.UpdateAllBurnerCards();
            stoveUI.UpdateCookedSlotUI();
        }
    }

    /// <summary>
    /// Replaces active burner and cooked output state from a loaded save file.
    /// </summary>
    public void RestoreStoveState(List<FeaturesSaveSystem.SavedStoveBurnerSlot> savedBurners, Func<string, ItemData> itemResolver = null)
    {
        ResetStoveState();

        if (savedBurners != null)
        {
            for (int i = 0; i < savedBurners.Count; i++)
            {
                var sb = savedBurners[i];
                if (sb == null || sb.slotIndex < 0 || sb.slotIndex >= MaxCookingSlots) continue;

                var slot = cookingSlots[sb.slotIndex];
                if (slot == null) continue;

                KitchenRecipe matchedRecipe = ResolveRecipe(sb.recipeName, sb.outputItemId);
                ItemData fallbackOut = matchedRecipe != null ? matchedRecipe.output : null;
                ItemData outItem = !string.IsNullOrEmpty(sb.outputItemId)
                    ? (itemResolver != null ? itemResolver(sb.outputItemId) : fallbackOut)
                    : fallbackOut;

                if (sb.state == (int)CookingState.Completed && outItem != null && sb.outputQuantity > 0)
                {
                    slot.state = CookingState.Completed;
                    slot.activeRecipe = matchedRecipe;
                    slot.outputSlot.item = outItem;
                    slot.outputSlot.quantity = sb.outputQuantity;

                    if (cookedOutputSlot.IsEmpty)
                    {
                        cookedOutputSlot.item = outItem;
                        cookedOutputSlot.quantity = sb.outputQuantity;
                    }

                    OnSlotOutputChanged?.Invoke(slot.slotIndex, outItem, sb.outputQuantity);
                    OnCookedOutputChanged?.Invoke(cookedOutputSlot.item, cookedOutputSlot.quantity);
                }
                else if (sb.state == (int)CookingState.Cooking && matchedRecipe != null)
                {
                    if (slot.coroutine != null)
                    {
                        StopCoroutine(slot.coroutine);
                        slot.coroutine = null;
                    }

                    float duration = sb.totalDuration > 0f ? sb.totalDuration : Mathf.Max(1f, matchedRecipe.processTime);
                    float remaining = Mathf.Clamp(sb.remainingTime, 0.1f, duration);
                    float initialElapsed = Mathf.Max(0f, duration - remaining);

                    InventoryComponent playerInv = null;
                    IPlayerContext playerCtx = ServiceLocator.Resolve<IPlayerContext>();
                    if (playerCtx != null && playerCtx.Transform != null)
                    {
                        playerInv = playerCtx.Transform.GetComponent<InventoryComponent>();
                    }

                    slot.state = CookingState.Cooking;
                    slot.activeRecipe = matchedRecipe;
                    slot.activeInventory = playerInv;
                    slot.totalDuration = duration;
                    slot.remainingTime = remaining;

                    // Re-seed escrow metadata so cancelling a loaded cooking burner refunds ingredients and water cleanly.
                    slot.escrowContainer.Clear();
                    if (matchedRecipe.WaterLitersRequired > 0f)
                    {
                        slot.escrowContainer.HoldWater(matchedRecipe.WaterLitersRequired);
                    }
                    if (matchedRecipe.ingredients != null)
                    {
                        for (int ingIdx = 0; ingIdx < matchedRecipe.ingredients.Count; ingIdx++)
                        {
                            var ing = matchedRecipe.ingredients[ingIdx];
                            if (ing != null && ing.item != null && ing.quantity > 0)
                            {
                                slot.escrowContainer.HoldIngredient(ing.item, ing.quantity);
                            }
                        }
                    }

                    OnSlotCookingStarted?.Invoke(slot.slotIndex, matchedRecipe, duration);
                    slot.coroutine = StartCoroutine(SlotCookingTimerRoutine(slot, matchedRecipe, playerInv, duration, initialElapsed));
                }
            }
        }

        if (ActiveCookingCount > 0)
        {
            PlayCookingFeedback();
        }

        OnCookingStateChanged?.Invoke(CurrentState);

        if (stoveUI != null)
        {
            stoveUI.UpdateAllBurnerCards();
            stoveUI.UpdateCookedSlotUI();
        }
    }

    private KitchenRecipe ResolveRecipe(string recipeName, string outputItemId)
    {
        if (recipes == null) return null;

        for (int i = 0; i < recipes.Length; i++)
        {
            var r = recipes[i];
            if (r == null) continue;

            if (!string.IsNullOrEmpty(recipeName) &&
                (string.Equals(r.recipeName, recipeName, StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(r.name, recipeName, StringComparison.OrdinalIgnoreCase)))
            {
                return r;
            }
        }

        if (!string.IsNullOrEmpty(outputItemId))
        {
            for (int i = 0; i < recipes.Length; i++)
            {
                var r = recipes[i];
                if (r != null && r.output != null &&
                    (string.Equals(r.output.itemId, outputItemId, StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(r.output.name, outputItemId, StringComparison.OrdinalIgnoreCase)))
                {
                    return r;
                }
            }
        }

        return null;
    }

    #endregion
}
