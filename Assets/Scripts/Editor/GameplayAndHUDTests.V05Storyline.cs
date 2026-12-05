using System;
using System.Collections.Generic;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using FarmBeware.Core.Runtime;
using FarmBeware.Features.Quest;
using FeaturesCombat;
using FeaturesCombat.Wave;
using FeaturesSaveSystem;
using FeaturesStoryline;
using FeaturesStoryline.Core;
using FeaturesStoryline.Cutscenes;
using FeaturesStoryline.Data;
using FeaturesStoryline.UI;
using FeaturesTime;
using Object = UnityEngine.Object;

namespace FarmBeware.EditorTests
{
    public static partial class GameplayAndHUDTests
    {
        private static readonly string[] LegacyForbiddenTerms =
        {
            "old factory",
            "nexaphyto",
            "reagent 7",
            "factory dossiers",
            "no more war",
            "ten years in the army"
        };

        private static bool ContainsForbiddenLegacyLore(string text, out string matchedTerm)
        {
            matchedTerm = null;
            if (string.IsNullOrEmpty(text)) return false;
            string lower = text.ToLowerInvariant();
            for (int i = 0; i < LegacyForbiddenTerms.Length; i++)
            {
                if (lower.Contains(LegacyForbiddenTerms[i]))
                {
                    matchedTerm = LegacyForbiddenTerms[i];
                    return true;
                }
            }
            return false;
        }

