using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using TMPro;
using FarmBeware.Core.Runtime;
using FeaturesWorkbench.Core;
using FeaturesFarming;

namespace FeaturesWorkbench.UI
{
    /// <summary>
    /// Thin uGUI adapter for the Homestead Forge &amp; Workbench modal.
    /// Delegates upgrade validation, stat delta calculation, and rich-text formatting to FeaturesWorkbench.Core.
    /// </summary>
    public partial class WorkbenchUI : MonoBehaviour, IModalWindow
    {
        public static WorkbenchUI Instance { get; private set; }

        public enum WorkbenchTab
        {
            Weapon = 0,
            Armor = 1,
            Farmland = 2,
            Overdrive = 3
        }

        private static readonly Color ColBackdrop = WoodenBoardStyle.DimBackdrop;
        private static readonly Color ColWindowBg = new Color(0.28f, 0.18f, 0.09f, 0.98f);
        private static readonly Color ColWindowBorder = new Color(0f, 0f, 0f, 0f);
        private static readonly Color ColHeaderBg = WoodenBoardStyle.DarkOakHeader;
        private static readonly Color ColCardBg = WoodenBoardStyle.DarkOakOverlay;
        private static readonly Color ColCardSubtle = WoodenBoardStyle.DarkOakSubtle;
        private static readonly Color ColCardBorder = WoodenBoardStyle.GoldTrim;
        private static readonly Color ColTabInactive = WoodenBoardStyle.TabInactive;
        private static readonly Color ColTabActive = WoodenBoardStyle.TabActive;
        private static readonly Color ColAccentAmber = new Color(0.96f, 0.68f, 0.18f, 1.00f);
        private static readonly Color ColAccentCyan = new Color(0.24f, 0.76f, 0.92f, 1.00f);
        private static readonly Color ColAccentEmerald = new Color(0.22f, 0.78f, 0.45f, 1.00f);
        private static readonly Color ColAccentCrimson = WoodenBoardStyle.BtnDanger;
        private static readonly Color ColAccentViolet = new Color(0.68f, 0.48f, 0.96f, 1.00f);
        private static readonly Color ColBtnPrimary = WoodenBoardStyle.BtnPrimary;
        private static readonly Color ColBtnSecondary = WoodenBoardStyle.BtnSecondary;
        private static readonly Color ColBtnDisabled = WoodenBoardStyle.BtnDisabled;
        private static readonly Color ColTextPrimary = WoodenBoardStyle.TextCream;
        private static readonly Color ColTextMuted = WoodenBoardStyle.TextMutedWarm;

        [Header("State")]
        private bool isOpen;
        public bool IsOpen => isOpen;
        private WorkbenchTab currentTab = WorkbenchTab.Weapon;
        private SpecializationPath inspectedPath = SpecializationPath.SweetPotato;

        [Header("UI Elements (Backwards-Compatible Contracts)")]
        private GameObject panelRoot;
        private TextMeshProUGUI goldText;
        private TextMeshProUGUI materialLedgerText;

        private Button tabWeaponButton;
        private TextMeshProUGUI tabWeaponButtonText;
        private Image tabWeaponIndicator;

        private Button tabArmorButton;
        private TextMeshProUGUI tabArmorButtonText;
        private Image tabArmorIndicator;

        private Button tabFarmlandButton;
        private TextMeshProUGUI tabFarmlandButtonText;
        private Image tabFarmlandIndicator;

        private Button tabOverdriveButton;
        private TextMeshProUGUI tabOverdriveButtonText;
        private Image tabOverdriveIndicator;

        private GameObject weaponTabContent;
        private GameObject armorTabContent;
        private GameObject farmlandTabContent;
        private GameObject overdriveTabContent;

        private TextMeshProUGUI farmlandStatusBannerText;
        private TextMeshProUGUI farmlandTelemetryText;
        private Button expandFarmlandButton;
        private TextMeshProUGUI expandFarmlandButtonText;

        private readonly TextMeshProUGUI[] logisticsCardTexts = new TextMeshProUGUI[5];
        private readonly Button[] logisticsUpgradeButtons = new Button[5];
        private readonly TextMeshProUGUI[] logisticsUpgradeButtonTexts = new TextMeshProUGUI[5];

        private Image weaponIconImage;
        private TextMeshProUGUI weaponStatsText;
        private TextMeshProUGUI weaponPipBarText;
        private Button upgradeBaseButton;
        private TextMeshProUGUI upgradeBaseButtonText;

        private TextMeshProUGUI arsenalStatusText;
        private Button equipCleaverButton;
        private TextMeshProUGUI equipCleaverButtonText;
        private Button craftOrEquipRepeaterButton;
        private TextMeshProUGUI craftOrEquipRepeaterButtonText;

        private TextMeshProUGUI specializationHeader;
        private TextMeshProUGUI specializationSubHeader;
        private Button sweetPotatoButton;
        private TextMeshProUGUI sweetPotatoButtonText;
        private Button taroButton;
        private TextMeshProUGUI taroButtonText;
        private Button cornButton;
        private TextMeshProUGUI cornButtonText;

        private readonly Image[] nodeCardBackgrounds = new Image[6];
        private readonly Image[] nodeAccentBars = new Image[6];
        private readonly TextMeshProUGUI[] nodeCardTexts = new TextMeshProUGUI[6];

        private Button commitPathButton;
        private TextMeshProUGUI commitPathButtonText;
        private Button advanceSpecButton;
        private TextMeshProUGUI advanceSpecButtonText;
        private Button switchSpecButton;
        private TextMeshProUGUI switchSpecButtonText;
        private Button resetSpecButton;
        private TextMeshProUGUI resetSpecButtonText;

        private enum PendingSpecConfirmAction : byte
        {
            None = 0,
            Switch = 1,
            Reset = 2
        }

        private GameObject specConfirmOverlay;
        private TextMeshProUGUI specConfirmTitleText;
        private TextMeshProUGUI specConfirmBodyText;
        private Button specConfirmAcceptButton;
        private TextMeshProUGUI specConfirmAcceptText;
        private Button specConfirmCancelButton;
        private PendingSpecConfirmAction pendingSpecConfirmAction = PendingSpecConfirmAction.None;
        private SpecializationPath pendingSwitchTargetPath = SpecializationPath.None;

        public bool IsSpecConfirmOpen => specConfirmOverlay != null && specConfirmOverlay.activeSelf;

        private TextMeshProUGUI armorStatsText;
        private TextMeshProUGUI armorPipBarText;
        private Button upgradeArmorButton;
        private TextMeshProUGUI upgradeArmorButtonText;
        private TextMeshProUGUI setSynergyMatrixText;
        private Transform setCraftingContainer;

        private struct SetBlueprintBinding
        {
            public string ItemId;
            public string SlotLabel;
            public string DisplayName;
            public string StatDesc;
            public int GoldCost;
            public string MatId;
            public int MatCount;
            public EquipmentSlotType SlotType;
            public TextMeshProUGUI CardText;
            public Button ActionButton;
            public TextMeshProUGUI ActionButtonText;
            public Image StatusBadgeBg;
            public TextMeshProUGUI StatusBadgeText;
        }

        private readonly SetBlueprintBinding[] setBlueprints = new SetBlueprintBinding[5];

