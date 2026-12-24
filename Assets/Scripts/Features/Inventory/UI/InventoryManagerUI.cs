using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;
using FarmBeware.Core.Runtime;

public class InventoryManagerUI : MonoBehaviour, IModalWindow
{
    bool IModalWindow.IsOpen => IsOwnPanelOpen;

    private bool IsOwnPanelOpen =>
        isPlayerOpen ||
        (playerPanel != null && playerPanel.activeSelf) ||
        (storagePanel != null && storagePanel.activeSelf) ||
        (refrigeratorPanel != null && refrigeratorPanel.activeSelf) ||
        (trophyPanel != null && trophyPanel.activeSelf) ||
        isTrophyCabinetMode;

    private static InventoryManagerUI _instance;
    public static bool HasInstance => _instance != null;
    public static InventoryManagerUI Instance
    {
        get
        {
            if (_instance == null)
            {
                _instance = Object.FindFirstObjectByType<InventoryManagerUI>();
            }
            return _instance;
        }
        private set { _instance = value; }
    }

    [Header("Data Inventori")]
    public InventoryComponent playerInventory;

    // RIGHT panel display (storage panel). In Trophy Cabinet mode, this is the Rack Inventory.
    [FormerlySerializedAs("currentChestInventory")]
    public InventoryComponent currentStorageInventory;

    [Header("Auto-Close Storage")]
    // Increased so the storage panel stays open when the player stands in front of
    // the Cabinet (player -> Cabinet distance is now ~6.6 units).
    public float maxInteractDistance = 7f;

    private Transform playerTransform;

    [Header("Referensi UI")]
    public InventorySlotUI slotPrefab;
    public RectTransform playerSlotsContainer;

    [FormerlySerializedAs("chestSlotsContainer")]
    public RectTransform storageSlotsContainer;
    public GameObject playerPanel;

    [FormerlySerializedAs("chestPanel")]
    public GameObject storagePanel;
    public Transform playerHotbarContainer;
    public RectTransform playerViewport;

    [Header("Modular Storage Panels")]
    public GameObject refrigeratorPanel;
    public GameObject trophyPanel;

    [Header("Modular Storage Slot Containers")]
    [SerializeField] private RectTransform refrigeratorSlotsContainer;
    [SerializeField] private RectTransform trophySlotsContainer;
    [Header("Item Details Toggle")]
    public GameObject itemDetailsContainer;

    [Header("Character Sheet (Tab 3-Column UI)")]
    public GameObject characterSheetRoot;
    public GameObject playerStatsPanel;
    public GameObject equipmentPanel;
    public Vector2 defaultPlayerPanelPos = new Vector2(120f, 0f);
    public Vector2 characterSheetPlayerPanelPos = new Vector2(505f, 0f);

    [Header("Panel Titles")]
    public Text leftPanelTitle;
    public Text rightPanelTitle;

    [Header("Item Details (Player Panel)")]
    public Image detailItemIcon;
    public Text detailItemName;
    public Text detailItemDesc;

    private readonly List<InventorySlotUI> playerSlotUIs = new List<InventorySlotUI>();
    private readonly List<InventorySlotUI> storageSlotUIs = new List<InventorySlotUI>();
    private readonly List<InventorySlotUI> refrigeratorSlotUIs = new List<InventorySlotUI>();
    private readonly List<InventorySlotUI> trophySlotUIs = new List<InventorySlotUI>();
    private bool isPlayerOpen;

    // Inventory actually rendered in the LEFT panel (default = Player).
    private InventoryComponent displayLeftInventory;

    // Special mode: interacting with Cabinet -> left = Cabinet Inventory, right = Rack Inventory.
    private bool isTrophyCabinetMode;
    private InventoryComponent cabinetInventory; // left panel during trophy mode (for unsubscribing)
    private int frameInventoryOpened = -1;
    private ItemData _currentDetailItem;
    private IWaterService _subscribedWaterService;

    void Awake()
    {
        Instance = this;

        if (playerInventory == null)
        {
            var player = ServiceLocator.Resolve<IPlayerContext>();
            if (player != null)
                playerInventory = player.GetPlayerComponent<InventoryComponent>();

            if (playerInventory == null)
                playerInventory = GetComponent<InventoryComponent>();
        }

        displayLeftInventory = playerInventory;

        if (playerPanel != null)
        {
            var rt = playerPanel.GetComponent<RectTransform>();
            if (rt != null) defaultPlayerPanelPos = rt.anchoredPosition;
        }

        // Hide all UI initially + lock cursor for game action.
        CloseAllUI();
    }