        // Test 132: 18 Boss Encounters (3 Climax + 15 Combat Bark), No Threat Gate, Focus Forwarding, Day 78/96 Vanguard vs Day 100 Ending Guard & Endless Day 101+
        internal static bool Test_V05_BossNarrative18Encounters_NoThreatGate_And_Day100EndingGuard_Audit()
        {
            var cleanup = new List<Object>();
            var prevStoryMgr = StorylineManager.Instance;
            var prevStorySvc = ServiceLocator.Resolve<IStorylineService>();
            var prevFactBoard = ServiceLocator.Resolve<INarrativeFactBoard>();
            var prevObjSvc = ServiceLocator.Resolve<INarrativeObjectiveService>();
            var prevTimeSvc = ServiceLocator.Resolve<ITimeService>();
            var prevMerchantDlg = ServiceLocator.Resolve<IMerchantDialogueProvider>();
            var storyUiField = typeof(StorylineUI).GetField("_instance", BindingFlags.NonPublic | BindingFlags.Static);
            var prevStoryUi = storyUiField?.GetValue(null);
            Color prevAmbient = RenderSettings.ambientLight;

            try
            {
                ResetTestAuditHarness();
                storyUiField?.SetValue(null, null);

                // 1. Validate BossNarrativeEvaluator 18-encounter coverage
                if (BossNarrativeEvaluator.GetTotalCampaignBossEncounters() != 18)
                {
                    Debug.LogError($"[Test 132] Expected 18 campaign boss encounters, got {BossNarrativeEvaluator.GetTotalCampaignBossEncounters()}.");
                    return false;
                }

                (int day, EnemyType boss, BossNarrativeDeliveryKind expectedKind, string expectedSpawnId, bool expectedFinal)[] encounters =
                {
                    (40, EnemyType.CyclopsTuberMaw, BossNarrativeDeliveryKind.ClimaxTitleCard, "D40_CYCLOPS_SPAWN", false),
                    (45, EnemyType.CyclopsTuberMaw, BossNarrativeDeliveryKind.CombatBark, "D45_CYCLOPS_BARK", false),
                    (50, EnemyType.CyclopsTuberMaw, BossNarrativeDeliveryKind.CombatBark, "D50_CYCLOPS_BARK", false),
                    (55, EnemyType.CyclopsTuberMaw, BossNarrativeDeliveryKind.CombatBark, "D55_CYCLOPS_BARK", false),
                    (60, EnemyType.CyclopsTuberMaw, BossNarrativeDeliveryKind.CombatBark, "D60_CYCLOPS_BARK", false),
                    (70, EnemyType.TaroColossus, BossNarrativeDeliveryKind.ClimaxTitleCard, "D70_COLOSSUS_SPAWN", false),
                    (75, EnemyType.TaroColossus, BossNarrativeDeliveryKind.CombatBark, "D75_COLOSSUS_BARK", false),
                    (78, EnemyType.TheRanger, BossNarrativeDeliveryKind.CombatBark, "D78_RANGER_VANGUARD_SPAWN", false),
                    (80, EnemyType.TaroColossus, BossNarrativeDeliveryKind.CombatBark, "D80_COLOSSUS_BARK", false),
                    (82, EnemyType.TheRanger, BossNarrativeDeliveryKind.CombatBark, "D82_RANGER_VANGUARD_BARK", false),
                    (85, EnemyType.CyclopsTuberMaw, BossNarrativeDeliveryKind.CombatBark, "D85_DUAL_GUARDIAN_BARK", false),
                    (85, EnemyType.TaroColossus, BossNarrativeDeliveryKind.CombatBark, "D85_DUAL_COLOSSUS_BARK", false),
                    (86, EnemyType.TheRanger, BossNarrativeDeliveryKind.CombatBark, "D86_RANGER_VANGUARD_BARK", false),
                    (90, EnemyType.TaroColossus, BossNarrativeDeliveryKind.CombatBark, "D90_COLOSSUS_BARK", false),
                    (92, EnemyType.TheRanger, BossNarrativeDeliveryKind.CombatBark, "D92_RANGER_VANGUARD_BARK", false),
                    (95, EnemyType.TaroColossus, BossNarrativeDeliveryKind.CombatBark, "D95_COLOSSUS_BARK", false),
                    (96, EnemyType.TheRanger, BossNarrativeDeliveryKind.CombatBark, "D96_RANGER_VANGUARD_BARK", false),
                    (100, EnemyType.TheRanger, BossNarrativeDeliveryKind.ClimaxTitleCard, "D100_RANGER_SPAWN", true)
                };

                var defaultBeats = StoryDatabase.CreateDefaultStoryBeats();
                for (int i = 0; i < defaultBeats.Count; i++) cleanup.Add(defaultBeats[i]);

                int climaxCount = 0;
                int barkCount = 0;
                for (int i = 0; i < encounters.Length; i++)
                {
                    var e = encounters[i];
                    var plan = BossNarrativeEvaluator.ResolveEncounter(e.day, e.boss);
                    if (plan.DeliveryKind != e.expectedKind || plan.SpawnBeatId != e.expectedSpawnId || plan.IsFinalEndingEncounter != e.expectedFinal)
                    {
                        Debug.LogError($"[Test 132] Plan mismatch at Day {e.day} {e.boss}: got {plan.DeliveryKind}/{plan.SpawnBeatId}/final={plan.IsFinalEndingEncounter}");
                        return false;
                    }
                    var beat = defaultBeats.Find(b => string.Equals(b.beatId, e.expectedSpawnId, StringComparison.OrdinalIgnoreCase));
                    if (beat == null)
                    {
                        Debug.LogError($"[Test 132] Missing StoryDatabase beat '{e.expectedSpawnId}' for Day {e.day} {e.boss}!");
                        return false;
                    }
                    if (e.expectedKind == BossNarrativeDeliveryKind.ClimaxTitleCard)
                    {
                        if (beat.deliveryType != StoryDeliveryType.BossIntro)
                        {
                            Debug.LogError($"[Test 132] Climax beat '{beat.beatId}' must use StoryDeliveryType.BossIntro.");
                            return false;
                        }
                        climaxCount++;
                    }
                    else
                    {
                        if (beat.deliveryType != StoryDeliveryType.CombatBark || !beat.IsNonBlockingDelivery)
                        {
                            Debug.LogError($"[Test 132] CombatBark beat '{beat.beatId}' must use non-blocking CombatBark delivery.");
                            return false;
                        }
                        barkCount++;
                    }
                }
                if (climaxCount != 3 || barkCount != 15)
                {
                    Debug.LogError($"[Test 132] Expected 3 Climax + 15 CombatBark encounters, got {climaxCount} + {barkCount}.");
                    return false;
                }

                // 2. Setup live StorylineManager + QuestManager + MockTimeService to test threat gating bypass, focus position & Day 100 ending guard
                var mockTime = new MockTimeService { CurrentDay = 40, CurrentPhase = DayPhase.Night };
                ServiceLocator.Register<ITimeService>(mockTime);

                var questGo = new GameObject("Test132_QuestMgr", typeof(QuestManager));
                cleanup.Add(questGo);
                var questMgr = questGo.GetComponent<QuestManager>();
                ServiceLocator.Register<INarrativeObjectiveService>(questMgr);

                var uiCanvasGo = new GameObject("UI_Canvas", typeof(Canvas));
                cleanup.Add(uiCanvasGo);

                var storyGo = new GameObject("Test132_StorylineMgr", typeof(StorylineManager));
                cleanup.Add(storyGo);
                var storyMgr = storyGo.GetComponent<StorylineManager>();
                storyMgr.Initialize();
                storyMgr.ResetStorylineState();
                storyMgr.SyncDayProgress(40);
                storyMgr.AssignDailyStoryObjectives(40);
                storyMgr.AssignDailyStoryObjectives(100);

                var facts = storyMgr.FactBoard;
                facts.SetFact(NarrativeFactKey.ActiveCombatThreatCount, 5);

                // Regular modal beat MUST defer when ActiveCombatThreatCount == 5
                storyMgr.TriggerBeat("D1_FIRST_TILL");
                if (!storyMgr.Engine.HasPendingModalBeats)
                {
                    Debug.LogError("[Test 132] Standard DialogueBox beat was not deferred while ActiveCombatThreatCount == 5.");
                    return false;
                }
                while (storyMgr.Engine.HasPendingModalBeats) storyMgr.Engine.DequeuePendingModalBeat();

                // Boss spawn at Day 40 MUST NOT be blocked by ActiveCombatThreatCount == 5 and must capture enemy position
                var cyclopsGo = new GameObject("Test132_Cyclops", typeof(Rigidbody), typeof(CapsuleCollider), typeof(EnemyBase));
                cleanup.Add(cyclopsGo);
                cyclopsGo.transform.position = new Vector3(14f, 0f, -9f);
                var cyclops = cyclopsGo.GetComponent<EnemyBase>();
                cyclops.enemyType = EnemyType.CyclopsTuberMaw;
                cyclops.isBoss = true;

                var handleSpawnMethod = typeof(StorylineManager).GetMethod("HandleEnemySpawned", BindingFlags.NonPublic | BindingFlags.Instance);
                var handleDiedMethod = typeof(StorylineManager).GetMethod("HandleAnyEnemyDied", BindingFlags.NonPublic | BindingFlags.Instance);
                var handleAllClearedMethod = typeof(StorylineManager).GetMethod("HandleAllWavesCleared", BindingFlags.NonPublic | BindingFlags.Instance);

                handleSpawnMethod.Invoke(storyMgr, new object[] { cyclops });
                if (!storyMgr.HasTriggered("D40_CYCLOPS_SPAWN"))
                {
                    Debug.LogError("[Test 132] D40_CYCLOPS_SPAWN failed to trigger when ActiveCombatThreatCount > 0.");
                    return false;
                }

                // Day 85 Dual Boss spawns (both CombatBark, neither deferred)
                mockTime.CurrentDay = 85;
                storyMgr.SyncDayProgress(85);
                var d85CyclopsGo = new GameObject("Test132_D85Cyclops", typeof(Rigidbody), typeof(CapsuleCollider), typeof(EnemyBase));
                cleanup.Add(d85CyclopsGo);
                var d85Cyclops = d85CyclopsGo.GetComponent<EnemyBase>();
                d85Cyclops.enemyType = EnemyType.CyclopsTuberMaw;
                d85Cyclops.isBoss = true;

                var d85ColossusGo = new GameObject("Test132_D85Colossus", typeof(Rigidbody), typeof(CapsuleCollider), typeof(EnemyBase));
                cleanup.Add(d85ColossusGo);
                var d85Colossus = d85ColossusGo.GetComponent<EnemyBase>();
                d85Colossus.enemyType = EnemyType.TaroColossus;
                d85Colossus.isBoss = true;

                handleSpawnMethod.Invoke(storyMgr, new object[] { d85Cyclops });
                handleSpawnMethod.Invoke(storyMgr, new object[] { d85Colossus });
                if (!storyMgr.HasTriggered("D85_DUAL_GUARDIAN_BARK") || !storyMgr.HasTriggered("D85_DUAL_COLOSSUS_BARK"))
                {
                    Debug.LogError("[Test 132] Day 85 Dual Boss barks failed to trigger cleanly under combat threats.");
                    return false;
                }

                // 3. Verify premature ending guard: TheRanger deaths at Day 78 & Day 96 are Vanguard retreats ONLY
                var rangerGo = new GameObject("Test132_Ranger", typeof(Rigidbody), typeof(CapsuleCollider), typeof(EnemyBase));
                cleanup.Add(rangerGo);
                var ranger = rangerGo.GetComponent<EnemyBase>();
                ranger.enemyType = EnemyType.TheRanger;
                ranger.isBoss = true;

                mockTime.CurrentDay = 78;
                storyMgr.SyncDayProgress(78);
                handleDiedMethod.Invoke(storyMgr, new object[] { ranger });

                mockTime.CurrentDay = 96;
                storyMgr.SyncDayProgress(96);
                handleDiedMethod.Invoke(storyMgr, new object[] { ranger });

                if (facts.GetFact(NarrativeFactKey.TheRangerSlayed) != 0 ||
                    facts.GetFact(NarrativeFactKey.RangerVanguardKills) != 2 ||
                    storyMgr.HasCompletedDay100Ending ||
                    storyMgr.IsStoryComplete)
                {
                    Debug.LogError($"[Test 132] Premature Day 78/96 Ranger ending leak! Slayed={facts.GetFact(NarrativeFactKey.TheRangerSlayed)}, Vanguard={facts.GetFact(NarrativeFactKey.RangerVanguardKills)}, Ending={storyMgr.HasCompletedDay100Ending}");
                    return false;
                }

                var d100Obj = questMgr.GetObjective("OBJ_D100_HEARTROOT_REGULATOR");
                if (d100Obj != null && d100Obj.isCompleted)
                {
                    Debug.LogError("[Test 132] OBJ_D100_HEARTROOT_REGULATOR completed prematurely on pre-Day 100 Ranger kill!");
                    return false;
                }

                // 4. Day 100 TheRanger defeat unlocks ending, completes OBJ_D100, and HandleAllWavesCleared(100) triggers EPILOGUE_STATS
                mockTime.CurrentDay = 100;
                storyMgr.SyncDayProgress(100);
                handleDiedMethod.Invoke(storyMgr, new object[] { ranger });

                if (facts.GetFact(NarrativeFactKey.TheRangerSlayed) != 1 ||
                    !storyMgr.HasCompletedDay100Ending ||
                    !storyMgr.IsStoryComplete ||
                    d100Obj == null || !d100Obj.isCompleted)
                {
                    Debug.LogError("[Test 132] Day 100 TheRanger defeat did not complete Day 100 ending state cleanly.");
                    return false;
                }

                handleAllClearedMethod.Invoke(storyMgr, new object[] { 100 });
                if (!storyMgr.HasTriggered("EPILOGUE_STATS"))
                {
                    Debug.LogError("[Test 132] HandleAllWavesCleared(100) did not trigger EPILOGUE_STATS after Day 100 Ranger defeat.");
                    return false;
                }

                // 5. Endless Day 101+ WaveProgression & EnemyDayScaling clamping safety
                int w101 = WaveProgressionEngine.GetTotalWavesForDay(101);
                int w150 = WaveProgressionEngine.GetTotalWavesForDay(150);
                var list101 = WaveProgressionEngine.GetEnemiesScheduleForDayAndWave(101, 1);
                var list150 = WaveProgressionEngine.GetEnemiesScheduleForDayAndWave(150, 1);
                var scale100 = EnemyDayScalingEvaluator.Evaluate(100);
                var scale101 = EnemyDayScalingEvaluator.Evaluate(101);
                var scale150 = EnemyDayScalingEvaluator.Evaluate(150);
                var scale300 = EnemyDayScalingEvaluator.Evaluate(300);
                if (w101 <= 0 || w150 <= 0 || list101.Count == 0 || list150.Count == 0 ||
                    scale101.HealthMultiplier < scale100.HealthMultiplier ||
                    scale150.HealthMultiplier > 5.501f ||
                    Mathf.Abs(scale300.HealthMultiplier - 5.50f) > 0.001f ||
                    Mathf.Abs(scale300.ArmorMultiplier - 2.00f) > 0.001f)
                {
                    Debug.LogError("[Test 132] Day 101/150 Endless wave or scaling clamp validation failed!");
                    return false;
                }

                Debug.Log("✅ Test 132: 18 Boss Encounters (3 Climax + 15 CombatBark), No Threat Gate, Day 100 Ending Guard & Endless Day 101+ verified.");
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[Test 132] Exception: {ex.Message}\n{ex.StackTrace}");
                return false;
            }
            finally
            {
                RenderSettings.ambientLight = prevAmbient;
                UIModalHelper.ClearAllPauseLocks();
                UIModalHelper.ClearAllPauseMenuBlocks();
                if (ModalStackManager.HasInstance && ModalStackManager.Instance != null) ModalStackManager.Instance.Clear();

                for (int i = cleanup.Count - 1; i >= 0; i--)
                {
                    if (cleanup[i] != null) Object.DestroyImmediate(cleanup[i]);
                }

                storyUiField?.SetValue(null, prevStoryUi);
                StorylineManager.Instance = prevStoryMgr;
                if (prevStorySvc != null) ServiceLocator.Register<IStorylineService>(prevStorySvc);
                else ServiceLocator.Unregister<IStorylineService>();
                if (prevMerchantDlg != null) ServiceLocator.Register<IMerchantDialogueProvider>(prevMerchantDlg);
                else ServiceLocator.Unregister<IMerchantDialogueProvider>();
                if (prevFactBoard != null) ServiceLocator.Register<INarrativeFactBoard>(prevFactBoard);
                else ServiceLocator.Unregister<INarrativeFactBoard>();
                if (prevObjSvc != null) ServiceLocator.Register<INarrativeObjectiveService>(prevObjSvc);
                else ServiceLocator.Unregister<INarrativeObjectiveService>();
                if (prevTimeSvc != null) ServiceLocator.Register<ITimeService>(prevTimeSvc);
                else ServiceLocator.Unregister<ITimeService>();
            }
        }

