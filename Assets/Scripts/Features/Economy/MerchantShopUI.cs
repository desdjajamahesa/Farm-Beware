using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using TMPro;
using FarmBeware.Core.Runtime;
using FeaturesEconomy.Core;

namespace FeaturesEconomy
{
    /// <summary>
    /// Thin uGUI modal adapter for Merchant Shop operations.
    /// Delegates catalog filtering, descriptor mapping, pricing, and buy/sell validation to FeaturesEconomy.Core.
    /// </summary>
    public partial class MerchantShopUI : MonoBehaviour, IModalWindow
    {
        public static MerchantShopUI Instance
        {
            get
            {
                if (instance == null)
                {
                    instance = FindFirstObjectByType<MerchantShopUI>(FindObjectsInactive.Include);
                }
                return instance;
            }
            private set => instance = value;
        }
        private static MerchantShopUI instance;

        [Header("Shop Inventory (Seeds for Sale)")]
        [SerializeField] private List<ItemData> itemsForSale = new List<ItemData>();

        [Header("UI References (Optional - dynamically bound if null)")]
        [SerializeField] private GameObject shopPanel;
        [SerializeField] private TextMeshProUGUI goldBalanceText;
        [SerializeField] private Transform buyContentContainer;
        [SerializeField] private Transform sellContentContainer;
        [SerializeField] private ScrollRect scrollRect;
        [SerializeField] private Button buyTabButton;
        [SerializeField] private Button sellTabButton;
        [SerializeField] private Image buyTabImage;
        [SerializeField] private Image sellTabImage;
        [SerializeField] private Button closeButton;
        [SerializeField] private Button bottomCloseButton;
        [SerializeField] private Button backdropButton;
        [SerializeField] private TextMeshProUGUI subtitleText;

        private bool isOpen;
        public bool IsOpen => isOpen;

        public enum ShopTab { Buy, Sell }
        private ShopTab currentTab = ShopTab.Buy;

        public enum ShopCategoryFilter
        {
            All = 0,
            WeaponsAndArmor = 1,
            Seeds = 2,
            Supplies = 3
        }
        private ShopCategoryFilter currentFilter = ShopCategoryFilter.All;
        private Transform categoryFilterBar;
        private readonly List<Button> filterButtons = new List<Button>();
        private readonly List<Image> filterButtonImages = new List<Image>();
        private readonly List<TextMeshProUGUI> filterButtonTexts = new List<TextMeshProUGUI>();

        private InventoryComponent playerInventory;
        private InventoryComponent _subscribedInventory;
        private IWalletService _subscribedWallet;

        // Cached lazy DIP services (invalidated in OnDisable/OnDestroy)
        private IWalletService _cachedWallet;
        private IModalStackService _cachedModalStack;
        private IPlayerInputLockService _cachedInputLock;
        private IPlayerLocomotionService _cachedLocomotion;
        private IPlayerActionFeedback _cachedActionFeedback;
        private IFarmingService _cachedFarming;
        private ITimeService _cachedTime;
        private IStorylineQuery _cachedStoryQuery;
        private IMerchantDialogueProvider _cachedDialogueProvider;
        private IFloatingTextService _cachedFloatingText;
        private DailyEconomyManager _cachedDailyEconomy;

        private Button _boundCloseButton;
        private Button _boundBottomCloseButton;
        private Button _boundBackdropButton;
        private Button _boundBuyTabButton;
        private Button _boundSellTabButton;

        private readonly struct ButtonListenerBinding
        {
            public readonly Button Button;
            public readonly UnityEngine.Events.UnityAction Action;

            public ButtonListenerBinding(Button button, UnityEngine.Events.UnityAction action)
            {
                Button = button;
                Action = action;
            }
        }

        private readonly List<ButtonListenerBinding> _buyDynamicButtonBindings = new List<ButtonListenerBinding>();
        private readonly List<ButtonListenerBinding> _sellDynamicButtonBindings = new List<ButtonListenerBinding>();
        private readonly List<ItemData> _filteredCatalogBuffer = new List<ItemData>();
        private readonly Dictionary<ItemData, int> _sellableItemsBuffer = new Dictionary<ItemData, int>();
        private UnityEngine.Events.UnityAction[] _filterClickHandlers;

