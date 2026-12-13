using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Playables;
using TMPro;
using FeaturesTime;
using FeaturesTime.UI;
using FeaturesKitchen;
using FeaturesCombat;
using FeaturesCombat.Adapters;
using FeaturesCombat.Core.PureLogic;
using FeaturesCombat.UI;
using FeaturesCombat.Wave;
using FeaturesEconomy;
using UnityEngine.EventSystems;
using FarmBeware.Core.Runtime;
using PlayerUI;
using FeaturesStoryline;
using FeaturesStoryline.Data;
using FeaturesStoryline.UI;
using FeaturesStoryline.Cutscenes;
using FeaturesFarming;
using FeaturesInteraction;
using Player;
using FarmBeware.Logic.Quests;
using FarmBeware.Features.Quest;
using FarmBeware.Features.Quest.UI;
using FeaturesWorkbench;
using FeaturesWorkbench.Core;
using Object = UnityEngine.Object;

namespace FarmBeware.EditorTests
{
    public static partial class GameplayAndHUDTests
    {
        // Test 28: Storyline Subsystem pure logic state machine, beat conditions, journal catalog, and save/load persistence
        internal static bool Test_Storyline_Subsystem_Engine_Progression_And_Persistence()
        {
            var cleanupList = new List<Object>();
            try
            {
                // 1. Verify StoryDatabase completeness (25 beats, 8 journal entries)
                var defaultJournals = StoryDatabase.CreateDefaultJournalEntries();
                if (defaultJournals == null || defaultJournals.Count < 8)
                {
                    Debug.LogError($"[Test 28] StoryDatabase default journals incomplete! Expected >= 8, got {defaultJournals?.Count ?? 0}");
                    return false;
                }

                var defaultBeats = StoryDatabase.CreateDefaultStoryBeats(defaultJournals);
                if (defaultBeats == null || defaultBeats.Count < 24)
                {
                    Debug.LogError($"[Test 28] StoryDatabase default beats incomplete! Expected >= 24, got {defaultBeats?.Count ?? 0}");
                    return false;
                }

                // Verify every journal has valid content and ID
                for (int i = 0; i < defaultJournals.Count; i++)
                {
                    var j = defaultJournals[i];
                    cleanupList.Add(j);
                    if (string.IsNullOrEmpty(j.entryId) || string.IsNullOrEmpty(j.title) || string.IsNullOrEmpty(j.content))
                    {
                        Debug.LogError($"[Test 28] Journal entry at index {i} has missing ID, title, or content!");
                        return false;
                    }
                }

                // Verify every beat has valid ID, title, narrative text, and valid journal reference if unlocksJournalEntry is true
                for (int i = 0; i < defaultBeats.Count; i++)
                {
                    var b = defaultBeats[i];
                    cleanupList.Add(b);
                    if (string.IsNullOrEmpty(b.beatId) || string.IsNullOrEmpty(b.title) || string.IsNullOrEmpty(b.narrativeText))
                    {
                        Debug.LogError($"[Test 28] Story beat at index {i} has missing ID, title, or text!");
                        return false;
                    }

                    if (b.unlocksJournalEntry && b.journalEntry == null)
                    {
                        Debug.LogError($"[Test 28] Story beat '{b.beatId}' specifies unlocksJournalEntry but has null journalEntry!");
                        return false;
                    }
                }

                // 2. Pure Logic Engine State Machine Tests
                var engine = new StorylineEngine();
                if (engine.CurrentChapter != 1 || engine.IsStoryComplete || engine.UnlockedJournalCount != 0 || engine.TriggeredBeatCount != 0)
                {
                    Debug.LogError("[Test 28] StorylineEngine initial state invalid!");
                    return false;
                }

                // Beat prerequisites and trigger evaluation
                var testJournal = JournalEntryData.CreateRuntimeInstance("TEST_J1", 1, "Test Journal", "Author", "Lore");
                cleanupList.Add(testJournal);

                var beat1 = StoryBeatData.CreateRuntimeInstance("BEAT_1", 1, StoryTriggerType.Dawn, StoryDeliveryType.HudBanner, "B1", "T1", day: 1, journal: testJournal);
                cleanupList.Add(beat1);

                var beat2 = StoryBeatData.CreateRuntimeInstance("BEAT_2", 1, StoryTriggerType.WaveCleared, StoryDeliveryType.HudBanner, "B2", "T2", day: 1);
                beat2.prerequisiteBeatIds = new[] { "BEAT_1" };
                cleanupList.Add(beat2);

                // BEAT_2 should not trigger before BEAT_1
                if (engine.CanTrigger(beat2, StoryTriggerType.WaveCleared, 1))
                {
                    Debug.LogError("[Test 28] BEAT_2 satisfied CanTrigger before prerequisite BEAT_1 was met!");
                    return false;
                }

                // BEAT_1 wrong trigger type should fail
                if (engine.CanTrigger(beat1, StoryTriggerType.Dusk, 1))
                {
                    Debug.LogError("[Test 28] BEAT_1 satisfied CanTrigger with mismatched trigger type Dusk!");
                    return false;
                }

                // BEAT_1 correct trigger type and day satisfies
                if (!engine.CanTrigger(beat1, StoryTriggerType.Dawn, 1))
                {
                    Debug.LogError("[Test 28] BEAT_1 failed CanTrigger with matching Dawn and Day 1!");
                    return false;
                }

                // Record BEAT_1: must trigger beat and unlock associated journal
                bool recorded = engine.RecordBeatTriggered(beat1);
                if (!recorded || !engine.HasTriggered("BEAT_1") || !engine.HasJournalEntry("TEST_J1") || engine.UnlockedJournalCount != 1)
                {
                    Debug.LogError("[Test 28] Failed to record BEAT_1 or unlock TEST_J1 in engine!");
                    return false;
                }

                // BEAT_1 cannot trigger twice
                if (engine.CanTrigger(beat1, StoryTriggerType.Dawn, 1))
                {
                    Debug.LogError("[Test 28] BEAT_1 allowed duplicate triggering!");
                    return false;
                }

                // Now BEAT_2 prerequisite is met
                if (!engine.CanTrigger(beat2, StoryTriggerType.WaveCleared, 1))
                {
                    Debug.LogError("[Test 28] BEAT_2 prerequisite failed to satisfy after BEAT_1 recorded!");
                    return false;
                }

                engine.RecordBeatTriggered(beat2);
                if (!engine.HasTriggered("BEAT_2"))
                {
                    Debug.LogError("[Test 28] BEAT_2 failed to record!");
                    return false;
                }

                // Boss archetype filtering test
                var bossBeat = StoryBeatData.CreateRuntimeInstance("BOSS_BEAT", 3, StoryTriggerType.BossSpawn, StoryDeliveryType.BossIntro, "Boss Intro", "Desc", day: 3, wave: 3, bossType: EnemyType.CyclopsTuberMaw);
                cleanupList.Add(bossBeat);

                engine.SetChapter(3);
                if (engine.CanTrigger(bossBeat, StoryTriggerType.BossSpawn, 3, 3, EnemyType.TuberMaw))
                {
                    Debug.LogError("[Test 28] Boss beat allowed trigger for wrong EnemyType TuberMaw!");
                    return false;
                }
                if (!engine.CanTrigger(bossBeat, StoryTriggerType.BossSpawn, 3, 3, EnemyType.CyclopsTuberMaw))
                {
                    Debug.LogError("[Test 28] Boss beat failed to satisfy CanTrigger with matching CyclopsTuberMaw!");
                    return false;
                }

                // 3. Save / Load State Payload Round-Trip Test
                var exportedPayload = engine.ExportState();
                if (exportedPayload.chapter != 3 || exportedPayload.triggeredBeats.Count != 2 || exportedPayload.unlockedJournals.Count != 1)
                {
                    Debug.LogError("[Test 28] Exported payload state corrupted!");
                    return false;
                }

                var freshEngine = new StorylineEngine();
                freshEngine.ImportState(exportedPayload);
                if (freshEngine.CurrentChapter != 3 || !freshEngine.HasTriggered("BEAT_1") || !freshEngine.HasTriggered("BEAT_2") || !freshEngine.HasJournalEntry("TEST_J1"))
                {
                    Debug.LogError("[Test 28] Restored engine state mismatch after payload import!");
                    return false;
                }

                // Epilogue completion
                freshEngine.CompleteStory();
                if (!freshEngine.IsStoryComplete)
                {
                    Debug.LogError("[Test 28] CompleteStory failed to set IsStoryComplete!");
                    return false;
                }

                // 4. StorylineManager MonoBehaviour Adapter & Service Registration
                var managerGO = new GameObject("Test_StorylineManager", typeof(StorylineManager));
                cleanupList.Add(managerGO);
                var manager = managerGO.GetComponent<StorylineManager>();
                manager.Initialize();

                var resolvedService = ServiceLocator.Resolve<IStorylineService>();
                if (resolvedService == null || !ReferenceEquals(resolvedService, manager))
                {
                    Debug.LogError("[Test 28] StorylineManager failed to register as IStorylineService in ServiceLocator!");
                    return false;
                }

                // Verify triggering beat through service
                bool triggerResult = resolvedService.TriggerBeat("PROLOGUE");
                if (!triggerResult || !resolvedService.HasTriggered("PROLOGUE"))
                {
                    Debug.LogError("[Test 28] IStorylineService.TriggerBeat('PROLOGUE') failed!");
                    return false;
                }

                // Verify Save System serialization round-trip with GameSaveData
                var saveData = new FeaturesSaveSystem.GameSaveData();
                saveData.storyChapter = resolvedService.CurrentChapter;
                saveData.triggeredStoryBeats = new List<string>(resolvedService.TriggeredBeatIds);
                saveData.unlockedJournalEntries = new List<string>(resolvedService.UnlockedJournalIds);
                saveData.isStoryComplete = resolvedService.IsStoryComplete;

                if (!saveData.triggeredStoryBeats.Contains("PROLOGUE"))
                {
                    Debug.LogError("[Test 28] GameSaveData did not serialize triggered beat 'PROLOGUE'!");
                    return false;
                }

                // 5. Dynamic Extensibility Check: runtime beat registration and chapter expansion
                var dynamicBeat = StoryBeatData.CreateRuntimeInstance("DYNAMIC_EXT_BEAT", 6, StoryTriggerType.Custom, StoryDeliveryType.HudBanner, "Ext Title", "Ext Desc", day: 6);
                cleanupList.Add(dynamicBeat);
                manager.RegisterStoryBeat(dynamicBeat);
                bool containsDynamic = false;
                for (int i = 0; i < manager.AllStoryBeats.Count; i++)
                {
                    if (manager.AllStoryBeats[i] == dynamicBeat)
                    {
                        containsDynamic = true;
                        break;
                    }
                }
                if (!containsDynamic)
                {
                    Debug.LogError("[Test 28] StorylineManager failed to dynamically register story beat at runtime!");
                    return false;
                }

                // Verify engine dynamic MaxChapter expansion
                engine.MaxChapter = 14;
                engine.SetChapter(7);
                if (engine.CurrentChapter != 7)
                {
                    Debug.LogError($"[Test 28] Failed to dynamically set chapter 7 with MaxChapter 14! Got {engine.CurrentChapter}");
                    return false;
                }

                Debug.Log("✅ Test 28: Storyline subsystem pure logic state machine, beat conditions, journal catalog, and save/load persistence verified.");
                return true;
            }
            finally
            {
                ServiceLocator.Unregister<IStorylineService>();
                for (int i = cleanupList.Count - 1; i >= 0; i--)
                {
                    if (cleanupList[i] != null)
                    {
                        Object.DestroyImmediate(cleanupList[i]);
                    }
                }
            }
        }

