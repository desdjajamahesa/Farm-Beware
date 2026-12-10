using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using FarmBeware.Core.Runtime;
using FeaturesCombat;
using FeaturesStoryline;
using FeaturesStoryline.Core;
using FeaturesStoryline.Data;
using NUnit.Framework;
using UnityEngine;

namespace FarmBeware.EditorTests
{
    [TestFixture]
    public class AuditRegressionTests_M33aStorylineManager
    {
        private static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        [Test]
        public void M33a_StorylineCoordinatorCore_JournalDeduplication_UnreadCount_MarkRead_AndReset()
        {
            var engine = new StorylineEngine();
            var coordinator = new StorylineCoordinatorCore(engine);
            var facts = new NarrativeFactBoard();

            Assert.IsTrue(coordinator.UnlockJournal("LOG_NEXAPHYTO_01"));
            Assert.IsFalse(coordinator.UnlockJournal("JOURNAL_01_WAIVER"),
                "Legacy journal aliases normalizing to JOURNAL_01_HOMESTEAD_DEED must deduplicate.");
            Assert.IsFalse(coordinator.UnlockJournal("JOURNAL_01_HOMESTEAD_DEED"));
            Assert.AreEqual(1, coordinator.UnlockedJournalCount);
            Assert.AreEqual(1, coordinator.UnreadJournalCount);
            Assert.IsTrue(coordinator.HasUnreadJournals);
            Assert.IsTrue(coordinator.HasJournalEntry("LOG_NEXAPHYTO_01"));
            Assert.IsTrue(coordinator.HasJournalEntry("JOURNAL_01_HOMESTEAD_DEED"));

            Assert.IsTrue(coordinator.UnlockJournal("JOURNAL_02_SOIL_SAMPLES"));
            Assert.AreEqual(2, coordinator.UnlockedJournalCount);
            Assert.AreEqual(2, coordinator.UnreadJournalCount);

            Assert.IsTrue(coordinator.MarkJournalRead("LOG_NEXAPHYTO_01"));
            Assert.IsFalse(coordinator.MarkJournalRead("JOURNAL_01_HOMESTEAD_DEED"),
                "Marking an already-read journal entry must be idempotent.");
            Assert.IsFalse(coordinator.MarkJournalRead("NON_EXISTENT_JOURNAL"),
                "Marking an unlocked-missing journal entry must return false.");
            Assert.AreEqual(1, coordinator.UnreadJournalCount);
            Assert.IsTrue(coordinator.IsJournalRead("JOURNAL_01_HOMESTEAD_DEED"));
            Assert.IsFalse(coordinator.IsJournalRead("JOURNAL_02_SOIL_SAMPLES"));

            facts.SetFact(NarrativeFactKey.CurrentDay, 20);
            coordinator.ResetSession(facts, resetFacts: true);
            Assert.AreEqual(0, coordinator.UnlockedJournalCount);
            Assert.AreEqual(0, coordinator.UnreadJournalCount);
            Assert.IsFalse(coordinator.HasUnreadJournals);
            Assert.AreEqual(0, facts.GetFact(NarrativeFactKey.CurrentDay));
        }