    /// <summary>
    /// Recursively finds a child Transform by name in the hierarchy.
    /// Unity's Transform.Find only searches direct children, so this provides recursive search.
    /// </summary>
    private Transform FindDeepChild(Transform parent, string name)
    {
        if (parent == null) return null;
        
        // Check direct children first
        for (int i = 0; i < parent.childCount; i++)
        {
            Transform child = parent.GetChild(i);
            if (child.name == name)
                return child;
            
            // Recursively search deeper
            Transform result = FindDeepChild(child, name);
            if (result != null)
                return result;
        }
        return null;
    }

    void Start()
    {
        if (playerInventory == null)
        {
            var player = ServiceLocator.Resolve<IPlayerContext>();
            if (player != null)
                playerInventory = player.GetPlayerComponent<InventoryComponent>();

            if (playerInventory == null)
                playerInventory = GetComponent<InventoryComponent>();
        }

        if (playerInventory != null)
        {
            playerInventory.HasHotbar = true;
            playerInventory.OnInventoryChanged += OnInventoryChanged;
            playerInventory.OnHotbarSelected += OnHotbarSelected;
            playerTransform = playerInventory.transform;

            // Ensure player inventory slots list is allocated without wiping existing items
            playerInventory.EnsureSlotsAllocated();
        }

        // Ensure hotbar is visible at start only when allowed by game phase
        if (playerHotbarContainer != null)
            playerHotbarContainer.gameObject.SetActive(ShouldHotbarBeVisible());

        // Dynamic listeners for game phase & cutscene state changes
        if (ServiceLocator.TryResolve<ITimeService>(out var timeService) && timeService != null)
        {
            timeService.OnDayChanged += HandleDayChangedForHotbar;
        }

        if (ServiceLocator.TryResolve<ICutsceneService>(out var cutsceneService) && cutsceneService != null)
        {
            cutsceneService.OnCutsceneEnded += HandleCutsceneEndedForHotbar;
        }

        displayLeftInventory = playerInventory;
        BuildPlayerSlots();
        BuildSlots(storageSlotsContainer, storageSlotUIs, null);
        UpdateUI();

        // Show initial highlight on hotbar slot 0.
        if (playerInventory != null)
            playerInventory.SelectHotbarSlot(0);
    }


    private void HandleDayChangedForHotbar(int day)
    {
        if (playerHotbarContainer != null)
            playerHotbarContainer.gameObject.SetActive(ShouldHotbarBeVisible());
    }

    private void HandleCutsceneEndedForHotbar()
    {
        if (playerHotbarContainer != null)
            playerHotbarContainer.gameObject.SetActive(ShouldHotbarBeVisible());
    }

    /// <summary>
    /// Evaluates whether the player hotbar HUD should be visible based on cutscene, day phase, and modal states.
    /// Strictly suppressed during active cutscenes and throughout Day 0.
    /// </summary>
    public bool ShouldHotbarBeVisible()
    {
        // 1. Suppress if opening or timeline cutscene is playing
        if (ServiceLocator.TryResolve<ICutsceneService>(out var cutsceneService) && cutsceneService != null)
        {
            if (cutsceneService.IsCutscenePlaying) return false;
        }

        // 2. Suppress on Day 0 (homestead arrival)
        if (ServiceLocator.TryResolve<ITimeService>(out var timeService) && timeService != null)
        {
            if (timeService.CurrentDay == 0) return false;
        }

        // 3. Suppress during special exclusive modes
        if (isTrophyCabinetMode) return false;

        return true;
    }

    /// <summary>
    /// Returns true if any inventory, storage, refrigerator, trophy, or kitchen sink panel is open.
    /// </summary>
    public bool IsAnyInventoryUIRelatedOpen()
    {
        return isPlayerOpen ||
               (playerPanel != null && playerPanel.activeSelf) ||
               (storagePanel != null && storagePanel.activeSelf) ||
               (refrigeratorPanel != null && refrigeratorPanel.activeSelf) ||
               (trophyPanel != null && trophyPanel.activeSelf) ||
               isTrophyCabinetMode ||
               IsKitchenSinkOpen();
    }

    public static System.Func<bool> IsSinkOpenCheck;
    public static System.Func<int, bool> SinkTransferInputHandler;

    public bool IsKitchenSinkOpen()
    {
        return IsSinkOpenCheck != null && IsSinkOpenCheck();
    }

    void Update()
    {
        // Auto-close storage when the player moves away (anchor = storage / rack).
        Transform anchor = currentStorageInventory != null ? currentStorageInventory.transform : null;
        if (storagePanel != null && storagePanel.activeSelf && anchor != null)
        {
            if (playerTransform == null)
                return;

            float distance = Vector3.Distance(playerTransform.position, anchor.position);
            if (distance > maxInteractDistance)
                CloseAllUI();
        }

        // Auto-close trophy cabinet if too far from anchor
        if (isTrophyCabinetMode && currentStorageInventory != null)
        {
            if (playerTransform == null) return;
            float distance = Vector3.Distance(playerTransform.position, currentStorageInventory.transform.position);
            if (distance > maxInteractDistance)
                CloseAllUI();
        }

        // TAB / I key closes player inventory if open (ESC is centralized in ModalStackManager)
        if (Keyboard.current != null && (Keyboard.current.tabKey.wasPressedThisFrame || Keyboard.current.iKey.wasPressedThisFrame))
        {
            if (Time.frameCount != frameInventoryOpened && Time.frameCount != UIModalHelper.LastFrameUIPanelClosed && IsOwnPanelOpen)
            {
                CloseAllUI();
            }
        }
    }

