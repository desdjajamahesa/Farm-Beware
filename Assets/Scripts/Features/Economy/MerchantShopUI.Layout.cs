using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using FarmBeware.Core.Runtime;
using FeaturesCommon.UI;
using FeaturesEconomy.Core;

namespace FeaturesEconomy
{
    public partial class MerchantShopUI
    {
        public void ResolveReferencesAndBind()
        {
            if (shopPanel == null)
            {
                var uiCanvasGO = GameObject.Find("UI_Canvas");
                if (uiCanvasGO != null)
                {
                    var tr = uiCanvasGO.transform.Find("Panel_MerchantShop");
                    if (tr != null) shopPanel = tr.gameObject;
                }

                if (shopPanel == null)
                {
                    var canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                    foreach (var c in canvases)
                    {
                        var tr = c.transform.Find("Panel_MerchantShop");
                        if (tr != null)
                        {
                            shopPanel = tr.gameObject;
                            break;
                        }
                    }
                }
            }

            if (shopPanel == null) return;

            var cardTr = shopPanel.transform.Find("ShopModalCard");
            if (cardTr == null) return;

            ApplyWoodenBoardLayout();
            UnbindStaticButtonListeners();

            // 1. Close [X] Button
            if (closeButton == null)
            {
                var tr = cardTr.Find("HeaderBar/Btn_XClose");
                if (tr != null) closeButton = tr.GetComponent<Button>();
            }
            if (closeButton != null)
            {
                closeButton.onClick.RemoveListener(CloseShop);
                closeButton.onClick.AddListener(CloseShop);
                _boundCloseButton = closeButton;
            }

            // 2. Bottom Close Button
            if (bottomCloseButton == null)
            {
                var tr = cardTr.Find("BottomBar/Btn_CloseShop");
                if (tr != null) bottomCloseButton = tr.GetComponent<Button>();
            }
            if (bottomCloseButton != null)
            {
                bottomCloseButton.onClick.RemoveListener(CloseShop);
                bottomCloseButton.onClick.AddListener(CloseShop);
                _boundBottomCloseButton = bottomCloseButton;
            }

            // 3. Backdrop Dimmer Button
            if (backdropButton == null)
            {
                var tr = shopPanel.transform.Find("BackdropDimmer");
                if (tr != null) backdropButton = tr.GetComponent<Button>();
            }
            if (backdropButton != null)
            {
                backdropButton.onClick.RemoveListener(CloseShop);
                backdropButton.onClick.AddListener(CloseShop);
                _boundBackdropButton = backdropButton;
            }

            // 4. Buy Tab Button
            if (buyTabButton == null)
            {
                var tr = cardTr.Find("TabsBar/Tab_Buy");
                if (tr != null) buyTabButton = tr.GetComponent<Button>();
            }
            if (buyTabButton != null)
            {
                buyTabImage = buyTabButton.GetComponent<Image>();
                buyTabButton.onClick.RemoveListener(HandleBuyTabClicked);
                buyTabButton.onClick.AddListener(HandleBuyTabClicked);
                _boundBuyTabButton = buyTabButton;
            }

            // 5. Sell Tab Button
            if (sellTabButton == null)
            {
                var tr = cardTr.Find("TabsBar/Tab_Sell");
                if (tr != null) sellTabButton = tr.GetComponent<Button>();
            }
            if (sellTabButton != null)
            {
                sellTabImage = sellTabButton.GetComponent<Image>();
                sellTabButton.onClick.RemoveListener(HandleSellTabClicked);
                sellTabButton.onClick.AddListener(HandleSellTabClicked);
                _boundSellTabButton = sellTabButton;
            }

            // 6. Gold Text
            if (goldBalanceText == null)
            {
                var tr = cardTr.Find("GoldPill/GoldText");
                if (tr != null) goldBalanceText = tr.GetComponent<TextMeshProUGUI>();
            }

            // 7. ScrollRect & Containers
            if (scrollRect == null)
            {
                var tr = cardTr.Find("ItemScrollView");
                if (tr != null) scrollRect = tr.GetComponent<ScrollRect>();
            }
            if (scrollRect != null && scrollRect.viewport != null)
            {
                if (buyContentContainer == null)
                    buyContentContainer = scrollRect.viewport.Find("BuyContent");
                if (sellContentContainer == null)
                    sellContentContainer = scrollRect.viewport.Find("SellContent");

                var srt = scrollRect.GetComponent<RectTransform>();
                if (srt != null)
                {
                    WoodenBoardStyle.SetAnchorRegion(srt, WoodenBoardStyle.RightPaneMin, WoodenBoardStyle.RightPaneMax, 10f, 8f, 10f, 8f);
                }
            }

            // 8. Category Filter Bar (Vertical stack in Left Column: All, Weapons & Armor, Seeds, Supplies)
            categoryFilterBar = cardTr.Find("CategoryFilterBar");
            if (categoryFilterBar == null)
            {
                GameObject filterBarGO = ProceduralUIFactory.CreateContainer("CategoryFilterBar", cardTr, Vector2.zero, Vector2.one);
                categoryFilterBar = filterBarGO.transform;

                WoodenBoardStyle.SetAnchorRegion(filterBarGO.GetComponent<RectTransform>(),
                    new Vector2(WoodenBoardStyle.LeftPaneMin.x, 0.245f),
                    new Vector2(WoodenBoardStyle.LeftPaneMax.x, 0.612f),
                    10f, 4f, 10f, 4f);

                var fLayout = filterBarGO.AddComponent<VerticalLayoutGroup>();
                ProceduralUIFactory.ConfigureVerticalLayout(fLayout, 0, 0, 8f, true, true, true, true);
                fLayout.childAlignment = TextAnchor.UpperCenter;

                string[] labels = new string[] { "ALL", "WEAPONS & ARMOR", "SEEDS", "SUPPLIES" };
                ShopCategoryFilter[] filterEnums = new ShopCategoryFilter[] {
                    ShopCategoryFilter.All,
                    ShopCategoryFilter.WeaponsAndArmor,
                    ShopCategoryFilter.Seeds,
                    ShopCategoryFilter.Supplies
                };

                filterButtons.Clear();
                filterButtonImages.Clear();
                filterButtonTexts.Clear();

                for (int i = 0; i < labels.Length; i++)
                {
                    int idx = i;
                    var fEnum = filterEnums[i];
                    bool selected = idx == (int)currentFilter;
                    GameObject fBtnGO = ProceduralUIFactory.CreateButton(
                        $"FilterBtn_{labels[i]}", categoryFilterBar, Vector2.zero, Vector2.one, labels[i],
                        selected ? WoodenBoardStyle.TabActive : WoodenBoardStyle.TabInactive,
                        12.5f, Vector2.zero, Vector2.zero, out Button fBtn, out TextMeshProUGUI fTmp);

                    var fImg = fBtnGO.GetComponent<Image>();
                    ProceduralUIFactory.ApplyRoundedBar(fImg, fImg.color);

                    var filterHandler = GetFilterClickHandler(fEnum);
                    fBtn.onClick.RemoveListener(filterHandler);
                    fBtn.onClick.AddListener(filterHandler);

                    ProceduralUIFactory.ConfigureLabel(
                        fTmp, labels[i], 12.5f,
                        selected ? WoodenBoardStyle.TextGoldAccent : WoodenBoardStyle.TextMutedWarm,
                        TextAlignmentOptions.Center,
                        selected ? FontStyles.Bold : FontStyles.Normal);

                    filterButtons.Add(fBtn);
                    filterButtonImages.Add(fImg);
                    filterButtonTexts.Add(fTmp);
                }
            }
            else
            {
                filterButtons.Clear();
                filterButtonImages.Clear();
                filterButtonTexts.Clear();
                ShopCategoryFilter[] filterEnums = new ShopCategoryFilter[] {
                    ShopCategoryFilter.All,
                    ShopCategoryFilter.WeaponsAndArmor,
                    ShopCategoryFilter.Seeds,
                    ShopCategoryFilter.Supplies
                };
                for (int i = 0; i < categoryFilterBar.childCount; i++)
                {
                    var child = categoryFilterBar.GetChild(i);
                    var btn = child.GetComponent<Button>();
                    var img = child.GetComponent<Image>();
                    var txt = child.GetComponentInChildren<TextMeshProUGUI>();
                    if (btn != null && i < filterEnums.Length)
                    {
                        var fEnum = filterEnums[i];
                        var filterHandler = GetFilterClickHandler(fEnum);
                        btn.onClick.RemoveListener(filterHandler);
                        btn.onClick.AddListener(filterHandler);
                        filterButtons.Add(btn);
                        if (img != null) filterButtonImages.Add(img);
                        if (txt != null) filterButtonTexts.Add(txt);
                    }
                }
            }

            var buyTabTxt = FindChildComponent<TextMeshProUGUI>(cardTr, "TabsBar/Tab_Buy/Text");
            if (buyTabTxt != null) buyTabTxt.text = "BUY ITEMS";

            var subTxt = FindChildComponent<TextMeshProUGUI>(cardTr, "HeaderBar/SubtitleText");
            subtitleText = subTxt;
            if (subTxt != null) subTxt.text = "Purchase seeds, gear, or sell crops";

            EnsureAudioSource();

            var toastTr = cardTr.Find("ToastBannerText");
            if (toastTr != null)
            {
                toastBannerText = toastTr.GetComponent<TextMeshProUGUI>();
            }
            else
            {
                toastBannerText = ProceduralUIFactory.CreateLabel("ToastBannerText", cardTr, Vector2.zero, Vector2.one,
                    string.Empty, 13f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
                WoodenBoardStyle.SetAnchorRegion(toastBannerText.rectTransform,
                    new Vector2(WoodenBoardStyle.LeftPaneMin.x, 0.152f),
                    new Vector2(WoodenBoardStyle.LeftPaneMax.x, 0.236f),
                    10f, 2f, 10f, 2f);
            }

            ApplyWoodenBoardLayout();
        }

        /// <summary>
        /// Aligns both procedural and pre-existing scene ShopModalCard hierarchies strictly inside the
        /// two-column WoodenBoard_TwoColumn plaque and left/right plank compartments.
        /// </summary>
        public void ApplyWoodenBoardLayout()
        {
            if (shopPanel == null) return;
            var cardTr = shopPanel.transform.Find("ShopModalCard");
            if (cardTr == null) return;

            ProceduralUIFactory.SetAnchoredRect(cardTr.GetComponent<RectTransform>(),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1180f, 659f));

            if (!cardTr.TryGetComponent(out Image cardImg)) cardImg = cardTr.gameObject.AddComponent<Image>();
            WoodenBoardStyle.ApplyBoardBackground(cardImg);
            cardImg.raycastTarget = true;

            ProceduralUIFactory.EnsureWoodenPlaqueTitle(cardTr, "MERCHANT SHOP", 22f);

            var headerTr = cardTr.Find("HeaderBar");
            if (headerTr != null)
            {
                if (headerTr.TryGetComponent<RectTransform>(out var hRt))
                {
                    ProceduralUIFactory.StretchFull(hRt);
                    hRt.pivot = new Vector2(0.5f, 0.5f);
                    hRt.anchoredPosition = Vector2.zero;
                }
                if (headerTr.TryGetComponent<Image>(out var hImg)) hImg.enabled = false;

                var legacyTitle = headerTr.Find("TitleText");
                if (legacyTitle != null) legacyTitle.gameObject.SetActive(false);

                var subTr = headerTr.Find("SubtitleText");
                if (subTr != null)
                {
                    WoodenBoardStyle.SetAnchorRegion(subTr.GetComponent<RectTransform>(),
                        new Vector2(WoodenBoardStyle.LeftPaneMin.x, 0.798f),
                        new Vector2(WoodenBoardStyle.LeftPaneMax.x, 0.862f),
                        10f, 2f, 10f, 2f);
                    if (subTr.TryGetComponent<TextMeshProUGUI>(out var subTmp))
                    {
                        ProceduralUIFactory.ConfigureLabel(subTmp, "Purchase seeds, gear, or sell crops", 12f, WoodenBoardStyle.TextMutedWarm, TextAlignmentOptions.Center);
                        subTmp.textWrappingMode = TextWrappingModes.Normal;
                    }
                }

                var xBtnTr = headerTr.Find("Btn_XClose");
                if (xBtnTr != null)
                {
                    ProceduralUIFactory.SetAnchoredRect(xBtnTr.GetComponent<RectTransform>(),
                        WoodenBoardStyle.CloseButtonAnchor, WoodenBoardStyle.CloseButtonAnchor,
                        new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(36f, 36f));
                    if (xBtnTr.TryGetComponent<Image>(out var xImg)) ProceduralUIFactory.ApplyRoundedBar(xImg, WoodenBoardStyle.BtnDanger);
                }
            }

            var goldPillTr = cardTr.Find("GoldPill");
            if (goldPillTr != null)
            {
                WoodenBoardStyle.SetAnchorRegion(goldPillTr.GetComponent<RectTransform>(),
                    new Vector2(WoodenBoardStyle.LeftPaneMin.x, 0.718f),
                    new Vector2(WoodenBoardStyle.LeftPaneMax.x, 0.790f),
                    10f, 2f, 10f, 2f);
                if (goldPillTr.TryGetComponent<Image>(out var gpImg)) ProceduralUIFactory.ApplyRoundedBar(gpImg, WoodenBoardStyle.DarkOakHeader);

                var goldTmp = FindChildComponent<TextMeshProUGUI>(goldPillTr, "GoldText");
                if (goldTmp != null)
                {
                    ProceduralUIFactory.StretchFull(goldTmp.rectTransform, new Vector2(8f, 0f), new Vector2(-8f, 0f));
                    ProceduralUIFactory.ConfigureLabel(goldTmp, null, 16f, WoodenBoardStyle.TextCream, TextAlignmentOptions.Center, FontStyles.Bold);
                }
            }

            var tabsBarTr = cardTr.Find("TabsBar");
            if (tabsBarTr != null)
            {
                WoodenBoardStyle.SetAnchorRegion(tabsBarTr.GetComponent<RectTransform>(),
                    new Vector2(WoodenBoardStyle.LeftPaneMin.x, 0.628f),
                    new Vector2(WoodenBoardStyle.LeftPaneMax.x, 0.706f),
                    10f, 2f, 10f, 2f);
                if (tabsBarTr.TryGetComponent<Image>(out var tbImg)) tbImg.enabled = false;

                ConfigureShopTab(tabsBarTr.Find("Tab_Buy"), 0f, 0.485f, "BUY ITEMS");
                ConfigureShopTab(tabsBarTr.Find("Tab_Sell"), 0.515f, 1f, "SELL CROPS");
            }

            var filterTr = cardTr.Find("CategoryFilterBar");
            if (filterTr != null)
            {
                WoodenBoardStyle.SetAnchorRegion(filterTr.GetComponent<RectTransform>(),
                    new Vector2(WoodenBoardStyle.LeftPaneMin.x, 0.245f),
                    new Vector2(WoodenBoardStyle.LeftPaneMax.x, 0.612f),
                    10f, 4f, 10f, 4f);
                if (filterTr.TryGetComponent<Image>(out var fbBgImg)) fbBgImg.enabled = false;

                bool useManualBands = false;
                if (filterTr.TryGetComponent<HorizontalLayoutGroup>(out var oldHlg))
                {
                    if (!Application.isPlaying) DestroyImmediate(oldHlg);
                    else
                    {
                        oldHlg.enabled = false;
                        useManualBands = true;
                    }
                }

                if (!useManualBands)
                {
                    if (!filterTr.TryGetComponent(out VerticalLayoutGroup vlg)) vlg = filterTr.gameObject.AddComponent<VerticalLayoutGroup>();
                    ProceduralUIFactory.ConfigureVerticalLayout(vlg, 0, 0, 8f, true, true, true, true);
                    vlg.childAlignment = TextAnchor.UpperCenter;
                }

                int childCount = filterTr.childCount;
                for (int i = 0; i < childCount; i++)
                {
                    var child = filterTr.GetChild(i);
                    if (child.TryGetComponent<Image>(out var cImg)) ProceduralUIFactory.ApplyRoundedBar(cImg, cImg.color);
                    var cTmp = child.GetComponentInChildren<TextMeshProUGUI>(true);
                    if (cTmp != null) ProceduralUIFactory.ConfigureLabel(cTmp, null, 12.5f, cTmp.color, TextAlignmentOptions.Center, cTmp.fontStyle);
                    if (useManualBands && childCount == 4)
                    {
                        float maxY = 1f - i * 0.255f;
                        float minY = Mathf.Max(0f, maxY - 0.225f);
                        WoodenBoardStyle.SetAnchorRegion(child.GetComponent<RectTransform>(), new Vector2(0f, minY), new Vector2(1f, maxY));
                    }
                }
            }

            var toastBannerTr = cardTr.Find("ToastBannerText");
            if (toastBannerTr != null)
            {
                WoodenBoardStyle.SetAnchorRegion(toastBannerTr.GetComponent<RectTransform>(),
                    new Vector2(WoodenBoardStyle.LeftPaneMin.x, 0.152f),
                    new Vector2(WoodenBoardStyle.LeftPaneMax.x, 0.236f),
                    10f, 2f, 10f, 2f);
            }

            var bottomBarTr = cardTr.Find("BottomBar");
            if (bottomBarTr != null)
            {
                WoodenBoardStyle.SetAnchorRegion(bottomBarTr.GetComponent<RectTransform>(),
                    new Vector2(WoodenBoardStyle.LeftPaneMin.x, WoodenBoardStyle.LeftPaneMin.y),
                    new Vector2(WoodenBoardStyle.LeftPaneMax.x, 0.144f),
                    10f, 4f, 10f, 2f);
                if (bottomBarTr.TryGetComponent<Image>(out var bbImg)) bbImg.enabled = false;

                var closeShopTr = bottomBarTr.Find("Btn_CloseShop");
                if (closeShopTr != null)
                {
                    if (closeShopTr.TryGetComponent<RectTransform>(out var cRt))
                    {
                        ProceduralUIFactory.StretchFull(cRt);
                        cRt.pivot = new Vector2(0.5f, 0.5f);
                        cRt.anchoredPosition = Vector2.zero;
                    }
                    if (closeShopTr.TryGetComponent<Image>(out var csImg)) ProceduralUIFactory.ApplyRoundedBar(csImg, WoodenBoardStyle.BtnSecondary);
                    var csTmp = FindChildComponent<TextMeshProUGUI>(closeShopTr, "Text");
                    ProceduralUIFactory.ConfigureLabel(csTmp, null, 13.5f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
                }
            }

            var itemScrollTr = cardTr.Find("ItemScrollView");
            if (itemScrollTr != null)
            {
                WoodenBoardStyle.SetAnchorRegion(itemScrollTr.GetComponent<RectTransform>(),
                    WoodenBoardStyle.RightPaneMin, WoodenBoardStyle.RightPaneMax, 10f, 8f, 10f, 8f);
                if (itemScrollTr.TryGetComponent<Image>(out var svImg)) ProceduralUIFactory.ApplyRoundedBar(svImg, WoodenBoardStyle.DarkOakOverlay);
                ProceduralUIFactory.StretchFull(FindChildComponent<RectTransform>(itemScrollTr, "Viewport"));
            }
        }

        private static T FindChildComponent<T>(Transform root, string path) where T : Component
        {
            if (root == null) return null;
            Transform tr = root.Find(path);
            return tr != null && tr.TryGetComponent(out T comp) ? comp : null;
        }

        private static void ConfigureShopTab(Transform tabTr, float minX, float maxX, string label)
        {
            if (tabTr == null) return;
            if (tabTr.TryGetComponent<RectTransform>(out var rt))
            {
                ProceduralUIFactory.SetAnchors(rt, new Vector2(minX, 0f), new Vector2(maxX, 1f));
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = Vector2.zero;
            }
            if (tabTr.TryGetComponent<Image>(out var img)) ProceduralUIFactory.ApplyRoundedBar(img, img.color);
            var tmp = FindChildComponent<TextMeshProUGUI>(tabTr, "Text");
            ProceduralUIFactory.ConfigureLabel(tmp, label, 12.5f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
        }

        /// <summary>
        /// Constructs a premium 2D Modal Screen-Space shop dialog under the player's UI_Canvas.
        /// Separates BackdropDimmer from ShopModalCard so internal card clicks NEVER hit the backdrop.
        /// </summary>
        public void EnsureUIHierarchy()
        {
            if (shopPanel != null)
            {
                ResolveReferencesAndBind();
                return;
            }

            Canvas screenCanvas = null;
            var uiCanvasGO = GameObject.Find("UI_Canvas");
            if (uiCanvasGO != null && uiCanvasGO.TryGetComponent<Canvas>(out var c) && c.renderMode == RenderMode.ScreenSpaceOverlay)
            {
                screenCanvas = c;
                var existing = uiCanvasGO.transform.Find("Panel_MerchantShop");
                if (existing != null)
                {
                    shopPanel = existing.gameObject;
                    ResolveReferencesAndBind();
                    return;
                }
            }

            if (screenCanvas == null)
            {
                var allCanvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                foreach (var canvas in allCanvases)
                {
                    if (canvas != null && canvas.renderMode == RenderMode.ScreenSpaceOverlay)
                    {
                        screenCanvas = canvas;
                        var existing = canvas.transform.Find("Panel_MerchantShop");
                        if (existing != null)
                        {
                            shopPanel = existing.gameObject;
                            ResolveReferencesAndBind();
                            return;
                        }
                        break;
                    }
                }
            }

            if (screenCanvas == null) return;

            // 1. Root Container (non-raycasting)
            shopPanel = ProceduralUIFactory.CreateContainer("Panel_MerchantShop", screenCanvas.transform, Vector2.zero, Vector2.one);

            // 2. Fullscreen Dimming Backdrop (Sibling 0 - BEHIND modal card)
            GameObject backdropGO = ProceduralUIFactory.CreatePanel("BackdropDimmer", shopPanel.transform,
                Vector2.zero, Vector2.one, new Color(0.02f, 0.04f, 0.07f, 0.78f), true);
            backdropButton = backdropGO.AddComponent<Button>();
            backdropButton.transition = Selectable.Transition.None;

            // 3. Centered Two-Column Wooden Modal Board (16:9 matching 1024x572)
            GameObject cardGO = ProceduralUIFactory.CreatePanel("ShopModalCard", shopPanel.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Color.white, true);
            ProceduralUIFactory.SetAnchoredRect(cardGO.GetComponent<RectTransform>(),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1280f, 715f));
            WoodenBoardStyle.ApplyBoardBackground(cardGO.GetComponent<Image>());

            ProceduralUIFactory.EnsureWoodenPlaqueTitle(cardGO.transform, "MERCHANT SHOP", 22f);

            // 4. Transparent HeaderBar wrapper preserving HeaderBar/Btn_XClose path
            GameObject headerGO = ProceduralUIFactory.CreateContainer("HeaderBar", cardGO.transform, Vector2.zero, Vector2.one);

            var subTmp = ProceduralUIFactory.CreateLabel("SubtitleText", headerGO.transform, Vector2.zero, Vector2.one,
                "Purchase seeds, gear, or sell crops", 12f, WoodenBoardStyle.TextMutedWarm, TextAlignmentOptions.Center);
            WoodenBoardStyle.SetAnchorRegion(subTmp.rectTransform,
                new Vector2(WoodenBoardStyle.LeftPaneMin.x, 0.800f),
                new Vector2(WoodenBoardStyle.LeftPaneMax.x, WoodenBoardStyle.LeftPaneMax.y),
                10f, 2f, 10f, 4f);

            // Close [X] Button on Top-Right Wooden Rim
            GameObject xBtnGO = ProceduralUIFactory.CreateButton("Btn_XClose", headerGO.transform,
                WoodenBoardStyle.CloseButtonAnchor, WoodenBoardStyle.CloseButtonAnchor, "X",
                WoodenBoardStyle.BtnDanger, 18f, Vector2.zero, Vector2.zero, out closeButton, out TextMeshProUGUI xtTmp);
            ProceduralUIFactory.SetAnchoredRect(xBtnGO.GetComponent<RectTransform>(),
                WoodenBoardStyle.CloseButtonAnchor, WoodenBoardStyle.CloseButtonAnchor, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(36f, 36f));
            ProceduralUIFactory.ApplyRoundedBar(xBtnGO.GetComponent<Image>(), WoodenBoardStyle.BtnDanger);
            xtTmp.fontStyle = FontStyles.Bold;

            // 5. Gold Pill Bar (Upper Left Column)
            GameObject goldPillGO = ProceduralUIFactory.CreatePanel("GoldPill", cardGO.transform, Vector2.zero, Vector2.one, WoodenBoardStyle.DarkOakHeader, true);
            WoodenBoardStyle.SetAnchorRegion(goldPillGO.GetComponent<RectTransform>(),
                new Vector2(WoodenBoardStyle.LeftPaneMin.x, 0.720f),
                new Vector2(WoodenBoardStyle.LeftPaneMax.x, 0.792f),
                10f, 2f, 10f, 2f);
            ProceduralUIFactory.ApplyRoundedBar(goldPillGO.GetComponent<Image>(), WoodenBoardStyle.DarkOakHeader);

            goldBalanceText = ProceduralUIFactory.CreateLabel("GoldText", goldPillGO.transform, Vector2.zero, Vector2.one,
                "Gold: <color=#FFD700>0 G</color>", 16f, WoodenBoardStyle.TextCream, TextAlignmentOptions.Center, FontStyles.Bold);
            goldBalanceText.rectTransform.sizeDelta = new Vector2(-16f, 0f);

            // 6. Tabs Bar (Left Column: Buy / Sell)
            GameObject tabsGO = ProceduralUIFactory.CreateContainer("TabsBar", cardGO.transform, Vector2.zero, Vector2.one);
            WoodenBoardStyle.SetAnchorRegion(tabsGO.GetComponent<RectTransform>(),
                new Vector2(WoodenBoardStyle.LeftPaneMin.x, 0.625f),
                new Vector2(WoodenBoardStyle.LeftPaneMax.x, 0.708f),
                10f, 2f, 10f, 2f);

            GameObject buyTabGO = ProceduralUIFactory.CreateButton("Tab_Buy", tabsGO.transform,
                new Vector2(0f, 0f), new Vector2(0.485f, 1f), "BUY ITEMS", activeTabColor, 13f,
                Vector2.zero, Vector2.zero, out buyTabButton, out TextMeshProUGUI bttTmp);
            buyTabImage = buyTabGO.GetComponent<Image>();
            ProceduralUIFactory.ApplyRoundedBar(buyTabImage, activeTabColor);
            bttTmp.fontStyle = FontStyles.Bold;

            GameObject sellTabGO = ProceduralUIFactory.CreateButton("Tab_Sell", tabsGO.transform,
                new Vector2(0.515f, 0f), new Vector2(1f, 1f), "SELL CROPS", inactiveTabColor, 13f,
                Vector2.zero, Vector2.zero, out sellTabButton, out TextMeshProUGUI sttTmp);
            sellTabImage = sellTabGO.GetComponent<Image>();
            ProceduralUIFactory.ApplyRoundedBar(sellTabImage, inactiveTabColor);
            sttTmp.fontStyle = FontStyles.Bold;

            // 7. Scroll View Area for Items (Right Wide Plank Column)
            GameObject scrollGO = new GameObject("ItemScrollView", typeof(RectTransform), typeof(Image), typeof(ScrollRect));
            scrollGO.transform.SetParent(cardGO.transform, false);
            WoodenBoardStyle.SetAnchorRegion(scrollGO.GetComponent<RectTransform>(),
                WoodenBoardStyle.RightPaneMin, WoodenBoardStyle.RightPaneMax, 10f, 8f, 10f, 8f);
            ProceduralUIFactory.ApplyRoundedBar(scrollGO.GetComponent<Image>(), WoodenBoardStyle.DarkOakOverlay);

            scrollRect = scrollGO.GetComponent<ScrollRect>();
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.scrollSensitivity = 25f;

            GameObject vpGO = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
            vpGO.transform.SetParent(scrollGO.transform, false);
            var vprt = vpGO.GetComponent<RectTransform>();
            ProceduralUIFactory.StretchFull(vprt);
            scrollRect.viewport = vprt;

            RectTransform bcrt = ProceduralUIFactory.CreateScrollContent("BuyContent", vpGO.transform, 8, 8, 8f);
            buyContentContainer = bcrt;
            scrollRect.content = bcrt;

            RectTransform scrt = ProceduralUIFactory.CreateScrollContent("SellContent", vpGO.transform, 8, 8, 8f);
            sellContentContainer = scrt;
            scrt.gameObject.SetActive(false);

            // 8. Bottom Return Bar (at Bottom of Left Column)
            GameObject bottomBarGO = ProceduralUIFactory.CreateContainer("BottomBar", cardGO.transform, Vector2.zero, Vector2.one);
            WoodenBoardStyle.SetAnchorRegion(bottomBarGO.GetComponent<RectTransform>(),
                new Vector2(WoodenBoardStyle.LeftPaneMin.x, WoodenBoardStyle.LeftPaneMin.y),
                new Vector2(WoodenBoardStyle.LeftPaneMax.x, 0.138f),
                10f, 4f, 10f, 2f);

            GameObject closeBtnGO = ProceduralUIFactory.CreateButton("Btn_CloseShop", bottomBarGO.transform,
                Vector2.zero, Vector2.one, "CLOSE SHOP (ESC)", WoodenBoardStyle.BtnSecondary, 14f,
                Vector2.zero, Vector2.zero, out bottomCloseButton, out TextMeshProUGUI cbTmp);
            ProceduralUIFactory.ApplyRoundedBar(closeBtnGO.GetComponent<Image>(), WoodenBoardStyle.BtnSecondary);
            cbTmp.fontStyle = FontStyles.Bold;

            ResolveReferencesAndBind();
            shopPanel.SetActive(false);
        }

        private static GameObject CreateShopRowCard(Transform parent, string name, Color bgColor, float height, bool raycastTarget = false)
        {
            GameObject rowGO = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup));
            rowGO.transform.SetParent(parent, false);
            ProceduralUIFactory.ApplyRoundedBar(rowGO.GetComponent<Image>(), bgColor);
            rowGO.GetComponent<Image>().raycastTarget = raycastTarget;
            ProceduralUIFactory.ConfigureHorizontalLayout(rowGO.GetComponent<HorizontalLayoutGroup>(),
                10, 8, 10f, TextAnchor.MiddleLeft, true, true, false, false);
            ProceduralUIFactory.EnsureLayoutSize(rowGO.transform, flexibleWidth: 1f, minHeight: height, preferredHeight: height);
            return rowGO;
        }