        private readonly Color activeTabColor = WoodenBoardStyle.TabActive;
        private readonly Color inactiveTabColor = WoodenBoardStyle.TabInactive;

        // Cached Buy Rows for zero-allocation in-place updates
        private class BuyRowView
        {
            public ItemData item;
            public GameObject rowGO;
            public TextMeshProUGUI txtInfo;
            public bool isEquipped;
            public Button btnBuy1;
            public TextMeshProUGUI txtBuy1;
            public Image imgBuy1;
            public Button btnBuy5;
            public TextMeshProUGUI txtBuy5;
            public Image imgBuy5;
        }
        private readonly List<BuyRowView> cachedBuyRows = new List<BuyRowView>();

        private TextMeshProUGUI toastBannerText;
        private Coroutine toastRoutine;
        private Coroutine scrollSnapCoroutine;
        private AudioSource audioSource;
        private static AudioClip cachedCoinBuyClip;
        private static AudioClip cachedCoinSellClip;

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }
            instance = this;

            LoadSeedCatalog();
            EnsureUIHierarchy();
            ResolveReferencesAndBind();
        }

        private void OnEnable()
        {
            ResolveReferencesAndBind();
        }

        private void Start()
        {
            ResolveReferencesAndBind();
            SubscribeWalletEvents(ResolveWalletService());
        }

        private void OnDisable()
        {
            UnsubscribeInventoryEvents();
            ClearCachedServices();
        }

        private void OnDestroy()
        {
            UnbindAllUIListeners();
            UnsubscribeInventoryEvents();
            UnsubscribeWalletEvents();
            ClearCachedServices();

            if (instance == this)
            {
                instance = null;
            }
        }

        private void Update()
        {
            if (!isOpen) return;

            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                CloseShop();
            }
        }

        private static T ResolveCachedService<T>(ref T cache) where T : class
        {
            if (cache is UnityEngine.Object unityObj && unityObj == null)
            {
                cache = null;
            }

            if (cache == null)
            {
                ServiceLocator.TryGet(out cache);
            }

            return cache;
        }

        private void ClearCachedServices()
        {
            _cachedWallet = null;
            _cachedModalStack = null;
            _cachedInputLock = null;
            _cachedLocomotion = null;
            _cachedActionFeedback = null;
            _cachedFarming = null;
            _cachedTime = null;
            _cachedStoryQuery = null;
            _cachedDialogueProvider = null;
            _cachedFloatingText = null;
            _cachedDailyEconomy = null;
        }

        private IWalletService ResolveWalletService()
        {
            IWalletService wallet = ResolveCachedService(ref _cachedWallet);
            if (wallet == null)
            {
                PlayerWallet fallback = PlayerWallet.Instance;
                if (fallback != null)
                {
                    _cachedWallet = fallback;
                    wallet = fallback;
                }
            }
            return wallet;
        }

        private IModalStackService ResolveModalStackService()
        {
            IModalStackService stack = ResolveCachedService(ref _cachedModalStack);
            if (stack == null && ModalStackManager.HasInstance)
            {
                ModalStackManager fallback = ModalStackManager.Instance;
                if (fallback != null)
                {
                    _cachedModalStack = fallback;
                    stack = fallback;
                }
            }
            return stack;
        }

        private IPlayerInputLockService ResolveInputLockService() => ResolveCachedService(ref _cachedInputLock);
        private IPlayerLocomotionService ResolveLocomotionService() => ResolveCachedService(ref _cachedLocomotion);
        private IPlayerActionFeedback ResolvePlayerActionFeedback() => ResolveCachedService(ref _cachedActionFeedback);
        private IFarmingService ResolveFarmingService() => ResolveCachedService(ref _cachedFarming);
        private ITimeService ResolveTimeService() => ResolveCachedService(ref _cachedTime);
        private IStorylineQuery ResolveStorylineQuery() => ResolveCachedService(ref _cachedStoryQuery);
        private IMerchantDialogueProvider ResolveDialogueProvider() => ResolveCachedService(ref _cachedDialogueProvider);
        private IFloatingTextService ResolveFloatingTextService() => ResolveCachedService(ref _cachedFloatingText);

        private DailyEconomyManager ResolveDailyEconomy()
        {
            if (_cachedDailyEconomy == null)
            {
                _cachedDailyEconomy = DailyEconomyManager.Instance;
            }
            return _cachedDailyEconomy;
        }

        private int ResolveSellUnitPrice(ItemData item)
        {
            if (item == null) return 0;
            DailyEconomyManager economy = ResolveDailyEconomy();
            int marketPrice = economy != null ? economy.GetCropSellPrice(item) : 0;
            return ShopPricingFormatter.ResolveSellUnitPrice(marketPrice, item.sellPrice, item.isDirty);
        }

        private void SubscribeWalletEvents(IWalletService wallet)
        {
            if (ReferenceEquals(_subscribedWallet, wallet)) return;
            UnsubscribeWalletEvents();
            if (wallet != null)
            {
                wallet.OnGoldChanged -= UpdateGoldDisplay;
                wallet.OnGoldChanged += UpdateGoldDisplay;
                _subscribedWallet = wallet;
            }
        }

        private void UnsubscribeWalletEvents()
        {
            if (_subscribedWallet != null)
            {
                _subscribedWallet.OnGoldChanged -= UpdateGoldDisplay;
                _subscribedWallet = null;
            }
        }

        private void HandleBuyTabClicked() => SwitchTab(ShopTab.Buy);
        private void HandleSellTabClicked() => SwitchTab(ShopTab.Sell);
        private void HandleFilterAllClicked() => SetCategoryFilter(ShopCategoryFilter.All);
        private void HandleFilterWeaponsAndArmorClicked() => SetCategoryFilter(ShopCategoryFilter.WeaponsAndArmor);
        private void HandleFilterSeedsClicked() => SetCategoryFilter(ShopCategoryFilter.Seeds);
        private void HandleFilterSuppliesClicked() => SetCategoryFilter(ShopCategoryFilter.Supplies);

        private UnityEngine.Events.UnityAction GetFilterClickHandler(ShopCategoryFilter filter)
        {
            if (_filterClickHandlers == null)
            {
                _filterClickHandlers = new UnityEngine.Events.UnityAction[]
                {
                    HandleFilterAllClicked,
                    HandleFilterWeaponsAndArmorClicked,
                    HandleFilterSeedsClicked,
                    HandleFilterSuppliesClicked
                };
            }

            int idx = (int)filter;
            if (idx < 0 || idx >= _filterClickHandlers.Length)
            {
                return _filterClickHandlers[0];
            }

            return _filterClickHandlers[idx];
        }

        private void HandlePurchaseLandDeedClicked()
        {
            IFarmingService farmService = ResolveFarmingService();
            IWalletService wallet = ResolveWalletService();
            if (farmService != null && farmService.TryExpandPlots(wallet))
            {
                RefreshBuyList();
                UpdateGoldDisplay(wallet != null ? wallet.CurrentGold : 0);
            }
        }

        private void UnbindStaticButtonListeners()
        {
            if (_boundCloseButton != null) _boundCloseButton.onClick.RemoveListener(CloseShop);
            if (closeButton != null) closeButton.onClick.RemoveListener(CloseShop);
            _boundCloseButton = null;

            if (_boundBottomCloseButton != null) _boundBottomCloseButton.onClick.RemoveListener(CloseShop);
            if (bottomCloseButton != null) bottomCloseButton.onClick.RemoveListener(CloseShop);
            _boundBottomCloseButton = null;

            if (_boundBackdropButton != null) _boundBackdropButton.onClick.RemoveListener(CloseShop);
            if (backdropButton != null) backdropButton.onClick.RemoveListener(CloseShop);
            _boundBackdropButton = null;

            if (_boundBuyTabButton != null) _boundBuyTabButton.onClick.RemoveListener(HandleBuyTabClicked);
            if (buyTabButton != null) buyTabButton.onClick.RemoveListener(HandleBuyTabClicked);
            _boundBuyTabButton = null;

            if (_boundSellTabButton != null) _boundSellTabButton.onClick.RemoveListener(HandleSellTabClicked);
            if (sellTabButton != null) sellTabButton.onClick.RemoveListener(HandleSellTabClicked);
            _boundSellTabButton = null;

            for (int i = 0; i < filterButtons.Count; i++)
            {
                Button btn = filterButtons[i];
                if (btn == null) continue;
                btn.onClick.RemoveListener(HandleFilterAllClicked);
                btn.onClick.RemoveListener(HandleFilterWeaponsAndArmorClicked);
                btn.onClick.RemoveListener(HandleFilterSeedsClicked);
                btn.onClick.RemoveListener(HandleFilterSuppliesClicked);
            }
        }

        private static void UnbindDynamicButtons(List<ButtonListenerBinding> bindings)
        {
            for (int i = bindings.Count - 1; i >= 0; i--)
            {
                ButtonListenerBinding binding = bindings[i];
                if (binding.Button != null && binding.Action != null)
                {
                    binding.Button.onClick.RemoveListener(binding.Action);
                }
            }
            bindings.Clear();
        }

        private void UnbindAllUIListeners()
        {
            UnbindStaticButtonListeners();
            UnbindDynamicButtons(_buyDynamicButtonBindings);
            UnbindDynamicButtons(_sellDynamicButtonBindings);
        }

        private void LoadSeedCatalog()
        {
            if (itemsForSale == null) itemsForSale = new List<ItemData>();

            ItemDatabase db = Resources.Load<ItemDatabase>("Database/ItemDatabase");
            if (db != null && db.GetAllItems() != null)
            {
                foreach (ItemData item in db.GetAllItems())
                {
                    if (MerchantCatalogPresenter.IsShopCatalogEligible(item) && !itemsForSale.Contains(item))
                    {
                        itemsForSale.Add(item);
                    }
                }
            }

            ItemData[] allItems = Resources.FindObjectsOfTypeAll<ItemData>();
            for (int i = 0; i < allItems.Length; i++)
            {
                ItemData item = allItems[i];
                if (MerchantCatalogPresenter.IsShopCatalogEligible(item) && !itemsForSale.Contains(item))
                {
                    itemsForSale.Add(item);
                }
            }

#if UNITY_EDITOR
            string[] guids = UnityEditor.AssetDatabase.FindAssets("t:ItemData");
            for (int i = 0; i < guids.Length; i++)
            {
                string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guids[i]);
                ItemData item = UnityEditor.AssetDatabase.LoadAssetAtPath<ItemData>(path);
                if (MerchantCatalogPresenter.IsShopCatalogEligible(item) && !itemsForSale.Contains(item))
                {
                    itemsForSale.Add(item);
                }
            }
