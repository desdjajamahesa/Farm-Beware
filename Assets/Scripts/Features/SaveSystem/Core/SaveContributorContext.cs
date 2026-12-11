using System;
using System.Collections.Generic;
using UnityEngine;
using FarmBeware.Core.Runtime;
using FarmBeware.Data.Runtime;
using FeaturesCamera;
using FeaturesCombat;
using FeaturesCombat.UI;
using FeaturesEconomy;
using FeaturesFarming;
using FeaturesInteraction;
using FeaturesKitchen;
using FeaturesRendering.Vision;
using FeaturesTime;
using FeaturesTime.UI;
using FeaturesWardrobe;
using FeaturesWorkbench;

namespace FeaturesSaveSystem.Core
{
    /// <summary>
    /// Shared DIP service/component resolver and Zero-GC inventory slot helper
    /// used across all <see cref="ISaveStateContributor"/> implementations.
    /// </summary>
    public sealed class SaveContributorContext
    {
        private GameObject _playerObj;

        private CachedServiceRef<ItemDatabase> _itemDatabaseRef;
        private CachedServiceRef<KitchenSinkInteractable> _kitchenSinkRef;
        private CachedServiceRef<KitchenStove> _kitchenStoveRef;
        private CachedServiceRef<PlayerWaterBottle> _waterBottleRef;
        private CachedServiceRef<PlantWaterer> _plantWatererRef;
        private CachedServiceRef<WaterWellInteractable> _waterWellRef;
        private CachedServiceRef<TimeManager> _timeManagerRef;
        private CachedServiceRef<DayNightTimeManager> _dayNightTimeRef;
        private CachedServiceRef<FarmlandExpansionManager> _farmlandExpansionRef;
        private CachedServiceRef<DailyEconomyManager> _dailyEconomyRef;
        private CachedServiceRef<PlayerWallet> _playerWalletRef;
        private CachedServiceRef<PlayerOutfit> _playerOutfitRef;
        private CachedServiceRef<PlayerWeaponUpgradeState> _weaponUpgradeRef;
        private CachedServiceRef<PlayerArmorUpgradeState> _armorUpgradeRef;
        private CachedServiceRef<NightBrawlManager> _nightBrawlRef;
        private CachedServiceRef<TrophySystemManager> _trophyManagerRef;
        private CachedServiceRef<IsometricCameraController> _isoCamRef;
        private CachedServiceRef<DayTransitionUI> _dayTransitionRef;
        private CachedServiceRef<VisionManager> _visionManagerRef;
        private CachedServiceRef<CombatPhaseTrackerUI> _combatPhaseTrackerRef;
        private CachedServiceRef<EnemyHealthBarManager> _enemyHealthBarsRef;
        private CachedServiceRef<BossHealthBarManager> _bossHealthBarsRef;
        private CachedServiceRef<RefrigeratorInteractable> _fridgeRef;

        public void BeginPass()
        {
            _playerObj = FindPlayerGameObject();
        }

        public GameObject GetPlayerObject()
        {
            if (_playerObj == null)
            {
                _playerObj = FindPlayerGameObject();
            }
            return _playerObj;
        }

        public static GameObject FindPlayerGameObject()
        {
            GameObject tagged = GameObject.FindWithTag("Player");
            if (tagged != null)
            {
                return tagged;
            }
            return GameObject.Find("Player");
        }

        public T ResolveSceneComponent<T>(ref CachedServiceRef<T> cache) where T : MonoBehaviour
        {
            if (cache.HasLiveValue)
            {
                return cache.Resolve();
            }

            if (ServiceLocator.TryResolve<T>(out var svc) && svc != null)
            {
                cache.Set(svc);
                return svc;
            }

            T found = UnityEngine.Object.FindFirstObjectByType<T>(FindObjectsInactive.Include);
            if (found != null)
            {
                cache.Set(found);
            }

            return found;
        }

