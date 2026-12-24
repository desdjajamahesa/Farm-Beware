using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using FarmBeware.Core.Runtime;

public class InventorySlotUI : MonoBehaviour, IDropHandler, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
{
    public Image iconImage;
    public Text quantityText;
    public Image backgroundImage;

    [Tooltip("Bar progress per-slot (stasiun dapur). Naik dari bawah ke atas di pinggir slot. Dibuat otomatis bila kosong.")]
    [SerializeField] private Image progressFill;

    // Diagnostic toggle: logs fill value on change (to verify incremental progress).
    public static bool debugLogProgress;

    private InventoryManagerUI manager;
    private Color defaultColor;
    private bool isHotbarSlot;
    private GameObject selectionFrameGO;
    private GameObject keyBadgeGO;

    // Backend inventory that owns this slot (Player or Storage).
    public InventoryComponent ownerInventory;

    public int SlotIndex { get; private set; }
    public InventorySlot BoundSlot { get; set; }

    // Per-slot progress state (only for inventories implementing ISlotProgressProvider; otherwise null).
    private ISlotProgressProvider station;
    private bool stationChecked;
    private RectTransform _cachedProgressContainerRect;

    // Single container for progress indicator (track + fill + % text).
    private GameObject progressContainerGO;
    private Image progressTrack;
    private Text progressText;
    private Color fillDefaultColor = new Color(1f, 0.78f, 0.1f, 0.9f);
    private bool flashing;
    private float flashEndTime;
    private float lastLoggedFill = -1f;
    private RectTransform fillRT;
    private float baseFillHeight = -1f;
    private float fillWidth = 9f;
    private int _lastProgressPercent = -1;

    private GameObject _cachedIconGO;
    private GameObject _cachedQtyGO;
    private int _lastDisplayedQuantity = -1;

    private static readonly string[] PercentStrings = BuildPercentStrings();

    private static string[] BuildPercentStrings()
    {
        var table = new string[101];
        for (int i = 0; i <= 100; i++)
        {
            table[i] = i + "%";
        }
        return table;
    }

    public bool HasItemIcon
    {
        get { return iconImage != null && iconImage.gameObject.activeSelf; }
    }

    public void Init(InventoryManagerUI inventoryManager, int index, InventoryComponent owner)
    {
        manager = inventoryManager;
        SlotIndex = index;
        ownerInventory = owner;

        if (backgroundImage == null)
            backgroundImage = GetComponent<Image>();
        isHotbarSlot = owner != null && owner.HasHotbar && index >= 0 && index < 4;
        if (backgroundImage != null)
        {
            Sprite frameSprite = ProceduralUIAssetCache.GetSlotFrameSprite();
            if (frameSprite != null)
            {
                backgroundImage.sprite = frameSprite;
                backgroundImage.type = Image.Type.Sliced;
            }
            defaultColor = new Color(0.16f, 0.12f, 0.09f, 0.94f);
            backgroundImage.color = defaultColor;
        }

        // Resolve kitchen station if this inventory belongs to a station (Sink/Stove).
        station = owner != null ? owner.GetComponent<ISlotProgressProvider>() : null;
        stationChecked = true;

        BuildProgressIndicator();
        SetProgressVisible(false);
        BuildSelectionFrame();
        if (isHotbarSlot)
            BuildHotbarKeyBadge(index + 1);

        if (station != null)
            station.OnProcessCompleted += OnSlotProcessCompleted;
    }

    public void SetHighlight(bool isSelected)
    {
        if (backgroundImage == null) return;
        backgroundImage.color = isSelected
            ? new Color(0.32f, 0.22f, 0.09f, 0.98f)
            : defaultColor;

        if (selectionFrameGO != null)
            selectionFrameGO.SetActive(isSelected);

        if (isHotbarSlot)
            transform.localScale = isSelected ? new Vector3(1.06f, 1.06f, 1f) : Vector3.one;
    }