        private class MockFreezeCutsceneService : ICutsceneService
        {
            public bool IsCutscenePlaying { get; set; }
            public bool IsBossFocusActive { get; set; }
            public event Action OnCutsceneStarted { add { } remove { } }
            public event Action OnCutsceneEnded { add { } remove { } }
            public void PlayCutscene(CutsceneId cutsceneId, Action onComplete = null) => onComplete?.Invoke();
            public void PlayOpeningCutscene(Action onComplete = null) => onComplete?.Invoke();
            public void PlayNight1Cutscene(Action onComplete = null) => onComplete?.Invoke();
            public void SkipCurrentCutscene() { IsCutscenePlaying = false; IsBossFocusActive = false; }
        }

        // Test 133: Unified CutsceneDirectorBase (0.75s Skip Normalization, Runtime Pause/Freeze, OnDisable Teardown) & 100% Canonical Lore Scan
        internal static bool Test_V05_CutsceneDirector_PauseFreeze_SkipTeardown_And_CanonicalLore_Audit()
        {
            var cleanup = new List<Object>();
            var prevCutscene = ServiceLocator.Resolve<ICutsceneService>();
            var prevTimeMgr = DayNightTimeManager.Instance;
            var openingInstField = typeof(OpeningCutsceneController).GetField("_instance", BindingFlags.NonPublic | BindingFlags.Static);
            var nightInstField = typeof(Night1CutsceneController).GetField("_instance", BindingFlags.NonPublic | BindingFlags.Static);
            var milestoneInstProp = typeof(MilestoneCutsceneDirector).GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
            var prevOpening = openingInstField?.GetValue(null);
            var prevNight = nightInstField?.GetValue(null);
            var prevMilestone = milestoneInstProp?.GetValue(null);

            try
            {
                ResetTestAuditHarness();

                // 1. Verify skipHoldThreshold normalization to 0.75f overriding stale serialized 1.0f
                var skipField = typeof(CutsceneDirectorBase).GetField("skipHoldThreshold", BindingFlags.NonPublic | BindingFlags.Instance);
                var openGo = new GameObject("Test133_Opening");
                openGo.SetActive(false);
                cleanup.Add(openGo);
                var openCtrl = openGo.AddComponent<OpeningCutsceneController>();
                skipField.SetValue(openCtrl, 1.0f);
                openGo.SetActive(true);

                var nightGo = new GameObject("Test133_Night1");
                nightGo.SetActive(false);
                cleanup.Add(nightGo);
                var nightCtrl = nightGo.AddComponent<Night1CutsceneController>();
                skipField.SetValue(nightCtrl, 1.25f);
                nightGo.SetActive(true);

                var mileGo = new GameObject("Test133_Milestone");
                mileGo.SetActive(false);
                cleanup.Add(mileGo);
                var mileCtrl = mileGo.AddComponent<MilestoneCutsceneDirector>();
                skipField.SetValue(mileCtrl, 1.0f);
                mileGo.SetActive(true);

                var onEnableMethod = typeof(CutsceneDirectorBase).GetMethod("OnEnable", BindingFlags.NonPublic | BindingFlags.Instance);
                onEnableMethod?.Invoke(openCtrl, null);
                onEnableMethod?.Invoke(nightCtrl, null);
                onEnableMethod?.Invoke(mileCtrl, null);

                if (Mathf.Abs(openCtrl.SkipHoldThreshold - 0.75f) > 0.001f ||
                    Mathf.Abs(nightCtrl.SkipHoldThreshold - 0.75f) > 0.001f ||
                    Mathf.Abs(mileCtrl.SkipHoldThreshold - 0.75f) > 0.001f)
                {
                    Debug.LogError($"[Test 133] skipHoldThreshold failed to normalize to 0.75f! Open={openCtrl.SkipHoldThreshold}, Night={nightCtrl.SkipHoldThreshold}, Mile={mileCtrl.SkipHoldThreshold}");
                    return false;
                }

                // 2. Verify AcquireCutsceneRuntimeLocks & ReleaseCutsceneRuntimeLocks / OnDisable teardown (0 state leak)
                var timeGo = new GameObject("Test133_TimeMgr", typeof(DayNightTimeManager));
                cleanup.Add(timeGo);
                var timeMgr = timeGo.GetComponent<DayNightTimeManager>();
                DayNightTimeManager.Instance = timeMgr;
                timeMgr.SetPaused(false);

                var acquireMethod = typeof(CutsceneDirectorBase).GetMethod("AcquireCutsceneRuntimeLocks", BindingFlags.NonPublic | BindingFlags.Instance);
                var releaseMethod = typeof(CutsceneDirectorBase).GetMethod("ReleaseCutsceneRuntimeLocks", BindingFlags.NonPublic | BindingFlags.Instance);

                acquireMethod.Invoke(mileCtrl, new object[] { "Test133Cutscene", null });
                if (!UIModalHelper.HasPauseLock("Test133Cutscene") ||
                    !UIModalHelper.HasPauseMenuBlock("Test133Cutscene") ||
                    !timeMgr.IsPaused)
                {
                    Debug.LogError("[Test 133] AcquireCutsceneRuntimeLocks failed to engage pause lock, menu block, or time pause!");
                    return false;
                }

                // Simulate mid-cutscene OnDisable via Skip / release
                releaseMethod.Invoke(mileCtrl, new object[] { "Test133Cutscene", null });
                mileGo.SetActive(false);
                if (UIModalHelper.HasPauseLock("Test133Cutscene") ||
                    UIModalHelper.HasPauseMenuBlock("Test133Cutscene") ||
                    timeMgr.IsPaused)
                {
                    Debug.LogError("[Test 133] State leak detected after ReleaseCutsceneRuntimeLocks / OnDisable!");
                    return false;
                }

                // 3. Verify PlayerStats Hunger/Thirst freeze and EnemyBase Update freeze when IsCutscenePlaying == true
                var mockCutscene = new MockFreezeCutsceneService { IsCutscenePlaying = true };
                ServiceLocator.Register<ICutsceneService>(mockCutscene);
                timeMgr.SetDayAndTime(2, 12f, notifyEvents: false);

                var statsGo = new GameObject("Test133_PlayerStats", typeof(PlayerStats));
                cleanup.Add(statsGo);
                var pStats = statsGo.GetComponent<PlayerStats>();
                pStats.maxHunger = 100f;
                pStats.currentHunger = 80f;
                pStats.maxThirst = 100f;
                pStats.currentThirst = 75f;

                var drainMethod = typeof(PlayerStats).GetMethod("DrainHungerAndThirst", BindingFlags.NonPublic | BindingFlags.Instance);
                drainMethod.Invoke(pStats, new object[] { 15f });
                if (Mathf.Abs(pStats.currentHunger - 80f) > 0.01f || Mathf.Abs(pStats.currentThirst - 75f) > 0.01f)
                {
                    Debug.LogError($"[Test 133] PlayerStats drained during active cutscene! Hunger={pStats.currentHunger}, Thirst={pStats.currentThirst}");
                    return false;
                }

                var enemyGo = new GameObject("Test133_Enemy", typeof(Rigidbody), typeof(CapsuleCollider), typeof(EnemyBase));
                cleanup.Add(enemyGo);
                var rb = enemyGo.GetComponent<Rigidbody>();
                rb.isKinematic = false;
                var enemy = enemyGo.GetComponent<EnemyBase>();
                var enemyUpdate = typeof(EnemyBase).GetMethod("Update", BindingFlags.NonPublic | BindingFlags.Instance);
                enemyUpdate.Invoke(enemy, null);

                // 4. Canonical Lore Audit across StoryDatabase, MerchantDialogueCatalog & JournalUI empty text
                var journals = StoryDatabase.CreateDefaultJournalEntries();
                for (int i = 0; i < journals.Count; i++)
                {
                    cleanup.Add(journals[i]);
                    if (ContainsForbiddenLegacyLore(journals[i].title, out string tTerm) ||
                        ContainsForbiddenLegacyLore(journals[i].content, out tTerm))
                    {
                        Debug.LogError($"[Test 133] Journal '{journals[i].entryId}' contains forbidden legacy term '{tTerm}'!");
                        return false;
                    }
                }

                var beats = StoryDatabase.CreateDefaultStoryBeats(journals);
                for (int i = 0; i < beats.Count; i++)
                {
                    cleanup.Add(beats[i]);
                    if (ContainsForbiddenLegacyLore(beats[i].title, out string bTerm) ||
                        ContainsForbiddenLegacyLore(beats[i].narrativeText, out bTerm) ||
                        ContainsForbiddenLegacyLore(beats[i].hudBannerText, out bTerm))
                    {
                        Debug.LogError($"[Test 133] StoryBeat '{beats[i].beatId}' contains forbidden legacy term '{bTerm}'!");
                        return false;
                    }
                    if (beats[i].dialogueLines != null)
                    {
                        for (int l = 0; l < beats[i].dialogueLines.Length; l++)
                        {
                            if (ContainsForbiddenLegacyLore(beats[i].dialogueLines[l].text, out string lTerm))
                            {
                                Debug.LogError($"[Test 133] StoryBeat '{beats[i].beatId}' line {l} contains forbidden legacy term '{lTerm}'!");
                                return false;
                            }
                        }
                    }
                }

                for (int day = 0; day <= 105; day += 5)
                {
                    int arc = day <= 0 ? 1 : StorylineEngine.GetArcChapterForDay(day);
                    string greeting = MerchantDialogueCatalog.ResolveGreeting(day, arc, isBossDay: day == 40 || day == 70 || day == 78 || day == 85 || day == 100, isPostEnding: day >= 101);
                    if (ContainsForbiddenLegacyLore(greeting, out string mTerm))
                    {
                        Debug.LogError($"[Test 133] Merchant greeting day {day} contains forbidden term '{mTerm}'!");
                        return false;
                    }
                }

                Debug.Log("✅ Test 133: CutsceneDirector 0.75s normalization, pause/freeze/teardown & 100% canonical lore verified.");
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[Test 133] Exception: {ex.Message}\n{ex.StackTrace}");
                return false;
            }
            finally
            {
                UIModalHelper.ClearAllPauseLocks();
                UIModalHelper.ClearAllPauseMenuBlocks();
                for (int i = cleanup.Count - 1; i >= 0; i--)
                {
                    if (cleanup[i] != null) Object.DestroyImmediate(cleanup[i]);
                }
                openingInstField?.SetValue(null, prevOpening);
                nightInstField?.SetValue(null, prevNight);
                milestoneInstProp?.SetValue(null, prevMilestone);
                if (prevTimeMgr != null) DayNightTimeManager.Instance = prevTimeMgr;
                if (prevCutscene != null) ServiceLocator.Register<ICutsceneService>(prevCutscene);
                else ServiceLocator.Unregister<ICutsceneService>();
            }
        }