        [Test]
        public void M33a_StoryObjectiveCatalog_AndCoordinator_ArcObjectiveDispatch_AndIdempotentDeliveryGating()
        {
            var buffer = new List<DailyObjectiveSpec>(8);

            // Key campaign days & windows
            int[] sampleDays = { 1, 4, 10, 11, 20, 30, 35, 40, 50, 60, 70, 80, 90, 100 };
            foreach (int day in sampleDays)
            {
                StoryObjectiveCatalog.CollectObjectivesForDay(day, buffer);
                Assert.GreaterOrEqual(buffer.Count, 1, $"Day {day} must map to at least one objective.");
            }

            StoryObjectiveCatalog.CollectObjectivesForDay(40, buffer);
            Assert.AreEqual("OBJ_D40_FIRST_GUARDIAN", buffer[0].ObjectiveId);
            StoryObjectiveCatalog.CollectObjectivesForDay(70, buffer);
            Assert.AreEqual("OBJ_D70_TARO_COLOSSUS", buffer[0].ObjectiveId);
            StoryObjectiveCatalog.CollectObjectivesForDay(100, buffer);
            Assert.AreEqual("OBJ_D100_HEARTROOT_REGULATOR", buffer[0].ObjectiveId);

            // Milestone beat lookup
            Assert.IsTrue(StoryObjectiveCatalog.TryGetMilestoneObjective("D10_ARC1_MILESTONE", out string obj10));
            Assert.AreEqual("OBJ_D10_THE_RETURN", obj10);
            Assert.IsTrue(StoryObjectiveCatalog.TryGetMilestoneObjective("D90_FINAL_PREP_MILESTONE", out string obj90));
            Assert.AreEqual("OBJ_D90_FINAL_PREPARATION", obj90);
            Assert.IsFalse(StoryObjectiveCatalog.TryGetMilestoneObjective("UNKNOWN_BEAT", out _));

            // Crop classification
            Assert.AreEqual(StoryCropKind.SweetPotato, StoryObjectiveCatalog.ClassifyCropName("sweet_potato_seed"));
            Assert.AreEqual(StoryCropKind.Taro, StoryObjectiveCatalog.ClassifyCropName("Corrupted Taro Bulb"));
            Assert.AreEqual(StoryCropKind.Corn, StoryObjectiveCatalog.ClassifyCropName("Golden Corn"));
            Assert.AreEqual(StoryCropKind.None, StoryObjectiveCatalog.ClassifyCropName("Pebble"));

            // Boss kill directives
            BossKillDirective cyclops = StoryObjectiveCatalog.ResolveBossKill(40, EnemyType.CyclopsTuberMaw);
            Assert.IsTrue(cyclops.Matched);
            Assert.AreEqual(1, cyclops.TrophyBit);
            Assert.IsFalse(cyclops.IsFinalEndingKill);

            BossKillDirective colossus = StoryObjectiveCatalog.ResolveBossKill(70, EnemyType.TaroColossus);
            Assert.IsTrue(colossus.Matched);
            Assert.AreEqual(2, colossus.TrophyBit);
            Assert.IsFalse(colossus.IsFinalEndingKill);

            // Coordinator delivery gating + idempotency
            var engine = new StorylineEngine();
            var coordinator = new StorylineCoordinatorCore(engine);
            Assert.IsTrue(coordinator.RecordBeatTriggered("BEAT_ONCE"));
            Assert.IsFalse(coordinator.RecordBeatTriggered("BEAT_ONCE"), "RecordBeatTriggered must be idempotent.");
            Assert.IsTrue(coordinator.HasTriggered("BEAT_ONCE"));

            var dawnBeat = ScriptableObject.CreateInstance<StoryBeatData>();
            var modalBeat = ScriptableObject.CreateInstance<StoryBeatData>();
            var bossIntroBeat = ScriptableObject.CreateInstance<StoryBeatData>();
            var bannerBeat = ScriptableObject.CreateInstance<StoryBeatData>();
            try
            {
                dawnBeat.beatId = "DAWN_BEAT_D2";
                dawnBeat.triggerType = StoryTriggerType.Dawn;
                dawnBeat.triggerDay = 2;
                dawnBeat.deliveryType = StoryDeliveryType.DialogueBox;

                modalBeat.beatId = "MODAL_BEAT_D2";
                modalBeat.triggerType = StoryTriggerType.WaveCleared;
                modalBeat.triggerDay = 2;
                modalBeat.deliveryType = StoryDeliveryType.DialogueBox;

                bossIntroBeat.beatId = "BOSS_INTRO";
                bossIntroBeat.triggerType = StoryTriggerType.BossSpawn;
                bossIntroBeat.deliveryType = StoryDeliveryType.BossIntro;

                bannerBeat.beatId = "BANNER_BEAT";
                bannerBeat.triggerType = StoryTriggerType.FirstTill;
                bannerBeat.deliveryType = StoryDeliveryType.HudBanner;

                Assert.AreEqual(BeatDeliveryAction.Suppress,
                    StorylineCoordinatorCore.EvaluateDeliveryAction(dawnBeat, isNight: true, isTransitionOrCutsceneActive: false, activeCombatThreats: 0));
                Assert.AreEqual(BeatDeliveryAction.DeferCombatModal,
                    StorylineCoordinatorCore.EvaluateDeliveryAction(modalBeat, isNight: false, isTransitionOrCutsceneActive: false, activeCombatThreats: 3));
                Assert.AreEqual(BeatDeliveryAction.DispatchNow,
                    StorylineCoordinatorCore.EvaluateDeliveryAction(bossIntroBeat, isNight: true, isTransitionOrCutsceneActive: false, activeCombatThreats: 3),
                    "BossIntro beats must stay exempt from combat deferral.");
                Assert.AreEqual(BeatDeliveryAction.DeferDuringBlock,
                    StorylineCoordinatorCore.EvaluateDeliveryAction(bannerBeat, isNight: false, isTransitionOrCutsceneActive: true, activeCombatThreats: 0));

                Assert.IsTrue(coordinator.EnqueueDeferredBeat(bannerBeat));
                Assert.IsFalse(coordinator.EnqueueDeferredBeat(bannerBeat), "Non-modal deferred queue must deduplicate beatId.");
                Assert.AreEqual(1, coordinator.PendingNonModalBeatsCount);
                Assert.AreSame(bannerBeat, coordinator.DequeuePendingNonModalBeat());

                Assert.IsTrue(coordinator.EnqueueDeferredBeat(dawnBeat));
                FlushModalResult flushAtNight = coordinator.TryStepFlushModalBeat(currentDay: 2, isNight: true);
                Assert.IsNull(flushAtNight.BeatToDispatch);
                Assert.AreSame(dawnBeat, flushAtNight.DiscardedStaleBeat);
                Assert.IsFalse(coordinator.HasPendingModalBeats);
            }
            finally
            {
                Object.DestroyImmediate(dawnBeat);
                Object.DestroyImmediate(modalBeat);
                Object.DestroyImmediate(bossIntroBeat);
                Object.DestroyImmediate(bannerBeat);
            }
        }

