using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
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
        internal static void PrepareSingleTestHarness()
        {
            ResetTestAuditHarness();
            CanvasHelper.ClearCache();
        }

        internal static void CleanupTransientFloatingText()
        {
            var fctManager = Object.FindFirstObjectByType<PlayerUI.FloatingCombatTextManager>();
            if (fctManager != null)
            {
                var rt = fctManager.GetComponent<RectTransform>();
                if (rt != null)
                {
                    while (rt.childCount > 10)
                    {
                        Object.DestroyImmediate(rt.GetChild(rt.childCount - 1).gameObject);
                    }
                }
            }
        }

        private static void ResetTestAuditHarness()
        {
            FarmBeware.Core.Runtime.UIModalHelper.ClearAllPauseMenuBlocks();

            if (ModalStackManager.HasInstance && ModalStackManager.Instance != null)
            {
                ModalStackManager.Instance.Clear();
            }

            if (FeaturesStoryline.UI.StorylineUI.HasInstance && FeaturesStoryline.UI.StorylineUI.Instance != null)
            {
                FeaturesStoryline.UI.StorylineUI.Instance.DismissDialogue();
                FeaturesStoryline.UI.StorylineUI.Instance.DismissOverlay();
                if (ModalStackManager.HasInstance && ModalStackManager.Instance != null)
                {
                    ModalStackManager.Instance.Clear();
                }
            }

            FarmBeware.Core.Runtime.GameSessionState.IsPendingNewGameIntroCutscene = false;

            if (FeaturesStoryline.Cutscenes.Night1CutsceneController.HasInstance &&
                FeaturesStoryline.Cutscenes.Night1CutsceneController.Instance != null)
            {
                var n1 = FeaturesStoryline.Cutscenes.Night1CutsceneController.Instance;
                var f = typeof(FeaturesStoryline.Cutscenes.Night1CutsceneController).GetField("_isCutscenePlaying", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                f?.SetValue(n1, false);
            }

            if (FeaturesStoryline.Cutscenes.OpeningCutsceneController.HasInstance &&
                FeaturesStoryline.Cutscenes.OpeningCutsceneController.Instance != null)
            {
                var op = FeaturesStoryline.Cutscenes.OpeningCutsceneController.Instance;
                var f = typeof(FeaturesStoryline.Cutscenes.OpeningCutsceneController).GetField("_isCutscenePlaying", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                f?.SetValue(op, false);
            }

            var singletonTypes = new System.Type[]
            {
                typeof(FeaturesStoryline.Cutscenes.CutsceneLetterboxUI),
                typeof(FeaturesStoryline.Cutscenes.Night1CutsceneController),
                typeof(FeaturesStoryline.Cutscenes.OpeningCutsceneController),
                typeof(FeaturesStoryline.UI.StorylineUI),
                typeof(FeaturesStoryline.UI.BossIntroSequence),
                typeof(FeaturesStoryline.UI.JournalUI),
                typeof(DayTransitionUI),
                typeof(FarmBeware.Features.Quest.QuestManager),
                typeof(FarmBeware.Features.Quest.UI.QuestLogUI),
                typeof(FeaturesAchievements.AchievementManager),
                typeof(FeaturesAchievements.UI.AchievementsUI),
                typeof(FeaturesAchievements.UI.AchievementToastUI)
            };

            foreach (var t in singletonTypes)
            {
                var qf = FindStaticField(t, "_isQuitting");
                qf?.SetValue(null, false);
            }

            var dayChangedField = typeof(TimeManager).GetField("OnAnyDayChanged", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
            dayChangedField?.SetValue(null, null);
            var phaseChangedField = typeof(TimeManager).GetField("OnAnyPhaseChanged", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
            phaseChangedField?.SetValue(null, null);
        }

        internal static System.Reflection.FieldInfo FindStaticField(Type type, string fieldName)
        {
            const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.DeclaredOnly;
            for (Type cur = type; cur != null; cur = cur.BaseType)
            {
                var f = cur.GetField(fieldName, flags);
                if (f != null) return f;
            }
            return null;
        }

        private static readonly (string Name, Func<bool> Run)[] TestRegistry =
        {
            // Core, Time, Inventory, Kitchen, Vehicle, WorldMap, Achievements, UI (19)
            (nameof(Test_DayNight_PhaseProgression_DuskUntilNight), Test_DayNight_PhaseProgression_DuskUntilNight),
            (nameof(Test_BedInteractable_Logic_AllowsDuskAndBlocksNightOnly), Test_BedInteractable_Logic_AllowsDuskAndBlocksNightOnly),
            (nameof(Test_PlayerWaterBottle_4Charges_FullToEmpty), Test_PlayerWaterBottle_4Charges_FullToEmpty),
            (nameof(Test_PlayerInventory_16Slots_Allocation), Test_PlayerInventory_16Slots_Allocation),
            (nameof(Test_WorldItemPickup_Protection_FullInventory), Test_WorldItemPickup_Protection_FullInventory),
            (nameof(Test_PlayerBuff_FastForward8x_DurationAndTickAcceleration), Test_PlayerBuff_FastForward8x_DurationAndTickAcceleration),
            (nameof(Test_PlayerBuff_ClearsOnSleepAndDayTransition), Test_PlayerBuff_ClearsOnSleepAndDayTransition),
            (nameof(Test_MultiSourceInputLock_AndTransitionLeakPrevention), Test_MultiSourceInputLock_AndTransitionLeakPrevention),
            (nameof(Test_ModalStack_CentralizedInputLock_PlayerControl_Audit), Test_ModalStack_CentralizedInputLock_PlayerControl_Audit),
            (nameof(Test_VehicleDrivingSystem_DynamicsAndLifecycleAudit), Test_VehicleDrivingSystem_DynamicsAndLifecycleAudit),
            (nameof(Test_WorldMap_ProjectionMath_ZeroGC_And_StyleCBoundaryCalculations), Test_WorldMap_ProjectionMath_ZeroGC_And_StyleCBoundaryCalculations),
            (nameof(Test_ExplicitStateMachines_PauseLock_RefillFSM_And_ActionHygiene_Audit), Test_ExplicitStateMachines_PauseLock_RefillFSM_And_ActionHygiene_Audit),
            (nameof(Test_WoodenBoardPanels_TwoColumnThemeAndHierarchy_Audit), Test_WoodenBoardPanels_TwoColumnThemeAndHierarchy_Audit),
            (nameof(Test_KitchenRecipe_MVPCookingDurations_Audit), Test_KitchenRecipe_MVPCookingDurations_Audit),
            (nameof(Test_DayNightTransition_BlocksPauseMenu_And_ReleasesCleanly_Audit), Test_DayNightTransition_BlocksPauseMenu_And_ReleasesCleanly_Audit),
            (nameof(Test_NightFoodCarry_Cooldown3s_And_NonStackingBuffs_Audit), Test_NightFoodCarry_Cooldown3s_And_NonStackingBuffs_Audit),
            (nameof(Test_AchievementsCore_Catalog74_Engine_And_SavePersistence_Audit), Test_AchievementsCore_Catalog74_Engine_And_SavePersistence_Audit),
            (nameof(Test_AchievementsHooks_AllCategories_And_RewardPayout_Audit), Test_AchievementsHooks_AllCategories_And_RewardPayout_Audit),
            (nameof(Test_AchievementsUI_Modal_Filters_And_UnlockToast_Audit), Test_AchievementsUI_Modal_Filters_And_UnlockToast_Audit),

            // Combat, Enemies, Waves, Modular Player (13)
            (nameof(Test_MonsterTacticalEvaluator_EncirclementAndKiting), Test_MonsterTacticalEvaluator_EncirclementAndKiting),
            (nameof(Test_AttackTokenDispatcher_AnticipatoryAcquisitionAndEviction), Test_AttackTokenDispatcher_AnticipatoryAcquisitionAndEviction),
            (nameof(Test_NightBrawl_WaveSpawnLeakPrevention_MinionDecoupling_AndBossOrderAudit), Test_NightBrawl_WaveSpawnLeakPrevention_MinionDecoupling_AndBossOrderAudit),
            (nameof(Test_ContextualCombatStance_And_NightHotbarRestrictions), Test_ContextualCombatStance_And_NightHotbarRestrictions),
            (nameof(Test_CombatKinesthetics_ImpactTierScaling_ParryRiposte_And_DodgeStrike), Test_CombatKinesthetics_ImpactTierScaling_ParryRiposte_And_DodgeStrike),
            (nameof(Test_EnvironmentalWallSplat_And_BranchingHeavyFinishers), Test_EnvironmentalWallSplat_And_BranchingHeavyFinishers),
            (nameof(Test_CornCobRepeater_RangedWeaponAsset_And_CornSpecScaling), Test_CornCobRepeater_RangedWeaponAsset_And_CornSpecScaling),
            (nameof(Test_MeleeAttack_LineOfSight_ObstacleOcclusion_Audit), Test_MeleeAttack_LineOfSight_ObstacleOcclusion_Audit),
            (nameof(Test_PlayerModular_CombatOverhaul_HeavyChain_RecoveryHold_ActionCancels_And_ZeroWarnings_Audit), Test_PlayerModular_CombatOverhaul_HeavyChain_RecoveryHold_ActionCancels_And_ZeroWarnings_Audit),
            (nameof(Test_CombatPolish_FrameData_CancelMatrix_TrackingLockOff_TokenFairness_And_ZeroGC_Audit), Test_CombatPolish_FrameData_CancelMatrix_TrackingLockOff_TokenFairness_And_ZeroGC_Audit),
            (nameof(Test_PlayerModular_AttackTrail_Alignment_Scale_And_BareHands_Lifecycle_Audit), Test_PlayerModular_AttackTrail_Alignment_Scale_And_BareHands_Lifecycle_Audit),
            (nameof(Test_PlayerHitReaction_AllMonsterHits_And_Guards_Audit), Test_PlayerHitReaction_AllMonsterHits_And_Guards_Audit),
            (nameof(Test_WaveProgression100Day_BossCadence_StatScaling_And_500WaveQuota_Audit), Test_WaveProgression100Day_BossCadence_StatScaling_And_500WaveQuota_Audit),

            // Economy, Workbench, Armor, Upgrades, Orders (10)
            (nameof(Test_PlayerWallet_TransactionIntegrity_BuyDeduction_SellIncrement_And_FullInventoryRefund), Test_PlayerWallet_TransactionIntegrity_BuyDeduction_SellIncrement_And_FullInventoryRefund),
            (nameof(Test_DailyEconomyManager_DailyPriceRolling_DirtyDiscount_And_DayTransitionSnapshot), Test_DailyEconomyManager_DailyPriceRolling_DirtyDiscount_And_DayTransitionSnapshot),
            (nameof(Test_WeaponUpgrade_Level1To10_DamageScalingAndCost), Test_WeaponUpgrade_Level1To10_DamageScalingAndCost),
            (nameof(Test_ArmorUpgrade_Level1To10_MitigationProgression), Test_ArmorUpgrade_Level1To10_MitigationProgression),
            (nameof(Test_ArmorSystem_FullStatWiring_MitigationMath_And_InformativeUI_Audit), Test_ArmorSystem_FullStatWiring_MitigationMath_And_InformativeUI_Audit),
            (nameof(Test_SpecializationTree_SinglePathExclusivity_And_Progression), Test_SpecializationTree_SinglePathExclusivity_And_Progression),
            (nameof(Test_SweetPotatoCombatSet_BonusEvaluation), Test_SweetPotatoCombatSet_BonusEvaluation),
            (nameof(Test_Workbench_SaveLoadHydration_FullStatePreservation), Test_Workbench_SaveLoadHydration_FullStatePreservation),
            (nameof(Test_Axis1_EconomyMonteCarloSolvency_And_LandDeedROI_Audit), Test_Axis1_EconomyMonteCarloSolvency_And_LandDeedROI_Audit),
            (nameof(Test_BoardOrders_GDDDirtyCleanPricing_Multiplier12x_Delivery_And_ScenePlacement_Audit), Test_BoardOrders_GDDDirtyCleanPricing_Multiplier12x_Delivery_And_ScenePlacement_Audit),

            // Farming (5)
            (nameof(Test_FarmlandTile_WorldItemPickup_SpawnOnFullInventory), Test_FarmlandTile_WorldItemPickup_SpawnOnFullInventory),
            (nameof(Test_PlayerInventory_MultiStack_PlantSeedHotbarConsumptionPriorityAudit), Test_PlayerInventory_MultiStack_PlantSeedHotbarConsumptionPriorityAudit),
            (nameof(Test_FarmlandTile_NightAndGrowingSuppression_Audit), Test_FarmlandTile_NightAndGrowingSuppression_Audit),
            (nameof(Test_BioCatalystNightOverdrive_CropGrowthAndLootEscalation), Test_BioCatalystNightOverdrive_CropGrowthAndLootEscalation),
            (nameof(Test_Farmland_Day1CapacityAndWorkbenchExpansion_Audit), Test_Farmland_Day1CapacityAndWorkbenchExpansion_Audit),

            // Narrative, Storyline, Quests, Day 0->1 Transition (8)
            (nameof(Test_Storyline_Subsystem_Engine_Progression_And_Persistence), Test_Storyline_Subsystem_Engine_Progression_And_Persistence),
            (nameof(Test_Storyline_RuleSpecificity_Determinism_Audit), Test_Storyline_RuleSpecificity_Determinism_Audit),
            (nameof(Test_Storyline_ZeroGC_Allocation_Invariant_Audit), Test_Storyline_ZeroGC_Allocation_Invariant_Audit),
            (nameof(Test_Storyline_ModalSafetyGate_NightBrawl_Audit), Test_Storyline_ModalSafetyGate_NightBrawl_Audit),
            (nameof(Test_Day0_To_Day1_SleepFadeAndStarterKitTransition_Audit), Test_Day0_To_Day1_SleepFadeAndStarterKitTransition_Audit),
            (nameof(Test_SideQuest_FirstSteps_Progression_GatherAndPlant), Test_SideQuest_FirstSteps_Progression_GatherAndPlant),
            (nameof(Test_QuestLogUI_Aggregation_Progress_FinishUnfinishFilters_And_ZeroGC_Audit), Test_QuestLogUI_Aggregation_Progress_FinishUnfinishFilters_And_ZeroGC_Audit),
            (nameof(Test_HundredDayGreenhollowStoryline_MilestonesJournalsAndObjectives_Audit), Test_HundredDayGreenhollowStoryline_MilestonesJournalsAndObjectives_Audit),

            // V0.4 — 100-Day Balanced Rebalancing & Persistence (4)
            (nameof(Test_V04_Campaign100Day_BossSupply_And_AdaptiveIntermissionSkip_Audit), Test_V04_Campaign100Day_BossSupply_And_AdaptiveIntermissionSkip_Audit),
            (nameof(Test_V04_CombatScaling_TaroPreDR_NormalizedMaxHP_And_SetBonuses_Audit), Test_V04_CombatScaling_TaroPreDR_NormalizedMaxHP_And_SetBonuses_Audit),
            (nameof(Test_V04_FoodGastronomy_InstantRecovery_KitchenWater_And_MerchantGuards_Audit), Test_V04_FoodGastronomy_InstantRecovery_KitchenWater_And_MerchantGuards_Audit),
            (nameof(Test_V04_HomesteadLogistics_HarvestMoon_WellRested_And_SaveCompatibility_Audit), Test_V04_HomesteadLogistics_HarvestMoon_WellRested_And_SaveCompatibility_Audit),

            // V0.5 — Storyline 100-Day Overhaul (5)
            (nameof(Test_V05_BossNarrative18Encounters_NoThreatGate_And_Day100EndingGuard_Audit), Test_V05_BossNarrative18Encounters_NoThreatGate_And_Day100EndingGuard_Audit),
            (nameof(Test_V05_CutsceneDirector_PauseFreeze_SkipTeardown_And_CanonicalLore_Audit), Test_V05_CutsceneDirector_PauseFreeze_SkipTeardown_And_CanonicalLore_Audit),
            (nameof(Test_V05_SaveHydration_AtmosphereEndless_And_LegacyJournalMigration_Audit), Test_V05_SaveHydration_AtmosphereEndless_And_LegacyJournalMigration_Audit),
            (nameof(Test_V05_MultiLineDialogue_PortraitFallback_JournalUnread_And_MerchantArc_Audit), Test_V05_MultiLineDialogue_PortraitFallback_JournalUnread_And_MerchantArc_Audit),
            (nameof(Test_V05_HundredDayObjectives_Cooldowns_And_ResourcesAssetParity_Audit), Test_V05_HundredDayObjectives_Cooldowns_And_ResourcesAssetParity_Audit),

            // V0.6 — Achievement Panel Polish, Manual Claim & Pause Side-Panel (3)
            (nameof(Test_V06_Achievements_ManualClaim_BackwardSave_And_GoldNoLeak_Audit), Test_V06_Achievements_ManualClaim_BackwardSave_And_GoldNoLeak_Audit),
            (nameof(Test_V06_Achievements_RulesHygiene_PerDoctrineMastery_And_WorkbenchRespec_Audit), Test_V06_Achievements_RulesHygiene_PerDoctrineMastery_And_WorkbenchRespec_Audit),
            (nameof(Test_V06_AchievementUI_ToastGuards_SingleEsc_BossTrophyStrip_And_PauseSidePanel_Audit), Test_V06_AchievementUI_ToastGuards_SingleEsc_BossTrophyStrip_And_PauseSidePanel_Audit),
        };

        internal static IEnumerable<TestCaseData> GetNUnitTestCases()
        {
            for (int i = 0; i < TestRegistry.Length; i++)
            {
                string name = TestRegistry[i].Name;
                yield return new TestCaseData(name).SetName(name);
            }
        }

        internal static bool RunTestByName(string testName)
        {
            for (int i = 0; i < TestRegistry.Length; i++)
            {
                if (TestRegistry[i].Name == testName)
                {
                    return TestRegistry[i].Run();
                }
            }

            Debug.LogError($"[AUDIT-SUITE] Unknown test name '{testName}' in TestRegistry.");
            return false;
        }

        [MenuItem("FarmBeware/Tests/Run Comprehensive Audit Tests")]
        public static void RunAllTests()
        {
            Debug.Log("[AUDIT-SUITE] ========================================================");
            Debug.Log("[AUDIT-SUITE] === STARTING DEEP AUDIT & AUTOMATED TEST VERIFICATION ===");
            Debug.Log("[AUDIT-SUITE] ========================================================");

            ResetTestAuditHarness();

            int passed = 0;
            int total = TestRegistry.Length;

            for (int i = 0; i < total; i++)
            {
                if (TestRegistry[i].Run())
                {
                    passed++;
                }
            }

            Debug.Log("[AUDIT-SUITE] ========================================================");
            Debug.Log($"[AUDIT-SUITE] Complete! Passed: {passed}/{total}");
            if (passed == total)
            {
                Debug.Log($"✅ [AUDIT-SUITE] ALL {total} COMPREHENSIVE AUDIT TESTS PASSED SUCCESSFULLY!");
            }
            else
            {
                Debug.LogError($"❌ [AUDIT-SUITE] {total - passed} AUDIT TESTS FAILED!");
            }
            Debug.Log("[AUDIT-SUITE] ========================================================");

            // Post-run scene cleanup: trim transient floating combat texts spawned during testing
            CleanupTransientFloatingText();
        }

        #region Shared Test Mocks
        private class MockTimeService : ITimeService
        {
            public int CurrentDay { get; set; } = 1;
            public float TimeOfDay { get; set; } = 16.0f;
            public float CurrentHour { get; set; } = 16.0f;
            public DayPhase CurrentPhase { get; set; } = DayPhase.Dusk;
            public bool IsNight => CurrentPhase == DayPhase.Night;
            public bool IsNightEncounterCleared { get; set; } = false;
            public bool UseContinuousTime => true;
#pragma warning disable CS0067
            public event System.Action<int> OnMinuteChanged;
            public event System.Action<int, DayPhase> OnPhaseChanged;
            public event System.Action<int> OnDayChanged;
#pragma warning restore CS0067
            public void StartNightPhase() { CurrentPhase = DayPhase.Night; }
            public void AdvanceToNextDay() { CurrentDay++; CurrentPhase = DayPhase.Day; }
        }

        private class MockKitchenStation : KitchenStation
        {
            protected override KitchenRecipe FindRecipeFor(ItemData item, int slotIndex) => null;
        }

        private class TestAuditModal : IModalWindow
        {
            public bool IsOpen { get; set; } = true;
            public void OpenModal() { IsOpen = true; }
            public void CloseModal() { IsOpen = false; }
        }

        private class MockCameraService : ICameraService
        {
            public CameraMode CurrentMode { get; private set; } = CameraMode.Gameplay;
            public Camera MainCamera => null;
            public Camera TrophyCamera => null;
            public Camera WardrobeCamera => null;
            public void SetMode(CameraMode mode, Transform contextRoot = null)
            {
                CurrentMode = mode;
            }
            public void PositionPlayerBehindTrophyCamera() { }
        }

        private class MockVehicleCutsceneService : ICutsceneService
        {
            private bool _isPlaying = false;
            public bool IsCutscenePlaying => _isPlaying;
            public bool IsBossFocusActive => false;
            public event System.Action OnCutsceneStarted;
            public event System.Action OnCutsceneEnded;

            public void SetPlaying(bool playing)
            {
                _isPlaying = playing;
                if (playing) OnCutsceneStarted?.Invoke();
                else OnCutsceneEnded?.Invoke();
            }

            public void PlayCutscene(CutsceneId cutsceneId, System.Action onComplete = null)
            {
                switch (cutsceneId)
                {
                    case CutsceneId.Day0Opening:
                        PlayOpeningCutscene(onComplete);
                        break;
                    case CutsceneId.Night1FirstRaid:
                        PlayNight1Cutscene(onComplete);
                        break;
                    default:
                        SetPlaying(true);
                        onComplete?.Invoke();
                        SetPlaying(false);
                        break;
                }
            }

            public void PlayOpeningCutscene(System.Action onComplete)
            {
                SetPlaying(true);
                onComplete?.Invoke();
                SetPlaying(false);
            }

            public void PlayNight1Cutscene(System.Action onComplete)
            {
                SetPlaying(true);
                onComplete?.Invoke();
                SetPlaying(false);
            }

            public void SkipCurrentCutscene()
            {
                SetPlaying(false);
            }
        }

        // Test 116: WoodenBoard_TwoColumn sprite, normalized layout regions, and Tier 1 + Tier 2 panel theme contracts
        internal static bool Test_WoodenBoardPanels_TwoColumnThemeAndHierarchy_Audit()
        {
            var cleanup = new List<GameObject>();
            var renamedOriginals = new List<(Transform tr, string origName)>();
            GameObject uiCanvasGO = null;
            bool hadCanvas = false;
            bool canvasWasActive = true;
            var prevJournalInst = FindStaticField(typeof(JournalUI), "_instance")?.GetValue(null);
            var prevSaveInst = typeof(FeaturesSaveSystem.SaveSystemUI).GetField("instance", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)?.GetValue(null);

            try
            {
                // 1. Verify sprite resolution & non-overlapping two-column layout regions
                Sprite boardSprite = WoodenBoardStyle.GetTwoColumnBoardSprite();
                if (boardSprite == null)
                {
                    Debug.LogError("[Test 116] WoodenBoardStyle.GetTwoColumnBoardSprite() returned null!");
                    return false;
                }

                if (WoodenBoardStyle.LeftPaneMax.x >= WoodenBoardStyle.RightPaneMin.x)
                {
                    Debug.LogError($"[Test 116] Left/Right panes overlap! LeftMaxX={WoodenBoardStyle.LeftPaneMax.x}, RightMinX={WoodenBoardStyle.RightPaneMin.x}");
                    return false;
                }

                // 2. Verify Canvas host & preserve any pre-existing scene panels
                var resolvedCanvas = CanvasHelper.ResolveMainUICanvas();
                uiCanvasGO = resolvedCanvas != null ? resolvedCanvas.gameObject : GameObject.Find("UI_Canvas");
                if (uiCanvasGO == null)
                {
                    uiCanvasGO = new GameObject("UI_Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                    uiCanvasGO.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
                    cleanup.Add(uiCanvasGO);
                }
                else
                {
                    hadCanvas = true;
                    canvasWasActive = uiCanvasGO.activeSelf;
                    if (!canvasWasActive) uiCanvasGO.SetActive(true);
                }

                string[] panelNames = { "JournalPanel", "Panel_QuestLog", "Panel_MerchantShop", "Panel_OrderBoard", "Panel_SavingSystem" };
                foreach (var pName in panelNames)
                {
                    var pre = uiCanvasGO.transform.Find(pName);
                    if (pre != null)
                    {
                        renamedOriginals.Add((pre, pName));
                        pre.name = "__PreExisting_" + pName;
                    }
                }

                // A. StoveUIManager.ApplyWoodenBoardTheme()
                var stoveHost = new GameObject("Test_StoveHost_116", typeof(RectTransform));
                cleanup.Add(stoveHost);
                var stovePanel = new GameObject("Test_StovePanel_116", typeof(RectTransform), typeof(Image));
                stovePanel.transform.SetParent(stoveHost.transform, false);
                var stoveUI = stoveHost.AddComponent<StoveUIManager>();
                typeof(StoveUIManager).GetField("panelStove", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.SetValue(stoveUI, stovePanel);
                stoveUI.ApplyWoodenBoardTheme();
                if (stovePanel.GetComponent<Image>().sprite != boardSprite || stovePanel.transform.Find("PlaqueTitleText") == null)
                {
                    Debug.LogError("[Test 116] StoveUIManager did not apply WoodenBoard_TwoColumn sprite & PlaqueTitleText!");
                    return false;
                }

                // B. WorkbenchUI
                var wbHost = new GameObject("Test_Workbench_116", typeof(RectTransform));
                cleanup.Add(wbHost);
                var prevWb = FeaturesWorkbench.UI.WorkbenchUI.Instance;
                try
                {
                    typeof(FeaturesWorkbench.UI.WorkbenchUI).GetProperty("Instance")?.SetValue(null, null);
                    var wbComp = wbHost.AddComponent<FeaturesWorkbench.UI.WorkbenchUI>();
                    typeof(FeaturesWorkbench.UI.WorkbenchUI)
                        .GetMethod("BuildUIHierarchyIfNeeded", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                        ?.Invoke(wbComp, null);
                    var wbDialogImg = wbHost.transform.Find("WorkbenchRoot/DialogBorder/Dialog")?.GetComponent<Image>();
                    if (wbDialogImg == null || wbDialogImg.sprite != boardSprite || wbDialogImg.transform.Find("PlaqueTitleText") == null)
                    {
                        Debug.LogError("[Test 116] WorkbenchUI did not apply WoodenBoard_TwoColumn sprite & PlaqueTitleText!");
                        return false;
                    }
                }
                finally
                {
                    typeof(FeaturesWorkbench.UI.WorkbenchUI).GetProperty("Instance")?.SetValue(null, prevWb);
                }

                // C. JournalUI
                FindStaticField(typeof(JournalUI), "_instance")?.SetValue(null, null);
                var journalHost = new GameObject("Test_Journal_116");
                cleanup.Add(journalHost);
                var journalUI = journalHost.AddComponent<JournalUI>();
                journalUI.EnsureUIHierarchy();
                var journalPanelTr = uiCanvasGO.transform.Find("JournalPanel");
                if (journalPanelTr != null) cleanup.Add(journalPanelTr.gameObject);
                var journalImg = journalPanelTr?.GetComponent<Image>();
                if (journalImg == null || journalImg.sprite != boardSprite || journalPanelTr.Find("EntryListPane/EntryScrollView/Viewport/EntryListContent") == null)
                {
                    Debug.LogError($"[Test 116] JournalUI failed: panel={(journalPanelTr != null)}, spriteMatch={(journalImg != null && journalImg.sprite == boardSprite)}, list={(journalPanelTr != null && journalPanelTr.Find("EntryListPane/EntryScrollView/Viewport/EntryListContent") != null)}");
                    return false;
                }

                // D. QuestLogUI
                var qlHost = new GameObject("Test_QuestLog_116");
                cleanup.Add(qlHost);
                var qlUI = qlHost.AddComponent<QuestLogUI>();
                qlUI.EnsureUIHierarchy();
                var qlRoot = uiCanvasGO.transform.Find("Panel_QuestLog");
                if (qlRoot != null) cleanup.Add(qlRoot.gameObject);
                var qlCardImg = qlRoot?.Find("QuestLogModalCard")?.GetComponent<Image>();
                if (qlCardImg == null || qlCardImg.sprite != boardSprite || qlRoot.Find("QuestLogModalCard/QuestScrollView/Viewport/QuestsContent") == null)
                {
                    Debug.LogError("[Test 116] QuestLogUI did not preserve QuestScrollView path with wooden board sprite!");
                    return false;
                }

                // E. MerchantShopUI
                var shopHost = new GameObject("Test_Shop_116");
                cleanup.Add(shopHost);
                var shopUI = shopHost.AddComponent<MerchantShopUI>();
                shopUI.EnsureUIHierarchy();
                var shopRoot = uiCanvasGO.transform.Find("Panel_MerchantShop");
                if (shopRoot != null) cleanup.Add(shopRoot.gameObject);
                var shopCardImg = shopRoot?.Find("ShopModalCard")?.GetComponent<Image>();
                if (shopCardImg == null || shopCardImg.sprite != boardSprite || shopRoot.Find("ShopModalCard/CategoryFilterBar") == null)
                {
                    Debug.LogError("[Test 116] MerchantShopUI did not construct wooden two-column board!");
                    return false;
                }

                // F. OrderBoardUI
                var obHost = new GameObject("Test_OrderBoard_116");
                cleanup.Add(obHost);
                var obUI = obHost.AddComponent<OrderBoardUI>();
                obUI.EnsureUIHierarchy();
                var obRoot = uiCanvasGO.transform.Find("Panel_OrderBoard");
                if (obRoot != null) cleanup.Add(obRoot.gameObject);
                var obCardImg = obRoot?.Find("OrderBoardModalCard")?.GetComponent<Image>();
                if (obCardImg == null || obCardImg.sprite != boardSprite || obRoot.Find("OrderBoardModalCard/OrderScrollView/Viewport/OrdersContent") == null)
                {
                    Debug.LogError("[Test 116] OrderBoardUI did not construct wooden two-column board!");
                    return false;
                }

                // G. SaveSystemUI
                typeof(FeaturesSaveSystem.SaveSystemUI).GetField("instance", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)?.SetValue(null, null);
                var saveHost = new GameObject("Test_SaveSystem_116");
                cleanup.Add(saveHost);
                var saveUI = saveHost.AddComponent<FeaturesSaveSystem.SaveSystemUI>();
                typeof(FeaturesSaveSystem.SaveSystemUI)
                    .GetMethod("EnsureUIHierarchy", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                    ?.Invoke(saveUI, null);
                var saveRoot = uiCanvasGO.transform.Find("Panel_SavingSystem");
                if (saveRoot != null) cleanup.Add(saveRoot.gameObject);
                var saveCardImg = saveRoot?.Find("SaveModalCard")?.GetComponent<Image>();
                if (saveCardImg == null || saveCardImg.sprite != boardSprite || saveRoot.Find("SaveModalCard/NewSaveSection") == null)
                {
                    Debug.LogError($"[Test 116] SaveSystemUI failed: root={(saveRoot != null)}, spriteMatch={(saveCardImg != null && saveCardImg.sprite == boardSprite)}, newSave={(saveRoot != null && saveRoot.Find("SaveModalCard/NewSaveSection") != null)}");
                    return false;
                }

                // H. SinkManager.ApplyWoodenBoardTheme()
                var sinkHost = new GameObject("Test_SinkPanel_116", typeof(RectTransform), typeof(Image));
                cleanup.Add(sinkHost);
                sinkHost.transform.SetParent(uiCanvasGO.transform, false);
                var sinkUI = sinkHost.AddComponent<SinkManager>();
                sinkUI.ApplyWoodenBoardTheme();
                if (sinkHost.GetComponent<Image>().sprite != boardSprite || sinkHost.transform.Find("PlaqueTitleText") == null)
                {
                    Debug.LogError("[Test 116] SinkManager did not apply WoodenBoard_TwoColumn sprite & PlaqueTitleText!");
                    return false;
                }

                Debug.Log("✅ Test 116: WoodenBoard_TwoColumn sprite, normalized layout regions, and all 8 UI panel themes verified.");
                return true;
            }
            catch (System.Exception ex)
            {
                Debug.LogError($"[Test 116] Exception: {ex.Message}\n{ex.StackTrace}");
                return false;
            }
            finally
            {
                for (int i = cleanup.Count - 1; i >= 0; i--)
                {
                    if (cleanup[i] != null) Object.DestroyImmediate(cleanup[i]);
                }
                for (int i = 0; i < renamedOriginals.Count; i++)
                {
                    if (renamedOriginals[i].tr != null) renamedOriginals[i].tr.name = renamedOriginals[i].origName;
                }
                if (hadCanvas && uiCanvasGO != null && !canvasWasActive) uiCanvasGO.SetActive(false);
                FindStaticField(typeof(JournalUI), "_instance")?.SetValue(null, prevJournalInst);
                typeof(FeaturesSaveSystem.SaveSystemUI).GetField("instance", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)?.SetValue(null, prevSaveInst);
            }
        }
        #endregion
    }

    /// <summary>
    /// NUnit EditMode test fixture exposing all 55 consolidated audit tests to Unity Test Runner and CI.
    /// </summary>
    [TestFixture]
    public class GameplayAndHUDNUnitSuite
    {
        private const string MainScenePath = "Assets/Scenes/MainScene.unity";

        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            if (SceneManager.GetActiveScene().path != MainScenePath)
            {
                EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
            }
        }

        [SetUp]
        public void SetUp() => GameplayAndHUDTests.PrepareSingleTestHarness();

        [TearDown]
        public void TearDown() => GameplayAndHUDTests.CleanupTransientFloatingText();

        [TestCaseSource(typeof(GameplayAndHUDTests), nameof(GameplayAndHUDTests.GetNUnitTestCases))]
        public void AuditTest(string testName)
        {
            Assert.IsTrue(GameplayAndHUDTests.RunTestByName(testName), $"{testName} failed. Check Unity Console logs for details.");
        }
    }
}
