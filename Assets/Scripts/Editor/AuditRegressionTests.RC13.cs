using System;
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

namespace FarmBeware.EditorTests
{
    [TestFixture]
    public class AuditRegressionTests_RC13
    {
        private readonly List<UnityEngine.Object> _trackedObjects = new List<UnityEngine.Object>();

        [SetUp]
        public void SetUp()
        {
            CleanupArtifacts();
            ResetStaticStates();
            ServiceLocator.Reset();
            CanvasHelper.ClearCache();
        }

        [TearDown]
        public void TearDown()
        {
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
        }

        private static void CleanupArtifacts()
        {
            DestroyAll<StorylineManager>();
            DestroyAll<StorylineUI>();
            DestroyAll<JournalUI>();
            DestroyAll<QuestManager>();
            DestroyAll<FarmlandTile>();
            DestroyAll<DayTransitionUI>();
            DestroyAll<ModalStackManager>();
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

        private static void InvokeLifecycle(object target, string methodName)
        {
            if (target == null) return;
            MethodInfo mi = target.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            mi?.Invoke(target, null);
        }

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            FieldInfo fi = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(fi, $"Expected private field '{fieldName}' on {target.GetType().Name}.");
            fi.SetValue(target, value);
        }

        private StoryBeatData CreateTestModalBeat(string beatId, int triggerDay, StoryTriggerType triggerType)
        {
            StoryBeatData beat = Track(ScriptableObject.CreateInstance<StoryBeatData>());
            beat.beatId = beatId;
            beat.chapter = 1;
            beat.triggerType = triggerType;
            beat.triggerDay = triggerDay;
            beat.deliveryType = StoryDeliveryType.DialogueBox;
            beat.title = $"Title_{beatId}";
            beat.speakerName = "Tester";
            beat.narrativeText = $"Body_{beatId}";
            return beat;
        }

        [Test]
        public void RC13_FirstSteps_PlantingAllSeedsBeforeWaterBottle_DoesNotSoftlock()
        {
            var model = new QuestProgressModel();

            // Gather partial supplies (missing Water Bottle), then plant ALL Sweet Potato seeds before picking up bottle.
            model.EvaluateInventory(new[]
            {
                QuestProgressModel.ItemIdHoe,
                QuestProgressModel.ItemIdPlantWaterer,
                QuestProgressModel.ItemIdSweetPotatoSeed
            });
            Assert.AreEqual(QuestStage.GatheringSupplies, model.CurrentStage,
                "Stage must stay at GatheringSupplies while Water Bottle is missing.");

            bool plantedFirst = model.OnCropPlanted(QuestProgressModel.ItemIdSweetPotatoSeed);
            bool plantedSecond = model.OnCropPlanted(QuestProgressModel.ItemIdSweetPotatoSeed);

            Assert.IsTrue(plantedFirst, "OnCropPlanted must still record Sweet Potato planting while in GatheringSupplies.");
            Assert.IsTrue(plantedSecond, "Second seed planted before Water Bottle must also be recorded.");
            Assert.AreEqual(2, model.PlantedCount, "PlantedCount must reflect seeds planted before GatheringSupplies completed.");
            Assert.IsTrue(model.HasPlantedCrop, "HasPlantedCrop must be true when seeds are planted out of order.");
            Assert.IsTrue(model.HasSweetPotatoSeed, "HasSweetPotatoSeed must remain true once seed was planted.");
            Assert.AreEqual(QuestStage.GatheringSupplies, model.CurrentStage,
                "Stage must wait in GatheringSupplies until Water Bottle is collected.");

            // Now pick up Water Bottle with zero seeds left in inventory -> must advance cleanly to WateringCrop!
            model.EvaluateInventory(new[]
            {
                QuestProgressModel.ItemIdHoe,
                QuestProgressModel.ItemIdPlantWaterer,
                QuestProgressModel.ItemIdWaterBottle
            });

            Assert.IsTrue(model.IsAllSuppliesGathered,
                "IsAllSuppliesGathered must recognize previously planted seeds so First Steps cannot softlock.");
            Assert.AreEqual(QuestStage.WateringCrop, model.CurrentStage,
                "After collecting Water Bottle with crops already planted, stage must cascade straight to WateringCrop.");

            // Verify pre-watered case: planting AND watering crops before grabbing Water Bottle completes First Steps.
            var preWateredModel = new QuestProgressModel();
            preWateredModel.EvaluateInventory(new[]
            {
                QuestProgressModel.ItemIdHoe,
                QuestProgressModel.ItemIdPlantWaterer
            });
            bool synced = preWateredModel.SyncCropCounts(2, 2);
            Assert.IsTrue(synced, "SyncCropCounts must record already-planted and watered crops even during GatheringSupplies.");
            Assert.AreEqual(QuestStage.GatheringSupplies, preWateredModel.CurrentStage);

            preWateredModel.EvaluateInventory(new[]
            {
                QuestProgressModel.ItemIdHoe,
                QuestProgressModel.ItemIdPlantWaterer,
                QuestProgressModel.ItemIdWaterBottle
            });
            Assert.AreEqual(QuestStage.Completed, preWateredModel.CurrentStage,
                "Pre-watered crops must cascade First Steps straight to Completed once Water Bottle is acquired.");
        }