    public void SetSlotVisual(InventorySlot slot)
    {
        // Reuse cached Icon and Quantity child objects to eliminate runtime DestroyImmediate/alloc churn (LE-12).
        flashing = false;
        SetProgressVisible(false);

        if (slot == null || slot.item == null)
        {
            if (_cachedIconGO != null) _cachedIconGO.SetActive(false);
            if (_cachedQtyGO != null) _cachedQtyGO.SetActive(false);
            _lastDisplayedQuantity = -1;
            return;
        }

        int effectiveQuantity = slot.quantity <= 0 ? 1 : slot.quantity;

        if (_cachedIconGO == null)
        {
            Transform existingIcon = transform.Find("Icon");
            if (existingIcon != null)
            {
                _cachedIconGO = existingIcon.gameObject;
                iconImage = _cachedIconGO.GetComponent<Image>();
            }
            else
            {
                _cachedIconGO = new GameObject("Icon", typeof(RectTransform));
                _cachedIconGO.transform.SetParent(transform, false);
                RectTransform iconRT = _cachedIconGO.GetComponent<RectTransform>();
                iconRT.anchorMin = Vector2.zero;
                iconRT.anchorMax = Vector2.one;
                iconRT.offsetMin = new Vector2(8, 8);
                iconRT.offsetMax = new Vector2(-8, -8);

                iconImage = _cachedIconGO.AddComponent<Image>();
                iconImage.preserveAspect = true;
                iconImage.raycastTarget = true;
                _cachedIconGO.AddComponent<DraggableItem>();
            }
        }

        Sprite resolvedSprite = slot.item.itemIcon;
        if (resolvedSprite == null && slot.item is ToolItemData rangedTool && rangedTool.isRangedWeapon)
        {
            resolvedSprite = ToolItemData.GetDefaultRangedSlingshotSprite();
        }
        if (iconImage != null)
        {
            iconImage.sprite = resolvedSprite;
            iconImage.preserveAspect = true;
            iconImage.raycastTarget = true;
            if (!_cachedIconGO.activeSelf) _cachedIconGO.SetActive(true);
        }

        bool isWeapon = (slot.item.category == ItemCategory.Weapon)
            || (slot.item is ToolItemData tool && tool.isWeapon)
            || string.Equals(slot.item.itemId, "dummysword", System.StringComparison.OrdinalIgnoreCase);

        if (!isWeapon && effectiveQuantity > 1)
        {
            if (_cachedQtyGO == null)
            {
                Transform existingQty = transform.Find("Quantity");
                if (existingQty != null)
                {
                    _cachedQtyGO = existingQty.gameObject;
                    quantityText = _cachedQtyGO.GetComponent<Text>();
                }
                else
                {
                    _cachedQtyGO = new GameObject("Quantity", typeof(RectTransform));
                    _cachedQtyGO.transform.SetParent(transform, false);
                    RectTransform qtyRT = _cachedQtyGO.GetComponent<RectTransform>();
                    qtyRT.anchorMin = new Vector2(1, 0);
                    qtyRT.anchorMax = new Vector2(1, 0);
                    qtyRT.pivot = new Vector2(1, 0);
                    qtyRT.anchoredPosition = new Vector2(-6, 6);
                    qtyRT.sizeDelta = new Vector2(45, 26);

                    quantityText = _cachedQtyGO.AddComponent<Text>();
                    quantityText.font = GetFont();
                    quantityText.fontSize = 20;
                    quantityText.fontStyle = FontStyle.Bold;
                    quantityText.color = Color.white;
                    quantityText.alignment = TextAnchor.LowerRight;
                    quantityText.raycastTarget = false;

                    var shadow = _cachedQtyGO.AddComponent<Shadow>();
                    shadow.effectColor = new Color(0f, 0f, 0f, 0.9f);
                    shadow.effectDistance = new Vector2(1.5f, -1.5f);
                }
            }

            if (!_cachedQtyGO.activeSelf) _cachedQtyGO.SetActive(true);
            if (_lastDisplayedQuantity != effectiveQuantity && quantityText != null)
            {
                _lastDisplayedQuantity = effectiveQuantity;
                quantityText.text = effectiveQuantity.ToString();
            }
        }
        else if (_cachedQtyGO != null && _cachedQtyGO.activeSelf)
        {
            _cachedQtyGO.SetActive(false);
        }

        if (selectionFrameGO != null)
            selectionFrameGO.transform.SetAsLastSibling();
        if (keyBadgeGO != null)
            keyBadgeGO.transform.SetAsLastSibling();
    }

