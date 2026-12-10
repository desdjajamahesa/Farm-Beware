using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using FarmBeware.Core.Runtime;
using FeaturesKitchen.Core;

/// <summary>
/// Thin UI adapter for Kitchen Sink washing and water bottle refill controls.
/// Delegates validation, slot math, and view formatting to <see cref="SinkWashTransactionHelper"/>,
/// and resolves runtime dependencies via <see cref="ServiceLocator"/> sub-interfaces.
/// </summary>
public partial class SinkManager : MonoBehaviour
{
    [Header("Processor Reference")]
    [Tooltip("KitchenSinkInteractable that owns washing logic and slots.")]
    [SerializeField] private KitchenSinkInteractable processor;

    [Header("UI References")]
    [SerializeField] private Image inputSlotImage;
    [SerializeField] private Image outputSlotImage;
    [SerializeField] private Image progressFillImage;
    [SerializeField] private TextMeshProUGUI statusText;
    [SerializeField] private TextMeshProUGUI inputCountText;
    [SerializeField] private TextMeshProUGUI outputCountText;
    [SerializeField] private TextMeshProUGUI percentText;
    [SerializeField] private TextMeshProUGUI timeText;

    [Header("Slot Parent Transforms (Anti-Inspector Bug)")]
    [Tooltip("Parent transform for InputSlot. Auto-resolves child Image/TMP if missing.")]
    [SerializeField] private Transform inputSlotUI;
    [Tooltip("Parent transform for OutputSlot. Auto-resolves child Image/TMP if missing.")]
    [SerializeField] private Transform outputSlotUI;

    [Header("Player Inventory Grid")]
    [Tooltip("Parent transform for player inventory slot UIs.")]
    [SerializeField] private Transform playerInventoryGrid;

    [Header("Close Button")]
    [Tooltip("Close button on TopBar.")]
    [SerializeField] private Button closeButton;

    [Header("Item Description")]
    [Tooltip("TMP text for item description at bottom of LeftContent.")]
    [SerializeField] private TextMeshProUGUI itemDescriptionText;

    [Header("Refill Water Bottle")]
    [SerializeField] private Button refillWaterButton;
    [SerializeField] private TextMeshProUGUI refillWaterButtonText;

    private InventoryComponent playerInventory;
    private readonly List<GameObject> spawnedSlots = new List<GameObject>();
    private bool wasWashing = false;
    private Image _refillButtonImage;

    // Cached lazy DIP bindings (cleared on disable/destroy)
    private IPlayerInputLockService _playerInputLock;
    private IPlayerActionFeedback _playerActionFeedback;
    private IWaterService _waterService;

    private static readonly Color ToneIdleColor = new Color(0.12f, 0.42f, 0.65f, 1f);
    private static readonly Color ToneReadyColor = new Color(0.12f, 0.70f, 0.35f, 1f);
    private static readonly Color ToneRefillingColor = new Color(0.85f, 0.45f, 0.15f, 1f);
    private static readonly Color ToneExhaustedColor = new Color(0.35f, 0.35f, 0.40f, 1f);

    private void Awake()
    {
        ApplyWoodenBoardTheme();
        if (closeButton != null)
        {
            closeButton.onClick.RemoveAllListeners();
            closeButton.onClick.AddListener(ClosePanel);
        }
        BindRefillWaterButtonListener();
    }

    private void Start()
    {
        ApplyWoodenBoardTheme();
        ResolveProcessor();
        ResolveSlotChildBindings();
        if (percentText == null) percentText = ResolveNamedTmp("MiddleContent/ProgressSection/ProgressInfo/PercentText", "PercentText");
        if (timeText == null) timeText = ResolveNamedTmp("MiddleContent/ProgressSection/ProgressInfo/TimeText", "TimeText");
        EnsureRefillWaterButton();
    }

    private void OnEnable()
    {
        ApplyWoodenBoardTheme();
        EnsurePlayerInventoryRef();

        if (playerInventory != null)
        {
            playerInventory.OnInventoryChanged -= OnPlayerInventoryChanged;
            playerInventory.OnInventoryChanged += OnPlayerInventoryChanged;
        }

        var handlers = gameObject.GetComponentsInChildren<SinkDragDropHandler>(true);
        for (int i = 0; i < handlers.Length; i++)
        {
            if (handlers[i] != null && handlers[i].sinkManager == null)
            {
                handlers[i].sinkManager = this;
            }
        }

        PopulatePlayerInventory();
        SyncToProcessor();
        InventoryManagerUI.SinkTransferInputHandler = TransferToInputSlot;
    }

