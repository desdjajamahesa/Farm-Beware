using System;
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
    /// Tactical Homestead Forge & Workbench UI.
    /// Architected with TasteSkill (tasteskill.dev) anti-slop layout discipline and AAA RPG forge ergonomics:
    /// - Widescreen 1240x760 asymmetric bento split-pane architecture
    /// - Live Material & Currency Telemetry Header (Gold, Mutated Roots, Husks, Boss Cores, Boss Kills)
    /// - Tab 01: Weapon Calibration (Current -> Next stat delta, 10-pip bar, Arsenal Loadout Switcher, Corn Cob Repeater foundry)
    ///           + Interactive 6-Node Seed Doctrine Specialization Tree Inspector (preview any path before committing)
    /// - Tab 02: Reinforced Armor Calibration + 5-Piece Sweet Potato Set Blueprint Matrix & Live Set Synergy Telemetry
    /// - Tab 03: Bio-Catalyst Night Overdrive Reactor (Standard vs. Overdrive systemic telemetry & 1-click catalyst injection)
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

        // --- Warm Homestead Timber & Brass Palette (matched to WoodenBoard_TwoColumn) ---
        private static readonly Color ColBackdrop       = WoodenBoardStyle.DimBackdrop;
        private static readonly Color ColWindowBg       = new Color(0.28f, 0.18f, 0.09f, 0.98f);
        private static readonly Color ColWindowBorder   = new Color(0f, 0f, 0f, 0f);
        private static readonly Color ColHeaderBg       = WoodenBoardStyle.DarkOakHeader;
        private static readonly Color ColCardBg         = WoodenBoardStyle.DarkOakOverlay;
        private static readonly Color ColCardSubtle     = WoodenBoardStyle.DarkOakSubtle;
        private static readonly Color ColCardBorder     = WoodenBoardStyle.GoldTrim;
        private static readonly Color ColTabInactive    = WoodenBoardStyle.TabInactive;
        private static readonly Color ColTabActive      = WoodenBoardStyle.TabActive;
        private static readonly Color ColAccentAmber    = new Color(0.96f, 0.68f, 0.18f, 1.00f);
        private static readonly Color ColAccentCyan     = new Color(0.24f, 0.76f, 0.92f, 1.00f);
        private static readonly Color ColAccentEmerald  = new Color(0.22f, 0.78f, 0.45f, 1.00f);
        private static readonly Color ColAccentCrimson  = WoodenBoardStyle.BtnDanger;
        private static readonly Color ColAccentViolet   = new Color(0.68f, 0.48f, 0.96f, 1.00f);
        private static readonly Color ColBtnPrimary     = WoodenBoardStyle.BtnPrimary;
        private static readonly Color ColBtnSecondary   = WoodenBoardStyle.BtnSecondary;
        private static readonly Color ColBtnDisabled    = WoodenBoardStyle.BtnDisabled;
        private static readonly Color ColTextPrimary    = WoodenBoardStyle.TextCream;
        private static readonly Color ColTextMuted      = WoodenBoardStyle.TextMutedWarm;

        [Header("State")]
        private bool isOpen = false;
        public bool IsOpen => isOpen;
        private WorkbenchTab currentTab = WorkbenchTab.Weapon;
        private SpecializationPath inspectedPath = SpecializationPath.SweetPotato;

        [Header("UI Elements (Backwards-Compatible Contracts)")]
        private GameObject panelRoot;
        private TextMeshProUGUI goldText;
        private TextMeshProUGUI materialLedgerText;

        // Top Navigation Tabs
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

        // Tab: Farmland Progression Elements
        private TextMeshProUGUI farmlandStatusBannerText;
        private TextMeshProUGUI farmlandTelemetryText;
        private Button expandFarmlandButton;
        private TextMeshProUGUI expandFarmlandButtonText;

        // V0.4 Homestead & Logistics Upgrades (Kitchen Sink, Stove, Water Bottle, Plant Waterer, Farming Hoe)
        private readonly TextMeshProUGUI[] logisticsCardTexts = new TextMeshProUGUI[5];
        private readonly Button[] logisticsUpgradeButtons = new Button[5];
        private readonly TextMeshProUGUI[] logisticsUpgradeButtonTexts = new TextMeshProUGUI[5];

        // Tab 01: Weapon & Arsenal Elements
        private Image weaponIconImage;
        private TextMeshProUGUI weaponStatsText;
        private TextMeshProUGUI weaponPipBarText;
        private Button upgradeBaseButton;
        private TextMeshProUGUI upgradeBaseButtonText;

        // Arsenal Loadout & Corn Repeater Foundry
        private TextMeshProUGUI arsenalStatusText;
        private Button equipCleaverButton;
        private TextMeshProUGUI equipCleaverButtonText;
        private Button craftOrEquipRepeaterButton;
        private TextMeshProUGUI craftOrEquipRepeaterButtonText;

        // Specialization Path Section & 6-Node Matrix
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

        // Tab 02: Armor & Set Crafting Elements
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

        // Tab 03: Bio-Catalyst Night Overdrive Elements
        private TextMeshProUGUI overdriveStatusBannerText;
        private Image overdriveStatusBannerBg;
        private TextMeshProUGUI overdriveTelemetryText;
        private Button armOverdriveButton;
        private TextMeshProUGUI armOverdriveButtonText;

        private IPlayerContext PlayerContext => ServiceLocator.Resolve<IPlayerContext>();
        private InventoryComponent playerInventory;
        private PlayerWeaponUpgradeState weaponState;
        private PlayerArmorUpgradeState armorState;
        private IWalletService _subscribedWallet;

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

        private readonly System.Collections.Generic.List<ButtonListenerBinding> _boundButtonListeners =
            new System.Collections.Generic.List<ButtonListenerBinding>(32);

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            BuildUIHierarchyIfNeeded();
            if (panelRoot != null)
            {
                panelRoot.SetActive(false);
            }
        }

        private void Start()
        {
            FindPlayerReferences();
        }

        private void FindPlayerReferences()
        {
            var p = GameObject.FindWithTag("Player") ?? GameObject.Find("Player");
            if (p != null)
            {
                playerInventory = p.GetComponent<InventoryComponent>();
                weaponState = p.GetComponent<PlayerWeaponUpgradeState>() ?? p.AddComponent<PlayerWeaponUpgradeState>();
                armorState = p.GetComponent<PlayerArmorUpgradeState>() ?? p.AddComponent<PlayerArmorUpgradeState>();
            }
        }

        private void OnEnable()
        {
            var wallet = ServiceLocator.Resolve<IWalletService>();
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
            var wallet = _subscribedWallet ?? ServiceLocator.Resolve<IWalletService>();
            if (wallet != null)
            {
                wallet.OnGoldChanged -= HandleGoldChanged;
            }
            _subscribedWallet = null;
        }

        private void OnDestroy()
        {
            UnbindAllUIListeners();
            HideSpecConfirmOverlay();

            var wallet = _subscribedWallet ?? ServiceLocator.Resolve<IWalletService>();
            if (wallet != null)
            {
                wallet.OnGoldChanged -= HandleGoldChanged;
            }
            _subscribedWallet = null;

            if (isOpen)
            {
                isOpen = false;
                if (ModalStackManager.HasInstance && ModalStackManager.Instance != null)
                {
                    ModalStackManager.Instance.PopSpecific(this);
                }
                PlayerContext?.RemoveInputLock("WorkbenchUI");
            }

            if (Instance == this)
            {
                Instance = null;
            }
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
            ModalStackManager.Instance.Push(this);

            BuildUIHierarchyIfNeeded();
            if (panelRoot != null)
            {
                panelRoot.SetActive(true);
            }

            if (PlayerContext != null)
            {
                PlayerContext.AddInputLock("WorkbenchUI");
                PlayerContext.StopMovement();
            }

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
            ModalStackManager.Instance.PopSpecific(this);

            if (panelRoot != null)
            {
                panelRoot.SetActive(false);
            }

            if (PlayerContext != null)
            {
                PlayerContext.RemoveInputLock("WorkbenchUI");
            }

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
            if (btn != null && btn.TryGetComponent<Image>(out var bg))
            {
                bg.color = active ? ColTabActive : ColTabInactive;
            }
            if (indicator != null)
            {
                indicator.color = active ? accentColor : new Color(1f, 1f, 1f, 0.08f);
            }
            if (label != null)
            {
                label.color = active ? Color.white : ColTextMuted;
            }
        }

        public void RefreshView()
        {
            if (weaponState == null || armorState == null) FindPlayerReferences();
            if (weaponState == null) return;

            int currentGold = ServiceLocator.Resolve<IWalletService>()?.CurrentGold ?? 0;
            RefreshTelemetryHeader(currentGold);

            if (currentTab == WorkbenchTab.Weapon)
            {
                RefreshWeaponTab(currentGold);
            }
            else if (currentTab == WorkbenchTab.Armor)
            {
                RefreshArmorTab(currentGold);
            }
            else if (currentTab == WorkbenchTab.Farmland)
            {
                RefreshFarmlandTab(currentGold);
            }
            else
            {
                RefreshOverdriveTab();
            }
        }

        private void RefreshTelemetryHeader(int currentGold)
        {
            if (goldText != null)
            {
                goldText.text = $"<color=#8A94A6>GOLD RESERVES</color>   <size=19><color=#FFD54F><b>{currentGold:N0} G</b></color></size>";
            }

            if (materialLedgerText != null)
            {
                int roots = CountMaterial("mat_mutated_root");
                int shrapnel = CountMaterial("mat_kernel_shrapnel");
                int eyes  = CountMaterial("mat_cyclops_eye");
                int cores = CountMaterial("mat_colossus_core");
                int cobs  = CountMaterial("mat_cob_core");
                int bosses = weaponState != null ? weaponState.totalBossesDefeated : 0;

                materialLedgerText.text =
                    $"<color=#8A94A6>ROOTS:</color> <b>{roots}</b>   " +
                    $"<color=#FFD54F>SHRAPNEL:</color> <b>{shrapnel}</b>   " +
                    $"<color=#B388FF>EYE:</color> <b>{eyes}</b>   " +
                    $"<color=#4FC3F7>COLOSSUS:</color> <b>{cores}</b>   " +
                    $"<color=#FFD54F>COB:</color> <b>{cobs}</b>   " +
                    $"<color=#FF8A65>BOSSES SLAIN:</color> <b>{bosses}</b>";
            }
        }

        private int CountMaterial(string itemId)
        {
            if (playerInventory == null || string.IsNullOrEmpty(itemId)) return 0;
            var db = ResolveItemDatabase();
            var item = db != null ? db.GetItem(itemId) : null;
            if (item != null)
            {
                return playerInventory.CountItem(item);
            }

            int total = 0;
            if (playerInventory.slots != null)
            {
                for (int i = 0; i < playerInventory.slots.Count; i++)
                {
                    var s = playerInventory.slots[i];
                    if (s != null && !s.IsEmpty && s.item != null &&
                        string.Equals(s.item.itemId, itemId, StringComparison.OrdinalIgnoreCase))
                    {
                        total += s.quantity;
                    }
                }
            }
            return total;
        }

        private bool OwnsItemInBagOrEquipped(string itemId, out bool isEquipped)
        {
            isEquipped = false;
            if (armorState != null)
            {
                foreach (EquipmentSlotType st in Enum.GetValues(typeof(EquipmentSlotType)))
                {
                    var eq = armorState.GetEquippedItem(st);
                    if (eq != null && string.Equals(eq.itemId, itemId, StringComparison.OrdinalIgnoreCase))
                    {
                        isEquipped = true;
                        return true;
                    }
                }
            }

            return CountMaterial(itemId) > 0;
        }

        private static string BuildPipBar(int current, int max, string activeHex)
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder(64);
            sb.Append($"<color={activeHex}>");
            for (int i = 1; i <= max; i++)
            {
                if (i == current + 1) sb.Append("</color><color=#2C3340>");
                sb.Append(i <= current ? "# " : "□ ");
            }
            sb.Append("</color>");
            return sb.ToString();
        }

        private static ItemDatabase ResolveItemDatabase()
        {
            ItemDatabase db = ItemDatabase.Instance;
            if (db == null) db = Resources.Load<ItemDatabase>("Database/ItemDatabase");
            return db;
        }

        private static KitchenSinkInteractable ResolveKitchenSink()
        {
            KitchenSinkInteractable sink = KitchenSinkInteractable.Instance;
            if (sink == null) sink = FindFirstObjectByType<KitchenSinkInteractable>(FindObjectsInactive.Include);
            return sink;
        }

        private static KitchenStove ResolveKitchenStove()
        {
            KitchenStove stove = KitchenStove.Instance;
            if (stove == null) stove = FindFirstObjectByType<KitchenStove>(FindObjectsInactive.Include);
            return stove;
        }

        private void RefreshWeaponTab(int currentGold)
        {
            bool hasWeapon = weaponState.HasDummySword(playerInventory);
            var db = ResolveItemDatabase();

            var equippedWeapon = armorState != null ? armorState.GetEquippedItem(EquipmentSlotType.MainWeapon) : null;
            bool isRepeaterEquipped = equippedWeapon != null && string.Equals(equippedWeapon.itemId, "tool_weapon_corn_repeater", StringComparison.OrdinalIgnoreCase);

            var displayItem = equippedWeapon ?? db?.GetItem("tool_weapon_root_cleaver");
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

            int curLv = weaponState.weaponLevel;
            bool isMaxLv = curLv >= EquipmentUpgradeEvaluator.MaxWeaponLevel;
            int nextLv = Mathf.Min(EquipmentUpgradeEvaluator.MaxWeaponLevel, curLv + 1);

            if (weaponPipBarText != null)
            {
                weaponPipBarText.text = $"{BuildPipBar(curLv, EquipmentUpgradeEvaluator.MaxWeaponLevel, "#F5AE2E")}  <b>LV. {curLv:00} / {EquipmentUpgradeEvaluator.MaxWeaponLevel:00}</b>";
            }

            if (weaponStatsText != null)
            {
                string weaponName = isRepeaterEquipped ? "Homestead Slingshot (Ranged)" : "Root Cleaver (Melee)";
                string statusBadge = hasWeapon
                    ? "<color=#38C773>[READY FOR NIGHT BRAWL]</color>"
                    : "<color=#FF5252>[NO WEAPON IN BAG]</color>";

                float curBonusPct = EquipmentUpgradeEvaluator.GetWeaponDamageBonusPercent(curLv);
                float nextBonusPct = EquipmentUpgradeEvaluator.GetWeaponDamageBonusPercent(nextLv);
                int nextDmg = EquipmentUpgradeEvaluator.CalculateWeaponDamage(25, nextLv);
                if (weaponState.cornPathUnlocked) nextDmg = Mathf.RoundToInt(nextDmg * 1.25f);
                float nextKb = 7f + ((nextLv - 1) * 0.75f);
                if (weaponState.taroPathUnlocked) nextKb *= 1.5f;

                string dmgDelta = isMaxLv
                    ? $"<b>{weaponState.baseDamage}</b> <color=#38C773>(MAX +{curBonusPct:F0}%)</color>"
                    : $"<b>{weaponState.baseDamage}</b> <color=#8A94A6>-></color> <color=#38C773><b>{nextDmg}</b> (+{nextBonusPct:F0}%)</color>";

                string kbDelta = isMaxLv
                    ? $"<b>{weaponState.baseKnockback:F1}m</b> <color=#38C773>(MAX)</color>"
                    : $"<b>{weaponState.baseKnockback:F1}m</b> <color=#8A94A6>-></color> <color=#38C773><b>{nextKb:F1}m</b></color>";

                string activeSpecName = weaponState.activeSpecialization switch
                {
                    SpecializationPath.SweetPotato => $"<color=#B388FF>Sweet Potato Doctrine (Node {weaponState.specializationNodeLevel}/6)</color>",
                    SpecializationPath.Taro => $"<color=#4FC3F7>Taro Doctrine (Node {weaponState.specializationNodeLevel}/6)</color>",
                    SpecializationPath.Corn => $"<color=#FFD54F>Corn Doctrine (Node {weaponState.specializationNodeLevel}/6)</color>",
                    _ => "<color=#8A94A6>Uncommitted (Select Doctrine on Right)</color>"
                };

                weaponStatsText.text =
                    $"<size=17><b>{weaponName}</b></size>   {statusBadge}\n" +
                    $"<color=#8A94A6>ATTACK POWER:</color> {dmgDelta}    <color=#8A94A6>IMPULSE:</color> {kbDelta}\n" +
                    $"<color=#8A94A6>ACTIVE DOCTRINE:</color> {activeSpecName}";
            }

            // Base Upgrade CTA Button
            if (upgradeBaseButton != null && upgradeBaseButtonText != null)
            {
                if (isMaxLv)
                {
                    upgradeBaseButtonText.text = "[OK] MAXIMUM WEAPON CALIBRATION REACHED (LV. 10)";
                    upgradeBaseButton.interactable = false;
                    upgradeBaseButton.GetComponent<Image>().color = ColBtnDisabled;
                }
                else if (!hasWeapon)
                {
                    upgradeBaseButtonText.text = $"WEAPON REQUIRED IN BAG OR SLOT (TO LV. {nextLv})";
                    upgradeBaseButton.interactable = false;
                    upgradeBaseButton.GetComponent<Image>().color = ColBtnDisabled;
                }
                else
                {
                    int cost = weaponState.GetNextUpgradeCost();
                    bool canAfford = currentGold >= cost;
                    upgradeBaseButtonText.text = canAfford
                        ? $"[+] FORGE WEAPON CALIBRATION TO LV. {nextLv}   [{cost:N0} GOLD]"
                        : $"LOCKED: FORGE TO LV. {nextLv} [{cost:N0} G] — <color=#FF8A80>NEED {cost - currentGold:N0} MORE GOLD</color>";
                    upgradeBaseButton.interactable = canAfford;
                    upgradeBaseButton.GetComponent<Image>().color = canAfford ? ColBtnPrimary : ColBtnDisabled;
                }
            }

            // Arsenal Loadout & Ranged Weapon Foundry Card
            RefreshArsenalFoundryCard(currentGold, isRepeaterEquipped);

            // Right Pane: 6-Node Specialization Tree Inspector
            RefreshSpecializationTreePane(currentGold);
        }

        private void RefreshArsenalFoundryCard(int currentGold, bool isRepeaterEquipped)
        {
            bool ownsRepeater = OwnsItemInBagOrEquipped("tool_weapon_corn_repeater", out _);
            bool ownsCleaver = OwnsItemInBagOrEquipped("tool_weapon_root_cleaver", out bool isCleaverEquipped);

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
                    $"<color=#8A94A6>HOMESTEAD SLINGSHOT BLUEPRINT:</color> 22 Base Dmg | Cursor-Aimed | Scales with Corn Doctrine (Pierce & Crit Splash)";
            }

            if (equipCleaverButton != null && equipCleaverButtonText != null)
            {
                if (!ownsCleaver)
                {
                    bool canCraftCleaver = currentGold >= 350 && rootCount >= 3;
                    equipCleaverButton.interactable = canCraftCleaver;
                    equipCleaverButton.GetComponent<Image>().color = canCraftCleaver ? ColAccentAmber : ColBtnDisabled;
                    equipCleaverButtonText.color = canCraftCleaver ? Color.black : ColTextPrimary;
                    equipCleaverButtonText.text =
                        $"<b>FORGE ROOT CLEAVER</b>\n<size=11>350G + 3 Roots [{rootCount}/3]</size>";
                }
                else
                {
                    equipCleaverButton.interactable = isRepeaterEquipped;
                    equipCleaverButton.GetComponent<Image>().color = isRepeaterEquipped ? ColBtnSecondary : ColBtnDisabled;
                    equipCleaverButtonText.color = Color.white;
                    equipCleaverButtonText.text = isRepeaterEquipped
                        ? "EQUIP ROOT CLEAVER (MELEE)"
                        : "[OK] ROOT CLEAVER ACTIVE";
                }
            }

            if (craftOrEquipRepeaterButton != null && craftOrEquipRepeaterButtonText != null)
            {
                if (!ownsRepeater)
                {
                    bool canCraft = currentGold >= 450 && repeaterMatCount >= 3;
                    craftOrEquipRepeaterButton.interactable = canCraft;
                    craftOrEquipRepeaterButton.GetComponent<Image>().color = canCraft ? ColAccentAmber : ColBtnDisabled;
                    craftOrEquipRepeaterButtonText.color = canCraft ? Color.black : ColTextPrimary;
                    craftOrEquipRepeaterButtonText.text =
                        $"<b>FORGE HOMESTEAD SLINGSHOT</b>\n<size=11>450G + 3 {repeaterMatName} [{repeaterMatCount}/3]</size>";
                }
                else if (!isRepeaterEquipped)
                {
                    craftOrEquipRepeaterButton.interactable = true;
                    craftOrEquipRepeaterButton.GetComponent<Image>().color = ColBtnPrimary;
                    craftOrEquipRepeaterButtonText.color = Color.white;
                    craftOrEquipRepeaterButtonText.text = "<b>EQUIP HOMESTEAD SLINGSHOT</b>\n<size=11>Switch Night Stance to Ranged</size>";
                }
                else
                {
                    craftOrEquipRepeaterButton.interactable = false;
                    craftOrEquipRepeaterButton.GetComponent<Image>().color = ColBtnDisabled;
                    craftOrEquipRepeaterButtonText.color = ColTextPrimary;
                    craftOrEquipRepeaterButtonText.text = "[OK] HOMESTEAD SLINGSHOT ACTIVE";
                }
            }
        }

        private void RefreshSpecializationTreePane(int currentGold)
        {
            var db = ResolveItemDatabase();
            bool hasLockedPath = weaponState.activeSpecialization != SpecializationPath.None;

            // Keep buttons active at all times so the player can inspect all 3 paths or see which is locked!
            if (sweetPotatoButton != null) sweetPotatoButton.gameObject.SetActive(true);
            if (taroButton != null) taroButton.gameObject.SetActive(true);
            if (cornButton != null) cornButton.gameObject.SetActive(true);

            UpdatePathSelectorTab(sweetPotatoButton, sweetPotatoButtonText, SpecializationPath.SweetPotato, "01 // SWEET POTATO", "Speed & Dash Mobility", ColAccentViolet);
            UpdatePathSelectorTab(taroButton, taroButtonText, SpecializationPath.Taro, "02 // TARO GUARD", "Heavy Poise & Defense", ColAccentCyan);
            UpdatePathSelectorTab(cornButton, cornButtonText, SpecializationPath.Corn, "03 // CORN MARKSMAN", "Ranged Pierce & Blast", ColAccentAmber);

            if (specializationHeader != null)
            {
                if (hasLockedPath)
                {
                    specializationHeader.text = $"<b>DOCTRINE TREE // {GetPathDisplayName(inspectedPath)}</b>   <size=12><color=#38C773>[COMMITTED PATH: {weaponState.activeSpecialization.ToString().ToUpper()}]</color></size>";
                }
                else
                {
                    specializationHeader.text = $"<b>DOCTRINE TREE INSPECTOR // {GetPathDisplayName(inspectedPath)}</b>   <size=12><color=#F5AE2E>[UNCOMMITTED — PREVIEWING]</color></size>";
                }
            }

            if (specializationSubHeader != null)
            {
                specializationSubHeader.text = hasLockedPath
                    ? $"Active Doctrine: <color=#38C773><b>{weaponState.activeSpecialization}</b></color>. Inspect another path to switch doctrines, or Reset Path (historical mastery achievements remain preserved)."
                    : "Inspect all 6 nodes below. Committing to a Doctrine activates its 6-tier mastery ladder (you can switch or reset anytime).";
            }

            // Populate all 6 Node Cards for the currently inspected path
            for (int i = 0; i < 6; i++)
            {
                int nodeLv = i + 1;
                var info = EquipmentUpgradeEvaluator.GetNodeInfo(inspectedPath, nodeLv);
                bool isThisPathActive = hasLockedPath && weaponState.activeSpecialization == inspectedPath;
                bool isUnlocked = isThisPathActive && weaponState.specializationNodeLevel >= nodeLv;
                bool isNextToUnlock = isThisPathActive && weaponState.specializationNodeLevel == nodeLv - 1;
                bool isLockedOtherPath = hasLockedPath && weaponState.activeSpecialization != inspectedPath;

                if (nodeCardBackgrounds[i] != null)
                {
                    if (isUnlocked)
                        nodeCardBackgrounds[i].color = new Color(0.09f, 0.19f, 0.14f, 1f);
                    else if (isNextToUnlock)
                        nodeCardBackgrounds[i].color = new Color(0.16f, 0.15f, 0.10f, 1f);
                    else
                        nodeCardBackgrounds[i].color = ColCardSubtle;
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
                    string stateBadge;
                    if (isUnlocked) stateBadge = "<color=#38C773><b>[UNLOCKED]</b></color>";
                    else if (isNextToUnlock) stateBadge = "<color=#F5AE2E><b>[> NEXT NODE]</b></color>";
                    else if (isLockedOtherPath) stateBadge = "<color=#666E7A>[PATH LOCKED]</color>";
                    else stateBadge = "<color=#8A94A6>[PREVIEW]</color>";

                    string reqText = $"{info.GoldCost:N0}G";
                    if (!string.IsNullOrEmpty(info.RequiredMaterialId) && info.RequiredMaterialCount > 0)
                    {
                        var matItem = db?.GetItem(info.RequiredMaterialId);
                        string matName = matItem != null ? matItem.itemName : info.RequiredMaterialId;
                        int owned = CountMaterial(info.RequiredMaterialId);
                        string matCol = owned >= info.RequiredMaterialCount ? "#38C773" : "#FF8A80";
                        reqText += $" + <color={matCol}>{owned}/{info.RequiredMaterialCount} {matName}</color>";
                    }
                    if (info.IsUltimate && info.RequiredBossKills > 0)
                    {
                        int kills = weaponState.totalBossesDefeated;
                        string killCol = kills >= info.RequiredBossKills ? "#38C773" : "#FF8A80";
                        reqText += $" + <color={killCol}>{kills}/{info.RequiredBossKills} Bosses</color>";
                    }

                    nodeCardTexts[i].text =
                        $"<b>{info.Title}</b>   {stateBadge}\n" +
                        $"<color=#4FC3F7>{info.EffectSummary}</color> — <color=#B0B8C4>{info.Description}</color>\n" +
                        $"<size=11><color=#8A94A6>REQ:</color> {reqText}</size>";
                }
            }

            // Bottom Action Bar: Commit Path vs Advance Active Node
            bool hasWeapon = weaponState != null && weaponState.HasDummySword(playerInventory);
            if (commitPathButton != null)
            {
                commitPathButton.gameObject.SetActive(!hasLockedPath);
                if (!hasLockedPath && commitPathButtonText != null)
                {
                    if (!hasWeapon)
                    {
                        commitPathButton.interactable = false;
                        commitPathButton.GetComponent<Image>().color = ColBtnDisabled;
                        commitPathButtonText.text = "WEAPON REQUIRED IN BAG OR SLOT TO COMMIT DOCTRINE";
                    }
                    else
                    {
                        var node1 = EquipmentUpgradeEvaluator.GetNodeInfo(inspectedPath, 1);
                        var node1Mat = !string.IsNullOrEmpty(node1.RequiredMaterialId) ? db?.GetItem(node1.RequiredMaterialId) : null;
                        int matCount = CountMaterial(node1.RequiredMaterialId);
                        bool hasMat = node1.RequiredMaterialCount == 0 || matCount >= node1.RequiredMaterialCount;
                        bool hasGold = currentGold >= node1.GoldCost;
                        string matName = node1Mat != null ? node1Mat.itemName : (!string.IsNullOrEmpty(node1.RequiredMaterialId) ? node1.RequiredMaterialId : "Materials");

                        if (!hasMat)
                        {
                            commitPathButton.interactable = false;
                            commitPathButton.GetComponent<Image>().color = ColBtnDisabled;
                            commitPathButtonText.text = $"REQUIRES {node1.RequiredMaterialCount}x {matName.ToUpper()} ({matCount}/{node1.RequiredMaterialCount}) TO COMMIT DOCTRINE";
                        }
                        else if (!hasGold)
                        {
                            commitPathButton.interactable = false;
                            commitPathButton.GetComponent<Image>().color = ColBtnDisabled;
                            commitPathButtonText.text = $"REQUIRES {node1.GoldCost:N0} GOLD (HAVE {currentGold:N0} G) TO COMMIT DOCTRINE";
                        }
                        else
                        {
                            commitPathButton.interactable = true;
                            commitPathButton.GetComponent<Image>().color = ColBtnPrimary;
                            commitPathButtonText.text = $"* COMMIT TO {GetPathDisplayName(inspectedPath)} & UNLOCK NODE 1 ({node1.GoldCost:N0} GOLD + {node1.RequiredMaterialCount}x {matName})";
                        }
                    }
                }
            }

            if (advanceSpecButton != null)
            {
                bool showAdvance = hasLockedPath && inspectedPath == weaponState.activeSpecialization;
                advanceSpecButton.gameObject.SetActive(showAdvance);
                if (showAdvance && advanceSpecButtonText != null)
                {
                    if (!hasWeapon)
                    {
                        advanceSpecButtonText.text = "WEAPON REQUIRED IN BAG OR SLOT TO ADVANCE DOCTRINE";
                        advanceSpecButton.interactable = false;
                        advanceSpecButton.GetComponent<Image>().color = ColBtnDisabled;
                    }
                    else if (weaponState.specializationNodeLevel >= EquipmentUpgradeEvaluator.MaxSpecializationNodeLevel)
                    {
                        advanceSpecButtonText.text = "[OK] ULTIMATE DOCTRINE MASTERED (6 / 6 NODES UNLOCKED)";
                        advanceSpecButton.interactable = false;
                        advanceSpecButton.GetComponent<Image>().color = ColBtnDisabled;
                    }
                    else
                    {
                        int nextLevel = weaponState.specializationNodeLevel + 1;
                        var node = EquipmentUpgradeEvaluator.GetNodeInfo(weaponState.activeSpecialization, nextLevel);

                        var mat = !string.IsNullOrEmpty(node.RequiredMaterialId) ? db?.GetItem(node.RequiredMaterialId) : null;
                        int matCount = CountMaterial(node.RequiredMaterialId);
                        bool hasMat = node.RequiredMaterialCount == 0 || matCount >= node.RequiredMaterialCount;
                        bool hasGold = currentGold >= node.GoldCost;
                        bool hasKills = !node.IsUltimate || weaponState.totalBossesDefeated >= node.RequiredBossKills;
                        bool canUnlock = hasGold && hasMat && hasKills;

                        string costDesc = $"{node.GoldCost:N0}G";
                        if (node.RequiredMaterialCount > 0)
                        {
                            string mName = mat != null ? mat.itemName : node.RequiredMaterialId;
                            costDesc += $" + {mName} [{matCount}/{node.RequiredMaterialCount}]";
                        }
                        if (node.IsUltimate)
                        {
                            costDesc += $" + Boss Kills [{weaponState.totalBossesDefeated}/{node.RequiredBossKills}]";
                        }

                        advanceSpecButtonText.text = canUnlock
                            ? $"[+] UNLOCK {node.Title.ToUpper()}   [{costDesc}]"
                            : $"LOCKED: {node.Title.ToUpper()}   [{costDesc}]";
                        advanceSpecButton.interactable = canUnlock;
                        advanceSpecButton.GetComponent<Image>().color = canUnlock ? ColBtnPrimary : ColBtnDisabled;
                    }
                }
            }

            if (switchSpecButton != null)
            {
                bool showSwitch = hasLockedPath && inspectedPath != weaponState.activeSpecialization;
                switchSpecButton.gameObject.SetActive(showSwitch);
                if (showSwitch && switchSpecButtonText != null)
                {
                    if (!hasWeapon)
                    {
                        switchSpecButton.interactable = false;
                        switchSpecButton.GetComponent<Image>().color = ColBtnDisabled;
                        switchSpecButtonText.color = ColTextPrimary;
                        switchSpecButtonText.text = "WEAPON REQUIRED TO SWITCH DOCTRINE";
                    }
                    else
                    {
                        var node1 = EquipmentUpgradeEvaluator.GetNodeInfo(inspectedPath, 1);
                        var node1Mat = !string.IsNullOrEmpty(node1.RequiredMaterialId) ? db?.GetItem(node1.RequiredMaterialId) : null;
                        int matCount = CountMaterial(node1.RequiredMaterialId);
                        bool hasMat = node1.RequiredMaterialCount == 0 || matCount >= node1.RequiredMaterialCount;
                        bool hasGold = currentGold >= node1.GoldCost;
                        bool canSwitch = hasMat && hasGold;
                        string matName = node1Mat != null ? node1Mat.itemName : (!string.IsNullOrEmpty(node1.RequiredMaterialId) ? node1.RequiredMaterialId : "Materials");

                        switchSpecButton.interactable = canSwitch;
                        switchSpecButton.GetComponent<Image>().color = canSwitch ? ColAccentAmber : ColBtnDisabled;
                        switchSpecButtonText.color = canSwitch ? Color.black : ColTextPrimary;
                        switchSpecButtonText.text = canSwitch
                            ? $"<-> SWITCH TO {inspectedPath.ToString().ToUpper()} ({node1.GoldCost:N0}G + {node1.RequiredMaterialCount}x {matName})"
                            : $"SWITCH LOCKED: NEED {node1.GoldCost:N0}G + {matCount}/{node1.RequiredMaterialCount} {matName.ToUpper()}";
                    }
                }
            }

            if (resetSpecButton != null)
            {
                resetSpecButton.gameObject.SetActive(hasLockedPath);
                resetSpecButton.interactable = hasLockedPath;
                if (resetSpecButtonText != null)
                {
                    resetSpecButtonText.text = "RESET PATH";
                }
            }
        }

        private void UpdatePathSelectorTab(Button btn, TextMeshProUGUI txt, SpecializationPath path, string title, string subtitle, Color pathAccent)
        {
            if (btn == null || txt == null) return;
            bool isInspected = inspectedPath == path;
            bool isCommitted = weaponState != null && weaponState.activeSpecialization == path;

            if (btn.TryGetComponent<Image>(out var bg))
            {
                bg.color = isInspected ? new Color(pathAccent.r * 0.28f, pathAccent.g * 0.28f, pathAccent.b * 0.28f, 1f) : ColTabInactive;
            }

            string lockTag = isCommitted ? " <color=#38C773>[ACTIVE]</color>" : "";
            txt.text = $"<b>{title}</b>{lockTag}\n<size=11><color=#B0B8C4>{subtitle}</color></size>";
        }

        private static string GetPathDisplayName(SpecializationPath path) => path switch
        {
            SpecializationPath.SweetPotato => "THE WAY OF SWEET POTATO",
            SpecializationPath.Taro => "HARDEN MIND OF TARO",
            SpecializationPath.Corn => "DEADLY ACCURACY OF CORN",
            _ => "UNSELECTED"
        };

        private void RefreshArmorTab(int currentGold)
        {
            if (armorState == null) return;

            int curLv = armorState.armorLevel;
            bool isMax = curLv >= EquipmentUpgradeEvaluator.MaxArmorLevel;
            int nextLv = Mathf.Min(EquipmentUpgradeEvaluator.MaxArmorLevel, curLv + 1);

            if (armorPipBarText != null)
            {
                armorPipBarText.text = $"{BuildPipBar(curLv, EquipmentUpgradeEvaluator.MaxArmorLevel, "#3DD5F3")}  <b>LV. {curLv:00} / {EquipmentUpgradeEvaluator.MaxArmorLevel:00}</b>";
            }

            if (armorStatsText != null)
            {
                var snap = armorState.GetAggregatedArmorStats();
                float curMit = armorState.DamageMitigationRatio * 100f;
                float nextMit = EquipmentUpgradeEvaluator.GetArmorMitigationRatio(nextLv) * 100f;
                bool hasGear = snap.EquippedArmorPieceCount > 0;

                float curTotalDr = EquipmentUpgradeEvaluator.EvaluateCombinedMitigationRatio(snap.BonusDefense, curLv, hasGear) * 100f;
                float nextTotalDr = EquipmentUpgradeEvaluator.EvaluateCombinedMitigationRatio(snap.BonusDefense, nextLv, hasGear) * 100f;
                int ehp = Mathf.RoundToInt(EquipmentUpgradeEvaluator.CalculateEffectiveHP(100 + snap.BonusHealth, snap.TotalMitigationRatio));

                string mitDelta = isMax
                    ? $"<b>{curMit:F0}%</b> <color=#38C773>(MAX PLATING)</color>"
                    : $"<b>{curMit:F0}%</b> <color=#8A94A6>-></color> <color=#3DD5F3><b>{nextMit:F0}%</b></color>";

                string effectiveLine = hasGear
                    ? $"<color=#38C773>EQUIPPED ({snap.EquippedArmorPieceCount}/5):</color> +{snap.BonusHealth} HP | +{snap.BonusDefense} DEF | Total DR: <b>{curTotalDr:0.0}%</b> -> <color=#3DD5F3><b>{nextTotalDr:0.0}%</b></color> | EHP: <b>{ehp}</b>"
                    : "<color=#FF8A80>NO ARMOR EQUIPPED:</color> Plating & Gear Defense stay inactive (0% DR) until you equip at least 1 piece.";

                armorStatsText.text =
                    $"<size=17><b>Reinforced Homestead Plating</b></size>\n" +
                    $"<color=#8A94A6>PLATING BONUS:</color> {mitDelta}   <color=#8A94A6>(MAX CAP: 32% AT LV.10)</color>\n" +
                    $"{effectiveLine}";
            }

            bool hasArmor = armorState.HasAnyArmorPiece(playerInventory);
            if (upgradeArmorButton != null && upgradeArmorButtonText != null)
            {
                if (isMax)
                {
                    upgradeArmorButtonText.text = "[OK] MAXIMUM ARMOR PLATING REACHED (LV. 10)";
                    upgradeArmorButton.interactable = false;
                    upgradeArmorButton.GetComponent<Image>().color = ColBtnDisabled;
                }
                else if (!hasArmor)
                {
                    upgradeArmorButtonText.text = "ARMOR REQUIRED IN BAG OR SLOT (CRAFT OR BUY FIRST)";
                    upgradeArmorButton.interactable = false;
                    upgradeArmorButton.GetComponent<Image>().color = ColBtnDisabled;
                }
                else
                {
                    int cost = armorState.GetNextUpgradeCost();
                    bool canAfford = currentGold >= cost;
                    upgradeArmorButtonText.text = canAfford
                        ? $"[+] REINFORCE ARMOR PLATING TO LV. {nextLv}   [{cost:N0} GOLD]"
                        : $"LOCKED: REINFORCE TO LV. {nextLv} [{cost:N0} G] — <color=#FF8A80>NEED {cost - currentGold:N0} MORE GOLD</color>";
                    upgradeArmorButton.interactable = canAfford;
                    upgradeArmorButton.GetComponent<Image>().color = canAfford ? ColBtnPrimary : ColBtnDisabled;
                }
            }

            // Set Bonus Synergy Telemetry Card
            if (setSynergyMatrixText != null)
            {
                var setBonus = armorState.GetCurrentSetBonus("Sweet Potato");
                int pcs = setBonus.EquippedPieceCount;

                string c2 = pcs >= 2 ? "#38C773" : "#666E7A";
                string c4 = pcs >= 4 ? "#38C773" : "#666E7A";
                string c5 = pcs >= 5 ? "#38C773" : "#666E7A";

                setSynergyMatrixText.text =
                    $"<b>SWEET POTATO COMBAT SET SYNERGY</b>   <color=#F5AE2E>[{pcs} / 5 EQUIPPED]</color>\n\n" +
                    $"<color={c2}>• <b>[2-PIECE BONUS]</b>  +10% Weapon Attack Speed {(pcs >= 2 ? "(ACTIVE)" : "(LOCKED)")}</color>\n" +
                    $"<color={c4}>• <b>[4-PIECE BONUS]</b>  +15% Phantom Dodge Counter Damage for 3.0s {(pcs >= 4 ? "(ACTIVE)" : "(LOCKED)")}</color>\n" +
                    $"<color={c5}>• <b>[5-PIECE CAPSTONE]</b>  Shadow Dash Cooldown Reset on Monster Kill {(pcs >= 5 ? "(ACTIVE)" : "(LOCKED)")}</color>\n\n" +
                    $"<size=11><color=#8A94A6>TIP: Click 'EQUIP NOW' on any crafted piece on the right, or drag & drop in Tab Character Sheet.</color></size>";
            }

            // Refresh 5 Blueprint Cards on the Right Pane
            int ownedRoots = CountMaterial("mat_mutated_root");
            for (int i = 0; i < setBlueprints.Length; i++)
            {
                var bp = setBlueprints[i];
                bool owned = OwnsItemInBagOrEquipped(bp.ItemId, out bool isEquipped);
                bool canAfford = currentGold >= bp.GoldCost && ownedRoots >= bp.MatCount;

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
                    string rootColor = ownedRoots >= bp.MatCount ? "#38C773" : "#FF8A80";
                    bp.CardText.text =
                        $"<color=#8A94A6>[{bp.SlotLabel}]</color>  <b>{bp.DisplayName}</b>\n" +
                        $"<color=#B0B8C4>{bp.StatDesc}</color>\n" +
                        $"<size=11><color=#FFD54F>{bp.GoldCost:N0} Gold</color> + <color={rootColor}>{ownedRoots}/{bp.MatCount} Mutated Roots</color></size>";
                }

                if (bp.ActionButton != null && bp.ActionButtonText != null)
                {
                    if (isEquipped)
                    {
                        bp.ActionButton.interactable = false;
                        bp.ActionButton.GetComponent<Image>().color = ColBtnDisabled;
                        bp.ActionButtonText.text = "[OK] EQUIPPED IN SLOT";
                    }
                    else if (owned)
                    {
                        bp.ActionButton.interactable = true;
                        bp.ActionButton.GetComponent<Image>().color = ColAccentCyan;
                        bp.ActionButtonText.color = Color.black;
                        bp.ActionButtonText.text = "<b>EQUIP TO SLOT NOW</b>";
                    }
                    else
                    {
                        bp.ActionButton.interactable = canAfford;
                        bp.ActionButton.GetComponent<Image>().color = canAfford ? ColBtnPrimary : ColBtnDisabled;
                        bp.ActionButtonText.color = Color.white;
                        bp.ActionButtonText.text = canAfford ? "<b>CRAFT & EQUIP</b>" : "INSUFFICIENT MATS";
                    }
                }
            }
        }

        private void RefreshFarmlandTab(int currentGold)
        {
            var mgr = FeaturesFarming.FarmlandExpansionManager.Instance;
            int unlocked = mgr != null ? mgr.UnlockedPlotCount : 6;
            bool isMax = unlocked >= FeaturesFarming.FarmlandExpansionManager.MaxPlotCount;
            int nextCount = Mathf.Min(FeaturesFarming.FarmlandExpansionManager.MaxPlotCount, unlocked + FeaturesFarming.FarmlandExpansionManager.PlotsPerExpansion);
            int cost = mgr != null ? mgr.NextExpansionCost : EquipmentUpgradeEvaluator.GetLandExpansionCost(unlocked);
            bool canAfford = !isMax && cost > 0 && currentGold >= cost;
            bool harvestMoon = mgr != null && mgr.IsHarvestMoonActiveToday;

            if (farmlandStatusBannerText != null)
            {
                string hmBadge = harvestMoon ? "  <color=#FFD54F>[HARVEST MOON +25% GROWTH]</color>" : "";
                farmlandStatusBannerText.text =
                    $"<size=17><color=#38C773><b>HOMESTEAD & LAND DEEDS</b></color></size>{hmBadge}\n" +
                    $"<color=#B0B8C4>Active Plots: <b>{unlocked} / 16</b></color>\n\n" +
                    $"<color=#8A94A6>NEXT DEED:</color> {(isMax ? "Max Capacity" : $"+2 Plots ({unlocked} -> {nextCount})")}\n" +
                    $"<color=#8A94A6>DEED COST:</color> {(isMax ? "—" : $"<color=#FFD54F><b>{cost:N0} G</b></color>")}";
            }

            if (farmlandTelemetryText != null)
            {
                string pips = BuildPipBar(unlocked, FeaturesFarming.FarmlandExpansionManager.MaxPlotCount, "#38C773");
                farmlandTelemetryText.text =
                    $"<b>ARABLE CAPACITY</b>  {pips}  <b>{unlocked}/16</b>\n" +
                    $"<size=12><color=#8A94A6>Progressive Deed Curve: 8k / 20k / 45k / 85k / 140k G</color></size>";
            }

            if (expandFarmlandButton != null && expandFarmlandButtonText != null)
            {
                if (isMax)
                {
                    expandFarmlandButtonText.text = "[OK] MAX FARMLAND (16 / 16)";
                    expandFarmlandButton.interactable = false;
                    expandFarmlandButton.GetComponent<Image>().color = ColBtnDisabled;
                }
                else
                {
                    expandFarmlandButtonText.text = canAfford
                        ? $"[+] BUY LAND DEED (+2 PLOTS) [{cost:N0} G]"
                        : $"LAND DEED [{cost:N0} G] (NEED {cost - currentGold:N0} G)";
                    expandFarmlandButton.interactable = canAfford;
                    expandFarmlandButton.GetComponent<Image>().color = canAfford ? ColBtnPrimary : ColBtnDisabled;
                }
            }

            RefreshLogisticsCards(currentGold);
        }

        private void RefreshLogisticsCards(int currentGold)
        {
            var sink = ResolveKitchenSink();
            var stove = ResolveKitchenStove();
            var bottle = FeaturesKitchen.PlayerWaterBottle.Instance;
            var waterer = FeaturesFarming.PlantWaterer.Instance;
            var expansionMgr = FeaturesFarming.FarmlandExpansionManager.Instance;

            int sinkLv = sink != null ? sink.SinkLevel : 1;
            int stoveLv = stove != null ? stove.StoveLevel : 1;
            int bottleLv = bottle != null ? bottle.BottleLevel : 1;
            int watererLv = waterer != null ? waterer.WatererLevel : 1;
            int hoeLv = expansionMgr != null ? expansionMgr.HoeLevel : 1;

            BindLogisticsRow(0, "KITCHEN SINK (Batch Wash)", sinkLv, EquipmentUpgradeEvaluator.MaxKitchenSinkLevel,
                $"{EquipmentUpgradeEvaluator.GetKitchenSinkBatchSize(sinkLv)} item / {EquipmentUpgradeEvaluator.GetKitchenSinkWashDuration(sinkLv):0.#}s",
                EquipmentUpgradeEvaluator.GetKitchenSinkUpgradeCost(sinkLv), currentGold);

            BindLogisticsRow(1, "KITCHEN STOVE (Speed & Burners)", stoveLv, EquipmentUpgradeEvaluator.MaxKitchenStoveLevel,
                $"{EquipmentUpgradeEvaluator.GetKitchenStoveBurnerCount(stoveLv)} Burners | {Mathf.RoundToInt(EquipmentUpgradeEvaluator.GetKitchenStoveDurationMultiplier(stoveLv) * 100f)}% Time",
                EquipmentUpgradeEvaluator.GetKitchenStoveUpgradeCost(stoveLv), currentGold);

            BindLogisticsRow(2, "BOTTLE OF WATER (Hydration)", bottleLv, EquipmentUpgradeEvaluator.MaxWaterBottleLevel,
                $"{EquipmentUpgradeEvaluator.GetWaterBottleMaxLiters(bottleLv):0}L | {EquipmentUpgradeEvaluator.GetWaterBottleDailyRefills(bottleLv)}x Refill/Day",
                EquipmentUpgradeEvaluator.GetWaterBottleUpgradeCost(bottleLv), currentGold);

            BindLogisticsRow(3, "PLANT WATERER (Irrigation)", watererLv, EquipmentUpgradeEvaluator.MaxPlantWatererLevel,
                $"{EquipmentUpgradeEvaluator.GetPlantWatererMaxLiters(watererLv):0}L | {EquipmentUpgradeEvaluator.GetPlantWatererDailyRefills(watererLv)}x Well/Day",
                EquipmentUpgradeEvaluator.GetPlantWatererUpgradeCost(watererLv), currentGold);

            int hoeGrowthPct = hoeLv * 2;
            int hoeDropPct = hoeLv == 1 ? 1 : (hoeLv == 2 ? 3 : 6);
            BindLogisticsRow(4, "FARMING HOE (Growth & Drops)", hoeLv, EquipmentUpgradeEvaluator.MaxHoeLevel,
                $"+{hoeGrowthPct}% Growth | +{hoeDropPct}% Drops",
                EquipmentUpgradeEvaluator.GetHoeUpgradeCost(hoeLv), currentGold);
        }

        private void BindLogisticsRow(int idx, string title, int lv, int maxLv, string specLine, int cost, int currentGold)
        {
            if (idx < 0 || idx >= 5) return;
            bool isMax = lv >= maxLv;
            if (logisticsCardTexts[idx] != null)
            {
                logisticsCardTexts[idx].text =
                    $"<b>{title}</b>  <color=#FFD54F>Lv.{lv}/{maxLv}</color>\n" +
                    $"<size=12><color=#B0B8C4>{specLine}</color></size>";
            }
            if (logisticsUpgradeButtons[idx] != null && logisticsUpgradeButtonTexts[idx] != null)
            {
                bool canAfford = !isMax && cost > 0 && currentGold >= cost;
                logisticsUpgradeButtons[idx].interactable = canAfford;
                logisticsUpgradeButtons[idx].GetComponent<Image>().color = isMax
                    ? ColBtnDisabled
                    : (canAfford ? ColBtnPrimary : ColBtnDisabled);
                logisticsUpgradeButtonTexts[idx].text = isMax
                    ? "MAX"
                    : (canAfford ? $"UPGRADE ({cost:N0} G)" : $"NEED {cost:N0} G");
            }
        }

        private void OnClickUpgradeLogistics(int idx)
        {
            bool upgraded = false;
            switch (idx)
            {
                case 0:
                    var sink = ResolveKitchenSink();
                    upgraded = sink != null && sink.TryUpgradeSink();
                    break;
                case 1:
                    var stove = ResolveKitchenStove();
                    upgraded = stove != null && stove.TryUpgradeStove();
                    break;
                case 2:
                    var bottle = FeaturesKitchen.PlayerWaterBottle.Instance;
                    upgraded = bottle != null && bottle.TryUpgradeBottle();
                    break;
                case 3:
                    var waterer = FeaturesFarming.PlantWaterer.Instance;
                    upgraded = waterer != null && waterer.TryUpgradeWaterer();
                    break;
                case 4:
                    var expansionMgr = FeaturesFarming.FarmlandExpansionManager.Instance;
                    upgraded = expansionMgr != null && expansionMgr.TryUpgradeHoe();
                    break;
            }
            if (upgraded) RefreshView();
        }

        private void OnClickExpandFarmland()
        {
            var mgr = FeaturesFarming.FarmlandExpansionManager.Instance;
            if (mgr != null && mgr.TryExpand())
            {
                RefreshView();
            }
        }

        private void RefreshOverdriveTab()
        {
            bool isOverdrive = FeaturesCombat.NightBrawlManager.Instance != null &&
                               FeaturesCombat.NightBrawlManager.Instance.IsOverdriveNightActive;

            int totalCatalysts = CountAllMonsterMaterials();

            if (overdriveStatusBannerBg != null)
            {
                overdriveStatusBannerBg.color = isOverdrive
                    ? new Color(0.32f, 0.14f, 0.08f, 1f)
                    : new Color(0.10f, 0.14f, 0.18f, 1f);
            }

            if (overdriveStatusBannerText != null)
            {
                overdriveStatusBannerText.text = isOverdrive
                    ? "<size=18><color=#FFAB40><b>BIO-CATALYST NIGHT OVERDRIVE: ARMED FOR TONIGHT</b></color></size>\n" +
                      "<color=#FFE0B2>Nocturnal Soil Irrigator & Mutagenic Beacon are active. Crops will grow at 50% speed tonight and auto-purify!</color>"
                    : "<size=18><color=#4FC3F7><b>REACTOR STANDBY // STANDARD NIGHT PROTOCOL</b></color></size>\n" +
                      "<color=#B0B8C4>Inject 2x Monster Bio-Materials to supercharge farm irrigation tonight in exchange for heightened monster aggression.</color>";
            }

            if (overdriveTelemetryText != null)
            {
                overdriveTelemetryText.text =
                    "<b>SYSTEMIC IMPACT COMPARISON (STANDARD NIGHT VS. OVERDRIVE NIGHT)</b>\n\n" +
                    "• <color=#8A94A6>NOCTURNAL CROP GROWTH:</color>   0% (Paused at Night)   <color=#8A94A6>-></color>   <color=#38C773><b>50% Daytime Growth Speed All Night</b></color>\n\n" +
                    "• <color=#8A94A6>HARVEST PURIFICATION:</color>    Dirty Crop (Needs Sink) <color=#8A94A6>-></color>   <color=#38C773><b>100% Clean Harvest Automatically</b></color>\n\n" +
                    "• <color=#8A94A6>MONSTER GOLD BOUNTY:</color>     100% Base Gold         <color=#8A94A6>-></color>   <color=#FFD54F><b>125% Gold (+25% Bonus Bounty)</b></color>\n\n" +
                    "• <color=#8A94A6>MATERIAL DROP RATE:</color>      Base Drop Chance       <color=#8A94A6>-></color>   <color=#FFD54F><b>+30% Flat Material Drop Chance</b></color>\n\n" +
                    "• <color=#8A94A6>HAZARD ESCALATION:</color>       100% Monster Speed     <color=#8A94A6>-></color>   <color=#FF8A65><b>115% Monster Move Speed (+15% Threat)</b></color>\n\n" +
                    $"<color=#8A94A6>AVAILABLE MONSTER BIO-MATERIALS IN BAG:</color> <b>{totalCatalysts}</b> <color=#8A94A6>(Requires {FeaturesCombat.Core.PureLogic.NightOverdriveEvaluator.RequiredCatalystMaterialCount})</color>";
            }

            if (armOverdriveButton != null && armOverdriveButtonText != null)
            {
                bool canArm = !isOverdrive && totalCatalysts >= FeaturesCombat.Core.PureLogic.NightOverdriveEvaluator.RequiredCatalystMaterialCount;
                armOverdriveButton.interactable = canArm;
                armOverdriveButton.GetComponent<Image>().color = isOverdrive
                    ? ColBtnDisabled
                    : (canArm ? new Color(0.85f, 0.38f, 0.12f, 1f) : ColBtnDisabled);

                armOverdriveButtonText.text = isOverdrive
                    ? "[OK] BIO-CATALYST NIGHT OVERDRIVE IS ARMED"
                    : (canArm
                        ? $"INJECT 2x MONSTER MATERIALS & ARM NIGHT OVERDRIVE   [{totalCatalysts}/2 AVAILABLE]"
                        : $"LOCKED: NEED 2 MONSTER MATERIALS IN BAG   [{totalCatalysts}/2 AVAILABLE]");
            }
        }

        private int CountAllMonsterMaterials()
        {
            if (playerInventory == null || playerInventory.slots == null) return 0;
            int count = 0;
            for (int i = 0; i < playerInventory.slots.Count; i++)
            {
                var slot = playerInventory.slots[i];
                if (slot != null && !slot.IsEmpty && slot.item != null)
                {
                    if (slot.item.category == ItemCategory.Material ||
                        (slot.item.itemId != null && slot.item.itemId.StartsWith("mat_", StringComparison.OrdinalIgnoreCase)))
                    {
                        count += slot.quantity;
                    }
                }
            }
            return count;
        }

        public void CraftSetPiece(string itemId, int goldCost, string matId, int matCount)
        {
            var wallet = ServiceLocator.Resolve<IWalletService>();
            var db = ResolveItemDatabase();
            var targetItem = db?.GetItem(itemId);
            var reqMat = db?.GetItem(matId);

            if (wallet == null || targetItem == null || reqMat == null || playerInventory == null) return;

            if (!wallet.CanAfford(goldCost) || playerInventory.CountItem(reqMat) < matCount)
            {
                var fct = ServiceLocator.Resolve<IFloatingTextService>();
                fct?.SpawnText(transform.position + Vector3.up * 1.5f, "Insufficient Gold or Materials!", new Color(1f, 0.4f, 0.4f));
                return;
            }

            wallet.SpendGold(goldCost);
            if (goldCost > 0)
            {
                AchievementTelemetryHooks.ReportUpgradeGoldSpent(goldCost);
            }
            playerInventory.RemoveItem(reqMat, matCount);
            int forgeRemainder = playerInventory.AddItemReturningRemainder(targetItem, 1);

            // Auto-equip if the corresponding slot is currently empty or if it's a newly forged piece
            if (armorState != null)
            {
                if (targetItem is EquipmentItemData eqData)
                {
                    if (armorState.GetEquippedItem(eqData.slotType) == null)
                    {
                        if (armorState.EquipItem(eqData.slotType, targetItem, out _))
                        {
                            if (forgeRemainder == 0)
                            {
                                playerInventory.RemoveItem(targetItem, 1);
                            }
                            else
                            {
                                forgeRemainder = 0;
                            }
                        }
                    }
                }
                else if (targetItem.category == ItemCategory.Weapon ||
                         targetItem.itemId == "tool_weapon_root_cleaver" ||
                         targetItem.itemId == "tool_weapon_corn_repeater")
                {
                    if (armorState.GetEquippedItem(EquipmentSlotType.MainWeapon) == null)
                    {
                        if (armorState.EquipItem(EquipmentSlotType.MainWeapon, targetItem, out _))
                        {
                            if (forgeRemainder == 0)
                            {
                                playerInventory.RemoveItem(targetItem, 1);
                            }
                            else
                            {
                                forgeRemainder = 0;
                            }
                        }
                    }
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

            var fctOk = ServiceLocator.Resolve<IFloatingTextService>();
            fctOk?.SpawnText(transform.position + Vector3.up * 1.5f, $"Forged: {targetItem.itemName}!", new Color(0.4f, 1f, 0.5f));

            RefreshView();
        }

        private void OnClickBlueprintAction(int index)
        {
            if (index < 0 || index >= setBlueprints.Length) return;
            var bp = setBlueprints[index];

            bool owned = OwnsItemInBagOrEquipped(bp.ItemId, out bool isEquipped);
            if (isEquipped) return;

            if (owned && armorState != null && playerInventory != null)
            {
                var db = ResolveItemDatabase();
                var item = db?.GetItem(bp.ItemId);
                if (item != null && armorState.EquipItem(bp.SlotType, item, out var prevItem))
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
                var db = ResolveItemDatabase();
                var cleaver = db?.GetItem("tool_weapon_root_cleaver");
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

            var db = ResolveItemDatabase();
            var repeater = db?.GetItem("tool_weapon_corn_repeater");

            if (!owns)
            {
                int shrapnelCount = CountMaterial("mat_kernel_shrapnel");
                string matId = shrapnelCount >= 3 ? "mat_kernel_shrapnel" : "mat_mutated_root";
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
            if (weaponState != null && weaponState.UpgradeBaseLevel(playerInventory))
            {
                RefreshView();
            }
        }

        private void OnClickUpgradeArmor()
        {
            if (armorState != null && armorState.UpgradeArmor())
            {
                RefreshView();
            }
        }

        private void OnClickInspectPath(SpecializationPath path)
        {
            inspectedPath = path;
            RefreshView();
        }

        private void OnClickCommitInspectedPath()
        {
            if (weaponState == null) return;
            if (weaponState.SelectSpecialization(inspectedPath, playerInventory))
            {
                RefreshView();
            }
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

            if (weaponState.UpgradeActiveSpecialization(playerInventory))
            {
                RefreshView();
            }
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

            var node1 = EquipmentUpgradeEvaluator.GetNodeInfo(inspectedPath, 1);
            if (specConfirmTitleText != null)
            {
                specConfirmTitleText.text = $"SWITCH TO {inspectedPath.ToString().ToUpper()} DOCTRINE?";
            }
            if (specConfirmBodyText != null)
            {
                specConfirmBodyText.text =
                    $"Switching from <b>{weaponState.activeSpecialization}</b> resets active node progress to <b>Node 1</b> of <b>{inspectedPath}</b> " +
                    $"and consumes <b>{node1.GoldCost:N0} G</b> + <b>{node1.RequiredMaterialCount}x</b> required materials.\n\n" +
                    "<color=#81C784>Historical mastery & Triple Threat achievement progress remain preserved.</color>";
            }
            if (specConfirmAcceptButton != null && specConfirmAcceptButton.TryGetComponent<Image>(out var acceptBg))
            {
                acceptBg.color = ColAccentAmber;
            }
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
            if (weaponState == null || weaponState.activeSpecialization == SpecializationPath.None)
            {
                return;
            }

            pendingSpecConfirmAction = PendingSpecConfirmAction.Reset;
            pendingSwitchTargetPath = SpecializationPath.None;

            if (specConfirmTitleText != null)
            {
                specConfirmTitleText.text = "RESET ACTIVE DOCTRINE?";
            }
            if (specConfirmBodyText != null)
            {
                specConfirmBodyText.text =
                    $"Resetting <b>{weaponState.activeSpecialization}</b> clears your active specialization node level back to 0 so you can commit to another path.\n\n" +
                    "<color=#81C784>Historical mastery & Triple Threat achievement progress remain preserved.</color>";
            }
            if (specConfirmAcceptButton != null && specConfirmAcceptButton.TryGetComponent<Image>(out var acceptBg))
            {
                acceptBg.color = ColAccentCrimson;
            }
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

            var action = pendingSpecConfirmAction;
            var targetPath = pendingSwitchTargetPath;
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
            if (specConfirmOverlay != null)
            {
                specConfirmOverlay.SetActive(false);
            }
        }

        private void OnClickArmNightOverdrive()
        {
            if (FeaturesCombat.NightBrawlManager.Instance != null &&
                FeaturesCombat.NightBrawlManager.Instance.TryActivateNightOverdrive(playerInventory))
            {
                RefreshView();
            }
            else
            {
                var fct = ServiceLocator.Resolve<IFloatingTextService>();
                fct?.SpawnText(transform.position + Vector3.up * 1.5f, "Need 2 Monster Materials (or Overdrive already active)!", new Color(1f, 0.4f, 0.4f));
            }
        }

        private void InitBlueprintData()
        {
            setBlueprints[0] = new SetBlueprintBinding
            {
                ItemId = "item_burrow_hood",
                SlotLabel = "HELMET",
                DisplayName = "Burrow Hood",
                StatDesc = "Sweet Potato Set (1/5) — Lightweight nocturnal scout hood.",
                GoldCost = 3000,
                MatId = "mat_mutated_root",
                MatCount = 5,
                SlotType = EquipmentSlotType.Helmet
            };
            setBlueprints[1] = new SetBlueprintBinding
            {
                ItemId = "item_swift_root_armor",
                SlotLabel = "ARMOR",
                DisplayName = "Swift Root Armor",
                StatDesc = "Sweet Potato Set (2/5) — Fibrous root-weave cuirass.",
                GoldCost = 6000,
                MatId = "mat_mutated_root",
                MatCount = 10,
                SlotType = EquipmentSlotType.Chest
            };
            setBlueprints[2] = new SetBlueprintBinding
            {
                ItemId = "item_fang_grips",
                SlotLabel = "GLOVES",
                DisplayName = "Fang Grips",
                StatDesc = "Sweet Potato Set (3/5) — Reinforced tuber-fang gauntlets.",
                GoldCost = 4000,
                MatId = "mat_mutated_root",
                MatCount = 6,
                SlotType = EquipmentSlotType.Gloves
            };
            setBlueprints[3] = new SetBlueprintBinding
            {
                ItemId = "item_underground_striders",
                SlotLabel = "BOOTS",
                DisplayName = "Underground Striders",
                StatDesc = "Sweet Potato Set (4/5) — High-traction burrower greaves.",
                GoldCost = 4000,
                MatId = "mat_mutated_root",
                MatCount = 6,
                SlotType = EquipmentSlotType.Boots
            };
            setBlueprints[4] = new SetBlueprintBinding
            {
                ItemId = "item_sweet_potato_heart",
                SlotLabel = "ACCESSORY",
                DisplayName = "Sweet Potato Heart",
                StatDesc = "Sweet Potato Set (5/5) — Mutagenic core talisman.",
                GoldCost = 8000,
                MatId = "mat_mutated_root",
                MatCount = 8,
                SlotType = EquipmentSlotType.Necklace
            };
        }

    }
}