        private static TextMeshProUGUI CreateShopRowInfoLabel(Transform rowTransform, float minHeight, float preferredHeight)
        {
            var infoTmp = ProceduralUIFactory.CreateLabel("Info", rowTransform, Vector2.zero, Vector2.one,
                string.Empty, 14f, Color.white, TextAlignmentOptions.MidlineLeft);
            infoTmp.overflowMode = TextOverflowModes.Ellipsis;
            ProceduralUIFactory.EnsureLayoutSize(infoTmp.transform, minWidth: 140f, flexibleWidth: 1f, minHeight: minHeight, preferredHeight: preferredHeight);
            return infoTmp;
        }

        private void BuildBuyRow(Transform parent, ItemData item, int playerGold)
        {
            GameObject rowGO = CreateShopRowCard(parent, $"BuyRow_{item.itemName}", WoodenBoardStyle.DarkOakSubtle, 64f);
            CreateItemIcon(rowGO.transform, item.itemIcon);
            TextMeshProUGUI infoTmp = CreateShopRowInfoLabel(rowGO.transform, 44f, 48f);

            int ownedCount = MerchantCatalogPresenter.CountOwnedInSlots(
                playerInventory != null ? playerInventory.slots : null,
                item);
            ShopItemDescriptor descriptor = MerchantCatalogPresenter.Describe(item);
            bool isEquipped = false;
            FeaturesWorkbench.PlayerArmorUpgradeState armorState = ResolvePlayerArmorState();
            if (armorState != null && descriptor.HasEquippedSlot)
            {
                var eq = armorState.GetEquippedItem(descriptor.EffectiveEquipmentSlot);
                if (eq != null && string.Equals(eq.itemId, descriptor.ItemId, System.StringComparison.OrdinalIgnoreCase))
                {
                    isEquipped = true;
                }
            }

            infoTmp.text = ShopPricingFormatter.FormatBuyRowInfo(in descriptor, ownedCount, isEquipped);

            bool canAfford1 = ShopPricingFormatter.CanAfford(playerGold, descriptor.BuyPrice, 1);
            UnityEngine.Events.UnityAction buy1Action = () => TryBuyItem(item, 1);
            var b1 = CreateResponsiveButton(
                rowGO.transform,
                ShopPricingFormatter.FormatBuy1Label(canAfford1),
                82,
                canAfford1 ? new Color(0.14f, 0.58f, 0.32f, 1f) : new Color(0.24f, 0.26f, 0.3f, 0.5f),
                canAfford1,
                buy1Action,
                _buyDynamicButtonBindings);

            ButtonResult b5 = default;
            if (descriptor.MaxStack > 1)
            {
                int cost5 = ShopPricingFormatter.CalculateTotalCost(descriptor.BuyPrice, 5);
                bool canAfford5 = ShopPricingFormatter.CanAfford(playerGold, descriptor.BuyPrice, 5);
                UnityEngine.Events.UnityAction buy5Action = () => TryBuyItem(item, 5);
                b5 = CreateResponsiveButton(
                    rowGO.transform,
                    ShopPricingFormatter.FormatBuy5Label(canAfford5, cost5),
                    108,
                    canAfford5 ? new Color(0.12f, 0.48f, 0.28f, 1f) : new Color(0.24f, 0.26f, 0.3f, 0.5f),
                    canAfford5,
                    buy5Action,
                    _buyDynamicButtonBindings);
            }

            cachedBuyRows.Add(new BuyRowView
            {
                item = item,
                rowGO = rowGO,
                txtInfo = infoTmp,
                isEquipped = isEquipped,
                btnBuy1 = b1.btn,
                txtBuy1 = b1.tmp,
                imgBuy1 = b1.img,
                btnBuy5 = b5.btn,
                txtBuy5 = b5.tmp,
                imgBuy5 = b5.img
            });
        }