        private TextMeshProUGUI overdriveStatusBannerText;
        private Image overdriveStatusBannerBg;
        private TextMeshProUGUI overdriveTelemetryText;
        private Button armOverdriveButton;
        private TextMeshProUGUI armOverdriveButtonText;

        private InventoryComponent playerInventory;
        private PlayerWeaponUpgradeState weaponState;
        private PlayerArmorUpgradeState armorState;
        private IWalletService _subscribedWallet;

        // Cached lazy DIP services (cleared in OnDisable/OnDestroy)
        private IWalletService _cachedWallet;
        private IModalStackService _cachedModalStack;
        private IPlayerInputLockService _cachedInputLock;
        private IPlayerLocomotionService _cachedLocomotion;
        private IFloatingTextService _cachedFloatingText;
        private ItemDatabase _cachedItemDatabase;
        private KitchenSinkInteractable _cachedSink;
        private KitchenStove _cachedStove;
        private FeaturesKitchen.PlayerWaterBottle _cachedBottle;
        private PlantWaterer _cachedWaterer;
        private FarmlandExpansionManager _cachedFarmlandExpansion;
        private FeaturesCombat.NightBrawlManager _cachedNightBrawl;
        private Func<bool>[] _logisticsUpgradeHandlers;
        private readonly int[] _logisticsLevelsBuffer = new int[5];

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

        private readonly List<ButtonListenerBinding> _boundButtonListeners = new List<ButtonListenerBinding>(32);

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            BuildUIHierarchyIfNeeded();
            if (panelRoot != null) panelRoot.SetActive(false);
        }

        private void Start() => FindPlayerReferences();

        private void FindPlayerReferences()
        {
            GameObject p = GameObject.FindWithTag("Player");
            if (p == null) p = GameObject.Find("Player");
            if (p == null) return;

            playerInventory = p.GetComponent<InventoryComponent>();
            weaponState = p.GetComponent<PlayerWeaponUpgradeState>();
            if (weaponState == null) weaponState = p.AddComponent<PlayerWeaponUpgradeState>();
            armorState = p.GetComponent<PlayerArmorUpgradeState>();
            if (armorState == null) armorState = p.AddComponent<PlayerArmorUpgradeState>();
        }

        private void OnEnable()
        {
            IWalletService wallet = ResolveWalletService();
            if (_subscribedWallet != null && !ReferenceEquals(_subscribedWallet, wallet))
            {
                _subscribedWallet.OnGoldChanged -= HandleGoldChanged;
                _subscribedWallet = null;
            }
            if (wallet != null)
            {
                wallet.OnGoldChanged -= HandleGoldChanged;
                wallet.OnGoldChanged += HandleGoldChanged;
                _subscribedWallet = wallet;
            }
        }

        private void OnDisable()
        {
            HideSpecConfirmOverlay();
            UnsubscribeWalletEvents();
            ClearCachedServices();
        }

        private void OnDestroy()
        {
            UnbindAllUIListeners();
            HideSpecConfirmOverlay();
            UnsubscribeWalletEvents();

            if (isOpen)
            {
                isOpen = false;
                IModalStackService modalStack = ResolveModalStackService();
                if (modalStack != null) modalStack.PopSpecific(this);

                IPlayerInputLockService inputLock = ResolveInputLockService();
                if (inputLock != null) inputLock.RemoveInputLock("WorkbenchUI");
            }

            ClearCachedServices();
            if (Instance == this) Instance = null;
        }

        private static T ResolveCachedService<T>(ref T cache) where T : class
        {
            if (cache is UnityEngine.Object unityObj && unityObj == null) cache = null;
            if (cache == null) ServiceLocator.TryGet(out cache);
            return cache;
        }

        private void ClearCachedServices()
        {
            _cachedWallet = null;
            _cachedModalStack = null;
            _cachedInputLock = null;
            _cachedLocomotion = null;
            _cachedFloatingText = null;
            _cachedItemDatabase = null;
            _cachedSink = null;
            _cachedStove = null;
            _cachedBottle = null;
            _cachedWaterer = null;
            _cachedFarmlandExpansion = null;
            _cachedNightBrawl = null;
        }

        private IWalletService ResolveWalletService() => ResolveCachedService(ref _cachedWallet);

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
        private IFloatingTextService ResolveFloatingTextService() => ResolveCachedService(ref _cachedFloatingText);

        private ItemDatabase ResolveItemDatabase()
        {
            if (_cachedItemDatabase == null)
            {
                _cachedItemDatabase = ItemDatabase.Instance;
                if (_cachedItemDatabase == null) _cachedItemDatabase = Resources.Load<ItemDatabase>("Database/ItemDatabase");
            }
            return _cachedItemDatabase;
        }

        private ItemData LookupItem(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return null;
            ItemDatabase db = ResolveItemDatabase();
            return db != null ? db.GetItem(itemId) : null;
        }

        private KitchenSinkInteractable ResolveKitchenSink()
        {
            if (_cachedSink == null)
            {
                _cachedSink = KitchenSinkInteractable.Instance;
                if (_cachedSink == null) _cachedSink = FindFirstObjectByType<KitchenSinkInteractable>(FindObjectsInactive.Include);
            }
            return _cachedSink;
        }

        private KitchenStove ResolveKitchenStove()
        {
            if (_cachedStove == null)
            {
                _cachedStove = KitchenStove.Instance;
                if (_cachedStove == null) _cachedStove = FindFirstObjectByType<KitchenStove>(FindObjectsInactive.Include);
            }
            return _cachedStove;
        }

        private FeaturesKitchen.PlayerWaterBottle ResolveWaterBottle()
        {
            if (_cachedBottle == null) _cachedBottle = FeaturesKitchen.PlayerWaterBottle.Instance;
            return _cachedBottle;
        }

        private PlantWaterer ResolvePlantWaterer()
        {
            if (_cachedWaterer == null) _cachedWaterer = PlantWaterer.Instance;
            return _cachedWaterer;
        }

        private FarmlandExpansionManager ResolveFarmlandExpansion()
        {
            if (_cachedFarmlandExpansion == null) _cachedFarmlandExpansion = FarmlandExpansionManager.Instance;
            return _cachedFarmlandExpansion;
        }

        private FeaturesCombat.NightBrawlManager ResolveNightBrawl()
        {
            if (_cachedNightBrawl == null) _cachedNightBrawl = FeaturesCombat.NightBrawlManager.Instance;
            return _cachedNightBrawl;
        }

        private void UnsubscribeWalletEvents()
        {
            IWalletService wallet = _subscribedWallet;
            if (wallet == null) wallet = ResolveWalletService();
            if (wallet != null) wallet.OnGoldChanged -= HandleGoldChanged;
            _subscribedWallet = null;
        }

        private void BindButtonListener(Button btn, UnityEngine.Events.UnityAction action)
        {
            if (btn == null || action == null) return;
            btn.onClick.RemoveListener(action);
            btn.onClick.AddListener(action);
            _boundButtonListeners.Add(new ButtonListenerBinding(btn, action));
        }

        private void UnbindAllUIListeners()
        {
            for (int i = _boundButtonListeners.Count - 1; i >= 0; i--)
            {
                ButtonListenerBinding binding = _boundButtonListeners[i];
                if (binding.Button != null && binding.Action != null)
                {
                    binding.Button.onClick.RemoveListener(binding.Action);
                }
            }
            _boundButtonListeners.Clear();
        }