#endif
        }

        public void OpenShop(List<ItemData> customStock = null)
        {
            ResolveReferencesAndBind();

            if (customStock != null && customStock.Count > 0)
            {
                var filteredCustom = new List<ItemData>(customStock.Count);
                for (int i = 0; i < customStock.Count; i++)
                {
                    ItemData item = customStock[i];
                    if (MerchantCatalogPresenter.IsSellableShopCustomStockItem(item))
                    {
                        filteredCustom.Add(item);
                    }
                }
                itemsForSale = filteredCustom;
            }
            else if (itemsForSale == null || itemsForSale.Count == 0)
            {
                LoadSeedCatalog();
            }

            playerInventory = GetPlayerInventory();
            SubscribeInventoryEvents(playerInventory);

            IPlayerInputLockService inputLock = ResolveInputLockService();
            if (inputLock != null)
            {
                inputLock.AddInputLock("MerchantShopUI");
            }

            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;

            isOpen = true;
            IModalStackService modalStack = ResolveModalStackService();
            if (modalStack != null)
            {
                modalStack.Push(this);
            }

            if (shopPanel != null)
            {
                shopPanel.SetActive(true);
            }

            NarrativeTelemetryHooks.ReportMerchantOpened();
            UpdateMerchantArcGreeting();

            IWalletService wallet = ResolveWalletService();
            SubscribeWalletEvents(wallet);
            UpdateGoldDisplay(wallet != null ? wallet.CurrentGold : 0);
            SwitchTab(ShopTab.Buy);
            ResetScrollPosition();
        }

        private void UpdateMerchantArcGreeting()
        {
            if (subtitleText == null && shopPanel != null)
            {
                Transform fallbackSubtitle = shopPanel.transform.Find("ShopCard/HeaderBar/SubtitleText");
                if (fallbackSubtitle != null)
                {
                    subtitleText = fallbackSubtitle.GetComponent<TextMeshProUGUI>();
                }
            }
            if (subtitleText == null) return;

            IMerchantDialogueProvider dialogueProvider = ResolveDialogueProvider();
            if (dialogueProvider == null) return;

            ITimeService timeSvc = ResolveTimeService();
            int day = timeSvc != null ? timeSvc.CurrentDay : 1;
            int arc = day <= 0 ? 1 : Mathf.Clamp((day - 1) / 10 + 1, 1, 10);
            bool isPostEnding = day >= 101;

            IStorylineQuery storyQuery = ResolveStorylineQuery();
            if (storyQuery != null)
            {
                arc = storyQuery.CurrentChapter;
                isPostEnding = isPostEnding || storyQuery.HasCompletedDay100Ending;
            }

            string greeting = dialogueProvider.GetMerchantGreeting(
                day,
                arc,
                MerchantCatalogPresenter.IsCampaignBossDay(day),
                isPostEnding);
            if (!string.IsNullOrEmpty(greeting))
            {
                subtitleText.text = greeting;
            }
        }

        public void CloseShop()
        {
            if (scrollSnapCoroutine != null)
            {
                StopCoroutine(scrollSnapCoroutine);
                scrollSnapCoroutine = null;
            }

            isOpen = false;
            UnsubscribeInventoryEvents();

            IModalStackService modalStack = ResolveModalStackService();
            if (modalStack != null)
            {
                modalStack.PopSpecific(this);
            }

            if (shopPanel != null)
            {
                shopPanel.SetActive(false);
            }

            IPlayerInputLockService inputLock = ResolveInputLockService();
            if (inputLock != null)
            {
                inputLock.RemoveInputLock("MerchantShopUI");
            }

            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
            UIModalHelper.LastFrameUIPanelClosed = Time.frameCount;
        }

        void IModalWindow.OpenModal() => OpenShop();
        void IModalWindow.CloseModal() => CloseShop();

        public void SwitchTab(ShopTab tab)
        {
            currentTab = tab;

            if (buyTabImage != null)
                buyTabImage.color = (currentTab == ShopTab.Buy) ? activeTabColor : inactiveTabColor;
            if (sellTabImage != null)
                sellTabImage.color = (currentTab == ShopTab.Sell) ? activeTabColor : inactiveTabColor;

            if (buyContentContainer != null)
                buyContentContainer.gameObject.SetActive(currentTab == ShopTab.Buy);
            if (sellContentContainer != null)
                sellContentContainer.gameObject.SetActive(currentTab == ShopTab.Sell);

            if (categoryFilterBar != null)
                categoryFilterBar.gameObject.SetActive(currentTab == ShopTab.Buy);

            if (scrollRect != null)
            {
                scrollRect.content = (currentTab == ShopTab.Buy)
                    ? buyContentContainer as RectTransform
                    : sellContentContainer as RectTransform;
            }

            if (currentTab == ShopTab.Buy)
                RefreshBuyList();
            else
                RefreshSellList();

            ResetScrollPosition();
        }

        private void RefreshBuyList()
        {
            if (buyContentContainer == null) return;

            UnbindDynamicButtons(_buyDynamicButtonBindings);
            ClearContainer(buyContentContainer);
            cachedBuyRows.Clear();

            if (itemsForSale == null || itemsForSale.Count == 0)
            {
                ShowEmptyState(buyContentContainer, "No items available in merchant stock.");
                return;
            }

            IWalletService wallet = ResolveWalletService();
            int playerGold = wallet != null ? wallet.CurrentGold : 0;
            int matchedCount = 0;

            if (MerchantCatalogPresenter.ShowsLandDeedForFilter(currentFilter))
            {
                matchedCount++;
                BuildLandDeedRow(buyContentContainer, playerGold);
            }

            MerchantCatalogPresenter.FilterCatalog(
                itemsForSale,
                currentFilter,
                GetCurrentCampaignDay(),
                _filteredCatalogBuffer);

            for (int i = 0; i < _filteredCatalogBuffer.Count; i++)
            {
                matchedCount++;
                BuildBuyRow(buyContentContainer, _filteredCatalogBuffer[i], playerGold);
            }

            if (matchedCount == 0)
            {
                ShowEmptyState(buyContentContainer, "No items in this category currently for sale.");
            }
        }

        public void SetCategoryFilter(ShopCategoryFilter filter)
        {
            currentFilter = filter;
            UpdateFilterButtonVisuals();
            RefreshBuyList();
            ResetScrollPosition();
        }

        private static int GetCurrentCampaignDay()
        {
            ITimeService timeSvc = ServiceLocator.Resolve<ITimeService>();
            return timeSvc != null ? Mathf.Max(1, timeSvc.CurrentDay) : 1;
        }

        public static bool IsEquipmentUnlockedToday(EquipmentItemData eq)
        {
            if (eq == null) return false;
            return MerchantCatalogPresenter.IsEquipmentUnlockedOnDay(eq.unlockDay, GetCurrentCampaignDay());
        }

        /// <summary>
        /// Returns whether an item can currently be purchased from MerchantShopUI.
        /// Explicitly blocks buyPrice &lt;= 0 (e.g. Boss Cores with buyPrice == 0 cannot be bought for 0 G)
        /// and blocks locked Day 41+ Taro/Corn armor sets prior to their unlockDay.
        /// </summary>
        public static bool CanPurchaseItem(ItemData item)
        {
            return MerchantCatalogPresenter.CanPurchaseItem(item, GetCurrentCampaignDay());
        }

        public static bool IsUnsellableKeyItem(ItemData item)
        {
            return MerchantCatalogPresenter.IsUnsellableKeyItem(item);
        }

        private void SubscribeInventoryEvents(InventoryComponent inv)
        {
            if (ReferenceEquals(_subscribedInventory, inv)) return;
            UnsubscribeInventoryEvents();
            if (inv != null)
            {
                inv.OnInventoryChanged -= HandlePlayerInventoryChanged;
                inv.OnInventoryChanged += HandlePlayerInventoryChanged;
                _subscribedInventory = inv;
            }
        }

        private void UnsubscribeInventoryEvents()
        {
            if (_subscribedInventory != null)
            {
                _subscribedInventory.OnInventoryChanged -= HandlePlayerInventoryChanged;
                _subscribedInventory = null;
            }
        }

        private void HandlePlayerInventoryChanged()
        {
            if (!isOpen) return;
            if (currentTab == ShopTab.Buy)
            {
                UpdateBuyButtonStates();
            }
            else if (currentTab == ShopTab.Sell)
            {
                RefreshSellList();
            }
        }

        private void RefreshSellList()
        {
            if (sellContentContainer == null) return;

            UnbindDynamicButtons(_sellDynamicButtonBindings);
            ClearContainer(sellContentContainer);

            playerInventory = GetPlayerInventory();
            SubscribeInventoryEvents(playerInventory);
            if (playerInventory == null || playerInventory.slots == null)
            {
                ShowEmptyState(sellContentContainer, "Backpack inventory could not be loaded.");
                return;
            }

            MerchantCatalogPresenter.AggregateSellableItems(playerInventory.slots, _sellableItemsBuffer);
            if (_sellableItemsBuffer.Count == 0)
            {
                ShowEmptyState(sellContentContainer, "No harvest or produce in backpack to sell.\nGrow seeds on the farm and harvest them first!");
                return;
            }

            foreach (KeyValuePair<ItemData, int> kvp in _sellableItemsBuffer)
            {
                CreateSellRow(sellContentContainer, kvp.Key, kvp.Value);
            }
        }

        /// <summary>
        /// Executes an atomic, strictly verified buy transaction.
        /// Currency is deducted FIRST, with automatic refund if inventory is full.
        /// </summary>
        private void TryBuyItem(ItemData item, int count)
        {
            if (item == null || count <= 0 || item.buyPrice <= 0) return;

            IWalletService wallet = ResolveWalletService();
            int currentDay = GetCurrentCampaignDay();
            int currentGold = wallet != null ? wallet.CurrentGold : 0;

            playerInventory = GetPlayerInventory();
            SubscribeInventoryEvents(playerInventory);
            bool canAddFully = playerInventory != null && playerInventory.CanAddItemFully(item, count);

            BuyValidationResult validation = MerchantCatalogPresenter.ValidateBuy(
                item,
                count,
                currentDay,
                currentGold,
                canAddFully);

            if (validation.Status == BuyValidationStatus.LockedUntilDay)
            {
                ShowFloatingNotify($"Unlocks on Day {validation.UnlockDay}!", new Color(1f, 0.6f, 0.2f));
                return;
            }

            if (wallet == null || playerInventory == null) return;

            if (validation.Status == BuyValidationStatus.InsufficientFunds)
            {
                ShowFloatingNotify("Not enough Gold!", new Color(1f, 0.3f, 0.3f));
                UpdateBuyButtonStates();
                return;
            }

            if (validation.Status == BuyValidationStatus.BackpackFull)
            {
                ShowFloatingNotify("Backpack is full!", new Color(1f, 0.6f, 0.2f));
                UpdateBuyButtonStates();
                return;
            }

            if (!validation.IsValid) return;

            if (!wallet.SpendGold(validation.TotalCost))
            {
                ShowFloatingNotify("Transaction failed! Insufficient funds.", new Color(1f, 0.3f, 0.3f));
                UpdateBuyButtonStates();
                return;
            }

            int remainder = playerInventory.AddItemReturningRemainder(item, validation.Quantity);
            if (remainder > 0)
            {
                int addedAmount = validation.Quantity - remainder;
                bool rolledBack = addedAmount == 0 || playerInventory.RemoveItem(item, addedAmount);
                int refundUnits = rolledBack ? validation.Quantity : remainder;
                int refundGold = ShopPricingFormatter.CalculateTotalCost(item.buyPrice, refundUnits);
                wallet.AddGold(refundGold, countTowardEarnedAchievements: false);
                ShowFloatingNotify("Backpack is full! Gold refunded.", new Color(1f, 0.6f, 0.2f));
                UpdateBuyButtonStates();
                return;
            }

            ShowFloatingNotify($"-{validation.TotalCost:N0} G (Bought {validation.Quantity}x {item.itemName})", new Color(0.2f, 0.95f, 0.5f));
            UpdateGoldDisplay(wallet.CurrentGold);
            UpdateBuyButtonStates();
        }

        /// <summary>
        /// Executes an atomic sell transaction. Deducts item from player backpack, adds gold to wallet, and refreshes UI.
        /// </summary>
        private void TrySellItem(ItemData item, int count)
        {
            if (item == null || count <= 0) return;
            if (!item.canSell)
            {
                ShowFloatingNotify($"{item.itemName} cannot be sold!", new Color(1f, 0.45f, 0.3f));
                return;
            }

            IWalletService wallet = ResolveWalletService();
            if (wallet == null) return;

            playerInventory = GetPlayerInventory();
            SubscribeInventoryEvents(playerInventory);
            if (playerInventory == null) return;

            int owned = playerInventory.CountItem(item);
            int unitPrice = ResolveSellUnitPrice(item);
            SellValidationResult validation = MerchantCatalogPresenter.ValidateSell(item, count, owned, unitPrice);
            if (!validation.IsValid) return;

            if (playerInventory.RemoveItem(item, validation.ClampedQuantity))
            {
                wallet.AddGold(validation.TotalEarnedGold);
                DailyEconomyManager economy = ResolveDailyEconomy();
                if (economy != null)
                {
                    economy.RecordCropSold(item, validation.ClampedQuantity, validation.TotalEarnedGold);
                }

                ShowFloatingNotify(
                    $"+{validation.TotalEarnedGold:N0} G (Sold {validation.ClampedQuantity}x {item.itemName})",
                    new Color(1f, 0.85f, 0.2f),
                    isSell: true);
                UpdateGoldDisplay(wallet.CurrentGold);
                RefreshSellList();
            }
        }

        /// <summary>
        /// Reliably resolves the player's active InventoryComponent, preventing accidental association with chests or storage.
        /// </summary>
        public InventoryComponent GetPlayerInventory()
        {
            if (playerInventory != null && playerInventory.CompareTag("Player"))
                return playerInventory;

            GameObject player = GameObject.FindWithTag("Player");
            if (player != null && player.TryGetComponent<InventoryComponent>(out var inv))
            {
                playerInventory = inv;
                return playerInventory;
            }

            IPlayerLocomotionService locomotion = ResolveLocomotionService();
            if (locomotion != null && locomotion.Transform != null && locomotion.Transform.TryGetComponent<InventoryComponent>(out inv))
            {
                playerInventory = inv;
                return playerInventory;
            }

            InventoryComponent[] allInvs = FindObjectsByType<InventoryComponent>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < allInvs.Length; i++)
            {
                if (allInvs[i].CompareTag("Player"))
                {
                    playerInventory = allInvs[i];
                    return playerInventory;
                }
            }

            return null;
        }
    }
}