        [Test]
        public void M33a_StorylineCoordinatorCore_PersistenceRoundTrip_AndLegacyEmptyPayloadSafety()
        {
            var sourceEngine = new StorylineEngine();
            var source = new StorylineCoordinatorCore(sourceEngine);
            var facts = new NarrativeFactBoard();

            facts.SetFact(NarrativeFactKey.CurrentDay, 40);
            facts.SetFact(NarrativeFactKey.TrophyUnlockedBitmask, 1);
            source.SyncChapterForDay(40);
            source.RecordBeatTriggered("D1_MANIFEST_FOUND");
            source.UnlockJournal("JOURNAL_01_HOMESTEAD_DEED");
            source.UnlockJournal("JOURNAL_02_SOIL_SAMPLES");
            source.MarkJournalRead("JOURNAL_01_HOMESTEAD_DEED");
            source.MarkDay100EndingCompleted();

            StorylineSavePayload snapshot = source.BuildSavePayload(facts);
            Assert.IsNotNull(snapshot);

            var targetEngine = new StorylineEngine();
            var target = new StorylineCoordinatorCore(targetEngine);
            var restoredFacts = new NarrativeFactBoard();

            // Null payload must be a safe no-op
            target.RestoreFromPayload(null, restoredFacts, null);
            Assert.AreEqual(1, target.CurrentChapter);

            // Empty legacy payload safety
            var legacyEmpty = new StorylineSavePayload(0, null, null, false, null, null, null, null, false);
            target.RestoreFromPayload(legacyEmpty, restoredFacts, null);
            Assert.AreEqual(1, target.CurrentChapter);
            Assert.AreEqual(0, target.UnlockedJournalCount);

            // Full snapshot round-trip
            target.RestoreFromPayload(snapshot, restoredFacts, null);
            Assert.AreEqual(4, target.CurrentChapter);
            Assert.IsTrue(target.HasTriggered("D1_MANIFEST_FOUND"));
            Assert.IsTrue(target.HasJournalEntry("JOURNAL_01_HOMESTEAD_DEED"));
            Assert.IsTrue(target.IsJournalRead("JOURNAL_01_HOMESTEAD_DEED"));
            Assert.IsFalse(target.IsJournalRead("JOURNAL_02_SOIL_SAMPLES"));
            Assert.AreEqual(1, target.UnreadJournalCount);
            Assert.IsTrue(target.IsStoryComplete);
            Assert.IsTrue(target.HasCompletedDay100Ending);
            Assert.AreEqual(40, restoredFacts.GetFact(NarrativeFactKey.CurrentDay));
            Assert.AreEqual(1, restoredFacts.GetFact(NarrativeFactKey.TrophyUnlockedBitmask));
        }