        private void OnClickWeaponTab() => SetTab(WorkbenchTab.Weapon);
        private void OnClickArmorTab() => SetTab(WorkbenchTab.Armor);
        private void OnClickFarmlandTab() => SetTab(WorkbenchTab.Farmland);
        private void OnClickOverdriveTab() => SetTab(WorkbenchTab.Overdrive);
        private void OnClickInspectSweetPotato() => OnClickInspectPath(SpecializationPath.SweetPotato);
        private void OnClickInspectTaro() => OnClickInspectPath(SpecializationPath.Taro);
        private void OnClickInspectCorn() => OnClickInspectPath(SpecializationPath.Corn);

        private void HandleGoldChanged(int newGold)
        {
            if (isOpen) RefreshView();
        }

        private void Update()
        {
            if (isOpen && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                Close();
            }
        }

        public void Open()
        {
            FindPlayerReferences();
            isOpen = true;
            IModalStackService modalStack = ResolveModalStackService();
            if (modalStack != null) modalStack.Push(this);

            BuildUIHierarchyIfNeeded();
            if (panelRoot != null) panelRoot.SetActive(true);

            IPlayerInputLockService inputLock = ResolveInputLockService();
            if (inputLock != null) inputLock.AddInputLock("WorkbenchUI");

            IPlayerLocomotionService locomotion = ResolveLocomotionService();
            if (locomotion != null) locomotion.StopMovement();

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            if (weaponState != null && weaponState.activeSpecialization != SpecializationPath.None)
            {
                inspectedPath = weaponState.activeSpecialization;
            }

            SetTab(WorkbenchTab.Weapon);
            RefreshView();
        }