        [Test]
        public void RC13_FirstSteps_QuestManagerRefreshFarmingProgress_RecordsPlantedTilesDuringGatheringSupplies()
        {
            GameObject qmGo = Track(new GameObject("QuestManager_RC13"));
            QuestManager questMgr = qmGo.AddComponent<QuestManager>();
            InvokeLifecycle(questMgr, "Awake");

            GameObject tileGo = Track(new GameObject("FarmlandTile_RC13"));
            FarmlandTile tile = tileGo.AddComponent<FarmlandTile>();
            SeedItemData sweetPotatoSeed = Resources.Load<SeedItemData>("Items/Seeds/Seed_SweetPotato");
            if (sweetPotatoSeed == null)
            {
                sweetPotatoSeed = Track(ScriptableObject.CreateInstance<SeedItemData>());
                sweetPotatoSeed.itemId = QuestProgressModel.ItemIdSweetPotatoSeed;
                sweetPotatoSeed.itemName = "Sweet Potato Seed";
            }

            SetPrivateField(tile, "plantedSeed", sweetPotatoSeed);
            SetPrivateField(tile, "currentState", TileState.PlantedDry);

            Assert.AreEqual(QuestStage.GatheringSupplies, questMgr.Model.CurrentStage);

            questMgr.CacheFarmlandTiles();
            questMgr.RefreshFarmingProgress();

            Assert.GreaterOrEqual(questMgr.Model.PlantedCount, 1,
                "RefreshFarmingProgress must record PlantedDry tiles even while stage is still GatheringSupplies.");
            Assert.IsTrue(questMgr.Model.HasPlantedCrop,
                "RefreshFarmingProgress must set HasPlantedCrop when planted tiles exist during GatheringSupplies.");
            Assert.IsTrue(questMgr.Model.HasSweetPotatoSeed,
                "RefreshFarmingProgress must mark HasSweetPotatoSeed when planted tiles exist during GatheringSupplies.");
        }

        [Test]
        public void RC13_HomeCooking_EvaluateInventoryWithStewOnRetrieveIngredients_AdvancesToConsumeDish()
        {
            var model = new QuestProgressModel();
            model.RestoreState(QuestStage.RetrieveIngredients, 1, 1, hasPlantedCrop: true, hasWateredCrop: true);

            // Player already cooked Taro Coconut Stew at RetrieveIngredients (without raw Taro/Coconut left in bag)
            bool changed = model.EvaluateInventory(new[] { QuestProgressModel.ItemIdTaroCoconutStew });

            Assert.IsTrue(changed, "EvaluateInventory should report state change when stew is present at RetrieveIngredients.");
            Assert.IsTrue(model.HasCookedStew, "HasCookedStew must be true when stew is found in inventory.");
            Assert.IsTrue(model.IsAllCookingIngredientsGathered,
                "Having already cooked the stew must imply required cooking ingredients were gathered.");
            Assert.AreEqual(QuestStage.ConsumeDish, model.CurrentStage,
                "RetrieveIngredients with cooked stew in inventory must cascade straight to ConsumeDish.");

            // Re-evaluating empty/unrelated inventory must keep HasCookedStew monotonic while in ConsumeDish.
            model.EvaluateInventory(Array.Empty<string>());
            Assert.IsTrue(model.HasCookedStew, "HasCookedStew must remain monotonic once achieved.");
            Assert.AreEqual(QuestStage.ConsumeDish, model.CurrentStage);
        }