    private void OnDisable()
    {
        if (playerInventory != null)
        {
            playerInventory.OnInventoryChanged -= OnPlayerInventoryChanged;
        }
        ClearSpawnedSlots();
        if (InventoryManagerUI.SinkTransferInputHandler == TransferToInputSlot)
        {
            InventoryManagerUI.SinkTransferInputHandler = null;
        }
        ClearCachedServices();
    }

    private void OnDestroy()
    {
        if (playerInventory != null)
        {
            playerInventory.OnInventoryChanged -= OnPlayerInventoryChanged;
        }
        ClearCachedServices();
    }

    private void Update()
    {
        if (processor == null) return;

        if (processor.IsRefillingWater || processor.IsBottleReadyToCollect)
        {
            UpdateRefillButtonState();
        }

        bool currentlyWashing = processor.IsWashing;
        if (currentlyWashing)
        {
            SyncProgressUI();
        }
        else if (wasWashing)
        {
            SyncProgressUI();
            RefreshSlotVisuals();
        }
        wasWashing = currentlyWashing;
    }

    public void SetPlayerInventory(InventoryComponent inv)
    {
        if (inv == null) return;
        playerInventory = inv;
        playerInventory.HasHotbar = true;
    }

    public void EnsurePlayerInventoryRef()
    {
        if (playerInventory != null)
        {
            playerInventory.HasHotbar = true;
            return;
        }

        var invUi = ResolveInventoryManagerUI();
        if (invUi != null && invUi.playerInventory != null)
        {
            playerInventory = invUi.playerInventory;
            playerInventory.HasHotbar = true;
            return;
        }

        IPlayerActionFeedback feedback = ResolveService(ref _playerActionFeedback);
        if (feedback != null)
        {
            playerInventory = feedback.GetPlayerComponent<InventoryComponent>();
            if (playerInventory != null) playerInventory.HasHotbar = true;
            return;
        }

        GameObject playerObj = GameObject.Find("Player");
        if (playerObj != null && playerObj.TryGetComponent(out playerInventory))
        {
            playerInventory.HasHotbar = true;
        }
    }

    private void OnPlayerInventoryChanged() => PopulatePlayerInventory();

    /// <summary>
    /// Closes Panel_Sink without interrupting active washing on KitchenSinkInteractable.
    /// </summary>
    public void ClosePanel()
    {
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;

        ResolveService(ref _playerInputLock)?.RemoveInputLock("KitchenSinkUI");
        gameObject.SetActive(false);
    }

    /// <summary>
    /// Synchronizes slot visuals, wash progress, and water refill controls with the processor.
    /// </summary>
    public void SyncToProcessor()
    {
        RefreshSlotVisuals();
        SyncProgressUI();
        EnsureRefillWaterButton();
        UpdateRefillButtonState();
    }

    private void BindRefillWaterButtonListener()
    {
        if (refillWaterButton == null) return;
        if (_refillButtonImage == null) refillWaterButton.TryGetComponent(out _refillButtonImage);
        if (refillWaterButtonText == null) refillWaterButtonText = refillWaterButton.GetComponentInChildren<TextMeshProUGUI>(true);

        refillWaterButton.onClick.RemoveListener(OnRefillWaterClicked);
        refillWaterButton.onClick.AddListener(OnRefillWaterClicked);
    }

    public void OnRefillWaterClicked()
    {
        EnsurePlayerInventoryRef();
        KitchenSinkInteractable proc = ResolveProcessor();
        if (proc == null) return;

        if (proc.IsBottleReadyToCollect)
        {
            proc.CollectFilledBottle(playerInventory);
        }
        else if (proc.IsRefillingWater)
        {
            proc.CancelRefillingWater(playerInventory);
        }
        else
        {
            proc.StartRefillingWater(playerInventory);
        }

        PopulatePlayerInventory();
        UpdateRefillButtonState();
    }

    public void UpdateRefillButtonState()
    {
        if (refillWaterButtonText == null) return;
        KitchenSinkInteractable proc = ResolveProcessor();
        IWaterService bottle = ResolveWaterService();

        SinkRefillButtonViewState view = SinkWashTransactionHelper.EvaluateRefillButtonView(
            proc != null && proc.IsBottleReadyToCollect,
            proc != null && proc.IsRefillingWater,
            proc != null ? proc.RefillWaterDuration : 30f,
            proc != null ? proc.RefillWaterProgress : 0f,
            bottle != null ? bottle.CurrentWater : 4f,
            bottle != null ? bottle.MaxWater : 4f,
            proc != null ? proc.RemainingBottleRefillsToday : 2,
            proc != null ? proc.MaxBottleRefillsPerDay : 2);

        refillWaterButtonText.text = view.ButtonText;
        if (refillWaterButton != null) refillWaterButton.interactable = view.Interactable;
        if (_refillButtonImage != null) _refillButtonImage.color = ResolveToneColor(view.Tone);
        if (view.HasStatusOverride) UpdateStatus(view.StatusText);
    }

