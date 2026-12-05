using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using FarmBeware.Core.Runtime;
using FeaturesCombat;
using FeaturesCombat.Adapters;
using FeaturesEconomy;
using FeaturesFarming;
using FeaturesInteraction;
using FeaturesSaveSystem;
using FeaturesTime;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FarmBeware.PlayModeTests
{
    [TestFixture]
    public class AuditRegressionTests_RC03_PlayMode
    {
        private readonly List<GameObject> _trackedObjects = new List<GameObject>();
        private readonly List<string> _unexpectedErrorLogs = new List<string>();
        private bool _capturingLogs;

        [SetUp]
        public void SetUp()
        {
            _unexpectedErrorLogs.Clear();
            _capturingLogs = true;
            Application.logMessageReceived += HandleLogMessage;

            CanvasHelper.ClearCache();
            CleanupSceneArtifacts();
            InvokeSubsystemResetIfPresent(typeof(DailyEconomyManager));
            InvokeSubsystemResetIfPresent(typeof(DayTransitionUI));
            InvokeSubsystemResetIfPresent(typeof(DayNightTimeManager));
            InvokeSubsystemResetIfPresent(typeof(FarmingManager));
            InvokeSubsystemResetIfPresent(typeof(SaveSystemManager));
            InvokeSubsystemResetIfPresent(typeof(HitstopCoordinator));
            InvokeSubsystemResetIfPresent(typeof(TraumaCameraShake));
            InvokeSubsystemResetIfPresent(typeof(CombatHitVfxEngine));
            InvokeSubsystemResetIfPresent(typeof(BedSleepConfirmationUI));
            ServiceLocator.Reset();
        }

        [TearDown]
        public void TearDown()
        {
            if (_capturingLogs)
            {
                Application.logMessageReceived -= HandleLogMessage;
                _capturingLogs = false;
            }

            UIModalHelper.ClearAllPauseLocks();

            for (int i = _trackedObjects.Count - 1; i >= 0; i--)
            {
                if (_trackedObjects[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(_trackedObjects[i]);
                }
            }
            _trackedObjects.Clear();

            CleanupSceneArtifacts();
            InvokeSubsystemResetIfPresent(typeof(DailyEconomyManager));
            InvokeSubsystemResetIfPresent(typeof(DayTransitionUI));
            InvokeSubsystemResetIfPresent(typeof(DayNightTimeManager));
            InvokeSubsystemResetIfPresent(typeof(FarmingManager));
            InvokeSubsystemResetIfPresent(typeof(SaveSystemManager));
            InvokeSubsystemResetIfPresent(typeof(HitstopCoordinator));
            InvokeSubsystemResetIfPresent(typeof(TraumaCameraShake));
            InvokeSubsystemResetIfPresent(typeof(CombatHitVfxEngine));
            InvokeSubsystemResetIfPresent(typeof(BedSleepConfirmationUI));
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

        private GameObject Track(GameObject go)
        {
            if (go != null)
            {
                _trackedObjects.Add(go);
            }
            return go;
        }

        private static void CleanupSceneArtifacts()
        {
            DestroyAllOfType<DailyEconomyManager>();
            DestroyAllOfType<DayTransitionUI>();
            DestroyAllOfType<DayNightTimeManager>();
            DestroyAllOfType<TimeManager>();
            DestroyAllOfType<DayActivityTimelineManager>();
            DestroyAllOfType<FarmingManager>();
            DestroyAllOfType<DailyReportModalUI>();
            DestroyAllOfType<OrderBoardUI>();
            DestroyAllOfType<SaveSystemManager>();
            DestroyAllOfType<SaveSystemUI>();
            DestroyAllOfType<DeathScreenUI>();
            DestroyAllOfType<PlayerRespawnController>();
            DestroyAllOfType<EnemyBase>();
            DestroyAllOfType<HitstopCoordinator>();
            DestroyAllOfType<TraumaCameraShake>();
            DestroyAllOfType<CombatHitVfxEngine>();
            DestroyAllOfType<BedSleepConfirmationUI>();
            DestroyAllOfType<ModalStackManager>();

            Canvas[] canvases = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < canvases.Length; i++)
            {
                if (canvases[i] != null &&
                    (canvases[i].gameObject.name == "UI_Canvas" || canvases[i].gameObject.name == "BedSleepCanvas"))
                {
                    UnityEngine.Object.DestroyImmediate(canvases[i].gameObject);
                }
            }
        }

        private static void DestroyAllOfType<T>() where T : Component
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

        private static MethodInfo FindSubsystemResetMethod(Type type)
        {
            MethodInfo[] methods = type.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            for (int i = 0; i < methods.Length; i++)
            {
                object[] attrs = methods[i].GetCustomAttributes(typeof(RuntimeInitializeOnLoadMethodAttribute), false);
                for (int j = 0; j < attrs.Length; j++)
                {
                    var attr = (RuntimeInitializeOnLoadMethodAttribute)attrs[j];
                    if (attr.loadType == RuntimeInitializeLoadType.SubsystemRegistration)
                    {
                        return methods[i];
                    }
                }
            }
            return null;
        }

        private static void InvokeSubsystemResetIfPresent(Type type)
        {
            MethodInfo mi = FindSubsystemResetMethod(type);
            mi?.Invoke(null, null);
        }

        private static void FireRealSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            MethodInfo internalSceneLoaded = typeof(SceneManager).GetMethod(
                "Internal_SceneLoaded",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(internalSceneLoaded, "SceneManager.Internal_SceneLoaded was not found on UnityEngine.SceneManagement.SceneManager.");
            internalSceneLoaded.Invoke(null, new object[] { scene, mode });
        }

        [UnityTest]
        public IEnumerator RC03_SceneReload_RebindsDailyEconomyManagerAndDayTransitionUI_ExactlyOnce()
        {
            // Session 1: Create initial time managers + persistent DDOL economy & transition UI.
            var tm1Go = Track(new GameObject("TimeManager_Session1"));
            tm1Go.AddComponent<TimeManager>();
            var dnt1 = tm1Go.AddComponent<DayNightTimeManager>();

            var economyGo = Track(new GameObject("DailyEconomyManager_DDOL"));
            UnityEngine.Object.DontDestroyOnLoad(economyGo);
            var economy = economyGo.AddComponent<DailyEconomyManager>();

            var transitionGo = Track(new GameObject("DayTransitionUI_DDOL"));
            UnityEngine.Object.DontDestroyOnLoad(transitionGo);
            var dayTransition = transitionGo.AddComponent<DayTransitionUI>();

            yield return null;

            dnt1.AdvanceToNextDay();
            dayTransition.CancelTransition();
            Assert.IsFalse(dayTransition.IsPlayingTransition, "Transition should be cancelled before simulated scene unload.");

            // Destroy Session 1 time manager and wait a frame so Unity completes destruction.
            UnityEngine.Object.Destroy(tm1Go);
            yield return null;

            // Session 2: Spawn fresh scene time managers and simulate real SceneManager.sceneLoaded.
            var tm2Go = Track(new GameObject("TimeManager_Session2"));
            tm2Go.AddComponent<TimeManager>();
            var dnt2 = tm2Go.AddComponent<DayNightTimeManager>();
            yield return null;

            FireRealSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
            yield return null;

            economy.dailyMonstersSlain = 7;
            int priceRollCount = 0;
            Action onPricesChanged = () => priceRollCount++;
            economy.OnMarketPricesChanged += onPricesChanged;

            try
            {
                dnt2.AdvanceToNextDay();

                Assert.AreEqual(1, priceRollCount, "DailyEconomyManager must rebind after scene reload and roll prices exactly once.");
                Assert.AreEqual(7, economy.lastDayMonstersSlain, "DailyEconomyManager must snapshot session 2 stats upon new day.");
                Assert.IsTrue(dayTransition.IsPlayingTransition, "DayTransitionUI must rebind after scene reload and play day transition.");
                Assert.IsNotNull(dayTransition.TitleTextRef);
                Assert.AreEqual("DAY 2", dayTransition.TitleTextRef.text, "DayTransitionUI must display the new day from session 2.");

                // Live-swap check: swap ITimeService while old stub stays alive and ensure old instance is detached.
                var stub2 = new TestTimeServiceStub(dnt2.CurrentDay);
                var stub3 = new TestTimeServiceStub(stub2.CurrentDay);
                ServiceLocator.Register<ITimeService>(stub2);
                FireRealSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
                yield return null;

                ServiceLocator.Register<ITimeService>(stub3);
                FireRealSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
                yield return null;

                priceRollCount = 0;
                stub2.AdvanceToNextDay();
                Assert.AreEqual(0, priceRollCount, "Old ITimeService instance must be unsubscribed after rebind to new instance.");

                stub3.AdvanceToNextDay();
                Assert.AreEqual(1, priceRollCount, "Rebound live ITimeService instance must trigger DailyEconomyManager exactly once.");
            }
            finally
            {
                economy.OnMarketPricesChanged -= onPricesChanged;
                dayTransition.CancelTransition();
            }

            Assert.IsEmpty(_unexpectedErrorLogs, string.Join("\n", _unexpectedErrorLogs));
        }

        [UnityTest]
        public IEnumerator RC03_DuplicateSingletonTeardown_PreservesPrimaryServiceLocatorRegistrations()
        {
            var economyPrimary = Track(new GameObject("DailyEconomy_Primary")).AddComponent<DailyEconomyManager>();
            var dntPrimary = Track(new GameObject("DayNightTime_Primary")).AddComponent<DayNightTimeManager>();
            var reportPrimary = Track(new GameObject("DailyReport_Primary")).AddComponent<DailyReportModalUI>();
            var farmingPrimary = Track(new GameObject("FarmingManager_Primary")).AddComponent<FarmingManager>();
            yield return null;

            // Spawn duplicates that must self-destruct in Awake() without unregistering primary services.
            Track(new GameObject("DailyEconomy_Dup")).AddComponent<DailyEconomyManager>();
            Track(new GameObject("DayNightTime_Dup")).AddComponent<DayNightTimeManager>();
            Track(new GameObject("DailyReport_Dup")).AddComponent<DailyReportModalUI>();
            Track(new GameObject("FarmingManager_Dup")).AddComponent<FarmingManager>();
            yield return null;

            Assert.AreSame(economyPrimary, ServiceLocator.Resolve<IDailyEconomyService>(), "Duplicate DailyEconomyManager OnDestroy must not unregister primary IDailyEconomyService.");
            Assert.AreSame(economyPrimary, DailyEconomyManager.Instance);
            Assert.AreSame(dntPrimary, ServiceLocator.Resolve<ITimeService>(), "Duplicate DayNightTimeManager OnDestroy must not unregister primary ITimeService.");
            Assert.AreSame(dntPrimary, DayNightTimeManager.Instance);
            Assert.AreSame(reportPrimary, ServiceLocator.Resolve<IDailyReportService>(), "Duplicate DailyReportModalUI OnDestroy must not unregister primary IDailyReportService.");
            Assert.AreSame(farmingPrimary, ServiceLocator.Resolve<IFarmingService>(), "Duplicate FarmingManager OnDestroy must not unregister primary IFarmingService.");
            Assert.AreSame(farmingPrimary, FarmingManager.Instance);

            Assert.IsEmpty(_unexpectedErrorLogs, string.Join("\n", _unexpectedErrorLogs));
        }

        [UnityTest]
        public IEnumerator RC03_FarmingManagerTeardown_ClearsInstanceAndUnregistersService()
        {
            var fmGo = Track(new GameObject("FarmingManager_Primary"));
            var fm = fmGo.AddComponent<FarmingManager>();
            yield return null;

            Assert.IsTrue(ReferenceEquals(FarmingManager.Instance, fm));
            Assert.IsTrue(ReferenceEquals(ServiceLocator.Resolve<IFarmingService>(), fm));

            UnityEngine.Object.Destroy(fmGo);
            yield return null;

            Assert.IsTrue(ReferenceEquals(FarmingManager.Instance, null), "FarmingManager.OnDestroy must reset FarmingManager.Instance to true C# null.");

            FieldInfo servicesField = typeof(ServiceLocator).GetField("_services", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(servicesField, "ServiceLocator._services field not found.");
            var servicesMap = (IDictionary)servicesField.GetValue(null);
            Assert.IsFalse(servicesMap.Contains(typeof(IFarmingService)), "FarmingManager.OnDestroy must explicitly unregister IFarmingService from ServiceLocator.");
            Assert.IsNull(ServiceLocator.Resolve<IFarmingService>());

            Assert.IsEmpty(_unexpectedErrorLogs, string.Join("\n", _unexpectedErrorLogs));
        }

        [UnityTest]
        public IEnumerator RC03_QuittingGuard_PreventsGhostSpawns_AndSubsystemResetRestoresCleanState()
        {
            yield return VerifyQuittingAndResetFor<DailyEconomyManager>(
                () => DailyEconomyManager.Instance,
                () => DailyEconomyManager.Instance != null);
            yield return VerifyQuittingAndResetFor<HitstopCoordinator>(
                () => HitstopCoordinator.Instance,
                () => HitstopCoordinator.Instance != null);
            yield return VerifyQuittingAndResetFor<TraumaCameraShake>(
                () => TraumaCameraShake.Instance,
                () => TraumaCameraShake.Instance != null);
            yield return VerifyQuittingAndResetFor<CombatHitVfxEngine>(
                () => CombatHitVfxEngine.Instance,
                () => CombatHitVfxEngine.Instance != null);
            yield return VerifyQuittingAndResetFor<SaveSystemManager>(
                () => SaveSystemManager.Instance,
                () => SaveSystemManager.Instance != null);
            yield return VerifyQuittingAndResetFor<BedSleepConfirmationUI>(
                () =>
                {
                    BedSleepConfirmationUI.Show("1x Corn", null, null);
                    return UnityEngine.Object.FindFirstObjectByType<BedSleepConfirmationUI>(FindObjectsInactive.Include);
                },
                () =>
                {
                    BedSleepConfirmationUI.Show("1x Corn", null, null);
                    return UnityEngine.Object.FindFirstObjectByType<BedSleepConfirmationUI>(FindObjectsInactive.Include) != null;
                });

            Assert.IsEmpty(_unexpectedErrorLogs, string.Join("\n", _unexpectedErrorLogs));
        }

        private IEnumerator VerifyQuittingAndResetFor<T>(Func<T> accessSingleton, Func<bool> canSpawnAfterReset) where T : Component
        {
            DestroyAllOfType<T>();
            InvokeSubsystemResetIfPresent(typeof(T));
            yield return null;

            MethodInfo resetMethod = FindSubsystemResetMethod(typeof(T));
            Assert.IsNotNull(resetMethod, $"{typeof(T).Name} must define a [RuntimeInitializeOnLoadMethod(SubsystemRegistration)] reset method.");

            MethodInfo quitMethod = typeof(T).GetMethod("OnApplicationQuit", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            Assert.IsNotNull(quitMethod, $"{typeof(T).Name} must implement OnApplicationQuit() to set its quitting guard.");

            T spawned = accessSingleton();
            Assert.IsNotNull(spawned, $"{typeof(T).Name} should instantiate normally before quitting.");
            quitMethod.Invoke(spawned, null);
            UnityEngine.Object.Destroy(spawned.gameObject);
            yield return null;

            T ghostResult = accessSingleton();
            Assert.IsNull(ghostResult, $"{typeof(T).Name} must return null after OnApplicationQuit.");
            T[] lingering = UnityEngine.Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Assert.AreEqual(0, lingering.Length, $"{typeof(T).Name} must not spawn a ghost GameObject when quitting.");

            resetMethod.Invoke(null, null);
            Assert.IsTrue(canSpawnAfterReset(), $"{typeof(T).Name} must allow clean instantiation again after SubsystemRegistration reset.");

            DestroyAllOfType<T>();
            CleanupSceneArtifacts();
            yield return null;
        }

        [UnityTest]
        public IEnumerator RC03_TeardownCallers_DoNotSpawnGhostSingletonsOnDisable()
        {
            DestroyAllOfType<SaveSystemManager>();
            DestroyAllOfType<DailyEconomyManager>();
            DestroyAllOfType<HitstopCoordinator>();
            yield return null;

            var respawnGo = Track(new GameObject("RespawnCaller_Test"));
            respawnGo.AddComponent<PlayerRespawnController>();
            var saveUiGo = Track(new GameObject("SaveUICaller_Test"));
            saveUiGo.AddComponent<SaveSystemUI>();
            var orderBoardGo = Track(new GameObject("OrderBoardCaller_Test"));
            orderBoardGo.AddComponent<OrderBoardUI>();
            var deathUiGo = Track(new GameObject("DeathUICaller_Test"));
            deathUiGo.AddComponent<DeathScreenUI>();
            var enemyGo = Track(new GameObject("EnemyCaller_Test", typeof(BoxCollider)));
            enemyGo.AddComponent<EnemyBase>();

            yield return null;

            // Simulate singletons having already been torn down during scene unload before caller OnDisable runs.
            DestroyAllOfType<SaveSystemManager>();
            DestroyAllOfType<DailyEconomyManager>();
            DestroyAllOfType<HitstopCoordinator>();
            yield return null;

            Assert.AreEqual(0, UnityEngine.Object.FindObjectsByType<SaveSystemManager>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length);
            Assert.AreEqual(0, UnityEngine.Object.FindObjectsByType<DailyEconomyManager>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length);
            Assert.AreEqual(0, UnityEngine.Object.FindObjectsByType<HitstopCoordinator>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length);

            UnityEngine.Object.Destroy(respawnGo);
            UnityEngine.Object.Destroy(saveUiGo);
            UnityEngine.Object.Destroy(orderBoardGo);
            UnityEngine.Object.Destroy(deathUiGo);
            UnityEngine.Object.Destroy(enemyGo);
            yield return null;

            Assert.AreEqual(0, UnityEngine.Object.FindObjectsByType<SaveSystemManager>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length,
                "Disabling/destroying SaveSystemManager callers must not spawn a ghost SaveSystemManager.");
            Assert.AreEqual(0, UnityEngine.Object.FindObjectsByType<DailyEconomyManager>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length,
                "Disabling/destroying OrderBoardUI must not spawn a ghost DailyEconomyManager.");
            Assert.AreEqual(0, UnityEngine.Object.FindObjectsByType<HitstopCoordinator>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length,
                "Disabling/destroying EnemyBase must not spawn a ghost HitstopCoordinator.");

            Assert.IsEmpty(_unexpectedErrorLogs, string.Join("\n", _unexpectedErrorLogs));
        }

        private sealed class TestTimeServiceStub : ITimeService
        {
            public int CurrentDay { get; private set; }
            public float TimeOfDay => 0f;
            public float CurrentHour => 6f;
            public FarmBeware.Core.Runtime.DayPhase CurrentPhase => FarmBeware.Core.Runtime.DayPhase.Day;
            public bool IsNight => false;
            public bool IsNightEncounterCleared => false;
            public bool UseContinuousTime => true;

            public event Action<int> OnMinuteChanged;
            public event Action<int, FarmBeware.Core.Runtime.DayPhase> OnPhaseChanged;
            public event Action<int> OnDayChanged;

            public TestTimeServiceStub(int startDay)
            {
                CurrentDay = startDay;
            }

            public void StartNightPhase()
            {
                OnPhaseChanged?.Invoke(CurrentDay, FarmBeware.Core.Runtime.DayPhase.Night);
            }

            public void AdvanceToNextDay()
            {
                CurrentDay++;
                OnMinuteChanged?.Invoke(0);
                OnDayChanged?.Invoke(CurrentDay);
                OnPhaseChanged?.Invoke(CurrentDay, FarmBeware.Core.Runtime.DayPhase.Day);
            }
        }
    }
}
