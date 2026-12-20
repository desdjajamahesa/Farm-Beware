using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using FarmBeware.Core.Runtime;
using FarmBeware.Features.Quest;
using FeaturesAchievements;
using FeaturesEconomy;
using FeaturesInteraction;
using FeaturesRendering.Vision;
using FeaturesStoryline.Cutscenes;
using FeaturesTime;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FarmBeware.PlayModeTests
{
    [TestFixture]
    public class AuditRegressionTests_MainSceneSmoke_PlayMode : PlayModeTestBase
    {
        private static int _teardownSceneCounter;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            PreExistingDdolRoots.Clear();
            CaptureDdolRoots(PreExistingDdolRoots);
            EnsureAfterSceneLoadService<INarrativeObjectiveService, QuestManager>();
            EnsureAfterSceneLoadService<IAchievementService, AchievementManager>();

            BeginLogCapture();
            Time.timeScale = 1f;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            EndLogCapture();

            Time.timeScale = 1f;

            if (ServiceLocator.TryResolve<IModalStackService>(out IModalStackService modalStack) && modalStack != null)
            {
                modalStack.CloseAll();
            }

            if (OpeningCutsceneController.HasInstance &&
                OpeningCutsceneController.Instance != null &&
                OpeningCutsceneController.Instance.IsOpeningCutscenePlaying)
            {
                OpeningCutsceneController.Instance.SkipCurrentCutscene();
            }

            if (Night1CutsceneController.HasInstance &&
                Night1CutsceneController.Instance != null &&
                Night1CutsceneController.Instance.IsNight1CutscenePlaying)
            {
                Night1CutsceneController.Instance.SkipCurrentCutscene();
            }

            UIModalHelper.ClearAllPauseLocks();
            UIModalHelper.ClearAllPauseMenuBlocks();
            UIModalHelper.IsSleepTransitionInProgress = false;
            UIModalHelper.IsSaveUIOpen = false;

            Scene emptyScene = SceneManager.CreateScene("M53_EmptyTeardownScene_" + _teardownSceneCounter++);
            SceneManager.SetActiveScene(emptyScene);

            Scene mainScene = SceneManager.GetSceneByName(SceneNames.MainScene);
            if (mainScene.IsValid() && mainScene.isLoaded)
            {
                AsyncOperation unloadOp = SceneManager.UnloadSceneAsync(mainScene);
                if (unloadOp != null)
                {
                    while (!unloadOp.isDone)
                    {
                        yield return null;
                    }
                }
            }

            DestroyNewDdolRoots(PreExistingDdolRoots);
            PreExistingDdolRoots.Clear();

            yield return null;

            ServiceLocator.Reset();
            CanvasHelper.ClearCache();
            CameraCacheUtility.Invalidate();
            InvokeRuntimeStaticResets();
            Time.timeScale = 1f;
        }

        [UnityTest]
        public IEnumerator M53_MainScene_RealSceneBoot_RegistersAllCoreServicesAndBootstrapsDailyReportWithZeroErrors()
        {
            AsyncOperation loadOp = SceneManager.LoadSceneAsync(SceneNames.MainScene, LoadSceneMode.Single);
            Assert.IsNotNull(loadOp, "MainScene must be loadable from Build Settings.");
            while (!loadOp.isDone)
            {
                yield return null;
            }

            // Allow Awake, Start, and OnSceneLoaded bootstraps to execute.
            for (int i = 0; i < 5; i++)
            {
                yield return null;
            }

            Scene activeScene = SceneManager.GetActiveScene();
            Assert.AreEqual(SceneNames.MainScene, activeScene.name);

            // Core contracts & M0.3 ISP sub-interfaces
            Assert.IsNotNull(ServiceLocator.Resolve<ITimeService>(), "ITimeService missing in MainScene.");
            Assert.IsNotNull(ServiceLocator.Resolve<IDayNightClockReader>(), "IDayNightClockReader missing in MainScene.");
            Assert.IsNotNull(ServiceLocator.Resolve<IDayNightClockEvents>(), "IDayNightClockEvents missing in MainScene.");
            Assert.IsNotNull(ServiceLocator.Resolve<IDayNightClockController>(), "IDayNightClockController missing in MainScene.");
            Assert.IsNotNull(ServiceLocator.Resolve<IWalletService>(), "IWalletService missing in MainScene.");
            Assert.IsNotNull(ServiceLocator.Resolve<IDailyEconomyService>(), "IDailyEconomyService missing in MainScene.");
            Assert.IsNotNull(ServiceLocator.Resolve<IDailyReportService>(), "IDailyReportService missing in MainScene (DailyEconomyManager bootstrap).");
            Assert.IsNotNull(ServiceLocator.Resolve<IFarmingService>(), "IFarmingService missing in MainScene.");
            Assert.IsNotNull(ServiceLocator.Resolve<IStorylineService>(), "IStorylineService missing in MainScene.");
            Assert.IsNotNull(ServiceLocator.Resolve<IStorylineQuery>(), "IStorylineQuery missing in MainScene.");
            Assert.IsNotNull(ServiceLocator.Resolve<IStorylineJournalService>(), "IStorylineJournalService missing in MainScene.");
            Assert.IsNotNull(ServiceLocator.Resolve<IStorylineDispatcher>(), "IStorylineDispatcher missing in MainScene.");
            Assert.IsNotNull(ServiceLocator.Resolve<IStorylinePersistence>(), "IStorylinePersistence missing in MainScene.");
            Assert.IsNotNull(ServiceLocator.Resolve<INarrativeFactBoard>(), "INarrativeFactBoard missing in MainScene.");
            Assert.IsNotNull(ServiceLocator.Resolve<INarrativeObjectiveService>(), "INarrativeObjectiveService missing in MainScene.");
            Assert.IsNotNull(ServiceLocator.Resolve<IAchievementService>(), "IAchievementService missing in MainScene.");
            Assert.IsNotNull(ServiceLocator.Resolve<IAchievementQuery>(), "IAchievementQuery missing in MainScene.");
            Assert.IsNotNull(ServiceLocator.Resolve<IAchievementRewardActions>(), "IAchievementRewardActions missing in MainScene.");
            Assert.IsNotNull(ServiceLocator.Resolve<IPlayerContext>(), "IPlayerContext missing in MainScene.");
            Assert.IsNotNull(ServiceLocator.Resolve<IPlayerInputLockService>(), "IPlayerInputLockService missing in MainScene.");
            Assert.IsNotNull(ServiceLocator.Resolve<IPlayerLocomotionService>(), "IPlayerLocomotionService missing in MainScene.");
            Assert.IsNotNull(ServiceLocator.Resolve<IPlayerVitalsSnapshot>(), "IPlayerVitalsSnapshot missing in MainScene.");
            Assert.IsNotNull(ServiceLocator.Resolve<IPlayerDamageNotifier>(), "IPlayerDamageNotifier missing in MainScene.");
            Assert.IsNotNull(ServiceLocator.Resolve<IBuffStateService>(), "IBuffStateService missing in MainScene.");
            Assert.IsNotNull(ServiceLocator.Resolve<IOutfitStateService>(), "IOutfitStateService missing in MainScene.");
            Assert.IsNotNull(ServiceLocator.Resolve<IWaterService>(), "IWaterService missing in MainScene.");
            Assert.IsNotNull(ServiceLocator.Resolve<IChestArmorStateProvider>(), "IChestArmorStateProvider missing in MainScene.");
            Assert.IsNotNull(ServiceLocator.Resolve<IModalStackService>(), "IModalStackService missing in MainScene.");
            Assert.IsNotNull(ServiceLocator.Resolve<IFadeService>(), "IFadeService missing in MainScene.");
            Assert.IsNotNull(ServiceLocator.Resolve<ICameraService>(), "ICameraService missing in MainScene.");
            Assert.IsNotNull(ServiceLocator.Resolve<IFloatingTextService>(), "IFloatingTextService missing in MainScene.");
            Assert.IsNotNull(ServiceLocator.Resolve<ITrophyService>(), "ITrophyService missing in MainScene.");
            Assert.IsNotNull(ServiceLocator.Resolve<ICutsceneService>(), "ICutsceneService missing in MainScene.");

            // DailyReportModalUI bootstrap verification
            DailyReportModalUI dailyReport = DailyReportModalUI.Instance;
            Assert.IsNotNull(dailyReport, "DailyReportModalUI.Instance must be bootstrapped in MainScene.");
            Assert.IsNotNull(dailyReport.transform.parent, "DailyReportModalUI must be parented under UI_Canvas.");
            Assert.AreEqual("UI_Canvas", dailyReport.transform.parent.name);

            // Active Vision system verification
            Assert.IsNotNull(VisionManager.Instance, "VisionManager must be active in MainScene.");
            Assert.IsTrue(VisionManager.Instance.isActiveAndEnabled, "VisionManager must stay enabled in MainScene.");
            Assert.IsNotNull(VisionManager.Instance.PrimarySource, "VisionManager.PrimarySource (Player VisionSource) must be active.");
            Assert.IsTrue(VisionManager.Instance.PrimarySource.isActiveAndEnabled, "Primary VisionSource must stay enabled.");

            Assert.IsEmpty(UnexpectedErrorLogs, "MainScene boot logged unexpected errors:\n" + string.Join("\n", UnexpectedErrorLogs));
        }

        [UnityTest]
        public IEnumerator M53_MainScene_RealSceneBoot_CoreSceneSystemsPresentAndNoResidualSleepLock()
        {
            AsyncOperation loadOp = SceneManager.LoadSceneAsync(SceneNames.MainScene, LoadSceneMode.Single);
            Assert.IsNotNull(loadOp, "MainScene must be loadable from Build Settings.");
            while (!loadOp.isDone)
            {
                yield return null;
            }

            for (int i = 0; i < 3; i++)
            {
                yield return null;
            }

            Assert.IsNotNull(UnityEngine.Object.FindFirstObjectByType<PlayerControl>(FindObjectsInactive.Exclude),
                "Active PlayerControl must exist in MainScene.");
            Assert.IsNotNull(UnityEngine.Object.FindFirstObjectByType<BedInteractable>(FindObjectsInactive.Include),
                "BedInteractable must exist in MainScene.");
            Assert.IsNotNull(UnityEngine.Object.FindFirstObjectByType<DoorInteractable>(FindObjectsInactive.Include),
                "DoorInteractable must exist in MainScene.");
            Assert.IsNotNull(UnityEngine.Object.FindFirstObjectByType<MerchantShopUI>(FindObjectsInactive.Include),
                "MerchantShopUI must exist in MainScene.");

            Assert.IsFalse(UIModalHelper.IsSleepTransitionInProgress,
                "UIModalHelper.IsSleepTransitionInProgress must be false after initial MainScene load.");
            Assert.IsEmpty(UnexpectedErrorLogs, "MainScene boot logged unexpected errors:\n" + string.Join("\n", UnexpectedErrorLogs));
        }
    }
}