    private void SyncProgressUI()
    {
        if (processor == null) return;

        InventorySlot input = processor.InputSlot;
        InventorySlot output = processor.OutputSlot;
        bool hasInput = input != null && !input.IsEmpty;
        bool hasOutput = output != null && !output.IsEmpty;
        bool outputFull = hasOutput && output.item != null && output.quantity >= output.item.maxStack;

        SinkProgressViewState view = SinkWashTransactionHelper.EvaluateWashProgressView(
            processor.IsWashing,
            processor.WashProgress,
            processor.WashDurationPerItem,
            hasInput,
            hasOutput,
            outputFull);

        if (progressFillImage != null) progressFillImage.fillAmount = view.FillAmount;
        if (percentText != null) percentText.text = view.PercentText;
        if (timeText != null) timeText.text = view.TimeText;
        UpdateStatus(view.StatusText);
    }

    public void PopulatePlayerInventory()
    {
        ClearSpawnedSlots();

        if (playerInventoryGrid != null)
        {
            for (int i = playerInventoryGrid.childCount - 1; i >= 0; i--)
            {
                GameObject child = playerInventoryGrid.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(child);
                else DestroyImmediate(child);
            }
        }

        if (playerInventoryGrid == null || playerInventory == null || playerInventory.slots == null) return;

        for (int i = 0; i < playerInventory.slots.Count; i++)
        {
            CreateSlotUI(playerInventory.slots[i], i);
        }
    }

    private void ClearSpawnedSlots()
    {
        for (int i = 0; i < spawnedSlots.Count; i++)
        {
            GameObject go = spawnedSlots[i];
            if (go == null) continue;
            if (Application.isPlaying) Destroy(go);
            else DestroyImmediate(go);
        }
        spawnedSlots.Clear();
    }

    public bool IsDirty(ItemData item) => item != null && item.isDirty;

    public InventorySlot GetPlayerSlot(int index)
    {
        if (playerInventory == null || playerInventory.slots == null || index < 0 || index >= playerInventory.slots.Count)
            return null;
        return playerInventory.slots[index];
    }

    public InventorySlot GetOutputSlot() => processor != null ? processor.OutputSlot : null;
    public InventorySlot GetInputSlot() => processor != null ? processor.InputSlot : null;

    public void SwapPlayerSlots(int indexA, int indexB)
    {
        if (indexA == indexB || playerInventory == null || playerInventory.slots == null) return;
        if (indexA < 0 || indexA >= playerInventory.slots.Count) return;
        if (indexB < 0 || indexB >= playerInventory.slots.Count) return;

        InventorySlot slotA = playerInventory.slots[indexA];
        InventorySlot slotB = playerInventory.slots[indexB];
        bool sameItem = !slotA.IsEmpty && !slotB.IsEmpty && slotA.item == slotB.item;
        int maxStackB = slotB.item != null ? slotB.item.maxStack : 1;

        SinkWashTransactionHelper.ComputeSlotSwapOrMerge(
            slotA.IsEmpty,
            slotB.IsEmpty,
            sameItem,
            slotA.quantity,
            slotB.quantity,
            maxStackB,
            out int newQtyA,
            out int newQtyB,
            out bool swapped);

        if (swapped)
        {
            ItemData itemA = slotA.item;
            slotA.item = slotB.item;
            slotB.item = itemA;
        }

        slotA.quantity = newQtyA;
        if (slotA.quantity <= 0) slotA.item = null;
        slotB.quantity = newQtyB;
        if (slotB.quantity <= 0) slotB.item = null;

        PopulatePlayerInventory();
        RefreshSlotVisuals();
    }

    public void OnOutputSlotClicked() => TransferFromOutputToPlayer();

