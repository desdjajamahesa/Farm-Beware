using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using FarmBeware.Core.Runtime;
using FeaturesEconomy;
using FeaturesFarming;
using FeaturesKitchen;
using FeaturesTime;
using FeaturesWardrobe;
using FeaturesWorkbench;
using FeaturesWorkbench.Core;
using FeaturesCombat;

namespace Player
{
    /// <summary>
    /// Development-only QA Test Toolkit for MainScene (Toggle: \).
    /// Provides 1-click access to test all MVP systems: starter gear, weapons & specializations,
    /// full armor sets (Sweet Potato / Taro / Corn) & plating, wardrobe outfits & hat toggle,
    /// crops/seeds, cooking foods, materials, gold, and day/night/wave jumping.
    /// Zero overhead when closed and stripped in non-development builds.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MVPQATestToolkit : MonoBehaviour
    {
        private enum QATab
        {
            GearAndWeapon = 0,
            Armor = 1,
            Cloth = 2,
            FarmAndWorld = 3
        }

        [Header("QA Toolkit")]
        [SerializeField] private bool isOpen = false;
        [SerializeField] private Rect windowRect = new Rect(20f, 70f, 410f, 540f);

        private QATab _activeTab = QATab.GearAndWeapon;
        private Vector2 _scrollPos;
        private ItemDatabase _cachedDb;
        private OutfitData[] _cachedOutfits;
        private string _lastStatus = "Ready. Press \\ to toggle QA Toolkit.";

        private static readonly string[] TabLabels = { "Gear & Wpn", "Armor", "Cloth", "Farm & World" };

        private static MVPQATestToolkit _instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _instance = null;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoAttach()
        {
            if (_instance != null) return;
            var existing = FindFirstObjectByType<MVPQATestToolkit>(FindObjectsInactive.Include);
            if (existing != null)
            {
                _instance = existing;
                DontDestroyOnLoad(existing.gameObject);
                return;
            }

            var go = new GameObject("MVPQATestToolkit");
            _instance = go.AddComponent<MVPQATestToolkit>();
            DontDestroyOnLoad(go);
        }
#endif

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
        }

        private void Update()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (!SceneNames.IsGameplayScene(SceneManager.GetActiveScene().name))
            {
                if (isOpen) isOpen = false;
                return;
            }

            if (Keyboard.current != null &&
                (Keyboard.current.backslashKey.wasPressedThisFrame || Keyboard.current.f9Key.wasPressedThisFrame))
            {
                isOpen = !isOpen;
                if (isOpen)
                {
                    Cursor.visible = true;
                    Cursor.lockState = CursorLockMode.None;
                }
            }
#endif
        }

        private void OnGUI()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (!isOpen || !Application.isPlaying) return;
            if (!SceneNames.IsGameplayScene(SceneManager.GetActiveScene().name)) return;
            windowRect = GUI.Window(9091, windowRect, DrawWindow, "[\\ / F9] MVP QA Test Toolkit");