        [Test]
        public void M33a_StorylineManager_AggregateStaticSolidDipReflectionGuard()
        {
            string storylineDir = Path.Combine(ProjectRoot, "Assets/Scripts/Features/Storyline");
            string catalogPath = Path.Combine(storylineDir, "Core/StoryObjectiveCatalog.cs");
            string coordPath = Path.Combine(storylineDir, "Core/StorylineCoordinatorCore.cs");
            string[] managerFiles = Directory.GetFiles(storylineDir, "StorylineManager*.cs", SearchOption.TopDirectoryOnly);

            Assert.AreEqual(1, managerFiles.Length, "Expected 1 StorylineManager*.cs file.");
            Assert.IsTrue(File.Exists(catalogPath), "Expected StoryObjectiveCatalog.cs.");
            Assert.IsTrue(File.Exists(coordPath), "Expected StorylineCoordinatorCore.cs.");

            int totalLoc = 0;
            int totalInstances = 0;
            int totalSwitches = 0;
            int totalCases = 0;
            int totalCameraMain = 0;
            int totalUnsafeCoalesce = 0;

            foreach (string file in managerFiles)
            {
                string src = File.ReadAllText(file);
                totalLoc += File.ReadAllLines(file).Length;
                totalInstances += Regex.Matches(src, @"\.Instance\b").Count;
                totalSwitches += Regex.Matches(src, @"\bswitch\s*\(").Count;
                totalCases += Regex.Matches(src, @"\bcase\s+").Count;
                totalCameraMain += Regex.Matches(src, @"Camera\.main").Count;
                totalUnsafeCoalesce += Regex.Matches(src, @"FindWithTag\([^)]+\)\s*\?\?|GetComponent<[^>]+>\(\)\s*\?\?").Count;
                Assert.IsFalse(src.Contains("using System.Linq"), $"{Path.GetFileName(file)} must not import System.Linq.");
            }

            Assert.LessOrEqual(totalLoc, 1760, $"Aggregate StorylineManager*.cs LOC ({totalLoc}) must decrease substantially from baseline 1,873.");
            Assert.LessOrEqual(totalInstances, 14, $"Aggregate StorylineManager*.cs .Instance ({totalInstances}) must be <= 14 (baseline 81).");
            Assert.AreEqual(0, totalSwitches, "StorylineManager*.cs must have 0 switch statements.");
            Assert.AreEqual(0, totalCases, "StorylineManager*.cs must have 0 switch case branches.");
            Assert.AreEqual(0, totalCameraMain, "StorylineManager*.cs must have 0 Camera.main calls.");
            Assert.AreEqual(0, totalUnsafeCoalesce, "StorylineManager*.cs must have 0 UNT0007 ?? fallbacks.");
            Assert.IsFalse(File.ReadAllText(catalogPath).Contains("using System.Linq"));
            Assert.IsFalse(File.ReadAllText(coordPath).Contains("using System.Linq"));

            // Verify critical reflection, execution order, and ISP service contracts on StorylineManager
            System.Type mgrType = typeof(StorylineManager);
            var execAttr = mgrType.GetCustomAttribute<DefaultExecutionOrder>();
            Assert.IsNotNull(execAttr, "StorylineManager must retain [DefaultExecutionOrder(-800)].");
            Assert.AreEqual(-800, execAttr.order);

            Assert.IsTrue(typeof(IStorylineService).IsAssignableFrom(mgrType));
            Assert.IsTrue(typeof(IStorylineQuery).IsAssignableFrom(mgrType));
            Assert.IsTrue(typeof(IStorylineJournalService).IsAssignableFrom(mgrType));
            Assert.IsTrue(typeof(IStorylineDispatcher).IsAssignableFrom(mgrType));
            Assert.IsTrue(typeof(IStorylinePersistence).IsAssignableFrom(mgrType));
            Assert.IsTrue(typeof(IMerchantDialogueProvider).IsAssignableFrom(mgrType));

            const BindingFlags anyInstance = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            const BindingFlags anyStatic = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;

            Assert.IsNotNull(mgrType.GetMethod("ResetStaticState", anyStatic), "RC13 requires ResetStaticState().");
            Assert.IsNotNull(mgrType.GetField("_wiredEngine", anyInstance), "RC06 requires _wiredEngine.");
            Assert.IsNotNull(mgrType.GetMethod("WireEngineEvents", anyInstance), "RC06 requires WireEngineEvents().");
            Assert.IsNotNull(mgrType.GetMethod("UnwireEngineEvents", anyInstance), "RC06 requires UnwireEngineEvents().");
            Assert.IsNotNull(mgrType.GetField("_isAtmosphereOverridden", anyInstance), "Narrative tests require _isAtmosphereOverridden.");
            Assert.IsNotNull(mgrType.GetMethod("ApplyAtmosphericEffects", anyInstance), "Narrative tests require ApplyAtmosphericEffects().");
            Assert.IsNotNull(mgrType.GetMethod("HandleEnemySpawned", anyInstance), "V05Storyline tests require HandleEnemySpawned().");
            Assert.IsNotNull(mgrType.GetMethod("HandleAnyEnemyDied", anyInstance), "V05Storyline tests require HandleAnyEnemyDied().");
            Assert.IsNotNull(mgrType.GetMethod("HandleAllWavesCleared", anyInstance), "V05Storyline tests require HandleAllWavesCleared().");
        }
    }
}