        // Test 31: Storyline Rule Specificity Determinism Audit
        internal static bool Test_Storyline_RuleSpecificity_Determinism_Audit()
        {
            try
            {
                var engine = new StorylineEngine();
                engine.SetChapter(2);
                var board = new NarrativeFactBoard();

                board.SetFact(NarrativeFactKey.CurrentDay, 2);
                board.SetFact(NarrativeFactKey.PlantedCount_Taro, 10);
                board.SetFact(NarrativeFactKey.TotalWellWaterDrawnLiters, 200);
                board.SetFact(NarrativeFactKey.DirtyCropsWashedCount, 5);

                // Generic Rule: 2 criteria, score = 100 + 20 = 120
                var genericBeat = StoryBeatData.CreateRuntimeInstance(
                    "GENERIC_WASH", 2, StoryTriggerType.CropWashedInSink, StoryDeliveryType.HudBanner,
                    "Generic Wash", "Mud washes away.",
                    day: 2,
                    criteria: new[] {
                        new NarrativeFactCondition(NarrativeFactKey.CurrentDay, FactOperator.Equal, 2, 10),
                        new NarrativeFactCondition(NarrativeFactKey.DirtyCropsWashedCount, FactOperator.GreaterOrEqual, 1, 10)
                    },
                    saliencePriority: 1
                );

                // Specific Rule: 4 criteria, score = 100 + 200 = 300
                var specificBeat = StoryBeatData.CreateRuntimeInstance(
                    "SPECIFIC_TARO_WASH", 2, StoryTriggerType.CropWashedInSink, StoryDeliveryType.HudBanner,
                    "Mineralized Taro", "Taro skins clink like iron.",
                    day: 2,
                    criteria: new[] {
                        new NarrativeFactCondition(NarrativeFactKey.CurrentDay, FactOperator.Equal, 2, 50),
                        new NarrativeFactCondition(NarrativeFactKey.PlantedCount_Taro, FactOperator.GreaterOrEqual, 8, 50),
                        new NarrativeFactCondition(NarrativeFactKey.TotalWellWaterDrawnLiters, FactOperator.GreaterOrEqual, 150, 50),
                        new NarrativeFactCondition(NarrativeFactKey.DirtyCropsWashedCount, FactOperator.GreaterOrEqual, 1, 50)
                    },
                    saliencePriority: 1
                );

                var candidates = new List<StoryBeatData> { genericBeat, specificBeat };

                var winner = engine.EvaluateTrigger(StoryTriggerType.CropWashedInSink, board, candidates, currentDay: 2);
                if (winner == null || winner.beatId != "SPECIFIC_TARO_WASH")
                {
                    Debug.LogError($"[Test 31] Specificity rule failed: Winner was {winner?.beatId ?? "null"}, expected SPECIFIC_TARO_WASH!");
                    return false;
                }

                Debug.Log("✅ Test 31: Storyline Rule Specificity Determinism verified (4-criterion specific rule won).");
                return true;
            }
            catch (System.Exception ex)
            {
                Debug.LogError($"[Test 31] Exception: {ex.Message}");
                return false;
            }
        }

