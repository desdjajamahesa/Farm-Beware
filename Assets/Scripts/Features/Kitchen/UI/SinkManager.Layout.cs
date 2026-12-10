using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;
using FarmBeware.Core.Runtime;

public partial class SinkManager
{
    public void EnsureRefillWaterButton()
    {
        if (refillWaterButton != null)
        {
            BindRefillWaterButtonListener();
            return;
        }

        Transform existing = transform.Find("LeftContent/Btn_RefillWater")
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

        var btnGO = new GameObject("Btn_RefillWater", typeof(RectTransform), typeof(Image), typeof(Button));
        btnGO.transform.SetParent(targetParent, false);

        refillWaterButton = btnGO.GetComponent<Button>();
        BindRefillWaterButtonListener();

        var textGO = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        textGO.transform.SetParent(btnGO.transform, false);
        var textRT = textGO.GetComponent<RectTransform>();
        textRT.anchorMin = Vector2.zero;
        textRT.anchorMax = Vector2.one;
        textRT.offsetMin = new Vector2(6f, 2f);
        textRT.offsetMax = new Vector2(-6f, -2f);

        refillWaterButtonText = textGO.GetComponent<TextMeshProUGUI>();
        refillWaterButtonText.text = "Refill Water (100L)";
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
        if (refillWaterButton.TryGetComponent<RectTransform>(out var rt))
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
            _refillButtonImage = img;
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
        if (TryGetComponent<RectTransform>(out var boardRt))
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
            Transform cbTr = transform.Find("CloseButton") ?? transform.Find("TopBar/CloseButton");
            if (cbTr != null) closeButton = cbTr.GetComponent<Button>();
        }
        if (closeButton == null) return;

        if (closeButton.TryGetComponent<RectTransform>(out var cRt))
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

    private static void ApplyLeftPaneTheme(Transform leftTr)
    {
        if (leftTr == null) return;

        WoodenBoardStyle.SetAnchorRegion(leftTr.GetComponent<RectTransform>(),
            WoodenBoardStyle.LeftPaneMin, WoodenBoardStyle.LeftPaneMax, 8f, 8f, 8f, 8f);
        if (leftTr.TryGetComponent<Image>(out var lImg))
        {
            lImg.sprite = ProceduralUIAssetCache.GetRoundedBarSprite();
            lImg.type = Image.Type.Sliced;
            lImg.color = WoodenBoardStyle.DarkOakOverlay;
        }

        Transform invLabelTr = leftTr.Find("PlayerInventoryLabel");
        if (invLabelTr != null)
        {
            if (invLabelTr.TryGetComponent<RectTransform>(out var ilRt))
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

        Transform gridTr = leftTr.Find("PlayerInventoryGrid");
        if (gridTr != null)
        {
            if (gridTr.TryGetComponent<RectTransform>(out var gRt))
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

        Transform descPanelTr = leftTr.Find("ItemDescriptionPanel");
        if (descPanelTr == null) return;

        if (descPanelTr.TryGetComponent<RectTransform>(out var dpRt))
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

        Transform nameTr = descPanelTr.Find("ItemNameText");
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
            var dLe = dTextTr.GetComponent<LayoutElement>() ?? dTextTr.gameObject.AddComponent<LayoutElement>();
            dLe.minHeight = 72f;
            dLe.flexibleHeight = 1f;
        }
    }

    private static void ApplyRightPaneTheme(Transform rightTr)
    {
        if (rightTr == null) return;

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

        Transform procTr = rightTr.Find("ProcessContainer");
        if (procTr == null) return;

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

    private static void StyleSinkSlotColumn(Transform colTr, string slotName, string innerLabelName, string englishLabel, Color labelColor)
    {
        if (colTr == null) return;
        Transform slotTr = colTr.Find(slotName);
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

    private void CreateSlotUI(InventorySlot slot, int index)
    {
        var slotGO = new GameObject($"Slot_{index}", typeof(RectTransform), typeof(Image), typeof(Button));
        slotGO.transform.SetParent(playerInventoryGrid, false);
        slotGO.GetComponent<RectTransform>().sizeDelta = new Vector2(56f, 56f);

        var slotImg = slotGO.GetComponent<Image>();
        slotImg.sprite = ProceduralUIAssetCache.GetRoundedBarSprite();
        slotImg.type = Image.Type.Sliced;
        slotImg.color = WoodenBoardStyle.DarkOakInput;

        var iconGO = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        iconGO.transform.SetParent(slotGO.transform, false);
        var iconRT = iconGO.GetComponent<RectTransform>();
        iconRT.anchorMin = new Vector2(0.09f, 0.09f);
        iconRT.anchorMax = new Vector2(0.91f, 0.91f);
        iconRT.sizeDelta = Vector2.zero;

        var iconImg = iconGO.GetComponent<Image>();
        iconImg.preserveAspect = true;
        iconImg.raycastTarget = false;
        ApplySlotSprite(iconImg, slot.item);

        if (slot.quantity > 1)
        {
            var qtyGO = new GameObject("Qty", typeof(RectTransform), typeof(TextMeshProUGUI));
            qtyGO.transform.SetParent(slotGO.transform, false);
            var qtyRT = qtyGO.GetComponent<RectTransform>();
            qtyRT.anchorMin = Vector2.zero;
            qtyRT.anchorMax = Vector2.one;
            qtyRT.sizeDelta = Vector2.zero;

            var qtyTMP = qtyGO.GetComponent<TextMeshProUGUI>();
            qtyTMP.text = slot.quantity.ToString();
            qtyTMP.fontSize = 14;
            qtyTMP.color = Color.white;
            qtyTMP.alignment = TextAlignmentOptions.BottomRight;
        }

        if (slot.item != null && IsDirty(slot.item))
        {
            var dirtyGO = new GameObject("DirtyBadge", typeof(RectTransform), typeof(Image));
            dirtyGO.transform.SetParent(slotGO.transform, false);
            var dirtyRT = dirtyGO.GetComponent<RectTransform>();
            dirtyRT.anchorMin = new Vector2(0.65f, 0.65f);
            dirtyRT.anchorMax = new Vector2(1f, 1f);
            dirtyRT.sizeDelta = Vector2.zero;
            dirtyGO.GetComponent<Image>().color = new Color(1f, 0.5f, 0f, 0.9f);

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

        spawnedSlots.Add(slotGO);
    }
}