        private void BuildLandDeedRow(Transform parent, int playerGold)
        {
            var farming = ResolveFarmingService();
            int curPlots = farming != null ? farming.UnlockedPlotCount : 6;
            int maxPlots = farming != null ? farming.MaxPlotCount : 16;
            bool isMax = farming != null ? farming.IsFullyExpanded : (curPlots >= maxPlots);
            int cost = FeaturesWorkbench.Core.EquipmentUpgradeEvaluator.GetLandExpansionCost(curPlots);

            GameObject rowGO = CreateShopRowCard(parent, "BuyRow_LandExpansionDeed", new Color(0.12f, 0.18f, 0.14f, 0.90f), 68f, true);
            rowGO.GetComponent<RectTransform>().sizeDelta = new Vector2(0f, 68f);

            var iconImg = ProceduralUIFactory.CreateImage("Icon", rowGO.transform, Vector2.zero, Vector2.one, false, true);
            ProceduralUIFactory.ApplyRoundedBar(iconImg, new Color(0.35f, 0.85f, 0.45f, 1f));
            ProceduralUIFactory.EnsureLayoutSize(iconImg.transform, 44f, 44f, 0f, 44f, 44f);

            TextMeshProUGUI infoTmp = CreateShopRowInfoLabel(rowGO.transform, 48f, 52f);
            string statusBadge = isMax
                ? "<color=#38C773>[MAX EXPANSION]</color>"
                : "<color=#FFD54F>[+2 FARMLAND PLOTS]</color>";
            infoTmp.text = $"<b>Land Expansion Deed</b> {statusBadge}\n" +
                           $"<color=#FFD700>{cost:N0} G</color>  <size=11><color=#A0AAB8>Unlocks 2 arable soil plots ({curPlots}/{maxPlots} Plots Active)</color></size>";

            bool canAfford = playerGold >= cost && !isMax;
            Color btnColor = isMax
                ? new Color(0.2f, 0.2f, 0.2f, 0.5f)
                : (canAfford ? new Color(0.18f, 0.65f, 0.35f, 1f) : new Color(0.3f, 0.3f, 0.35f, 0.5f));
            string btnLabel = ShopPricingFormatter.FormatLandDeedButtonLabel(isMax, canAfford, cost);

            GameObject btnGO = ProceduralUIFactory.CreateButton("BtnBuyDeed", rowGO.transform, Vector2.zero, Vector2.one,
                btnLabel, btnColor, 13f, Vector2.zero, Vector2.zero, out Button btn, out TextMeshProUGUI btnTmp);
            ProceduralUIFactory.ApplyRoundedBar(btnGO.GetComponent<Image>(), btnColor);
            ProceduralUIFactory.EnsureLayoutSize(btnGO.transform, 144f, 144f, 0f, 38f, 38f);
            btn.interactable = canAfford;

            btnTmp.enableAutoSizing = true;
            btnTmp.fontSizeMin = 10f;
            btnTmp.fontSizeMax = 13f;
            btnTmp.fontStyle = FontStyles.Bold;
            btnTmp.textWrappingMode = TextWrappingModes.NoWrap;

            btn.onClick.RemoveListener(HandlePurchaseLandDeedClicked);
            btn.onClick.AddListener(HandlePurchaseLandDeedClicked);
            _buyDynamicButtonBindings.Add(new ButtonListenerBinding(btn, HandlePurchaseLandDeedClicked));
        }