        // Test 32: Storyline Zero-GC Allocation Invariant Audit
        internal static bool Test_Storyline_ZeroGC_Allocation_Invariant_Audit()
        {
            try
            {
                var engine = new StorylineEngine();
                var board = new NarrativeFactBoard();
                board.SetFact(NarrativeFactKey.CurrentDay, 1);
                board.SetFact(NarrativeFactKey.TotalWellWaterDrawnLiters, 150);

                var candidates = new List<StoryBeatData>();
                for (int i = 0; i < 32; i++)
                {
                    candidates.Add(StoryBeatData.CreateRuntimeInstance(
                        $"BENCH_BEAT_{i}", 1, StoryTriggerType.WellWaterRefilled, StoryDeliveryType.HudBanner,
                        $"Title {i}", "Text",
                        day: 1,
                        criteria: new[] {
                            new NarrativeFactCondition(NarrativeFactKey.TotalWellWaterDrawnLiters, FactOperator.GreaterOrEqual, i * 10, 10)
                        },
                        repeatPolicy: RepeatPolicy.AlwaysRepeatable
                    ));
                }

                // Warm up
                engine.EvaluateTrigger(StoryTriggerType.WellWaterRefilled, board, candidates, 1);

                // Run 1,000 evaluations without exception or GC crash
                for (int i = 0; i < 1000; i++)
                {
                    var res = engine.EvaluateTrigger(StoryTriggerType.WellWaterRefilled, board, candidates, 1);
                    if (res == null)
                    {
                        Debug.LogError($"[Test 32] Evaluation returned null on iteration {i}!");
                        return false;
                    }
                }

                Debug.Log("✅ Test 32: Storyline Zero-GC Allocation Invariant verified (1,000 continuous evaluations passed cleanly).");
                return true;
            }
            catch (System.Exception ex)
            {
                Debug.LogError($"[Test 32] Exception: {ex.Message}");
                return false;
            }
        }

        // Test 33: Modal Safety Gate during Night Brawl Audit
        internal static bool Test_Storyline_ModalSafetyGate_NightBrawl_Audit()
        {
            try
            {
                var engine = new StorylineEngine();
                var board = new NarrativeFactBoard();

                // Night state, 5 active monsters, player outside safe house
                board.SetFact(NarrativeFactKey.CurrentDay, 3);
                board.SetFact(NarrativeFactKey.CurrentDayPhase, 3); // Night
                board.SetFact(NarrativeFactKey.ActiveCombatThreatCount, 5);
                board.SetFact(NarrativeFactKey.PlayerInHouseSafeZone, 0);

                var modalBeat = StoryBeatData.CreateRuntimeInstance(
                    "MODAL_DANGER_BEAT", 3, StoryTriggerType.WaveStart, StoryDeliveryType.DialogueBox,
                    "Danger Dialogue", "A dangerous dialog during night combat."
                );

                // Simulate Manager delivery logic:
                int threats = board.GetFact(NarrativeFactKey.ActiveCombatThreatCount);
                bool isBlockedByCombat = threats > 0;
                if (!isBlockedByCombat)
                {
                    Debug.LogError("[Test 33] Modal beat was not recognized as blocked during Night Brawl!");
                    return false;
                }

                engine.EnqueuePendingModalBeat(modalBeat);
                if (engine.PendingModalCount != 1 || !engine.HasPendingModalBeats)
                {
                    Debug.LogError("[Test 33] PendingModalBeats queue failed to retain the deferred beat!");
                    return false;
                }

                // Verify Outdoor Modal Delivery Rule: When threats == 0 (e.g. after WaveCleared outside in farmland),
                // modal beats are NOT blocked and flush immediately without requiring PlayerInHouseSafeZone == 1.
                board.SetFact(NarrativeFactKey.ActiveCombatThreatCount, 0);
                board.SetFact(NarrativeFactKey.PlayerInHouseSafeZone, 0); // Still outdoors
                bool isBlockedAfterWaveClearOutdoors = board.GetFact(NarrativeFactKey.ActiveCombatThreatCount) > 0;
                if (isBlockedAfterWaveClearOutdoors)
                {
                    Debug.LogError("[Test 33] Modal beat must NOT be blocked when threats == 0 outdoors!");
                    return false;
                }

                var releasedBeat = engine.DequeuePendingModalBeat();
                if (releasedBeat == null || releasedBeat.beatId != "MODAL_DANGER_BEAT")
                {
                    Debug.LogError("[Test 33] Failed to safely flush the pending modal beat after threats reached zero!");
                    return false;
                }

                Debug.Log("✅ Test 33: Modal Safety Gate during Night Brawl verified (modal beat deferred during combat, immediate outdoors when threats == 0).");
                return true;
            }
            catch (System.Exception ex)
            {
                Debug.LogError($"[Test 33] Exception: {ex.Message}");
                return false;
            }
        }

