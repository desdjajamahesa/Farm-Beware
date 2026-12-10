using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using FarmBeware.Core.Runtime;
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
                GameObject filterBarGO = new GameObject("CategoryFilterBar", typeof(RectTransform), typeof(VerticalLayoutGroup));
                filterBarGO.transform.SetParent(cardTr, false);
                categoryFilterBar = filterBarGO.transform;

                var fbRect = filterBarGO.GetComponent<RectTransform>();
                WoodenBoardStyle.SetAnchorRegion(fbRect,
                    new Vector2(WoodenBoardStyle.LeftPaneMin.x, 0.245f),
                    new Vector2(WoodenBoardStyle.LeftPaneMax.x, 0.612f),
                    10f, 4f, 10f, 4f);

                var fLayout = filterBarGO.GetComponent<VerticalLayoutGroup>();
                fLayout.padding = new RectOffset(0, 0, 0, 0);
                fLayout.spacing = 8;
                fLayout.childAlignment = TextAnchor.UpperCenter;
                fLayout.childControlWidth = true;
                fLayout.childControlHeight = true;
                fLayout.childForceExpandWidth = true;
                fLayout.childForceExpandHeight = true;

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
                    GameObject fBtnGO = new GameObject($"FilterBtn_{labels[i]}", typeof(RectTransform), typeof(Image), typeof(Button));
                    fBtnGO.transform.SetParent(categoryFilterBar, false);

                    var fImg = fBtnGO.GetComponent<Image>();
                    fImg.sprite = ProceduralUIAssetCache.GetRoundedBarSprite();
                    fImg.type = Image.Type.Sliced;
                    fImg.color = (idx == (int)currentFilter) ? WoodenBoardStyle.TabActive : WoodenBoardStyle.TabInactive;

                    var fBtn = fBtnGO.GetComponent<Button>();
                    var filterHandler = GetFilterClickHandler(fEnum);
                    fBtn.onClick.RemoveListener(filterHandler);
                    fBtn.onClick.AddListener(filterHandler);

                    GameObject fTxtGO = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
                    fTxtGO.transform.SetParent(fBtnGO.transform, false);
                    var ftr = fTxtGO.GetComponent<RectTransform>();
                    ftr.anchorMin = Vector2.zero;
                    ftr.anchorMax = Vector2.one;
                    ftr.sizeDelta = Vector2.zero;

                    var fTmp = fTxtGO.GetComponent<TextMeshProUGUI>();
                    fTmp.text = labels[i];
                    fTmp.fontSize = 12.5f;
                    fTmp.fontStyle = (idx == (int)currentFilter) ? FontStyles.Bold : FontStyles.Normal;
                    fTmp.alignment = TextAlignmentOptions.Center;
                    fTmp.color = (idx == (int)currentFilter) ? WoodenBoardStyle.TextGoldAccent : WoodenBoardStyle.TextMutedWarm;
                    fTmp.raycastTarget = false;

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

            var buyTabTxt = cardTr.Find("TabsBar/Tab_Buy/Text")?.GetComponent<TextMeshProUGUI>();
            if (buyTabTxt != null) buyTabTxt.text = "BUY ITEMS";

            var subTxt = cardTr.Find("HeaderBar/SubtitleText")?.GetComponent<TextMeshProUGUI>();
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
                GameObject toastGO = new GameObject("ToastBannerText", typeof(RectTransform), typeof(TextMeshProUGUI));
                toastGO.transform.SetParent(cardTr, false);
                var tRect = toastGO.GetComponent<RectTransform>();
                WoodenBoardStyle.SetAnchorRegion(tRect,
                    new Vector2(WoodenBoardStyle.LeftPaneMin.x, 0.152f),
                    new Vector2(WoodenBoardStyle.LeftPaneMax.x, 0.236f),
                    10f, 2f, 10f, 2f);

                toastBannerText = toastGO.GetComponent<TextMeshProUGUI>();
                toastBannerText.fontSize = 13;
                toastBannerText.fontStyle = FontStyles.Bold;
                toastBannerText.alignment = TextAlignmentOptions.Center;
                toastBannerText.textWrappingMode = TextWrappingModes.Normal;
                toastBannerText.raycastTarget = false;
                toastBannerText.text = "";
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

            var cardRect = cardTr.GetComponent<RectTransform>();
            if (cardRect != null)
            {
                cardRect.anchorMin = new Vector2(0.5f, 0.5f);
                cardRect.anchorMax = new Vector2(0.5f, 0.5f);
                cardRect.pivot = new Vector2(0.5f, 0.5f);
                cardRect.anchoredPosition = Vector2.zero;
                cardRect.sizeDelta = new Vector2(1180f, 659f);
            }

            var cardImg = cardTr.GetComponent<Image>() ?? cardTr.gameObject.AddComponent<Image>();
            WoodenBoardStyle.ApplyBoardBackground(cardImg);
            cardImg.raycastTarget = true;

            var plaqueTmp = WoodenBoardStyle.EnsurePlaqueTitle<TextMeshProUGUI>(cardTr);
            if (plaqueTmp != null)
            {
                plaqueTmp.text = "MERCHANT SHOP";
                plaqueTmp.fontSize = 22f;
                plaqueTmp.fontStyle = FontStyles.Bold;
                plaqueTmp.alignment = TextAlignmentOptions.Center;
            }

            var headerTr = cardTr.Find("HeaderBar");
            if (headerTr != null)
            {
                var hRt = headerTr.GetComponent<RectTransform>();
                if (hRt != null)
                {
                    hRt.anchorMin = Vector2.zero;
                    hRt.anchorMax = Vector2.one;
                    hRt.pivot = new Vector2(0.5f, 0.5f);
                    hRt.anchoredPosition = Vector2.zero;
                    hRt.offsetMin = Vector2.zero;
                    hRt.offsetMax = Vector2.zero;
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
                    var subTmp = subTr.GetComponent<TextMeshProUGUI>();
                    if (subTmp != null)
                    {
                        subTmp.text = "Purchase seeds, gear, or sell crops";
                        subTmp.fontSize = 12f;
                        subTmp.color = WoodenBoardStyle.TextMutedWarm;
                        subTmp.alignment = TextAlignmentOptions.Center;
                        subTmp.textWrappingMode = TextWrappingModes.Normal;
                        subTmp.raycastTarget = false;
                    }
                }

                var xBtnTr = headerTr.Find("Btn_XClose");
                if (xBtnTr != null)
                {
                    var xRt = xBtnTr.GetComponent<RectTransform>();
                    if (xRt != null)
                    {
                        xRt.anchorMin = WoodenBoardStyle.CloseButtonAnchor;
                        xRt.anchorMax = WoodenBoardStyle.CloseButtonAnchor;
                        xRt.pivot = new Vector2(0.5f, 0.5f);
                        xRt.anchoredPosition = Vector2.zero;
                        xRt.sizeDelta = new Vector2(36f, 36f);
                    }
                    if (xBtnTr.TryGetComponent<Image>(out var xImg))
                    {
                        xImg.sprite = ProceduralUIAssetCache.GetRoundedBarSprite();
                        xImg.type = Image.Type.Sliced;
                        xImg.color = WoodenBoardStyle.BtnDanger;
                    }
                }
            }

            var goldPillTr = cardTr.Find("GoldPill");
            if (goldPillTr != null)
            {
                WoodenBoardStyle.SetAnchorRegion(goldPillTr.GetComponent<RectTransform>(),
                    new Vector2(WoodenBoardStyle.LeftPaneMin.x, 0.718f),
                    new Vector2(WoodenBoardStyle.LeftPaneMax.x, 0.790f),
                    10f, 2f, 10f, 2f);
                if (goldPillTr.TryGetComponent<Image>(out var gpImg))
                {
                    gpImg.sprite = ProceduralUIAssetCache.GetRoundedBarSprite();
                    gpImg.type = Image.Type.Sliced;
                    gpImg.color = WoodenBoardStyle.DarkOakHeader;
                }
                var goldTmp = goldPillTr.Find("GoldText")?.GetComponent<TextMeshProUGUI>();
                if (goldTmp != null)
                {
                    var gRt = goldTmp.GetComponent<RectTransform>();
                    if (gRt != null)
                    {
                        gRt.anchorMin = Vector2.zero;
                        gRt.anchorMax = Vector2.one;
                        gRt.offsetMin = new Vector2(8f, 0f);
                        gRt.offsetMax = new Vector2(-8f, 0f);
                    }
                    goldTmp.fontSize = 16f;
                    goldTmp.fontStyle = FontStyles.Bold;
                    goldTmp.alignment = TextAlignmentOptions.Center;
                    goldTmp.color = WoodenBoardStyle.TextCream;
                    goldTmp.raycastTarget = false;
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
                    if (!Application.isPlaying)
                    {
                        DestroyImmediate(oldHlg);
                    }
                    else
                    {
                        oldHlg.enabled = false;
                        useManualBands = true;
                    }
                }

                if (!useManualBands)
                {
                    var vlg = filterTr.GetComponent<VerticalLayoutGroup>() ?? filterTr.gameObject.AddComponent<VerticalLayoutGroup>();
                    vlg.padding = new RectOffset(0, 0, 0, 0);
                    vlg.spacing = 8f;
                    vlg.childAlignment = TextAnchor.UpperCenter;
                    vlg.childControlWidth = true;
                    vlg.childControlHeight = true;
                    vlg.childForceExpandWidth = true;
                    vlg.childForceExpandHeight = true;
                }

                int childCount = filterTr.childCount;
                for (int i = 0; i < childCount; i++)
                {
                    var child = filterTr.GetChild(i);
                    if (child.TryGetComponent<Image>(out var cImg))
                    {
                        cImg.sprite = ProceduralUIAssetCache.GetRoundedBarSprite();
                        cImg.type = Image.Type.Sliced;
                    }
                    var cTmp = child.GetComponentInChildren<TextMeshProUGUI>(true);
                    if (cTmp != null)
                    {
                        cTmp.fontSize = 12.5f;
                        cTmp.alignment = TextAlignmentOptions.Center;
                        cTmp.raycastTarget = false;
                    }
                    if (useManualBands && childCount == 4)
                    {
                        float maxY = 1f - i * 0.255f;
                        float minY = Mathf.Max(0f, maxY - 0.225f);
                        WoodenBoardStyle.SetAnchorRegion(child.GetComponent<RectTransform>(),
                            new Vector2(0f, minY), new Vector2(1f, maxY));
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
                    var cRt = closeShopTr.GetComponent<RectTransform>();
                    if (cRt != null)
                    {
                        cRt.anchorMin = Vector2.zero;
                        cRt.anchorMax = Vector2.one;
                        cRt.pivot = new Vector2(0.5f, 0.5f);
                        cRt.anchoredPosition = Vector2.zero;
                        cRt.offsetMin = Vector2.zero;
                        cRt.offsetMax = Vector2.zero;
                    }
                    if (closeShopTr.TryGetComponent<Image>(out var csImg))
                    {
                        csImg.sprite = ProceduralUIAssetCache.GetRoundedBarSprite();
                        csImg.type = Image.Type.Sliced;
                        csImg.color = WoodenBoardStyle.BtnSecondary;
                    }
                    var csTmp = closeShopTr.Find("Text")?.GetComponent<TextMeshProUGUI>();
                    if (csTmp != null)
                    {
                        csTmp.fontSize = 13.5f;
                        csTmp.fontStyle = FontStyles.Bold;
                        csTmp.alignment = TextAlignmentOptions.Center;
                        csTmp.color = Color.white;
                        csTmp.raycastTarget = false;
                    }
                }
            }

            var itemScrollTr = cardTr.Find("ItemScrollView");
            if (itemScrollTr != null)
            {
                WoodenBoardStyle.SetAnchorRegion(itemScrollTr.GetComponent<RectTransform>(),
                    WoodenBoardStyle.RightPaneMin,
                    WoodenBoardStyle.RightPaneMax,
                    10f, 8f, 10f, 8f);
                if (itemScrollTr.TryGetComponent<Image>(out var svImg))
                {
                    svImg.sprite = ProceduralUIAssetCache.GetRoundedBarSprite();
                    svImg.type = Image.Type.Sliced;
                    svImg.color = WoodenBoardStyle.DarkOakOverlay;
                }
                var vp = itemScrollTr.Find("Viewport")?.GetComponent<RectTransform>();
                if (vp != null)
                {
                    vp.anchorMin = Vector2.zero;
                    vp.anchorMax = Vector2.one;
                    vp.offsetMin = Vector2.zero;
                    vp.offsetMax = Vector2.zero;
                }
            }
        }

        private static void ConfigureShopTab(Transform tabTr, float minX, float maxX, string label)
        {
            if (tabTr == null) return;
            var rt = tabTr.GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.anchorMin = new Vector2(minX, 0f);
                rt.anchorMax = new Vector2(maxX, 1f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = Vector2.zero;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
            }
            if (tabTr.TryGetComponent<Image>(out var img))
            {
                img.sprite = ProceduralUIAssetCache.GetRoundedBarSprite();
                img.type = Image.Type.Sliced;
            }
            var tmp = tabTr.Find("Text")?.GetComponent<TextMeshProUGUI>();
            if (tmp != null)
            {
                tmp.text = label;
                tmp.fontSize = 12.5f;
                tmp.fontStyle = FontStyles.Bold;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.color = Color.white;
                tmp.raycastTarget = false;
            }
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
            shopPanel = new GameObject("Panel_MerchantShop", typeof(RectTransform));
            shopPanel.transform.SetParent(screenCanvas.transform, false);

            var rootRect = shopPanel.GetComponent<RectTransform>();
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.sizeDelta = Vector2.zero;
            rootRect.anchoredPosition = Vector2.zero;

            // 2. Fullscreen Dimming Backdrop (Sibling 0 - BEHIND modal card)
            GameObject backdropGO = new GameObject("BackdropDimmer", typeof(RectTransform), typeof(Image), typeof(Button));
            backdropGO.transform.SetParent(shopPanel.transform, false);
            var backdropRect = backdropGO.GetComponent<RectTransform>();
            backdropRect.anchorMin = Vector2.zero;
            backdropRect.anchorMax = Vector2.one;
            backdropRect.sizeDelta = Vector2.zero;

            var backdropImg = backdropGO.GetComponent<Image>();
            backdropImg.color = new Color(0.02f, 0.04f, 0.07f, 0.78f);
            backdropImg.raycastTarget = true;

            backdropButton = backdropGO.GetComponent<Button>();
            backdropButton.transition = Selectable.Transition.None;

            // 3. Centered Two-Column Wooden Modal Board (16:9 matching 1024x572)
            GameObject cardGO = new GameObject("ShopModalCard", typeof(RectTransform), typeof(Image));
            cardGO.transform.SetParent(shopPanel.transform, false);
            var cardRect = cardGO.GetComponent<RectTransform>();
            cardRect.anchorMin = new Vector2(0.5f, 0.5f);
            cardRect.anchorMax = new Vector2(0.5f, 0.5f);
            cardRect.pivot = new Vector2(0.5f, 0.5f);
            cardRect.sizeDelta = new Vector2(1280, 715);
            cardRect.anchoredPosition = Vector2.zero;

            var cardImg = cardGO.GetComponent<Image>();
            WoodenBoardStyle.ApplyBoardBackground(cardImg);
            cardImg.raycastTarget = true;

            // Plaque Title
            var plaqueTmp = WoodenBoardStyle.EnsurePlaqueTitle<TextMeshProUGUI>(cardGO.transform);
            if (plaqueTmp != null)
            {
                plaqueTmp.text = "MERCHANT SHOP";
                plaqueTmp.fontSize = 22f;
                plaqueTmp.fontStyle = FontStyles.Bold;
                plaqueTmp.alignment = TextAlignmentOptions.Center;
            }

            // 4. Transparent HeaderBar wrapper preserving HeaderBar/Btn_XClose path
            GameObject headerGO = new GameObject("HeaderBar", typeof(RectTransform));
            headerGO.transform.SetParent(cardGO.transform, false);
            var headerRect = headerGO.GetComponent<RectTransform>();
            headerRect.anchorMin = Vector2.zero;
            headerRect.anchorMax = Vector2.one;
            headerRect.offsetMin = Vector2.zero;
            headerRect.offsetMax = Vector2.zero;

            // Subtitle placed compactly inside top of Left Column
            GameObject subGO = new GameObject("SubtitleText", typeof(RectTransform), typeof(TextMeshProUGUI));
            subGO.transform.SetParent(headerGO.transform, false);
            var subRect = subGO.GetComponent<RectTransform>();
            WoodenBoardStyle.SetAnchorRegion(subRect,
                new Vector2(WoodenBoardStyle.LeftPaneMin.x, 0.800f),
                new Vector2(WoodenBoardStyle.LeftPaneMax.x, WoodenBoardStyle.LeftPaneMax.y),
                10f, 2f, 10f, 4f);
            var subTmp = subGO.GetComponent<TextMeshProUGUI>();
            subTmp.text = "Purchase seeds, gear, or sell crops";
            subTmp.fontSize = 12;
            subTmp.color = WoodenBoardStyle.TextMutedWarm;
            subTmp.alignment = TextAlignmentOptions.Center;
            subTmp.textWrappingMode = TextWrappingModes.Normal;
            subTmp.raycastTarget = false;

            // Close [X] Button on Top-Right Wooden Rim
            GameObject xBtnGO = new GameObject("Btn_XClose", typeof(RectTransform), typeof(Image), typeof(Button));
            xBtnGO.transform.SetParent(headerGO.transform, false);
            var xRect = xBtnGO.GetComponent<RectTransform>();
            xRect.anchorMin = WoodenBoardStyle.CloseButtonAnchor;
            xRect.anchorMax = WoodenBoardStyle.CloseButtonAnchor;
            xRect.pivot = new Vector2(0.5f, 0.5f);
            xRect.anchoredPosition = Vector2.zero;
            xRect.sizeDelta = new Vector2(36, 36);
            xBtnGO.GetComponent<Image>().sprite = ProceduralUIAssetCache.GetRoundedBarSprite();
            xBtnGO.GetComponent<Image>().type = Image.Type.Sliced;
            xBtnGO.GetComponent<Image>().color = WoodenBoardStyle.BtnDanger;
            closeButton = xBtnGO.GetComponent<Button>();

            GameObject xTextGO = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            xTextGO.transform.SetParent(xBtnGO.transform, false);
            var xtRect = xTextGO.GetComponent<RectTransform>();
            xtRect.anchorMin = Vector2.zero;
            xtRect.anchorMax = Vector2.one;
            xtRect.sizeDelta = Vector2.zero;
            var xtTmp = xTextGO.GetComponent<TextMeshProUGUI>();
            xtTmp.text = "X";
            xtTmp.fontSize = 18;
            xtTmp.fontStyle = FontStyles.Bold;
            xtTmp.alignment = TextAlignmentOptions.Center;
            xtTmp.color = Color.white;
            xtTmp.raycastTarget = false;

            // 5. Gold Pill Bar (Upper Left Column)
            GameObject goldPillGO = new GameObject("GoldPill", typeof(RectTransform), typeof(Image));
            goldPillGO.transform.SetParent(cardGO.transform, false);
            var gpRect = goldPillGO.GetComponent<RectTransform>();
            WoodenBoardStyle.SetAnchorRegion(gpRect,
                new Vector2(WoodenBoardStyle.LeftPaneMin.x, 0.720f),
                new Vector2(WoodenBoardStyle.LeftPaneMax.x, 0.792f),
                10f, 2f, 10f, 2f);
            var gpImg = goldPillGO.GetComponent<Image>();
            gpImg.sprite = ProceduralUIAssetCache.GetRoundedBarSprite();
            gpImg.type = Image.Type.Sliced;
            gpImg.color = WoodenBoardStyle.DarkOakHeader;

            GameObject goldTextGO = new GameObject("GoldText", typeof(RectTransform), typeof(TextMeshProUGUI));
            goldTextGO.transform.SetParent(goldPillGO.transform, false);
            var gtRect = goldTextGO.GetComponent<RectTransform>();
            gtRect.anchorMin = Vector2.zero;
            gtRect.anchorMax = Vector2.one;
            gtRect.sizeDelta = new Vector2(-16, 0);
            goldBalanceText = goldTextGO.GetComponent<TextMeshProUGUI>();
            goldBalanceText.text = "Gold: <color=#FFD700>0 G</color>";
            goldBalanceText.fontSize = 16;
            goldBalanceText.fontStyle = FontStyles.Bold;
            goldBalanceText.alignment = TextAlignmentOptions.Center;
            goldBalanceText.color = WoodenBoardStyle.TextCream;
            goldBalanceText.raycastTarget = false;

            // 6. Tabs Bar (Left Column: Buy / Sell)
            GameObject tabsGO = new GameObject("TabsBar", typeof(RectTransform));
            tabsGO.transform.SetParent(cardGO.transform, false);
            var tabsRect = tabsGO.GetComponent<RectTransform>();
            WoodenBoardStyle.SetAnchorRegion(tabsRect,
                new Vector2(WoodenBoardStyle.LeftPaneMin.x, 0.625f),
                new Vector2(WoodenBoardStyle.LeftPaneMax.x, 0.708f),
                10f, 2f, 10f, 2f);

            // Buy Tab Button
            GameObject buyTabGO = new GameObject("Tab_Buy", typeof(RectTransform), typeof(Image), typeof(Button));
            buyTabGO.transform.SetParent(tabsGO.transform, false);
            var btr = buyTabGO.GetComponent<RectTransform>();
            btr.anchorMin = new Vector2(0, 0);
            btr.anchorMax = new Vector2(0.485f, 1);
            btr.sizeDelta = Vector2.zero;
            buyTabImage = buyTabGO.GetComponent<Image>();
            buyTabImage.sprite = ProceduralUIAssetCache.GetRoundedBarSprite();
            buyTabImage.type = Image.Type.Sliced;
            buyTabImage.color = activeTabColor;
            buyTabButton = buyTabGO.GetComponent<Button>();

            GameObject bttGO = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            bttGO.transform.SetParent(buyTabGO.transform, false);
            var bttRect = bttGO.GetComponent<RectTransform>();
            bttRect.anchorMin = Vector2.zero;
            bttRect.anchorMax = Vector2.one;
            bttRect.sizeDelta = Vector2.zero;
            var bttTmp = bttGO.GetComponent<TextMeshProUGUI>();
            bttTmp.text = "BUY ITEMS";
            bttTmp.fontSize = 13;
            bttTmp.fontStyle = FontStyles.Bold;
            bttTmp.alignment = TextAlignmentOptions.Center;
            bttTmp.color = Color.white;
            bttTmp.raycastTarget = false;

            // Sell Tab Button
            GameObject sellTabGO = new GameObject("Tab_Sell", typeof(RectTransform), typeof(Image), typeof(Button));
            sellTabGO.transform.SetParent(tabsGO.transform, false);
            var str = sellTabGO.GetComponent<RectTransform>();
            str.anchorMin = new Vector2(0.515f, 0);
            str.anchorMax = new Vector2(1f, 1);
            str.sizeDelta = Vector2.zero;
            sellTabImage = sellTabGO.GetComponent<Image>();
            sellTabImage.sprite = ProceduralUIAssetCache.GetRoundedBarSprite();
            sellTabImage.type = Image.Type.Sliced;
            sellTabImage.color = inactiveTabColor;
            sellTabButton = sellTabGO.GetComponent<Button>();

            GameObject sttGO = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            sttGO.transform.SetParent(sellTabGO.transform, false);
            var sttRect = sttGO.GetComponent<RectTransform>();
            sttRect.anchorMin = Vector2.zero;
            sttRect.anchorMax = Vector2.one;
            sttRect.sizeDelta = Vector2.zero;
            var sttTmp = sttGO.GetComponent<TextMeshProUGUI>();
            sttTmp.text = "SELL CROPS";
            sttTmp.fontSize = 13;
            sttTmp.fontStyle = FontStyles.Bold;
            sttTmp.alignment = TextAlignmentOptions.Center;
            sttTmp.color = Color.white;
            sttTmp.raycastTarget = false;

            // 7. Scroll View Area for Items (Right Wide Plank Column)
            GameObject scrollGO = new GameObject("ItemScrollView", typeof(RectTransform), typeof(Image), typeof(ScrollRect));
            scrollGO.transform.SetParent(cardGO.transform, false);
            var srt = scrollGO.GetComponent<RectTransform>();
            WoodenBoardStyle.SetAnchorRegion(srt, WoodenBoardStyle.RightPaneMin, WoodenBoardStyle.RightPaneMax, 10f, 8f, 10f, 8f);
            var sBg = scrollGO.GetComponent<Image>();
            sBg.sprite = ProceduralUIAssetCache.GetRoundedBarSprite();
            sBg.type = Image.Type.Sliced;
            sBg.color = WoodenBoardStyle.DarkOakOverlay;

            scrollRect = scrollGO.GetComponent<ScrollRect>();
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.scrollSensitivity = 25f;

            // Viewport
            GameObject vpGO = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
            vpGO.transform.SetParent(scrollGO.transform, false);
            var vprt = vpGO.GetComponent<RectTransform>();
            vprt.anchorMin = Vector2.zero;
            vprt.anchorMax = Vector2.one;
            vprt.sizeDelta = Vector2.zero;
            scrollRect.viewport = vprt;

            // Buy Content
            GameObject buyContentGO = new GameObject("BuyContent", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            buyContentGO.transform.SetParent(vpGO.transform, false);
            var bcrt = buyContentGO.GetComponent<RectTransform>();
            bcrt.anchorMin = new Vector2(0, 1);
            bcrt.anchorMax = new Vector2(1, 1);
            bcrt.pivot = new Vector2(0.5f, 1);
            bcrt.sizeDelta = Vector2.zero;

            var bvlg = buyContentGO.GetComponent<VerticalLayoutGroup>();
            bvlg.padding = new RectOffset(8, 8, 8, 8);
            bvlg.spacing = 8;
            bvlg.childControlWidth = true;
            bvlg.childControlHeight = false;
            bvlg.childForceExpandWidth = true;
            bvlg.childForceExpandHeight = false;

            var bcsf = buyContentGO.GetComponent<ContentSizeFitter>();
            bcsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            buyContentContainer = buyContentGO.transform;
            scrollRect.content = bcrt;

            // Sell Content
            GameObject sellContentGO = new GameObject("SellContent", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            sellContentGO.transform.SetParent(vpGO.transform, false);
            var scrt = sellContentGO.GetComponent<RectTransform>();
            scrt.anchorMin = new Vector2(0, 1);
            scrt.anchorMax = new Vector2(1, 1);
            scrt.pivot = new Vector2(0.5f, 1);
            scrt.sizeDelta = Vector2.zero;

            var svlg = sellContentGO.GetComponent<VerticalLayoutGroup>();
            svlg.padding = new RectOffset(8, 8, 8, 8);
            svlg.spacing = 8;
            svlg.childControlWidth = true;
            svlg.childControlHeight = false;
            svlg.childForceExpandWidth = true;
            svlg.childForceExpandHeight = false;

            var scsf = sellContentGO.GetComponent<ContentSizeFitter>();
            scsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            sellContentContainer = sellContentGO.transform;
            sellContentGO.SetActive(false);

            // 8. Bottom Return Bar (at Bottom of Left Column)
            GameObject bottomBarGO = new GameObject("BottomBar", typeof(RectTransform));
            bottomBarGO.transform.SetParent(cardGO.transform, false);
            var bbRect = bottomBarGO.GetComponent<RectTransform>();
            WoodenBoardStyle.SetAnchorRegion(bbRect,
                new Vector2(WoodenBoardStyle.LeftPaneMin.x, WoodenBoardStyle.LeftPaneMin.y),
                new Vector2(WoodenBoardStyle.LeftPaneMax.x, 0.138f),
                10f, 4f, 10f, 2f);

            // Close Shop Button
            GameObject closeBtnGO = new GameObject("Btn_CloseShop", typeof(RectTransform), typeof(Image), typeof(Button));
            closeBtnGO.transform.SetParent(bottomBarGO.transform, false);
            var cbr = closeBtnGO.GetComponent<RectTransform>();
            cbr.anchorMin = Vector2.zero;
            cbr.anchorMax = Vector2.one;
            cbr.sizeDelta = Vector2.zero;
            closeBtnGO.GetComponent<Image>().sprite = ProceduralUIAssetCache.GetRoundedBarSprite();
            closeBtnGO.GetComponent<Image>().type = Image.Type.Sliced;
            closeBtnGO.GetComponent<Image>().color = WoodenBoardStyle.BtnSecondary;
            bottomCloseButton = closeBtnGO.GetComponent<Button>();

            GameObject cbTextGO = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            cbTextGO.transform.SetParent(closeBtnGO.transform, false);
            var cbtr = cbTextGO.GetComponent<RectTransform>();
            cbtr.anchorMin = Vector2.zero;
            cbtr.anchorMax = Vector2.one;
            cbtr.sizeDelta = Vector2.zero;
            var cbTmp = cbTextGO.GetComponent<TextMeshProUGUI>();
            cbTmp.text = "CLOSE SHOP (ESC)";
            cbTmp.fontSize = 14;
            cbTmp.fontStyle = FontStyles.Bold;
            cbTmp.alignment = TextAlignmentOptions.Center;
            cbTmp.color = Color.white;
            cbTmp.raycastTarget = false;

            ResolveReferencesAndBind();
            shopPanel.SetActive(false);
        }

        private void BuildBuyRow(Transform parent, ItemData item, int playerGold)
        {
            GameObject rowGO = new GameObject($"BuyRow_{item.itemName}", typeof(RectTransform), typeof(Image));
            rowGO.transform.SetParent(parent, false);

            var rowImg = rowGO.GetComponent<Image>();
            rowImg.sprite = ProceduralUIAssetCache.GetRoundedBarSprite();
            rowImg.type = Image.Type.Sliced;
            rowImg.color = WoodenBoardStyle.DarkOakSubtle;
            rowImg.raycastTarget = false;

            var rowLayout = rowGO.AddComponent<HorizontalLayoutGroup>();
            rowLayout.padding = new RectOffset(10, 10, 8, 8);
            rowLayout.spacing = 10;
            rowLayout.childAlignment = TextAnchor.MiddleLeft;
            rowLayout.childControlWidth = true;
            rowLayout.childControlHeight = true;
            rowLayout.childForceExpandWidth = false;
            rowLayout.childForceExpandHeight = false;

            var rowElem = rowGO.AddComponent<LayoutElement>();
            rowElem.minHeight = 64;
            rowElem.preferredHeight = 64;
            rowElem.flexibleWidth = 1;

            CreateItemIcon(rowGO.transform, item.itemIcon);

            GameObject infoGO = new GameObject("Info", typeof(RectTransform), typeof(TextMeshProUGUI));
            infoGO.transform.SetParent(rowGO.transform, false);
            var infoTmp = infoGO.GetComponent<TextMeshProUGUI>();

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
            infoTmp.fontSize = 14;
            infoTmp.color = Color.white;
            infoTmp.alignment = TextAlignmentOptions.MidlineLeft;
            infoTmp.textWrappingMode = TextWrappingModes.Normal;
            infoTmp.overflowMode = TextOverflowModes.Ellipsis;
            infoTmp.raycastTarget = false;

            var infoElem = infoGO.AddComponent<LayoutElement>();
            infoElem.minWidth = 140;
            infoElem.preferredWidth = -1;
            infoElem.flexibleWidth = 1;
            infoElem.minHeight = 44;
            infoElem.preferredHeight = 48;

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

            GameObject rowGO = new GameObject("BuyRow_LandExpansionDeed", typeof(RectTransform), typeof(Image));
            rowGO.transform.SetParent(parent, false);

            RectTransform rowRT = rowGO.GetComponent<RectTransform>();
            rowRT.sizeDelta = new Vector2(0f, 68f);

            var rowElem = rowGO.AddComponent<LayoutElement>();
            rowElem.minHeight = 68f;
            rowElem.preferredHeight = 68f;
            rowElem.flexibleWidth = 1f;

            Image rowBg = rowGO.GetComponent<Image>();
            rowBg.sprite = ProceduralUIAssetCache.GetRoundedBarSprite();
            rowBg.type = Image.Type.Sliced;
            rowBg.color = new Color(0.12f, 0.18f, 0.14f, 0.90f);

            var layout = rowGO.AddComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            layout.spacing = 10f;
            layout.padding = new RectOffset(10, 10, 8, 8);

            GameObject iconGO = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconGO.transform.SetParent(rowGO.transform, false);
            var iconElem = iconGO.AddComponent<LayoutElement>();
            iconElem.minWidth = 44f;
            iconElem.preferredWidth = 44f;
            iconElem.flexibleWidth = 0f;
            iconElem.minHeight = 44f;
            iconElem.preferredHeight = 44f;
            var iconImg = iconGO.GetComponent<Image>();
            iconImg.sprite = ProceduralUIAssetCache.GetRoundedBarSprite();
            iconImg.type = Image.Type.Sliced;
            iconImg.color = new Color(0.35f, 0.85f, 0.45f, 1f);

            GameObject infoGO = new GameObject("Info", typeof(RectTransform), typeof(TextMeshProUGUI));
            infoGO.transform.SetParent(rowGO.transform, false);
            var infoElem = infoGO.AddComponent<LayoutElement>();
            infoElem.minWidth = 140f;
            infoElem.preferredWidth = -1f;
            infoElem.flexibleWidth = 1f;
            infoElem.minHeight = 48f;
            infoElem.preferredHeight = 52f;
            var infoTmp = infoGO.GetComponent<TextMeshProUGUI>();
            infoTmp.fontSize = 14;
            infoTmp.color = Color.white;
            infoTmp.alignment = TextAlignmentOptions.MidlineLeft;
            infoTmp.textWrappingMode = TextWrappingModes.Normal;
            infoTmp.overflowMode = TextOverflowModes.Ellipsis;
            infoTmp.raycastTarget = false;

            string statusBadge = isMax
                ? "<color=#38C773>[MAX EXPANSION]</color>"
                : "<color=#FFD54F>[+2 FARMLAND PLOTS]</color>";
            infoTmp.text = $"<b>Land Expansion Deed</b> {statusBadge}\n" +
                           $"<color=#FFD700>{cost:N0} G</color>  <size=11><color=#A0AAB8>Unlocks 2 arable soil plots ({curPlots}/{maxPlots} Plots Active)</color></size>";

            GameObject btnGO = new GameObject("BtnBuyDeed", typeof(RectTransform), typeof(Image), typeof(Button));
            btnGO.transform.SetParent(rowGO.transform, false);
            var btnElem = btnGO.AddComponent<LayoutElement>();
            btnElem.minWidth = 144f;
            btnElem.preferredWidth = 144f;
            btnElem.flexibleWidth = 0f;
            btnElem.minHeight = 38f;
            btnElem.preferredHeight = 38f;
            var btnImg = btnGO.GetComponent<Image>();
            btnImg.sprite = ProceduralUIAssetCache.GetRoundedBarSprite();
            btnImg.type = Image.Type.Sliced;
            var btn = btnGO.GetComponent<Button>();

            GameObject btnTxtGO = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            btnTxtGO.transform.SetParent(btnGO.transform, false);
            var btnTxtRT = btnTxtGO.GetComponent<RectTransform>();
            btnTxtRT.anchorMin = Vector2.zero;
            btnTxtRT.anchorMax = Vector2.one;
            btnTxtRT.sizeDelta = Vector2.zero;
            var btnTmp = btnTxtGO.GetComponent<TextMeshProUGUI>();
            btnTmp.fontSize = 13;
            btnTmp.enableAutoSizing = true;
            btnTmp.fontSizeMin = 10f;
            btnTmp.fontSizeMax = 13f;
            btnTmp.fontStyle = FontStyles.Bold;
            btnTmp.alignment = TextAlignmentOptions.Center;
            btnTmp.textWrappingMode = TextWrappingModes.NoWrap;
            btnTmp.raycastTarget = false;

            bool canAfford = playerGold >= cost && !isMax;
            btn.interactable = canAfford;
            btnImg.color = isMax
                ? new Color(0.2f, 0.2f, 0.2f, 0.5f)
                : (canAfford ? new Color(0.18f, 0.65f, 0.35f, 1f) : new Color(0.3f, 0.3f, 0.35f, 0.5f));
            btnTmp.text = ShopPricingFormatter.FormatLandDeedButtonLabel(isMax, canAfford, cost);

            btn.onClick.RemoveListener(HandlePurchaseLandDeedClicked);
            btn.onClick.AddListener(HandlePurchaseLandDeedClicked);
            _buyDynamicButtonBindings.Add(new ButtonListenerBinding(btn, HandlePurchaseLandDeedClicked));
        }

        private void CreateSellRow(Transform parent, ItemData item, int ownedCount)
        {
            GameObject rowGO = new GameObject($"SellRow_{item.itemName}", typeof(RectTransform), typeof(Image));
            rowGO.transform.SetParent(parent, false);

            var rowImg = rowGO.GetComponent<Image>();
            rowImg.sprite = ProceduralUIAssetCache.GetRoundedBarSprite();
            rowImg.type = Image.Type.Sliced;
            rowImg.color = WoodenBoardStyle.DarkOakSubtle;
            rowImg.raycastTarget = false;

            var rowLayout = rowGO.AddComponent<HorizontalLayoutGroup>();
            rowLayout.padding = new RectOffset(10, 10, 8, 8);
            rowLayout.spacing = 10;
            rowLayout.childAlignment = TextAnchor.MiddleLeft;
            rowLayout.childControlWidth = true;
            rowLayout.childControlHeight = true;
            rowLayout.childForceExpandWidth = false;
            rowLayout.childForceExpandHeight = false;

            var rowElem = rowGO.AddComponent<LayoutElement>();
            rowElem.minHeight = 64;
            rowElem.preferredHeight = 64;
            rowElem.flexibleWidth = 1;

            CreateItemIcon(rowGO.transform, item.itemIcon);

            int unitPrice = ResolveSellUnitPrice(item);
            GameObject infoGO = new GameObject("Info", typeof(RectTransform), typeof(TextMeshProUGUI));
            infoGO.transform.SetParent(rowGO.transform, false);
            var infoTmp = infoGO.GetComponent<TextMeshProUGUI>();
            infoTmp.text = ShopPricingFormatter.FormatSellRowInfo(item.itemName, ownedCount, unitPrice);
            infoTmp.fontSize = 14;
            infoTmp.color = Color.white;
            infoTmp.alignment = TextAlignmentOptions.MidlineLeft;
            infoTmp.textWrappingMode = TextWrappingModes.Normal;
            infoTmp.overflowMode = TextOverflowModes.Ellipsis;
            infoTmp.raycastTarget = false;

            var infoElem = infoGO.AddComponent<LayoutElement>();
            infoElem.minWidth = 140;
            infoElem.preferredWidth = -1;
            infoElem.flexibleWidth = 1;
            infoElem.minHeight = 44;
            infoElem.preferredHeight = 48;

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
            GameObject emptyGO = new GameObject("EmptyState", typeof(RectTransform), typeof(TextMeshProUGUI));
            emptyGO.transform.SetParent(parent, false);
            var rect = emptyGO.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(520, 100);
            var emptyElem = emptyGO.AddComponent<LayoutElement>();
            emptyElem.minHeight = 100f;
            emptyElem.preferredHeight = 100f;
            emptyElem.flexibleWidth = 1f;

            var tmp = emptyGO.GetComponent<TextMeshProUGUI>();
            tmp.text = message;
            tmp.fontSize = 16;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = WoodenBoardStyle.TextMutedWarm;
            tmp.raycastTarget = false;
        }

        private static void CreateItemIcon(Transform parent, Sprite icon)
        {
            GameObject iconGO = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconGO.transform.SetParent(parent, false);
            var img = iconGO.GetComponent<Image>();
            img.sprite = icon;
            img.preserveAspect = true;
            img.raycastTarget = false;
            if (icon == null)
            {
                img.color = new Color(0.2f, 0.25f, 0.35f, 0.8f);
            }
            var elem = iconGO.AddComponent<LayoutElement>();
            elem.minWidth = 44;
            elem.preferredWidth = 44;
            elem.flexibleWidth = 0;
            elem.minHeight = 44;
            elem.preferredHeight = 44;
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
            GameObject btnGO = new GameObject($"Btn_{label}", typeof(RectTransform), typeof(Image), typeof(Button));
            btnGO.transform.SetParent(parent, false);
            var img = btnGO.GetComponent<Image>();
            img.sprite = ProceduralUIAssetCache.GetRoundedBarSprite();
            img.type = Image.Type.Sliced;
            img.color = bgColor;
            img.raycastTarget = true;

            var btn = btnGO.GetComponent<Button>();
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

            var elem = btnGO.AddComponent<LayoutElement>();
            elem.minWidth = width;
            elem.preferredWidth = width;
            elem.flexibleWidth = 0;
            elem.minHeight = 36;
            elem.preferredHeight = 36;

            GameObject textGO = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            textGO.transform.SetParent(btnGO.transform, false);
            var textRect = textGO.GetComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.sizeDelta = Vector2.zero;

            var tmp = textGO.GetComponent<TextMeshProUGUI>();
            tmp.text = label;
            tmp.fontSize = 13;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 10f;
            tmp.fontSizeMax = 13f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.color = interactable ? Color.white : new Color(0.7f, 0.7f, 0.7f, 0.6f);
            tmp.raycastTarget = false;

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
