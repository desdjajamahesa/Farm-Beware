using UnityEngine;
using UnityEngine.UI;
using TMPro;
using FarmBeware.Core.Runtime;
using FeaturesCommon.UI;
using FeaturesKitchen;

public partial class StoveUIManager
{
    #region 3-Burner Multi-Slot UI Hub

    /// <summary>
    /// Ensures the 3-Burner Multi-Slot UI hub exists and cards are instantiated.
    /// Replaces old single-slot output with 3 dedicated burner status cards.
    /// </summary>
    private void EnsureBurnerUI()
    {
        if (burnerHubRoot != null) return;

        Transform parentZone = null;
        if (cookedSlotRoot != null)
        {
            parentZone = cookedSlotRoot.transform.parent;
            cookedSlotRoot.SetActive(false); // Hide old single-slot HearthTray
        }
        else if (panelStove != null)
        {
            parentZone = panelStove.transform.Find("RightContent/BottomCookZone");
        }

        if (parentZone == null) return;

        Transform existing = parentZone.Find("BurnerHubZone");
        if (existing != null)
        {
            burnerHubRoot = existing.gameObject;
            BindBurnerSlotUIs(burnerHubRoot);
            AlignBottomCookZoneLayout();
            return;
        }

        GameObject hubGO = new GameObject("BurnerHubZone", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        hubGO.transform.SetParent(parentZone, false);
        burnerHubRoot = hubGO;
        ProceduralUIFactory.SetAnchoredRect(hubGO.GetComponent<RectTransform>(),
            new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(368f, 96f));
        ProceduralUIFactory.ConfigureHorizontalLayout(
            hubGO.GetComponent<HorizontalLayoutGroup>(), 0, 0, 6f, TextAnchor.MiddleLeft, false, false, false, false);

        for (int i = 0; i < KitchenStove.MaxCookingSlots; i++)
        {
            burnerSlotUIs[i] = CreateBurnerCard(hubGO.transform, i);
        }

        AlignBottomCookZoneLayout();
    }

    private BurnerSlotUI CreateBurnerCard(Transform parent, int slotIndex)
    {
        var bg = ProceduralUIFactory.CreatePanel($"BurnerCard_{slotIndex + 1}", parent, Vector2.zero, Vector2.one, WoodenBoardStyle.DarkOakSubtle).GetComponent<Image>();
        var cardGO = bg.gameObject;
        cardGO.GetComponent<RectTransform>().sizeDelta = new Vector2(88f, 90f);
        TMP_FontAsset fontAsset = resultName != null ? resultName.font : null;

        var titleTmp = ProceduralUIFactory.CreateLabel("Title", cardGO.transform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            $"Burner {slotIndex + 1}", 11f, WoodenBoardStyle.TextMutedWarm, TextAlignmentOptions.Center, FontStyles.Bold, wordWrap: false);
        if (fontAsset != null) titleTmp.font = fontAsset;
        ProceduralUIFactory.SetAnchoredRect(titleTmp.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(-8f, 16f));

        var midRowGO = ProceduralUIFactory.CreateContainer("MidRow", cardGO.transform, new Vector2(0f, 1f), new Vector2(1f, 1f));
        ProceduralUIFactory.SetAnchoredRect(midRowGO.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(-8f, 32f));

        var iconImg = ProceduralUIFactory.CreateImage("Icon", midRowGO.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), false);
        ProceduralUIFactory.SetAnchoredRect(iconImg.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(2f, 0f), new Vector2(28f, 28f));
        iconImg.enabled = false;

        var statusTmp = ProceduralUIFactory.CreateLabelOffset("StatusText", midRowGO.transform, Vector2.zero, Vector2.one, 34f, 0f, 0f, 0f,
            "Empty\n<color=#22C55E>Ready</color>", 10f, Color.white, TextAlignmentOptions.MidlineLeft, overflowMode: TextOverflowModes.Ellipsis);
        if (fontAsset != null) statusTmp.font = fontAsset;
        statusTmp.lineSpacing = -15f;

        var barTrack = ProceduralUIFactory.CreateProgressBar("ProgressBar", cardGO.transform, Vector2.zero, new Vector2(1f, 0f),
            new Color(0.18f, 0.22f, 0.30f, 1f), new Color(0.96f, 0.62f, 0.04f, 1f), out Image barFillImg, useFilledImage: true);
        ProceduralUIFactory.SetAnchoredRect(barTrack.rectTransform, Vector2.zero, new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 28f), new Vector2(-12f, 4f));
        barFillImg.sprite = GetWhiteSprite();
        barFillImg.type = Image.Type.Filled;
        barFillImg.fillAmount = 0f;
        barTrack.gameObject.SetActive(false);