    private void ReleaseModalStateOnTeardown()
    {
        if (IsOwnPanelOpen)
        {
            isPlayerOpen = false;
            isTrophyCabinetMode = false;
            if (playerPanel != null) playerPanel.SetActive(false);
            if (storagePanel != null) storagePanel.SetActive(false);
            if (refrigeratorPanel != null) refrigeratorPanel.SetActive(false);
            if (trophyPanel != null) trophyPanel.SetActive(false);
            if (characterSheetRoot != null) characterSheetRoot.SetActive(false);
            if (playerStatsPanel != null) playerStatsPanel.SetActive(false);
            if (equipmentPanel != null) equipmentPanel.SetActive(false);
        }
        UnsubscribeRight();
        UnsubscribeCabinet();
        if (ModalStackManager.HasInstance && ModalStackManager.Instance != null)
        {
            ModalStackManager.Instance.PopSpecific(this);
        }
        ServiceLocator.Resolve<IPlayerContext>()?.RemoveInputLock("InventoryUI");
        UIModalHelper.SyncTimeScale();
    }

    private void OnDisable()
    {
        ReleaseModalStateOnTeardown();
    }

    void OnDestroy()
    {
        ReleaseModalStateOnTeardown();
        if (ServiceLocator.TryResolve<ITimeService>(out var timeService) && timeService != null)
        {
            timeService.OnDayChanged -= HandleDayChangedForHotbar;
        }

        if (ServiceLocator.TryResolve<ICutsceneService>(out var cutsceneService) && cutsceneService != null)
        {
            cutsceneService.OnCutsceneEnded -= HandleCutsceneEndedForHotbar;
        }

        if (playerInventory != null)
        {
            playerInventory.OnInventoryChanged -= OnInventoryChanged;
            playerInventory.OnHotbarSelected -= OnHotbarSelected;
        }
        if (_subscribedWaterService != null)
        {
            _subscribedWaterService.OnWaterChanged -= HandleWaterBottleChanged;
            _subscribedWaterService = null;
        }
        UnsubscribeRight();
        UnsubscribeCabinet();

        if (Instance == this)
            Instance = null;
    }

    private void OnHotbarSelected(int index)
    {
        // In Trophy Cabinet Mode, Player hotbar is irrelevant (and hidden).
        if (isTrophyCabinetMode)
            return;

        int count = Mathf.Min(playerSlotUIs.Count, 4);
        for (int i = 0; i < count; i++)
            playerSlotUIs[i].SetHighlight(i == index);

        if (playerInventory != null && index >= 0 && index < playerInventory.slots.Count)
        {
            InventorySlot slot = playerInventory.slots[index];
            if (slot != null && !slot.IsEmpty && ItemDisplayUI.Instance != null)
                ItemDisplayUI.Instance.ShowHotbarPopup(slot.item.itemName);
        }
    }

    private void OnInventoryChanged()
    {
        UpdateUI();
    }