        [Test]
        public void RC13_HomeCooking_PreStageCookAndConsume_RecordedAndCascadeCorrectly()
        {
            // Subcase A: Cook stew while still on RetrieveIngredients
            var cookEarlyModel = new QuestProgressModel();
            cookEarlyModel.RestoreState(QuestStage.RetrieveIngredients, 1, 1, hasPlantedCrop: true, hasWateredCrop: true);
            bool cookRecorded = cookEarlyModel.OnStewCooked();
            Assert.IsTrue(cookRecorded, "OnStewCooked must record progress even before CookStew stage is active.");
            Assert.IsTrue(cookEarlyModel.HasCookedStew, "HasCookedStew must be true after pre-stage cook.");
            Assert.AreEqual(QuestStage.ConsumeDish, cookEarlyModel.CurrentStage,
                "Pre-stage OnStewCooked during RetrieveIngredients must advance stage to ConsumeDish.");

            // Subcase B: Consume stew while still on RetrieveIngredients
            var consumeEarlyModel = new QuestProgressModel();
            consumeEarlyModel.RestoreState(QuestStage.RetrieveIngredients, 1, 1, hasPlantedCrop: true, hasWateredCrop: true);
            bool consumeRecorded = consumeEarlyModel.OnDishConsumed(QuestProgressModel.ItemIdTaroCoconutStew);
            Assert.IsTrue(consumeRecorded, "OnDishConsumed must record stew consumption even during RetrieveIngredients.");
            Assert.IsTrue(consumeEarlyModel.HasConsumedStew, "HasConsumedStew must be true.");
            Assert.AreEqual(QuestStage.CookingQuestCompleted, consumeEarlyModel.CurrentStage,
                "Pre-stage OnDishConsumed during Home Cooking must complete the quest monotonically.");

            // Subcase C: Cook & consume stew while still in First Steps (GatheringSupplies), then complete First Steps and advance
            var veryEarlyModel = new QuestProgressModel();
            Assert.IsTrue(veryEarlyModel.OnStewCooked(), "OnStewCooked during First Steps must still record the milestone.");
            Assert.IsTrue(veryEarlyModel.OnDishConsumed(QuestProgressModel.ItemIdTaroCoconutStew),
                "OnDishConsumed during First Steps must still record the milestone.");
            Assert.IsTrue(veryEarlyModel.HasCookedStew);
            Assert.IsTrue(veryEarlyModel.HasConsumedStew);
            Assert.AreEqual(QuestStage.GatheringSupplies, veryEarlyModel.CurrentStage,
                "First Steps stage must not skip to Home Cooking prematurely.");

            veryEarlyModel.EvaluateInventory(new[]
            {
                QuestProgressModel.ItemIdHoe,
                QuestProgressModel.ItemIdPlantWaterer,
                QuestProgressModel.ItemIdWaterBottle,
                QuestProgressModel.ItemIdSweetPotatoSeed
            });
            veryEarlyModel.OnCropPlanted(QuestProgressModel.ItemIdSweetPotatoSeed);
            veryEarlyModel.OnCropWatered(QuestProgressModel.ItemIdSweetPotatoSeed);
            Assert.AreEqual(QuestStage.Completed, veryEarlyModel.CurrentStage);

            Assert.IsTrue(veryEarlyModel.AdvanceToCookingQuest());
            Assert.AreEqual(QuestStage.CookingQuestCompleted, veryEarlyModel.CurrentStage,
                "Pre-completed Home Cooking milestones must cascade to CookingQuestCompleted upon AdvanceToCookingQuest.");

            // Subcase D: QuestSavePayload backward compatibility (legacy JSON without new fields + round-trip with new fields)
            const string legacyQuestJson = @"{
                ""activeQuestId"": ""sidequest_first_steps"",
                ""currentStage"": 5,
                ""plantedCount"": 1,
                ""wateredCount"": 1,
                ""isCompleted"": false
            }";
            QuestSavePayload legacyPayload = JsonUtility.FromJson<QuestSavePayload>(legacyQuestJson);
            Assert.IsNotNull(legacyPayload);