        int capturedIdx = slotIndex;
        GameObject btnGO = ProceduralUIFactory.CreateButton("ActionButton", cardGO.transform, Vector2.zero, new Vector2(1f, 0f),
            "", new Color(0.3f, 0.35f, 0.42f, 1f), 10f, Vector2.zero, Vector2.zero, out Button btn, out TextMeshProUGUI btnLabelTmp);
        ProceduralUIFactory.SetAnchoredRect(btnGO.GetComponent<RectTransform>(), Vector2.zero, new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 4f), new Vector2(-12f, 22f));
        btn.onClick.AddListener(() => OnBurnerActionClicked(capturedIdx));
        btnLabelTmp.gameObject.name = "Label";
        btnLabelTmp.fontStyle = FontStyles.Bold;
        if (fontAsset != null) btnLabelTmp.font = fontAsset;
        btnGO.SetActive(false);

        return new BurnerSlotUI
        {
            slotIndex = slotIndex,
            root = cardGO,
            background = bg,
            titleText = titleTmp,
            iconImage = iconImg,
            statusText = statusTmp,
            progressBarRoot = barTrack.gameObject,
            progressBarFill = barFillImg,
            actionButton = btn,
            actionButtonText = btnLabelTmp,
            actionButtonImage = btnGO.GetComponent<Image>()
        };
    }

    private void BindBurnerSlotUIs(GameObject hubGO)
    {
        for (int i = 0; i < KitchenStove.MaxCookingSlots; i++)
        {
            var card = hubGO.transform.Find($"BurnerCard_{i + 1}");
            if (card != null)
            {
                var bg = card.GetComponent<Image>();
                var titleTmp = card.Find("Title")?.GetComponent<TextMeshProUGUI>();
                var iconImg = card.Find("MidRow/Icon")?.GetComponent<Image>();
                var statusTmp = card.Find("MidRow/StatusText")?.GetComponent<TextMeshProUGUI>();
                var barRoot = card.Find("ProgressBar")?.gameObject;
                var barFillImg = card.Find("ProgressBar/Fill")?.GetComponent<Image>();
                if (barFillImg != null)
                {
                    if (barFillImg.sprite == null)
                        barFillImg.sprite = GetWhiteSprite();
                    barFillImg.type = Image.Type.Filled;
                    barFillImg.fillMethod = Image.FillMethod.Horizontal;
                    barFillImg.fillOrigin = (int)Image.OriginHorizontal.Left;
                }
                var btn = card.Find("ActionButton")?.GetComponent<Button>();
                var btnImg = card.Find("ActionButton")?.GetComponent<Image>();
                var btnLabelTmp = card.Find("ActionButton/Label")?.GetComponent<TextMeshProUGUI>();

                if (btn != null)
                {
                    int capturedIdx = i;
                    btn.onClick.RemoveAllListeners();
                    btn.onClick.AddListener(() => OnBurnerActionClicked(capturedIdx));
                }

                burnerSlotUIs[i] = new BurnerSlotUI
                {
                    slotIndex = i,
                    root = card.gameObject,
                    background = bg,
                    titleText = titleTmp,
                    iconImage = iconImg,
                    statusText = statusTmp,
                    progressBarRoot = barRoot,
                    progressBarFill = barFillImg,
                    actionButton = btn,
                    actionButtonText = btnLabelTmp,
                    actionButtonImage = btnImg
                };
            }
            else if (burnerSlotUIs[i] == null)
            {
                burnerSlotUIs[i] = CreateBurnerCard(hubGO.transform, i);
            }
        }
    }

    #endregion

    #region Cooked Output Slot Presentation (Legacy Support)

    private void EnsureCookedSlotUI()
    {
        if (cookedSlotRoot != null)
        {
            if (collectCookedButton != null)
            {
                collectCookedButton.onClick.RemoveListener(OnCollectClicked);
                collectCookedButton.onClick.AddListener(OnCollectClicked);
            }
            var existingSlotBtn = cookedSlotRoot.transform.Find("SlotBox")?.GetComponent<Button>();
            if (existingSlotBtn != null)
            {
                existingSlotBtn.onClick.RemoveListener(OnCollectClicked);
                existingSlotBtn.onClick.AddListener(OnCollectClicked);
            }
            return;
        }

        Transform rightContent = panelStove != null ? panelStove.transform.Find("RightContent") : null;
        if (rightContent == null) return;

        Transform found = rightContent.Find("CookedOutputSlotZone");
        if (found != null)
        {
            cookedSlotRoot = found.gameObject;
            cookedSlotIcon = found.Find("SlotBox/Icon")?.GetComponent<Image>();
            cookedSlotCountText = found.Find("SlotBox/Count")?.GetComponent<TextMeshProUGUI>();
            collectCookedButton = found.Find("CollectButton")?.GetComponent<Button>();
            collectButtonText = collectCookedButton != null ? collectCookedButton.GetComponentInChildren<TextMeshProUGUI>() : null;
            if (collectCookedButton != null)
            {
                collectCookedButton.onClick.RemoveListener(OnCollectClicked);
                collectCookedButton.onClick.AddListener(OnCollectClicked);
            }
            return;
        }
    }


    private bool _woodenThemeApplied = false;

    /// <summary>
    /// Applies the shared WoodenBoard_TwoColumn styling and aligns Left (Recipe List) / Right (Details & Burners)
    /// panes cleanly inside the gold trim borders without breaking serialized scene references.
    /// </summary>
    public void ApplyWoodenBoardTheme()
    {
        if (panelStove == null) return;

        var boardRt = panelStove.GetComponent<RectTransform>();
        if (boardRt != null)
        {
            boardRt.anchorMin = new Vector2(0.5f, 0.5f);
            boardRt.anchorMax = new Vector2(0.5f, 0.5f);
            boardRt.pivot = new Vector2(0.5f, 0.5f);
            boardRt.anchoredPosition = Vector2.zero;
            boardRt.sizeDelta = new Vector2(1240f, 694f);
        }

        var bgImg = ProceduralUIFactory.EnsureComponent<Image>(panelStove);
        WoodenBoardStyle.ApplyBoardBackground(bgImg);

        // Align Left Column (direct child hosting recipeListContent)
        Transform leftRoot = FindDirectChildAncestor(panelStove.transform, recipeListContent)
            ?? panelStove.transform.Find("LeftContent")
            ?? panelStove.transform.Find("RecipeListPanel");
        if (leftRoot != null && leftRoot != panelStove.transform)
        {
            WoodenBoardStyle.SetAnchorRegion(leftRoot.GetComponent<RectTransform>(), WoodenBoardStyle.LeftPaneMin, WoodenBoardStyle.LeftPaneMax, 8f, 8f, 8f, 8f);
            if (leftRoot.TryGetComponent<Image>(out var lImg))
            {
                lImg.color = WoodenBoardStyle.DarkOakOverlay;
            }
        }

        // Align Right Column
        Transform rightRoot = panelStove.transform.Find("RightContent");
        if (rightRoot != null)
        {
            WoodenBoardStyle.SetAnchorRegion(rightRoot.GetComponent<RectTransform>(), WoodenBoardStyle.RightPaneMin, WoodenBoardStyle.RightPaneMax, 10f, 8f, 10f, 8f);
            if (rightRoot.TryGetComponent<Image>(out var rImg))
            {
                rImg.color = WoodenBoardStyle.DarkOakOverlay;
            }
        }

        // Suppress legacy flat header bar if present on panelStove
        if (!_woodenThemeApplied)
        {
            string[] legacyHeaders = { "Header", "HeaderBar", "TitleBar", "TopBar" };
            for (int i = 0; i < legacyHeaders.Length; i++)
            {
                Transform h = panelStove.transform.Find(legacyHeaders[i]);
                if (h != null) h.gameObject.SetActive(false);
            }
            _woodenThemeApplied = true;
        }

        // Title inside the protruding wooden plaque
        ProceduralUIFactory.EnsureWoodenPlaqueTitle(panelStove.transform, "KITCHEN STOVE", 21f);

        // Place Close button in upper-right rim corner
        if (closeButton != null)
        {
            var cRt = closeButton.GetComponent<RectTransform>();
            if (cRt != null)
            {
                if (cRt.parent != panelStove.transform)
                    cRt.SetParent(panelStove.transform, false);
                cRt.anchorMin = WoodenBoardStyle.CloseButtonAnchor;
                cRt.anchorMax = WoodenBoardStyle.CloseButtonAnchor;
                cRt.pivot = new Vector2(0.5f, 0.5f);
                cRt.anchoredPosition = Vector2.zero;
                cRt.sizeDelta = new Vector2(36f, 36f);
            }
            if (closeButton.TryGetComponent<Image>(out var cImg))
            {
                cImg.color = WoodenBoardStyle.BtnDanger;
            }
        }

        AlignBottomCookZoneLayout();
    }

    private void AlignBottomCookZoneLayout()
    {
        if (burnerHubRoot != null)
        {
            if (burnerHubRoot.TryGetComponent<RectTransform>(out var hubRt))
            {
                hubRt.anchorMin = new Vector2(0f, 0.5f);
                hubRt.anchorMax = new Vector2(0f, 0.5f);
                hubRt.pivot = new Vector2(0f, 0.5f);
                hubRt.anchoredPosition = new Vector2(12f, 0f);
                hubRt.sizeDelta = new Vector2(368f, 96f);
            }

            if (burnerHubRoot.TryGetComponent<HorizontalLayoutGroup>(out var hlg))
            {
                hlg.childAlignment = TextAnchor.MiddleLeft;
                hlg.spacing = 6f;
            }
        }

        if (cookButton != null && cookButton.TryGetComponent<RectTransform>(out var cookRt))
        {
            cookRt.anchorMin = new Vector2(1f, 0.5f);
            cookRt.anchorMax = new Vector2(1f, 0.5f);
            cookRt.pivot = new Vector2(1f, 0.5f);
            cookRt.anchoredPosition = new Vector2(-12f, 0f);
            cookRt.sizeDelta = new Vector2(240f, 48f);

            if (cookButtonText != null)
            {
                cookButtonText.enableAutoSizing = true;
                cookButtonText.fontSizeMin = 11f;
                cookButtonText.fontSizeMax = 15f;
                cookButtonText.overflowMode = TextOverflowModes.Ellipsis;

                if (cookButtonText.TryGetComponent<RectTransform>(out var cookTextRt))
                {
                    cookTextRt.offsetMin = new Vector2(8f, 4f);
                    cookTextRt.offsetMax = new Vector2(-8f, -4f);
                }
            }
        }

        if (cookingProgressBar != null && cookingProgressBar.TryGetComponent<RectTransform>(out var barRt))
        {
            barRt.anchoredPosition = new Vector2(-12f, 30f);
            barRt.sizeDelta = new Vector2(240f, 6f);
        }
    }

    private static Transform FindDirectChildAncestor(Transform root, Transform descendant)
    {
        if (root == null || descendant == null) return null;
        Transform curr = descendant;
        while (curr != null && curr.parent != null)
        {
            if (curr.parent == root) return curr;
            curr = curr.parent;
        }
        return null;
    }

    private static Sprite _whiteSprite;
    public static Sprite GetWhiteSprite()
    {
        if (_whiteSprite == null)
        {
            var tex = Texture2D.whiteTexture;
            _whiteSprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
        }
        return _whiteSprite;
    }

    private static void SafeDestroy(GameObject go) => RuntimeUnityHelpers.SafeDestroy(go);

    #endregion

}