        private void CreateSellRow(Transform parent, ItemData item, int ownedCount)
        {
            GameObject rowGO = CreateShopRowCard(parent, $"SellRow_{item.itemName}", WoodenBoardStyle.DarkOakSubtle, 64f);
            CreateItemIcon(rowGO.transform, item.itemIcon);

            int unitPrice = ResolveSellUnitPrice(item);
            TextMeshProUGUI infoTmp = CreateShopRowInfoLabel(rowGO.transform, 44f, 48f);
            infoTmp.text = ShopPricingFormatter.FormatSellRowInfo(item.itemName, ownedCount, unitPrice);

            UnityEngine.Events.UnityAction sell1Action = () => TrySellItem(item, 1);
            CreateResponsiveButton(rowGO.transform, "Sell 1", 80, new Color(0.75f, 0.45f, 0.15f, 1f), true, sell1Action, _sellDynamicButtonBindings);

            int totalGain = ShopPricingFormatter.CalculateTotalCost(unitPrice, ownedCount);
            UnityEngine.Events.UnityAction sellAllAction = () => TrySellItem(item, ownedCount);
            CreateResponsiveButton(rowGO.transform, ShopPricingFormatter.FormatSellAllLabel(totalGain), 138, new Color(0.85f, 0.38f, 0.15f, 1f), true, sellAllAction, _sellDynamicButtonBindings);
        }