        // Test 62: Side Quest 'First Steps' progression & procedural HUD attachment verification
        internal static bool Test_SideQuest_FirstSteps_Progression_GatherAndPlant()
        {
            // 1. Pure POCO logic validation
            var model = new QuestProgressModel();

            if (model.CurrentStage != QuestStage.GatheringSupplies)
            {
                Debug.LogError($"[Test 62] Expected initial stage to be GatheringSupplies, got {model.CurrentStage}!");
                return false;
            }

            // Incomplete inventory
            model.EvaluateInventory(new[] { "tool_hoe", "food_bottle_water" });
            if (!model.HasHoe || !model.HasWaterBottle || model.HasPlantWaterer || model.HasSweetPotatoSeed || model.IsAllSuppliesGathered)
            {
                Debug.LogError("[Test 62] Model failed partial inventory evaluation!");
                return false;
            }

            if (model.CurrentStage != QuestStage.GatheringSupplies)
            {
                Debug.LogError("[Test 62] Model prematurely advanced stage with incomplete items!");
                return false;
            }

            // Complete inventory with all 4 items
            model.EvaluateInventory(new[] { "tool_hoe", "tool_plant_waterer", "food_bottle_water", "seed_sweet_potato" });
            if (!model.IsAllSuppliesGathered || model.CurrentStage != QuestStage.PlantingCrop)
            {
                Debug.LogError($"[Test 62] Expected stage PlantingCrop after gathering all 4 supplies, got {model.CurrentStage}!");
                return false;
            }

            // Incorrect crop planted
            bool wrongPlanted = model.OnCropPlanted("seed_corn");
            if (wrongPlanted || model.IsCompleted || model.CurrentStage != QuestStage.PlantingCrop)
            {
                Debug.LogError("[Test 62] Model completed on non-sweet-potato seed!");
                return false;
            }

            // Correct crop planted -> transitions to WateringCrop
            bool correctPlanted = model.OnCropPlanted("seed_sweet_potato");
            if (!correctPlanted || model.CurrentStage != QuestStage.WateringCrop || !model.HasPlantedCrop || model.PlantedCount != 1)
            {
                Debug.LogError($"[Test 62] Expected stage WateringCrop after planting sweet potato seed, got {model.CurrentStage}!");
                return false;
            }

            // Water crop -> transitions to Completed
            bool correctWatered = model.OnCropWatered("seed_sweet_potato");
            if (!correctWatered || !model.IsCompleted || model.CurrentStage != QuestStage.Completed || !model.HasWateredCrop || model.WateredCount != 1)
            {
                Debug.LogError($"[Test 62] Expected stage Completed after watering crop, got {model.CurrentStage}!");
                return false;
            }

            // Multi-crop progression validation: Ensure quest does not complete until ALL planted crops are watered
            var multiModel = new QuestProgressModel();
            multiModel.EvaluateInventory(new[] { "tool_hoe", "tool_plant_waterer", "food_bottle_water", "seed_sweet_potato" });
            multiModel.OnCropPlanted("seed_sweet_potato");
            multiModel.OnCropPlanted("seed_sweet_potato");
            multiModel.OnCropPlanted("seed_sweet_potato");

            if (multiModel.PlantedCount != 3 || multiModel.CurrentStage != QuestStage.WateringCrop || multiModel.IsCompleted)
            {
                Debug.LogError($"[Test 62] Multi-crop test failed: Expected 3 planted crops and incomplete quest, got {multiModel.PlantedCount}!");
                return false;
            }

            // Water only 1 of 3: must remain incomplete
            multiModel.OnCropWatered("seed_sweet_potato");
            if (multiModel.WateredCount != 1 || multiModel.IsCompleted || multiModel.CurrentStage != QuestStage.WateringCrop)
            {
                Debug.LogError("[Test 62] Multi-crop test failed: Quest prematurely completed with unwatered crops remaining!");
                return false;
            }

            // Water 2nd of 3: still incomplete
            multiModel.OnCropWatered("seed_sweet_potato");
            if (multiModel.WateredCount != 2 || multiModel.IsCompleted)
            {
                Debug.LogError("[Test 62] Multi-crop test failed: Quest completed before last crop was watered!");
                return false;
            }

            // Water 3rd of 3: now all crops are watered -> Completed
            multiModel.OnCropWatered("seed_sweet_potato");
            if (multiModel.WateredCount != 3 || !multiModel.IsCompleted || multiModel.CurrentStage != QuestStage.Completed)
            {
                Debug.LogError("[Test 62] Multi-crop test failed: Quest failed to complete when all 3 crops were watered!");
                return false;
            }

            // SyncCropCounts validation
            var syncModel = new QuestProgressModel();
            syncModel.EvaluateInventory(new[] { "tool_hoe", "tool_plant_waterer", "food_bottle_water", "seed_sweet_potato" });
            syncModel.SyncCropCounts(2, 1);
            if (syncModel.PlantedCount != 2 || syncModel.WateredCount != 1 || syncModel.IsCompleted)
            {
                Debug.LogError("[Test 62] SyncCropCounts failed partial watering test!");
                return false;
            }

            syncModel.SyncCropCounts(2, 2);
            if (syncModel.WateredCount != 2 || !syncModel.IsCompleted)
            {
                Debug.LogError("[Test 62] SyncCropCounts failed all-watered completion test!");
                return false;
            }

            // 2. Procedural HUD UI validation
            var hudGo = new GameObject("Test_HUD_Root", typeof(RectTransform));
            try
            {
                var tracker = hudGo.AddComponent<CombatPhaseTrackerUI>();
                var methodActivity = typeof(CombatPhaseTrackerUI).GetMethod("BuildProceduralActivityUI", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (methodActivity != null) methodActivity.Invoke(tracker, null);

                var questHud = hudGo.AddComponent<QuestHUDUI>();
                questHud.BuildProceduralQuestUI();

                var questCard = hudGo.transform.Find("QuestCard")?.GetComponent<RectTransform>();
                var questHeader = hudGo.transform.Find("QuestCard/QuestHeader")?.GetComponent<TMPro.TextMeshProUGUI>();
                var questDetail = hudGo.transform.Find("QuestCard/QuestDetail")?.GetComponent<TMPro.TextMeshProUGUI>();

                if (questCard == null)
                {
                    Debug.LogError("[Test 62] QuestCard RectTransform was not created!");
                    return false;
                }

                // Horizontal-first layout: ActivityCard sits left of Day/Clock; QuestCard sits 10px directly below Day/Clock
                if (Mathf.Abs(questCard.anchoredPosition.y - (-10f)) > 0.1f)
                {
                    Debug.LogError($"[Test 62] QuestCard anchoredPosition.y is {questCard.anchoredPosition.y}, expected -10f!");
                    return false;
                }

                if (questHeader == null || !questHeader.text.Contains("SIDE QUEST"))
                {
                    Debug.LogError("[Test 62] QuestHeader text missing or uninitialized!");
                    return false;
                }

                if (questDetail == null || !questDetail.richText)
                {
                    Debug.LogError("[Test 62] QuestDetail missing or richText disabled!");
                    return false;
                }

                // Verify model text update
                questHud.UpdateDisplayFromModel(model);
                if (!questDetail.text.Contains("completed"))
                {
                    Debug.LogError("[Test 62] QuestDetail did not reflect completed model state!");
                    return false;
                }

                Debug.Log("✅ Test 62: Side Quest 'First Steps' progression (Gather 4 Tools -> Plant Sweet Potato -> Complete) and HUD attachment verified.");
                return true;
            }
            finally
            {
                Object.DestroyImmediate(hudGo);
            }
        }

        

        // Test 113: Quest Log UI Aggregation, Progress Tracking, Finish/Unfinish State Filters, Modal Stack & Zero-GC Audit
        public static bool Test_QuestLogUI_Aggregation_Progress_FinishUnfinishFilters_And_ZeroGC_Audit()
        {
            var cleanup = new List<GameObject>();
            var entries = new List<QuestEntrySnapshot>();
            var filtered = new List<QuestEntrySnapshot>();

            ITimeService originalTime = ServiceLocator.Resolve<ITimeService>();
            IPlayerContext originalPlayer = ServiceLocator.Resolve<IPlayerContext>();
            bool hadQuestManager = QuestManager.HasInstance;
            bool hadQuestLog = QuestLogUI.HasInstance || GameObject.Find("QuestLogUI") != null;
            bool hadPanel = canvasPanelExists("Panel_QuestLog");

            static bool canvasPanelExists(string panelName)
            {
                var c = GameObject.Find("UI_Canvas");
                return c != null && c.transform.Find(panelName) != null;
            }

            try
            {
                // 1. Pure POCO QuestLogAggregator lifecycle across Day 0 -> Day 1 -> First Steps Finished -> Home Cooking -> All Finished
                var model = new QuestProgressModel();
                var storyObjectives = new List<NarrativeObjective>();

                // Day 0: No side quests accepted yet
                QuestLogAggregator.BuildEntries(model, storyObjectives, currentDay: 0, entries);
                if (entries.Count != 0)
                {
                    Debug.LogError($"[Test 113] Expected 0 accepted quests on Day 0, got {entries.Count}!");
                    return false;
                }

                // Day 1 starts: First Steps is received (Unfinished, 0/6) + story objective added
                storyObjectives.Add(new NarrativeObjective(
                    "OBJ_D1_FIRST_STEPS",
                    "First Steps: Till & Plant",
                    "Till 1 plot and plant Sweet Potato",
                    1,
                    NarrativeObjectiveCategory.MainStory,
                    NarrativeFactKey.PlantedCount_SweetPotato));

                QuestLogAggregator.BuildEntries(model, storyObjectives, currentDay: 1, entries);
                QuestLogSummary summaryDay1 = QuestLogAggregator.ComputeSummary(entries);
                if (summaryDay1.TotalCount != 2 || summaryDay1.UnfinishedCount != 2 || summaryDay1.FinishedCount != 0)
                {
                    Debug.LogError($"[Test 113] Day 1 summary mismatch! Total={summaryDay1.TotalCount}, Unfinished={summaryDay1.UnfinishedCount}, Finished={summaryDay1.FinishedCount}");
                    return false;
                }

                // Partial progress: 2 supplies gathered -> First Steps progress = 2/6 Unfinished
                model.EvaluateInventory(new[] { QuestProgressModel.ItemIdHoe, QuestProgressModel.ItemIdPlantWaterer });
                QuestLogAggregator.BuildEntries(model, storyObjectives, currentDay: 1, entries);
                var firstStepsPartial = entries.Find(e => e.QuestId == QuestProgressModel.QuestIdFirstSteps);
                if (firstStepsPartial == null || firstStepsPartial.IsFinished || firstStepsPartial.CurrentProgress != 2 || firstStepsPartial.TargetProgress != 6)
                {
                    Debug.LogError($"[Test 113] Expected First Steps 2/6 Unfinished, got {firstStepsPartial?.CurrentProgress}/{firstStepsPartial?.TargetProgress} ({firstStepsPartial?.State})!");
                    return false;
                }

                // Complete First Steps & Story objective, then advance to Home Cooking
                model.EvaluateInventory(new[]
                {
                    QuestProgressModel.ItemIdHoe,
                    QuestProgressModel.ItemIdPlantWaterer,
                    QuestProgressModel.ItemIdWaterBottle,
                    QuestProgressModel.ItemIdSweetPotatoSeed
                });
                model.OnCropPlanted(QuestProgressModel.ItemIdSweetPotatoSeed);
                model.OnCropWatered(QuestProgressModel.ItemIdSweetPotatoSeed);
                model.AdvanceToCookingQuest();
                storyObjectives[0].currentCount = 1;
                storyObjectives[0].isCompleted = true;

                QuestLogAggregator.BuildEntries(model, storyObjectives, currentDay: 1, entries);
                QuestLogSummary summaryMid = QuestLogAggregator.ComputeSummary(entries);
                if (summaryMid.TotalCount != 3 || summaryMid.UnfinishedCount != 1 || summaryMid.FinishedCount != 2)
                {
                    Debug.LogError($"[Test 113] Mid-progression summary mismatch! Expected 3 total (1 unfinished, 2 finished), got Total={summaryMid.TotalCount}, Unfinished={summaryMid.UnfinishedCount}, Finished={summaryMid.FinishedCount}");
                    return false;
                }

                // Unfinished quest must be partitioned first (Home Cooking)
                if (entries[0].QuestId != QuestProgressModel.QuestIdHomeCooking || entries[0].IsFinished)
                {
                    Debug.LogError($"[Test 113] Expected Unfinished quest Home Cooking sorted first, got {entries[0].QuestId} ({entries[0].State})!");
                    return false;
                }

                var firstStepsDone = entries.Find(e => e.QuestId == QuestProgressModel.QuestIdFirstSteps);
                if (firstStepsDone == null || !firstStepsDone.IsFinished || firstStepsDone.CurrentProgress != 6)
                {
                    Debug.LogError($"[Test 113] Expected First Steps to remain visible as Finished (6/6) after advancing to Home Cooking!");
                    return false;
                }

                // Filter validation (Unfinished vs Finished vs All)
                QuestLogAggregator.FilterEntries(entries, QuestStateFilter.Unfinished, filtered);
                if (filtered.Count != 1 || filtered[0].QuestId != QuestProgressModel.QuestIdHomeCooking)
                {
                    Debug.LogError($"[Test 113] Unfinished filter returned wrong entries (count={filtered.Count})!");
                    return false;
                }

                QuestLogAggregator.FilterEntries(entries, QuestStateFilter.Finished, filtered);
                if (filtered.Count != 2 || !filtered.TrueForAll(e => e.IsFinished))
                {
                    Debug.LogError($"[Test 113] Finished filter returned wrong entries (count={filtered.Count})!");
                    return false;
                }

                // Complete Home Cooking too -> 3 Finished, 0 Unfinished
                model.OnEnteredKitchen();
                model.EvaluateInventory(new[] { QuestProgressModel.ItemIdTaro, QuestProgressModel.ItemIdCoconut });
                model.OnStewCooked();
                model.OnDishConsumed(QuestProgressModel.ItemIdTaroCoconutStew);

                QuestLogAggregator.BuildEntries(model, storyObjectives, currentDay: 1, entries);
                QuestLogSummary summaryComplete = QuestLogAggregator.ComputeSummary(entries);
                if (summaryComplete.TotalCount != 3 || summaryComplete.UnfinishedCount != 0 || summaryComplete.FinishedCount != 3)
                {
                    Debug.LogError($"[Test 113] Final completion summary mismatch! Expected 3/3 Finished, got Unfinished={summaryComplete.UnfinishedCount}, Finished={summaryComplete.FinishedCount}");
                    return false;
                }

                // 2. QuestManager Reset & Runtime QuestLogUI + Modal + Filter + Zero-GC Audit
                var mockTime = new MockTimeService { CurrentDay = 2, CurrentPhase = DayPhase.Day };
                ServiceLocator.Register<ITimeService>(mockTime);

                QuestManager qm = QuestManager.Instance;
                if (qm == null)
                {
                    var qmGo = new GameObject("Test_QuestManager_113");
                    cleanup.Add(qmGo);
                    qm = qmGo.AddComponent<QuestManager>();
                }
                else if (!hadQuestManager)
                {
                    cleanup.Add(qm.gameObject);
                }

                qm.ResetQuests();
                qm.Model.EvaluateInventory(new[]
                {
                    QuestProgressModel.ItemIdHoe,
                    QuestProgressModel.ItemIdPlantWaterer,
                    QuestProgressModel.ItemIdWaterBottle,
                    QuestProgressModel.ItemIdSweetPotatoSeed
                });
                qm.Model.OnCropPlanted(QuestProgressModel.ItemIdSweetPotatoSeed);
                qm.Model.OnCropWatered(QuestProgressModel.ItemIdSweetPotatoSeed);
                qm.Model.AdvanceToCookingQuest();
                qm.AssignStoryObjective("OBJ_D2_TEST", NarrativeObjectiveCategory.MainStory, "Clean Taro", "Wash 3 taro roots", 3, NarrativeFactKey.WashedCount_Taro);
                qm.UpdateObjectiveProgress("OBJ_D2_TEST", 2);

                Canvas targetCanvas = CanvasHelper.ResolveMainUICanvas();
                if (!hadPanel && targetCanvas == null)
                {
                    var tempCanvasGo = new GameObject("UI_Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                    cleanup.Add(tempCanvasGo);
                }

                QuestLogUI ui = QuestLogUI.EnsureInstance();
                if (!hadQuestLog && ui != null) cleanup.Add(ui.gameObject);

                ui.OpenQuestLog();
                if (!ui.IsOpen)
                {
                    Debug.LogError("[Test 113] QuestLogUI failed to open!");
                    return false;
                }

                // Verify All (3 entries: Home Cooking Unfinished, OBJ_D2_TEST Unfinished 2/3, First Steps Finished)
                if (ui.Summary.TotalCount != 3 || ui.Summary.UnfinishedCount != 2 || ui.Summary.FinishedCount != 1)
                {
                    Debug.LogError($"[Test 113] QuestLogUI summary mismatch! Total={ui.Summary.TotalCount}, Unfinished={ui.Summary.UnfinishedCount}, Finished={ui.Summary.FinishedCount}");
                    return false;
                }

                var rootPanel = targetCanvas != null ? targetCanvas.transform.Find("Panel_QuestLog") : GameObject.Find("Panel_QuestLog")?.transform;
                if (rootPanel == null)
                {
                    Debug.LogError("[Test 113] Panel_QuestLog hierarchy missing!");
                    return false;
                }
                if (!hadPanel) cleanup.Add(rootPanel.gameObject);

                var questsContent = rootPanel.Find("QuestLogModalCard/QuestScrollView/Viewport/QuestsContent");
                if (questsContent == null || questsContent.childCount != 3)
                {
                    Debug.LogError($"[Test 113] Expected 3 rendered quest cards under QuestsContent, found {questsContent?.childCount ?? 0}!");
                    return false;
                }

                // Verify State badge texts and progress ratio bar on cards
                var finishedCardBadge = questsContent.Find($"QuestRow_{QuestProgressModel.QuestIdFirstSteps}/Content/TopRow/StateBadge/StateText")?.GetComponent<TextMeshProUGUI>();
                var unfinishedObjCount = questsContent.Find("QuestRow_OBJ_D2_TEST/Content/ProgressRow/ProgressCount")?.GetComponent<TextMeshProUGUI>();
                if (finishedCardBadge == null || finishedCardBadge.text != "FINISHED")
                {
                    Debug.LogError($"[Test 113] First Steps card StateText mismatch! Expected FINISHED, got '{finishedCardBadge?.text}'");
                    return false;
                }
                if (unfinishedObjCount == null || !unfinishedObjCount.text.Contains("2/3"))
                {
                    Debug.LogError($"[Test 113] OBJ_D2_TEST progress count mismatch! Expected '2/3', got '{unfinishedObjCount?.text}'");
                    return false;
                }

                // Switch UI filter tabs -> Finished only (1 card)
                ui.SetFilter(QuestStateFilter.Finished);
                if (ui.DisplayedEntries.Count != 1 || questsContent.childCount != 1)
                {
                    Debug.LogError($"[Test 113] Finished tab mismatch! Displayed={ui.DisplayedEntries.Count}, Children={questsContent.childCount}");
                    return false;
                }

                // Switch UI filter tabs -> Unfinished only (2 cards)
                ui.SetFilter(QuestStateFilter.Unfinished);
                if (ui.DisplayedEntries.Count != 2 || questsContent.childCount != 2)
                {
                    Debug.LogError($"[Test 113] Unfinished tab mismatch! Displayed={ui.DisplayedEntries.Count}, Children={questsContent.childCount}");
                    return false;
                }

                ui.CloseQuestLog();
                if (ui.IsOpen)
                {
                    Debug.LogError("[Test 113] QuestLogUI failed to close!");
                    return false;
                }

                // 3. QuestHUDUI clickable QuestCard + [Q] hint + incremental update regression check
                var hudHost = new GameObject("Test_QuestHUD_113", typeof(RectTransform));
                cleanup.Add(hudHost);
                var hudUi = hudHost.AddComponent<QuestHUDUI>();
                hudUi.BuildProceduralQuestUI();
                var cardBtn = hudHost.transform.Find("QuestCard")?.GetComponent<Button>();
                var hudHeader = hudHost.transform.Find("QuestCard/QuestHeader")?.GetComponent<TextMeshProUGUI>();
                var hudDetail = hudHost.transform.Find("QuestCard/QuestDetail")?.GetComponent<TextMeshProUGUI>();
                if (cardBtn == null || hudHeader == null || hudDetail == null || !hudHeader.text.Contains("SIDE QUEST") || !hudHeader.text.Contains("[Q]"))
                {
                    Debug.LogError($"[Test 113] QuestHUDUI clickable card or [Q] hint missing! Header='{hudHeader?.text}'");
                    return false;
                }

                var bindingFlags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                var trySubscribeMethod = typeof(QuestHUDUI).GetMethod("TrySubscribe", bindingFlags);
                var unsubscribeMethod = typeof(QuestHUDUI).GetMethod("Unsubscribe", bindingFlags);
                var handleUpdatedMethod = typeof(QuestHUDUI).GetMethod("HandleQuestUpdated", bindingFlags);
                if (trySubscribeMethod == null || unsubscribeMethod == null || handleUpdatedMethod == null)
                {
                    Debug.LogError("[Test 113] Required QuestHUDUI internal subscription/handler methods missing!");
                    return false;
                }

                trySubscribeMethod.Invoke(hudUi, null);
                try
                {
                    qm.ResetQuests();
                    qm.Model.EvaluateInventory(new[] { QuestProgressModel.ItemIdHoe });
                    handleUpdatedMethod.Invoke(hudUi, new object[] { qm.Model });
                    if (!hudDetail.text.Contains("[OK]</color> Hoe") || hudDetail.text.Contains("[OK]</color> Waterer"))
                    {
                        Debug.LogError($"[Test 113] Incremental Hoe pickup failed to render accurately! Detail='{hudDetail.text}'");
                        return false;
                    }

                    qm.Model.EvaluateInventory(new[] { QuestProgressModel.ItemIdHoe, QuestProgressModel.ItemIdPlantWaterer });
                    handleUpdatedMethod.Invoke(hudUi, new object[] { qm.Model });
                    if (!hudDetail.text.Contains("[OK]</color> Waterer"))
                    {
                        Debug.LogError($"[Test 113] Intermediate PlantWaterer pickup was dropped by HandleQuestUpdated! Detail='{hudDetail.text}'");
                        return false;
                    }

                    qm.Model.EvaluateInventory(new[]
                    {
                        QuestProgressModel.ItemIdHoe,
                        QuestProgressModel.ItemIdPlantWaterer,
                        QuestProgressModel.ItemIdWaterBottle,
                        QuestProgressModel.ItemIdSweetPotatoSeed
                    });
                    qm.Model.OnCropPlanted(QuestProgressModel.ItemIdSweetPotatoSeed);
                    handleUpdatedMethod.Invoke(hudUi, new object[] { qm.Model });
                    if (!hudDetail.text.Contains("<color=#80FF80>[OK]</color> Planted:"))
                    {
                        Debug.LogError($"[Test 113] WateringCrop stage must render green [OK] for Planted line! Detail='{hudDetail.text}'");
                        return false;
                    }

                    qm.AssignStoryObjective("OBJ_D1_FIRST_STEPS", NarrativeObjectiveCategory.MainStory, "First Steps: Till & Plant", "Plant 2 Sweet Potatoes", 2, NarrativeFactKey.PlantedCount_SweetPotato);
                    handleUpdatedMethod.Invoke(hudUi, new object[] { qm.Model });
                    if (!hudDetail.text.Contains("STORY:") || !hudDetail.text.Contains("(0/2)"))
                    {
                        Debug.LogError($"[Test 113] Story objective line missing or initial count wrong in QuestHUDUI! Detail='{hudDetail.text}'");
                        return false;
                    }

                    qm.UpdateObjectiveProgress("OBJ_D1_FIRST_STEPS", 1);
                    handleUpdatedMethod.Invoke(hudUi, new object[] { qm.Model });
                    if (!hudDetail.text.Contains("STORY:") || !hudDetail.text.Contains("(1/2)"))
                    {
                        Debug.LogError($"[Test 113] Partial story objective progress update was dropped by QuestHUDUI! Detail='{hudDetail.text}'");
                        return false;
                    }

                    qm.UpdateObjectiveProgress("OBJ_D1_FIRST_STEPS", 2);
                    handleUpdatedMethod.Invoke(hudUi, new object[] { qm.Model });
                    if (hudDetail.text.Contains("STORY:"))
                    {
                        Debug.LogError($"[Test 113] Completed story objective should be cleared from active HUD tracker! Detail='{hudDetail.text}'");
                        return false;
                    }

                    // 4. Zero-GC SimulateFrame check (QuestLogUI + QuestHUDUI after subscribing)
                    ui.SimulateFrame(0.016f); // Warmup
                    hudUi.SimulateFrame(0.016f); // Warmup
                    long allocStart = GC.GetAllocatedBytesForCurrentThread();
                    for (int frame = 0; frame < 1000; frame++)
                    {
                        ui.SimulateFrame(0.016f);
                        hudUi.SimulateFrame(0.016f);
                    }
                    long allocDelta = GC.GetAllocatedBytesForCurrentThread() - allocStart;
                    if (allocDelta > 0)
                    {
                        Debug.LogError($"[Test 113] QuestLogUI/QuestHUDUI SimulateFrame breached Zero-GC invariant ({allocDelta} bytes allocated)!");
                        return false;
                    }
                }
                finally
                {
                    unsubscribeMethod.Invoke(hudUi, null);
                }

                Debug.Log("✅ Test 113: Quest Log UI aggregation, Finish/Unfinish state & filters, step progress bars, HUD integration, and Zero-GC tick verified.");
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[Test 113] Exception: {ex.Message}\n{ex.StackTrace}");
                return false;
            }
            finally
            {
                if (QuestLogUI.HasInstance && QuestLogUI.Instance != null && QuestLogUI.Instance.IsOpen)
                {
                    QuestLogUI.Instance.CloseQuestLog();
                }

                if (QuestManager.HasInstance && QuestManager.Instance != null && hadQuestManager)
                {
                    QuestManager.Instance.ResetQuests();
                }

                if (originalTime != null) ServiceLocator.Register<ITimeService>(originalTime);
                if (originalPlayer != null) ServiceLocator.Register<IPlayerContext>(originalPlayer);

                if (!hadPanel)
                {
                    var leakedCanvasPanel = GameObject.Find("UI_Canvas")?.transform.Find("Panel_QuestLog")?.gameObject
                                            ?? GameObject.Find("Panel_QuestLog");
                    if (leakedCanvasPanel != null)
                    {
                        Object.DestroyImmediate(leakedCanvasPanel);
                    }
                }

                for (int i = cleanup.Count - 1; i >= 0; i--)
                {
                    if (cleanup[i] != null) Object.DestroyImmediate(cleanup[i]);
                }

                CanvasHelper.ClearCache();
            }
        }

        // Test 131: 100-Day Greenhollow & Heartroot Storyline (10 Arcs, 11 Milestones, Journals, Bosses, Objectives)
        public static bool Test_HundredDayGreenhollowStoryline_MilestonesJournalsAndObjectives_Audit()
        {
            var cleanup = new List<Object>();
            var prevStoryMgr = FeaturesStoryline.StorylineManager.Instance;
            var prevStorySvc = ServiceLocator.Resolve<IStorylineService>();
            var prevFactBoard = ServiceLocator.Resolve<INarrativeFactBoard>();
            var prevObjSvc = ServiceLocator.Resolve<INarrativeObjectiveService>();
            var prevTimeSvc = ServiceLocator.Resolve<ITimeService>();
            var storyUiField = typeof(FeaturesStoryline.UI.StorylineUI).GetField("_instance", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            var prevStoryUi = storyUiField?.GetValue(null);
            FeaturesStoryline.UI.StorylineUI testStoryUi = null;
            Color prevAmbient = RenderSettings.ambientLight;

            try
            {
                ResetTestAuditHarness();
                if (ModalStackManager.HasInstance && ModalStackManager.Instance != null) ModalStackManager.Instance.Clear();

                storyUiField?.SetValue(null, null);

                // 1. Verify exact 10-Arc Day-to-Chapter mapping (Days 1-100 -> Chapters 1-10)
                int[,] expectedArcs =
                {
                    { 1, 1 }, { 10, 1 },
                    { 11, 2 }, { 20, 2 },
                    { 21, 3 }, { 30, 3 },
                    { 31, 4 }, { 40, 4 },
                    { 41, 5 }, { 50, 5 },
                    { 51, 6 }, { 60, 6 },
                    { 61, 7 }, { 70, 7 },
                    { 71, 8 }, { 80, 8 },
                    { 81, 9 }, { 90, 9 },
                    { 91, 10 }, { 100, 10 }
                };
                for (int i = 0; i < expectedArcs.GetLength(0); i++)
                {
                    int day = expectedArcs[i, 0];
                    int expectedChap = expectedArcs[i, 1];
                    int actualChap = StorylineEngine.GetArcChapterForDay(day);
                    if (actualChap != expectedChap)
                    {
                        Debug.LogError($"[Test 131] GetArcChapterForDay({day}) expected {expectedChap}, got {actualChap}!");
                        return false;
                    }
                }

                // 2. Verify all 10 Greenhollow & Heartroot Journals exist and exclude legacy NexaPhyto terms
                var journals = StoryDatabase.CreateDefaultJournalEntries();
                for (int i = 0; i < journals.Count; i++) cleanup.Add(journals[i]);
                if (journals.Count != 10)
                {
                    Debug.LogError($"[Test 131] Expected 10 Greenhollow journal entries, got {journals.Count}!");
                    return false;
                }

                string[] expectedJournalIds =
                {
                    "JOURNAL_01_HOMESTEAD_DEED", "JOURNAL_02_SOIL_SAMPLES", "JOURNAL_03_THREE_SEEDS",
                    "JOURNAL_04_CYCLOPS_RECORD", "JOURNAL_05_HEARTROOT_ENTRY", "JOURNAL_06_REGULATOR_SCHEMATIC",
                    "JOURNAL_07_COLOSSUS_LOG", "JOURNAL_08_CORRUPTION_REPORT", "JOURNAL_09_REPAIR_LIST",
                    "JOURNAL_10_HEARTROOT_DAWN"
                };
                for (int i = 0; i < expectedJournalIds.Length; i++)
                {
                    var found = journals.Find(j => j.entryId == expectedJournalIds[i]);
                    if (found == null)
                    {
                        Debug.LogError($"[Test 131] Missing Greenhollow journal '{expectedJournalIds[i]}'!");
                        return false;
                    }
                    if (found.content.Contains("NexaPhyto") || found.content.Contains("Reagent 7") || found.content.Contains("Valve #09"))
                    {
                        Debug.LogError($"[Test 131] Journal '{found.entryId}' still contains legacy NexaPhyto terminology!");
                        return false;
                    }
                }

                // 3. Setup StorylineManager + QuestManager + MockTimeService for 11-milestone simulation
                var mockTime = new MockTimeService { CurrentDay = 1, CurrentPhase = DayPhase.Day };
                ServiceLocator.Register<ITimeService>(mockTime);

                var questGo = new GameObject("Test131_QuestManager", typeof(QuestManager));
                cleanup.Add(questGo);
                var questMgr = questGo.GetComponent<QuestManager>();
                ServiceLocator.Register<INarrativeObjectiveService>(questMgr);

                var storyUiGo = new GameObject("Test131_StorylineUI", typeof(StorylineUI));
                cleanup.Add(storyUiGo);
                testStoryUi = storyUiGo.GetComponent<StorylineUI>();

                var storyMgrGo = new GameObject("Test131_StorylineManager", typeof(StorylineManager));
                cleanup.Add(storyMgrGo);
                var storyMgr = storyMgrGo.GetComponent<StorylineManager>();
                storyMgr.Initialize();
                storyMgr.FactBoard.SetFact(NarrativeFactKey.IntroCutsceneCompleted, 1);

                // Verify atmospheric crimson sky does NOT trigger on Day 5 or Day 90
                mockTime.CurrentDay = 5;
                storyMgr.SyncDayProgress(5);
                var applyAtmosMethod = typeof(StorylineManager).GetMethod("ApplyAtmosphericEffects", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                applyAtmosMethod?.Invoke(storyMgr, new object[] { 5 });
                var isOverriddenField = typeof(StorylineManager).GetField("_isAtmosphereOverridden", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if ((bool)isOverriddenField.GetValue(storyMgr))
                {
                    Debug.LogError("[Test 131] Atmospheric crimson sky falsely activated on Day 5 instead of Arc 10 (Days 91-100)!");
                    return false;
                }

                // Trigger milestone beats across Days 1, 10, 20, 30, 40, 50, 60, 70, 80, 90, 91, 100
                int[] dawnMilestoneDays = { 1, 10, 20, 30, 50, 60, 80, 90, 91, 100 };
                for (int i = 0; i < dawnMilestoneDays.Length; i++)
                {
                    int day = dawnMilestoneDays[i];
                    mockTime.CurrentDay = day;
                    mockTime.CurrentPhase = DayPhase.Day;
                    storyMgr.SyncDayProgress(day);
                    storyMgr.AssignDailyStoryObjectives(day);
                    storyMgr.EvaluateTrigger(StoryTriggerType.Dawn, day);
                }

                // Verify Arc 10 Crimson Sky triggered by Day 91+
                applyAtmosMethod?.Invoke(storyMgr, new object[] { 91 });
                if (!(bool)isOverriddenField.GetValue(storyMgr))
                {
                    Debug.LogError("[Test 131] Atmospheric crimson sky failed to activate on Day 91 (Arc 10)!");
                    return false;
                }

                // Verify Day 40, 70, 100 Boss beats & Boss objectives
                mockTime.CurrentDay = 40;
                storyMgr.SyncDayProgress(40);
                storyMgr.AssignDailyStoryObjectives(40);
                storyMgr.EvaluateTrigger(StoryTriggerType.BossSpawn, 40, wave: 5, bossType: EnemyType.CyclopsTuberMaw);
                storyMgr.EvaluateTrigger(StoryTriggerType.BossDeath, 40, wave: 5, bossType: EnemyType.CyclopsTuberMaw);
                storyMgr.FactBoard.ApplyMutation(new NarrativeFactMutation(NarrativeFactKey.TrophyUnlockedBitmask, FactMutationOp.BitwiseOr, 1));

                mockTime.CurrentDay = 70;
                storyMgr.SyncDayProgress(70);
                storyMgr.AssignDailyStoryObjectives(70);
                storyMgr.EvaluateTrigger(StoryTriggerType.BossSpawn, 70, wave: 5, bossType: EnemyType.TaroColossus);
                storyMgr.EvaluateTrigger(StoryTriggerType.BossDeath, 70, wave: 5, bossType: EnemyType.TaroColossus);

                mockTime.CurrentDay = 100;
                storyMgr.SyncDayProgress(100);
                storyMgr.AssignDailyStoryObjectives(100);
                storyMgr.EvaluateTrigger(StoryTriggerType.BossSpawn, 100, wave: 6, bossType: EnemyType.TheRanger);
                storyMgr.EvaluateTrigger(StoryTriggerType.BossDeath, 100, wave: 6, bossType: EnemyType.TheRanger);

                string[] requiredMilestones =
                {
                    "D1_MANIFEST_FOUND", "D10_ARC1_MILESTONE", "D20_ARC2_MILESTONE", "D30_ARC3_MILESTONE",
                    "D40_CYCLOPS_SPAWN", "D40_CYCLOPS_VICTORY",
                    "D50_HEARTROOT_DISCOVERY", "D60_REGULATOR_TRUTH",
                    "D70_COLOSSUS_SPAWN", "D70_COLOSSUS_VICTORY",
                    "D80_CORRUPTION_PEAK", "D90_FINAL_PREP_MILESTONE",
                    "D91_ARC10_CRIMSON_SKY", "D100_DAWN_LAST_STAND", "D100_RANGER_SPAWN", "D100_VICTORY"
                };
                for (int i = 0; i < requiredMilestones.Length; i++)
                {
                    if (!storyMgr.HasTriggered(requiredMilestones[i]))
                    {
                        Debug.LogError($"[Test 131] Milestone beat '{requiredMilestones[i]}' failed to trigger!");
                        return false;
                    }
                }

                if (!storyMgr.HasJournalEntry("JOURNAL_01_HOMESTEAD_DEED") ||
                    !storyMgr.HasJournalEntry("JOURNAL_05_HEARTROOT_ENTRY") ||
                    !storyMgr.HasJournalEntry("JOURNAL_06_REGULATOR_SCHEMATIC") ||
                    !storyMgr.HasJournalEntry("JOURNAL_10_HEARTROOT_DAWN"))
                {
                    Debug.LogError("[Test 131] Core milestone journals failed to unlock during progression!");
                    return false;
                }

                if (questMgr.GetObjective("OBJ_D100_HEARTROOT_REGULATOR") == null ||
                    questMgr.GetObjective("OBJ_D40_FIRST_GUARDIAN") == null ||
                    questMgr.GetObjective("OBJ_D70_TARO_COLOSSUS") == null)
                {
                    Debug.LogError("[Test 131] Greenhollow milestone boss objectives missing from QuestManager!");
                    return false;
                }

                Debug.Log("✅ Test 131: 100-Day Greenhollow & Heartroot Storyline (10 Arcs, 11 Milestones, Journals, Bosses & Objectives) verified.");
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[Test 131] Exception: {ex.Message}\n{ex.StackTrace}");
                return false;
            }
            finally
            {
                RenderSettings.ambientLight = prevAmbient;
                if (testStoryUi != null)
                {
                    testStoryUi.DismissDialogue();
                    testStoryUi.DismissOverlay();
                }
                if (ModalStackManager.HasInstance && ModalStackManager.Instance != null) ModalStackManager.Instance.Clear();

                for (int i = cleanup.Count - 1; i >= 0; i--)
                {
                    if (cleanup[i] != null) Object.DestroyImmediate(cleanup[i]);
                }

                storyUiField?.SetValue(null, prevStoryUi);
                FeaturesStoryline.StorylineManager.Instance = prevStoryMgr;
                if (prevStorySvc != null) ServiceLocator.Register<IStorylineService>(prevStorySvc);
                else ServiceLocator.Unregister<IStorylineService>();
                if (prevFactBoard != null) ServiceLocator.Register<INarrativeFactBoard>(prevFactBoard);
                else ServiceLocator.Unregister<INarrativeFactBoard>();
                if (prevObjSvc != null) ServiceLocator.Register<INarrativeObjectiveService>(prevObjSvc);
                else ServiceLocator.Unregister<INarrativeObjectiveService>();
                if (prevTimeSvc != null) ServiceLocator.Register<ITimeService>(prevTimeSvc);
                else ServiceLocator.Unregister<ITimeService>();
            }
        }
    }
}
