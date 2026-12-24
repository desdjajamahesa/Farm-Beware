using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using TMPro;
using FarmBeware.Core.Runtime;
using FeaturesCommon.UI;
using FeaturesEconomy.PureLogic;

namespace FeaturesEconomy
{
    /// <summary>
    /// 2D Screen-Space Modal UI for the HayDay-style Farm Order Board.
    /// Displays active crop requests with live inventory counts, 1.2x (+20%) bonus payouts,
    /// Deliver actions, and Skip/Refresh order cycling.
    /// </summary>
    public class OrderBoardUI : MonoBehaviour, IModalWindow
    {
        public static OrderBoardUI Instance
        {
            get
            {
                if (instance == null)
                {
                    instance = FindFirstObjectByType<OrderBoardUI>(FindObjectsInactive.Include);
                }
                return instance;
            }
            private set => instance = value;
        }
        private static OrderBoardUI instance;

        [Header("UI References (Auto-Built if Null)")]
        [SerializeField] private GameObject boardPanel;
        [SerializeField] private TextMeshProUGUI goldBalanceText;
        [SerializeField] private TextMeshProUGUI marketSummaryText;
        [SerializeField] private Transform ordersContainer;
        [SerializeField] private Button closeButton;
        [SerializeField] private Button bottomCloseButton;
        [SerializeField] private Button backdropButton;
        [SerializeField] private TextMeshProUGUI toastBannerText;

        private OrderBoardInteractable activeBoard;
        private InventoryComponent playerInventory;
        private AudioSource audioSource;
        private Coroutine toastRoutine;
        private bool isOpen;

