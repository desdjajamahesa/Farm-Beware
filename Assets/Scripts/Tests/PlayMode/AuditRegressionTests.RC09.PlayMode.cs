using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using FarmBeware.Core.Runtime;
using FarmBeware.Features.Quest;
using FarmBeware.Logic.Quests;
using FeaturesEconomy;
using FeaturesFarming;
using FeaturesInteraction;
using FeaturesKitchen;
using FeaturesSaveSystem;
using FeaturesTime;
using FeaturesWorkbench;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace FarmBeware.PlayModeTests
{
    [TestFixture]
    public class AuditRegressionTests_RC09_PlayMode
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            CanvasHelper.ClearCache();
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = _spawned.Count - 1; i >= 0; i--)
            {
                if (_spawned[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(_spawned[i]);
                }
            }
            _spawned.Clear();

            DestroyIfPresent<SaveSystemManager>();
            DestroyIfPresent<QuestManager>();
            DestroyIfPresent<DayNightTimeManager>();
            DestroyIfPresent<TimeManager>();
            DestroyIfPresent<DayActivityTimelineManager>();
            DestroyIfPresent<DailyEconomyManager>();
            DestroyIfPresent<DayTransitionUI>();
            DestroyIfPresent<ModalStackManager>();
            DestroyIfPresent<FarmlandExpansionManager>();

            Canvas[] canvases = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < canvases.Length; i++)
            {
                if (canvases[i] != null && canvases[i].gameObject.name == "UI_Canvas")
                {
                    UnityEngine.Object.DestroyImmediate(canvases[i].gameObject);
                }
            }
            CanvasHelper.ClearCache();
        }

        private GameObject Track(GameObject go)
        {
            _spawned.Add(go);
            return go;
        }

        private static void DestroyIfPresent<T>() where T : Component
        {
            T[] found = UnityEngine.Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < found.Length; i++)
            {
                if (found[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(found[i].gameObject);
                }
            }
        }

        private static SaveSystemManager CreateSaveManager()
        {
            GameObject go = new GameObject("SaveSystemManager_Test");
            UnityEngine.Object.DontDestroyOnLoad(go);
            return go.AddComponent<SaveSystemManager>();
        }

        private static GameSaveData CaptureState(SaveSystemManager mgr)
        {
            MethodInfo mi = typeof(SaveSystemManager).GetMethod(
                "CaptureCurrentGameState",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(mi, "CaptureCurrentGameState method not found on SaveSystemManager.");
            return (GameSaveData)mi.Invoke(mgr, null);
        }

        private static void ApplyState(SaveSystemManager mgr, GameSaveData data)
        {
            MethodInfo mi = typeof(SaveSystemManager).GetMethod(
                "ApplyLoadedGameState",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(mi, "ApplyLoadedGameState method not found on SaveSystemManager.");
            mi.Invoke(mgr, new object[] { data });
        }

        private GameObject CreateTestPlayer(out PlayerStats stats, out PlayerBuffManager buffMgr, out PlayerArmorUpgradeState armorState)
        {
            GameObject go = Track(new GameObject("Player"));
            go.tag = "Player";

            Rigidbody rb = go.AddComponent<Rigidbody>();
            rb.isKinematic = false;
            rb.useGravity = false;
            rb.constraints = RigidbodyConstraints.FreezeAll;

            go.AddComponent<InventoryComponent>().ResetInventory(16);
            stats = go.AddComponent<PlayerStats>();
            stats.takeDamageWhenEmpty = false;
            buffMgr = go.AddComponent<PlayerBuffManager>();
            armorState = go.AddComponent<PlayerArmorUpgradeState>();
            go.AddComponent<PlayerWeaponUpgradeState>();
            go.AddComponent<PlayerControl>();
            return go;
        }

        private static ItemData LoadRequiredItem(string itemId)
        {
            ItemDatabase db = ItemDatabase.Instance ?? Resources.Load<ItemDatabase>("Database/ItemDatabase");
            Assert.IsNotNull(db, "Failed to load Resources/Database/ItemDatabase.");
            ItemData item = db.GetItem(itemId);
            Assert.IsNotNull(item, $"Failed to resolve item '{itemId}' from ItemDatabase.");
            return item;
        }

        [UnityTest]
        public IEnumerator RC09_StorageChest_RoundTrip_RestoresMultipleChestsIntact()
        {
            ItemData seedA = LoadRequiredItem("seed_sweet_potato");
            ItemData seedB = LoadRequiredItem("seed_taro");

            GameObject groupA = Track(new GameObject("GroupA"));
            GameObject chestGoA = new GameObject("StorageChest_SharedName");
            chestGoA.transform.SetParent(groupA.transform, false);
            chestGoA.AddComponent<StorageInteractable>();
            InventoryComponent invA = chestGoA.GetComponent<InventoryComponent>();
            invA.ResetInventory(30);
            invA.slots[0].item = seedA;
            invA.slots[0].quantity = 4;
            invA.slots[5].item = seedB;
            invA.slots[5].quantity = 2;

            GameObject groupB = Track(new GameObject("GroupB"));
            GameObject chestGoB = new GameObject("StorageChest_SharedName");
            chestGoB.transform.SetParent(groupB.transform, false);
            chestGoB.AddComponent<StorageInteractable>();
            InventoryComponent invB = chestGoB.GetComponent<InventoryComponent>();
            invB.ResetInventory(30);
            invB.slots[2].item = seedB;
            invB.slots[2].quantity = 7;

            SaveSystemManager saveMgr = CreateSaveManager();
            yield return null;

            GameSaveData captured = CaptureState(saveMgr);

            // Wipe both chests to simulate loading into a fresh scene state
            invA.ResetInventory(30);
            invB.ResetInventory(30);
            Assert.AreEqual(0, invA.CountItem(seedA));
            Assert.AreEqual(0, invB.CountItem(seedB));

            ApplyState(saveMgr, captured);

            Assert.AreEqual(seedA, invA.slots[0].item, "Chest A slot 0 item was not restored.");
            Assert.AreEqual(4, invA.slots[0].quantity, "Chest A slot 0 quantity was not restored.");
            Assert.AreEqual(seedB, invA.slots[5].item, "Chest A slot 5 item was not restored.");
            Assert.AreEqual(2, invA.slots[5].quantity, "Chest A slot 5 quantity was not restored.");

            Assert.AreEqual(seedB, invB.slots[2].item, "Chest B slot 2 item was not restored.");
            Assert.AreEqual(7, invB.slots[2].quantity, "Chest B slot 2 quantity was not restored.");
            Assert.IsTrue(invB.slots[0].IsEmpty, "Chest B slot 0 should remain empty (distinct key from Chest A).");
        }

        [UnityTest]
        public IEnumerator RC09_RestoreOrder_DoesNotClampBuffedAndArmoredHealthOrStamina()
        {
            CreateTestPlayer(out PlayerStats stats, out PlayerBuffManager buffMgr, out PlayerArmorUpgradeState armorState);
            SaveSystemManager saveMgr = CreateSaveManager();
            yield return null;

            ItemData plateItem = LoadRequiredItem("item_colossus_bark_plate");
            EquipmentItemData eqPlate = plateItem as EquipmentItemData;
            Assert.IsNotNull(eqPlate, "Expected item_colossus_bark_plate to be EquipmentItemData.");

            armorState.EquipItem(eqPlate.slotType, eqPlate, out _);
            buffMgr.RestoreFromBuffSnapshots(new List<BuffSnapshotData>
            {
                new BuffSnapshotData("MaxHP", (int)BuffType.MaxHealthPercent, 0.20f, 90f, 90f, "+20% Max HP"),
                new BuffSnapshotData("MaxStam", (int)BuffType.MaxStaminaPercent, 0.50f, 90f, 90f, "+50% Max Stamina")
            });

            Assert.GreaterOrEqual(stats.maxHealth, 150, "Expected armored+buffed maxHealth >= 150.");
            Assert.GreaterOrEqual(stats.maxStamina, 155f, "Expected buffed maxStamina >= 155.");

            stats.RestoreStats(150, 155f, 80f, 80f);
            Assert.AreEqual(150, stats.currentHealth);
            Assert.AreEqual(155f, stats.currentStamina, 0.1f);

            GameSaveData captured = CaptureState(saveMgr);

            // Reset session state to base unarmored/unbuffed values before loading
            armorState.UnequipItem(eqPlate.slotType, out _);
            buffMgr.ClearAllBuffs();
            stats.RestoreStats(50, 50f, 50f, 50f);

            ApplyState(saveMgr, captured);

            Assert.AreEqual(150, stats.currentHealth,
                "currentHealth was clamped below armored+buffed maxHealth during ApplyLoadedGameState.");
            Assert.AreEqual(155f, stats.currentStamina, 0.1f,
                "currentStamina was clamped below buffed maxStamina during ApplyLoadedGameState.");
        }

        [UnityTest]
        public IEnumerator RC09_ArmorLeak_LoadingSaveWithEmptyEquippedSlots_ClearsActiveArmor()
        {
            CreateTestPlayer(out _, out _, out PlayerArmorUpgradeState armorState);
            SaveSystemManager saveMgr = CreateSaveManager();
            yield return null;

            EquipmentItemData eqPlate = LoadRequiredItem("item_colossus_bark_plate") as EquipmentItemData;
            Assert.IsNotNull(eqPlate);
            armorState.EquipItem(eqPlate.slotType, eqPlate, out _);
            Assert.IsNotNull(armorState.GetEquippedItem(eqPlate.slotType));

            GameSaveData cleanSave = new GameSaveData
            {
                currentDay = 1,
                currentPhase = 0,
                currentHour = 6.0f,
                health = 100,
                stamina = 120f,
                hunger = 100f,
                thirst = 100f,
                equippedSlots = new List<SavedEquippedSlot>()
            };

            ApplyState(saveMgr, cleanSave);

            Assert.IsNull(armorState.GetEquippedItem(eqPlate.slotType),
                "Previously equipped armor leaked across save load with empty equippedSlots.");
            Assert.AreEqual(0, armorState.GetAggregatedArmorStats().EquippedArmorPieceCount,
                "Expected EquippedArmorPieceCount == 0 after loading save with empty equippedSlots.");
        }

        [UnityTest]
        public IEnumerator RC09_GastronomyBuff_RoundTrip_PreservesRemainingDuration()
        {
            CreateTestPlayer(out _, out PlayerBuffManager buffMgr, out _);
            SaveSystemManager saveMgr = CreateSaveManager();
            yield return null;

            const float expectedRemaining = 47.5f;
            buffMgr.SetActiveGastronomyBuff(GastronomyBuffType.AgilitySurge, expectedRemaining);
            Assert.AreEqual(GastronomyBuffType.AgilitySurge, buffMgr.ActiveGastronomyBuff);

            GameSaveData captured = CaptureState(saveMgr);

            buffMgr.ClearAllBuffs();
            Assert.AreEqual(GastronomyBuffType.None, buffMgr.ActiveGastronomyBuff);

            ApplyState(saveMgr, captured);

            FieldInfo remField = typeof(PlayerBuffManager).GetField(
                "activeGastronomyRemaining",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(remField, "activeGastronomyRemaining field not found on PlayerBuffManager.");
            float restoredRemaining = (float)remField.GetValue(buffMgr);

            Assert.AreEqual(GastronomyBuffType.AgilitySurge, buffMgr.ActiveGastronomyBuff);
            Assert.AreEqual(expectedRemaining, restoredRemaining, 0.5f,
                $"Expected gastronomy buff remaining duration ~{expectedRemaining}s, got {restoredRemaining}s (hardcoded fallback used?).");
        }

        [UnityTest]
        public IEnumerator RC09_LoadDay0FromDayN_PausesClockAndHidesGameplayHUD()
        {
            Track(new GameObject("TimeManager_Test")).AddComponent<TimeManager>();
            GameObject dntGo = Track(new GameObject("DayNightTimeManager_Test"));
            DayNightTimeManager dnt = dntGo.AddComponent<DayNightTimeManager>();

            GameObject canvasGo = Track(new GameObject("UI_Canvas", typeof(Canvas)));
            GameObject hotbar = new GameObject("HUD_HotbarPanel");
            hotbar.transform.SetParent(canvasGo.transform, false);
            GameObject statsPanel = new GameObject("HUD_PlayerStatsPanel");
            statsPanel.transform.SetParent(canvasGo.transform, false);

            SaveSystemManager saveMgr = CreateSaveManager();
            yield return null;

            // Active session is Day 5 daytime with running clock and visible HUD
            dnt.SetDayAndTime(5, 10.0f, notifyEvents: false);
            dnt.SetPaused(false);
            dnt.SetGameplayHUDState(true);
            Assert.IsFalse(dnt.IsPaused);
            Assert.IsTrue(hotbar.activeSelf);

            GameSaveData day0Save = new GameSaveData
            {
                currentDay = 0,
                currentPhase = 0,
                currentHour = 16.0f,
                health = 100,
                stamina = 120f,
                hunger = 100f,
                thirst = 100f
            };

            ApplyState(saveMgr, day0Save);

            Assert.AreEqual(0, dnt.CurrentDay);
            Assert.IsTrue(dnt.IsPaused, "Loading Day 0 save from Day N must pause the DayNightTimeManager clock.");
            Assert.IsFalse(hotbar.activeSelf, "Loading Day 0 save must hide HUD_HotbarPanel.");
            Assert.IsFalse(statsPanel.activeSelf, "Loading Day 0 save must hide HUD_PlayerStatsPanel.");
        }

        [UnityTest]
        public IEnumerator RC09_NullQuestPayload_ResetsActiveQuestState()
        {
            GameObject qmGo = Track(new GameObject("QuestManager_Test"));
            QuestManager questMgr = qmGo.AddComponent<QuestManager>();
            SaveSystemManager saveMgr = CreateSaveManager();
            yield return null;

            questMgr.ImportSavePayload(new QuestSavePayload
            {
                activeQuestId = QuestProgressModel.QuestIdFirstSteps,
                currentStage = (int)QuestStage.PlantingCrop,
                plantedCount = 1,
                wateredCount = 0,
                isCompleted = false,
                activeStoryObjectives = new List<NarrativeObjectiveSaveData>
                {
                    new NarrativeObjectiveSaveData
                    {
                        objectiveId = "OBJ_TEST_STALE",
                        category = NarrativeObjectiveCategory.MainStory,
                        title = "Stale Objective",
                        description = "Should be cleared when loading null questPayload",
                        targetCount = 3,
                        currentCount = 1,
                        isCompleted = false,
                        trackingFactKey = NarrativeFactKey.CurrentDay
                    }
                }
            });

            Assert.AreEqual(QuestStage.PlantingCrop, questMgr.Model.CurrentStage);
            Assert.AreEqual(1, questMgr.ActiveObjectives.Count);

            GameSaveData noQuestSave = new GameSaveData
            {
                currentDay = 1,
                currentPhase = 0,
                currentHour = 6.0f,
                questPayload = null
            };

            ApplyState(saveMgr, noQuestSave);

            Assert.AreEqual(QuestStage.GatheringSupplies, questMgr.Model.CurrentStage,
                "Active QuestStage leaked across load with null questPayload.");
            Assert.AreEqual(0, questMgr.ActiveObjectives.Count,
                "Active story objectives leaked across load with null questPayload.");
        }

        [UnityTest]
        public IEnumerator RC09_LegacyV022Json_BackwardCompatible_NoExceptionsAndSafeFallbacks()
        {
            CreateTestPlayer(out PlayerStats stats, out PlayerBuffManager buffMgr, out PlayerArmorUpgradeState armorState);
            Track(new GameObject("TimeManager_Test")).AddComponent<TimeManager>();
            Track(new GameObject("DayNightTimeManager_Test")).AddComponent<DayNightTimeManager>();
            QuestManager questMgr = Track(new GameObject("QuestManager_Test")).AddComponent<QuestManager>();

            ItemData starterSeed = LoadRequiredItem("seed_sweet_potato");
            GameObject chestGo = Track(new GameObject("StorageChest"));
            chestGo.AddComponent<StorageInteractable>();
            InventoryComponent chestInv = chestGo.GetComponent<InventoryComponent>();
            chestInv.ResetInventory(30);
            chestInv.slots[0].item = starterSeed;
            chestInv.slots[0].quantity = 3;

            SaveSystemManager saveMgr = CreateSaveManager();
            yield return null;

            EquipmentItemData eqPlate = LoadRequiredItem("item_colossus_bark_plate") as EquipmentItemData;
            Assert.IsNotNull(eqPlate);
            armorState.EquipItem(eqPlate.slotType, eqPlate, out _);

            questMgr.ImportSavePayload(new QuestSavePayload
            {
                activeQuestId = QuestProgressModel.QuestIdFirstSteps,
                currentStage = (int)QuestStage.WateringCrop,
                plantedCount = 1,
                wateredCount = 0,
                activeStoryObjectives = new List<NarrativeObjectiveSaveData>
                {
                    new NarrativeObjectiveSaveData
                    {
                        objectiveId = "OBJ_LEGACY_CLEAR",
                        title = "Legacy Clear Test",
                        targetCount = 1
                    }
                }
            });

            // Minimal legacy v0.2.2 JSON omitting activeGastronomyBuffRemaining, questPayload, equippedSlots, and Storage: entries
            const string legacyV022Json = @"{
                ""saveVersion"": 1,
                ""currentDay"": 2,
                ""currentPhase"": 0,
                ""currentHour"": 9.0,
                ""gold"": 450,
                ""health"": 85,
                ""stamina"": 100.0,
                ""hunger"": 90.0,
                ""thirst"": 80.0,
                ""activeGastronomyBuff"": 1
            }";

            GameSaveData legacyData = JsonUtility.FromJson<GameSaveData>(legacyV022Json);
            Assert.IsNotNull(legacyData);

            List<string> errorLogs = new List<string>();
            Application.LogCallback captureErrors = (condition, stackTrace, type) =>
            {
                if (type == LogType.Error || type == LogType.Assert || type == LogType.Exception)
                {
                    errorLogs.Add($"[{type}] {condition}");
                }
            };
            Application.logMessageReceived += captureErrors;
            try
            {
                ApplyState(saveMgr, legacyData);
            }
            finally
            {
                Application.logMessageReceived -= captureErrors;
            }
            Assert.AreEqual(0, errorLogs.Count, "Unexpected Error/Exception during legacy v0.2.2 load:\n" + string.Join("\n", errorLogs));

            Assert.AreEqual(450, PlayerWallet.Instance.CurrentGold);
            Assert.AreEqual(85, stats.currentHealth);
            Assert.AreEqual(GastronomyBuffType.IronRootStance, buffMgr.ActiveGastronomyBuff);

            FieldInfo remField = typeof(PlayerBuffManager).GetField(
                "activeGastronomyRemaining",
                BindingFlags.Instance | BindingFlags.NonPublic);
            float restoredRem = (float)remField.GetValue(buffMgr);
            Assert.Greater(restoredRem, 0f, "Legacy gastronomy buff should fall back to positive duration.");

            Assert.AreEqual(0, armorState.GetAggregatedArmorStats().EquippedArmorPieceCount,
                "Legacy save without equippedSlots must clear prior session armor.");
            Assert.AreEqual(QuestStage.GatheringSupplies, questMgr.Model.CurrentStage,
                "Legacy save without questPayload must reset stale active quest stage.");
            Assert.AreEqual(0, questMgr.ActiveObjectives.Count,
                "Legacy save without questPayload must clear stale story objectives.");
            Assert.AreEqual(3, chestInv.CountItem(starterSeed),
                "Legacy save lacking Storage entries must not wipe default StorageChest contents.");
        }
    }
}