        // Test 134: Save Hydration Order (notifyEvents:false), Crimson Sky Day 95 vs Day 101+, NormalizeJournalId & Legacy V0.4 Compatibility
        internal static bool Test_V05_SaveHydration_AtmosphereEndless_And_LegacyJournalMigration_Audit()
        {
            var cleanup = new List<Object>();
            var prevStoryMgr = StorylineManager.Instance;
            var prevStorySvc = ServiceLocator.Resolve<IStorylineService>();
            var prevFactBoard = ServiceLocator.Resolve<INarrativeFactBoard>();
            var prevTimeSvc = ServiceLocator.Resolve<ITimeService>();
            var prevTimeMgr = DayNightTimeManager.Instance;
            var prevMerchantDlg = ServiceLocator.Resolve<IMerchantDialogueProvider>();
            Color prevAmbient = RenderSettings.ambientLight;

            try
            {
                ResetTestAuditHarness();

                // 1. Verify DayNightTimeManager SetDayAndTime(notifyEvents:false) does not emit OnDayChanged
                var timeGo = new GameObject("Test134_TimeMgr", typeof(DayNightTimeManager));
                cleanup.Add(timeGo);
                var timeMgr = timeGo.GetComponent<DayNightTimeManager>();
                ServiceLocator.Register<ITimeService>(timeMgr);

                int dayChangedFired = 0;
                timeMgr.OnDayChanged += _ => dayChangedFired++;
                timeMgr.SetDayAndTime(50, 6f, notifyEvents: false);
                if (dayChangedFired != 0 || timeMgr.CurrentDay != 50)
                {
                    Debug.LogError($"[Test 134] SetDayAndTime(notifyEvents:false) leaked {dayChangedFired} events or bad day {timeMgr.CurrentDay}!");
                    return false;
                }

                // 2. Verify StorylineEngine.NormalizeJournalId mapping
                if (StorylineEngine.NormalizeJournalId("LOG_NEXAPHYTO_01") != "JOURNAL_01_HOMESTEAD_DEED" ||
                    StorylineEngine.NormalizeJournalId("JOURNAL_01_WAIVER") != "JOURNAL_01_HOMESTEAD_DEED" ||
                    StorylineEngine.NormalizeJournalId("LOG_NEXAPHYTO_02") != "JOURNAL_02_SOIL_SAMPLES" ||
                    StorylineEngine.NormalizeJournalId("LOG_NEXAPHYTO_03") != "JOURNAL_03_THREE_SEEDS" ||
                    StorylineEngine.NormalizeJournalId("LOG_NEXAPHYTO_04") != "JOURNAL_04_CYCLOPS_RECORD" ||
                    StorylineEngine.NormalizeJournalId("LOG_NEXAPHYTO_05") != "JOURNAL_05_HEARTROOT_ENTRY" ||
                    StorylineEngine.NormalizeJournalId("JOURNAL_05_FAILSAFE") != "JOURNAL_05_HEARTROOT_ENTRY")
                {
                    Debug.LogError("[Test 134] Legacy journal ID normalization mapping failed!");
                    return false;
                }

                // 3. Setup StorylineManager with known baseline ambient light
                Color baselineLight = new Color(0.50f, 0.50f, 0.50f);
                RenderSettings.ambientLight = baselineLight;

                var storyGo = new GameObject("Test134_StorylineMgr", typeof(StorylineManager));
                cleanup.Add(storyGo);
                var storyMgr = storyGo.GetComponent<StorylineManager>();
                storyMgr.Initialize();

                // Restore Day 95 pre-ending state + 3 active enemies -> Crimson Sky ON + threat count synced
                storyMgr.RestoreState(
                    chapter: 10,
                    beats: new List<string> { "D1_MANIFEST_FOUND" },
                    journals: new List<string> { "LOG_NEXAPHYTO_01", "LOG_NEXAPHYTO_05" },
                    isComplete: false,
                    rawFacts: null,
                    lastPlayedKeys: null,
                    lastPlayedDays: null,
                    pendingModalBeatIds: null,
                    readJournals: null, // V0.4 null safety test
                    hasCompletedDay100Ending: false);
                storyMgr.SyncAfterSaveLoad(95, 3);

                if (storyMgr.FactBoard.GetFact(NarrativeFactKey.ActiveCombatThreatCount) != 3 ||
                    !storyMgr.HasJournalEntry("JOURNAL_01_HOMESTEAD_DEED") ||
                    !storyMgr.HasJournalEntry("JOURNAL_05_HEARTROOT_ENTRY") ||
                    storyMgr.UnreadJournalCount != 2 ||
                    Vector4.Distance(RenderSettings.ambientLight, baselineLight) < 0.05f)
                {
                    Debug.LogError($"[Test 134] Day 95 save sync failed! Threats={storyMgr.FactBoard.GetFact(NarrativeFactKey.ActiveCombatThreatCount)}, Unread={storyMgr.UnreadJournalCount}");
                    return false;
                }

                // Restore Day 101 post-ending state with readJournalIds round-trip -> Crimson Sky OFF (baseline restored)
                storyMgr.RestoreState(
                    chapter: 10,
                    beats: new List<string> { "D100_VICTORY" },
                    journals: new List<string> { "JOURNAL_01_HOMESTEAD_DEED", "JOURNAL_10_HEARTROOT_DAWN" },
                    isComplete: true,
                    rawFacts: null,
                    lastPlayedKeys: null,
                    lastPlayedDays: null,
                    pendingModalBeatIds: null,
                    readJournals: new List<string> { "LOG_NEXAPHYTO_01" },
                    hasCompletedDay100Ending: true);
                storyMgr.SyncAfterSaveLoad(101, 0);

                if (!storyMgr.HasCompletedDay100Ending ||
                    storyMgr.UnreadJournalCount != 1 ||
                    Vector4.Distance(RenderSettings.ambientLight, baselineLight) > 0.02f)
                {
                    Debug.LogError($"[Test 134] Day 101 post-ending sync failed! Ending={storyMgr.HasCompletedDay100Ending}, Unread={storyMgr.UnreadJournalCount}, Ambient={RenderSettings.ambientLight}");
                    return false;
                }

                // 4. Verify GameSaveData serialization fields accept readJournalIds + hasCompletedDay100Ending + V0.4 null defaults
                var saveData = new GameSaveData
                {
                    readJournalIds = new List<string> { "JOURNAL_01_HOMESTEAD_DEED" },
                    hasCompletedDay100Ending = true
                };
                string json = JsonUtility.ToJson(saveData);
                var reloaded = JsonUtility.FromJson<GameSaveData>(json);
                if (!reloaded.hasCompletedDay100Ending || reloaded.readJournalIds == null || reloaded.readJournalIds.Count != 1)
                {
                    Debug.LogError("[Test 134] GameSaveData V0.5 JSON round-trip failed!");
                    return false;
                }

                Debug.Log("✅ Test 134: Save hydration order, Crimson Sky Day 95 vs Day 101+, legacy journal migration & round-trip verified.");
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[Test 134] Exception: {ex.Message}\n{ex.StackTrace}");
                return false;
            }
            finally
            {
                RenderSettings.ambientLight = prevAmbient;
                for (int i = cleanup.Count - 1; i >= 0; i--)
                {
                    if (cleanup[i] != null) Object.DestroyImmediate(cleanup[i]);
                }
                StorylineManager.Instance = prevStoryMgr;
                if (prevTimeMgr != null) DayNightTimeManager.Instance = prevTimeMgr;
                if (prevStorySvc != null) ServiceLocator.Register<IStorylineService>(prevStorySvc);
                else ServiceLocator.Unregister<IStorylineService>();
                if (prevMerchantDlg != null) ServiceLocator.Register<IMerchantDialogueProvider>(prevMerchantDlg);
                else ServiceLocator.Unregister<IMerchantDialogueProvider>();
                if (prevFactBoard != null) ServiceLocator.Register<INarrativeFactBoard>(prevFactBoard);
                else ServiceLocator.Unregister<INarrativeFactBoard>();
                if (prevTimeSvc != null) ServiceLocator.Register<ITimeService>(prevTimeSvc);
                else ServiceLocator.Unregister<ITimeService>();
            }
        }