        public bool IsOpen => isOpen;

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }
            instance = this;
            EnsureUIHierarchy();
        }

        private void OnEnable()
        {
            if (DailyEconomyManager.Instance != null)
            {
                DailyEconomyManager.Instance.OnMarketPricesChanged -= HandleDataChanged;
                DailyEconomyManager.Instance.OnMarketPricesChanged += HandleDataChanged;
            }
        }

        private IWalletService _subscribedWallet;
        private InventoryComponent _subscribedInventory;

        private void ReleaseModalStateOnTeardown()
        {
            if (toastRoutine != null)
            {
                StopCoroutine(toastRoutine);
                toastRoutine = null;
            }
            if (_subscribedInventory != null)
            {
                _subscribedInventory.OnInventoryChanged -= HandleDataChanged;
                _subscribedInventory = null;
            }
            if (_subscribedWallet != null)
            {
                _subscribedWallet.OnGoldChanged -= UpdateGoldDisplay;
                _subscribedWallet = null;
            }
            if (DailyEconomyManager.HasInstance && DailyEconomyManager.Instance != null)
            {
                DailyEconomyManager.Instance.OnMarketPricesChanged -= HandleDataChanged;
            }
            UnsubscribeBoard();
            if (isOpen)
            {
                isOpen = false;
                if (boardPanel != null) boardPanel.SetActive(false);
                if (ModalStackManager.HasInstance && ModalStackManager.Instance != null)
                {
                    ModalStackManager.Instance.PopSpecific(this);
                }
                var playerCtx = ServiceLocator.Resolve<IPlayerContext>();
                if (playerCtx != null) playerCtx.RemoveInputLock("OrderBoardUI");
            }
        }

        private void OnDisable()
        {
            ReleaseModalStateOnTeardown();
        }

        private void OnDestroy()
        {
            ReleaseModalStateOnTeardown();
            if (closeButton != null) closeButton.onClick.RemoveListener(CloseBoard);
            if (bottomCloseButton != null) bottomCloseButton.onClick.RemoveListener(CloseBoard);
            if (backdropButton != null) backdropButton.onClick.RemoveListener(CloseBoard);
            if (instance == this)
                instance = null;
        }

        public void OpenBoard(OrderBoardInteractable board)
        {
            EnsureUIHierarchy();
            if (board == null) return;

            if (activeBoard != board)
            {
                UnsubscribeBoard();
                activeBoard = board;
                activeBoard.OnOrdersUpdated += HandleDataChanged;
            }

            if (_subscribedInventory != null)
            {
                _subscribedInventory.OnInventoryChanged -= HandleDataChanged;
            }
            playerInventory = ResolvePlayerInventory();
            _subscribedInventory = playerInventory;
            if (_subscribedInventory != null)
            {
                _subscribedInventory.OnInventoryChanged -= HandleDataChanged;
                _subscribedInventory.OnInventoryChanged += HandleDataChanged;
            }

            if (_subscribedWallet != null)
            {
                _subscribedWallet.OnGoldChanged -= UpdateGoldDisplay;
            }
            IWalletService wallet = ServiceLocator.Resolve<IWalletService>();
            if (wallet == null && PlayerWallet.HasInstance) wallet = PlayerWallet.Instance;
            _subscribedWallet = wallet;
            if (_subscribedWallet != null)
            {
                _subscribedWallet.OnGoldChanged -= UpdateGoldDisplay;
                _subscribedWallet.OnGoldChanged += UpdateGoldDisplay;
                UpdateGoldDisplay(_subscribedWallet.CurrentGold);
            }

            var playerCtx = ServiceLocator.Resolve<IPlayerContext>();
            playerCtx?.AddInputLock("OrderBoardUI");

            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;

            isOpen = true;
            if (ModalStackManager.Instance != null) ModalStackManager.Instance.Push(this);
            if (boardPanel != null)
            {
                boardPanel.SetActive(true);
            }

            RefreshOrderList();
        }

        public void CloseBoard()
        {
            isOpen = false;
            if (ModalStackManager.HasInstance && ModalStackManager.Instance != null)
            {
                ModalStackManager.Instance.PopSpecific(this);
            }
            if (boardPanel != null)
            {
                boardPanel.SetActive(false);
            }

            if (playerInventory != null)
            {
                playerInventory.OnInventoryChanged -= HandleDataChanged;
            }

            ServiceLocator.Resolve<IPlayerContext>()?.RemoveInputLock("OrderBoardUI");

            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
            UIModalHelper.LastFrameUIPanelClosed = Time.frameCount;
        }

        void IModalWindow.OpenModal() => OpenBoard(activeBoard ?? FindFirstObjectByType<OrderBoardInteractable>());
        void IModalWindow.CloseModal() => CloseBoard();

        private void UnsubscribeBoard()
        {
            if (activeBoard != null)
            {
                activeBoard.OnOrdersUpdated -= HandleDataChanged;
            }
        }

        private void HandleDataChanged()
        {
            if (!isOpen) return;
            RefreshOrderList();
        }

        private void UpdateGoldDisplay(int gold)
        {
            if (goldBalanceText != null)
            {
                goldBalanceText.text = $"Gold: <color=#FFD700>{gold:N0} G</color>";
            }
        }

        private void RefreshOrderList()
        {
            if (ordersContainer == null) return;
            ClearContainer(ordersContainer);
            UpdateMarketSummary();

            if (activeBoard == null || activeBoard.ActiveOrders == null || activeBoard.ActiveOrders.Count == 0)
            {
                ShowEmptyState("No agricultural orders available right now.");
                return;
            }

            playerInventory = ResolvePlayerInventory();
            IReadOnlyList<BoardOrderSlot> orders = activeBoard.ActiveOrders;
            for (int i = 0; i < orders.Count; i++)
            {
                BuildOrderRow(i, orders[i]);
            }
        }

        private void UpdateMarketSummary()
        {
            if (marketSummaryText == null) return;

            var econ = DailyEconomyManager.Instance;
            int sp = econ != null ? econ.SweetPotatoPrice : 425;
            int taro = econ != null ? econ.TaroPrice : 800;
            int corn = econ != null ? econ.CornPrice : 800;
            marketSummaryText.text =
                $"Today Clean Crop Base Rates: Sweet Potato {sp:N0}G  •  Taro {taro:N0}G  •  Corn {corn:N0}G  |  <color=#52E58A>Board Bonus: 1.2x (+20%, Clean Only)</color>";
        }

        private void BuildOrderRow(int slotIndex, BoardOrderSlot slot)
        {
            if (slot == null) return;

            ItemData item = activeBoard.ResolveOrderItem(slot);
            if (item == null) return;

            int ownedCount = playerInventory != null ? playerInventory.CountItem(item) : 0;
            bool canDeliver = ownedCount >= slot.RequiredQuantity;
            BoardOrderPriceBreakdown pricing = activeBoard.GetOrderPricing(slot);

            GameObject rowGO = new GameObject($"OrderRow_{slotIndex}_{item.itemId}", typeof(RectTransform), typeof(Image));
            rowGO.transform.SetParent(ordersContainer, false);

            var rowImg = rowGO.GetComponent<Image>();
            rowImg.sprite = ProceduralUIAssetCache.GetRoundedBarSprite();
            rowImg.type = Image.Type.Sliced;
            rowImg.color = canDeliver
                ? new Color(0.14f, 0.24f, 0.14f, 0.85f)
                : WoodenBoardStyle.DarkOakSubtle;
            rowImg.raycastTarget = false;

            var rowLayout = rowGO.AddComponent<HorizontalLayoutGroup>();
            rowLayout.padding = new RectOffset(12, 12, 8, 8);
            rowLayout.spacing = 8f;
            rowLayout.childAlignment = TextAnchor.MiddleLeft;
            rowLayout.childControlWidth = true;
            rowLayout.childControlHeight = true;
            rowLayout.childForceExpandWidth = false;
            rowLayout.childForceExpandHeight = true;

            var rowElem = rowGO.AddComponent<LayoutElement>();
            rowElem.minHeight = 82f;
            rowElem.preferredHeight = 82f;
            rowElem.flexibleWidth = 1f;

            // 1. Item Icon
            CreateItemIcon(rowGO.transform, item.itemIcon);

            // 2. Request Details
            GameObject infoGO = new GameObject("RequestInfo", typeof(RectTransform), typeof(TextMeshProUGUI));
            infoGO.transform.SetParent(rowGO.transform, false);
            var infoTmp = infoGO.GetComponent<TextMeshProUGUI>();
            string cleanBadge = "<color=#4FC3F7>[CLEAN • 1.2x]</color>";
            string progressColor = canDeliver ? "#52E58A" : "#FF8A65";
            infoTmp.text =
                $"<b>{slot.CustomerName}</b>  {cleanBadge}\n" +
                $"Request: <b>{slot.RequiredQuantity}x {item.itemName}</b>   <color={progressColor}>(Bag: {ownedCount}/{slot.RequiredQuantity})</color>\n" +
                $"<size=11><color=#9AA6B8>{slot.FlavorNote}</color></size>";
            infoTmp.fontSize = 14f;
            infoTmp.color = Color.white;
            infoTmp.alignment = TextAlignmentOptions.MidlineLeft;
            infoTmp.raycastTarget = false;

            var infoElem = infoGO.AddComponent<LayoutElement>();
            infoElem.minWidth = 160f;
            infoElem.preferredWidth = 220f;
            infoElem.flexibleWidth = 1f;

            // 3. Payout Column (Normal vs 1.2x Board)
            GameObject priceGO = new GameObject("PayoutInfo", typeof(RectTransform), typeof(TextMeshProUGUI));
            priceGO.transform.SetParent(rowGO.transform, false);
            var priceTmp = priceGO.GetComponent<TextMeshProUGUI>();
            priceTmp.text =
                $"<size=11><color=#8E9BAE>Normal: {pricing.BaseTotalPrice:N0} G</color></size>\n" +
                $"<b><color=#FFD700>{pricing.BoardTotalReward:N0} G</color></b>\n" +
                $"<size=11><color=#52E58A>+{pricing.BonusGold:N0} G (+20%)</color></size>";
            priceTmp.fontSize = 16f;
            priceTmp.color = Color.white;
            priceTmp.alignment = TextAlignmentOptions.MidlineRight;
            priceTmp.raycastTarget = false;

            var priceElem = priceGO.AddComponent<LayoutElement>();
            priceElem.minWidth = 125f;
            priceElem.preferredWidth = 125f;
            priceElem.flexibleWidth = 0f;

            // 4. Deliver Button
            Color deliverColor = canDeliver ? new Color(0.16f, 0.62f, 0.34f, 1f) : new Color(0.24f, 0.27f, 0.32f, 0.65f);
            CreateButton(
                rowGO.transform,
                canDeliver ? "Deliver" : "Need Crops",
                104f,
                deliverColor,
                canDeliver,
                () => OnDeliverClicked(slotIndex));

            // 5. Skip / Refresh Button (HayDay-style cycle)
            CreateButton(
                rowGO.transform,
                "New",
                60f,
                new Color(0.28f, 0.33f, 0.42f, 0.95f),
                true,
                () => OnSkipClicked(slotIndex));
        }

        private void OnDeliverClicked(int slotIndex)
        {
            if (activeBoard == null) return;

            playerInventory = ResolvePlayerInventory();
            PlayerWallet wallet = PlayerWallet.Instance;
            if (wallet == null) wallet = ServiceLocator.Resolve<IWalletService>() as PlayerWallet;

            if (activeBoard.TryFulfillOrder(slotIndex, playerInventory, wallet, out _, out string msg))
            {
                PlayCoinSfx();
                ShowToast(msg, new Color(0.35f, 0.95f, 0.55f, 1f), true);
                if (wallet != null)
                {
                    UpdateGoldDisplay(wallet.CurrentGold);
                }
                RefreshOrderList();
            }
            else
            {
                ShowToast(msg, new Color(1f, 0.45f, 0.35f, 1f), false);
                RefreshOrderList();
            }
        }

        private void OnSkipClicked(int slotIndex)
        {
            if (activeBoard == null) return;

            if (activeBoard.TryReplaceOrder(slotIndex))
            {
                ShowToast("Requested a fresh board order slip.", new Color(0.75f, 0.88f, 1f, 1f), false);
                RefreshOrderList();
            }
        }

        private void ShowToast(string message, Color color, bool spawnWorldPopup)
        {
            if (toastBannerText != null)
            {
                toastBannerText.text = message;
                toastBannerText.color = color;
                if (toastRoutine != null) StopCoroutine(toastRoutine);
                toastRoutine = StartCoroutine(RoutineFadeToast());
            }

            if (spawnWorldPopup)
            {
                var fct = ServiceLocator.Resolve<IFloatingTextService>();
                var playerCtx = ServiceLocator.Resolve<IPlayerContext>();
                if (fct != null && playerCtx != null)
                {
                    fct.SpawnText(playerCtx.Transform.position + Vector3.up * 1.5f, message, color);
                }
            }
        }

        private IEnumerator RoutineFadeToast()
        {
            if (toastBannerText == null) yield break;

            Color c = toastBannerText.color;
            toastBannerText.color = new Color(c.r, c.g, c.b, 1f);
            yield return new WaitForSecondsRealtime(2.2f);

            float elapsed = 0f;
            const float fadeDuration = 0.4f;
            while (elapsed < fadeDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                if (toastBannerText != null)
                {
                    toastBannerText.color = new Color(c.r, c.g, c.b, Mathf.Lerp(1f, 0f, elapsed / fadeDuration));
                }
                yield return null;
            }

            if (toastBannerText != null)
            {
                toastBannerText.text = string.Empty;
            }
            toastRoutine = null;
        }

        private void PlayCoinSfx()
        {
            if (audioSource == null)
            {
                audioSource = GetComponent<AudioSource>();
                if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
                audioSource.playOnAwake = false;
                audioSource.spatialBlend = 0f;
            }
            audioSource.pitch = Random.Range(0.97f, 1.03f);
            audioSource.PlayOneShot(MerchantShopUI.GetSellCoinClip(), 0.75f);
        }

        private InventoryComponent ResolvePlayerInventory()
        {
            if (playerInventory != null && playerInventory.CompareTag("Player"))
                return playerInventory;

            var playerObj = GameObject.FindWithTag("Player");
            if (playerObj != null && playerObj.TryGetComponent<InventoryComponent>(out var inv))
                return inv;

            var ctx = ServiceLocator.Resolve<IPlayerContext>();
            return ctx != null ? ctx.GetPlayerComponent<InventoryComponent>() : null;
        }

        private void ClearContainer(Transform container) => ProceduralUIFactory.ClearChildren(container);

        private void ShowEmptyState(string message)
        {
            var tmp = ProceduralUIFactory.CreateLabel("EmptyState", ordersContainer, Vector2.zero, Vector2.one,
                message, 16f, new Color(0.65f, 0.72f, 0.82f, 0.85f), TextAlignmentOptions.Center);
            tmp.rectTransform.sizeDelta = new Vector2(680f, 100f);
        }

        private static void CreateItemIcon(Transform parent, Sprite icon)
        {
            Image img = ProceduralUIFactory.CreateImage("Icon", parent, Vector2.zero, Vector2.one);
            img.sprite = icon;
            if (icon == null) img.color = new Color(0.22f, 0.27f, 0.35f, 0.8f);
            ProceduralUIFactory.EnsureLayoutSize(img.transform, minWidth: 46f, preferredWidth: 46f, minHeight: 46f, preferredHeight: 46f);
        }

        private static void CreateButton(
            Transform parent, string label, float width, Color bgColor, bool interactable, UnityEngine.Events.UnityAction onClick)
        {
            Color textColor = interactable ? Color.white : new Color(0.72f, 0.72f, 0.72f, 0.7f);
            Button btn = ProceduralUIFactory.CreateRoundedButton($"Btn_{label}", parent, label, bgColor, 13f, out _, textColor, onClick: onClick);
            btn.interactable = interactable;
            ProceduralUIFactory.EnsureLayoutSize(btn.transform, minWidth: width, preferredWidth: width, minHeight: 40f, preferredHeight: 40f);
        }

        /// <summary>
        /// Builds the Panel_OrderBoard hierarchy under UI_Canvas if not already present.
        /// </summary>
        public void EnsureUIHierarchy()
        {
            if (boardPanel != null)
            {
                ResolveChildReferences();
                BindButtons();
                return;
            }

            Canvas screenCanvas = CanvasHelper.ResolveMainUICanvas();
            if (screenCanvas == null) return;

            Transform existing = screenCanvas.transform.Find("Panel_OrderBoard");
            if (existing != null)
            {
                boardPanel = existing.gameObject;
                ResolveChildReferences();
                BindButtons();
                return;
            }

            WoodenBoardModalRefs shell = ProceduralUIFactory.CreateWoodenBoardModalShell(
                "Panel_OrderBoard", screenCanvas.transform, "OrderBoardModalCard", new Vector2(1280f, 715f),
                "FARM ORDER BOARD", 21f, createHeaderBar: true, backdropName: "BackdropDimmer");
            boardPanel = shell.Root;
            backdropButton = shell.BackdropButton;
            closeButton = shell.CloseXButton;
            Transform cardTr = shell.Card.transform;

            CreateTMP(shell.HeaderBar.transform, "SubtitleText", "Deliver washed crops for +20% Gold!", 12.5f, FontStyles.Normal,
                WoodenBoardStyle.TextMutedWarm, TextAlignmentOptions.Center,
                new Vector2(WoodenBoardStyle.LeftPaneMin.x, 0.790f),
                new Vector2(WoodenBoardStyle.LeftPaneMax.x, WoodenBoardStyle.LeftPaneMax.y), new Vector2(-16f, 0f));

            GameObject goldPill = CreateAnchoredBar(cardTr, "GoldPill",
                new Vector2(WoodenBoardStyle.LeftPaneMin.x, 0.690f), new Vector2(WoodenBoardStyle.LeftPaneMax.x, 0.782f),
                new Vector2(-16f, -4f), WoodenBoardStyle.DarkOakHeader);
            goldBalanceText = CreateTMP(goldPill.transform, "GoldText", "Gold: <color=#FFD700>0 G</color>", 16f, FontStyles.Bold,
                WoodenBoardStyle.TextCream, TextAlignmentOptions.Center, Vector2.zero, Vector2.one, new Vector2(-12f, 0f));

            GameObject ratePill = CreateAnchoredBar(cardTr, "MarketRatePill",
                new Vector2(WoodenBoardStyle.LeftPaneMin.x, 0.250f), new Vector2(WoodenBoardStyle.LeftPaneMax.x, 0.675f),
                new Vector2(-16f, -4f), WoodenBoardStyle.DarkOakOverlay);
            marketSummaryText = CreateTMP(ratePill.transform, "RateSummary", "", 13f, FontStyles.Normal,
                WoodenBoardStyle.TextCream, TextAlignmentOptions.Center, Vector2.zero, Vector2.one, new Vector2(-18f, -16f));

            ProceduralUIFactory.CreateRectMaskScrollView(
                "OrderScrollView", cardTr, WoodenBoardStyle.RightPaneMin, WoodenBoardStyle.RightPaneMax,
                10f, 8f, 10f, 8f, WoodenBoardStyle.DarkOakOverlay, out RectTransform contentRt,
                contentName: "OrdersContent", padH: 8, padV: 8, spacing: 10f, scrollSensitivity: 25f);
            ordersContainer = contentRt;

            toastBannerText = ProceduralUIFactory.CreateLabel("ToastBannerText", cardTr,
                new Vector2(WoodenBoardStyle.LeftPaneMin.x, 0.148f), new Vector2(WoodenBoardStyle.LeftPaneMax.x, 0.240f),
                string.Empty, 13f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            WoodenBoardStyle.SetAnchorRegion(toastBannerText.rectTransform,
                new Vector2(WoodenBoardStyle.LeftPaneMin.x, 0.148f), new Vector2(WoodenBoardStyle.LeftPaneMax.x, 0.240f), 10f, 2f, 10f, 2f);

            GameObject bottomGO = CreateAnchoredBar(cardTr, "BottomBar",
                new Vector2(WoodenBoardStyle.LeftPaneMin.x, WoodenBoardStyle.LeftPaneMin.y),
                new Vector2(WoodenBoardStyle.LeftPaneMax.x, 0.140f), new Vector2(-16f, -4f));
            bottomCloseButton = ProceduralUIFactory.CreateRoundedButton(
                "Btn_CloseBoard", bottomGO.transform, "CLOSE BOARD (ESC)", WoodenBoardStyle.BtnSecondary, 13.5f, out _, WoodenBoardStyle.TextCream);

            BindButtons();
            boardPanel.SetActive(false);
        }

        private static T FindChildComponent<T>(Transform parent, string path) where T : Component =>
            ProceduralUIFactory.FindChildComponent<T>(parent, path);

        private void ResolveChildReferences()
        {
            if (boardPanel == null) return;
            Transform card = boardPanel.transform.Find("OrderBoardModalCard");
            if (backdropButton == null) backdropButton = FindChildComponent<Button>(boardPanel.transform, "BackdropDimmer");
            if (card == null) return;

            if (closeButton == null) closeButton = FindChildComponent<Button>(card, "HeaderBar/Btn_XClose");
            if (bottomCloseButton == null) bottomCloseButton = FindChildComponent<Button>(card, "BottomBar/Btn_CloseBoard");
            if (goldBalanceText == null) goldBalanceText = FindChildComponent<TextMeshProUGUI>(card, "GoldPill/GoldText");
            if (marketSummaryText == null) marketSummaryText = FindChildComponent<TextMeshProUGUI>(card, "MarketRatePill/RateSummary");
            if (toastBannerText == null) toastBannerText = FindChildComponent<TextMeshProUGUI>(card, "ToastBannerText");
            if (ordersContainer == null) ordersContainer = card.Find("OrderScrollView/Viewport/OrdersContent");
        }

        private void BindButtons()
        {
            BindClose(closeButton);
            BindClose(bottomCloseButton);
            BindClose(backdropButton);
        }

        private void BindClose(Button btn)
        {
            if (btn == null) return;
            btn.onClick.RemoveListener(CloseBoard);
            btn.onClick.AddListener(CloseBoard);
        }

        private static GameObject CreateAnchoredBar(
            Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 sizeDelta, Color? bgColor = null)
        {
            GameObject go = bgColor.HasValue
                ? ProceduralUIFactory.CreatePanel(name, parent, anchorMin, anchorMax, bgColor.Value)
                : ProceduralUIFactory.CreateContainer(name, parent, anchorMin, anchorMax);
            ProceduralUIFactory.SetAnchoredRect(go.GetComponent<RectTransform>(), anchorMin, anchorMax, new Vector2(0.5f, 0.5f), Vector2.zero, sizeDelta);
            return go;
        }

        private static TextMeshProUGUI CreateTMP(
            Transform parent, string name, string text, float fontSize, FontStyles style, Color color,
            TextAlignmentOptions align, Vector2 anchorMin, Vector2 anchorMax, Vector2? sizeDelta = null)
        {
            TextMeshProUGUI tmp = ProceduralUIFactory.CreateLabel(name, parent, anchorMin, anchorMax, text, fontSize, color, align, style);
            tmp.rectTransform.sizeDelta = sizeDelta.HasValue ? sizeDelta.Value : Vector2.zero;
            return tmp;
        }
    }
}
