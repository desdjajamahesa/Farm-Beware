using System.Collections.Generic;
using System.IO;
using System.Reflection;
using FarmBeware.Core.Runtime;
using FarmBeware.Features.Vehicles;
using FeaturesFarming;
using FeaturesRendering.Vision;
using FeaturesSaveSystem;
using FeaturesSaveSystem.Contributors;
using FeaturesSaveSystem.Core;
using FeaturesStoryline;
using FeaturesTime;
using FeaturesWardrobe;
using FeaturesWorkbench;
using FeaturesWorkbench.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FarmBeware.EditorTests
{
    [TestFixture]
    public class AuditRegressionTests_WaveA
    {
        private readonly List<Object> _cleanup = new List<Object>();

        private T Track<T>(T obj) where T : Object
        {
            if (obj != null) _cleanup.Add(obj);
            return obj;
        }

        [SetUp]
        public void SetUp()
        {
            ServiceLocator.Reset();
            typeof(WardrobeManager).GetField("_isInWardrobeMode", BindingFlags.Static | BindingFlags.NonPublic)?.SetValue(null, false);
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = _cleanup.Count - 1; i >= 0; i--)
            {
                if (_cleanup[i] != null) Object.DestroyImmediate(_cleanup[i]);
            }
            _cleanup.Clear();
            ServiceLocator.Reset();
            typeof(WardrobeManager).GetField("_isInWardrobeMode", BindingFlags.Static | BindingFlags.NonPublic)?.SetValue(null, false);
        }

        private ItemData CreateItem(string id, string name, ItemCategory cat = ItemCategory.Crop, int maxStack = 20)
        {
            var item = Track(ScriptableObject.CreateInstance<ItemData>());
            item.itemId = id;
            item.itemName = name;
            item.category = cat;
            item.maxStack = maxStack;
            return item;
        }

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            var f = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            Assert.IsNotNull(f, $"Expected field '{fieldName}' on {target.GetType().Name}.");
            f.SetValue(target, value);
        }

        [Test]
        public void LE01_SinkManager_PartialDragToNearlyFullInventory_DoesNotDuplicateItems()
        {
            var go = Track(new GameObject("WaveA_SinkTest"));
            var sink = go.AddComponent<KitchenSinkInteractable>();
            var sinkMgr = go.AddComponent<SinkManager>();
            var inv = go.AddComponent<InventoryComponent>();

            var crop = CreateItem("crop_sp_clean", "Sweet Potato", ItemCategory.Crop, 20);
            var filler = CreateItem("mat_filler", "Filler", ItemCategory.Material, 20);
            inv.slots = new List<InventorySlot>
            {
                new InventorySlot { item = crop, quantity = 15 },
                new InventorySlot { item = filler, quantity = 20 }
            };

            int invChangedCount = 0;
            inv.OnInventoryChanged += () => invChangedCount++;

            SetPrivateField(sinkMgr, "processor", sink);
            SetPrivateField(sinkMgr, "playerInventory", inv);

            var sourceSlot = new InventorySlot { item = crop, quantity = 10 };
            var method = typeof(SinkManager).GetMethod("TransferStationSlotToPlayer", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(method, "TransferStationSlotToPlayer must exist.");

            bool ok = (bool)method.Invoke(sinkMgr, new object[] { sourceSlot, 0, false, false, "Full", "Done" });
            Assert.IsFalse(ok, "Transfer should return false when remainder cannot fit.");
            Assert.AreEqual(20, inv.slots[0].quantity, "Target slot should cap at 20.");
            Assert.AreEqual(5, sourceSlot.quantity, "Source slot must decrement by deposited amount (5), preventing duplication.");
            Assert.AreEqual(25, inv.slots[0].quantity + sourceSlot.quantity, "Total item count must be conserved.");
            Assert.GreaterOrEqual(invChangedCount, 1, "OnInventoryChanged must fire when target slot changed.");
        }

        [Test]
        public void LE02_WorkbenchUI_EquipOwnedItemAtomically_SwapsWeaponsWithoutLossOrDuplication()
        {
            var go = Track(new GameObject("WaveA_WorkbenchSwap"));
            var wb = go.AddComponent<WorkbenchUI>();
            var inv = go.AddComponent<InventoryComponent>();
            var armor = go.AddComponent<PlayerArmorUpgradeState>();

            var cleaver = CreateItem("tool_weapon_root_cleaver", "Root Cleaver", ItemCategory.Weapon, 1);
            var repeater = CreateItem("tool_weapon_corn_repeater", "Corn Repeater", ItemCategory.Weapon, 1);

            inv.slots = new List<InventorySlot>
            {
                new InventorySlot { item = repeater, quantity = 1 },
                new InventorySlot()
            };
            armor.EquipItem(EquipmentSlotType.MainWeapon, cleaver, out _);

            SetPrivateField(wb, "armorState", armor);
            SetPrivateField(wb, "playerInventory", inv);

            var method = typeof(WorkbenchUI).GetMethod("EquipOwnedItemAtomically", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(method, "EquipOwnedItemAtomically must exist.");

            bool swapped = (bool)method.Invoke(wb, new object[] { EquipmentSlotType.MainWeapon, repeater });
            Assert.IsTrue(swapped);
            Assert.AreEqual(repeater, armor.GetEquippedItem(EquipmentSlotType.MainWeapon));
            Assert.AreEqual(1, inv.CountItem(cleaver), "Previous weapon must return to bag.");
            Assert.AreEqual(0, inv.CountItem(repeater), "Equipped weapon must be removed from bag (no duplication).");
        }

        [Test]
        public void LE03_PlayerArmorUpgradeState_NullWallet_FailsClosed()
        {
            var go = Track(new GameObject("WaveA_ArmorFailClosed"));
            var inv = go.AddComponent<InventoryComponent>();
            var armor = go.AddComponent<PlayerArmorUpgradeState>();
            var chest = CreateItem("item_swift_root_armor", "Swift Root Armor", ItemCategory.Material, 1);
            inv.slots = new List<InventorySlot> { new InventorySlot { item = chest, quantity = 1 } };

            int startLevel = armor.armorLevel;
            bool upgraded = armor.UpgradeArmor(wallet: null, inv: inv);
            Assert.IsFalse(upgraded, "UpgradeArmor must fail closed when no IWalletService is registered.");
            Assert.AreEqual(startLevel, armor.armorLevel);
        }

        [Test]
        public void LE04_InventoryComponent_SwapBranch_EnforcesSourceCanAcceptItem()
        {
            var playerGo = Track(new GameObject("WaveA_PlayerInv"));
            var cabinetGo = Track(new GameObject("WaveA_CabinetInv"));
            var playerInv = playerGo.AddComponent<InventoryComponent>();
            var cabinetInv = cabinetGo.AddComponent<InventoryComponent>();
            playerInv.SetBlockTrophyItems(true);

            var crop = CreateItem("crop_wheat", "Wheat", ItemCategory.Crop, 20);
            var trophy = CreateItem("trophy_hero", "Hero Trophy", ItemCategory.Trophy, 1);
            trophy.type = ItemData.ItemType.Trophy;

            playerInv.slots = new List<InventorySlot> { new InventorySlot { item = crop, quantity = 3 } };
            cabinetInv.slots = new List<InventorySlot> { new InventorySlot { item = trophy, quantity = 1 } };

            bool moved = playerInv.MoveItemToSlot(0, cabinetInv, 0);
            Assert.IsFalse(moved, "Swap must reject pulling a Trophy into a blockTrophyItems inventory.");
            Assert.AreEqual(crop, playerInv.slots[0].item);
            Assert.AreEqual(trophy, cabinetInv.slots[0].item);
        }

        [Test]
        public void NS01_StorylineManager_SceneLoadedSubscription_LivesInAwakeOnDestroyNotOnDisable()
        {
            string src = File.ReadAllText(Path.Combine(Application.dataPath, "Scripts/Features/Storyline/StorylineManager.cs")).Replace("\r\n", "\n");
            int onDisableIdx = src.IndexOf("private void OnDisable()", System.StringComparison.Ordinal);
            int onDestroyIdx = src.IndexOf("private void OnDestroy()", System.StringComparison.Ordinal);
            Assert.Greater(onDisableIdx, 0);
            Assert.Greater(onDestroyIdx, onDisableIdx);

            string onDisableBody = src.Substring(onDisableIdx, onDestroyIdx - onDisableIdx);
            StringAssert.DoesNotContain("SceneManager.sceneLoaded", onDisableBody,
                "StorylineManager.OnDisable must not unsubscribe SceneManager.sceneLoaded, otherwise returning to MainMenuScene permanently disables StorylineManager.");
            StringAssert.Contains("SceneManager.sceneLoaded += HandleSceneLoaded;", src.Substring(0, onDisableIdx));
        }

        [Test]
        public void NS02_DayNightTimeManager_SetDayAndTime_NoNotify_PreservesNightEncounterCleared()
        {
            var tmGo = Track(new GameObject("WaveA_TimeManager"));
            var tm = tmGo.AddComponent<TimeManager>();
            var dntGo = Track(new GameObject("WaveA_DayNightTimeManager"));
            var dnt = dntGo.AddComponent<DayNightTimeManager>();

            typeof(TimeManager).GetField("_instance", BindingFlags.Static | BindingFlags.NonPublic)?.SetValue(null, tm);
            typeof(DayNightTimeManager).GetField("_instance", BindingFlags.Static | BindingFlags.NonPublic)?.SetValue(null, dnt);

            try
            {
                tm.SetTimeState(3, TimeManager.DayPhase.Night, cleared: true, notifyPhaseChanged: false, notifyDayChanged: false);
                dnt.SetDayAndTime(3, 18.0f, notifyEvents: false);

                Assert.IsTrue(tm.isNightEncounterCleared, "Hydrating a cleared night save must preserve isNightEncounterCleared == true.");
                Assert.AreEqual(TimeManager.DayPhase.Night, tm.currentPhase);
            }
            finally
            {
                typeof(TimeManager).GetField("_instance", BindingFlags.Static | BindingFlags.NonPublic)?.SetValue(null, null);
                typeof(DayNightTimeManager).GetField("_instance", BindingFlags.Static | BindingFlags.NonPublic)?.SetValue(null, null);
            }
        }

        [Test]
        public void NS05_DayActivityTimelineManager_EvaluatesDuskEntries_And_DuskTextMatchesThreeMinutes()
        {
            var tmGo = Track(new GameObject("WaveA_TM_Dusk"));
            var tm = tmGo.AddComponent<TimeManager>();
            var dntGo = Track(new GameObject("WaveA_DNT_Dusk"));
            var dnt = dntGo.AddComponent<DayNightTimeManager>();
            var tlGo = Track(new GameObject("WaveA_Timeline"));
            var tl = tlGo.AddComponent<DayActivityTimelineManager>();

            typeof(TimeManager).GetField("_instance", BindingFlags.Static | BindingFlags.NonPublic)?.SetValue(null, tm);
            typeof(DayNightTimeManager).GetField("_instance", BindingFlags.Static | BindingFlags.NonPublic)?.SetValue(null, dnt);

            try
            {
                dnt.SetDayAndTime(1, 16.5f, notifyEvents: false);
                tl.EvaluateCurrentActivity(forceNotify: true);
                Assert.GreaterOrEqual(tl.CurrentActivity.startHour, 16.0f, "Timeline must advance through Dusk entries (16:00-18:00).");

                string dntSrc = File.ReadAllText(Path.Combine(Application.dataPath, "Scripts/Features/Time/DayNightTimeManager.cs"));
                StringAssert.DoesNotContain("2 minutes until nightfall", dntSrc, "Dusk bell warning must compute actual remaining minutes (3 min at 16:00).");
            }
            finally
            {
                typeof(TimeManager).GetField("_instance", BindingFlags.Static | BindingFlags.NonPublic)?.SetValue(null, null);
                typeof(DayNightTimeManager).GetField("_instance", BindingFlags.Static | BindingFlags.NonPublic)?.SetValue(null, null);
            }
        }

        [Test]
        public void NS06_PlayerAndEquipmentSaveContributor_HydratesPathFlagsWhenSpecialized()
        {
            var go = Track(new GameObject("WaveA_WeaponUpgrade"));
            var wu = go.AddComponent<PlayerWeaponUpgradeState>();
            wu.sweetPotatoPathUnlocked = false;
            wu.taroPathUnlocked = true;
            wu.cornPathUnlocked = true;
            typeof(PlayerWeaponUpgradeState).GetField("Instance", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.SetValue(null, wu);

            try
            {
                var data = new GameSaveData
                {
                    weaponLevel = 4,
                    activeSpecialization = 1,
                    sweetPotatoPathUnlocked = true,
                    taroPathUnlocked = false,
                    cornPathUnlocked = false
                };

                var method = typeof(PlayerAndEquipmentSaveContributor).GetMethod("HydrateWeaponAndArmorUpgrades", BindingFlags.Static | BindingFlags.NonPublic);
                Assert.IsNotNull(method);
                method.Invoke(null, new object[] { data, new SaveContributorContext() });

                Assert.IsTrue(wu.sweetPotatoPathUnlocked);
                Assert.IsFalse(wu.taroPathUnlocked, "Stale unlocked path from previous session must be cleared even when activeSpecialization != 0.");
                Assert.IsFalse(wu.cornPathUnlocked, "Stale unlocked path from previous session must be cleared even when activeSpecialization != 0.");
            }
            finally
            {
                typeof(PlayerWeaponUpgradeState).GetField("Instance", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.SetValue(null, null);
            }
        }

        [Test]
        public void LE06_WardrobeManager_NullPlayerContext_DoesNotWedgeWardrobeMode()
        {
            var go = Track(new GameObject("WaveA_Wardrobe"));
            var wm = go.AddComponent<WardrobeManager>();

            UnityEngine.TestTools.LogAssert.Expect(LogType.Error, "[WardrobeManager] PlayerContext still null at EnterWardrobeMode — wardrobe entry aborted gracefully.");
            wm.EnterWardrobeMode();

            Assert.IsFalse(wm.IsInWardrobeModeInstance, "Instance flag must stay false when PlayerContext is null.");
            Assert.IsFalse(WardrobeManager.IsInWardrobeMode, "Static flag must stay false when PlayerContext is null.");
        }

        [Test]
        public void LE07_WaterWellInteractable_RefillsToUpgradedPlantWatererMaxWater()
        {
            var wellGo = Track(new GameObject("WaveA_Well"));
            var well = wellGo.AddComponent<WaterWellInteractable>();
            var playerGo = Track(new GameObject("WaveA_WellPlayer"));
            var inv = playerGo.AddComponent<InventoryComponent>();
            var waterer = playerGo.AddComponent<PlantWaterer>();
            inv.slots = new List<InventorySlot> { new InventorySlot(), new InventorySlot() };
            typeof(PlantWaterer).GetField("_instance", BindingFlags.Static | BindingFlags.NonPublic)?.SetValue(null, waterer);
            SetPrivateField(waterer, "maxWater", 350f);
            waterer.SetWater(0f);

            SetPrivateField(well, "hasWatererInWell", true);
            SetPrivateField(well, "isWatererReadyToCollect", true);

            try
            {
                bool collected = well.CollectFilledWaterer(playerGo);
                Assert.IsTrue(collected);
                Assert.AreEqual(350f, waterer.CurrentWater, 0.01f, "Well must refill upgraded PlantWaterer to full MaxWater (350L), not hardcoded 100L.");
            }
            finally
            {
                typeof(PlantWaterer).GetField("_instance", BindingFlags.Static | BindingFlags.NonPublic)?.SetValue(null, null);
            }
        }

        [Test]
        public void CP02_CP03_ArcadeVehicleController_ExitPreservesDisabledColliderAndDayListener()
        {
            var truckGo = Track(new GameObject("WaveA_Truck"));
            var truck = truckGo.AddComponent<ArcadeVehicleController>();
            var playerGo = Track(new GameObject("WaveA_Driver"));
            var activeCol = playerGo.AddComponent<CapsuleCollider>();
            activeCol.enabled = true;
            var weaponGo = Track(new GameObject("WeaponHitbox"));
            weaponGo.transform.SetParent(playerGo.transform, false);
            var inactiveHitbox = weaponGo.AddComponent<BoxCollider>();
            inactiveHitbox.enabled = false;

            truck.EnterVehicle(playerGo);
            Assert.IsFalse(activeCol.enabled);
            Assert.IsFalse(inactiveHitbox.enabled);

            truck.ExitVehicle();
            Assert.IsTrue(activeCol.enabled, "Collider that was enabled before entering must be restored.");
            Assert.IsFalse(inactiveHitbox.enabled, "Previously disabled WeaponHitbox collider must stay disabled after exit.");

            string src = File.ReadAllText(Path.Combine(Application.dataPath, "Scripts/Features/Vehicles/ArcadeVehicleController.cs")).Replace("\r\n", "\n");
            int exitIdx = src.IndexOf("public void ExitVehicle()", System.StringComparison.Ordinal);
            int nextIdx = src.IndexOf("private Animator ResolveOccupantAnimator", exitIdx, System.StringComparison.Ordinal);
            string exitBody = src.Substring(exitIdx, nextIdx - exitIdx);
            StringAssert.DoesNotContain("OnAnyDayChanged -= HandleDayChanged", exitBody, "ExitVehicle must not permanently unsubscribe OnAnyDayChanged.");
        }

        [Test]
        public void RP01_RP04_VisionActiveInstanceSafe_And_PCRPAssetOpaqueTextureDisabled()
        {
            Assert.IsNull(VisionManager.ActiveInstance, "VisionManager.ActiveInstance must return null without searching when absent.");

            string rpPath = Path.Combine(Application.dataPath, "Settings/PC_RPAsset.asset");
            string yaml = File.ReadAllText(rpPath);
            StringAssert.Contains("m_RequireOpaqueTexture: 0", yaml, "PC_RPAsset must disable unused _CameraOpaqueTexture copy pass.");
        }
    }
}