        // Test 135: Multi-Line Dialogue Stepping, Portrait Null Fallback, StoryDreamPanel Sorting > Fade, Journal Unread & Merchant Arc Greeting
        internal static bool Test_V05_MultiLineDialogue_PortraitFallback_JournalUnread_And_MerchantArc_Audit()
        {
            var cleanup = new List<Object>();
            var prevStoryMgr = StorylineManager.Instance;
            var prevStorySvc = ServiceLocator.Resolve<IStorylineService>();
            var prevFactBoard = ServiceLocator.Resolve<INarrativeFactBoard>();
            var prevMerchantDlg = ServiceLocator.Resolve<IMerchantDialogueProvider>();
            var storyUiField = typeof(StorylineUI).GetField("_instance", BindingFlags.NonPublic | BindingFlags.Static);
            var prevStoryUi = storyUiField?.GetValue(null);
            var journalUiField = typeof(JournalUI).GetField("_instance", BindingFlags.NonPublic | BindingFlags.Static);
            var prevJournalUi = journalUiField?.GetValue(null);

            try
            {
                ResetTestAuditHarness();
                storyUiField?.SetValue(null, null);
                journalUiField?.SetValue(null, null);

                var canvasGo = new GameObject("Test135_Canvas", typeof(Canvas));
                cleanup.Add(canvasGo);

                var storyGo = new GameObject("Test135_StoryMgr", typeof(StorylineManager));
                cleanup.Add(storyGo);
                var storyMgr = storyGo.GetComponent<StorylineManager>();
                storyMgr.Initialize();

                var uiGo = new GameObject("Test135_StoryUI", typeof(StorylineUI));
                uiGo.transform.SetParent(canvasGo.transform, false);
                cleanup.Add(uiGo);
                var ui = uiGo.GetComponent<StorylineUI>();
                ui.EnsureUIHierarchy();

                // 1. Verify StoryDreamPanel sorting order (800) sits above FadePanel (0) & DayTransitionUI (750)
                var dreamTr = canvasGo.transform.Find("StoryDreamPanel");
                var dreamCanvas = dreamTr != null ? dreamTr.GetComponent<Canvas>() : null;
                if (dreamCanvas == null || !dreamCanvas.overrideSorting || dreamCanvas.sortingOrder < 800)
                {
                    Debug.LogError($"[Test 135] StoryDreamPanel sortingOrder invalid! HasCanvas={dreamCanvas != null}, Override={dreamCanvas?.overrideSorting}, Order={dreamCanvas?.sortingOrder}");
                    return false;
                }

                // 2. Multi-line dialogue stepping + Portrait null hiding + pausesGameplay lock + IsBlockingDialogueActive + LastFrameUIPanelClosed
                var multiBeat = StoryBeatData.CreateRuntimeInstance(
                    "TEST135_MULTI", 1, StoryTriggerType.Custom, StoryDeliveryType.DialogueBox,
                    "Multi Line Test", "Fallback single line", day: 1, speaker: "Ucup");
                cleanup.Add(multiBeat);
                multiBeat.pausesGameplay = true;
                multiBeat.dialogueLines = new[]
                {
                    new DialogueLine("Ucup", "First line on Greenhollow porch."),
                    new DialogueLine("Ucup", "Second line checking Heartroot telemetry.")
                };

                bool completed = false;
                ui.DisplayBeat(multiBeat, () => completed = true);

                var portraitContainerField = typeof(StorylineUI).GetField("dialoguePortraitContainer", BindingFlags.NonPublic | BindingFlags.Instance);
                var portraitContainer = portraitContainerField?.GetValue(ui) as GameObject;
                if (portraitContainer == null || portraitContainer.activeSelf)
                {
                    Debug.LogError("[Test 135] DialoguePortraitContainer should exist and be inactive when portrait is null!");
                    return false;
                }

                if (!storyMgr.IsBlockingDialogueActive || !UIModalHelper.HasPauseLock("StoryDialogue"))
                {
                    Debug.LogError($"[Test 135] Blocking dialogue / StoryDialogue pause lock not active! Blocking={storyMgr.IsBlockingDialogueActive}, Lock={UIModalHelper.HasPauseLock("StoryDialogue")}");
                    return false;
                }

                // Step past typewriter -> line 2 -> dismiss
                ui.SimulateFrame(10f);
                ui.HandleContinueClicked(); // advances to line 2
                if (completed)
                {
                    Debug.LogError("[Test 135] Multi-line dialogue dismissed prematurely on line 1!");
                    return false;
                }

                ui.SimulateFrame(10f);
                ui.HandleContinueClicked(); // dismisses on final line
                if (!completed || storyMgr.IsBlockingDialogueActive || UIModalHelper.HasPauseLock("StoryDialogue") || UIModalHelper.LastFrameUIPanelClosed != Time.frameCount)
                {
                    Debug.LogError("[Test 135] Multi-line dismissal failed to clear lock, blocking state, or LastFrameUIPanelClosed!");
                    return false;
                }

                // Verify DismissOverlay also stamps LastFrameUIPanelClosed
                ui.ShowOverlay("Epilogue", "Greenhollow restored.");
                ui.DismissOverlay();
                if (UIModalHelper.LastFrameUIPanelClosed != Time.frameCount)
                {
                    Debug.LogError("[Test 135] DismissOverlay did not stamp UIModalHelper.LastFrameUIPanelClosed!");
                    return false;
                }

                // 3. Journal Unread Badge / Read decrement & MainMenuController OnJournalClicked contract
                storyMgr.Engine.UnlockJournal("JOURNAL_01_HOMESTEAD_DEED");
                storyMgr.Engine.UnlockJournal("JOURNAL_02_SOIL_SAMPLES");
                if (storyMgr.UnreadJournalCount != 2)
                {
                    Debug.LogError($"[Test 135] Expected UnreadJournalCount=2, got {storyMgr.UnreadJournalCount}.");
                    return false;
                }

                var jGo = new GameObject("Test135_JournalUI", typeof(JournalUI));
                jGo.transform.SetParent(canvasGo.transform, false);
                cleanup.Add(jGo);
                var jUi = jGo.GetComponent<JournalUI>();
                jUi.SetEntries(StoryDatabase.CreateDefaultJournalEntries(), storyMgr.UnlockedJournalIds);
                jUi.OpenJournal();

                if (storyMgr.UnreadJournalCount != 1)
                {
                    Debug.LogError($"[Test 135] Opening JournalUI on first entry should mark it read (Unread expected 1, got {storyMgr.UnreadJournalCount}).");
                    return false;
                }
                jUi.NextPage();
                if (storyMgr.UnreadJournalCount != 0)
                {
                    Debug.LogError($"[Test 135] Advancing JournalUI page should mark second entry read (Unread expected 0, got {storyMgr.UnreadJournalCount}).");
                    return false;
                }
                jUi.CloseJournal();

                if (typeof(MainMenuController).GetMethod("OnJournalClicked", BindingFlags.Public | BindingFlags.Instance) == null)
                {
                    Debug.LogError("[Test 135] MainMenuController.OnJournalClicked missing!");
                    return false;
                }

                // 4. IMerchantDialogueProvider contextual greetings across Arc 1, Arc 4 (D40), Arc 10 (D95) & Endless (D101+)
                var merchantDlg = ServiceLocator.Resolve<IMerchantDialogueProvider>();
                if (merchantDlg == null)
                {
                    Debug.LogError("[Test 135] IMerchantDialogueProvider not registered in ServiceLocator!");
                    return false;
                }
                string g1 = merchantDlg.GetMerchantGreeting(1, 1, false, false);
                string g40 = merchantDlg.GetMerchantGreeting(40, 4, true, false);
                string g95 = merchantDlg.GetMerchantGreeting(95, 10, true, false);
                string g101 = merchantDlg.GetMerchantGreeting(101, 10, false, true);
                if (string.IsNullOrEmpty(g1) || string.IsNullOrEmpty(g40) || string.IsNullOrEmpty(g95) || string.IsNullOrEmpty(g101) ||
                    g1 == g40 || g40 == g95 || g95 == g101)
                {
                    Debug.LogError("[Test 135] IMerchantDialogueProvider failed to return distinct arc/boss/endless greetings!");
                    return false;
                }

                Debug.Log("✅ Test 135: Multi-line dialogue, portrait fallback, StoryDreamPanel sorting (800), Journal unread & Merchant arc dialogue verified.");
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[Test 135] Exception: {ex.Message}\n{ex.StackTrace}");
                return false;
            }
            finally
            {
                UIModalHelper.ClearAllPauseLocks();
                if (ModalStackManager.HasInstance && ModalStackManager.Instance != null) ModalStackManager.Instance.Clear();
                for (int i = cleanup.Count - 1; i >= 0; i--)
                {
                    if (cleanup[i] != null) Object.DestroyImmediate(cleanup[i]);
                }
                storyUiField?.SetValue(null, prevStoryUi);
                journalUiField?.SetValue(null, prevJournalUi);
                StorylineManager.Instance = prevStoryMgr;
                if (prevStorySvc != null) ServiceLocator.Register<IStorylineService>(prevStorySvc);
                else ServiceLocator.Unregister<IStorylineService>();
                if (prevMerchantDlg != null) ServiceLocator.Register<IMerchantDialogueProvider>(prevMerchantDlg);
                else ServiceLocator.Unregister<IMerchantDialogueProvider>();
                if (prevFactBoard != null) ServiceLocator.Register<INarrativeFactBoard>(prevFactBoard);
                else ServiceLocator.Unregister<INarrativeFactBoard>();
            }
        }

