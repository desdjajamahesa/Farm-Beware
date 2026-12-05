using System;
using System.Collections.Generic;
using System.Reflection;
using FarmBeware.Core.Runtime;
using FeaturesEconomy;
using FeaturesFarming;
using FeaturesRendering.Lighting;
using FeaturesTime;
using FeaturesTime.UI;
using NUnit.Framework;
using TMPro;
using UnityEngine;

namespace FarmBeware.EditorTests
{
    [TestFixture]
    public class AuditRegressionTests_RC02
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            CleanUpManagers();
        }

        [TearDown]
        public void TearDown()
        {
            CleanUpManagers();
            for (int i = _spawned.Count - 1; i >= 0; i--)
            {
                if (_spawned[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(_spawned[i]);
                }
            }
            _spawned.Clear();
        }

        private GameObject Track(GameObject go)
        {
            _spawned.Add(go);
            return go;
        }

        private static void CleanUpManagers()
        {
            DestroyAll<CombatPhaseTrackerUI>();
            DestroyAll<DailyEconomyManager>();
            DestroyAll<FarmlandExpansionManager>();
            DestroyAll<DayNightTimeManager>();
            DestroyAll<TimeManager>();
            DestroyAll<DayActivityTimelineManager>();
        }

        private static void DestroyAll<T>() where T : Component
        {
            T[] found = UnityEngine.Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < found.Length; i++)
            {
                if (found[i] != null)
                {
                    InvokeLifecycle(found[i], "OnDisable");
                    InvokeLifecycle(found[i], "OnDestroy");
                    UnityEngine.Object.DestroyImmediate(found[i].gameObject);
                }
            }
        }

        private T CreateManager<T>(string name) where T : Component
        {
            GameObject go = Track(new GameObject(name));
            T comp = go.AddComponent<T>();
            InvokeLifecycle(comp, "Awake");
            InvokeLifecycle(comp, "OnEnable");
            return comp;
        }

        private static void InvokeLifecycle(object target, string methodName)
        {
            if (target == null) return;
            MethodInfo mi = target.GetType().GetMethod(
                methodName,
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            mi?.Invoke(target, null);
        }

        [Test]
        public void RC02_AdvanceToNextDay_FiresDayAndPhaseEventsExactlyOnce()
        {
            CreateManager<TimeManager>("TimeManager_RC02");
            DayNightTimeManager dnt = CreateManager<DayNightTimeManager>("DayNightTimeManager_RC02");
            ITimeService timeService = dnt;

            int dntDayChanged = 0;
            int anyDayTransitioned = 0;
            int legacyAnyDayChanged = 0;
            int dntPhaseChanged = 0;
            int corePhaseChanged = 0;

            Action<int> onDntDay = _ => dntDayChanged++;
            Action<int> onAnyTransitioned = _ => anyDayTransitioned++;
            Action<int> onLegacyDay = _ => legacyAnyDayChanged++;
            Action<EnvironmentPhase> onDntPhase = _ => dntPhaseChanged++;
            Action<int, DayPhase> onCorePhase = (_, __) => corePhaseChanged++;

            dnt.OnDayChanged += onDntDay;
            DayNightTimeManager.OnAnyDayTransitioned += onAnyTransitioned;
            TimeManager.OnAnyDayChanged += onLegacyDay;
            dnt.OnTimePhaseChanged += onDntPhase;
            timeService.OnPhaseChanged += onCorePhase;

            try
            {
                dnt.AdvanceToNextDay();
            }
            finally
            {
                dnt.OnDayChanged -= onDntDay;
                DayNightTimeManager.OnAnyDayTransitioned -= onAnyTransitioned;
                TimeManager.OnAnyDayChanged -= onLegacyDay;
                dnt.OnTimePhaseChanged -= onDntPhase;
                timeService.OnPhaseChanged -= onCorePhase;
            }

            Assert.AreEqual(1, dntDayChanged, "DayNightTimeManager.OnDayChanged fired multiple times for one AdvanceToNextDay.");
            Assert.AreEqual(1, anyDayTransitioned, "DayNightTimeManager.OnAnyDayTransitioned fired multiple times for one AdvanceToNextDay.");
            Assert.AreEqual(1, legacyAnyDayChanged, "TimeManager.OnAnyDayChanged should fire exactly once.");
            Assert.AreEqual(1, dntPhaseChanged, "DayNightTimeManager.OnTimePhaseChanged fired multiple times for one AdvanceToNextDay.");
            Assert.AreEqual(1, corePhaseChanged, "ITimeService.OnPhaseChanged fired multiple times for one AdvanceToNextDay.");
        }

        [Test]
        public void RC02_AdvanceToNextDay_PreservesDailyEconomySnapshotAndRollsMarketOnce()
        {
            CreateManager<TimeManager>("TimeManager_RC02");
            DayNightTimeManager dnt = CreateManager<DayNightTimeManager>("DayNightTimeManager_RC02");
            DailyEconomyManager econ = CreateManager<DailyEconomyManager>("DailyEconomyManager_RC02");

            econ.dailyMonstersSlain = 5;
            econ.dailyGoldEarnedCombat = 250;
            econ.dailyCropsHarvested = 8;
            econ.dailyCropsSold = 4;
            econ.dailyGoldEarnedTrading = 1800;

            int marketRollCount = 0;
            Action onPricesChanged = () => marketRollCount++;
            econ.OnMarketPricesChanged += onPricesChanged;

            try
            {
                dnt.AdvanceToNextDay();
            }
            finally
            {
                econ.OnMarketPricesChanged -= onPricesChanged;
            }

            Assert.AreEqual(1, marketRollCount, "Daily market prices rolled multiple times during single day transition.");
            Assert.AreEqual(5, econ.lastDayMonstersSlain, "Morning report snapshot lastDayMonstersSlain was overwritten by double dispatch.");
            Assert.AreEqual(250, econ.lastDayGoldEarnedCombat, "Morning report snapshot lastDayGoldEarnedCombat was overwritten.");
            Assert.AreEqual(8, econ.lastDayCropsHarvested, "Morning report snapshot lastDayCropsHarvested was overwritten.");
            Assert.AreEqual(4, econ.lastDayCropsSold, "Morning report snapshot lastDayCropsSold was overwritten.");
            Assert.AreEqual(1800, econ.lastDayGoldEarnedTrading, "Morning report snapshot lastDayGoldEarnedTrading was overwritten.");
            Assert.AreEqual(0, econ.dailyMonstersSlain, "Current day accumulator should reset to 0.");
        }

        [Test]
        public void RC02_AdvanceToNextDay_PreservesHarvestMoonBuffActiveToday()
        {
            CreateManager<TimeManager>("TimeManager_RC02");
            DayNightTimeManager dnt = CreateManager<DayNightTimeManager>("DayNightTimeManager_RC02");
            FarmlandExpansionManager expansion = CreateManager<FarmlandExpansionManager>("FarmlandExpansionManager_RC02");

            expansion.SetHarvestMoonNextDay(true);
            Assert.IsTrue(expansion.IsHarvestMoonNextDay);
            Assert.IsFalse(expansion.IsHarvestMoonActiveToday);

            dnt.AdvanceToNextDay();

            Assert.IsTrue(expansion.IsHarvestMoonActiveToday,
                "Harvest Moon buff was wiped out by double OnAnyDayTransitioned dispatch.");
            Assert.IsFalse(expansion.IsHarvestMoonNextDay,
                "IsHarvestMoonNextDay should be cleared after promoting to active today.");
        }

        [Test]
        public void RC02_CombatPhaseTrackerUI_AndLegacyDirectTimeManagerAdvance_DispatchOnce()
        {
            TimeManager timeMgr = CreateManager<TimeManager>("TimeManager_RC02");
            DayNightTimeManager dnt = CreateManager<DayNightTimeManager>("DayNightTimeManager_RC02");

            int dntDayChanged = 0;
            int anyDayTransitioned = 0;
            Action<int> onDntDay = _ => dntDayChanged++;
            Action<int> onAnyTransitioned = _ => anyDayTransitioned++;
            dnt.OnDayChanged += onDntDay;
            DayNightTimeManager.OnAnyDayTransitioned += onAnyTransitioned;

            try
            {
                timeMgr.AdvanceToNextDay();
            }
            finally
            {
                dnt.OnDayChanged -= onDntDay;
                DayNightTimeManager.OnAnyDayTransitioned -= onAnyTransitioned;
            }

            Assert.AreEqual(1, dntDayChanged, "Direct TimeManager.AdvanceToNextDay should forward once to DayNightTimeManager.OnDayChanged.");
            Assert.AreEqual(1, anyDayTransitioned, "Direct TimeManager.AdvanceToNextDay should forward once to OnAnyDayTransitioned.");

            GameObject trackerGo = Track(new GameObject("CombatPhaseTrackerUI_RC02"));
            trackerGo.AddComponent<TextMeshProUGUI>();
            CombatPhaseTrackerUI tracker = trackerGo.AddComponent<CombatPhaseTrackerUI>();
            InvokeLifecycle(tracker, "Awake");
            InvokeLifecycle(tracker, "OnEnable");

            int legacySubscriptions = CountTargetHandlers(typeof(TimeManager), "OnAnyDayChanged", null, tracker);
            int dntSubscriptions = CountTargetHandlers(typeof(DayNightTimeManager), "OnDayChanged", dnt, tracker);

            Assert.AreEqual(1, dntSubscriptions, "CombatPhaseTrackerUI should subscribe once to DayNightTimeManager.OnDayChanged.");
            Assert.AreEqual(0, legacySubscriptions,
                "CombatPhaseTrackerUI should NOT also subscribe to TimeManager.OnAnyDayChanged when DayNightTimeManager is present.");
        }

        private static int CountTargetHandlers(Type ownerType, string eventFieldName, object instance, object expectedTarget)
        {
            BindingFlags flags = (instance == null ? BindingFlags.Static : BindingFlags.Instance) |
                                 BindingFlags.Public | BindingFlags.NonPublic;
            FieldInfo field = ownerType.GetField(eventFieldName, flags);
            Assert.IsNotNull(field, $"Backing delegate field '{eventFieldName}' not found on {ownerType.Name}.");

            Delegate del = field.GetValue(instance) as Delegate;
            if (del == null) return 0;

            int count = 0;
            Delegate[] list = del.GetInvocationList();
            for (int i = 0; i < list.Length; i++)
            {
                if (ReferenceEquals(list[i].Target, expectedTarget))
                {
                    count++;
                }
            }
            return count;
        }
    }
}