        public void Close()
        {
            HideSpecConfirmOverlay();
            isOpen = false;
            IModalStackService modalStack = ResolveModalStackService();
            if (modalStack != null) modalStack.PopSpecific(this);

            if (panelRoot != null) panelRoot.SetActive(false);

            IPlayerInputLockService inputLock = ResolveInputLockService();
            if (inputLock != null) inputLock.RemoveInputLock("WorkbenchUI");

            UIModalHelper.LastFrameUIPanelClosed = Time.frameCount;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        void IModalWindow.OpenModal() => Open();
        void IModalWindow.CloseModal() => Close();

        public void SetTab(WorkbenchTab tab)
        {
            HideSpecConfirmOverlay();
            currentTab = tab;
            if (weaponTabContent != null) weaponTabContent.SetActive(currentTab == WorkbenchTab.Weapon);
            if (armorTabContent != null) armorTabContent.SetActive(currentTab == WorkbenchTab.Armor);
            if (farmlandTabContent != null) farmlandTabContent.SetActive(currentTab == WorkbenchTab.Farmland);
            if (overdriveTabContent != null) overdriveTabContent.SetActive(currentTab == WorkbenchTab.Overdrive);

            UpdateTabVisual(tabWeaponButton, tabWeaponIndicator, tabWeaponButtonText, currentTab == WorkbenchTab.Weapon, ColAccentAmber);
            UpdateTabVisual(tabArmorButton, tabArmorIndicator, tabArmorButtonText, currentTab == WorkbenchTab.Armor, ColAccentCyan);
            UpdateTabVisual(tabFarmlandButton, tabFarmlandIndicator, tabFarmlandButtonText, currentTab == WorkbenchTab.Farmland, ColAccentEmerald);
            UpdateTabVisual(tabOverdriveButton, tabOverdriveIndicator, tabOverdriveButtonText, currentTab == WorkbenchTab.Overdrive, ColAccentViolet);

            RefreshView();
        }

        private static void UpdateTabVisual(Button btn, Image indicator, TextMeshProUGUI label, bool active, Color accentColor)
        {
            SetButtonBgColor(btn, active ? ColTabActive : ColTabInactive);
            if (indicator != null) indicator.color = active ? accentColor : new Color(1f, 1f, 1f, 0.08f);
            if (label != null) label.color = active ? Color.white : ColTextMuted;
        }

        private static void SetButtonBgColor(Button btn, Color color)
        {
            if (btn != null && btn.TryGetComponent<Image>(out Image img)) img.color = color;
        }

        private static void ApplyButtonState(Button btn, TextMeshProUGUI label, bool interactable, Color bgColor, Color textColor, string text)
        {
            if (btn != null)
            {
                btn.interactable = interactable;
                SetButtonBgColor(btn, bgColor);
            }
            if (label != null)
            {
                label.color = textColor;
                label.text = text;
            }
        }

        public void RefreshView()
        {
            if (weaponState == null || armorState == null) FindPlayerReferences();
            if (weaponState == null) return;

            IWalletService wallet = ResolveWalletService();
            int currentGold = wallet != null ? wallet.CurrentGold : 0;
            RefreshTelemetryHeader(currentGold);

            if (currentTab == WorkbenchTab.Weapon) RefreshWeaponTab(currentGold);
            else if (currentTab == WorkbenchTab.Armor) RefreshArmorTab(currentGold);
            else if (currentTab == WorkbenchTab.Farmland) RefreshFarmlandTab(currentGold);
            else RefreshOverdriveTab();
        }

        private void RefreshTelemetryHeader(int currentGold)
        {
            if (goldText != null) goldText.text = WorkbenchTextFormatter.FormatGoldReserves(currentGold);

            if (materialLedgerText != null)
            {
                int bosses = weaponState != null ? weaponState.totalBossesDefeated : 0;
                materialLedgerText.text = WorkbenchTextFormatter.FormatMaterialLedger(
                    CountMaterial("mat_mutated_root"),
                    CountMaterial("mat_kernel_shrapnel"),
                    CountMaterial("mat_cyclops_eye"),
                    CountMaterial("mat_colossus_core"),
                    CountMaterial("mat_cob_core"),
                    bosses);
            }
        }

        private int CountMaterial(string itemId)
        {
            if (playerInventory == null || string.IsNullOrEmpty(itemId)) return 0;
            ItemData item = LookupItem(itemId);
            if (item != null) return playerInventory.CountItem(item);
            return WorkbenchUpgradePresenter.CountMaterialInSlots(playerInventory.slots, itemId);
        }

        private bool OwnsItemInBagOrEquipped(string itemId, out bool isEquipped)
        {
            isEquipped = false;
            if (armorState != null)
            {
                EquipmentSlotType[] slots = WorkbenchUpgradePresenter.AllEquipmentSlots;
                for (int i = 0; i < slots.Length; i++)
                {
                    ItemData eq = armorState.GetEquippedItem(slots[i]);
                    if (eq != null && string.Equals(eq.itemId, itemId, StringComparison.OrdinalIgnoreCase))
                    {
                        isEquipped = true;
                        return true;
                    }
                }
            }

            return CountMaterial(itemId) > 0;
        }

        private void RefreshWeaponTab(int currentGold)
        {
            bool hasWeapon = weaponState.HasDummySword(playerInventory);
            ItemData equippedWeapon = armorState != null ? armorState.GetEquippedItem(EquipmentSlotType.MainWeapon) : null;
            bool isRepeaterEquipped = equippedWeapon != null && string.Equals(equippedWeapon.itemId, "tool_weapon_corn_repeater", StringComparison.OrdinalIgnoreCase);

            ItemData displayItem = equippedWeapon != null ? equippedWeapon : LookupItem("tool_weapon_root_cleaver");
            if (weaponIconImage != null && displayItem != null)
            {
                Sprite resolvedIcon = displayItem.itemIcon;
                if (resolvedIcon == null && isRepeaterEquipped)
                {
                    resolvedIcon = FeaturesCombat.Adapters.SlingshotVisualFactory.GetSlingshotIconSprite();
                }
                if (resolvedIcon != null)
                {
                    weaponIconImage.sprite = resolvedIcon;
                    weaponIconImage.color = hasWeapon ? Color.white : new Color(0.40f, 0.40f, 0.40f, 0.55f);
                }
            }

            WeaponPreviewSnapshot preview = WorkbenchUpgradePresenter.ComputeWeaponPreview(
                weaponState.weaponLevel,
                weaponState.baseDamage,
                weaponState.baseKnockback,
                weaponState.cornPathUnlocked,
                weaponState.taroPathUnlocked);

            if (weaponPipBarText != null)
            {
                weaponPipBarText.text = WorkbenchTextFormatter.FormatWeaponPipBar(preview.CurrentLevel, preview.MaxLevel);
            }

            if (weaponStatsText != null)
            {
                weaponStatsText.text = WorkbenchTextFormatter.FormatWeaponStats(
                    isRepeaterEquipped,
                    hasWeapon,
                    in preview,
                    weaponState.activeSpecialization,
                    weaponState.specializationNodeLevel);
            }

            if (upgradeBaseButton != null && upgradeBaseButtonText != null)
            {
                UpgradeValidationResult validation = WorkbenchUpgradePresenter.ValidateWeaponBaseUpgrade(
                    preview.CurrentLevel,
                    hasWeapon,
                    weaponState.GetNextUpgradeCost(),
                    currentGold);
                upgradeBaseButtonText.text = WorkbenchTextFormatter.FormatWeaponUpgradeButton(in validation, preview.NextLevel);
                upgradeBaseButton.interactable = validation.IsValid;
                SetButtonBgColor(upgradeBaseButton, validation.IsValid ? ColBtnPrimary : ColBtnDisabled);
            }

            RefreshArsenalFoundryCard(currentGold, isRepeaterEquipped);
            RefreshSpecializationTreePane(currentGold);
        }

        private void RefreshArsenalFoundryCard(int currentGold, bool isRepeaterEquipped)
        {
            bool ownsRepeater = OwnsItemInBagOrEquipped("tool_weapon_corn_repeater", out _);
            bool ownsCleaver = OwnsItemInBagOrEquipped("tool_weapon_root_cleaver", out _);

            int shrapnelCount = CountMaterial("mat_kernel_shrapnel");
            int rootCount = CountMaterial("mat_mutated_root");
            int repeaterMatCount = shrapnelCount >= 3 ? shrapnelCount : rootCount;
            string repeaterMatName = shrapnelCount >= 3 ? "Shrapnel" : "Roots";

            if (arsenalStatusText != null)
            {
                string activeLoadout = isRepeaterEquipped
                    ? "<color=#FFD54F><b>HOMESTEAD SLINGSHOT (RANGED)</b></color> — Cursor-Aimed 3D Slingshot (1/2/3/5 Volleys)"
                    : "<color=#4FC3F7><b>ROOT CLEAVER (MELEE)</b></color> — Auto-wielded at Night (3-Hit Combo, Heavy & Riposte)";

                arsenalStatusText.text =
                    $"<color=#8A94A6>NIGHT BRAWL MAIN WEAPON SLOT:</color> {activeLoadout}\n" +
                    "<color=#8A94A6>HOMESTEAD SLINGSHOT BLUEPRINT:</color> 22 Base Dmg | Cursor-Aimed | Scales with Corn Doctrine (Pierce & Crit Splash)";
            }

            if (equipCleaverButton != null && equipCleaverButtonText != null)
            {
                if (!ownsCleaver)
                {
                    bool canCraft = WorkbenchUpgradePresenter.ValidateCraft(350, currentGold, 3, rootCount, true).IsValid;
                    ApplyButtonState(equipCleaverButton, equipCleaverButtonText, canCraft,
                        canCraft ? ColAccentAmber : ColBtnDisabled, canCraft ? Color.black : ColTextPrimary,
                        $"<b>FORGE ROOT CLEAVER</b>\n<size=11>350G + 3 Roots [{rootCount}/3]</size>");
                }
                else
                {
                    ApplyButtonState(equipCleaverButton, equipCleaverButtonText, isRepeaterEquipped,
                        isRepeaterEquipped ? ColBtnSecondary : ColBtnDisabled, Color.white,
                        isRepeaterEquipped ? "EQUIP ROOT CLEAVER (MELEE)" : "[OK] ROOT CLEAVER ACTIVE");
                }
            }

            if (craftOrEquipRepeaterButton != null && craftOrEquipRepeaterButtonText != null)
            {
                if (!ownsRepeater)
                {
                    bool canCraft = WorkbenchUpgradePresenter.ValidateCraft(450, currentGold, 3, repeaterMatCount, true).IsValid;
                    ApplyButtonState(craftOrEquipRepeaterButton, craftOrEquipRepeaterButtonText, canCraft,
                        canCraft ? ColAccentAmber : ColBtnDisabled, canCraft ? Color.black : ColTextPrimary,
                        $"<b>FORGE HOMESTEAD SLINGSHOT</b>\n<size=11>450G + 3 {repeaterMatName} [{repeaterMatCount}/3]</size>");
                }
                else if (!isRepeaterEquipped)
                {
                    ApplyButtonState(craftOrEquipRepeaterButton, craftOrEquipRepeaterButtonText, true, ColBtnPrimary, Color.white,
                        "<b>EQUIP HOMESTEAD SLINGSHOT</b>\n<size=11>Switch Night Stance to Ranged</size>");
                }
                else
                {
                    ApplyButtonState(craftOrEquipRepeaterButton, craftOrEquipRepeaterButtonText, false, ColBtnDisabled, ColTextPrimary,
                        "[OK] HOMESTEAD SLINGSHOT ACTIVE");
                }
            }
        }

        private void RefreshSpecializationTreePane(int currentGold)
        {
            bool hasLockedPath = weaponState.activeSpecialization != SpecializationPath.None;

            if (sweetPotatoButton != null) sweetPotatoButton.gameObject.SetActive(true);
            if (taroButton != null) taroButton.gameObject.SetActive(true);
            if (cornButton != null) cornButton.gameObject.SetActive(true);

            UpdatePathSelectorTab(sweetPotatoButton, sweetPotatoButtonText, SpecializationPath.SweetPotato, "01 // SWEET POTATO", "Speed & Dash Mobility", ColAccentViolet);
            UpdatePathSelectorTab(taroButton, taroButtonText, SpecializationPath.Taro, "02 // TARO GUARD", "Heavy Poise & Defense", ColAccentCyan);
            UpdatePathSelectorTab(cornButton, cornButtonText, SpecializationPath.Corn, "03 // CORN MARKSMAN", "Ranged Pierce & Blast", ColAccentAmber);

            string headerText = WorkbenchTextFormatter.FormatDoctrineHeader(inspectedPath, weaponState.activeSpecialization, out string subHeaderText);
            if (specializationHeader != null) specializationHeader.text = headerText;
            if (specializationSubHeader != null) specializationSubHeader.text = subHeaderText;

            for (int i = 0; i < 6; i++)
            {
                int nodeLv = i + 1;
                SpecializationNodeInfo info = EquipmentUpgradeEvaluator.GetNodeInfo(inspectedPath, nodeLv);
                bool isThisPathActive = hasLockedPath && weaponState.activeSpecialization == inspectedPath;
                bool isUnlocked = isThisPathActive && weaponState.specializationNodeLevel >= nodeLv;
                bool isNextToUnlock = isThisPathActive && weaponState.specializationNodeLevel == nodeLv - 1;
                bool isLockedOtherPath = hasLockedPath && weaponState.activeSpecialization != inspectedPath;

                if (nodeCardBackgrounds[i] != null)
                {
                    if (isUnlocked) nodeCardBackgrounds[i].color = new Color(0.09f, 0.19f, 0.14f, 1f);
                    else if (isNextToUnlock) nodeCardBackgrounds[i].color = new Color(0.16f, 0.15f, 0.10f, 1f);
                    else nodeCardBackgrounds[i].color = ColCardSubtle;
                }

                if (nodeAccentBars[i] != null)
                {
                    if (isUnlocked) nodeAccentBars[i].color = ColAccentEmerald;
                    else if (isNextToUnlock) nodeAccentBars[i].color = ColAccentAmber;
                    else if (info.IsUltimate) nodeAccentBars[i].color = ColAccentViolet;
                    else nodeAccentBars[i].color = new Color(1f, 1f, 1f, 0.12f);
                }

                if (nodeCardTexts[i] != null)
                {
                    ItemData matItem = LookupItem(info.RequiredMaterialId);
                    string matName = matItem != null ? matItem.itemName : info.RequiredMaterialId;
                    nodeCardTexts[i].text = WorkbenchTextFormatter.FormatDoctrineNodeCard(
                        in info,
                        matName,
                        CountMaterial(info.RequiredMaterialId),
                        weaponState.totalBossesDefeated,
                        isUnlocked,
                        isNextToUnlock,
                        isLockedOtherPath);
                }
            }

            bool hasWeapon = weaponState != null && weaponState.HasDummySword(playerInventory);
            SpecializationNodeInfo node1 = EquipmentUpgradeEvaluator.GetNodeInfo(inspectedPath, 1);
            ItemData node1Mat = LookupItem(node1.RequiredMaterialId);
            string node1MatName = node1Mat != null ? node1Mat.itemName : node1.RequiredMaterialId;
            int node1MatOwned = CountMaterial(node1.RequiredMaterialId);

            if (commitPathButton != null)
            {
                commitPathButton.gameObject.SetActive(!hasLockedPath);
                if (!hasLockedPath && commitPathButtonText != null)
                {
                    UpgradeValidationResult commitValidation = WorkbenchUpgradePresenter.ValidateSpecializationNode(
                        inspectedPath, 1, hasWeapon, currentGold, node1MatOwned, weaponState.totalBossesDefeated);
                    commitPathButton.interactable = commitValidation.IsValid;
                    SetButtonBgColor(commitPathButton, commitValidation.IsValid ? ColBtnPrimary : ColBtnDisabled);
                    commitPathButtonText.text = WorkbenchTextFormatter.FormatCommitPathButton(
                        inspectedPath, in node1, node1MatName, currentGold, in commitValidation);
                }
            }

            if (advanceSpecButton != null)
            {
                bool showAdvance = hasLockedPath && inspectedPath == weaponState.activeSpecialization;
                advanceSpecButton.gameObject.SetActive(showAdvance);
                if (showAdvance && advanceSpecButtonText != null)
                {
                    int nextLevel = weaponState.specializationNodeLevel + 1;
                    SpecializationNodeInfo nextNode = EquipmentUpgradeEvaluator.GetNodeInfo(
                        weaponState.activeSpecialization,
                        Mathf.Min(EquipmentUpgradeEvaluator.MaxSpecializationNodeLevel, nextLevel));
                    ItemData nextMat = LookupItem(nextNode.RequiredMaterialId);
                    string nextMatName = nextMat != null ? nextMat.itemName : nextNode.RequiredMaterialId;

                    UpgradeValidationResult advValidation = WorkbenchUpgradePresenter.ValidateSpecializationNode(
                        weaponState.activeSpecialization,
                        nextLevel,
                        hasWeapon,
                        currentGold,
                        CountMaterial(nextNode.RequiredMaterialId),
                        weaponState.totalBossesDefeated);

                    advanceSpecButton.interactable = advValidation.IsValid;
                    SetButtonBgColor(advanceSpecButton, advValidation.IsValid ? ColBtnPrimary : ColBtnDisabled);
                    advanceSpecButtonText.text = WorkbenchTextFormatter.FormatAdvanceSpecButton(
                        in nextNode, nextMatName, weaponState.totalBossesDefeated, in advValidation);
                }
            }

            if (switchSpecButton != null)
            {
                bool showSwitch = hasLockedPath && inspectedPath != weaponState.activeSpecialization;
                switchSpecButton.gameObject.SetActive(showSwitch);
                if (showSwitch && switchSpecButtonText != null)
                {
                    UpgradeValidationResult switchValidation = WorkbenchUpgradePresenter.ValidateSpecializationNode(
                        inspectedPath, 1, hasWeapon, currentGold, node1MatOwned, weaponState.totalBossesDefeated);
                    switchSpecButton.interactable = switchValidation.IsValid;
                    SetButtonBgColor(switchSpecButton, switchValidation.IsValid ? ColAccentAmber : ColBtnDisabled);
                    switchSpecButtonText.color = switchValidation.IsValid ? Color.black : ColTextPrimary;
                    switchSpecButtonText.text = WorkbenchTextFormatter.FormatSwitchSpecButton(
                        inspectedPath, in node1, node1MatName, in switchValidation);
                }
            }

            if (resetSpecButton != null)
            {
                resetSpecButton.gameObject.SetActive(hasLockedPath);
                resetSpecButton.interactable = hasLockedPath;
                if (resetSpecButtonText != null) resetSpecButtonText.text = "RESET PATH";
            }
        }

        private void UpdatePathSelectorTab(Button btn, TextMeshProUGUI txt, SpecializationPath path, string title, string subtitle, Color pathAccent)
        {
            if (btn == null || txt == null) return;
            bool isInspected = inspectedPath == path;
            bool isCommitted = weaponState != null && weaponState.activeSpecialization == path;
            SetButtonBgColor(btn, isInspected ? new Color(pathAccent.r * 0.28f, pathAccent.g * 0.28f, pathAccent.b * 0.28f, 1f) : ColTabInactive);
            string lockTag = isCommitted ? " <color=#38C773>[ACTIVE]</color>" : string.Empty;
            txt.text = $"<b>{title}</b>{lockTag}\n<size=11><color=#B0B8C4>{subtitle}</color></size>";
        }

        private void RefreshArmorTab(int currentGold)
        {
            if (armorState == null) return;

            ArmorStatSnapshot snap = armorState.GetAggregatedArmorStats();
            ArmorPreviewSnapshot preview = WorkbenchUpgradePresenter.ComputeArmorPreview(
                armorState.armorLevel,
                in snap,
                armorState.DamageMitigationRatio);

            if (armorPipBarText != null) armorPipBarText.text = WorkbenchTextFormatter.FormatArmorPipBar(preview.CurrentLevel, preview.MaxLevel);
            if (armorStatsText != null) armorStatsText.text = WorkbenchTextFormatter.FormatArmorStats(in preview);

            bool hasArmor = armorState.HasAnyArmorPiece(playerInventory);
            if (upgradeArmorButton != null && upgradeArmorButtonText != null)
            {
                UpgradeValidationResult validation = WorkbenchUpgradePresenter.ValidateArmorBaseUpgrade(
                    preview.CurrentLevel,
                    hasArmor,
                    armorState.GetNextUpgradeCost(),
                    currentGold);
                upgradeArmorButtonText.text = WorkbenchTextFormatter.FormatArmorUpgradeButton(in validation, preview.NextLevel);
                upgradeArmorButton.interactable = validation.IsValid;
                SetButtonBgColor(upgradeArmorButton, validation.IsValid ? ColBtnPrimary : ColBtnDisabled);
            }

            if (setSynergyMatrixText != null)
            {
                SetBonusState setBonus = armorState.GetCurrentSetBonus("Sweet Potato");
                setSynergyMatrixText.text = WorkbenchTextFormatter.FormatSetSynergyMatrix(setBonus.EquippedPieceCount);
            }

            int ownedRoots = CountMaterial("mat_mutated_root");
            for (int i = 0; i < setBlueprints.Length; i++)
            {
                SetBlueprintBinding bp = setBlueprints[i];
                bool owned = OwnsItemInBagOrEquipped(bp.ItemId, out bool isEquipped);
                bool canAfford = WorkbenchUpgradePresenter.ValidateCraft(bp.GoldCost, currentGold, bp.MatCount, ownedRoots, true).IsValid;

                if (bp.StatusBadgeBg != null && bp.StatusBadgeText != null)
                {
                    if (isEquipped)
                    {
                        bp.StatusBadgeBg.color = new Color(0.14f, 0.42f, 0.26f, 1f);
                        bp.StatusBadgeText.text = "[OK] EQUIPPED";
                    }
                    else if (owned)
                    {
                        bp.StatusBadgeBg.color = new Color(0.20f, 0.36f, 0.52f, 1f);
                        bp.StatusBadgeText.text = "IN BAG";
                    }
                    else
                    {
                        bp.StatusBadgeBg.color = new Color(0.16f, 0.18f, 0.22f, 1f);
                        bp.StatusBadgeText.text = "UNFORGED";
                    }
                }

                if (bp.CardText != null)
                {
                    bp.CardText.text = WorkbenchTextFormatter.FormatBlueprintCardText(
                        bp.SlotLabel, bp.DisplayName, bp.StatDesc, bp.GoldCost, ownedRoots, bp.MatCount);
                }

                if (bp.ActionButton != null && bp.ActionButtonText != null)
                {
                    if (isEquipped)
                        ApplyButtonState(bp.ActionButton, bp.ActionButtonText, false, ColBtnDisabled, bp.ActionButtonText.color, "[OK] EQUIPPED IN SLOT");
                    else if (owned)
                        ApplyButtonState(bp.ActionButton, bp.ActionButtonText, true, ColAccentCyan, Color.black, "<b>EQUIP TO SLOT NOW</b>");
                    else
                        ApplyButtonState(bp.ActionButton, bp.ActionButtonText, canAfford, canAfford ? ColBtnPrimary : ColBtnDisabled, Color.white, canAfford ? "<b>CRAFT & EQUIP</b>" : "INSUFFICIENT MATS");
                }
            }
        }

        private void RefreshFarmlandTab(int currentGold)
        {
            FarmlandExpansionManager mgr = ResolveFarmlandExpansion();
            int unlocked = mgr != null ? mgr.UnlockedPlotCount : 6;
            int maxPlots = FarmlandExpansionManager.MaxPlotCount;
            bool isMax = unlocked >= maxPlots;
            int nextCount = Mathf.Min(maxPlots, unlocked + FarmlandExpansionManager.PlotsPerExpansion);
            int cost = mgr != null ? mgr.NextExpansionCost : EquipmentUpgradeEvaluator.GetLandExpansionCost(unlocked);
            bool harvestMoon = mgr != null && mgr.IsHarvestMoonActiveToday;

            if (farmlandStatusBannerText != null)
            {
                farmlandStatusBannerText.text = WorkbenchTextFormatter.FormatFarmlandStatus(unlocked, maxPlots, nextCount, cost, isMax, harvestMoon);
            }

            if (farmlandTelemetryText != null)
            {
                farmlandTelemetryText.text = WorkbenchTextFormatter.FormatFarmlandTelemetry(unlocked, maxPlots);
            }

            if (expandFarmlandButton != null && expandFarmlandButtonText != null)
            {
                UpgradeValidationResult validation = WorkbenchUpgradePresenter.ValidateTieredGoldUpgrade(unlocked, maxPlots, cost, currentGold);
                expandFarmlandButtonText.text = WorkbenchTextFormatter.FormatFarmlandButton(in validation, maxPlots);
                expandFarmlandButton.interactable = validation.IsValid;
                SetButtonBgColor(expandFarmlandButton, validation.IsValid ? ColBtnPrimary : ColBtnDisabled);
            }

            RefreshLogisticsCards(currentGold);
        }

        private void RefreshLogisticsCards(int currentGold)
        {
            KitchenSinkInteractable sink = ResolveKitchenSink();
            KitchenStove stove = ResolveKitchenStove();
            FeaturesKitchen.PlayerWaterBottle bottle = ResolveWaterBottle();
            PlantWaterer waterer = ResolvePlantWaterer();
            FarmlandExpansionManager expansionMgr = ResolveFarmlandExpansion();

            _logisticsLevelsBuffer[0] = sink != null ? sink.SinkLevel : 1;
            _logisticsLevelsBuffer[1] = stove != null ? stove.StoveLevel : 1;
            _logisticsLevelsBuffer[2] = bottle != null ? bottle.BottleLevel : 1;
            _logisticsLevelsBuffer[3] = waterer != null ? waterer.WatererLevel : 1;
            _logisticsLevelsBuffer[4] = expansionMgr != null ? expansionMgr.HoeLevel : 1;

            LogisticsSlotDescriptor[] defs = WorkbenchUpgradePresenter.LogisticsSlots;
            int count = Mathf.Min(defs.Length, _logisticsLevelsBuffer.Length);
            for (int i = 0; i < count; i++)
            {
                BindLogisticsRow(
                    i,
                    defs[i].Title,
                    _logisticsLevelsBuffer[i],
                    defs[i].MaxLevel,
                    WorkbenchTextFormatter.FormatLogisticsSpecLine(i, _logisticsLevelsBuffer[i]),
                    WorkbenchUpgradePresenter.GetLogisticsUpgradeCost(i, _logisticsLevelsBuffer[i]),
                    currentGold);
            }
        }

        private void BindLogisticsRow(int idx, string title, int lv, int maxLv, string specLine, int cost, int currentGold)
        {
            if (idx < 0 || idx >= 5) return;
            if (logisticsCardTexts[idx] != null)
            {
                logisticsCardTexts[idx].text = WorkbenchTextFormatter.FormatLogisticsCard(title, lv, maxLv, specLine);
            }

            if (logisticsUpgradeButtons[idx] != null && logisticsUpgradeButtonTexts[idx] != null)
            {
                UpgradeValidationResult validation = WorkbenchUpgradePresenter.ValidateTieredGoldUpgrade(lv, maxLv, cost, currentGold);
                logisticsUpgradeButtons[idx].interactable = validation.IsValid;
                SetButtonBgColor(logisticsUpgradeButtons[idx], validation.IsValid ? ColBtnPrimary : ColBtnDisabled);
                logisticsUpgradeButtonTexts[idx].text = WorkbenchTextFormatter.FormatLogisticsButton(in validation);
            }
        }

        private void OnClickUpgradeLogistics(int idx)
        {
            if (_logisticsUpgradeHandlers == null)
            {
                _logisticsUpgradeHandlers = new Func<bool>[]
                {
                    () => { KitchenSinkInteractable s = ResolveKitchenSink(); return s != null && s.TryUpgradeSink(); },
                    () => { KitchenStove st = ResolveKitchenStove(); return st != null && st.TryUpgradeStove(); },
                    () => { FeaturesKitchen.PlayerWaterBottle b = ResolveWaterBottle(); return b != null && b.TryUpgradeBottle(); },
                    () => { PlantWaterer w = ResolvePlantWaterer(); return w != null && w.TryUpgradeWaterer(); },
                    () => { FarmlandExpansionManager m = ResolveFarmlandExpansion(); return m != null && m.TryUpgradeHoe(); }
                };
            }

            if (idx < 0 || idx >= _logisticsUpgradeHandlers.Length) return;
            if (_logisticsUpgradeHandlers[idx]()) RefreshView();
        }

        private void OnClickExpandFarmland()
        {
            FarmlandExpansionManager mgr = ResolveFarmlandExpansion();
            if (mgr != null && mgr.TryExpand()) RefreshView();
        }

        private void RefreshOverdriveTab()
        {
            FeaturesCombat.NightBrawlManager brawl = ResolveNightBrawl();
            bool isOverdrive = brawl != null && brawl.IsOverdriveNightActive;
            int totalCatalysts = WorkbenchUpgradePresenter.CountAllMonsterMaterialsInSlots(
                playerInventory != null ? playerInventory.slots : null);
            int req = FeaturesCombat.Core.PureLogic.NightOverdriveEvaluator.RequiredCatalystMaterialCount;

            if (overdriveStatusBannerBg != null)
            {
                overdriveStatusBannerBg.color = isOverdrive ? new Color(0.32f, 0.14f, 0.08f, 1f) : new Color(0.10f, 0.14f, 0.18f, 1f);
            }

            if (overdriveStatusBannerText != null) overdriveStatusBannerText.text = WorkbenchTextFormatter.FormatOverdriveBanner(isOverdrive);
            if (overdriveTelemetryText != null) overdriveTelemetryText.text = WorkbenchTextFormatter.FormatOverdriveTelemetry(totalCatalysts, req);

            if (armOverdriveButton != null && armOverdriveButtonText != null)
            {
                bool canArm = WorkbenchUpgradePresenter.ValidateOverdriveArm(isOverdrive, totalCatalysts, req).IsValid;
                armOverdriveButton.interactable = canArm;
                SetButtonBgColor(armOverdriveButton, canArm ? new Color(0.85f, 0.38f, 0.12f, 1f) : ColBtnDisabled);
                armOverdriveButtonText.text = WorkbenchTextFormatter.FormatOverdriveButton(isOverdrive, canArm, totalCatalysts, req);
            }
        }

        private void SpawnNotify(string message, Color color)
        {
            IFloatingTextService fct = ResolveFloatingTextService();
            if (fct != null) fct.SpawnText(transform.position + Vector3.up * 1.5f, message, color);
        }

        public void CraftSetPiece(string itemId, int goldCost, string matId, int matCount)
        {
            IWalletService wallet = ResolveWalletService();
            ItemData targetItem = LookupItem(itemId);
            ItemData reqMat = LookupItem(matId);
            bool hasDeps = wallet != null && targetItem != null && (matCount == 0 || reqMat != null) && playerInventory != null;
            if (!hasDeps) return;

            int ownedMat = matCount > 0 ? playerInventory.CountItem(reqMat) : 0;
            UpgradeValidationResult validation = WorkbenchUpgradePresenter.ValidateCraft(
                goldCost, wallet.CurrentGold, matCount, ownedMat, hasDeps);
            if (!validation.IsValid)
            {
                SpawnNotify("Insufficient Gold or Materials!", new Color(1f, 0.4f, 0.4f));
                return;
            }

            if (!wallet.SpendGold(goldCost))
            {
                SpawnNotify("Insufficient Gold!", new Color(1f, 0.4f, 0.4f));
                return;
            }

            if (matCount > 0 && !playerInventory.RemoveItem(reqMat, matCount))
            {
                if (goldCost > 0) wallet.AddGold(goldCost, countTowardEarnedAchievements: false);
                SpawnNotify("Insufficient Materials!", new Color(1f, 0.4f, 0.4f));
                return;
            }

            if (goldCost > 0) AchievementTelemetryHooks.ReportUpgradeGoldSpent(goldCost);

            int forgeRemainder = playerInventory.AddItemReturningRemainder(targetItem, 1);
            if (armorState != null && WorkbenchUpgradePresenter.TryResolveAutoEquipSlot(targetItem, out EquipmentSlotType autoSlot))
            {
                if (armorState.GetEquippedItem(autoSlot) == null && armorState.EquipItem(autoSlot, targetItem, out _))
                {
                    if (forgeRemainder == 0) playerInventory.RemoveItem(targetItem, 1);
                    else forgeRemainder = 0;
                }
            }

            if (forgeRemainder > 0)
            {
                FeaturesCombat.WorldItemPickup.Spawn(
                    playerInventory.transform.position,
                    targetItem,
                    forgeRemainder,
                    Vector3.up * 0.5f + playerInventory.transform.forward * 0.6f);
            }

            SpawnNotify($"Forged: {targetItem.itemName}!", new Color(0.4f, 1f, 0.5f));
            RefreshView();
        }

        private void OnClickBlueprintAction(int index)
        {
            if (index < 0 || index >= setBlueprints.Length) return;
            SetBlueprintBinding bp = setBlueprints[index];

            bool owned = OwnsItemInBagOrEquipped(bp.ItemId, out bool isEquipped);
            if (isEquipped) return;

            if (owned && armorState != null && playerInventory != null)
            {
                ItemData item = LookupItem(bp.ItemId);
                if (item != null && armorState.EquipItem(bp.SlotType, item, out ItemData prevItem))
                {
                    playerInventory.RemoveItem(item, 1);
                    if (prevItem != null)
                    {
                        int prevRemainder = playerInventory.AddItemReturningRemainder(prevItem, 1);
                        if (prevRemainder > 0)
                        {
                            FeaturesCombat.WorldItemPickup.Spawn(
                                playerInventory.transform.position,
                                prevItem,
                                prevRemainder,
                                Vector3.up * 0.5f + playerInventory.transform.forward * 0.6f);
                        }
                    }
                    RefreshView();
                    return;
                }
            }

            CraftSetPiece(bp.ItemId, bp.GoldCost, bp.MatId, bp.MatCount);
        }

        private void OnClickEquipRootCleaver()
        {
            bool ownsCleaver = OwnsItemInBagOrEquipped("tool_weapon_root_cleaver", out bool isCleaverEquipped);
            if (isCleaverEquipped) return;

            if (!ownsCleaver)
            {
                CraftSetPiece("tool_weapon_root_cleaver", 350, "mat_mutated_root", 3);
                ownsCleaver = OwnsItemInBagOrEquipped("tool_weapon_root_cleaver", out _);
            }

            if (ownsCleaver && armorState != null)
            {
                ItemData cleaver = LookupItem("tool_weapon_root_cleaver");
                if (cleaver != null)
                {
                    armorState.EquipItem(EquipmentSlotType.MainWeapon, cleaver, out _);
                    RefreshView();
                }
            }
        }

        private void OnClickCraftOrEquipRepeater()
        {
            bool owns = OwnsItemInBagOrEquipped("tool_weapon_corn_repeater", out bool isEquipped);
            if (isEquipped) return;

            ItemData repeater = LookupItem("tool_weapon_corn_repeater");
            if (!owns)
            {
                string matId = CountMaterial("mat_kernel_shrapnel") >= 3 ? "mat_kernel_shrapnel" : "mat_mutated_root";
                CraftSetPiece("tool_weapon_corn_repeater", 450, matId, 3);
                owns = OwnsItemInBagOrEquipped("tool_weapon_corn_repeater", out _);
            }

            if (owns && repeater != null && armorState != null)
            {
                armorState.EquipItem(EquipmentSlotType.MainWeapon, repeater, out _);
                RefreshView();
            }
        }

        private void OnClickUpgradeBase()
        {
            if (weaponState != null && weaponState.UpgradeBaseLevel(playerInventory)) RefreshView();
        }

        private void OnClickUpgradeArmor()
        {
            if (armorState != null && armorState.UpgradeArmor()) RefreshView();
        }

        private void OnClickInspectPath(SpecializationPath path)
        {
            inspectedPath = path;
            RefreshView();
        }

        private void OnClickCommitInspectedPath()
        {
            if (weaponState != null && weaponState.SelectSpecialization(inspectedPath, playerInventory)) RefreshView();
        }

        private void OnClickAdvanceSpecialization()
        {
            if (weaponState == null) return;
            if (weaponState.activeSpecialization != SpecializationPath.None && inspectedPath != weaponState.activeSpecialization)
            {
                inspectedPath = weaponState.activeSpecialization;
                RefreshView();
                return;
            }

            if (weaponState.UpgradeActiveSpecialization(playerInventory)) RefreshView();
        }

        public void OnClickRequestSwitchSpecialization()
        {
            if (weaponState == null || weaponState.activeSpecialization == SpecializationPath.None ||
                inspectedPath == SpecializationPath.None || inspectedPath == weaponState.activeSpecialization)
            {
                return;
            }

            pendingSpecConfirmAction = PendingSpecConfirmAction.Switch;
            pendingSwitchTargetPath = inspectedPath;

            SpecializationNodeInfo node1 = EquipmentUpgradeEvaluator.GetNodeInfo(inspectedPath, 1);
            if (specConfirmTitleText != null) specConfirmTitleText.text = $"SWITCH TO {inspectedPath.ToString().ToUpperInvariant()} DOCTRINE?";
            if (specConfirmBodyText != null) specConfirmBodyText.text = WorkbenchTextFormatter.FormatSpecConfirmSwitchBody(weaponState.activeSpecialization, inspectedPath, in node1);
            SetButtonBgColor(specConfirmAcceptButton, ColAccentAmber);
            if (specConfirmAcceptText != null)
            {
                specConfirmAcceptText.color = Color.black;
                specConfirmAcceptText.text = "CONFIRM SWITCH";
            }

            if (specConfirmOverlay != null)
            {
                specConfirmOverlay.SetActive(true);
                specConfirmOverlay.transform.SetAsLastSibling();
            }
        }

        public void OnClickRequestResetSpecialization()
        {
            if (weaponState == null || weaponState.activeSpecialization == SpecializationPath.None) return;

            pendingSpecConfirmAction = PendingSpecConfirmAction.Reset;
            pendingSwitchTargetPath = SpecializationPath.None;

            if (specConfirmTitleText != null) specConfirmTitleText.text = "RESET ACTIVE DOCTRINE?";
            if (specConfirmBodyText != null) specConfirmBodyText.text = WorkbenchTextFormatter.FormatSpecConfirmResetBody(weaponState.activeSpecialization);
            SetButtonBgColor(specConfirmAcceptButton, ColAccentCrimson);
            if (specConfirmAcceptText != null)
            {
                specConfirmAcceptText.color = Color.white;
                specConfirmAcceptText.text = "CONFIRM RESET";
            }

            if (specConfirmOverlay != null)
            {
                specConfirmOverlay.SetActive(true);
                specConfirmOverlay.transform.SetAsLastSibling();
            }
        }

        public void OnClickConfirmSpecAction()
        {
            if (weaponState == null)
            {
                HideSpecConfirmOverlay();
                return;
            }

            PendingSpecConfirmAction action = pendingSpecConfirmAction;
            SpecializationPath targetPath = pendingSwitchTargetPath;
            HideSpecConfirmOverlay();

            if (action == PendingSpecConfirmAction.Switch && targetPath != SpecializationPath.None)
            {
                if (weaponState.SwitchSpecialization(targetPath, playerInventory))
                {
                    inspectedPath = weaponState.activeSpecialization;
                }
            }
            else if (action == PendingSpecConfirmAction.Reset)
            {
                weaponState.ResetSpecialization();
            }

            RefreshView();
        }

        public void HideSpecConfirmOverlay()
        {
            pendingSpecConfirmAction = PendingSpecConfirmAction.None;
            pendingSwitchTargetPath = SpecializationPath.None;
            if (specConfirmOverlay != null) specConfirmOverlay.SetActive(false);
        }

        private void OnClickArmNightOverdrive()
        {
            FeaturesCombat.NightBrawlManager brawl = ResolveNightBrawl();
            if (brawl != null && brawl.TryActivateNightOverdrive(playerInventory))
            {
                RefreshView();
            }
            else
            {
                SpawnNotify("Need 2 Monster Materials (or Overdrive already active)!", new Color(1f, 0.4f, 0.4f));
            }
        }

        private void InitBlueprintData()
        {
            SetBlueprintDefinition[] defs = WorkbenchUpgradePresenter.SweetPotatoSetBlueprints;
            int count = Mathf.Min(setBlueprints.Length, defs.Length);
            for (int i = 0; i < count; i++)
            {
                SetBlueprintDefinition d = defs[i];
                setBlueprints[i] = new SetBlueprintBinding
                {
                    ItemId = d.ItemId,
                    SlotLabel = d.SlotLabel,
                    DisplayName = d.DisplayName,
                    StatDesc = d.StatDesc,
                    GoldCost = d.GoldCost,
                    MatId = d.MatId,
                    MatCount = d.MatCount,
                    SlotType = d.SlotType
                };
            }
        }
    }
}
