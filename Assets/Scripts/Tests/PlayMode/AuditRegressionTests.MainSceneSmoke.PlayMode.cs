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
    public class AuditRegressionTests_MainSceneSmoke_PlayMode
    {
        private static int _teardownSceneCounter;

        private readonly HashSet<GameObject> _preExistingDdolRoots = new HashSet<GameObject>();
        private readonly List<string> _unexpectedErrorLogs = new List<string>();
        private bool _capturingLogs;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _preExistingDdolRoots.Clear();
            CaptureDdolRoots(_preExistingDdolRoots);
            EnsureAfterSceneLoadServicesReady();

            _unexpectedErrorLogs.Clear();
            _capturingLogs = true;
            Application.logMessageReceived += HandleLogMessage;

            Time.timeScale = 1f;
            yield return null;
        }

        private static void EnsureAfterSceneLoadServicesReady()
        {
            const BindingFlags staticFlags = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;

            if (ServiceLocator.Resolve<INarrativeObjectiveService>() == null)
            {
                QuestManager[] existingQuests = UnityEngine.Object.FindObjectsByType<QuestManager>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                for (int i = 0; i < existingQuests.Length; i++)
                {
                    if (existingQuests[i] != null) UnityEngine.Object.DestroyImmediate(existingQuests[i].gameObject);
                }
                typeof(QuestManager).GetMethod("ResetStaticState", staticFlags)?.Invoke(null, null);
                typeof(QuestManager).GetMethod("AutoBootstrap", staticFlags)?.Invoke(null, null);
            }

            if (ServiceLocator.Resolve<IAchievementService>() == null)
            {
                AchievementManager[] existingAch = UnityEngine.Object.FindObjectsByType<AchievementManager>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                for (int i = 0; i < existingAch.Length; i++)
                {
                    if (existingAch[i] != null) UnityEngine.Object.DestroyImmediate(existingAch[i].gameObject);
                }
                typeof(AchievementManager).GetMethod("ResetStaticState", staticFlags)?.Invoke(null, null);
                typeof(AchievementManager).GetMethod("AutoBootstrap", staticFlags)?.Invoke(null, null);
            }
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_capturingLogs)
            {
                Application.logMessageReceived -= HandleLogMessage;
                _capturingLogs = false;
            }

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

            DestroyNewDdolRoots(_preExistingDdolRoots);
            _preExistingDdolRoots.Clear();

            yield return null;

            ServiceLocator.Reset();
            CanvasHelper.ClearCache();
            CameraCacheUtility.Invalidate();
            InvokeRuntimeStaticResets();
            Time.timeScale = 1f;
        }

        private void HandleLogMessage(string condition, string stackTrace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Assert || type == LogType.Exception)
            {
                _unexpectedErrorLogs.Add($"[{type}] {condition}");
            }
        }

        private static void CaptureDdolRoots(HashSet<GameObject> target)
        {
            var probe = new GameObject("M53_DdolProbe_Temp");
            UnityEngine.Object.DontDestroyOnLoad(probe);
            Scene ddolScene = probe.scene;
            UnityEngine.Object.DestroyImmediate(probe);

            if (!ddolScene.IsValid() || !ddolScene.isLoaded)
            {
                return;
            }

            GameObject[] roots = ddolScene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i] != null)
                {
                    target.Add(roots[i]);
                }
            }
        }

        private static void DestroyNewDdolRoots(HashSet<GameObject> preExisting)
        {
            var probe = new GameObject("M53_DdolProbe_Temp");
            UnityEngine.Object.DontDestroyOnLoad(probe);
            Scene ddolScene = probe.scene;
            UnityEngine.Object.DestroyImmediate(probe);

            if (!ddolScene.IsValid() || !ddolScene.isLoaded)
            {
                return;
            }

            GameObject[] roots = ddolScene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                GameObject root = roots[i];
                if (root == null || preExisting.Contains(root) || IsTestRunnerObject(root))
                {
                    continue;
                }

                UnityEngine.Object.Destroy(root);
            }
        }

        private static bool IsTestRunnerObject(GameObject root)
        {
            if (root.name.IndexOf("tests runner", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }

            MonoBehaviour[] components = root.GetComponentsInChildren<MonoBehaviour>(true);
            for (int i = 0; i < components.Length; i++)
            {
                if (components[i] == null) continue;
                string typeName = components[i].GetType().Name;
                if (typeName.IndexOf("PlaymodeTestsController", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    typeName.IndexOf("TestRunner", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }

            return false;
        }

        private static void InvokeRuntimeStaticResets()
        {
            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int a = 0; a < assemblies.Length; a++)
            {
                string asmName = assemblies[a].GetName().Name;
                if (!asmName.StartsWith("FarmBeware.", StringComparison.Ordinal) ||
                    asmName.Contains("Tests") ||
                    asmName.Contains("Editor"))
                {
                    continue;
                }

                Type[] types = assemblies[a].GetTypes();
                for (int t = 0; t < types.Length; t++)
                {
                    const BindingFlags flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
                    MethodInfo resetA = types[t].GetMethod("ResetStaticState", flags, null, Type.EmptyTypes, null);
                    if (resetA != null)
                    {
                        resetA.Invoke(null, null);
                    }

                    MethodInfo resetB = types[t].GetMethod("ResetStatics", flags, null, Type.EmptyTypes, null);
                    if (resetB != null)
                    {
                        resetB.Invoke(null, null);
                    }
                }
            }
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

            Assert.IsEmpty(_unexpectedErrorLogs, "MainScene boot logged unexpected errors:\n" + string.Join("\n", _unexpectedErrorLogs));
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
            Assert.IsEmpty(_unexpectedErrorLogs, "MainScene boot logged unexpected errors:\n" + string.Join("\n", _unexpectedErrorLogs));
        }
    }
}
