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

    private sealed class CachedSinkSlotView
    {
        public GameObject Root;
        public Image IconImg;
        public TextMeshProUGUI QtyTmp;
        public GameObject DirtyBadge;
        public int LastQty = -1;
        public ItemData LastItem;
        public bool LastDirty;
    }

    private readonly List<CachedSinkSlotView> _cachedSlotViews = new List<CachedSinkSlotView>(20);
    private string _lastStatusText;
    private string _lastPercentText;
    private string _lastTimeText;
    private string _lastRefillButtonText;
    private int _lastWashPct = -1;
    private int _lastWashSec = -1;
    private int _lastRefillSec = -1;
    private bool _lastRefillReady;
    private bool _lastRefillActive;
    private bool _lastWasWashing;

    private InventoryComponent playerInventory;
    private readonly List<GameObject> spawnedSlots = new List<GameObject>();
    private bool wasWashing = false;
    private Image _refillButtonImage;

    // Cached lazy DIP bindings (cleared on disable/destroy)
    private CachedServiceRef<IPlayerInputLockService> _playerInputLock;
    private CachedServiceRef<IPlayerActionFeedback> _playerActionFeedback;
    private CachedServiceRef<IWaterService> _waterService;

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

    private void ReleaseSinkModalAndLock(bool stampClosedFrame)
    {
        KitchenSinkInteractable proc = processor != null ? processor : KitchenSinkInteractable.Instance;
        if (proc != null && ModalStackManager.HasInstance && ModalStackManager.Instance != null)
        {
            ModalStackManager.Instance.PopSpecific(proc);
        }
        if (stampClosedFrame)
        {
            UIModalHelper.LastFrameUIPanelClosed = Time.frameCount;
        }
        _playerInputLock.Resolve()?.RemoveInputLock("KitchenSinkUI");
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
        ReleaseSinkModalAndLock(stampClosedFrame: false);
        ClearCachedServices();
    }

    private void OnDestroy()
    {
        if (playerInventory != null)
        {
            playerInventory.OnInventoryChanged -= OnPlayerInventoryChanged;
        }
        if (closeButton != null) closeButton.onClick.RemoveListener(ClosePanel);
        if (refillWaterButton != null) refillWaterButton.onClick.RemoveListener(OnRefillWaterClicked);
        if (InventoryManagerUI.SinkTransferInputHandler == TransferToInputSlot)
        {
            InventoryManagerUI.SinkTransferInputHandler = null;
        }
        ReleaseSinkModalAndLock(stampClosedFrame: false);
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

        IPlayerActionFeedback feedback = _playerActionFeedback.Resolve();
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
        bool wasActive = gameObject.activeSelf;
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;

        ReleaseSinkModalAndLock(stampClosedFrame: wasActive);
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

        bool isReady = proc != null && proc.IsBottleReadyToCollect;
        bool isRefilling = proc != null && proc.IsRefillingWater;
        float refillDur = proc != null ? proc.RefillWaterDuration : 30f;
        float refillProg = proc != null ? proc.RefillWaterProgress : 0f;
        int refillSec = isRefilling ? Mathf.CeilToInt((1f - Mathf.Clamp01(refillProg)) * refillDur) : -1;

        if (_lastRefillActive == isRefilling && _lastRefillReady == isReady && _lastRefillSec == refillSec && _lastRefillButtonText != null && isRefilling)
        {
            return;
        }
        _lastRefillActive = isRefilling;
        _lastRefillReady = isReady;
        _lastRefillSec = refillSec;

        SinkRefillButtonViewState view = SinkWashTransactionHelper.EvaluateRefillButtonView(
            isReady,
            isRefilling,
            refillDur,
            refillProg,
            bottle != null ? bottle.CurrentWater : 4f,
            bottle != null ? bottle.MaxWater : 4f,
            proc != null ? proc.RemainingBottleRefillsToday : 2,
            proc != null ? proc.MaxBottleRefillsPerDay : 2);

        if (_lastRefillButtonText != view.ButtonText)
        {
            _lastRefillButtonText = view.ButtonText;
            refillWaterButtonText.text = view.ButtonText;
        }
        if (refillWaterButton != null) refillWaterButton.interactable = view.Interactable;
        if (_refillButtonImage != null) _refillButtonImage.color = ResolveToneColor(view.Tone);
        if (view.HasStatusOverride) UpdateStatus(view.StatusText);
    }

    private void SyncProgressUI()
    {
        if (processor == null) return;

        bool isWashing = processor.IsWashing;
        float progress = processor.WashProgress;
        float duration = processor.WashDurationPerItem;
        if (progressFillImage != null) progressFillImage.fillAmount = isWashing ? Mathf.Clamp01(progress) : 0f;

        int washPct = isWashing ? Mathf.RoundToInt(Mathf.Clamp01(progress) * 100f) : -1;
        int washSec = isWashing ? Mathf.CeilToInt((1f - Mathf.Clamp01(progress)) * duration) : -1;
        if (isWashing && _lastWasWashing && washPct == _lastWashPct && washSec == _lastWashSec)
        {
            return;
        }
        _lastWasWashing = isWashing;
        _lastWashPct = washPct;
        _lastWashSec = washSec;

        InventorySlot input = processor.InputSlot;
        InventorySlot output = processor.OutputSlot;
        bool hasInput = input != null && !input.IsEmpty;
        bool hasOutput = output != null && !output.IsEmpty;
        bool outputFull = hasOutput && output.item != null && output.quantity >= output.item.maxStack;

        SinkProgressViewState view = SinkWashTransactionHelper.EvaluateWashProgressView(
            isWashing,
            progress,
            duration,
            hasInput,
            hasOutput,
            outputFull);

        if (progressFillImage != null) progressFillImage.fillAmount = view.FillAmount;
        if (percentText != null && _lastPercentText != view.PercentText)
        {
            _lastPercentText = view.PercentText;
            percentText.text = view.PercentText;
        }
        if (timeText != null && _lastTimeText != view.TimeText)
        {
            _lastTimeText = view.TimeText;
            timeText.text = view.TimeText;
        }
        UpdateStatus(view.StatusText);
    }

    public void PopulatePlayerInventory()
    {
        if (playerInventoryGrid == null || playerInventory == null || playerInventory.slots == null)
        {
            ClearSpawnedSlots();
            return;
        }

        int count = playerInventory.slots.Count;
        // Rebuild pool only if slot count changed or pool was invalidated externally
        if (_cachedSlotViews.Count != count || (_cachedSlotViews.Count > 0 && _cachedSlotViews[0].Root == null))
        {
            ClearSpawnedSlots();
            if (playerInventoryGrid != null) RuntimeUnityHelpers.ClearChildren(playerInventoryGrid);
            for (int i = 0; i < count; i++)
            {
                CreateSlotUI(playerInventory.slots[i], i);
            }
            return;
        }

        for (int i = 0; i < count; i++)
        {
            UpdateSlotUI(_cachedSlotViews[i], playerInventory.slots[i]);
        }
    }

    private void ClearSpawnedSlots()
    {
        for (int i = 0; i < spawnedSlots.Count; i++)
        {
            GameObject go = spawnedSlots[i];
            if (go == null) continue;
            RuntimeUnityHelpers.SafeDestroy(go);
        }
        spawnedSlots.Clear();
        _cachedSlotViews.Clear();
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
        int maxStackB = slotB.item != null ? InventoryComponent.GetMaxStackLimit(slotB.item) : 1;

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

        int depositedToTarget = 0;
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
                    depositedToTarget = deposit;
                    qty -= deposit;
                }
            }
        }

        int addedToBag = 0;
        if (qty > 0)
        {
            playerInventory.HasHotbar = true;
            addedToBag = playerInventory.AddItemAmount(itemToMove, qty);
        }

        int totalMoved = depositedToTarget + Mathf.Max(0, addedToBag);
        if (totalMoved <= 0)
        {
            UpdateStatus(fullMessage);
            return false;
        }

        sourceSlot.quantity -= totalMoved;
        if (sourceSlot.quantity <= 0)
        {
            sourceSlot.item = null;
            sourceSlot.quantity = 0;
        }

        if (depositedToTarget > 0)
        {
            playerInventory.OnInventoryChanged?.Invoke();
        }

        PopulatePlayerInventory();
        RefreshSlotVisuals();
        if (qty > 0 && addedToBag <= 0)
        {
            SyncProgressUI();
            UpdateStatus(fullMessage);
            return false;
        }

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
        return item != null ? item.itemIcon : null;
    }

    private void UpdateStatus(string text)
    {
        if (statusText != null && _lastStatusText != text)
        {
            _lastStatusText = text;
            statusText.text = text;
        }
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
            if (inputSlotImage == null)
            {
                Transform iconT = inputSlotUI.Find("ItemIcon");
                if (iconT != null) inputSlotImage = iconT.GetComponent<Image>();
            }
            if (inputCountText == null)
            {
                Transform countT = inputSlotUI.Find("Count");
                if (countT != null) inputCountText = countT.GetComponent<TextMeshProUGUI>();
            }
        }
        if (outputSlotUI != null)
        {
            if (outputSlotImage == null)
            {
                Transform iconT = outputSlotUI.Find("ItemIcon");
                if (iconT != null) outputSlotImage = iconT.GetComponent<Image>();
            }
            if (outputCountText == null)
            {
                Transform countT = outputSlotUI.Find("Count");
                if (countT != null) outputCountText = countT.GetComponent<TextMeshProUGUI>();
            }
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

    private void ClearCachedServices()
    {
        _playerInputLock.Clear();
        _playerActionFeedback.Clear();
        _waterService.Clear();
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
        IWaterService svc = _waterService.Resolve();
        return svc != null ? svc : FeaturesKitchen.PlayerWaterBottle.Instance;
    }

    private static InventoryManagerUI ResolveInventoryManagerUI() => InventoryManagerUI.Instance;
}
