using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using FarmBeware.Core.Runtime;

/// <summary>
/// UI-only Sink Manager. Reads washing state from KitchenSinkInteractable (processor).
/// Processor owns slots and runs washing timer independently of panel visibility.
/// </summary>
public class SinkManager : MonoBehaviour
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
    private List<GameObject> spawnedSlots = new List<GameObject>();

    private void Awake()
    {
        ApplyWoodenBoardTheme();
        if (closeButton != null)
        {
            closeButton.onClick.RemoveAllListeners();
            closeButton.onClick.AddListener(() => ClosePanel());
        }
        BindRefillWaterButtonListener();
    }

    private void Start()
    {
        ApplyWoodenBoardTheme();

        // Auto-resolve processor if not assigned
        if (processor == null)
            processor = FindFirstObjectByType<KitchenSinkInteractable>();

        // Anti-Inspector Bug: auto-resolve child references from parent transforms
        if (inputSlotUI != null)
        {
            if (inputSlotImage == null)
                inputSlotImage = inputSlotUI.Find("ItemIcon")?.GetComponent<Image>();
            if (inputCountText == null)
                inputCountText = inputSlotUI.Find("Count")?.GetComponent<TextMeshProUGUI>();
        }
        if (outputSlotUI != null)
        {
            if (outputSlotImage == null)
                outputSlotImage = outputSlotUI.Find("ItemIcon")?.GetComponent<Image>();
            if (outputCountText == null)
                outputCountText = outputSlotUI.Find("Count")?.GetComponent<TextMeshProUGUI>();
        }

        if (percentText == null)
        {
            var pt = transform.Find("MiddleContent/ProgressSection/ProgressInfo/PercentText");
            if (pt != null) percentText = pt.GetComponent<TextMeshProUGUI>();
            if (percentText == null)
            {
                var tmps = GetComponentsInChildren<TextMeshProUGUI>(true);
                for (int i = 0; i < tmps.Length; i++)
                {
                    if (tmps[i].gameObject.name == "PercentText") { percentText = tmps[i]; break; }
                }
            }
        }

        if (timeText == null)
        {
            var tt = transform.Find("MiddleContent/ProgressSection/ProgressInfo/TimeText");
            if (tt != null) timeText = tt.GetComponent<TextMeshProUGUI>();
            if (timeText == null)
            {
                var tmps = GetComponentsInChildren<TextMeshProUGUI>(true);
                for (int i = 0; i < tmps.Length; i++)
                {
                    if (tmps[i].gameObject.name == "TimeText") { timeText = tmps[i]; break; }
                }
            }
        }

        EnsureRefillWaterButton();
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

        if (InventoryManagerUI.Instance != null && InventoryManagerUI.Instance.playerInventory != null)
        {
            playerInventory = InventoryManagerUI.Instance.playerInventory;
            playerInventory.HasHotbar = true;
            return;
        }

        var pc = ServiceLocator.Resolve<IPlayerContext>();
        if (pc != null)
        {
            playerInventory = pc.GetPlayerComponent<InventoryComponent>();
            if (playerInventory != null)
                playerInventory.HasHotbar = true;
            return;
        }

        var p = GameObject.Find("Player");
        if (p != null)
        {
            playerInventory = p.GetComponent<InventoryComponent>();
            if (playerInventory != null)
                playerInventory.HasHotbar = true;
        }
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

        // Click-to-transfer is now handled by SinkDragDropHandler.OnPointerClick
        // on each slot (InputSlot, OutputSlot, PlayerInventory). Ensure all
        // SinkDragDropHandler children have their sinkManager reference set.
        var handlers = gameObject.GetComponentsInChildren<SinkDragDropHandler>(true);
        foreach (var h in handlers)
        {
            if (h.sinkManager == null)
                h.sinkManager = this;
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
            InventoryManagerUI.SinkTransferInputHandler = null;
        // NOTE: Washing does NOT stop here. Processor keeps running on Kitchen_Sink.
    }

    private void OnPlayerInventoryChanged()
    {
        PopulatePlayerInventory();
    }

    /// <summary>
    /// Called when Panel_Sink is closed (by CloseButton or ESC).
    /// Does NOT stop washing — processor continues independently.
    /// </summary>
    public void ClosePanel()
    {
        // NOTE: No StopWashing() call. Processor keeps running.

        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;

        var player = ServiceLocator.Resolve<IPlayerContext>();
        if (player != null)
            player.RemoveInputLock("KitchenSinkUI");

        gameObject.SetActive(false);
    }

    /// <summary>
    /// Sync UI to current processor state. Called on OnEnable and after slot changes.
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
        if (refillWaterButtonText == null)
            refillWaterButtonText = refillWaterButton.GetComponentInChildren<TextMeshProUGUI>(true);

        refillWaterButton.onClick.RemoveListener(OnRefillWaterClicked);
        refillWaterButton.onClick.AddListener(OnRefillWaterClicked);
    }

    public void EnsureRefillWaterButton()
    {
        if (refillWaterButton != null)
        {
            BindRefillWaterButtonListener();
            return;
        }

        var existing = transform.Find("LeftContent/Btn_RefillWater")
            ?? transform.Find("Btn_RefillWater")
            ?? transform.Find("TopBar/Btn_RefillWater");
        if (existing != null)
        {
            refillWaterButton = existing.GetComponent<Button>();
            refillWaterButtonText = existing.GetComponentInChildren<TextMeshProUGUI>(true);
            StyleRefillWaterButtonRect();
            BindRefillWaterButtonListener();
            return;
        }

        Transform targetParent = transform.Find("LeftContent") ?? transform.Find("TopBar") ?? transform;

        GameObject btnGO = new GameObject("Btn_RefillWater", typeof(RectTransform), typeof(Image), typeof(Button));
        btnGO.transform.SetParent(targetParent, false);

        refillWaterButton = btnGO.GetComponent<Button>();
        BindRefillWaterButtonListener();

        GameObject textGO = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        textGO.transform.SetParent(btnGO.transform, false);
        var textRT = textGO.GetComponent<RectTransform>();
        textRT.anchorMin = Vector2.zero;
        textRT.anchorMax = Vector2.one;
        textRT.offsetMin = new Vector2(6f, 2f);
        textRT.offsetMax = new Vector2(-6f, -2f);

        refillWaterButtonText = textGO.GetComponent<TextMeshProUGUI>();
        refillWaterButtonText.text = "💧 Refill Water (100L)";
        refillWaterButtonText.fontStyle = FontStyles.Bold;
        refillWaterButtonText.alignment = TextAlignmentOptions.Center;
        refillWaterButtonText.color = Color.white;
        refillWaterButtonText.raycastTarget = false;

        StyleRefillWaterButtonRect();
        UpdateRefillButtonState();
    }

    private void StyleRefillWaterButtonRect()
    {
        if (refillWaterButton == null) return;
        var rt = refillWaterButton.GetComponent<RectTransform>();
        if (rt != null)
        {
            Transform leftParent = transform.Find("LeftContent");
            if (leftParent != null && rt.parent != leftParent)
            {
                rt.SetParent(leftParent, false);
            }
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 10f);
            rt.sizeDelta = new Vector2(-16f, 42f);
        }

        if (refillWaterButton.TryGetComponent<Image>(out var img))
        {
            img.sprite = ProceduralUIAssetCache.GetRoundedBarSprite();
            img.type = Image.Type.Sliced;
            img.color = new Color(0.12f, 0.42f, 0.65f, 1f);
        }

        if (refillWaterButtonText != null)
        {
            refillWaterButtonText.fontSize = 11.5f;
            refillWaterButtonText.enableAutoSizing = true;
            refillWaterButtonText.fontSizeMin = 9.5f;
            refillWaterButtonText.fontSizeMax = 12f;
            refillWaterButtonText.textWrappingMode = TextWrappingModes.Normal;
            refillWaterButtonText.color = Color.white;
            refillWaterButtonText.raycastTarget = false;
        }
    }

    /// <summary>
    /// Applies the shared WoodenBoard_TwoColumn theme, English headers, and clean left/right
    /// column alignment onto Panel_Sink while preserving serialized processor/slot bindings.
    /// </summary>
    public void ApplyWoodenBoardTheme()
    {
        var boardRt = GetComponent<RectTransform>();
        if (boardRt != null)
        {
            boardRt.anchorMin = new Vector2(0.5f, 0.5f);
            boardRt.anchorMax = new Vector2(0.5f, 0.5f);
            boardRt.pivot = new Vector2(0.5f, 0.5f);
            boardRt.anchoredPosition = Vector2.zero;
            boardRt.sizeDelta = new Vector2(1240f, 694f);
        }

        var bgImg = GetComponent<Image>() ?? gameObject.AddComponent<Image>();
        WoodenBoardStyle.ApplyBoardBackground(bgImg);
        bgImg.raycastTarget = true;

        var plaqueTmp = WoodenBoardStyle.EnsurePlaqueTitle<TextMeshProUGUI>(transform);
        if (plaqueTmp != null)
        {
            plaqueTmp.text = "KITCHEN SINK";
            plaqueTmp.fontSize = 21f;
            plaqueTmp.fontStyle = FontStyles.Bold;
            plaqueTmp.alignment = TextAlignmentOptions.Center;
        }

        if (closeButton == null)
        {
            var cbTr = transform.Find("CloseButton") ?? transform.Find("TopBar/CloseButton");
            if (cbTr != null) closeButton = cbTr.GetComponent<Button>();
        }
        if (closeButton != null)
        {
            var cRt = closeButton.GetComponent<RectTransform>();
            if (cRt != null)
            {
                if (cRt.parent != transform) cRt.SetParent(transform, false);
                cRt.anchorMin = WoodenBoardStyle.CloseButtonAnchor;
                cRt.anchorMax = WoodenBoardStyle.CloseButtonAnchor;
                cRt.pivot = new Vector2(0.5f, 0.5f);
                cRt.anchoredPosition = Vector2.zero;
                cRt.sizeDelta = new Vector2(36f, 36f);
            }
            if (closeButton.TryGetComponent<Image>(out var cImg))
            {
                cImg.sprite = ProceduralUIAssetCache.GetRoundedBarSprite();
                cImg.type = Image.Type.Sliced;
                cImg.color = WoodenBoardStyle.BtnDanger;
            }
            var cTmp = closeButton.GetComponentInChildren<TextMeshProUGUI>(true);
            if (cTmp != null)
            {
                cTmp.text = "X";
                cTmp.fontSize = 18f;
                cTmp.fontStyle = FontStyles.Bold;
                cTmp.alignment = TextAlignmentOptions.Center;
                cTmp.color = Color.white;
                cTmp.raycastTarget = false;
            }
        }

        var topBarTr = transform.Find("TopBar");
        if (topBarTr != null) topBarTr.gameObject.SetActive(false);

        // Left Pane: Inventory + Description + Refill Button
        var leftTr = transform.Find("LeftContent");
        if (leftTr != null)
        {
            WoodenBoardStyle.SetAnchorRegion(leftTr.GetComponent<RectTransform>(),
                WoodenBoardStyle.LeftPaneMin, WoodenBoardStyle.LeftPaneMax, 8f, 8f, 8f, 8f);
            if (leftTr.TryGetComponent<Image>(out var lImg))
            {
                lImg.sprite = ProceduralUIAssetCache.GetRoundedBarSprite();
                lImg.type = Image.Type.Sliced;
                lImg.color = WoodenBoardStyle.DarkOakOverlay;
            }

            var invLabelTr = leftTr.Find("PlayerInventoryLabel");
            if (invLabelTr != null)
            {
                var ilRt = invLabelTr.GetComponent<RectTransform>();
                if (ilRt != null)
                {
                    ilRt.anchorMin = new Vector2(0f, 1f);
                    ilRt.anchorMax = new Vector2(1f, 1f);
                    ilRt.pivot = new Vector2(0.5f, 1f);
                    ilRt.anchoredPosition = new Vector2(0f, -6f);
                    ilRt.sizeDelta = new Vector2(-16f, 26f);
                }
                if (invLabelTr.TryGetComponent<TextMeshProUGUI>(out var ilTmp))
                {
                    ilTmp.text = "PLAYER INVENTORY";
                    ilTmp.fontSize = 14f;
                    ilTmp.fontStyle = FontStyles.Bold;
                    ilTmp.alignment = TextAlignmentOptions.Center;
                    ilTmp.color = WoodenBoardStyle.TextGoldAccent;
                    ilTmp.raycastTarget = false;
                }
            }

            var gridTr = leftTr.Find("PlayerInventoryGrid");
            if (gridTr != null)
            {
                var gRt = gridTr.GetComponent<RectTransform>();
                if (gRt != null)
                {
                    gRt.anchorMin = new Vector2(0.5f, 1f);
                    gRt.anchorMax = new Vector2(0.5f, 1f);
                    gRt.pivot = new Vector2(0.5f, 1f);
                    gRt.anchoredPosition = new Vector2(0f, -36f);
                    gRt.sizeDelta = new Vector2(252f, 252f);
                }
                if (gridTr.TryGetComponent<GridLayoutGroup>(out var glg))
                {
                    glg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
                    glg.constraintCount = 4;
                    glg.cellSize = new Vector2(56f, 56f);
                    glg.spacing = new Vector2(6f, 6f);
                    glg.padding = new RectOffset(4, 4, 4, 4);
                    glg.childAlignment = TextAnchor.UpperCenter;
                }
            }

            var descPanelTr = leftTr.Find("ItemDescriptionPanel");
            if (descPanelTr != null)
            {
                var dpRt = descPanelTr.GetComponent<RectTransform>();
                if (dpRt != null)
                {
                    dpRt.anchorMin = new Vector2(0f, 0f);
                    dpRt.anchorMax = new Vector2(1f, 0f);
                    dpRt.pivot = new Vector2(0.5f, 0f);
                    dpRt.anchoredPosition = new Vector2(0f, 58f);
                    dpRt.sizeDelta = new Vector2(-16f, 150f);
                }
                if (descPanelTr.TryGetComponent<Image>(out var dpImg))
                {
                    dpImg.sprite = ProceduralUIAssetCache.GetRoundedBarSprite();
                    dpImg.type = Image.Type.Sliced;
                    dpImg.color = WoodenBoardStyle.DarkOakSubtle;
                }
                if (descPanelTr.TryGetComponent<VerticalLayoutGroup>(out var dVlg))
                {
                    dVlg.padding = new RectOffset(10, 10, 8, 8);
                    dVlg.spacing = 4f;
                    dVlg.childControlWidth = true;
                    dVlg.childControlHeight = true;
                    dVlg.childForceExpandWidth = true;
                    dVlg.childForceExpandHeight = false;
                }
                var nameTr = descPanelTr.Find("ItemNameText");
                if (nameTr != null)
                {
                    if (nameTr.TryGetComponent<TextMeshProUGUI>(out var nTmp))
                    {
                        nTmp.fontSize = 13f;
                        nTmp.fontStyle = FontStyles.Bold;
                        nTmp.color = WoodenBoardStyle.TextGoldAccent;
                        nTmp.raycastTarget = false;
                    }
                    var nLe = nameTr.GetComponent<LayoutElement>() ?? nameTr.gameObject.AddComponent<LayoutElement>();
                    nLe.preferredHeight = 22f;
                }
                var dTextTr = descPanelTr.Find("DescriptionText");
                if (dTextTr != null)
                {
                    if (dTextTr.TryGetComponent<TextMeshProUGUI>(out var dTmp))
                    {
                        dTmp.fontSize = 11.5f;
                        dTmp.color = WoodenBoardStyle.TextCream;
                        dTmp.textWrappingMode = TextWrappingModes.Normal;
                        dTmp.overflowMode = TextOverflowModes.Ellipsis;
                        dTmp.raycastTarget = false;
                    }
                    var dLe = dTextTr.GetComponent<LayoutElement>() ?? dTextTr.gameObject.AddComponent<LayoutElement>();
                    dLe.minHeight = 72f;
                    dLe.flexibleHeight = 1f;
                }
            }
        }

        // Right Pane: Washing Station Process
        var rightTr = transform.Find("RightContent");
        if (rightTr != null)
        {
            WoodenBoardStyle.SetAnchorRegion(rightTr.GetComponent<RectTransform>(),
                WoodenBoardStyle.RightPaneMin, WoodenBoardStyle.RightPaneMax, 10f, 8f, 10f, 8f);
            if (rightTr.TryGetComponent<Image>(out var rImg))
            {
                rImg.sprite = ProceduralUIAssetCache.GetRoundedBarSprite();
                rImg.type = Image.Type.Sliced;
                rImg.color = WoodenBoardStyle.DarkOakOverlay;
            }
            if (rightTr.TryGetComponent<VerticalLayoutGroup>(out var rVlg))
            {
                rVlg.padding = new RectOffset(16, 16, 14, 14);
                rVlg.childAlignment = TextAnchor.MiddleCenter;
                rVlg.childControlWidth = true;
                rVlg.childControlHeight = true;
                rVlg.childForceExpandWidth = true;
                rVlg.childForceExpandHeight = true;
            }

            var procTr = rightTr.Find("ProcessContainer");
            if (procTr != null)
            {
                if (procTr.TryGetComponent<Image>(out var pImg))
                {
                    pImg.sprite = ProceduralUIAssetCache.GetRoundedBarSprite();
                    pImg.type = Image.Type.Sliced;
                    pImg.color = WoodenBoardStyle.DarkOakSubtle;
                }
                if (procTr.TryGetComponent<VerticalLayoutGroup>(out var pVlg))
                {
                    pVlg.padding = new RectOffset(20, 20, 14, 14);
                    pVlg.spacing = 10f;
                    pVlg.childControlWidth = true;
                    pVlg.childControlHeight = true;
                    pVlg.childForceExpandWidth = true;
                    pVlg.childForceExpandHeight = false;
                }

                var secTitle = procTr.Find("SectionTitle")?.GetComponent<TextMeshProUGUI>();
                if (secTitle != null)
                {
                    secTitle.text = "WASHING PROCESS";
                    secTitle.color = WoodenBoardStyle.TextGoldAccent;
                }

                StyleSinkSlotColumn(procTr.Find("SlotRow/InputColumn"), "InputSlot", "InputLabel", "Dirty", WoodenBoardStyle.TextMutedWarm);
                StyleSinkSlotColumn(procTr.Find("SlotRow/OutputColumn"), "OutputSlot", "OutputLabel", "Clean", WoodenBoardStyle.TextGoldAccent);

                var arrowTmp = procTr.Find("FlowIndicator/ArrowDown")?.GetComponent<TextMeshProUGUI>();
                if (arrowTmp != null) arrowTmp.color = WoodenBoardStyle.TextGoldAccent;

                var flowTmp = procTr.Find("FlowIndicator/FlowLabel")?.GetComponent<TextMeshProUGUI>();
                if (flowTmp != null)
                {
                    flowTmp.text = "Wash Process";
                    flowTmp.color = WoodenBoardStyle.TextMutedWarm;
                }

                var progBg = procTr.Find("ProgressSection/ProgressBg")?.GetComponent<Image>();
                if (progBg != null)
                {
                    progBg.sprite = ProceduralUIAssetCache.GetRoundedBarSprite();
                    progBg.type = Image.Type.Sliced;
                    progBg.color = WoodenBoardStyle.DarkOakInput;
                }

                var pct = procTr.Find("ProgressSection/ProgressInfo/PercentText")?.GetComponent<TextMeshProUGUI>();
                if (pct != null) pct.color = WoodenBoardStyle.TextCream;

                var tTxt = procTr.Find("ProgressSection/ProgressInfo/TimeText")?.GetComponent<TextMeshProUGUI>();
                if (tTxt != null) tTxt.color = WoodenBoardStyle.TextMutedWarm;

                var stTxt = procTr.Find("ProgressSection/StatusText")?.GetComponent<TextMeshProUGUI>();
                if (stTxt != null) stTxt.color = WoodenBoardStyle.TextCream;
            }
        }

        StyleRefillWaterButtonRect();
    }

    private static void StyleSinkSlotColumn(Transform colTr, string slotName, string innerLabelName, string englishLabel, Color labelColor)
    {
        if (colTr == null) return;
        var slotTr = colTr.Find(slotName);
        if (slotTr != null && slotTr.TryGetComponent<Image>(out var sImg))
        {
            sImg.sprite = ProceduralUIAssetCache.GetRoundedBarSprite();
            sImg.type = Image.Type.Sliced;
            sImg.color = WoodenBoardStyle.DarkOakInput;
        }
        var innerTmp = slotTr?.Find(innerLabelName)?.GetComponent<TextMeshProUGUI>();
        if (innerTmp != null)
        {
            innerTmp.text = englishLabel;
            innerTmp.color = labelColor;
        }
        var outerTmp = colTr.Find("SlotLabel")?.GetComponent<TextMeshProUGUI>();
        if (outerTmp != null)
        {
            outerTmp.text = englishLabel;
            outerTmp.color = labelColor;
        }
    }

    public void OnRefillWaterClicked()
    {
        EnsurePlayerInventoryRef();
        if (processor == null) processor = KitchenSinkInteractable.Instance;
        if (processor == null) return;

        if (processor.IsBottleReadyToCollect)
        {
            processor.CollectFilledBottle(playerInventory);
            PopulatePlayerInventory();
            UpdateRefillButtonState();
            return;
        }

        if (processor.IsRefillingWater)
        {
            processor.CancelRefillingWater(playerInventory);
            PopulatePlayerInventory();
            UpdateRefillButtonState();
            return;
        }

        processor.StartRefillingWater(playerInventory);
        PopulatePlayerInventory();
        UpdateRefillButtonState();
    }

    public void UpdateRefillButtonState()
    {
        if (refillWaterButtonText == null) return;
        if (processor == null) processor = KitchenSinkInteractable.Instance;

        var bottle = FeaturesKitchen.PlayerWaterBottle.Instance;
        var btnImg = refillWaterButton != null ? refillWaterButton.GetComponent<Image>() : null;

        // 1. Bottle is already full in sink, waiting to be picked up (Ready to Collect)
        if (processor != null && processor.IsBottleReadyToCollect)
        {
            refillWaterButtonText.text = "💧 Take Full Water Bottle [Collect]";
            if (btnImg != null) btnImg.color = new Color(0.12f, 0.70f, 0.35f, 1f); // Vibrant Emerald Green
            if (refillWaterButton != null) refillWaterButton.interactable = true;
            UpdateStatus("💧 Full Water Bottle is in the sink! Click button to take it.");
            return;
        }

        // 2. Bottle is currently refilling in sink (Refilling in progress)
        if (processor != null && processor.IsRefillingWater)
        {
            float remaining = Mathf.Max(0f, Mathf.Ceil(processor.RefillWaterDuration * (1f - processor.RefillWaterProgress)));
            refillWaterButtonText.text = $"💧 Refilling in Sink... ({remaining:F0}s) [Cancel]";
            if (btnImg != null) btnImg.color = new Color(0.85f, 0.45f, 0.15f, 1f); // Amber / Orange
            if (refillWaterButton != null) refillWaterButton.interactable = true;
            UpdateStatus($"💧 Water bottle is in the sink refilling ({remaining:F0}s remaining)...");
            return;
        }

        // 3. Normal idle state (bottle in player inventory)
        int curCharges = bottle != null ? Mathf.FloorToInt(bottle.CurrentWater) : 4;
        int maxCharges = bottle != null ? Mathf.FloorToInt(bottle.MaxWater) : 4;
        int remainingQuota = processor != null ? processor.RemainingBottleRefillsToday : 2;
        int maxQuota = processor != null ? processor.MaxBottleRefillsPerDay : 2;

        if (processor != null && remainingQuota <= 0)
        {
            if (btnImg != null) btnImg.color = new Color(0.35f, 0.35f, 0.40f, 1f);
            refillWaterButtonText.text = $"💧 Daily Refill Limit Reached (0/{maxQuota})";
            if (refillWaterButton != null) refillWaterButton.interactable = false;
            UpdateStatus($"💧 Daily water bottle refill quota used ({maxQuota}/{maxQuota}). Rest until tomorrow.");
        }
        else if (bottle != null && bottle.CurrentWater >= bottle.MaxWater)
        {
            if (btnImg != null) btnImg.color = new Color(0.12f, 0.42f, 0.65f, 1f);
            refillWaterButtonText.text = $"💧 Bottle Full ({curCharges}/{maxCharges} Charges | {remainingQuota}/{maxQuota} Left)";
            if (refillWaterButton != null) refillWaterButton.interactable = true;
        }
        else
        {
            if (btnImg != null) btnImg.color = new Color(0.12f, 0.42f, 0.65f, 1f);
            refillWaterButtonText.text = $"💧 Place Bottle in Sink (30s) ({curCharges}/{maxCharges} | {remainingQuota}/{maxQuota} Left)";
            if (refillWaterButton != null) refillWaterButton.interactable = true;
        }
    }

    private bool wasWashing = false;

    private void Update()
    {
        if (processor != null)
        {
            if (processor.IsRefillingWater || processor.IsBottleReadyToCollect)
            {
                UpdateRefillButtonState();
            }

            bool currentlyWashing = processor.IsWashing;
            if (currentlyWashing)
            {
                SyncProgressUI();
            }
            else if (wasWashing && !currentlyWashing)
            {
                // Edge transition: washing completed this frame
                SyncProgressUI();
                RefreshSlotVisuals();
            }
            wasWashing = currentlyWashing;
        }
    }

    /// <summary>
    /// Update progress bar and status text from processor state.
    /// </summary>
    private void SyncProgressUI()
    {
        if (processor == null) return;

        if (processor.IsWashing)
        {
            float p01 = Mathf.Clamp01(processor.WashProgress);
            if (progressFillImage != null)
                progressFillImage.fillAmount = p01;

            if (percentText != null)
                percentText.text = $"{Mathf.RoundToInt(p01 * 100f)}%";

            float remaining = Mathf.Max(0f, processor.WashDurationPerItem * (1f - p01));
            if (timeText != null)
                timeText.text = $"{Mathf.CeilToInt(remaining)}s";

            UpdateStatus($"Washing... ({remaining:F0}s)");
        }
        else
        {
            if (percentText != null)
                percentText.text = "0%";
            if (timeText != null)
                timeText.text = "—";

            if (processor.InputSlot != null && !processor.InputSlot.IsEmpty)
            {
                // Items waiting but not washing (output full, etc.)
                if (processor.OutputSlot != null && !processor.OutputSlot.IsEmpty &&
                    processor.OutputSlot.quantity >= processor.OutputSlot.item.maxStack)
                {
                    UpdateStatus("Output slot full");
                }
                else
                {
                    UpdateStatus("Waiting...");
                }
                if (progressFillImage != null)
                    progressFillImage.fillAmount = 0f;
            }
            else if (processor.OutputSlot != null && !processor.OutputSlot.IsEmpty)
            {
                UpdateStatus("Done! Collect clean items");
                if (progressFillImage != null)
                    progressFillImage.fillAmount = 0f;
            }
            else
            {
                UpdateStatus("Place dirty items in the left slot");
                if (progressFillImage != null)
                    progressFillImage.fillAmount = 0f;
            }
        }
    }

    // ═══════════════════════════════════════════════════════
    // POPULATE PLAYER INVENTORY GRID
    // ═══════════════════════════════════════════════════════

    public void PopulatePlayerInventory()
    {
        ClearSpawnedSlots();

        // Extra safety: destroy any lingering children in grid
        if (playerInventoryGrid != null)
        {
            for (int i = playerInventoryGrid.childCount - 1; i >= 0; i--)
            {
                var child = playerInventoryGrid.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(child);
                else DestroyImmediate(child);
            }
        }

        if (playerInventoryGrid == null || playerInventory == null) return;

        for (int i = 0; i < playerInventory.slots.Count; i++)
        {
            InventorySlot slot = playerInventory.slots[i];
            CreateSlotUI(slot, i);
        }
    }

    private void ClearSpawnedSlots()
    {
        foreach (var go in spawnedSlots)
        {
            if (go != null)
            {
                if (Application.isPlaying) Destroy(go);
                else DestroyImmediate(go);
            }
        }
        spawnedSlots.Clear();
    }

    private void CreateSlotUI(InventorySlot slot, int index)
    {
        // Slot container
        var slotGO = new GameObject($"Slot_{index}", typeof(RectTransform), typeof(Image), typeof(Button));
        slotGO.transform.SetParent(playerInventoryGrid, false);
        var slotRT = slotGO.GetComponent<RectTransform>();
        slotRT.sizeDelta = new Vector2(56, 56);
        var slotImg = slotGO.GetComponent<Image>();
        slotImg.sprite = ProceduralUIAssetCache.GetRoundedBarSprite();
        slotImg.type = Image.Type.Sliced;
        slotImg.color = WoodenBoardStyle.DarkOakInput;

        // Icon — render for ALL items (dirty or not)
        var iconGO = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        iconGO.transform.SetParent(slotGO.transform, false);
        var iconRT = iconGO.GetComponent<RectTransform>();
        iconRT.anchorMin = new Vector2(0.09f, 0.09f);
        iconRT.anchorMax = new Vector2(0.91f, 0.91f);
        iconRT.sizeDelta = Vector2.zero;
        var iconImg = iconGO.GetComponent<Image>();
        iconImg.preserveAspect = true;
        iconImg.raycastTarget = false;

        if (slot.item != null)
        {
            Sprite iconSprite = GetItemSprite(slot.item);
            if (iconSprite != null)
            {
                iconImg.sprite = iconSprite;
                iconImg.color = Color.white;
                iconImg.enabled = true;
            }
            else
            {
                iconImg.sprite = null;
                iconImg.color = new Color(1f, 1f, 1f, 0f);
                iconImg.enabled = false;
            }
        }
        else
        {
            iconImg.sprite = null;
            iconImg.color = new Color(1f, 1f, 1f, 0f);
            iconImg.enabled = false;
        }

        // Quantity text
        if (slot.quantity > 1)
        {
            var qtyGO = new GameObject("Qty", typeof(RectTransform), typeof(TextMeshProUGUI));
            qtyGO.transform.SetParent(slotGO.transform, false);
            var qtyRT = qtyGO.GetComponent<RectTransform>();
            qtyRT.anchorMin = Vector2.zero;
            qtyRT.anchorMax = Vector2.one;
            qtyRT.sizeDelta = Vector2.zero;
            var qtyTMP = qtyGO.GetComponent<TMPro.TextMeshProUGUI>();
            qtyTMP.text = slot.quantity.ToString();
            qtyTMP.fontSize = 14;
            qtyTMP.color = Color.white;
            qtyTMP.alignment = TextAlignmentOptions.BottomRight;
        }

        // Dirty indicator badge
        if (slot.item != null && IsDirty(slot.item))
        {
            var dirtyGO = new GameObject("DirtyBadge", typeof(RectTransform), typeof(Image));
            dirtyGO.transform.SetParent(slotGO.transform, false);
            var dirtyRT = dirtyGO.GetComponent<RectTransform>();
            dirtyRT.anchorMin = new Vector2(0.65f, 0.65f);
            dirtyRT.anchorMax = new Vector2(1f, 1f);
            dirtyRT.sizeDelta = Vector2.zero;
            var dirtyImg = dirtyGO.GetComponent<Image>();
            dirtyImg.color = new Color(1f, 0.5f, 0f, 0.9f);

            var dirtyLabel = new GameObject("!", typeof(RectTransform), typeof(TextMeshProUGUI));
            dirtyLabel.transform.SetParent(dirtyGO.transform, false);
            var dirtyLabelRT = dirtyLabel.GetComponent<RectTransform>();
            dirtyLabelRT.anchorMin = Vector2.zero;
            dirtyLabelRT.anchorMax = Vector2.one;
            dirtyLabelRT.sizeDelta = Vector2.zero;
            var dirtyTMP = dirtyLabel.GetComponent<TextMeshProUGUI>();
            dirtyTMP.text = "!";
            dirtyTMP.fontSize = 16;
            dirtyTMP.fontStyle = FontStyles.Bold;
            dirtyTMP.color = Color.white;
            dirtyTMP.alignment = TextAlignmentOptions.Center;
        }

        // Hotbar indicator badge for slots 0..3
        if (index < 4)
        {
            var hbGO = new GameObject("HotbarBadge", typeof(RectTransform), typeof(TextMeshProUGUI));
            hbGO.transform.SetParent(slotGO.transform, false);
            var hbRT = hbGO.GetComponent<RectTransform>();
            hbRT.anchorMin = new Vector2(0f, 0.65f);
            hbRT.anchorMax = new Vector2(0.45f, 1f);
            hbRT.sizeDelta = Vector2.zero;
            var hbTMP = hbGO.GetComponent<TextMeshProUGUI>();
            hbTMP.text = $"H{index + 1}";
            hbTMP.fontSize = 12;
            hbTMP.fontStyle = FontStyles.Bold;
            hbTMP.color = new Color(0.35f, 0.85f, 1f, 0.95f);
            hbTMP.alignment = TextAlignmentOptions.TopLeft;
        }

        // Click handler — handled by SinkDragDropHandler.OnPointerClick (IPointerClickHandler).
        // Button component kept for visual feedback (highlight/press states) but no onClick.
        int capturedIndex = index;

        // Hover handlers for description
        var entry = new UnityEngine.EventSystems.EventTrigger.Entry();
        entry.eventID = UnityEngine.EventSystems.EventTriggerType.PointerEnter;
        int hoverIndex = index;
        entry.callback.AddListener((_) => ShowItemDescription(playerInventory.slots[hoverIndex].item));
        slotGO.AddComponent<UnityEngine.EventSystems.EventTrigger>().triggers.Add(entry);

        var exitEntry = new UnityEngine.EventSystems.EventTrigger.Entry();
        exitEntry.eventID = UnityEngine.EventSystems.EventTriggerType.PointerExit;
        exitEntry.callback.AddListener((_) => ShowItemDescription(null));
        slotGO.GetComponent<UnityEngine.EventSystems.EventTrigger>().triggers.Add(exitEntry);

        // Drag-drop handler
        var dragHandler = slotGO.AddComponent<SinkDragDropHandler>();
        dragHandler.slotType = SinkDragDropHandler.SlotType.PlayerInventory;
        dragHandler.sinkManager = this;
        dragHandler.inventoryIndex = index;

        spawnedSlots.Add(slotGO);
    }

    public bool IsDirty(ItemData item)
    {
        return item != null && item.isDirty;
    }

    private Sprite GetItemSprite(ItemData item)
    {
        if (item == null) return null;
        if (item.itemIcon != null) return item.itemIcon;
        // Fallback: check for field named "icon" via reflection
        var iconField = item.GetType().GetField("icon");
        if (iconField != null) return iconField.GetValue(item) as Sprite;
        return null;
    }

    /// <summary>
    /// <summary>
    /// Add item to player inventory, prioritizing main inventory slots (4+) before hotbar (0-3).
    /// Returns true if all items were added.
    /// </summary>
    private bool AddItemToMainInventory(ItemData item, int quantity)
    {
        if (playerInventory == null || item == null) return false;
        playerInventory.HasHotbar = true;
        return playerInventory.AddItem(item, quantity);
    }

    // ═══════════════════════════════════════════════════════
    // PUBLIC ACCESSORS (for DragDrop — delegates to processor)
    // ═══════════════════════════════════════════════════════

    public InventorySlot GetPlayerSlot(int index)
    {
        if (playerInventory == null || index < 0 || index >= playerInventory.slots.Count)
            return null;
        return playerInventory.slots[index];
    }

    public InventorySlot GetOutputSlot()
    {
        return processor != null ? processor.OutputSlot : null;
    }

    public InventorySlot GetInputSlot()
    {
        return processor != null ? processor.InputSlot : null;
    }

    public void SwapPlayerSlots(int indexA, int indexB)
    {
        if (indexA == indexB) return;
        if (playerInventory == null) return;
        if (indexA < 0 || indexA >= playerInventory.slots.Count) return;
        if (indexB < 0 || indexB >= playerInventory.slots.Count) return;

        InventorySlot slotA = playerInventory.slots[indexA];
        InventorySlot slotB = playerInventory.slots[indexB];

        // Case 1: Target is empty → move A to B
        if (slotB.IsEmpty)
        {
            slotB.item = slotA.item;
            slotB.quantity = slotA.quantity;
            slotA.item = null;
            slotA.quantity = 0;
        }
        // Case 2: Same item → merge/stack (combine quantities up to maxStack)
        else if (!slotA.IsEmpty && slotA.item == slotB.item)
        {
            int maxStack = slotB.item.maxStack;
            int space = maxStack - slotB.quantity;
            if (space > 0)
            {
                int toMove = Mathf.Min(space, slotA.quantity);
                slotB.quantity += toMove;
                slotA.quantity -= toMove;
                if (slotA.quantity <= 0)
                {
                    slotA.item = null;
                    slotA.quantity = 0;
                }
            }
            // If no space (target full), do nothing — no swap needed for same items
        }
        // Case 3: Different items → swap
        else
        {
            ItemData tempItem = slotA.item;
            int tempQty = slotA.quantity;
            slotA.item = slotB.item;
            slotA.quantity = slotB.quantity;
            slotB.item = tempItem;
            slotB.quantity = tempQty;
        }

        PopulatePlayerInventory();
        RefreshSlotVisuals();
    }

    // ═══════════════════════════════════════════════════════
    // CLICK HANDLERS
    // ═══════════════════════════════════════════════════════

    private void OnPlayerSlotClicked(int slotIndex)
    {
        if (playerInventory == null || slotIndex < 0 || slotIndex >= playerInventory.slots.Count) return;

        InventorySlot playerSlot = playerInventory.slots[slotIndex];
        ItemData itemToMove = playerSlot.item;
        int amountToMove = playerSlot.quantity;

        if (itemToMove == null || amountToMove <= 0) return;

        if (!IsDirty(itemToMove))
        {
            UpdateStatus("Only dirty items can be washed");
            ShowItemDescription(itemToMove);
            return;
        }

        TransferToInputSlot(slotIndex);
        ShowItemDescription(itemToMove);
    }

    public void OnOutputSlotClicked()
    {
        TransferFromOutputToPlayer();
    }

    /// <summary>
    /// Transfer dirty items from player inventory to processor inputSlot.
    /// </summary>
    public bool TransferToInputSlot(int playerSlotIndex)
    {
        EnsurePlayerInventoryRef();
        if (processor == null)
            processor = FindFirstObjectByType<KitchenSinkInteractable>();
        if (processor == null || playerInventory == null) return false;
        if (playerSlotIndex < 0 || playerSlotIndex >= playerInventory.slots.Count) return false;

        InventorySlot playerSlot = playerInventory.slots[playerSlotIndex];
        InventorySlot inputSlot = processor.InputSlot;
        if (playerSlot == null || inputSlot == null) return false;

        ItemData itemToMove = playerSlot.item;
        int amountToMove = playerSlot.quantity;

        if (itemToMove == null || amountToMove <= 0) return false;

        if (string.Equals(itemToMove.itemId, "food_bottle_water", System.StringComparison.OrdinalIgnoreCase))
        {
            bool started = processor.StartRefillingWater(playerInventory);
            PopulatePlayerInventory();
            UpdateRefillButtonState();
            return started;
        }

        if (!IsDirty(itemToMove))
        {
            UpdateStatus("This item is not dirty!");
            return false;
        }

        if (!inputSlot.IsEmpty && inputSlot.item != itemToMove)
        {
            UpdateStatus("Input slot contains a different item!");
            return false;
        }

        int inputCapacity = itemToMove.maxStack - inputSlot.quantity;
        if (inputCapacity <= 0)
        {
            UpdateStatus("Input slot is full");
            return false;
        }
        if (amountToMove > inputCapacity)
            amountToMove = inputCapacity;

        if (inputSlot.IsEmpty)
        {
            inputSlot.item = itemToMove;
            inputSlot.quantity = amountToMove;
        }
        else
        {
            inputSlot.quantity += amountToMove;
        }

        playerInventory.RemoveFromSlot(playerSlotIndex, amountToMove);

        PopulatePlayerInventory();
        RefreshSlotVisuals();
        processor.StartWashing();
        SyncProgressUI();

        return true;
    }

    /// <summary>
    /// Transfer clean items from processor outputSlot to player inventory.
    /// </summary>
    public bool TransferFromOutputToPlayer(int targetSlotIndex = -1)
    {
        if (processor == null || playerInventory == null) return false;

        InventorySlot outputSlot = processor.OutputSlot;
        if (outputSlot == null || outputSlot.IsEmpty) return false;

        ItemData cleanItem = outputSlot.item;
        int qty = outputSlot.quantity;

        if (targetSlotIndex >= 0)
        {
            InventorySlot targetSlot = playerInventory.slots[targetSlotIndex];
            if (targetSlot != null)
            {
                if (targetSlot.IsEmpty)
                {
                    targetSlot.item = cleanItem;
                    targetSlot.quantity = qty;
                    qty = 0;
                }
                else if (targetSlot.item == cleanItem && targetSlot.quantity < cleanItem.maxStack)
                {
                    int canAdd = cleanItem.maxStack - targetSlot.quantity;
                    int toAdd = Mathf.Min(qty, canAdd);
                    targetSlot.quantity += toAdd;
                    qty -= toAdd;
                }
            }
        }

        if (qty > 0)
        {
            playerInventory.HasHotbar = true;
            int added = playerInventory.AddItemAmount(cleanItem, qty);
            if (added <= 0)
            {
                UpdateStatus("Inventory is full!");
                return false;
            }
            outputSlot.quantity -= added;
            if (outputSlot.quantity <= 0)
            {
                outputSlot.item = null;
                outputSlot.quantity = 0;
            }
        }
        else
        {
            outputSlot.item = null;
            outputSlot.quantity = 0;
        }

        PopulatePlayerInventory();
        RefreshSlotVisuals();
        processor.StartWashing();
        SyncProgressUI();
        UpdateStatus("Clean items moved to inventory");
        return true;
    }

    /// <summary>
    /// Cancel washing and return ALL dirty items from processor inputSlot to player inventory.
    /// </summary>
    public bool TransferFromInputToPlayer(int targetSlotIndex = -1)
    {
        if (processor == null || playerInventory == null) return false;

        InventorySlot inputSlot = processor.InputSlot;
        if (inputSlot == null || inputSlot.IsEmpty || inputSlot.quantity <= 0) return false;

        processor.StopWashing();

        ItemData itemToMove = inputSlot.item;
        int qty = inputSlot.quantity;

        if (targetSlotIndex >= 0)
        {
            InventorySlot targetSlot = playerInventory.slots[targetSlotIndex];
            if (targetSlot != null)
            {
                if (targetSlot.IsEmpty)
                {
                    targetSlot.item = itemToMove;
                    targetSlot.quantity = qty;
                    qty = 0;
                }
                else if (targetSlot.item == itemToMove && targetSlot.quantity < itemToMove.maxStack)
                {
                    int canAdd = itemToMove.maxStack - targetSlot.quantity;
                    int toAdd = Mathf.Min(qty, canAdd);
                    targetSlot.quantity += toAdd;
                    qty -= toAdd;
                }
            }
        }

        if (qty > 0)
        {
            playerInventory.HasHotbar = true;
            int added = playerInventory.AddItemAmount(itemToMove, qty);
            if (added <= 0)
            {
                UpdateStatus("Inventory is full! Cannot return item.");
                return false;
            }
            inputSlot.quantity -= added;
            if (inputSlot.quantity <= 0)
            {
                inputSlot.item = null;
                inputSlot.quantity = 0;
            }
        }
        else
        {
            inputSlot.item = null;
            inputSlot.quantity = 0;
        }

        PopulatePlayerInventory();
        RefreshSlotVisuals();
        SyncProgressUI();
        UpdateStatus("Dirty items returned to inventory");

        return true;
    }

    // ═══════════════════════════════════════════════════════
    // VISUAL HELPERS
    // ═══════════════════════════════════════════════════════

    public void RefreshSlotVisuals()
    {
        RefreshInputSlotVisual();
        RefreshOutputSlotVisual();
    }

    private void RefreshInputSlotVisual()
    {
        if (inputSlotImage == null || processor == null) return;

        InventorySlot inputSlot = processor.InputSlot;
        if (inputSlot == null || inputSlot.IsEmpty || inputSlot.item == null || inputSlot.quantity <= 0)
        {
            inputSlotImage.sprite = null;
            inputSlotImage.color = new Color(1f, 1f, 1f, 0f);
            inputSlotImage.enabled = false;
            if (inputCountText != null) inputCountText.text = "";
            return;
        }

        Sprite iconSprite = GetItemSprite(inputSlot.item);
        if (iconSprite != null)
        {
            inputSlotImage.sprite = iconSprite;
            inputSlotImage.color = Color.white;
            inputSlotImage.enabled = true;
            inputSlotImage.preserveAspect = true;
        }
        else
        {
            inputSlotImage.sprite = null;
            inputSlotImage.color = new Color(1f, 1f, 1f, 0f);
            inputSlotImage.enabled = false;
        }
        if (inputCountText != null)
            inputCountText.text = inputSlot.quantity > 1 ? inputSlot.quantity.ToString() : "";
    }

    private void RefreshOutputSlotVisual()
    {
        if (outputSlotImage == null || processor == null) return;

        InventorySlot outputSlot = processor.OutputSlot;
        if (outputSlot == null || outputSlot.IsEmpty || outputSlot.item == null || outputSlot.quantity <= 0)
        {
            outputSlotImage.sprite = null;
            outputSlotImage.color = new Color(1f, 1f, 1f, 0f);
            outputSlotImage.enabled = false;
            if (outputCountText != null) outputCountText.text = "";
            return;
        }

        Sprite iconSprite = GetItemSprite(outputSlot.item);
        if (iconSprite != null)
        {
            outputSlotImage.sprite = iconSprite;
            outputSlotImage.color = Color.white;
            outputSlotImage.enabled = true;
            outputSlotImage.preserveAspect = true;
        }
        else
        {
            outputSlotImage.sprite = null;
            outputSlotImage.color = new Color(1f, 1f, 1f, 0f);
            outputSlotImage.enabled = false;
        }
        if (outputCountText != null)
            outputCountText.text = outputSlot.quantity > 1 ? outputSlot.quantity.ToString() : "";
    }

    private void UpdateStatus(string text)
    {
        if (statusText != null)
            statusText.text = text;
    }

    // ═══════════════════════════════════════════════════════
    // ITEM DESCRIPTION PANEL
    // ═══════════════════════════════════════════════════════

    public void ShowItemDescription(ItemData item)
    {
        if (itemDescriptionText == null) return;

        if (item != null)
        {
            string name = item.itemName ?? "";
            string desc = item.description ?? "";
            if (string.Equals(item.itemId, "food_bottle_water", System.StringComparison.OrdinalIgnoreCase))
            {
                string waterLine = FeaturesKitchen.PlayerWaterBottle.FormatBottleWaterStatusLine();
                itemDescriptionText.text = $"<b>{name}</b>\n{waterLine}\n{desc}";
            }
            else
            {
                itemDescriptionText.text = $"<b>{name}</b>\n{desc}";
            }
        }
        else
        {
            itemDescriptionText.text = "";
        }
    }
}