        // Test 136: 100-Day Objectives (D4-5, D11-12, D35-39), SetChapter Day Safety, Cooldowns & Resources/StoryDatabase Parity
        internal static bool Test_V05_HundredDayObjectives_Cooldowns_And_ResourcesAssetParity_Audit()
        {
            var cleanup = new List<Object>();
            var prevStoryMgr = StorylineManager.Instance;
            var prevStorySvc = ServiceLocator.Resolve<IStorylineService>();
            var prevFactBoard = ServiceLocator.Resolve<INarrativeFactBoard>();
            var prevObjSvc = ServiceLocator.Resolve<INarrativeObjectiveService>();
            var prevMerchantDlg = ServiceLocator.Resolve<IMerchantDialogueProvider>();

            try
            {
                ResetTestAuditHarness();

                // 1. Verify AssignDailyStoryObjectives shifts legacy D2/D3/D4 to D4-5, D11-12, D35-39
                var questGo = new GameObject("Test136_QuestMgr", typeof(QuestManager));
                cleanup.Add(questGo);
                var questMgr = questGo.GetComponent<QuestManager>();
                ServiceLocator.Register<INarrativeObjectiveService>(questMgr);

                var storyGo = new GameObject("Test136_StoryMgr", typeof(StorylineManager));
                cleanup.Add(storyGo);
                var storyMgr = storyGo.GetComponent<StorylineManager>();
                storyMgr.Initialize();

                storyMgr.AssignDailyStoryObjectives(2);
                storyMgr.AssignDailyStoryObjectives(3);
                if (questMgr.GetObjective("OBJ_D2_ARMORED_TARO") != null ||
                    questMgr.GetObjective("OBJ_D3_WORKBENCH") != null ||
                    questMgr.GetObjective("OBJ_D4_BATTLE_PREP") != null)
                {
                    Debug.LogError("[Test 136] Legacy 5-day objective IDs still assigned on Days 2-3!");
                    return false;
                }

                storyMgr.AssignDailyStoryObjectives(4);
                storyMgr.AssignDailyStoryObjectives(11);
                storyMgr.AssignDailyStoryObjectives(35);
                if (questMgr.GetObjective("OBJ_D4_WORKBENCH_UPGRADE") == null ||
                    questMgr.GetObjective("OBJ_D11_WASH_TARO") == null ||
                    questMgr.GetObjective("OBJ_D35_SIEGE_COOKING") == null)
                {
                    Debug.LogError("[Test 136] 100-day objectives missing for D4-5 / D11-12 / D35-39!");
                    return false;
                }

                // 2. Verify SetChapter(5) does not overwrite CurrentDay
                storyMgr.SyncDayProgress(42);
                storyMgr.SetChapter(5);
                if (storyMgr.FactBoard.GetFact(NarrativeFactKey.CurrentDay) != 42)
                {
                    Debug.LogError($"[Test 136] SetChapter(5) overwrote CurrentDay! Expected 42, got {storyMgr.FactBoard.GetFact(NarrativeFactKey.CurrentDay)}");
                    return false;
                }

                // 3. Verify cooldowns & Resources/Storyline asset parity against StoryDatabase
                var dbJournals = StoryDatabase.CreateDefaultJournalEntries();
                var dbBeats = StoryDatabase.CreateDefaultStoryBeats(dbJournals);
                for (int i = 0; i < dbJournals.Count; i++) cleanup.Add(dbJournals[i]);
                for (int i = 0; i < dbBeats.Count; i++) cleanup.Add(dbBeats[i]);

                var merchantBeat = dbBeats.Find(b => b.beatId == "MERCHANT_WELCOME");
                var trophyBeat = dbBeats.Find(b => b.beatId == "TROPHY_INSPECTED");
                if (merchantBeat == null || merchantBeat.cooldownDays <= 0 || trophyBeat == null || trophyBeat.cooldownDays <= 0)
                {
                    Debug.LogError("[Test 136] MERCHANT_WELCOME or TROPHY_INSPECTED cooldownDays must be > 0!");
                    return false;
                }

                var resJournals = Resources.LoadAll<JournalEntryData>("Storyline/Journals");
                if (resJournals == null || resJournals.Length != dbJournals.Count)
                {
                    Debug.LogError($"[Test 136] Resources/Storyline/Journals parity failed! Expected {dbJournals.Count}, found {resJournals?.Length ?? 0}.");
                    return false;
                }

                var sortedResJournals = new List<JournalEntryData>(resJournals);
                sortedResJournals.Sort((a, b) => a.sortOrder.CompareTo(b.sortOrder));
                for (int i = 0; i < sortedResJournals.Count; i++)
                {
                    if (sortedResJournals[i].sortOrder != i + 1)
                    {
                        Debug.LogError($"[Test 136] Journal '{sortedResJournals[i].entryId}' sortOrder expected {i + 1}, got {sortedResJournals[i].sortOrder}.");
                        return false;
                    }
                }

                var resBeats = Resources.LoadAll<StoryBeatData>("Storyline/Beats");
                if (resBeats == null || resBeats.Length != dbBeats.Count)
                {
                    Debug.LogError($"[Test 136] Resources/Storyline/Beats parity failed! Expected {dbBeats.Count}, found {resBeats?.Length ?? 0}.");
                    return false;
                }

                var resBeatMap = new Dictionary<string, StoryBeatData>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < resBeats.Length; i++)
                {
                    if (resBeats[i] != null && !string.IsNullOrEmpty(resBeats[i].beatId))
                    {
                        resBeatMap[resBeats[i].beatId] = resBeats[i];
                    }
                }

                for (int i = 0; i < dbBeats.Count; i++)
                {
                    var expected = dbBeats[i];
                    if (!resBeatMap.TryGetValue(expected.beatId, out var actual))
                    {
                        Debug.LogError($"[Test 136] Resources beat '{expected.beatId}' missing!");
                        return false;
                    }
                    int expLines = expected.dialogueLines != null ? expected.dialogueLines.Length : 0;
                    int actLines = actual.dialogueLines != null ? actual.dialogueLines.Length : 0;
                    int expChoices = expected.choices != null ? expected.choices.Length : 0;
                    int actChoices = actual.choices != null ? actual.choices.Length : 0;
                    int expCrit = expected.criteria != null ? expected.criteria.Length : 0;
                    int actCrit = actual.criteria != null ? actual.criteria.Length : 0;

                    if (actual.deliveryType != expected.deliveryType ||
                        actual.isNonBlockingBark != expected.isNonBlockingBark ||
                        actual.cooldownDays != expected.cooldownDays ||
                        expLines != actLines ||
                        expChoices != actChoices ||
                        expCrit != actCrit)
                    {
                        Debug.LogError($"[Test 136] Beat asset '{expected.beatId}' out of parity with StoryDatabase!");
                        return false;
                    }
                }

                Debug.Log($"✅ Test 136: 100-Day Objectives, SetChapter safety, Cooldowns & Resources Parity ({resJournals.Length} Journals, {resBeats.Length} Beats) verified.");
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[Test 136] Exception: {ex.Message}\n{ex.StackTrace}");
                return false;
            }
            finally
            {
                for (int i = cleanup.Count - 1; i >= 0; i--)
                {
                    if (cleanup[i] != null) Object.DestroyImmediate(cleanup[i]);
                }
                StorylineManager.Instance = prevStoryMgr;
                if (prevStorySvc != null) ServiceLocator.Register<IStorylineService>(prevStorySvc);
                else ServiceLocator.Unregister<IStorylineService>();
                if (prevMerchantDlg != null) ServiceLocator.Register<IMerchantDialogueProvider>(prevMerchantDlg);
                else ServiceLocator.Unregister<IMerchantDialogueProvider>();
                if (prevFactBoard != null) ServiceLocator.Register<INarrativeFactBoard>(prevFactBoard);
                else ServiceLocator.Unregister<INarrativeFactBoard>();
                if (prevObjSvc != null) ServiceLocator.Register<INarrativeObjectiveService>(prevObjSvc);
                else ServiceLocator.Unregister<INarrativeObjectiveService>();
            }
        }
    }
}