    // Only opens/closes the player panel. If storage/Cabinet is open, closes everything.
    public void TogglePlayerInventory()
    {
        // Guard: do not open inventory if currently in Trophy or Wardrobe mode
        var camService = ServiceLocator.Resolve<ICameraService>();
        if (camService != null && (camService.CurrentMode == CameraMode.TrophyMode || camService.CurrentMode == CameraMode.WardrobeMode))
            return;

        if (currentStorageInventory != null)
        {
            CloseAllUI();
            return;
        }

        isPlayerOpen = !isPlayerOpen;
        if (isPlayerOpen)
        {
            frameInventoryOpened = Time.frameCount;
            if (ModalStackManager.Instance != null) ModalStackManager.Instance.Push(this);
        }
        else
        {
            if (ModalStackManager.HasInstance && ModalStackManager.Instance != null)
        {
            ModalStackManager.Instance.PopSpecific(this);
        }
            UIModalHelper.LastFrameUIPanelClosed = Time.frameCount;
        }

        if (playerPanel != null)
        {
            playerPanel.SetActive(isPlayerOpen);

            var rt = playerPanel.GetComponent<RectTransform>();
            if (rt != null)
            {
                if (isPlayerOpen && (playerStatsPanel != null || characterSheetRoot != null))
                {
                    rt.anchorMin = new Vector2(0.5f, 0.5f);
                    rt.anchorMax = new Vector2(0.5f, 0.5f);
                    rt.pivot = new Vector2(0.5f, 0.5f);
                    rt.anchoredPosition = characterSheetPlayerPanelPos;
                }
                else
                {
                    rt.anchorMin = new Vector2(0.0f, 0.5f);
                    rt.anchorMax = new Vector2(0.0f, 0.5f);
                    rt.pivot = new Vector2(0.0f, 0.5f);
                    rt.anchoredPosition = defaultPlayerPanelPos;
                }
            }
        }

        if (characterSheetRoot != null) characterSheetRoot.SetActive(isPlayerOpen);
        if (playerStatsPanel != null) playerStatsPanel.SetActive(isPlayerOpen);
        if (equipmentPanel != null) equipmentPanel.SetActive(isPlayerOpen);


        if (isPlayerOpen && playerStatsPanel != null)
        {
            playerStatsPanel.GetComponent<IStatsDisplayRefreshable>()?.UpdateAllStats();
        }

        // Ensure hotbar visibility respects game phase and cutscene state
        if (playerHotbarContainer != null)
            playerHotbarContainer.gameObject.SetActive(ShouldHotbarBeVisible());

        // Show/hide item details container
        if (itemDetailsContainer != null)
            itemDetailsContainer.SetActive(isPlayerOpen);

        // Adjust viewport for item details area
        if (playerViewport != null)
        {
            if (isPlayerOpen)
                playerViewport.offsetMin = new Vector2(playerViewport.offsetMin.x, 205);
            else
                playerViewport.offsetMin = new Vector2(playerViewport.offsetMin.x, 0);
        }

        // Refresh player slots data when opening
        if (isPlayerOpen)
        {
            BuildPlayerSlots();
            UpdateUI();
        }

        // Set title when opening player-only inventory
        if (isPlayerOpen && leftPanelTitle != null)
            leftPanelTitle.text = "Inventory";

        var player = ServiceLocator.Resolve<IPlayerContext>();
        if (player != null)
        {
            if (isPlayerOpen)
                player.AddInputLock("InventoryUI");
            else
                player.RemoveInputLock("InventoryUI");
        }

        SetCursorFree(isPlayerOpen);
    }

    /// <summary>
    /// Opens generic storage UI: Player panel (left) + storage (right), keeping the Player list visible.
    /// </summary>
    public void OpenStorageUI(InventoryComponent storageInv, string storageTitle = "Storage", GameObject customPanel = null)
    {
        if (storageInv == null) return;

        // If currently in trophy mode, reset back to normal display first.
        if (isTrophyCabinetMode)
            CloseAllUI();

        // Storage Mode: Hide Stats and Equipment, restore Player Panel position to the left
        if (characterSheetRoot != null) characterSheetRoot.SetActive(false);
        if (playerStatsPanel != null) playerStatsPanel.SetActive(false);
        if (equipmentPanel != null) equipmentPanel.SetActive(false);


        if (playerPanel != null)
        {
            var rt = playerPanel.GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.anchorMin = new Vector2(0.0f, 0.5f);
                rt.anchorMax = new Vector2(0.0f, 0.5f);
                rt.pivot = new Vector2(0.0f, 0.5f);
                rt.anchoredPosition = defaultPlayerPanelPos;
            }
        }

        UnsubscribeRight();
        currentStorageInventory = storageInv;
        currentStorageInventory.OnInventoryChanged += OnInventoryChanged;

        displayLeftInventory = playerInventory;

        GameObject activeStoragePanel;
        RectTransform activeSlotsContainer;
        List<InventorySlotUI> activeSlotList = storageSlotUIs; // Default

if (customPanel != null)
        {
            activeStoragePanel = customPanel;
            RectTransform resolvedContainer = null;

            if (customPanel == refrigeratorPanel && refrigeratorSlotsContainer != null)
                resolvedContainer = refrigeratorSlotsContainer;
            else if (customPanel == trophyPanel && trophySlotsContainer != null)
                resolvedContainer = trophySlotsContainer;
            else
            {
                var found = FindDeepChild(customPanel.transform, "INV_StorageSlotsContainer");
                resolvedContainer = found?.GetComponent<RectTransform>();
            }

            activeSlotsContainer = resolvedContainer;

            if (customPanel == refrigeratorPanel)
                activeSlotList = refrigeratorSlotUIs;
            else if (customPanel == trophyPanel)
                activeSlotList = trophySlotUIs;
            else
                activeSlotList = storageSlotUIs;

            if (storagePanel != null) storagePanel.SetActive(false);
            if (refrigeratorPanel != null && refrigeratorPanel != customPanel) refrigeratorPanel.SetActive(false);
            if (trophyPanel != null && trophyPanel != customPanel) trophyPanel.SetActive(false);
        }
        else
        {
            // Use default panel
            activeStoragePanel = storagePanel;
            activeSlotsContainer = storageSlotsContainer;
            activeSlotList = storageSlotUIs;
            
            if (refrigeratorPanel != null) refrigeratorPanel.SetActive(false);
            if (trophyPanel != null) trophyPanel.SetActive(false);
        }