        private static void ClearContainer(Transform container)
        {
            if (container == null) return;
            for (int i = container.childCount - 1; i >= 0; i--)
            {
                var child = container.GetChild(i);
                child.SetParent(null);
                if (Application.isPlaying)
                    Destroy(child.gameObject);
                else
                    DestroyImmediate(child.gameObject);
            }
        }

        private static void ShowEmptyState(Transform parent, string message)
        {
            var tmp = ProceduralUIFactory.CreateLabel("EmptyState", parent, Vector2.zero, Vector2.one,
                message, 16f, WoodenBoardStyle.TextMutedWarm, TextAlignmentOptions.Center, wordWrap: false);
            tmp.rectTransform.sizeDelta = new Vector2(520f, 100f);
            ProceduralUIFactory.EnsureLayoutSize(tmp.transform, flexibleWidth: 1f, minHeight: 100f, preferredHeight: 100f);
        }

        private static void CreateItemIcon(Transform parent, Sprite icon)
        {
            var img = ProceduralUIFactory.CreateImage("Icon", parent, Vector2.zero, Vector2.one);
            img.sprite = icon;
            if (icon == null) img.color = new Color(0.2f, 0.25f, 0.35f, 0.8f);
            ProceduralUIFactory.EnsureLayoutSize(img.transform, 44f, 44f, 0f, 44f, 44f);
        }