    private void BuildSelectionFrame()
    {
        if (selectionFrameGO != null)
            return;

        selectionFrameGO = new GameObject("SelectionFrame", typeof(RectTransform));
        selectionFrameGO.transform.SetParent(transform, false);

        RectTransform rt = selectionFrameGO.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(-2f, -2f);
        rt.offsetMax = new Vector2(2f, 2f);

        Image img = selectionFrameGO.AddComponent<Image>();
        Sprite frameSprite = ProceduralUIAssetCache.GetSlotFrameSprite();
        if (frameSprite != null)
        {
            img.sprite = frameSprite;
            img.type = Image.Type.Sliced;
        }
        img.color = new Color(1f, 0.835f, 0.310f, 0.16f);
        img.raycastTarget = false;

        Outline outline = selectionFrameGO.AddComponent<Outline>();
        outline.effectColor = new Color(1f, 0.835f, 0.310f, 0.98f);
        outline.effectDistance = new Vector2(2.5f, -2.5f);

        selectionFrameGO.SetActive(false);
    }

    private void BuildHotbarKeyBadge(int keyNumber)
    {
        if (keyBadgeGO != null)
            return;

        keyBadgeGO = new GameObject("KeyBadge", typeof(RectTransform));
        keyBadgeGO.transform.SetParent(transform, false);

        RectTransform badgeRT = keyBadgeGO.GetComponent<RectTransform>();
        badgeRT.anchorMin = new Vector2(0f, 1f);
        badgeRT.anchorMax = new Vector2(0f, 1f);
        badgeRT.pivot = new Vector2(0f, 1f);
        badgeRT.anchoredPosition = new Vector2(4f, -4f);
        badgeRT.sizeDelta = new Vector2(20f, 20f);

        Image badgeImg = keyBadgeGO.AddComponent<Image>();
        Sprite frameSprite = ProceduralUIAssetCache.GetSlotFrameSprite();
        if (frameSprite != null)
        {
            badgeImg.sprite = frameSprite;
            badgeImg.type = Image.Type.Sliced;
        }
        badgeImg.color = new Color(0.08f, 0.055f, 0.04f, 0.92f);
        badgeImg.raycastTarget = false;

        GameObject textGO = new GameObject("KeyText", typeof(RectTransform));
        textGO.transform.SetParent(keyBadgeGO.transform, false);
        RectTransform textRT = textGO.GetComponent<RectTransform>();
        textRT.anchorMin = Vector2.zero;
        textRT.anchorMax = Vector2.one;
        textRT.offsetMin = Vector2.zero;
        textRT.offsetMax = Vector2.zero;

        Text keyText = textGO.AddComponent<Text>();
        keyText.font = GetFont();
        keyText.fontSize = 12;
        keyText.fontStyle = FontStyle.Bold;
        keyText.color = new Color(1f, 0.910f, 0.639f, 1f);
        keyText.alignment = TextAnchor.MiddleCenter;
        keyText.raycastTarget = false;
        keyText.text = keyNumber.ToString();

        Shadow shadow = textGO.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.9f);
        shadow.effectDistance = new Vector2(1f, -1f);
    }

    private static Font _font;

    private static Font GetFont()
    {
        if (_font == null)
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        return _font;
    }

    public void OnDrop(PointerEventData eventData)
    {
        DraggableItem dragItem = eventData.pointerDrag != null
            ? eventData.pointerDrag.GetComponent<DraggableItem>()
            : null;
        if (dragItem == null)
        {
            // Support dropping from Sink (OutputSlot clean item or InputSlot returned item)
            var sinkHandler = eventData.pointerDrag != null ? eventData.pointerDrag.GetComponent<ISinkDropHandler>() : null;
            if (sinkHandler != null)
            {
                sinkHandler.HandleDropToPlayer(this.SlotIndex);
                return;
            }
            return;
        }

        InventorySlotUI originSlot = dragItem.OriginSlot;
        if (originSlot == null || manager == null || ownerInventory == null)
            return;

        // Dropped back onto origin slot: no data change.
        if (originSlot == this)
            return;

        // Precision slot-to-slot transfer. Backend MoveItemToSlot handles
        // moving to empty slots, stacking matching items, and swapping different items.
        // Applies both within the same inventory and across inventories (Player <-> Storage).
        bool success = originSlot.ownerInventory.MoveItemToSlot(originSlot.SlotIndex, ownerInventory, SlotIndex);

        // Close drag visual only if transfer succeeded; if failed, DraggableItem snaps the icon back.
        if (success)
        {
            dragItem.MarkDropped();
        }
    }

    private static float _lastClickTime = -1f;
    private static int _lastClickSlotIndex = -1;
    private static InventoryComponent _lastClickOwner = null;

    public void OnPointerClick(PointerEventData eventData)
    {
        // Ignore clicks that ended a drag operation.
        if (eventData.dragging)
            return;

        // RIGHT-CLICK: quick-use / quick-equip item from player inventory
        if (eventData.button == PointerEventData.InputButton.Right)
        {
            if (ownerInventory != null && (ownerInventory.CompareTag("Player") || ownerInventory.HasHotbar || (manager != null && ownerInventory == manager.playerInventory)))
            {
                ownerInventory.UseItem(SlotIndex);
            }
            return;
        }

        if (eventData.button != PointerEventData.InputButton.Left)
            return;

        // Reliable double-click detection combining eventData.clickCount with unscaled timestamp fallback
        bool isDoubleClick = (eventData.clickCount >= 2) ||
            (Time.unscaledTime - _lastClickTime < 0.38f && _lastClickSlotIndex == SlotIndex && _lastClickOwner == ownerInventory);

        _lastClickTime = Time.unscaledTime;
        _lastClickSlotIndex = SlotIndex;
        _lastClickOwner = ownerInventory;

        // DOUBLE-CLICK: use the item (eat/drink consumable or equip armor/weapon, only for player inventory items).
        if (isDoubleClick)
        {
            if (ownerInventory != null && (ownerInventory.CompareTag("Player") || ownerInventory.HasHotbar || (manager != null && ownerInventory == manager.playerInventory)))
            {
                ownerInventory.UseItem(SlotIndex);
            }
            return;
        }

        // SINGLE-CLICK:
        // 1. If a secondary storage panel is open (chest, refrigerator, kitchen sink, etc.), quick-transfer between panels.
        if (manager != null && manager.IsAnyInventoryUIRelatedOpen())
        {
            bool transferred = manager.TryQuickTransfer(ownerInventory, SlotIndex);
            if (transferred) return;
        }

        // 2. Hotbar slot selection via click (Slots 0..3 on player inventory)
        bool isHotbarSlot = (ownerInventory != null && ownerInventory.HasHotbar && SlotIndex >= 0 && SlotIndex < 4);
        if (isHotbarSlot)
        {
            ownerInventory.SelectHotbarSlot(SlotIndex);
        }
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (ownerInventory == null)
            return;

        InventorySlot data = SlotIndex >= 0 && SlotIndex < ownerInventory.slots.Count
            ? ownerInventory.slots[SlotIndex]
            : null;
        if (data == null || data.IsEmpty)
        {
            // Clear details if hovering empty slot
            if (manager != null)
                manager.UpdateItemDetails(null);
            return;
        }

        // Tooltip disabled: ItemDisplayUI.Instance?.ShowHover(data.item.itemName);

        // Update item details panel (for all inventory panels)
        if (manager != null)
            manager.UpdateItemDetails(data.item);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        // Tooltip disabled: ItemDisplayUI.Instance?.HideHover();

        // Clear item details panel when mouse leaves
        if (manager != null)
            manager.UpdateItemDetails(null);
    }

    /// <summary>
    /// Builds the progress indicator inside ONE container (ProgressIndicator):
    /// dark track + gold fill (rising from bottom) + real-time percentage text.
    /// Used only when the inventory has a KitchenStation.
    /// </summary>
    private void BuildProgressIndicator()
    {
        if (progressContainerGO != null)
            return;

        GameObject container = new GameObject("ProgressIndicator", typeof(RectTransform));
        container.transform.SetParent(transform, false);
        RectTransform containerRT = container.GetComponent<RectTransform>();
        containerRT.anchorMin = Vector2.zero;
        containerRT.anchorMax = Vector2.one;
        containerRT.offsetMin = Vector2.zero;
        containerRT.offsetMax = Vector2.zero;

        // Dark track (right-edge strip on slot, using spare space around the icon).
        GameObject trackGO = new GameObject("Track", typeof(RectTransform));
        trackGO.transform.SetParent(container.transform, false);
        RectTransform trackRT = trackGO.GetComponent<RectTransform>();
        trackRT.anchorMin = new Vector2(1f, 0.06f);
        trackRT.anchorMax = new Vector2(1f, 0.94f);
        trackRT.pivot = new Vector2(0.5f, 0.5f);
        trackRT.offsetMin = new Vector2(-16f, 0f);
        trackRT.offsetMax = new Vector2(-4f, 0f);
        Image trackImg = trackGO.AddComponent<Image>();
        trackImg.color = new Color(0.03f, 0.03f, 0.03f, 0.85f);
        trackImg.raycastTarget = false;

        // Gold fill (transform-grow: height scales from bottom to top, bottom pivot).
        GameObject fillGO = new GameObject("Fill", typeof(RectTransform));
        fillGO.transform.SetParent(container.transform, false);
        RectTransform fillRT = fillGO.GetComponent<RectTransform>();
        fillRT.anchorMin = new Vector2(1f, 0.06f);
        fillRT.anchorMax = new Vector2(1f, 0.06f);
        fillRT.pivot = new Vector2(0.5f, 0f);
        fillRT.anchoredPosition = new Vector2(-10f, 0f);
        fillRT.sizeDelta = new Vector2(fillWidth, 0f);
        Image fillImg = fillGO.AddComponent<Image>();
        fillImg.type = Image.Type.Simple;
        fillImg.color = fillDefaultColor;
        fillImg.raycastTarget = false;

        // Percentage text (above slot, large & clear as real-time indicator).
        GameObject pctGO = new GameObject("Percent", typeof(RectTransform));
        pctGO.transform.SetParent(container.transform, false);
        RectTransform pctRT = pctGO.GetComponent<RectTransform>();
        pctRT.anchorMin = new Vector2(0.5f, 1.02f);
        pctRT.anchorMax = new Vector2(0.5f, 1.02f);
        pctRT.pivot = new Vector2(0.5f, 0f);
        pctRT.anchoredPosition = Vector2.zero;
        pctRT.sizeDelta = new Vector2(64f, 20f);
        Text pctText = pctGO.AddComponent<Text>();
        pctText.font = GetFont();
        pctText.fontSize = 13;
        pctText.fontStyle = FontStyle.Bold;
        pctText.color = new Color(1f, 0.95f, 0.3f, 1f);
        pctText.alignment = TextAnchor.MiddleCenter;
        pctText.raycastTarget = false;
        pctText.text = "";

        progressContainerGO = container;
        progressTrack = trackImg;
        this.fillRT = fillRT;
        if (containerRT.rect.height > 0) { baseFillHeight = containerRT.rect.height * 0.88f; }
        progressFill = fillImg;
        progressText = pctText;
    }

    private void SetProgressVisible(bool visible)
    {
        if (progressContainerGO == null)
            return;

        bool wasActive = progressContainerGO.activeSelf;
        if (wasActive != visible)
            progressContainerGO.SetActive(visible);

        // Log ONLY on state transition (avoid per-frame spam).
        if (wasActive != visible && station != null && progressFill != null && ownerInventory != null)
        {
            Debug.Log("[InventorySlotUI] progress " + (visible ? "AKTIF" : "HILANG") + " slot " + SlotIndex
                + " owner " + ownerInventory.gameObject.name + " fill=" + progressFill.fillAmount.ToString("F2"));
        }
    }

    private void ResolveStationProgressProvider()
    {
        if (stationChecked) return;
        if (ownerInventory != null)
            ownerInventory.TryGetComponent(out station);
        else
            station = null;
        stationChecked = true;
    }

    private void ResolveProgressContainerHeight()
    {
        if (baseFillHeight > 0f || progressContainerGO == null) return;
        if (_cachedProgressContainerRect == null)
            progressContainerGO.TryGetComponent(out _cachedProgressContainerRect);
        if (_cachedProgressContainerRect != null && _cachedProgressContainerRect.rect.height > 0f)
            baseFillHeight = _cachedProgressContainerRect.rect.height * 0.88f;
    }

    private void Update()
    {
        ResolveStationProgressProvider();

        if (station == null || progressFill == null || progressContainerGO == null)
            return;

        // Do not let polling interrupt while completion flash is playing.
        if (flashing)
        {
            if (Time.time >= flashEndTime)
            {
                flashing = false;
                progressFill.color = fillDefaultColor;
                progressFill.fillAmount = 0f;
                ResetProgressTextCache();
                SetProgressText("");
                SetProgressVisible(false);
            }
            else {
                if (fillRT != null && baseFillHeight > 0) {
                    fillRT.sizeDelta = new Vector2(fillWidth, baseFillHeight);
                }
                SetProgressPercent(100);
            }
            return;
        }

        if (!station.IsProcessing(SlotIndex))
        {
            ResetProgressTextCache();
            SetProgressVisible(false);
            return;
        }

        SetProgressVisible(true);
        float p = Mathf.Clamp01(station.GetSlotProgress(SlotIndex));
        if (fillRT != null) {
            ResolveProgressContainerHeight();
            if (baseFillHeight > 0) {
                fillRT.sizeDelta = new Vector2(fillWidth, baseFillHeight * p);
            }
        }
        SetProgressPercent(Mathf.RoundToInt(p * 100f));

        // Debug: verify incremental progress (log when value changes >= 1%).
        if (debugLogProgress && Mathf.Abs(p - lastLoggedFill) >= 0.01f)
        {
            lastLoggedFill = p;
            Debug.Log("[InventorySlotUI] debugsink slot " + SlotIndex + " owner " + ownerInventory.gameObject.name
                + " fill=" + p.ToString("F2"));
        }
        lastLoggedFill = p;
    }

    internal void SetProgressTextForTests(Text text) => progressText = text;
    internal void SetProgressPercent(int percent)
    {
        int clamped = Mathf.Clamp(percent, 0, 100);
        if (clamped == _lastProgressPercent)
            return;

        _lastProgressPercent = clamped;
        SetProgressText(PercentStrings[clamped]);
    }

    internal void ResetProgressTextCache()
    {
        _lastProgressPercent = -1;
    }

    private void SetProgressText(string text)
    {
        if (progressText != null)
            progressText.text = text;
    }

    private void OnSlotProcessCompleted(int slotIndex)
    {
        if (slotIndex != SlotIndex || progressFill == null)
            return;

        // Green completion flash then hide.
        flashing = true;
        flashEndTime = Time.time + 0.35f;
        progressFill.color = new Color(0.2f, 1f, 0.35f, 0.95f);
        if (fillRT != null && baseFillHeight > 0) {
            fillRT.sizeDelta = new Vector2(fillWidth, baseFillHeight);
        }
        SetProgressVisible(true);
    }

    private void OnDestroy()
    {
        if (station != null)
            station.OnProcessCompleted -= OnSlotProcessCompleted;
    }

    private void OnDisable()
    {
        // Hide tooltip so it does not get stuck if the panel closes abruptly.
        if (ItemDisplayUI.Instance != null)
            ItemDisplayUI.Instance.HideHover();

        flashing = false;
        ResetProgressTextCache();
        SetProgressVisible(false);
    }
}