        if (activeSlotsContainer != null)
            {
                BuildSlots(activeSlotsContainer, activeSlotList, storageInv);
            }

        isPlayerOpen = true;
        if (playerPanel != null) playerPanel.SetActive(true);
        if (activeStoragePanel != null) activeStoragePanel.SetActive(true);

        if (activeSlotsContainer != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(activeSlotsContainer);
                if (activeSlotsContainer.rect.width < 1f)
                {
                    GridLayoutGroup glg = activeSlotsContainer.GetComponent<GridLayoutGroup>();
                    int cols = glg != null && glg.constraint == GridLayoutGroup.Constraint.FixedColumnCount ? glg.constraintCount : 4;
                    float cellW = glg != null ? glg.cellSize.x : 100f;
                    float spacingX = glg != null ? glg.spacing.x : 12f;
                    float padL = glg != null ? glg.padding.left : 0;
                    float padR = glg != null ? glg.padding.right : 0;
                    int rows = Mathf.CeilToInt((float)activeSlotList.Count / cols);
                    float cellH = glg != null ? glg.cellSize.y : 100f;
                    float spacingY = glg != null ? glg.spacing.y : 12f;
                    float padT = glg != null ? glg.padding.top : 0;
                    float padB = glg != null ? glg.padding.bottom : 0;
                    float w = cols * cellW + (cols - 1) * spacingX + padL + padR;
                    float h = rows * cellH + (rows - 1) * spacingY + padT + padB;
                    activeSlotsContainer.sizeDelta = new Vector2(w, h);
                    Debug.LogWarning($"[OpenStorageUI] Container width was ~0 after rebuild, forced sizeDelta=({w},{h}) for {activeSlotList.Count} slots");
                }
            }

        if (playerHotbarContainer != null)
            playerHotbarContainer.gameObject.SetActive(ShouldHotbarBeVisible());

        if (itemDetailsContainer != null)
            itemDetailsContainer.SetActive(true);

        if (playerViewport != null)
            playerViewport.offsetMin = new Vector2(playerViewport.offsetMin.x, 205);

        // Set panel titles dynamically - find HeaderTitle in active panels
        if (leftPanelTitle != null) leftPanelTitle.text = "Inventory";
        
        GameObject activeRightPanel = customPanel != null ? customPanel : storagePanel;
        var rightTitleText = activeRightPanel?.transform.Find("HeaderTitle")?.GetComponent<Text>();
        if (rightTitleText != null) rightTitleText.text = storageTitle;

        var pc = ServiceLocator.Resolve<IPlayerContext>();
        if (pc != null) pc.AddInputLock("InventoryUI");