    /// <summary>
    /// Transfers dirty items (or redirects water bottle) from player inventory into sink inputSlot.
    /// </summary>
    public bool TransferToInputSlot(int playerSlotIndex)
    {
        EnsurePlayerInventoryRef();
        KitchenSinkInteractable proc = ResolveProcessor();
        if (proc == null || playerInventory == null || playerInventory.slots == null) return false;
        if (playerSlotIndex < 0 || playerSlotIndex >= playerInventory.slots.Count) return false;

        InventorySlot playerSlot = playerInventory.slots[playerSlotIndex];
        InventorySlot inputSlot = proc.InputSlot;
        if (playerSlot == null || inputSlot == null || playerSlot.item == null) return false;

        ItemData itemToMove = playerSlot.item;
        SinkTransferOutcome outcome = SinkWashTransactionHelper.EvaluateTransferToInput(
            itemToMove.itemId,
            itemToMove.isDirty,
            playerSlot.quantity,
            inputSlot.IsEmpty,
            inputSlot.item == itemToMove,
            inputSlot.quantity,
            itemToMove.maxStack,
            out int moveAmount,
            out string statusMsg);

        if (outcome == SinkTransferOutcome.RedirectToWaterRefill)
        {
            bool started = proc.StartRefillingWater(playerInventory);
            PopulatePlayerInventory();
            UpdateRefillButtonState();
            return started;
        }

        if (moveAmount <= 0)
        {
            if (!string.IsNullOrEmpty(statusMsg)) UpdateStatus(statusMsg);
            return false;
        }

        if (inputSlot.IsEmpty)
        {
            inputSlot.item = itemToMove;
            inputSlot.quantity = moveAmount;
        }
        else
        {
            inputSlot.quantity += moveAmount;
        }

        playerInventory.RemoveFromSlot(playerSlotIndex, moveAmount);
        PopulatePlayerInventory();
        RefreshSlotVisuals();
        proc.StartWashing();
        SyncProgressUI();
        return true;
    }

    /// <summary>
    /// Transfers clean items from processor outputSlot to player inventory.
    /// </summary>
    public bool TransferFromOutputToPlayer(int targetSlotIndex = -1)
    {
        if (processor == null) return false;
        return TransferStationSlotToPlayer(
            processor.OutputSlot,
            targetSlotIndex,
            stopWashingFirst: false,
            resumeWashingAfter: true,
            fullMessage: "Inventory is full!",
            successMessage: "Clean items moved to inventory");
    }

    /// <summary>
    /// Cancels washing and returns ALL dirty items from processor inputSlot to player inventory.
    /// </summary>
    public bool TransferFromInputToPlayer(int targetSlotIndex = -1)
    {
        if (processor == null) return false;
        return TransferStationSlotToPlayer(
            processor.InputSlot,
            targetSlotIndex,
            stopWashingFirst: true,
            resumeWashingAfter: false,
            fullMessage: "Inventory is full! Cannot return item.",
            successMessage: "Dirty items returned to inventory");
    }

    private bool TransferStationSlotToPlayer(
        InventorySlot sourceSlot,
        int targetSlotIndex,
        bool stopWashingFirst,
        bool resumeWashingAfter,
        string fullMessage,
        string successMessage)
    {
        if (processor == null || playerInventory == null || sourceSlot == null || sourceSlot.IsEmpty || sourceSlot.quantity <= 0)
            return false;

        if (stopWashingFirst) processor.StopWashing();

        ItemData itemToMove = sourceSlot.item;
        int qty = sourceSlot.quantity;

        if (targetSlotIndex >= 0 && playerInventory.slots != null && targetSlotIndex < playerInventory.slots.Count)
        {
            InventorySlot targetSlot = playerInventory.slots[targetSlotIndex];
            if (targetSlot != null)
            {
                int deposit = SinkWashTransactionHelper.CalculateTargetSlotDeposit(
                    targetSlot.IsEmpty,
                    targetSlot.item == itemToMove,
                    targetSlot.quantity,
                    itemToMove.maxStack,
                    qty);

                if (deposit > 0)
                {
                    targetSlot.item = itemToMove;
                    targetSlot.quantity += deposit;
                    qty -= deposit;
                }
            }
        }

        if (qty > 0)
        {
            playerInventory.HasHotbar = true;
            int added = playerInventory.AddItemAmount(itemToMove, qty);
            if (added <= 0)
            {
                UpdateStatus(fullMessage);
                return false;
            }
            sourceSlot.quantity -= added;
            if (sourceSlot.quantity <= 0)
            {
                sourceSlot.item = null;
                sourceSlot.quantity = 0;
            }
        }
        else
        {
            sourceSlot.item = null;
            sourceSlot.quantity = 0;
        }

        PopulatePlayerInventory();
        RefreshSlotVisuals();
        if (resumeWashingAfter) processor.StartWashing();
        SyncProgressUI();
        UpdateStatus(successMessage);
        return true;
    }

    public void RefreshSlotVisuals()
    {
        if (processor == null) return;
        RefreshSingleSlotVisual(inputSlotImage, inputCountText, processor.InputSlot);
        RefreshSingleSlotVisual(outputSlotImage, outputCountText, processor.OutputSlot);
    }

