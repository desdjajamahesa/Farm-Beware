using System.Collections;
using FarmBeware.Core.Runtime;
using FarmBeware.Features.Vehicles;
using FeaturesCombat;
using FeaturesCombat.Core.PureLogic;
using FeaturesCommon.UI;
using FeaturesKitchen;
using FeaturesTime;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace FarmBeware.PlayModeTests
{
    /// <summary>
    /// Regression tests locking the 10-iteration live Play Mode bug fixes:
    /// BUG-001 (EnsureChild RectTransform double-add), BUG-002 (staggered wave spawn night-exit cancel),
    /// BUG-003/008 (water bottle ownership parity and 2x hydration per liter),
    /// BUG-005 (strict mat_mutated_root catalyst whitelist), BUG-006/009 (SetDayAndTime HUD sync and same-day dedup),
    /// BUG-010 (pickup truck night entry restriction), and EDGE-003 (immediate ClearChildren detach).
    /// </summary>
    [TestFixture]
    public class AuditRegressionTests_PlayTestFixes_PlayMode : PlayModeTestBase
    {
        [SetUp]
        public void SetUp()
        {
            BeginLogCapture();
            ResetModalStateDefaults();
            CanvasHelper.ClearCache();
            ServiceLocator.Reset();
        }

        [TearDown]
        public void TearDown()
        {
            EndLogCapture();
            DestroyTrackedObjects();
            DestroyCanvasesNamed("UI_Canvas");
            ResetModalStateDefaults();
            ServiceLocator.Reset();
            CanvasHelper.ClearCache();
            AssertNoUnexpectedErrorLogs("PlayTestFixes PlayMode test");
        }

        [UnityTest]
        public IEnumerator BUG001_ProceduralUIFactory_EnsureChildRectTransform_LogsNoErrors()
        {
            GameObject canvasGo = Track(new GameObject("UI_Canvas", typeof(RectTransform), typeof(Canvas)));
            RectTransform strip = ProceduralUIFactory.EnsureChild<RectTransform>(canvasGo.transform, "HUD_HeaderStrip");
            RectTransform legend = ProceduralUIFactory.EnsureChild<RectTransform>(canvasGo.transform, "HUD_KeybindLegendBar");
            yield return null;

            Assert.IsNotNull(strip);
            Assert.IsNotNull(legend);
            Assert.AreSame(strip, ProceduralUIFactory.EnsureChild<RectTransform>(canvasGo.transform, "HUD_HeaderStrip"));
            Assert.AreEqual(2, canvasGo.transform.childCount);
        }

        [UnityTest]
        public IEnumerator EDGE003_ProceduralUIFactory_ClearChildren_DetachesImmediately()
        {
            GameObject root = Track(new GameObject("SlotContent", typeof(RectTransform)));
            new GameObject("Slot_A", typeof(RectTransform)).transform.SetParent(root.transform, false);
            new GameObject("Slot_B", typeof(RectTransform)).transform.SetParent(root.transform, false);
            Assert.AreEqual(2, root.transform.childCount);

            ProceduralUIFactory.ClearChildren(root.transform);
            Assert.AreEqual(0, root.transform.childCount, "ClearChildren must detach immediately before deferred Destroy.");
            yield return null;
        }

        [UnityTest]
        public IEnumerator BUG002_NightBrawlManager_ExitNightCancelsSpawnCoroutine_ZeroDayEnemies()
        {
            GameObject timeGo = Track(new GameObject("PTF_TimeManager"));
            TimeManager tm = timeGo.AddComponent<TimeManager>();
            GameObject dntmGo = Track(new GameObject("PTF_DayNightTimeManager"));
            DayNightTimeManager dntm = dntmGo.AddComponent<DayNightTimeManager>();
            GameObject brawlGo = Track(new GameObject("PTF_NightBrawlManager"));
            NightBrawlManager nbm = brawlGo.AddComponent<NightBrawlManager>();
            yield return null;

            dntm.SetDayAndTime(1, 18f, notifyEvents: true);
            nbm.SetSpawnIntervals(0.25f, 0.25f);
            nbm.StartNightBrawl();
            yield return new WaitForSeconds(0.1f);

            // Exit Night back to Day via SetDayAndTime while wave suspense/spawn is pending
            dntm.SetDayAndTime(1, 6f, notifyEvents: true);
            yield return new WaitForSeconds(0.4f);

            Assert.AreEqual(TimeManager.DayPhase.Day, tm.currentPhase);
            Assert.IsFalse(nbm.IsNightBrawlActive, "Exiting Night via SetDayAndTime must abort NightBrawlManager.");
            Assert.AreEqual(0, nbm.ActiveEnemiesCount, "No night enemies may remain or spawn after returning to Day.");
        }

        [UnityTest]
        public IEnumerator BUG003_BUG008_PlayerWaterBottle_RequiresInventoryItem_AndHydrates2xPerLiter()
        {
            GameObject playerGo = Track(new GameObject("PTF_Player"));
            InventoryComponent inv = playerGo.AddComponent<InventoryComponent>();
            PlayerStats stats = playerGo.AddComponent<PlayerStats>();
            PlayerWaterBottle bottle = playerGo.AddComponent<PlayerWaterBottle>();
            yield return null;

            // Remove any auto-seeded bottle from player inventory
            for (int i = 0; i < inv.slots.Count; i++)
            {
                if (inv.slots[i] != null)
                {
                    inv.slots[i].item = null;
                    inv.slots[i].quantity = 0;
                }
            }

            bottle.SetWater(100f);
            stats.RestoreStats(100, 100, 100, 10);
            float thirstBeforeDenied = stats.Thirst;

            Assert.IsFalse(bottle.DrinkSip(25f), "DrinkSip must fail when Food_BottleOfWater is not in player inventory.");
            Assert.AreEqual(100f, bottle.CurrentWater, 0.01f);
            Assert.AreEqual(thirstBeforeDenied, stats.Thirst, 0.01f);

            ItemData bottleItem = Track(ScriptableObject.CreateInstance<ItemData>());
            bottleItem.itemId = "food_bottle_water";
            bottleItem.itemName = "Bottle of Water";
            bottleItem.maxStack = 1;
            inv.slots.Add(new InventorySlot { item = bottleItem, quantity = 1 });

            Assert.IsTrue(bottle.DrinkSip(25f), "DrinkSip must succeed when player owns Food_BottleOfWater.");
            Assert.AreEqual(75f, bottle.CurrentWater, 0.01f);
            Assert.AreEqual(60f, stats.Thirst, 0.01f, "25L sip must restore +50 Hydration (2x per liter).");

            bottle.SetWater(10f);
            Assert.IsTrue(bottle.DrinkSip(25f), "Partial sip (10L) must succeed.");
            Assert.AreEqual(0f, bottle.CurrentWater, 0.01f);
            Assert.AreEqual(80f, stats.Thirst, 0.01f, "Partial 10L sip must restore +20 Hydration (2x per liter).");
        }

        [UnityTest]
        public IEnumerator BUG005_NightBrawlManager_TryActivateNightOverdrive_AcceptsOnlyMutatedRoot()
        {
            GameObject playerGo = Track(new GameObject("PTF_OD_Player"));
            InventoryComponent inv = playerGo.AddComponent<InventoryComponent>();
            GameObject brawlGo = Track(new GameObject("PTF_OD_NightBrawl"));
            NightBrawlManager nbm = brawlGo.AddComponent<NightBrawlManager>();
            yield return null;

            ItemData cookingOil = Track(ScriptableObject.CreateInstance<ItemData>());
            cookingOil.itemId = "mat_cooking_oil";
            cookingOil.itemName = "Cooking Oil";
            cookingOil.category = ItemCategory.Material;
            cookingOil.maxStack = 20;

            inv.slots.Clear();
            inv.slots.Add(new InventorySlot { item = cookingOil, quantity = 4 });
            Assert.IsFalse(nbm.TryActivateNightOverdrive(inv), "Cooking oil must never arm Night Overdrive.");
            Assert.IsFalse(nbm.IsOverdriveNightActive);
            Assert.AreEqual(4, inv.CountItem(cookingOil), "Rejected overdrive must consume 0 cooking oil.");

            ItemData mutatedRoot = Track(ScriptableObject.CreateInstance<ItemData>());
            mutatedRoot.itemId = NightOverdriveEvaluator.DefaultCatalystMaterialId;
            mutatedRoot.itemName = "Mutated Root";
            mutatedRoot.category = ItemCategory.MonsterDrop;
            mutatedRoot.maxStack = 20;

            inv.slots.Add(new InventorySlot { item = mutatedRoot, quantity = 2 });
            Assert.IsTrue(nbm.TryActivateNightOverdrive(inv), "2x mat_mutated_root must arm Night Overdrive.");
            Assert.IsTrue(nbm.IsOverdriveNightActive);
            Assert.AreEqual(0, inv.CountItem(mutatedRoot));
            Assert.AreEqual(4, inv.CountItem(cookingOil), "Cooking oil must remain untouched when arming Overdrive.");
        }

        [UnityTest]
        public IEnumerator BUG006_BUG009_DayNightTimeManager_SetDayAndTime_SyncsHudAndSuppressesSameDayEvent()
        {
            GameObject canvasGo = Track(new GameObject("UI_Canvas", typeof(RectTransform), typeof(Canvas)));
            GameObject statsPanel = new GameObject("HUD_PlayerStatsPanel", typeof(RectTransform));
            statsPanel.transform.SetParent(canvasGo.transform, false);
            statsPanel.SetActive(false);

            GameObject timeGo = Track(new GameObject("PTF_Sync_TM"));
            timeGo.AddComponent<TimeManager>();
            GameObject dntmGo = Track(new GameObject("PTF_Sync_DNTM"));
            DayNightTimeManager dntm = dntmGo.AddComponent<DayNightTimeManager>();
            yield return null;

            int dayChangedCount = 0;
            dntm.OnDayChanged += _ => dayChangedCount++;

            dntm.SetDayAndTime(0, 16f, notifyEvents: true);
            Assert.IsFalse(statsPanel.activeSelf, "Day 0 must keep HUD_PlayerStatsPanel suppressed.");

            dntm.SetDayAndTime(1, 9f, notifyEvents: true);
            Assert.IsTrue(statsPanel.activeSelf, "Advancing from Day 0 to Day 1 via SetDayAndTime must reveal HUD_PlayerStatsPanel.");
            int countAfterDay1 = dayChangedCount;

            dntm.SetDayAndTime(1, 12f, notifyEvents: true);
            Assert.AreEqual(countAfterDay1, dayChangedCount, "Same-day SetDayAndTime must not re-fire OnDayChanged.");
        }

        [UnityTest]
        public IEnumerator BUG010_ArcadeVehicleController_BlocksEntryDuringNight()
        {
            GameObject timeGo = Track(new GameObject("PTF_Veh_TM"));
            TimeManager tm = timeGo.AddComponent<TimeManager>();
            GameObject truckGo = Track(new GameObject("PTF_Truck"));
            ArcadeVehicleController truck = truckGo.AddComponent<ArcadeVehicleController>();
            GameObject playerGo = Track(new GameObject("PTF_Driver"));
            playerGo.transform.position = truckGo.transform.position;
            yield return null;

            tm.SetTimeState(1, TimeManager.DayPhase.Night, false, notifyPhaseChanged: true);
            Assert.IsFalse(truck.CanInteract(playerGo), "Pickup truck must not be interactable during Night Phase.");

            truck.EnterVehicle(playerGo);
            Assert.IsFalse(truck.IsDriverOccupied, "EnterVehicle must reject entry during Night Phase.");
        }
    }
}
