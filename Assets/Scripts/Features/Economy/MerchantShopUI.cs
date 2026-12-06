using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using TMPro;
using FarmBeware.Core.Runtime;

namespace FeaturesEconomy
{
    /// <summary>
    /// Merchant Shop 2D Modal UI manager providing responsive Buy (Seeds) and Sell (Crops/Produce) interfaces.
    /// Perfectly anchored to the player's 2D Screen Space Overlay Canvas (UI_Canvas), centered with a dark backdrop,
    /// ensuring zero-lag in-place UI updates, atomic transactions, reliable close triggers, and crisp responsive button feedback.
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

        private bool isOpen = false;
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
        private PlayerWallet _subscribedWallet;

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

            PlayerWallet wallet = PlayerWallet.Instance;
            if (wallet != null)
            {
                wallet.OnGoldChanged -= UpdateGoldDisplay;
                wallet.OnGoldChanged += UpdateGoldDisplay;
                _subscribedWallet = wallet;
            }
        }

        private void OnDisable()
        {
            UnsubscribeInventoryEvents();
        }

        private void OnDestroy()
        {
            UnbindAllUIListeners();
            UnsubscribeInventoryEvents();

            PlayerWallet wallet = _subscribedWallet != null ? _subscribedWallet : PlayerWallet.Instance;
            if (wallet != null)
            {
                wallet.OnGoldChanged -= UpdateGoldDisplay;
            }
            _subscribedWallet = null;

            if (instance == this)
                instance = null;
        }

        private void HandleBuyTabClicked() => SwitchTab(ShopTab.Buy);
        private void HandleSellTabClicked() => SwitchTab(ShopTab.Sell);
        private void HandleFilterAllClicked() => SetCategoryFilter(ShopCategoryFilter.All);
        private void HandleFilterWeaponsAndArmorClicked() => SetCategoryFilter(ShopCategoryFilter.WeaponsAndArmor);
        private void HandleFilterSeedsClicked() => SetCategoryFilter(ShopCategoryFilter.Seeds);
        private void HandleFilterSuppliesClicked() => SetCategoryFilter(ShopCategoryFilter.Supplies);

        private UnityEngine.Events.UnityAction GetFilterClickHandler(ShopCategoryFilter filter) => filter switch
        {
            ShopCategoryFilter.All => HandleFilterAllClicked,
            ShopCategoryFilter.WeaponsAndArmor => HandleFilterWeaponsAndArmorClicked,
            ShopCategoryFilter.Seeds => HandleFilterSeedsClicked,
            ShopCategoryFilter.Supplies => HandleFilterSuppliesClicked,
            _ => HandleFilterAllClicked
        };

        private void HandlePurchaseLandDeedClicked()
        {
            var farmService = ServiceLocator.Resolve<IFarmingService>();
            PlayerWallet wallet = PlayerWallet.Instance;
            if (wallet == null) wallet = ServiceLocator.Resolve<IWalletService>() as PlayerWallet;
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

        private void Update()
        {
            if (!isOpen) return;

            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                CloseShop();
            }
        }

        private void LoadSeedCatalog()
        {
            if (itemsForSale == null) itemsForSale = new List<ItemData>();

            bool IsShopItem(ItemData item)
            {
                if (item == null || item.isDirty || (item.itemId != null && item.itemId.Contains("dirty"))) return false;
                if (item.buyPrice <= 0) return false;
                if (string.Equals(item.itemId, "dummysword", System.StringComparison.OrdinalIgnoreCase)) return false;
                if (item.category == ItemCategory.MonsterDrop) return false;
                // Finished dishes can only be obtained through cooking at the kitchen, NEVER sold by merchants
                if (item is FoodItemData food && food.foodCategory == ItemData.FoodCategory.Dish) return false;
                if (item.category == ItemCategory.Seed) return true;
                if (item.category == ItemCategory.Material) return true;
                if (item.itemId == "food_bottle_water") return true;
                if (item.category == ItemCategory.Weapon || item.category == ItemCategory.Tool) return true;
                if (item is EquipmentItemData) return true;
                if (item.category != ItemCategory.Crop) return true;
                return false;
            }

            // Load from ItemDatabase so new seeds, cooking ingredients, and swords automatically enter the merchant catalog
            var db = Resources.Load<ItemDatabase>("Database/ItemDatabase");
            if (db != null && db.GetAllItems() != null)
            {
                foreach (var item in db.GetAllItems())
                {
                    if (IsShopItem(item) && !itemsForSale.Contains(item))
                    {
                        itemsForSale.Add(item);
                    }
                }
            }

            var allItems = Resources.FindObjectsOfTypeAll<ItemData>();
            foreach (var item in allItems)
            {
                if (IsShopItem(item) && !itemsForSale.Contains(item))
                {
                    itemsForSale.Add(item);
                }
            }

#if UNITY_EDITOR
            string[] guids = UnityEditor.AssetDatabase.FindAssets("t:ItemData");
            foreach (string guid in guids)
            {
                string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
                var item = UnityEditor.AssetDatabase.LoadAssetAtPath<ItemData>(path);
                if (IsShopItem(item) && !itemsForSale.Contains(item))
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
                // Finished dishes can only be obtained through cooking, never sold by merchants
                itemsForSale = customStock.FindAll(item => !(item is FoodItemData food && food.foodCategory == ItemData.FoodCategory.Dish));
            }
            else if (itemsForSale == null || itemsForSale.Count == 0)
            {
                LoadSeedCatalog();
            }

            playerInventory = GetPlayerInventory();
            SubscribeInventoryEvents(playerInventory);
            var playerCtx = ServiceLocator.Resolve<IPlayerContext>();
            if (playerCtx != null)
                playerCtx.AddInputLock("MerchantShopUI");

            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;

            isOpen = true;
            if (ModalStackManager.Instance != null) ModalStackManager.Instance.Push(this);
            if (shopPanel != null)
                shopPanel.SetActive(true);

            NarrativeTelemetryHooks.ReportMerchantOpened();
            UpdateMerchantArcGreeting();

            int currentGold = PlayerWallet.Instance != null ? PlayerWallet.Instance.CurrentGold : 0;
            UpdateGoldDisplay(currentGold);
            SwitchTab(ShopTab.Buy);
            ResetScrollPosition();
        }

        private void UpdateMerchantArcGreeting()
        {
            if (subtitleText == null && shopPanel != null)
            {
                subtitleText = shopPanel.transform.Find("ShopCard/HeaderBar/SubtitleText")?.GetComponent<TextMeshProUGUI>();
            }
            if (subtitleText == null) return;

            if (!ServiceLocator.TryResolve<IMerchantDialogueProvider>(out var dialogueProvider) || dialogueProvider == null)
            {
                return;
            }

            int day = ServiceLocator.TryResolve<ITimeService>(out var timeSvc) && timeSvc != null ? timeSvc.CurrentDay : 1;
            int arc = day <= 0 ? 1 : Mathf.Clamp((day - 1) / 10 + 1, 1, 10);
            bool isPostEnding = day >= 101;
            if (ServiceLocator.TryResolve<IStorylineService>(out var storySvc) && storySvc != null)
            {
                arc = storySvc.CurrentChapter;
                isPostEnding = isPostEnding || storySvc.HasCompletedDay100Ending;
            }

            string greeting = dialogueProvider.GetMerchantGreeting(day, arc, IsCampaignBossDay(day), isPostEnding);
            if (!string.IsNullOrEmpty(greeting))
            {
                subtitleText.text = greeting;
            }
        }

        private static bool IsCampaignBossDay(int day)
        {
            switch (day)
            {
                case 40:
                case 45:
                case 50:
                case 55:
                case 60:
                case 70:
                case 75:
                case 78:
                case 80:
                case 82:
                case 85:
                case 86:
                case 90:
                case 92:
                case 95:
                case 96:
                case 100:
                    return true;
                default:
                    return false;
            }
        }

        private Coroutine scrollSnapCoroutine;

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

        private System.Collections.IEnumerator RoutineSnapScrollToTop()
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

        public void CloseShop()
        {
            if (scrollSnapCoroutine != null)
            {
                StopCoroutine(scrollSnapCoroutine);
                scrollSnapCoroutine = null;
            }

            isOpen = false;
            UnsubscribeInventoryEvents();
            if (ModalStackManager.HasInstance && ModalStackManager.Instance != null)
            {
                ModalStackManager.Instance.PopSpecific(this);
            }
            if (shopPanel != null)
                shopPanel.SetActive(false);

            var playerCtx = ServiceLocator.Resolve<IPlayerContext>();
            if (playerCtx != null)
                playerCtx.RemoveInputLock("MerchantShopUI");

            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;

            // Signal UIModalHelper that a UI panel just closed to avoid accidental pause menu trigger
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

        private void UpdateGoldDisplay(int gold)
        {
            if (goldBalanceText != null)
                goldBalanceText.text = $"Gold: <color=#FFD700>{gold:N0} G</color>";
        }

        /// <summary>
        /// Populates Buy items with category filtering support.
        /// </summary>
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

            int playerGold = PlayerWallet.Instance != null ? PlayerWallet.Instance.CurrentGold : 0;
            int matchedCount = 0;

            if (currentFilter == ShopCategoryFilter.All || currentFilter == ShopCategoryFilter.Supplies)
            {
                matchedCount++;
                BuildLandDeedRow(buyContentContainer, playerGold);
            }

            foreach (var item in itemsForSale)
            {
                if (!CanPurchaseItem(item)) continue;
                if (!IsMatchingFilter(item)) continue;

                matchedCount++;
                BuildBuyRow(buyContentContainer, item, playerGold);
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

        private void UpdateFilterButtonVisuals()
        {
            var activeCol = WoodenBoardStyle.TabActive;
            var inactiveCol = WoodenBoardStyle.TabInactive;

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

        private static int GetCurrentCampaignDay()
        {
            var timeSvc = ServiceLocator.Resolve<ITimeService>();
            if (timeSvc != null) return Mathf.Max(1, timeSvc.CurrentDay);
            return 1;
        }

        public static bool IsEquipmentUnlockedToday(EquipmentItemData eq)
        {
            if (eq == null) return false;
            return GetCurrentCampaignDay() >= Mathf.Max(1, eq.unlockDay);
        }

        /// <summary>
        /// Returns whether an item can currently be purchased from MerchantShopUI.
        /// Explicitly blocks buyPrice &lt;= 0 (e.g. Boss Cores with buyPrice == 0 cannot be bought for 0 G)
        /// and blocks locked Day 41+ Taro/Corn armor sets prior to their unlockDay.
        /// </summary>
        public static bool CanPurchaseItem(ItemData item)
        {
            if (item == null || item.buyPrice <= 0) return false;
            if (item is EquipmentItemData eq && !IsEquipmentUnlockedToday(eq)) return false;
            return true;
        }

        private bool IsMatchingFilter(ItemData item)
        {
            if (item == null) return false;
            switch (currentFilter)
            {
                case ShopCategoryFilter.WeaponsAndArmor:
                    return item is EquipmentItemData ||
                           item.category == ItemCategory.Weapon ||
                           item.itemId == "tool_weapon_root_cleaver" ||
                           item.itemId == "tool_weapon_corn_repeater";

                case ShopCategoryFilter.Seeds:
                    return item.category == ItemCategory.Seed;

                case ShopCategoryFilter.Supplies:
                    bool isWepOrArmor = item is EquipmentItemData ||
                                        item.category == ItemCategory.Weapon ||
                                        item.itemId == "tool_weapon_root_cleaver" ||
                                        item.itemId == "tool_weapon_corn_repeater";
                    return !isWepOrArmor && item.category != ItemCategory.Seed;

                case ShopCategoryFilter.All:
                default:
                    return true;
            }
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

        private static int GetOwnedCountInBag(InventoryComponent inv, ItemData item)
        {
            if (inv == null || inv.slots == null || item == null) return 0;
            int count = 0;
            for (int i = 0; i < inv.slots.Count; i++)
            {
                var slot = inv.slots[i];
                if (slot != null && !slot.IsEmpty && slot.item == item)
                {
                    count += slot.quantity;
                }
            }
            return count;
        }

        private static string BuildBuyRowInfoText(ItemData item, int ownedCount, bool isEquipped)
        {
            string equippedBadge = isEquipped ? " <color=#38C773>[EQUIPPED]</color>" : "";
            string inBagColor = ownedCount > 0 ? "#00E5FF" : "#8B949E";
            string inBagBadge = $"  <color={inBagColor}>(x{ownedCount} in bag)</color>";

            if (item is EquipmentItemData eqItem)
            {
                string stats = "";
                if (eqItem.bonusHealth > 0) stats += $"HP +{eqItem.bonusHealth} ";
                if (eqItem.bonusDefense > 0) stats += $"DEF +{eqItem.bonusDefense} ";
                if (eqItem.bonusMoveSpeed > 0f) stats += $"SPD +{(eqItem.bonusMoveSpeed * 100f):F0}% ";
                if (eqItem.bonusAttackSpeed > 0f) stats += $"ATK SPD +{(eqItem.bonusAttackSpeed * 100f):F0}% ";
                if (eqItem.bonusCriticalChance > 0f) stats += $"CRIT +{(eqItem.bonusCriticalChance * 100f):F0}% ";

                return $"<b>{item.itemName}</b> <color=#F5AE2E>[{eqItem.slotType.ToString().ToUpper()}]</color>{equippedBadge}{inBagBadge}\n<color=#FFD700>{item.buyPrice:N0} G</color>  <size=11><color=#A0AAB8>{stats.Trim()}</color></size>";
            }
            if (item.itemId == "tool_weapon_root_cleaver")
            {
                return $"<b>{item.itemName}</b> <color=#4FC3F7>[MELEE WEAPON]</color>{equippedBadge}{inBagBadge}\n<color=#FFD700>{item.buyPrice:N0} G</color>  <size=11><color=#A0AAB8>25 Base Dmg | 3-Hit Combo | Night Auto-Wield</color></size>";
            }
            if (item.itemId == "tool_weapon_corn_repeater")
            {
                return $"<b>{item.itemName}</b> <color=#FFD54F>[RANGED WEAPON]</color>{equippedBadge}{inBagBadge}\n<color=#FFD700>{item.buyPrice:N0} G</color>  <size=11><color=#A0AAB8>22 Base Dmg | Cursor-Aimed 3D Slingshot</color></size>";
            }
            return $"<b>{item.itemName}</b>{equippedBadge}{inBagBadge}\n<color=#FFD700>{item.buyPrice:N0} G</color>  <size=12><color=#8B949E>{item.description}</color></size>";
        }

        /// <summary>
        /// Updates button interactability, owned counts, and text colors in-place without rebuilding UI hierarchy.
        /// </summary>
        private void UpdateBuyButtonStates()
        {
            int playerGold = PlayerWallet.Instance != null ? PlayerWallet.Instance.CurrentGold : 0;
            playerInventory = GetPlayerInventory();

            foreach (var row in cachedBuyRows)
            {
                if (row == null || row.item == null) continue;

                if (row.txtInfo != null)
                {
                    int ownedCount = GetOwnedCountInBag(playerInventory, row.item);
                    row.txtInfo.text = BuildBuyRowInfoText(row.item, ownedCount, row.isEquipped);
                }

                // Buy 1
                bool canAfford1 = (playerGold >= row.item.buyPrice);
                if (row.btnBuy1 != null)
                {
                    row.btnBuy1.interactable = canAfford1;
                }
                if (row.txtBuy1 != null)
                {
                    row.txtBuy1.text = canAfford1 ? "Buy 1" : "No Gold";
                    row.txtBuy1.color = canAfford1 ? Color.white : new Color(0.7f, 0.7f, 0.7f, 0.6f);
                }
                if (row.imgBuy1 != null)
                {
                    row.imgBuy1.color = canAfford1 ? new Color(0.14f, 0.58f, 0.32f, 1f) : new Color(0.24f, 0.26f, 0.3f, 0.5f);
                }

                // Buy 5
                int cost5 = row.item.buyPrice * 5;
                bool canAfford5 = (playerGold >= cost5);
                if (row.btnBuy5 != null)
                {
                    row.btnBuy5.interactable = canAfford5;
                }
                if (row.txtBuy5 != null)
                {
                    row.txtBuy5.text = canAfford5 ? "Buy 5" : $"Buy 5 ({cost5}G)";
                    row.txtBuy5.color = canAfford5 ? Color.white : new Color(0.7f, 0.7f, 0.7f, 0.6f);
                }
                if (row.imgBuy5 != null)
                {
                    row.imgBuy5.color = canAfford5 ? new Color(0.12f, 0.48f, 0.28f, 1f) : new Color(0.24f, 0.26f, 0.3f, 0.5f);
                }
            }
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

            // 1. Icon
            CreateItemIcon(rowGO.transform, item.itemIcon);

            // 2. Info Text (Name, Description, Price, and Weapon/Armor Slot stats)
            GameObject infoGO = new GameObject("Info", typeof(RectTransform), typeof(TextMeshProUGUI));
            infoGO.transform.SetParent(rowGO.transform, false);
            var infoTmp = infoGO.GetComponent<TextMeshProUGUI>();

            // Check ownership status (in inventory or equipped)
            int ownedCount = GetOwnedCountInBag(playerInventory, item);
            bool isEquipped = false;
            var playerCtx = ServiceLocator.Resolve<IPlayerContext>();
            FeaturesWorkbench.PlayerArmorUpgradeState armorState = null;
            if (playerCtx != null && playerCtx.Transform != null)
            {
                armorState = playerCtx.Transform.GetComponent<FeaturesWorkbench.PlayerArmorUpgradeState>();
            }
            if (armorState == null)
            {
                armorState = FindFirstObjectByType<FeaturesWorkbench.PlayerArmorUpgradeState>(FindObjectsInactive.Include);
            }
            if (armorState != null)
            {
                if (item is EquipmentItemData eqCheck)
                {
                    var eq = armorState.GetEquippedItem(eqCheck.slotType);
                    if (eq != null && string.Equals(eq.itemId, item.itemId, System.StringComparison.OrdinalIgnoreCase))
                    {
                        isEquipped = true;
                    }
                }
                else if (item.category == ItemCategory.Weapon || item.itemId == "tool_weapon_root_cleaver" || item.itemId == "tool_weapon_corn_repeater")
                {
                    var eq = armorState.GetEquippedItem(EquipmentSlotType.MainWeapon);
                    if (eq != null && string.Equals(eq.itemId, item.itemId, System.StringComparison.OrdinalIgnoreCase))
                    {
                        isEquipped = true;
                    }
                }
            }

            infoTmp.text = BuildBuyRowInfoText(item, ownedCount, isEquipped);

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

            // 3. Buy 1 Button
            bool canAfford1 = (playerGold >= item.buyPrice);
            UnityEngine.Events.UnityAction buy1Action = () => TryBuyItem(item, 1);
            var b1 = CreateResponsiveButton(rowGO.transform, canAfford1 ? "Buy 1" : "No Gold", 82,
                canAfford1 ? new Color(0.14f, 0.58f, 0.32f, 1f) : new Color(0.24f, 0.26f, 0.3f, 0.5f),
                canAfford1,
                buy1Action,
                _buyDynamicButtonBindings);

            // 4. Buy 5 Button (only for stackable items)
            ButtonResult b5 = default;
            if (item.maxStack > 1)
            {
                int cost5 = item.buyPrice * 5;
                bool canAfford5 = (playerGold >= cost5);
                UnityEngine.Events.UnityAction buy5Action = () => TryBuyItem(item, 5);
                b5 = CreateResponsiveButton(rowGO.transform, canAfford5 ? "Buy 5" : $"Buy 5 ({cost5}G)", 108,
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
            var farming = ServiceLocator.Resolve<IFarmingService>();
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

            // Icon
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

            // Info text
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
                : $"<color=#FFD54F>[+2 FARMLAND PLOTS]</color>";
            infoTmp.text = $"<b>Land Expansion Deed</b> {statusBadge}\n" +
                           $"<color=#FFD700>{cost:N0} G</color>  <size=11><color=#A0AAB8>Unlocks 2 arable soil plots ({curPlots}/{maxPlots} Plots Active)</color></size>";

            // CTA Button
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
            btnTmp.text = isMax ? "MAX PLOTS" : (canAfford ? $"Purchase Deed" : $"Need {cost:N0}G");

            btn.onClick.RemoveListener(HandlePurchaseLandDeedClicked);
            btn.onClick.AddListener(HandlePurchaseLandDeedClicked);
            _buyDynamicButtonBindings.Add(new ButtonListenerBinding(btn, HandlePurchaseLandDeedClicked));
        }

        public static bool IsUnsellableKeyItem(ItemData item)
        {
            if (item == null || !item.canSell || item.sellPrice <= 0) return true;
            if (item is ToolItemData) return true;
            if (item.category == ItemCategory.Tool || item.category == ItemCategory.Weapon || item.category == ItemCategory.Trophy) return true;
            if (item.type == ItemData.ItemType.Tool || item.type == ItemData.ItemType.Trophy) return true;

            string id = item.itemId != null ? item.itemId.ToLowerInvariant() : "";
            return id == "tool_hoe" ||
                   id == "tool_plant_waterer" ||
                   id == "tool_weapon_root_cleaver" ||
                   id == "tool_weapon_corn_repeater" ||
                   id == "food_bottle_water" ||
                   id == "dummysword";
        }

        /// <summary>
        /// Refreshes the Sell tab listing sellable crops and produce from the player's backpack.
        /// </summary>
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

            // Group sellable items from backpack (any non-key item with sellPrice > 0)
            Dictionary<ItemData, int> sellableItems = new Dictionary<ItemData, int>();
            foreach (var slot in playerInventory.slots)
            {
                if (slot != null && !slot.IsEmpty && slot.item != null && slot.item.sellPrice > 0 && !IsUnsellableKeyItem(slot.item))
                {
                    if (sellableItems.ContainsKey(slot.item))
                        sellableItems[slot.item] += slot.quantity;
                    else
                        sellableItems[slot.item] = slot.quantity;
                }
            }

            if (sellableItems.Count == 0)
            {
                ShowEmptyState(sellContentContainer, "No harvest or produce in backpack to sell.\nGrow seeds on the farm and harvest them first!");
                return;
            }

            foreach (var kvp in sellableItems)
            {
                CreateSellRow(sellContentContainer, kvp.Key, kvp.Value);
            }
        }

        private void ClearContainer(Transform container)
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

        private void ShowEmptyState(Transform parent, string message)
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

            // 1. Icon
            CreateItemIcon(rowGO.transform, item.itemIcon);

            // 2. Info Text (Name, Owned Count, Unit Price)
            int unitPrice = DailyEconomyManager.Instance != null ? DailyEconomyManager.Instance.GetCropSellPrice(item) : (item.sellPrice > 0 ? item.sellPrice : 50);
            GameObject infoGO = new GameObject("Info", typeof(RectTransform), typeof(TextMeshProUGUI));
            infoGO.transform.SetParent(rowGO.transform, false);
            var infoTmp = infoGO.GetComponent<TextMeshProUGUI>();
            infoTmp.text = $"<b>{item.itemName}</b>  <color=#00E5FF>(x{ownedCount} in bag)</color>\n<color=#98FB98>+{unitPrice:N0} G (Market Rate)</color>";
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

            // 3. Sell 1 Button
            UnityEngine.Events.UnityAction sell1Action = () => TrySellItem(item, 1);
            CreateResponsiveButton(rowGO.transform, "Sell 1", 80, new Color(0.75f, 0.45f, 0.15f, 1f), true, sell1Action, _sellDynamicButtonBindings);

            // 4. Sell All Button
            int totalGain = unitPrice * ownedCount;
            UnityEngine.Events.UnityAction sellAllAction = () => TrySellItem(item, ownedCount);
            CreateResponsiveButton(rowGO.transform, $"Sell All (+{totalGain:N0}G)", 138, new Color(0.85f, 0.38f, 0.15f, 1f), true, sellAllAction, _sellDynamicButtonBindings);
        }

        private void CreateItemIcon(Transform parent, Sprite icon)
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

        private ButtonResult CreateResponsiveButton(Transform parent, string label, float width, Color bgColor, bool interactable, UnityEngine.Events.UnityAction onClick, List<ButtonListenerBinding> bindingTracker = null)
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

            // Rich button feedback colors
            ColorBlock colors = btn.colors;
            colors.normalColor = bgColor;
            colors.highlightedColor = Color.Lerp(bgColor, Color.white, 0.25f);
            colors.pressedColor = Color.Lerp(bgColor, Color.black, 0.25f);
            colors.selectedColor = bgColor;
            colors.disabledColor = new Color(0.24f, 0.26f, 0.3f, 0.5f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.08f; // Snappy transition
            btn.colors = colors;

            if (onClick != null)
            {
                btn.onClick.RemoveListener(onClick);
                btn.onClick.AddListener(onClick);
                bindingTracker?.Add(new ButtonListenerBinding(btn, onClick));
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

        /// <summary>
        /// Executes an atomic, strictly verified buy transaction.
        /// Currency is deducted FIRST, with automatic refund if inventory is full.
        /// </summary>
        private void TryBuyItem(ItemData item, int count)
        {
            if (item == null || count <= 0 || item.buyPrice <= 0) return;
            if (!CanPurchaseItem(item))
            {
                if (item is EquipmentItemData eqItem && !IsEquipmentUnlockedToday(eqItem))
                {
                    ShowFloatingNotify($"Unlocks on Day {eqItem.unlockDay}!", new Color(1f, 0.6f, 0.2f));
                }
                return;
            }
            if (PlayerWallet.Instance == null) return;

            playerInventory = GetPlayerInventory();
            SubscribeInventoryEvents(playerInventory);
            if (playerInventory == null) return;

            int totalCost = item.buyPrice * count;

            // 1. Strict affordability check
            if (!PlayerWallet.Instance.CanAfford(totalCost))
            {
                ShowFloatingNotify("Not enough Gold!", new Color(1f, 0.3f, 0.3f));
                UpdateBuyButtonStates();
                return;
            }

            // 2. Pre-flight inventory capacity check (blocks partial overflow item duplication exploit)
            if (!playerInventory.CanAddItemFully(item, count))
            {
                ShowFloatingNotify("Backpack is full!", new Color(1f, 0.6f, 0.2f));
                UpdateBuyButtonStates();
                return;
            }

            // 3. Spend currency FIRST
            bool spent = PlayerWallet.Instance.SpendGold(totalCost);
            if (!spent)
            {
                ShowFloatingNotify("Transaction failed! Insufficient funds.", new Color(1f, 0.3f, 0.3f));
                UpdateBuyButtonStates();
                return;
            }

            // 4. Add to inventory with atomic rollback defense-in-depth
            int remainder = playerInventory.AddItemReturningRemainder(item, count);
            if (remainder > 0)
            {
                int addedAmount = count - remainder;
                bool rolledBack = addedAmount == 0 || playerInventory.RemoveItem(item, addedAmount);
                int refundUnits = rolledBack ? count : remainder;
                int refundGold = item.buyPrice * refundUnits;
                PlayerWallet.Instance.AddGold(refundGold, countTowardEarnedAchievements: false);
                ShowFloatingNotify("Backpack is full! Gold refunded.", new Color(1f, 0.6f, 0.2f));
                UpdateBuyButtonStates();
                return;
            }

            ShowFloatingNotify($"-{totalCost:N0} G (Bought {count}x {item.itemName})", new Color(0.2f, 0.95f, 0.5f));
            UpdateGoldDisplay(PlayerWallet.Instance.CurrentGold);
            UpdateBuyButtonStates();
        }

        /// <summary>
        /// Executes an atomic sell transaction. Deducts item from player backpack, adds gold to wallet, and refreshes UI.
        /// </summary>
        private void TrySellItem(ItemData item, int count)
        {
            if (item == null || count <= 0 || !item.canSell || item.sellPrice <= 0 || IsUnsellableKeyItem(item))
            {
                if (item != null && !item.canSell)
                {
                    ShowFloatingNotify($"{item.itemName} cannot be sold!", new Color(1f, 0.45f, 0.3f));
                }
                return;
            }
            if (PlayerWallet.Instance == null) return;

            playerInventory = GetPlayerInventory();
            SubscribeInventoryEvents(playerInventory);
            if (playerInventory == null) return;

            int owned = playerInventory.CountItem(item);
            int sellCount = Mathf.Min(count, owned);
            if (sellCount <= 0) return;

            int unitPrice = DailyEconomyManager.Instance != null ? DailyEconomyManager.Instance.GetCropSellPrice(item) : (item.sellPrice > 0 ? item.sellPrice : 50);
            int earnedGold = unitPrice * sellCount;
            bool removed = playerInventory.RemoveItem(item, sellCount);
            if (removed)
            {
                PlayerWallet.Instance.AddGold(earnedGold);
                if (DailyEconomyManager.Instance != null)
                {
                    DailyEconomyManager.Instance.RecordCropSold(item, sellCount, earnedGold);
                }
                ShowFloatingNotify($"+{earnedGold:N0} G (Sold {sellCount}x {item.itemName})", new Color(1f, 0.85f, 0.2f), isSell: true);
                UpdateGoldDisplay(PlayerWallet.Instance.CurrentGold);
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

            var player = GameObject.FindWithTag("Player");
            if (player != null && player.TryGetComponent<InventoryComponent>(out var inv))
            {
                playerInventory = inv;
                return playerInventory;
            }

            var playerCtx = ServiceLocator.Resolve<IPlayerContext>();
            if (playerCtx != null && playerCtx.Transform.TryGetComponent<InventoryComponent>(out inv))
            {
                playerInventory = inv;
                return playerInventory;
            }

            var allInvs = FindObjectsByType<InventoryComponent>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var candidate in allInvs)
            {
                if (candidate.CompareTag("Player"))
                {
                    playerInventory = candidate;
                    return playerInventory;
                }
            }

            return null;
        }

        private TextMeshProUGUI toastBannerText;
        private Coroutine toastRoutine;
        private AudioSource audioSource;
        private static AudioClip cachedCoinBuyClip;
        private static AudioClip cachedCoinSellClip;

        private void EnsureAudioSource()
        {
            if (audioSource == null)
            {
                audioSource = GetComponent<AudioSource>();
                if (audioSource == null)
                {
                    audioSource = gameObject.AddComponent<AudioSource>();
                }
                audioSource.playOnAwake = false;
                audioSource.spatialBlend = 0f;
            }
        }

        /// <summary>
        /// Returns the shared procedural sell coin chime AudioClip for reuse across economy UIs.
        /// </summary>
        public static AudioClip GetSellCoinClip()
        {
            if (cachedCoinSellClip == null)
            {
                cachedCoinSellClip = CreateProceduralCoinClip(1200f, 1600f);
            }
            return cachedCoinSellClip;
        }

        private void PlayCoinSfx(bool isSell = false)
        {
            EnsureAudioSource();
            if (audioSource == null) return;

            if (isSell)
            {
                audioSource.pitch = UnityEngine.Random.Range(0.97f, 1.03f);
                audioSource.PlayOneShot(GetSellCoinClip(), 0.75f);
            }
            else
            {
                if (cachedCoinBuyClip == null) cachedCoinBuyClip = CreateProceduralCoinClip(988f, 1318f);
                audioSource.pitch = UnityEngine.Random.Range(0.97f, 1.03f);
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

            var clip = AudioClip.Create("SFX_CoinPurchaseChime", samples, 1, sampleRate, false);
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
                if (toastBannerText != null)
                {
                    toastBannerText.color = new Color(initial.r, initial.g, initial.b, a);
                }
                yield return null;
            }

            if (toastBannerText != null)
            {
                toastBannerText.text = "";
            }
            toastRoutine = null;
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

            var fct = ServiceLocator.Resolve<IFloatingTextService>();
            var playerCtx = ServiceLocator.Resolve<IPlayerContext>();
            if (fct != null && playerCtx != null)
            {
                fct.SpawnText(
                    playerCtx.Transform.position + Vector3.up * 1.5f,
                    msg,
                    col);
            }
        }

        /// <summary>
        /// Resolves all internal UI components and binds runtime onClick listeners.
        /// Guaranteed to execute whether the UI was generated in code or loaded from a saved scene.
        /// </summary>
    }
}