        SetCursorFree(true);
        if (ModalStackManager.Instance != null) ModalStackManager.Instance.Push(this);
        UpdateUI();
    }

    /// <summary>
    /// Opens DEDICATED Trophy Cabinet UI:
    /// LEFT  = Cabinet Inventory (contains Trophies, ready to drag out),
    /// RIGHT = Rack Inventory (4 main SnapPoint slots).
    /// USES SPECIFIC TROPHY PANEL (trophyPanel).
    /// </summary>
    public void OpenTrophyCabinetUI(InventoryComponent cabinetInv, InventoryComponent rackInv)
    {
        if (cabinetInv == null)
        {
            Debug.LogWarning("OpenTrophyCabinetUI: cabinetInv null.");
            return;
        }

        // Clear previous display state (old storage / player-open).
        if (isTrophyCabinetMode)
            CloseAllUI();

        UnsubscribeRight();
        UnsubscribeCabinet();

        // Cabinet only — Rack placed via 3D SnapPoints, no UI panel.
        if (rackInv != null)
        {
            currentStorageInventory = rackInv;
            currentStorageInventory.OnInventoryChanged += OnInventoryChanged;
        }

        cabinetInventory = cabinetInv;
        if (cabinetInventory != null)
            cabinetInventory.OnInventoryChanged += OnInventoryChanged;

        displayLeftInventory = cabinetInv;
        isTrophyCabinetMode = true;

        // Build cabinet panel on STANDARD player panel (left).
        BuildSlots(playerSlotsContainer, playerSlotUIs, cabinetInv);

        // Build rack panel on TROPHY panel (right).
        GameObject rackPanel = trophyPanel != null ? trophyPanel : storagePanel;
        RectTransform rackContainer = null;

        if (trophySlotsContainer != null)
            rackContainer = trophySlotsContainer;
        else if (rackPanel != null)
        {
            var found = FindDeepChild(rackPanel.transform, "INV_StorageSlotsContainer");
            rackContainer = found?.GetComponent<RectTransform>();
        }

        List<InventorySlotUI> rackList = trophyPanel != null ? new List<InventorySlotUI>() : storageSlotUIs;

        if (rackInv != null && rackContainer != null)
            BuildSlots(rackContainer, rackList, rackInv);

        // Hide Player hotbar during trophy mode.
        if (playerHotbarContainer != null)
            playerHotbarContainer.gameObject.SetActive(false);

        isPlayerOpen = true;

        // Trophy Cabinet Mode: Hide Stats and Equipment, restore Player Panel position to the LEFT
        if (characterSheetRoot != null) characterSheetRoot.SetActive(false);
        if (playerStatsPanel != null) playerStatsPanel.SetActive(false);
        if (equipmentPanel != null) equipmentPanel.SetActive(false);

        if (playerPanel != null)
        {
            var rt = playerPanel.GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.anchorMin = new Vector2(0.0f, 0.5f);
                rt.anchorMax = new Vector2(0.0f, 0.5f);
                rt.pivot = new Vector2(0.0f, 0.5f);
                rt.anchoredPosition = defaultPlayerPanelPos;
            }
        }

        // Activate panels - LEFT panel only for Trophy mode
        if (playerPanel != null) playerPanel.SetActive(true);
        
        // TROPHY MODE: Right panel HIDDEN (uses 3D Snap Points for drag-drop)
        if (trophyPanel != null) trophyPanel.SetActive(false);
        if (storagePanel != null) storagePanel.SetActive(false);
        if (refrigeratorPanel != null) refrigeratorPanel.SetActive(false);

        // HIDE item details container for Trophy mode (no detail area)
        if (itemDetailsContainer != null)
            itemDetailsContainer.SetActive(false);

        // Expand viewport to full height (no detail area for Trophy)
        if (playerViewport != null)
            playerViewport.offsetMin = new Vector2(playerViewport.offsetMin.x, 0);

        // Set panel titles for Trophy Cabinet mode in English
        if (leftPanelTitle != null) leftPanelTitle.text = "Trophy Cabinet";
        
        var rightTitleText = trophyPanel?.transform.Find("HeaderTitle")?.GetComponent<Text>();
        if (rightTitleText != null) rightTitleText.text = "Trophy Rack";

        var pcCabinet = ServiceLocator.Resolve<IPlayerContext>();
        if (pcCabinet != null) pcCabinet.AddInputLock("InventoryUI");

        SetCursorFree(true);
        if (ModalStackManager.Instance != null) ModalStackManager.Instance.Push(this);
        UpdateUI();
    }

    /// <summary>
    /// Closes all panels and re-locks the cursor. When exiting Trophy Cabinet mode,
    /// the LEFT panel is restored to the Player inventory + hotbar is shown again.
    /// </summary>
    public void CloseAllUI()
    {
        isPlayerOpen = false;
        if (ModalStackManager.HasInstance && ModalStackManager.Instance != null)
        {
            ModalStackManager.Instance.PopSpecific(this);
        }
        UIModalHelper.LastFrameUIPanelClosed = Time.frameCount;

        // Close all panels
        if (playerPanel != null) playerPanel.SetActive(false);
        if (storagePanel != null) storagePanel.SetActive(false);
        if (refrigeratorPanel != null) refrigeratorPanel.SetActive(false);
        if (trophyPanel != null) trophyPanel.SetActive(false);
        if (characterSheetRoot != null) characterSheetRoot.SetActive(false);
        if (playerStatsPanel != null) playerStatsPanel.SetActive(false);
        if (equipmentPanel != null) equipmentPanel.SetActive(false);


        // Ensure hotbar visibility respects game phase and cutscene state
        if (playerHotbarContainer != null)
            playerHotbarContainer.gameObject.SetActive(ShouldHotbarBeVisible());

        UnsubscribeRight();
        UnsubscribeCabinet();

        // Restore left view to Player if closed from Trophy Cabinet mode.
        if (isTrophyCabinetMode)
        {
            isTrophyCabinetMode = false;

            if (playerHotbarContainer != null)
                playerHotbarContainer.gameObject.SetActive(ShouldHotbarBeVisible());

            displayLeftInventory = playerInventory;
            BuildPlayerSlots();
            UpdateUI();
        }

        // Restore player input (unlock movement/interaction)
        var pcClose = ServiceLocator.Resolve<IPlayerContext>();
        if (pcClose != null)
        {
            pcClose.RemoveInputLock("InventoryUI");
        }

        // Synchronize time scale with active pause lock stack
        UIModalHelper.SyncTimeScale();

        SetCursorFree(false);
    }

    void IModalWindow.OpenModal()
    {
        if (!IsAnyInventoryUIRelatedOpen())
            TogglePlayerInventory();
    }

    void IModalWindow.CloseModal() => CloseAllUI();

    private IWaterService ResolveWaterService()
    {
        var svc = ServiceLocator.Resolve<IWaterService>();
        if (svc != null) return svc;
        if (playerInventory != null) return playerInventory.GetComponent<IWaterService>();
        return null;
    }

    private void EnsureWaterBottleSubscription()
    {
        var bottle = ResolveWaterService();
        if (bottle == null || _subscribedWaterService == bottle) return;
        if (_subscribedWaterService != null)
            _subscribedWaterService.OnWaterChanged -= HandleWaterBottleChanged;
        _subscribedWaterService = bottle;
        _subscribedWaterService.OnWaterChanged += HandleWaterBottleChanged;
    }

    private void HandleWaterBottleChanged(float current, float max)
    {
        if (_currentDetailItem != null &&
            string.Equals(_currentDetailItem.itemId, "food_bottle_water", System.StringComparison.OrdinalIgnoreCase))
        {
            UpdateItemDetails(_currentDetailItem);
        }
    }

    /// <summary>
    /// Update the item detail panel (bottom of player inventory).
    /// </summary>
    public void UpdateItemDetails(ItemData item)
    {
        _currentDetailItem = item;
        if (item == null)
        {
            if (detailItemIcon != null)
            {
                detailItemIcon.sprite = null;
                detailItemIcon.enabled = false;
            }
            if (detailItemName != null) detailItemName.text = "";
            if (detailItemDesc != null) detailItemDesc.text = "";
            return;
        }

        if (detailItemIcon != null)
        {
            detailItemIcon.sprite = item.itemIcon;
            detailItemIcon.enabled = item.itemIcon != null;
        }
        if (detailItemName != null) detailItemName.text = item.itemName;
        if (detailItemDesc != null)
        {
            string desc = item.description ?? "";
            bool isWaterBottle = string.Equals(item.itemId, "food_bottle_water", System.StringComparison.OrdinalIgnoreCase);
            if (isWaterBottle)
                EnsureWaterBottleSubscription();

            if (item is FoodItemData food)
            {
                System.Text.StringBuilder sb = new System.Text.StringBuilder();
                if (isWaterBottle)
                {
                    sb.AppendLine(WaterBottleStatusFormatter.Format(ResolveWaterService()));
                }
                sb.Append(desc);
                List<string> nutrition = new List<string>();
                if (food.hungerRestore != 0) nutrition.Add($"<b>Hunger:</b> {(food.hungerRestore > 0 ? "+" : "")}{food.hungerRestore:F0}");
                if (food.hydrationRestore != 0) nutrition.Add($"<b>Hydration:</b> {(food.hydrationRestore > 0 ? "+" : "")}{food.hydrationRestore:F0}");
                if (food.healAmount != 0) nutrition.Add($"<b>HP:</b> {(food.healAmount > 0 ? "+" : "")}{food.healAmount}");

                if (nutrition.Count > 0)
                {
                    sb.AppendLine();
                    sb.Append($"<color=#38BDF8>{string.Join("  |  ", nutrition)}</color>");
                }

                if (food.buffEffects != null && food.buffEffects.Count > 0)
                {
                    foreach (var buff in food.buffEffects)
                    {
                        string buffDesc = !string.IsNullOrEmpty(buff.description) ? buff.description : buff.buffName;
                        sb.AppendLine();
                        sb.Append($"<color=#FBBF24>• {buffDesc} ({buff.duration}s)</color>");
                    }
                }
                detailItemDesc.text = sb.ToString();
            }
            else
            {
                detailItemDesc.text = isWaterBottle
                    ? $"{WaterBottleStatusFormatter.Format(ResolveWaterService())}\n{desc}"
                    : desc;
            }
        }
    }

    private void SetCursorFree(bool free)
    {
        // Keep cursor always visible and unlocked (user preference)
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;
        _ = free;
    }

    private void BuildPlayerSlots()
    {
        ClearContainer(playerHotbarContainer);
        ClearContainer(playerSlotsContainer);
        playerSlotUIs.Clear();

        if (playerInventory == null) return;

        int count = Mathf.Max(0, playerInventory.maxCapacity);
        for (int i = 0; i < count; i++)
        {
            // First 4 slots (Hotbar) display on HUD; the rest display in the main inventory panel.
            Transform parent = i < 4 ? playerHotbarContainer : (Transform)playerSlotsContainer;
            if (parent == null) continue;

            InventorySlotUI slot = Instantiate(slotPrefab, parent);
            slot.Init(this, i, playerInventory);
            InventorySlot slotData = i < playerInventory.slots.Count ? playerInventory.slots[i] : new InventorySlot();
            slot.BoundSlot = slotData;
            slot.SetSlotVisual(slotData);
            playerSlotUIs.Add(slot);
        }
    }

    private void ClearContainer(Transform container) => FarmBeware.Core.Runtime.RuntimeUnityHelpers.ClearChildren(container);

    private void BuildSlots(RectTransform container, List<InventorySlotUI> list, InventoryComponent inventory)
    {
        if (container == null) return;

        // Clear ALL container children (including legacy scaffold leftovers) to prevent duplicates.
        ClearContainer(container);
        list.Clear();

        if (inventory == null) return;

        int count = Mathf.Max(0, inventory.maxCapacity);
        for (int i = 0; i < count; i++)
        {
            InventorySlotUI slot = Instantiate(slotPrefab, container, false);
            slot.transform.localScale = Vector3.one;
            slot.transform.SetAsLastSibling();
            RectTransform slotRect = slot.GetComponent<RectTransform>();
            if (slotRect != null)
                slotRect.anchoredPosition3D = Vector3.zero;
            slot.Init(this, i, inventory);
            InventorySlot slotData = i < inventory.slots.Count ? inventory.slots[i] : new InventorySlot();
            slot.BoundSlot = slotData;
            slot.SetSlotVisual(slotData);
            list.Add(slot);
        }

        Debug.Log($"[BuildSlots] container={container.name}, count={list.Count}, containerSize={container.rect}, containerActive={container.gameObject.activeInHierarchy}");
    }

    public void SwapSlots(InventoryComponent owner, int sourceIndex, int destinationIndex)
    {
        if (owner == null) return;
        owner.SwapSlots(sourceIndex, destinationIndex);
    }

    /// <summary>
    /// Single-click quick transfer: moves the entire stack from the clicked slot
    /// to the "other" inventory. If clicked from storage → player, or player → storage.
    /// Returns true if transfer happened.
    /// </summary>
    public bool TryQuickTransfer(InventoryComponent slotOwner, int slotIndex)
    {
        if (slotOwner == null || playerInventory == null)
            return false;

        // Determine which inventory to transfer TO.
        InventoryComponent targetInventory = null;

        if (slotOwner == playerInventory)
        {
            // If Kitchen Sink UI is open, transfer directly to the sink input slot
            if (IsKitchenSinkOpen() && SinkTransferInputHandler != null)
            {
                return SinkTransferInputHandler(slotIndex);
            }

            // Clicked a player slot → transfer to storage (if open).
            targetInventory = currentStorageInventory;

            // Trophy cabinet mode: player panel shows cabinet inventory, not player.
            // In that mode, left panel owner == cabinetInventory, not playerInventory.
            // So this branch means we truly clicked Player inventory → send to storage.
        }
        else if (slotOwner == currentStorageInventory)
        {
            // Clicked a storage slot → transfer to player.
            targetInventory = playerInventory;

            // In trophy cabinet mode, left is cabinetInventory. If rack is storage,
            // clicking rack slot sends to cabinetInventory (displayed on left).
            if (isTrophyCabinetMode && cabinetInventory != null)
                targetInventory = cabinetInventory;
        }
        else if (isTrophyCabinetMode && slotOwner == cabinetInventory)
        {
            // Clicked cabinet (left panel) → transfer to rack (storage, right panel).
            targetInventory = currentStorageInventory;
        }

        if (targetInventory == null)
            return false;

        // Validate the slot has an item.
        if (slotIndex < 0 || slotIndex >= slotOwner.slots.Count)
            return false;

        InventorySlot slot = slotOwner.slots[slotIndex];
        if (slot == null || slot.IsEmpty || slot.item == null)
            return false;

        // Use TransferItemTo (index overload) which moves the entire stack.
        slotOwner.TransferItemTo(targetInventory, slotIndex);
        return true;
    }

    public void UpdateUI()
    {
        if (displayLeftInventory == null && playerInventory != null)
            displayLeftInventory = playerInventory;

        RefreshPanel(playerSlotUIs, displayLeftInventory);
        RefreshPanel(storageSlotUIs, currentStorageInventory);
        RefreshPanel(refrigeratorSlotUIs, currentStorageInventory);
        RefreshPanel(trophySlotUIs, currentStorageInventory);
    }

    private void RefreshPanel(List<InventorySlotUI> list, InventoryComponent inventory)
    {
        if (inventory == null) return;

        for (int i = 0; i < list.Count; i++)
        {
            InventorySlot data = i < inventory.slots.Count ? inventory.slots[i] : null;
            list[i].SetSlotVisual(data);
        }
    }

    private void UnsubscribeRight()
    {
        if (currentStorageInventory != null)
        {
            currentStorageInventory.OnInventoryChanged -= OnInventoryChanged;
            currentStorageInventory = null;
        }
    }

    private void UnsubscribeCabinet()
    {
        if (cabinetInventory != null)
        {
            cabinetInventory.OnInventoryChanged -= OnInventoryChanged;
            cabinetInventory = null;
        }
    }
}