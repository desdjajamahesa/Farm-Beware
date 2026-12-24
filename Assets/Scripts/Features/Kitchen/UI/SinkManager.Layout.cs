using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;
using FarmBeware.Core.Runtime;
using FeaturesCommon.UI;

public partial class SinkManager
{
    public void EnsureRefillWaterButton()
    {
        if (refillWaterButton != null)
        {
            BindRefillWaterButtonListener();
            return;
        }

        Transform existing = FindFirstTransform(transform, "LeftContent/Btn_RefillWater", "Btn_RefillWater", "TopBar/Btn_RefillWater");
        if (existing != null)
        {
            refillWaterButton = existing.GetComponent<Button>();
            refillWaterButtonText = existing.GetComponentInChildren<TextMeshProUGUI>(true);
            StyleRefillWaterButtonRect();
            BindRefillWaterButtonListener();
            return;
        }

        Transform targetParent = FindFirstTransform(transform, "LeftContent", "TopBar");
        if (targetParent == null) targetParent = transform;

        ProceduralUIFactory.CreateButton(
            "Btn_RefillWater", targetParent, Vector2.zero, Vector2.one,
            "Refill Water (100L)", Color.white, 11.5f,
            new Vector2(6f, 2f), new Vector2(-6f, -2f),
            out refillWaterButton, out refillWaterButtonText);
        refillWaterButtonText.fontStyle = FontStyles.Bold;

        BindRefillWaterButtonListener();
        StyleRefillWaterButtonRect();
        UpdateRefillButtonState();
    }

    private void StyleRefillWaterButtonRect()
    {
        if (refillWaterButton == null) return;
        if (refillWaterButton.TryGetComponent<RectTransform>(out var rt))
        {
            Transform leftParent = transform.Find("LeftContent");
            if (leftParent != null && rt.parent != leftParent) rt.SetParent(leftParent, false);
            ProceduralUIFactory.SetAnchoredRect(rt, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(-16f, 42f));
        }

        if (refillWaterButton.TryGetComponent<Image>(out var img))
        {
            _refillButtonImage = img;
            ProceduralUIFactory.ApplyRoundedBar(img, new Color(0.12f, 0.42f, 0.65f, 1f));
        }

        if (refillWaterButtonText != null)
        {
            ProceduralUIFactory.ConfigureLabel(refillWaterButtonText, null, 11.5f, Color.white, refillWaterButtonText.alignment, refillWaterButtonText.fontStyle);
            refillWaterButtonText.enableAutoSizing = true;
            refillWaterButtonText.fontSizeMin = 9.5f;
            refillWaterButtonText.fontSizeMax = 12f;
            refillWaterButtonText.textWrappingMode = TextWrappingModes.Normal;
        }
    }

    /// <summary>
    /// Applies the shared WoodenBoard_TwoColumn theme, English headers, and clean left/right
    /// column alignment onto Panel_Sink while preserving serialized processor/slot bindings.
    /// </summary>
    public void ApplyWoodenBoardTheme()
    {
        if (TryGetComponent<RectTransform>(out var boardRt))
        {
            ProceduralUIFactory.SetAnchoredRect(boardRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1240f, 694f));
        }

        if (!TryGetComponent<Image>(out var bgImg)) bgImg = gameObject.AddComponent<Image>();
        WoodenBoardStyle.ApplyBoardBackground(bgImg);
        bgImg.raycastTarget = true;

        ProceduralUIFactory.EnsureWoodenPlaqueTitle(transform, "KITCHEN SINK", 21f);
        ApplyCloseButtonTheme();

        Transform topBarTr = transform.Find("TopBar");
        if (topBarTr != null) topBarTr.gameObject.SetActive(false);