        private struct ButtonResult
        {
            public Button btn;
            public Image img;
            public TextMeshProUGUI tmp;
        }

        private static ButtonResult CreateResponsiveButton(
            Transform parent,
            string label,
            float width,
            Color bgColor,
            bool interactable,
            UnityEngine.Events.UnityAction onClick,
            List<ButtonListenerBinding> bindingTracker = null)
        {
            GameObject btnGO = ProceduralUIFactory.CreateButton($"Btn_{label}", parent, Vector2.zero, Vector2.one,
                label, bgColor, 13f, Vector2.zero, Vector2.zero, out Button btn, out TextMeshProUGUI tmp);
            var img = btnGO.GetComponent<Image>();
            ProceduralUIFactory.ApplyRoundedBar(img, bgColor);

            btn.interactable = interactable;
            btn.transition = Selectable.Transition.ColorTint;

            ColorBlock colors = btn.colors;
            colors.normalColor = bgColor;
            colors.highlightedColor = Color.Lerp(bgColor, Color.white, 0.25f);
            colors.pressedColor = Color.Lerp(bgColor, Color.black, 0.25f);
            colors.selectedColor = bgColor;
            colors.disabledColor = new Color(0.24f, 0.26f, 0.3f, 0.5f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.08f;
            btn.colors = colors;

            if (onClick != null)
            {
                btn.onClick.RemoveListener(onClick);
                btn.onClick.AddListener(onClick);
                if (bindingTracker != null)
                {
                    bindingTracker.Add(new ButtonListenerBinding(btn, onClick));
                }
            }

            ProceduralUIFactory.EnsureLayoutSize(btnGO.transform, width, width, 0f, 36f, 36f);

            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 10f;
            tmp.fontSizeMax = 13f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.color = interactable ? Color.white : new Color(0.7f, 0.7f, 0.7f, 0.6f);

            return new ButtonResult { btn = btn, img = img, tmp = tmp };
        }

        private void UpdateFilterButtonVisuals()
        {
            Color activeCol = WoodenBoardStyle.TabActive;
            Color inactiveCol = WoodenBoardStyle.TabInactive;

            for (int i = 0; i < filterButtons.Count; i++)
            {
                bool isSelected = (int)currentFilter == i;
                if (filterButtonImages.Count > i && filterButtonImages[i] != null)
                {
                    filterButtonImages[i].color = isSelected ? activeCol : inactiveCol;
                }
                if (filterButtonTexts.Count > i && filterButtonTexts[i] != null)
                {
                    filterButtonTexts[i].color = isSelected ? WoodenBoardStyle.TextGoldAccent : WoodenBoardStyle.TextMutedWarm;
                    filterButtonTexts[i].fontStyle = isSelected ? FontStyles.Bold : FontStyles.Normal;
                }
            }
        }

        /// <summary>
        /// Updates button interactability, owned counts, and text colors in-place without rebuilding UI hierarchy.
        /// </summary>
        private void UpdateBuyButtonStates()
        {
            IWalletService wallet = ResolveWalletService();
            int playerGold = wallet != null ? wallet.CurrentGold : 0;
            playerInventory = GetPlayerInventory();
            IReadOnlyList<InventorySlot> slots = playerInventory != null ? playerInventory.slots : null;

            for (int i = 0; i < cachedBuyRows.Count; i++)
            {
                BuyRowView row = cachedBuyRows[i];
                if (row == null || row.item == null) continue;

                ShopItemDescriptor descriptor = MerchantCatalogPresenter.Describe(row.item);

                if (row.txtInfo != null)
                {
                    int ownedCount = MerchantCatalogPresenter.CountOwnedInSlots(slots, row.item);
                    row.txtInfo.text = ShopPricingFormatter.FormatBuyRowInfo(in descriptor, ownedCount, row.isEquipped);
                }

                bool canAfford1 = ShopPricingFormatter.CanAfford(playerGold, descriptor.BuyPrice, 1);
                if (row.btnBuy1 != null) row.btnBuy1.interactable = canAfford1;
                if (row.txtBuy1 != null)
                {
                    row.txtBuy1.text = ShopPricingFormatter.FormatBuy1Label(canAfford1);
                    row.txtBuy1.color = canAfford1 ? Color.white : new Color(0.7f, 0.7f, 0.7f, 0.6f);
                }
                if (row.imgBuy1 != null)
                {
                    row.imgBuy1.color = canAfford1 ? new Color(0.14f, 0.58f, 0.32f, 1f) : new Color(0.24f, 0.26f, 0.3f, 0.5f);
                }

                int cost5 = ShopPricingFormatter.CalculateTotalCost(descriptor.BuyPrice, 5);
                bool canAfford5 = ShopPricingFormatter.CanAfford(playerGold, descriptor.BuyPrice, 5);
                if (row.btnBuy5 != null) row.btnBuy5.interactable = canAfford5;
                if (row.txtBuy5 != null)
                {
                    row.txtBuy5.text = ShopPricingFormatter.FormatBuy5Label(canAfford5, cost5);
                    row.txtBuy5.color = canAfford5 ? Color.white : new Color(0.7f, 0.7f, 0.7f, 0.6f);
                }
                if (row.imgBuy5 != null)
                {
                    row.imgBuy5.color = canAfford5 ? new Color(0.12f, 0.48f, 0.28f, 1f) : new Color(0.24f, 0.26f, 0.3f, 0.5f);
                }
            }
        }

        private void EnsureAudioSource()
        {
            if (audioSource == null)
            {
                audioSource = GetComponent<AudioSource>();
                if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
                audioSource.playOnAwake = false;
                audioSource.spatialBlend = 0f;
            }
        }

        /// <summary>
        /// Returns the shared procedural sell coin chime AudioClip for reuse across economy UIs.
        /// </summary>
        public static AudioClip GetSellCoinClip()
        {
            if (cachedCoinSellClip == null) cachedCoinSellClip = CreateProceduralCoinClip(1200f, 1600f);
            return cachedCoinSellClip;
        }

        private void PlayCoinSfx(bool isSell = false)
        {
            EnsureAudioSource();
            if (audioSource == null) return;

            audioSource.pitch = Random.Range(0.97f, 1.03f);
            if (isSell)
            {
                audioSource.PlayOneShot(GetSellCoinClip(), 0.75f);
            }
            else
            {
                if (cachedCoinBuyClip == null) cachedCoinBuyClip = CreateProceduralCoinClip(988f, 1318f);
                audioSource.PlayOneShot(cachedCoinBuyClip, 0.75f);
            }
        }

        private static AudioClip CreateProceduralCoinClip(float freq1, float freq2)
        {
            int sampleRate = 44100;
            float duration = 0.28f;
            int samples = Mathf.FloorToInt(sampleRate * duration);
            float[] data = new float[samples];

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sampleRate;
                float env = Mathf.Exp(-t * 14f);
                float wave = Mathf.Sin(2f * Mathf.PI * freq1 * t) * 0.6f +
                             Mathf.Sin(2f * Mathf.PI * freq2 * t) * 0.4f +
                             Mathf.Sin(2f * Mathf.PI * freq2 * 2.2f * t) * 0.15f;
                data[i] = wave * env * 0.8f;
            }

            AudioClip clip = AudioClip.Create("SFX_CoinPurchaseChime", samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private IEnumerator RoutineFadeToast()
        {
            if (toastBannerText == null) yield break;
            toastBannerText.gameObject.SetActive(true);
            Color initial = toastBannerText.color;
            toastBannerText.color = new Color(initial.r, initial.g, initial.b, 1f);

            yield return new WaitForSecondsRealtime(2.4f);

            float fade = 0.5f;
            float elapsed = 0f;
            while (elapsed < fade)
            {
                elapsed += Time.unscaledDeltaTime;
                float a = Mathf.Lerp(1f, 0f, elapsed / fade);
                if (toastBannerText != null) toastBannerText.color = new Color(initial.r, initial.g, initial.b, a);
                yield return null;
            }

            if (toastBannerText != null) toastBannerText.text = string.Empty;
            toastRoutine = null;
        }

        private void UpdateGoldDisplay(int gold)
        {
            if (goldBalanceText != null)
                goldBalanceText.text = ShopPricingFormatter.FormatGoldBalance(gold);
        }

        private FeaturesWorkbench.PlayerArmorUpgradeState ResolvePlayerArmorState()
        {
            IPlayerActionFeedback feedback = ResolvePlayerActionFeedback();
            if (feedback != null)
            {
                var armor = feedback.GetPlayerComponent<FeaturesWorkbench.PlayerArmorUpgradeState>();
                if (armor != null) return armor;
            }

            return FindFirstObjectByType<FeaturesWorkbench.PlayerArmorUpgradeState>(FindObjectsInactive.Include);
        }

        /// <summary>
        /// Resets ScrollRect position to the very top (1f) immediately and safely across layout updates.
        /// </summary>
        public void ResetScrollPosition()
        {
            if (scrollRect != null)
            {
                scrollRect.StopMovement();
                scrollRect.verticalNormalizedPosition = 1f;
            }

            if (gameObject.activeInHierarchy)
            {
                if (scrollSnapCoroutine != null) StopCoroutine(scrollSnapCoroutine);
                scrollSnapCoroutine = StartCoroutine(RoutineSnapScrollToTop());
            }
        }

        private IEnumerator RoutineSnapScrollToTop()
        {
            Canvas.ForceUpdateCanvases();
            yield return null;
            if (scrollRect != null)
            {
                scrollRect.StopMovement();
                scrollRect.verticalNormalizedPosition = 1f;
            }
            scrollSnapCoroutine = null;
        }

        private void ShowFloatingNotify(string msg, Color col, bool isSell = false)
        {
            PlayCoinSfx(isSell);

            if (toastBannerText != null)
            {
                toastBannerText.text = msg;
                toastBannerText.color = col;
                if (toastRoutine != null) StopCoroutine(toastRoutine);
                toastRoutine = StartCoroutine(RoutineFadeToast());
            }

            IFloatingTextService fct = ResolveFloatingTextService();
            IPlayerLocomotionService locomotion = ResolveLocomotionService();
            if (fct != null && locomotion != null && locomotion.Transform != null)
            {
                fct.SpawnText(locomotion.Transform.position + Vector3.up * 1.5f, msg, col);
            }
        }

    }
}