    private void RefreshSingleSlotVisual(Image slotImage, TextMeshProUGUI countText, InventorySlot slot)
    {
        if (slotImage == null) return;

        if (slot == null || slot.IsEmpty || slot.item == null || slot.quantity <= 0)
        {
            ApplySlotSprite(slotImage, null);
            if (countText != null) countText.text = "";
            return;
        }

        ApplySlotSprite(slotImage, slot.item);
        if (countText != null)
        {
            countText.text = slot.quantity > 1 ? slot.quantity.ToString() : "";
        }
    }

    private void ApplySlotSprite(Image targetImage, ItemData item)
    {
        Sprite iconSprite = GetItemSprite(item);
        if (iconSprite != null)
        {
            targetImage.sprite = iconSprite;
            targetImage.color = Color.white;
            targetImage.enabled = true;
            targetImage.preserveAspect = true;
        }
        else
        {
            targetImage.sprite = null;
            targetImage.color = new Color(1f, 1f, 1f, 0f);
            targetImage.enabled = false;
        }
    }

    private static Sprite GetItemSprite(ItemData item)
    {
        if (item == null) return null;
        if (item.itemIcon != null) return item.itemIcon;
        var iconField = item.GetType().GetField("icon");
        return iconField != null ? iconField.GetValue(item) as Sprite : null;
    }

    private void UpdateStatus(string text)
    {
        if (statusText != null) statusText.text = text;
    }

    public void ShowItemDescription(ItemData item)
    {
        if (itemDescriptionText == null) return;

        if (item == null)
        {
            itemDescriptionText.text = "";
            return;
        }

        string name = item.itemName ?? "";
        string desc = item.description ?? "";
        if (SinkWashTransactionHelper.IsWaterBottleId(item.itemId))
        {
            string waterLine = FeaturesKitchen.PlayerWaterBottle.FormatBottleWaterStatusLine();
            itemDescriptionText.text = $"<b>{name}</b>\n{waterLine}\n{desc}";
        }
        else
        {
            itemDescriptionText.text = $"<b>{name}</b>\n{desc}";
        }
    }

    private void ResolveSlotChildBindings()
    {
        if (inputSlotUI != null)
        {
            if (inputSlotImage == null) inputSlotImage = inputSlotUI.Find("ItemIcon")?.GetComponent<Image>();
            if (inputCountText == null) inputCountText = inputSlotUI.Find("Count")?.GetComponent<TextMeshProUGUI>();
        }
        if (outputSlotUI != null)
        {
            if (outputSlotImage == null) outputSlotImage = outputSlotUI.Find("ItemIcon")?.GetComponent<Image>();
            if (outputCountText == null) outputCountText = outputSlotUI.Find("Count")?.GetComponent<TextMeshProUGUI>();
        }
    }

    private TextMeshProUGUI ResolveNamedTmp(string path, string fallbackName)
    {
        Transform direct = transform.Find(path);
        if (direct != null && direct.TryGetComponent(out TextMeshProUGUI found)) return found;

        var tmps = GetComponentsInChildren<TextMeshProUGUI>(true);
        for (int i = 0; i < tmps.Length; i++)
        {
            if (tmps[i].gameObject.name == fallbackName) return tmps[i];
        }
        return null;
    }

    private static Color ResolveToneColor(SinkRefillVisualTone tone)
    {
        if (tone == SinkRefillVisualTone.ReadyToCollect) return ToneReadyColor;
        if (tone == SinkRefillVisualTone.Refilling) return ToneRefillingColor;
        if (tone == SinkRefillVisualTone.QuotaExhausted) return ToneExhaustedColor;
        return ToneIdleColor;
    }

    private static T ResolveService<T>(ref T cached) where T : class
    {
        if (cached != null && (!(cached is Object uObj) || uObj != null))
            return cached;

        ServiceLocator.TryGet(out cached);
        return cached;
    }

    private void ClearCachedServices()
    {
        _playerInputLock = null;
        _playerActionFeedback = null;
        _waterService = null;
    }

    private KitchenSinkInteractable ResolveProcessor()
    {
        if (processor == null)
        {
            processor = KitchenSinkInteractable.Instance;
        }
        if (processor == null)
        {
            processor = FindFirstObjectByType<KitchenSinkInteractable>();
        }
        return processor;
    }

    private IWaterService ResolveWaterService()
    {
        IWaterService svc = ResolveService(ref _waterService);
        return svc != null ? svc : FeaturesKitchen.PlayerWaterBottle.Instance;
    }

    private static InventoryManagerUI ResolveInventoryManagerUI() => InventoryManagerUI.Instance;
}