        ApplyLeftPaneTheme(transform.Find("LeftContent"));
        ApplyRightPaneTheme(transform.Find("RightContent"));
        StyleRefillWaterButtonRect();
    }

    private void ApplyCloseButtonTheme()
    {
        if (closeButton == null)
        {
            Transform cbTr = FindFirstTransform(transform, "CloseButton", "TopBar/CloseButton");
            if (cbTr != null) closeButton = cbTr.GetComponent<Button>();
        }
        if (closeButton == null) return;

        if (closeButton.TryGetComponent<RectTransform>(out var cRt))
        {
            if (cRt.parent != transform) cRt.SetParent(transform, false);
            ProceduralUIFactory.SetAnchoredRect(cRt, WoodenBoardStyle.CloseButtonAnchor, WoodenBoardStyle.CloseButtonAnchor, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(36f, 36f));
        }
        if (closeButton.TryGetComponent<Image>(out var cImg))
        {
            ProceduralUIFactory.ApplyRoundedBar(cImg, WoodenBoardStyle.BtnDanger);
        }
        var cTmp = closeButton.GetComponentInChildren<TextMeshProUGUI>(true);
        ProceduralUIFactory.ConfigureLabel(cTmp, "X", 18f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
    }

    private static void ApplyLeftPaneTheme(Transform leftTr)
    {
        if (leftTr == null) return;

        WoodenBoardStyle.SetAnchorRegion(leftTr.GetComponent<RectTransform>(),
            WoodenBoardStyle.LeftPaneMin, WoodenBoardStyle.LeftPaneMax, 8f, 8f, 8f, 8f);
        if (leftTr.TryGetComponent<Image>(out var lImg))
        {
            ProceduralUIFactory.ApplyRoundedBar(lImg, WoodenBoardStyle.DarkOakOverlay);
        }

        Transform invLabelTr = leftTr.Find("PlayerInventoryLabel");
        if (invLabelTr != null)
        {
            if (invLabelTr.TryGetComponent<RectTransform>(out var ilRt))
            {
                ProceduralUIFactory.SetAnchoredRect(ilRt, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(-16f, 26f));
            }
            if (invLabelTr.TryGetComponent<TextMeshProUGUI>(out var ilTmp))
            {
                ProceduralUIFactory.ConfigureLabel(ilTmp, "PLAYER INVENTORY", 14f, WoodenBoardStyle.TextGoldAccent, TextAlignmentOptions.Center, FontStyles.Bold);
            }
        }

        Transform gridTr = leftTr.Find("PlayerInventoryGrid");
        if (gridTr != null)
        {
            if (gridTr.TryGetComponent<RectTransform>(out var gRt))
            {
                ProceduralUIFactory.SetAnchoredRect(gRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -36f), new Vector2(252f, 252f));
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

        Transform descPanelTr = leftTr.Find("ItemDescriptionPanel");
        if (descPanelTr == null) return;

        if (descPanelTr.TryGetComponent<RectTransform>(out var dpRt))
        {
            ProceduralUIFactory.SetAnchoredRect(dpRt, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 58f), new Vector2(-16f, 150f));
        }
        if (descPanelTr.TryGetComponent<Image>(out var dpImg))
        {
            ProceduralUIFactory.ApplyRoundedBar(dpImg, WoodenBoardStyle.DarkOakSubtle);
        }
        if (descPanelTr.TryGetComponent<VerticalLayoutGroup>(out var dVlg))
        {
            ProceduralUIFactory.ConfigureVerticalLayout(dVlg, 10, 8, 4f, true, true, true, false);
        }

        Transform nameTr = descPanelTr.Find("ItemNameText");
        if (nameTr != null)
        {
            if (nameTr.TryGetComponent<TextMeshProUGUI>(out var nTmp))
            {
                ProceduralUIFactory.ConfigureLabel(nTmp, null, 13f, WoodenBoardStyle.TextGoldAccent, nTmp.alignment, FontStyles.Bold);
            }
            ProceduralUIFactory.EnsureLayoutHeight(nameTr, preferredHeight: 22f);
        }

        Transform dTextTr = descPanelTr.Find("DescriptionText");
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
            ProceduralUIFactory.EnsureLayoutHeight(dTextTr, minHeight: 72f, flexibleHeight: 1f);
        }
    }

    private static void ApplyRightPaneTheme(Transform rightTr)
    {
        if (rightTr == null) return;

        WoodenBoardStyle.SetAnchorRegion(rightTr.GetComponent<RectTransform>(),
            WoodenBoardStyle.RightPaneMin, WoodenBoardStyle.RightPaneMax, 10f, 8f, 10f, 8f);
        if (rightTr.TryGetComponent<Image>(out var rImg))
        {
            ProceduralUIFactory.ApplyRoundedBar(rImg, WoodenBoardStyle.DarkOakOverlay);
        }
        if (rightTr.TryGetComponent<VerticalLayoutGroup>(out var rVlg))
        {
            rVlg.childAlignment = TextAnchor.MiddleCenter;
            ProceduralUIFactory.ConfigureVerticalLayout(rVlg, 16, 14, rVlg.spacing, true, true, true, true);
        }

        Transform procTr = rightTr.Find("ProcessContainer");
        if (procTr == null) return;

        if (procTr.TryGetComponent<Image>(out var pImg))
        {
            ProceduralUIFactory.ApplyRoundedBar(pImg, WoodenBoardStyle.DarkOakSubtle);
        }
        if (procTr.TryGetComponent<VerticalLayoutGroup>(out var pVlg))
        {
            ProceduralUIFactory.ConfigureVerticalLayout(pVlg, 20, 14, 10f, true, true, true, false);
        }

        ApplyTmpColor(procTr, "SectionTitle", WoodenBoardStyle.TextGoldAccent, "WASHING PROCESS");
        StyleSinkSlotColumn(procTr.Find("SlotRow/InputColumn"), "InputSlot", "InputLabel", "Dirty", WoodenBoardStyle.TextMutedWarm);
        StyleSinkSlotColumn(procTr.Find("SlotRow/OutputColumn"), "OutputSlot", "OutputLabel", "Clean", WoodenBoardStyle.TextGoldAccent);
        ApplyTmpColor(procTr, "FlowIndicator/ArrowDown", WoodenBoardStyle.TextGoldAccent);
        ApplyTmpColor(procTr, "FlowIndicator/FlowLabel", WoodenBoardStyle.TextMutedWarm, "Wash Process");

        Transform progBgTr = procTr.Find("ProgressSection/ProgressBg");
        if (progBgTr != null && progBgTr.TryGetComponent<Image>(out var progBg))
        {
            ProceduralUIFactory.ApplyRoundedBar(progBg, WoodenBoardStyle.DarkOakInput);
        }

        ApplyTmpColor(procTr, "ProgressSection/ProgressInfo/PercentText", WoodenBoardStyle.TextCream);
        ApplyTmpColor(procTr, "ProgressSection/ProgressInfo/TimeText", WoodenBoardStyle.TextMutedWarm);
        ApplyTmpColor(procTr, "ProgressSection/StatusText", WoodenBoardStyle.TextCream);
    }

    private static void StyleSinkSlotColumn(Transform colTr, string slotName, string innerLabelName, string englishLabel, Color labelColor)
    {
        if (colTr == null) return;
        Transform slotTr = colTr.Find(slotName);
        if (slotTr != null && slotTr.TryGetComponent<Image>(out var sImg))
        {
            ProceduralUIFactory.ApplyRoundedBar(sImg, WoodenBoardStyle.DarkOakInput);
        }
        ApplyTmpColor(slotTr, innerLabelName, labelColor, englishLabel);
        ApplyTmpColor(colTr, "SlotLabel", labelColor, englishLabel);
    }

    private static void ApplyTmpColor(Transform root, string path, Color color, string text = null)
    {
        if (root == null) return;
        Transform tr = root.Find(path);
        if (tr != null && tr.TryGetComponent<TextMeshProUGUI>(out var tmp))
        {
            if (text != null) tmp.text = text;
            tmp.color = color;
        }
    }

    private static Transform FindFirstTransform(Transform root, string p1, string p2, string p3 = null)
    {
        if (root == null) return null;
        Transform tr = root.Find(p1);
        if (tr != null) return tr;
        if (p2 != null)
        {
            tr = root.Find(p2);
            if (tr != null) return tr;
        }
        return p3 != null ? root.Find(p3) : null;
    }

    private void CreateSlotUI(InventorySlot slot, int index)
    {
        var slotGO = new GameObject($"Slot_{index}", typeof(RectTransform), typeof(Image), typeof(Button));
        slotGO.transform.SetParent(playerInventoryGrid, false);
        slotGO.GetComponent<RectTransform>().sizeDelta = new Vector2(56f, 56f);
        ProceduralUIFactory.ApplyRoundedBar(slotGO.GetComponent<Image>(), WoodenBoardStyle.DarkOakInput);

        var iconImg = ProceduralUIFactory.CreateImage("Icon", slotGO.transform, new Vector2(0.09f, 0.09f), new Vector2(0.91f, 0.91f));
        var qtyTmp = ProceduralUIFactory.CreateLabel("Qty", slotGO.transform, Vector2.zero, Vector2.one,
            "", 14f, Color.white, TextAlignmentOptions.BottomRight);
        qtyTmp.gameObject.SetActive(false);

        var dirtyGO = ProceduralUIFactory.CreatePanel("DirtyBadge", slotGO.transform,
            new Vector2(0.65f, 0.65f), new Vector2(1f, 1f), new Color(1f, 0.5f, 0f, 0.9f), true);
        ProceduralUIFactory.CreateLabel("!", dirtyGO.transform, Vector2.zero, Vector2.one,
            "!", 16f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
        dirtyGO.SetActive(false);

        if (index < 4)
        {
            ProceduralUIFactory.CreateLabel("HotbarBadge", slotGO.transform, new Vector2(0f, 0.65f), new Vector2(0.45f, 1f),
                $"H{index + 1}", 12f, new Color(0.35f, 0.85f, 1f, 0.95f), TextAlignmentOptions.TopLeft, FontStyles.Bold);
        }

        int hoverIndex = index;
        var trigger = slotGO.AddComponent<EventTrigger>();

        var enterEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
        enterEntry.callback.AddListener((_) =>
        {
            if (playerInventory != null && hoverIndex >= 0 && hoverIndex < playerInventory.slots.Count)
            {
                ShowItemDescription(playerInventory.slots[hoverIndex].item);
            }
        });
        trigger.triggers.Add(enterEntry);

        var exitEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
        exitEntry.callback.AddListener((_) => ShowItemDescription(null));
        trigger.triggers.Add(exitEntry);

        var dragHandler = slotGO.AddComponent<SinkDragDropHandler>();
        dragHandler.slotType = SinkDragDropHandler.SlotType.PlayerInventory;
        dragHandler.sinkManager = this;
        dragHandler.inventoryIndex = index;

        var view = new CachedSinkSlotView
        {
            Root = slotGO,
            IconImg = iconImg,
            QtyTmp = qtyTmp,
            DirtyBadge = dirtyGO
        };
        UpdateSlotUI(view, slot);
        _cachedSlotViews.Add(view);
        spawnedSlots.Add(slotGO);
    }

    private void UpdateSlotUI(CachedSinkSlotView view, InventorySlot slot)
    {
        if (view == null || view.Root == null) return;
        ItemData item = slot != null ? slot.item : null;
        int qty = slot != null ? slot.quantity : 0;
        bool dirty = item != null && IsDirty(item);

        if (view.LastItem != item)
        {
            view.LastItem = item;
            ApplySlotSprite(view.IconImg, item);
        }

        if (view.LastQty != qty)
        {
            view.LastQty = qty;
            bool showQty = qty > 1;
            if (view.QtyTmp.gameObject.activeSelf != showQty) view.QtyTmp.gameObject.SetActive(showQty);
            if (showQty) view.QtyTmp.text = qty.ToString();
        }

        if (view.LastDirty != dirty)
        {
            view.LastDirty = dirty;
            if (view.DirtyBadge.activeSelf != dirty) view.DirtyBadge.SetActive(dirty);
        }
    }
}