        public ItemDatabase ResolveItemDatabase()
        {
            if (_itemDatabaseRef.HasLiveValue)
            {
                return _itemDatabaseRef.Resolve();
            }

            if (ServiceLocator.TryResolve<IItemCatalog>(out var catalog) && catalog is ItemDatabase db && db != null)
            {
                _itemDatabaseRef.Set(db);
                return db;
            }

            ItemDatabase loaded = Resources.Load<ItemDatabase>("Database/ItemDatabase");
            if (loaded != null)
            {
                _itemDatabaseRef.Set(loaded);
            }
            return loaded;
        }

        public ItemData ResolveItem(string itemId)
        {
            if (string.IsNullOrEmpty(itemId))
            {
                return null;
            }

            ItemDatabase db = ResolveItemDatabase();
            if (db == null)
            {
                return null;
            }

            ItemData direct = db.GetItem(itemId);
            if (direct != null)
            {
                return direct;
            }

            IReadOnlyList<ItemData> allItems = db.GetAllItems();
            if (allItems == null)
            {
                return null;
            }

            string cleanTarget = itemId.Replace("_", "").Replace(" ", "");
            for (int i = 0; i < allItems.Count; i++)
            {
                ItemData it = allItems[i];
                if (it == null) continue;

                if (string.Equals(it.itemId, itemId, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(it.name, itemId, StringComparison.OrdinalIgnoreCase))
                {
                    return it;
                }

                string cleanId = (it.itemId ?? string.Empty).Replace("_", "").Replace(" ", "");
                string cleanName = it.name.Replace("_", "").Replace(" ", "");
                if (string.Equals(cleanId, cleanTarget, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(cleanName, cleanTarget, StringComparison.OrdinalIgnoreCase))
                {
                    return it;
                }
            }

            return null;
        }

        public KitchenSinkInteractable ResolveKitchenSink() => ResolveSceneComponent(ref _kitchenSinkRef);
        public KitchenStove ResolveKitchenStove() => ResolveSceneComponent(ref _kitchenStoveRef);
        public PlayerWaterBottle ResolveWaterBottle() => ResolveSceneComponent(ref _waterBottleRef);
        public PlantWaterer ResolvePlantWaterer() => ResolveSceneComponent(ref _plantWatererRef);
        public WaterWellInteractable ResolveWaterWell() => ResolveSceneComponent(ref _waterWellRef);
        public TimeManager ResolveTimeManager() => ResolveSceneComponent(ref _timeManagerRef);
        public DayNightTimeManager ResolveDayNightTimeManager() => ResolveSceneComponent(ref _dayNightTimeRef);
        public FarmlandExpansionManager ResolveFarmlandExpansion() => ResolveSceneComponent(ref _farmlandExpansionRef);
        public DailyEconomyManager ResolveDailyEconomy() => ResolveSceneComponent(ref _dailyEconomyRef);
        public PlayerWallet ResolvePlayerWallet() => ResolveSceneComponent(ref _playerWalletRef);
        public PlayerOutfit ResolvePlayerOutfit() => ResolveSceneComponent(ref _playerOutfitRef);
        public PlayerWeaponUpgradeState ResolveWeaponUpgradeState() => ResolveSceneComponent(ref _weaponUpgradeRef);
        public PlayerArmorUpgradeState ResolveArmorUpgradeState() => ResolveSceneComponent(ref _armorUpgradeRef);
        public NightBrawlManager ResolveNightBrawl() => ResolveSceneComponent(ref _nightBrawlRef);
        public TrophySystemManager ResolveTrophyManager() => ResolveSceneComponent(ref _trophyManagerRef);
        public IsometricCameraController ResolveIsoCamera() => ResolveSceneComponent(ref _isoCamRef);
        public DayTransitionUI ResolveDayTransitionUI() => ResolveSceneComponent(ref _dayTransitionRef);
        public VisionManager ResolveVisionManager() => ResolveSceneComponent(ref _visionManagerRef);
        public CombatPhaseTrackerUI ResolveCombatPhaseTracker() => ResolveSceneComponent(ref _combatPhaseTrackerRef);
        public EnemyHealthBarManager ResolveEnemyHealthBars() => ResolveSceneComponent(ref _enemyHealthBarsRef);
        public BossHealthBarManager ResolveBossHealthBars() => ResolveSceneComponent(ref _bossHealthBarsRef);
        public RefrigeratorInteractable ResolveRefrigerator() => ResolveSceneComponent(ref _fridgeRef);

        public void ClearCaches()
        {
            _playerObj = null;
            _itemDatabaseRef.Clear();
            _kitchenSinkRef.Clear();
            _kitchenStoveRef.Clear();
            _waterBottleRef.Clear();
            _plantWatererRef.Clear();
            _waterWellRef.Clear();
            _timeManagerRef.Clear();
            _dayNightTimeRef.Clear();
            _farmlandExpansionRef.Clear();
            _dailyEconomyRef.Clear();
            _playerWalletRef.Clear();
            _playerOutfitRef.Clear();
            _weaponUpgradeRef.Clear();
            _armorUpgradeRef.Clear();
            _nightBrawlRef.Clear();
            _trophyManagerRef.Clear();
            _isoCamRef.Clear();
            _dayTransitionRef.Clear();
            _visionManagerRef.Clear();
            _combatPhaseTrackerRef.Clear();
            _enemyHealthBarsRef.Clear();
            _bossHealthBarsRef.Clear();
            _fridgeRef.Clear();
        }

        public static void CaptureInventorySlots(InventoryComponent inv, List<SavedInventorySlot> target)
        {
            if (inv == null || target == null || inv.slots == null)
            {
                return;
            }

            for (int i = 0; i < inv.slots.Count; i++)
            {
                InventorySlot s = inv.slots[i];
                if (s != null && !s.IsEmpty && s.item != null)
                {
                    string id = !string.IsNullOrEmpty(s.item.itemId) ? s.item.itemId : s.item.name;
                    target.Add(new SavedInventorySlot
                    {
                        slotIndex = i,
                        itemId = id,
                        quantity = s.quantity
                    });
                }
            }
        }

        public static void ClearInventorySlots(InventoryComponent inv)
        {
            if (inv == null)
            {
                return;
            }

            inv.EnsureSlotsAllocated();
            if (inv.slots == null)
            {
                return;
            }

            for (int i = 0; i < inv.slots.Count; i++)
            {
                if (inv.slots[i] != null)
                {
                    inv.slots[i].item = null;
                    inv.slots[i].quantity = 0;
                }
            }

            inv.OnInventoryChanged?.Invoke();
        }

        public static void RestoreInventorySlots(
            InventoryComponent inv,
            IReadOnlyList<SavedInventorySlot> source,
            Func<string, ItemData> itemResolver)
        {
            if (inv == null)
            {
                return;
            }

            inv.EnsureSlotsAllocated();
            if (inv.slots == null)
            {
                return;
            }

            for (int i = 0; i < inv.slots.Count; i++)
            {
                if (inv.slots[i] != null)
                {
                    inv.slots[i].item = null;
                    inv.slots[i].quantity = 0;
                }
            }

            if (source != null && itemResolver != null)
            {
                for (int i = 0; i < source.Count; i++)
                {
                    SavedInventorySlot s = source[i];
                    if (s == null || s.slotIndex < 0 || s.slotIndex >= inv.slots.Count)
                    {
                        continue;
                    }

                    ItemData item = itemResolver(s.itemId);
                    if (item != null)
                    {
                        inv.slots[s.slotIndex].item = item;
                        inv.slots[s.slotIndex].quantity = s.quantity;
                    }
                }
            }

            inv.OnInventoryChanged?.Invoke();
        }

        public static string BuildHierarchyPath(Transform tr)
        {
            if (tr == null)
            {
                return string.Empty;
            }

            string path = tr.name;
            Transform current = tr.parent;
            while (current != null)
            {
                path = current.name + "/" + path;
                current = current.parent;
            }
            return path;
        }

        public static string GetStorageContainerKey(StorageInteractable storage)
        {
            return storage != null ? "Storage:" + BuildHierarchyPath(storage.transform) : string.Empty;
        }
    }
}