            GameObject qmGo = Track(new GameObject("QuestManager_SaveCompat_RC13"));
            QuestManager qm = qmGo.AddComponent<QuestManager>();
            InvokeLifecycle(qm, "Awake");
            qm.ImportSavePayload(legacyPayload);
            Assert.AreEqual(QuestStage.RetrieveIngredients, qm.Model.CurrentStage,
                "Legacy QuestSavePayload without new milestone fields must keep exact saved stage.");

            qm.Model.OnStewCooked();
            QuestSavePayload exported = qm.ExportSavePayload();
            qm.ResetQuests();
            qm.ImportSavePayload(exported);
            Assert.IsTrue(qm.Model.HasCookedStew,
                "Persisted HasCookedStew milestone must survive ExportSavePayload -> ImportSavePayload round-trip.");
            Assert.AreEqual(QuestStage.ConsumeDish, qm.Model.CurrentStage);
        }

        [Test]
        public void RC13_StorylineManager_SyncAfterSaveLoad_FlushesPendingModalBeatsSafelyAndIdempotently()
        {
            GameObject storyGo = Track(new GameObject("StorylineManager_RC13"));
            StorylineManager storyMgr = storyGo.AddComponent<StorylineManager>();
            storyMgr.Initialize();

            StoryBeatData day2Modal = CreateTestModalBeat("TEST_RC13_DEFERRED_MODAL", triggerDay: 2, StoryTriggerType.WaveCleared);
            StoryBeatData day1Modal = CreateTestModalBeat("TEST_RC13_DAY1_MODAL", triggerDay: 1, StoryTriggerType.Dawn);
            storyMgr.RegisterStoryBeat(day2Modal);
            storyMgr.RegisterStoryBeat(day1Modal);

            // Subcase A: activeCombatThreats = 1 keeps pending modal in queue
            storyMgr.RestoreState(
                chapter: 1,
                beats: new[] { "TEST_RC13_DEFERRED_MODAL" },
                journals: null,
                isComplete: false,
                rawFacts: null,
                lastPlayedKeys: null,
                lastPlayedDays: null,
                pendingModalBeatIds: new[] { "TEST_RC13_DEFERRED_MODAL" });

            storyMgr.SyncAfterSaveLoad(currentDay: 2, activeCombatThreats: 1);
            Assert.AreEqual(1, storyMgr.Engine.PendingModalCount,
                "Pending modal beat must remain queued while activeCombatThreats > 0.");

            // Subcase B: activeCombatThreats = 0 flushes pending modal beat once & is idempotent on repeat calls
            storyMgr.SyncAfterSaveLoad(currentDay: 2, activeCombatThreats: 0);
            Assert.AreEqual(0, storyMgr.Engine.PendingModalCount,
                "SyncAfterSaveLoad with activeCombatThreats == 0 must flush pending modal beat.");

            storyMgr.SyncAfterSaveLoad(currentDay: 2, activeCombatThreats: 0);
            Assert.AreEqual(0, storyMgr.Engine.PendingModalCount,
                "Repeated SyncAfterSaveLoad calls must remain idempotent with 0 remaining queued beats.");

            // Subcase C: Day 1 pending beat must stay deferred on Day 0 load and flush once Day >= 1
            storyMgr.RestoreState(
                chapter: 1,
                beats: new[] { "TEST_RC13_DAY1_MODAL" },
                journals: null,
                isComplete: false,
                rawFacts: null,
                lastPlayedKeys: null,
                lastPlayedDays: null,
                pendingModalBeatIds: new[] { "TEST_RC13_DAY1_MODAL" });

            storyMgr.SyncAfterSaveLoad(currentDay: 0, activeCombatThreats: 0);
            Assert.AreEqual(1, storyMgr.Engine.PendingModalCount,
                "Day 1 modal beat must not flush prematurely on Day 0.");

            storyMgr.SyncAfterSaveLoad(currentDay: 1, activeCombatThreats: 0);
            Assert.AreEqual(0, storyMgr.Engine.PendingModalCount,
                "Day 1 modal beat must flush safely once game day reaches Day 1.");
        }
    }
}