#endif
        }

        private void DrawWindow(int id)
        {
            GUILayout.BeginVertical();

            _activeTab = (QATab)GUILayout.Toolbar((int)_activeTab, TabLabels);
            GUILayout.Space(4f);

            _scrollPos = GUILayout.BeginScrollView(_scrollPos, GUILayout.ExpandHeight(true));
            switch (_activeTab)
            {
                case QATab.GearAndWeapon:
                    DrawGearAndWeaponTab();
                    break;
                case QATab.Armor:
                    DrawArmorTab();
                    break;
                case QATab.Cloth:
                    DrawClothTab();
                    break;
                case QATab.FarmAndWorld:
                    DrawFarmAndWorldTab();
                    break;
            }
            GUILayout.EndScrollView();

            GUILayout.Space(4f);
            GUILayout.Label($"Status: {_lastStatus}");

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Close [\\]")) isOpen = false;
            GUILayout.EndHorizontal();

            GUILayout.EndVertical();
            GUI.DragWindow(new Rect(0f, 0f, 10000f, 24f));
        }

        private void DrawGearAndWeaponTab()
        {
            GUILayout.Label("<b>Starter Farming Gear & Tools</b>");
            if (GUILayout.Button("Give Starter Kit (Hoe, Waterer, Bottle, 3x Seeds)"))
            {
                GiveItem("tool_hoe", 1);
                GiveItem("tool_plant_waterer", 1);
                GiveItem("food_bottle_water", 1);
                GiveItem("seed_sweet_potato", 3);
                GiveItem("seed_taro", 3);
                GiveItem("seed_corn", 3);
                _lastStatus = "Granted farming tools, bottle & all 3 seed types.";
            }

            GUILayout.Space(6f);
            GUILayout.Label("<b>Weapons</b>");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Give & Equip Root Cleaver"))
            {
                GiveAndEquipWeapon("tool_weapon_root_cleaver");
            }
            if (GUILayout.Button("Give & Equip Corn Repeater"))
            {
                GiveAndEquipWeapon("tool_weapon_corn_repeater");
            }
            GUILayout.EndHorizontal();

            var wpn = PlayerWeaponUpgradeState.Instance;
            int curWpnLv = wpn != null ? wpn.weaponLevel : 1;
            string curSpec = wpn != null ? $"{wpn.activeSpecialization} (Node {wpn.specializationNodeLevel})" : "N/A";
            GUILayout.Label($"Weapon Level: {curWpnLv}/10 | Spec: {curSpec}");

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Wpn Lv 1")) SetWeaponLevel(1);
            if (GUILayout.Button("Wpn Lv 5")) SetWeaponLevel(5);
            if (GUILayout.Button("Wpn Lv 10")) SetWeaponLevel(10);
            GUILayout.EndHorizontal();

            GUILayout.Space(4f);
            GUILayout.Label("<b>Weapon Specialization Path (Max Node 6)</b>");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("None")) SetWeaponSpec(SpecializationPath.None, 0);
            if (GUILayout.Button("Sweet Potato")) SetWeaponSpec(SpecializationPath.SweetPotato, 6);
            if (GUILayout.Button("Taro")) SetWeaponSpec(SpecializationPath.Taro, 6);
            if (GUILayout.Button("Corn")) SetWeaponSpec(SpecializationPath.Corn, 6);
            GUILayout.EndHorizontal();
        }

        private void DrawArmorTab()
        {
            var armor = ResolveArmorState();
            int curArmorLv = armor != null ? armor.armorLevel : 1;
            int pieces = armor != null ? armor.GetAggregatedArmorStats().EquippedArmorPieceCount : 0;
            GUILayout.Label($"<b>Armor Plating Lv: {curArmorLv}/10 | Equipped Pieces: {pieces}/5</b>");

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Plating Lv 1")) SetArmorLevel(1);
            if (GUILayout.Button("Plating Lv 5")) SetArmorLevel(5);
            if (GUILayout.Button("Plating Lv 10")) SetArmorLevel(10);
            GUILayout.EndHorizontal();

            GUILayout.Space(6f);
            GUILayout.Label("<b>Equip Full Armor Sets</b>");
            if (GUILayout.Button("Equip Sweet Potato Set (Assassin/Mobility)"))
            {
                EquipArmorSet("item_burrow_hood", "item_swift_root_armor", "item_fang_grips", "item_underground_striders", "item_sweet_potato_heart");
                _lastStatus = "Equipped full 5-piece Sweet Potato Armor Set.";
            }
            if (GUILayout.Button("Equip Taro Set (Tank/Defense)"))
            {
                EquipArmorSet("item_taro_horn_helm", "item_colossus_bark_plate", "item_iron_root_gauntlets", "item_earthshaker_greaves", "item_heartroot_talisman");
                _lastStatus = "Equipped full 5-piece Taro Armor Set.";
            }
            if (GUILayout.Button("Equip Corn Set (Ranged/Crit)"))
            {
                EquipArmorSet("item_ranger_sight_visor", "item_golden_husk_coat", "item_kernel_trigger_bracers", "item_stalker_tread_boots", "item_golden_cob_emblem");
                _lastStatus = "Equipped full 5-piece Corn Armor Set.";
            }
            if (GUILayout.Button("Unequip All Armor (Naked Test)"))
            {
                if (armor != null)
                {
                    armor.ClearAllEquippedItems();
                    _lastStatus = "Unequipped all armor & weapon slots.";
                }
            }
        }

        private void DrawClothTab()
        {
            var outfitMgr = PlayerOutfit.Instance;
            if (outfitMgr == null)
            {
                GUILayout.Label("PlayerOutfit.Instance not found in scene.");
                return;
            }

            string currentName = outfitMgr.CurrentOutfit != null ? outfitMgr.CurrentOutfit.outfitName : "None";
            GUILayout.Label($"<b>Current Outfit:</b> {currentName}");
            GUILayout.Label($"<b>Straw Hat Equipped:</b> {(outfitMgr.isHatEquipped ? "YES (+5% Crop Growth)" : "NO (+0%)")}");

            if (GUILayout.Button(outfitMgr.isHatEquipped ? "Unequip Hat (Test Base Crop Timer)" : "Equip Hat (+5% Crop Growth)"))
            {
                outfitMgr.SetHatEquipped(!outfitMgr.isHatEquipped);
                _lastStatus = $"Hat equipped = {outfitMgr.isHatEquipped}";
            }

            if (GUILayout.Button("Unlock All Outfits in Wardrobe"))
            {
                EnsureOutfitsCached();
                if (_cachedOutfits != null)
                {
                    for (int i = 0; i < _cachedOutfits.Length; i++)
                    {
                        if (_cachedOutfits[i] != null && !outfitMgr.unlockedOutfits.Contains(_cachedOutfits[i]))
                        {
                            outfitMgr.unlockedOutfits.Add(_cachedOutfits[i]);
                        }
                    }
                    _lastStatus = $"Unlocked {outfitMgr.unlockedOutfits.Count} outfits.";
                }
            }

            GUILayout.Space(6f);
            GUILayout.Label("<b>Quick-Equip Outfit</b>");
            EnsureOutfitsCached();
            if (_cachedOutfits != null)
            {
                for (int i = 0; i < _cachedOutfits.Length; i++)
                {
                    var o = _cachedOutfits[i];
                    if (o == null) continue;
                    string label = string.IsNullOrEmpty(o.outfitName) ? o.name : o.outfitName;
                    if (GUILayout.Button(label))
                    {
                        outfitMgr.EquipOutfit(o);
                        _lastStatus = $"Equipped outfit: {label}";
                    }
                }
            }
        }

        private void DrawFarmAndWorldTab()
        {
            GUILayout.Label("<b>Economy & Materials</b>");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("+10,000 G")) AddGold(10000);
            if (GUILayout.Button("+100,000 G")) AddGold(100000);
            GUILayout.EndHorizontal();

            if (GUILayout.Button("Give All Upgrade Materials (x10 Each)"))
            {
                GiveItem("mat_mutated_root", 10);
                GiveItem("mat_hardened_root", 10);
                GiveItem("mat_kernel_shrapnel", 10);
                GiveItem("mat_cyclops_eye", 10);
                GiveItem("mat_colossus_core", 10);
                GiveItem("mat_cob_core", 10);
                _lastStatus = "Granted 10x of all normal & boss upgrade materials.";
            }

            if (GUILayout.Button("Give Sample Cooked Foods & Crops"))
            {
                GiveItem("crop_sweet_potato", 10);
                GiveItem("crop_taro", 10);
                GiveItem("crop_corn", 10);
                GiveItem("food_roasted_sweet_potato", 3);
                GiveItem("food_taro_coconut_stew", 3);
                GiveItem("food_sweet_potato_feast", 3);
                _lastStatus = "Granted clean crops & cooked battle/recovery dishes.";
            }

            GUILayout.Space(6f);
            GUILayout.Label("<b>Farming & Water</b>");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Force All Crops Ready"))
            {
                var tiles = FindObjectsByType<FarmlandTile>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                int count = 0;
                foreach (var t in tiles)
                {
                    if (t != null && t.PlantedSeed != null)
                    {
                        t.ForceInstantHarvestReady();
                        count++;
                    }
                }
                _lastStatus = $"Forced {count} planted crops to ReadyToHarvest.";
            }
            if (GUILayout.Button("Refill Water (100%)"))
            {
                if (PlantWaterer.Instance != null) PlantWaterer.Instance.RefillWater(PlantWaterer.Instance.MaxWater);
                if (PlayerWaterBottle.Instance != null) PlayerWaterBottle.Instance.RefillWater(PlayerWaterBottle.Instance.MaxWater);
                _lastStatus = "Refilled Plant Waterer & Water Bottle.";
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(6f);
            GUILayout.Label("<b>Time, Vitals & Combat</b>");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Day 1")) JumpToDay(1, 6.5f);
            if (GUILayout.Button("Day 40")) JumpToDay(40, 6.5f);
            if (GUILayout.Button("Day 70")) JumpToDay(70, 6.5f);
            if (GUILayout.Button("Day 100")) JumpToDay(100, 6.5f);
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Jump Dusk (16:00)"))
            {
                if (DayNightTimeManager.Instance != null) DayNightTimeManager.Instance.SetTime(16.0f);
                _lastStatus = "Time set to 16:00 (Dusk Bell).";
            }
            if (GUILayout.Button("Start Night Brawl"))
            {
                if (TimeManager.Instance != null) TimeManager.Instance.StartNightPhase();
                _lastStatus = "Triggered Night Brawl phase.";
            }
            GUILayout.EndHorizontal();

            if (GUILayout.Button("Restore Full HP / Stamina / Hunger / Thirst"))
            {
                var player = ResolvePlayer();
                var stats = player != null ? player.GetComponent<PlayerStats>() : null;
                if (stats == null) stats = FindFirstObjectByType<PlayerStats>();
                if (stats != null)
                {
                    stats.RestoreStats(stats.maxHealth, stats.maxStamina, stats.maxHunger, stats.maxThirst);
                    _lastStatus = "Restored full player vitals.";
                }
            }
        }

        private static GameObject ResolvePlayer()
        {
            var player = GameObject.FindWithTag("Player");
            if (player != null) return player;
            var pc = FindFirstObjectByType<PlayerControl>();
            return pc != null ? pc.gameObject : null;
        }

        private ItemDatabase GetDb()
        {
            if (_cachedDb == null)
                _cachedDb = ItemDatabase.Instance != null ? ItemDatabase.Instance : Resources.Load<ItemDatabase>("Database/ItemDatabase");
            return _cachedDb;
        }

        private void EnsureOutfitsCached()
        {
            if (_cachedOutfits == null || _cachedOutfits.Length == 0)
            {
                _cachedOutfits = Resources.LoadAll<OutfitData>("Player/model");
            }
        }

        private InventoryComponent ResolveInventory()
        {
            var player = ResolvePlayer();
            return (player != null ? player.GetComponent<InventoryComponent>() : null)
                ?? ServiceLocator.Resolve<IPlayerContext>()?.GetPlayerComponent<InventoryComponent>();
        }

        private PlayerArmorUpgradeState ResolveArmorState()
        {
            var player = ResolvePlayer();
            return (player != null ? player.GetComponent<PlayerArmorUpgradeState>() : null)
                ?? FindFirstObjectByType<PlayerArmorUpgradeState>(FindObjectsInactive.Include);
        }

        private void GiveItem(string itemId, int quantity)
        {
            var db = GetDb();
            var inv = ResolveInventory();
            if (db == null || inv == null) return;
            var item = db.GetItem(itemId);
            if (item != null) inv.AddItem(item, quantity);
        }

        private void GiveAndEquipWeapon(string weaponId)
        {
            var db = GetDb();
            var inv = ResolveInventory();
            var armor = ResolveArmorState();
            if (db == null) return;
            var item = db.GetItem(weaponId);
            if (item == null)
            {
                _lastStatus = $"Weapon '{weaponId}' not found in ItemDatabase.";
                return;
            }
            if (inv != null && inv.CountItem(item) == 0) inv.AddItem(item, 1);
            if (armor != null) armor.EquipItem(EquipmentSlotType.MainWeapon, item, out _);
            _lastStatus = $"Equipped weapon: {item.itemName}";
        }

        private void SetWeaponLevel(int level)
        {
            var wpn = PlayerWeaponUpgradeState.Instance;
            if (wpn == null) return;
            wpn.weaponLevel = Mathf.Clamp(level, 1, 10);
            wpn.RecalculateStats();
            _lastStatus = $"Weapon level set to {wpn.weaponLevel}.";
        }

        private void SetWeaponSpec(SpecializationPath path, int nodeLevel)
        {
            var wpn = PlayerWeaponUpgradeState.Instance;
            if (wpn == null) return;
            wpn.activeSpecialization = path;
            wpn.specializationNodeLevel = nodeLevel;
            wpn.sweetPotatoPathUnlocked = path == SpecializationPath.SweetPotato;
            wpn.taroPathUnlocked = path == SpecializationPath.Taro;
            wpn.cornPathUnlocked = path == SpecializationPath.Corn;
            wpn.RecalculateStats();
            _lastStatus = $"Specialization set to {path} (Node {nodeLevel}).";
        }

        private void SetArmorLevel(int level)
        {
            var armor = ResolveArmorState();
            if (armor == null) return;
            armor.armorLevel = Mathf.Clamp(level, 1, 10);
            armor.GetAggregatedArmorStats();
            _lastStatus = $"Armor plating set to Lv {armor.armorLevel}.";
        }

        private void EquipArmorSet(string helmId, string chestId, string glovesId, string bootsId, string accId)
        {
            var db = GetDb();
            var armor = ResolveArmorState();
            if (db == null || armor == null) return;

            EquipSlotFromDb(db, armor, EquipmentSlotType.Helmet, helmId);
            EquipSlotFromDb(db, armor, EquipmentSlotType.Chest, chestId);
            EquipSlotFromDb(db, armor, EquipmentSlotType.Gloves, glovesId);
            EquipSlotFromDb(db, armor, EquipmentSlotType.Boots, bootsId);
            EquipSlotFromDb(db, armor, EquipmentSlotType.Necklace, accId);
        }

        private static void EquipSlotFromDb(ItemDatabase db, PlayerArmorUpgradeState armor, EquipmentSlotType fallbackSlot, string itemId)
        {
            var item = db.GetItem(itemId);
            if (item == null) return;
            EquipmentSlotType targetSlot = item is EquipmentItemData eq ? eq.slotType : fallbackSlot;
            armor.EquipItem(targetSlot, item, out _);
        }

        private void AddGold(int amount)
        {
            if (PlayerWallet.Instance != null)
            {
                PlayerWallet.Instance.AddGold(amount, countTowardEarnedAchievements: false);
                _lastStatus = $"Added +{amount:N0} G (Total: {PlayerWallet.Instance.CurrentGold:N0} G).";
            }
        }

        private void JumpToDay(int day, float hour)
        {
            if (DayNightTimeManager.Instance != null)
            {
                DayNightTimeManager.Instance.SetDayAndTime(day, hour, notifyEvents: true);
                DayNightTimeManager.Instance.SetPaused(false);
                DayNightTimeManager.Instance.SetGameplayHUDState(true);
            }
            if (TimeManager.Instance != null)
            {
                TimeManager.Instance.SetTimeState(day, TimeManager.DayPhase.Day, false, notifyPhaseChanged: true, notifyDayChanged: true);
            }
            _lastStatus = $"Jumped to Day {day} ({hour:00}:00).";
        }
    }
}
