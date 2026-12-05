using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using FarmBeware.Core.Runtime;
using FarmBeware.Features.Quest;
using FarmBeware.Logic.Quests;
using FeaturesFarming;
using FeaturesStoryline;
using FeaturesStoryline.Data;
using FeaturesStoryline.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace FarmBeware.PlayModeTests
{
    [TestFixture]
    public class AuditRegressionTests_RC13_PlayMode
    {
        private readonly List<UnityEngine.Object> _trackedObjects = new List<UnityEngine.Object>();
        private readonly List<string> _unexpectedErrorLogs = new List<string>();
        private bool _capturingLogs;

        [SetUp]
        public void SetUp()
        {
            _unexpectedErrorLogs.Clear();
            _capturingLogs = true;
            Application.logMessageReceived += HandleLogMessage;

            ResetStaticStates();
            CleanupArtifacts();
            ServiceLocator.Reset();
            CanvasHelper.ClearCache();
        }

        [TearDown]
        public void TearDown()
        {
            if (_capturingLogs)
            {
                Application.logMessageReceived -= HandleLogMessage;
                _capturingLogs = false;
            }

            for (int i = _trackedObjects.Count - 1; i >= 0; i--)
            {
                if (_trackedObjects[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(_trackedObjects[i]);
                }
            }
            _trackedObjects.Clear();

            CleanupArtifacts();
            ResetStaticStates();
            ServiceLocator.Reset();
            CanvasHelper.ClearCache();
        }

        private void HandleLogMessage(string condition, string stackTrace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Assert || type == LogType.Exception)
            {
                _unexpectedErrorLogs.Add($"[{type}] {condition}");
            }
        }

        private T Track<T>(T obj) where T : UnityEngine.Object
        {
            if (obj != null) _trackedObjects.Add(obj);
            return obj;
        }

        private static void ResetStaticStates()
        {
            MethodInfo resetModalMi = typeof(UIModalHelper).GetMethod("ResetStaticState", BindingFlags.Static | BindingFlags.NonPublic);
            resetModalMi?.Invoke(null, null);
            UIModalHelper.ClearAllPauseLocks();
            UIModalHelper.ClearAllPauseMenuBlocks();
            UIModalHelper.IsSaveUIOpen = false;

            typeof(QuestManager).GetMethod("ResetStaticState", BindingFlags.Static | BindingFlags.NonPublic)?.Invoke(null, null);
            typeof(StorylineManager).GetMethod("ResetStaticState", BindingFlags.Static | BindingFlags.NonPublic)?.Invoke(null, null);
            typeof(StorylineUI).GetMethod("ResetStaticState", BindingFlags.Static | BindingFlags.NonPublic)?.Invoke(null, null);
            typeof(JournalUI).GetMethod("ResetStaticState", BindingFlags.Static | BindingFlags.NonPublic)?.Invoke(null, null);
            typeof(DayTransitionUI).GetMethod("ResetStaticState", BindingFlags.Static | BindingFlags.NonPublic)?.Invoke(null, null);
            typeof(ModalStackManager).GetMethod("ResetStaticState", BindingFlags.Static | BindingFlags.NonPublic)?.Invoke(null, null);
            Time.timeScale = 1f;
        }

        private static void CleanupArtifacts()
        {
            DestroyAll<StorylineManager>();
            DestroyAll<StorylineUI>();
            DestroyAll<JournalUI>();
            DestroyAll<QuestManager>();
            DestroyAll<FarmlandTile>();
            DestroyAll<InventoryComponent>();
            DestroyAll<DayTransitionUI>();
            DestroyAll<ModalStackManager>();

            Canvas[] canvases = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < canvases.Length; i++)
            {
                if (canvases[i] != null && canvases[i].gameObject.name == "UI_Canvas")
                {
                    UnityEngine.Object.DestroyImmediate(canvases[i].gameObject);
                }
            }
        }

        private static void DestroyAll<T>() where T : Component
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

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            FieldInfo fi = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(fi, $"Expected private field '{fieldName}' on {target.GetType().Name}.");
            fi.SetValue(target, value);
        }

        private Canvas CreateTestUiCanvas()
        {
            GameObject canvasGo = Track(new GameObject("UI_Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)));
            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            return canvas;
        }

        [UnityTest]
        public IEnumerator RC13_PlayMode_QuestManager_FirstStepsOutOfOrderPlantThenWaterBottle_AdvancesWithoutSoftlock()
        {
            GameObject playerGo = Track(new GameObject("Player"));
            playerGo.tag = "Player";
            InventoryComponent inv = playerGo.AddComponent<InventoryComponent>();
            inv.maxCapacity = 16;
            inv.EnsureSlotsAllocated();

            ToolItemData hoe = Track(ScriptableObject.CreateInstance<ToolItemData>());
            hoe.itemId = QuestProgressModel.ItemIdHoe;
            hoe.itemName = "Hoe";
            hoe.maxStack = 1;

            ToolItemData waterer = Track(ScriptableObject.CreateInstance<ToolItemData>());
            waterer.itemId = QuestProgressModel.ItemIdPlantWaterer;
            waterer.itemName = "Plant Waterer";
            waterer.maxStack = 1;

            FoodItemData bottle = Track(ScriptableObject.CreateInstance<FoodItemData>());
            bottle.itemId = QuestProgressModel.ItemIdWaterBottle;
            bottle.itemName = "Water Bottle";
            bottle.maxStack = 1;

            SeedItemData seed = Track(ScriptableObject.CreateInstance<SeedItemData>());
            seed.itemId = QuestProgressModel.ItemIdSweetPotatoSeed;
            seed.itemName = "Sweet Potato Seed";
            seed.maxStack = 99;

            inv.AddItem(hoe, 1);
            inv.AddItem(waterer, 1);

            GameObject tileGo = Track(new GameObject("FarmlandTile_PlayMode_RC13"));
            FarmlandTile tile = tileGo.AddComponent<FarmlandTile>();
            SetPrivateField(tile, "plantedSeed", seed);
            SetPrivateField(tile, "currentState", TileState.PlantedDry);

            GameObject qmGo = Track(new GameObject("QuestManager_PlayMode_RC13"));
            QuestManager questMgr = qmGo.AddComponent<QuestManager>();

            yield return null;

            // Player planted the last starter seed before picking up the Water Bottle.
            questMgr.CacheFarmlandTiles();
            questMgr.RefreshFarmingProgress();
            questMgr.RefreshInventoryEvaluation();

            Assert.AreEqual(1, questMgr.Model.PlantedCount,
                "PlantedDry tile must be recorded on QuestProgressModel while still in GatheringSupplies.");
            Assert.IsTrue(questMgr.Model.HasSweetPotatoSeed,
                "HasSweetPotatoSeed must become true when a planted Sweet Potato tile exists.");
            Assert.AreEqual(QuestStage.GatheringSupplies, questMgr.Model.CurrentStage);

            // Now pick up Water Bottle with 0 seeds left in inventory -> must advance to WateringCrop without softlock.
            inv.AddItem(bottle, 1);
            questMgr.RefreshInventoryEvaluation();

            Assert.IsTrue(questMgr.Model.IsAllSuppliesGathered,
                "IsAllSuppliesGathered must be true once Water Bottle is picked up after planting seeds.");
            Assert.AreEqual(QuestStage.WateringCrop, questMgr.Model.CurrentStage,
                "Quest must advance smoothly to WateringCrop without softlocking at GatheringSupplies.");

            Assert.IsEmpty(_unexpectedErrorLogs);
        }

        [UnityTest]
        public IEnumerator RC13_PlayMode_StorylineManager_SyncAfterSaveLoad_DispatchesDeferredModalBeatExactlyOnce()
        {
            Canvas canvas = CreateTestUiCanvas();
            GameObject uiGo = Track(new GameObject("StorylineUI", typeof(StorylineUI)));
            uiGo.transform.SetParent(canvas.transform, false);
            StorylineUI storyUi = uiGo.GetComponent<StorylineUI>();

            GameObject storyGo = Track(new GameObject("StorylineManager_PlayMode_RC13"));
            StorylineManager storyMgr = storyGo.AddComponent<StorylineManager>();
            storyMgr.Initialize();

            StoryBeatData modalBeat = Track(ScriptableObject.CreateInstance<StoryBeatData>());
            modalBeat.beatId = "TEST_RC13_PM_MODAL";
            modalBeat.chapter = 1;
            modalBeat.triggerType = StoryTriggerType.WaveCleared;
            modalBeat.triggerDay = 2;
            modalBeat.deliveryType = StoryDeliveryType.DialogueBox;
            modalBeat.title = "Deferred Beat";
            modalBeat.speakerName = "Grandfather";
            modalBeat.narrativeText = "RC13 Deferred Story Content";
            storyMgr.RegisterStoryBeat(modalBeat);

            yield return null;

            storyMgr.RestoreState(
                chapter: 1,
                beats: new[] { "TEST_RC13_PM_MODAL" },
                journals: null,
                isComplete: false,
                rawFacts: null,
                lastPlayedKeys: null,
                lastPlayedDays: null,
                pendingModalBeatIds: new[] { "TEST_RC13_PM_MODAL" });

            // Combat threats active -> stay queued, do not open UI
            storyMgr.SyncAfterSaveLoad(currentDay: 2, activeCombatThreats: 1);
            Assert.AreEqual(1, storyMgr.Engine.PendingModalCount,
                "Modal beat must remain queued while combat threats > 0.");
            Assert.IsFalse(storyMgr.IsBlockingDialogueActive,
                "Dialogue UI must not open while activeCombatThreats > 0.");

            // Safe state -> flushes and dispatches modal beat to StorylineUI
            storyMgr.SyncAfterSaveLoad(currentDay: 2, activeCombatThreats: 0);
            Assert.AreEqual(0, storyMgr.Engine.PendingModalCount,
                "SyncAfterSaveLoad must dequeue and flush pending modal beat when threats == 0.");
            Assert.IsTrue(storyMgr.IsBlockingDialogueActive,
                "Deferred modal beat must actually open blocking dialogue on StorylineUI.");

            // Dismiss dialogue and re-sync -> must remain idempotent and NOT re-trigger the beat
            storyUi.DismissDialogue();
            yield return null;

            storyMgr.SyncAfterSaveLoad(currentDay: 2, activeCombatThreats: 0);
            Assert.AreEqual(0, storyMgr.Engine.PendingModalCount);
            Assert.IsFalse(storyMgr.IsBlockingDialogueActive,
                "Flushed beat must not dispatch a second time on subsequent SyncAfterSaveLoad.");

            Assert.IsEmpty(_unexpectedErrorLogs);
        }
    }
}
