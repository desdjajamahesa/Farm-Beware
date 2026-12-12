using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using FarmBeware.Core.Runtime;
using FeaturesCommon;
using FeaturesEconomy;
using FeaturesInteraction;
using FeaturesStoryline;
using FeaturesStoryline.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace FarmBeware.PlayModeTests
{
    [TestFixture]
    public class AuditRegressionTests_DailyReport_PlayMode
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

            ResetStaticStates();
            CanvasHelper.ClearCache();
            CleanupSceneArtifacts();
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

            for (int i = _trackedObjects.Count - 1; i >= 0; i--)
            {
                if (_trackedObjects[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(_trackedObjects[i]);
                }
            }
            _trackedObjects.Clear();

            CleanupSceneArtifacts();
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

        private GameObject Track(GameObject go)
        {
            if (go != null) _trackedObjects.Add(go);
            return go;
        }

        private static void ResetStaticStates()
        {
            typeof(UIModalHelper).GetMethod("ResetStaticState", BindingFlags.Static | BindingFlags.NonPublic)?.Invoke(null, null);
            typeof(DailyEconomyManager).GetMethod("ResetStaticState", BindingFlags.Static | BindingFlags.NonPublic)?.Invoke(null, null);
            typeof(DailyReportModalUI).GetMethod("ResetStaticState", BindingFlags.Static | BindingFlags.NonPublic)?.Invoke(null, null);
            typeof(StorylineManager).GetMethod("ResetStaticState", BindingFlags.Static | BindingFlags.NonPublic)?.Invoke(null, null);
            typeof(StorylineUI).GetMethod("ResetStaticState", BindingFlags.Static | BindingFlags.NonPublic)?.Invoke(null, null);
            UIModalHelper.ClearAllPauseLocks();
            UIModalHelper.ClearAllPauseMenuBlocks();
            UIModalHelper.IsSaveUIOpen = false;
            Time.timeScale = 1f;
        }

        private static void CleanupSceneArtifacts()
        {
            DestroyAllOfType<BedInteractable>();
            DestroyAllOfType<DailyReportModalUI>();
            DestroyAllOfType<DailyEconomyManager>();
            DestroyAllOfType<StorylineManager>();
            DestroyAllOfType<StorylineUI>();
            DestroyAllOfType<FadeManager>();
            DestroyAllOfType<ModalStackManager>();

            Canvas[] canvases = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < canvases.Length; i++)
            {
                if (canvases[i] != null && canvases[i].gameObject.name == "UI_Canvas")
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

        private static GameObject CreateTestUiCanvas()
        {
            var go = new GameObject("UI_Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            return go;
        }

        [UnityTest]
        public IEnumerator DailyReport_DailyEconomyManagerBootstrap_RegistersServiceWhenUiCanvasExists()
        {
            GameObject uiCanvas = Track(CreateTestUiCanvas());
            Track(new GameObject("DailyEconomyManager")).AddComponent<DailyEconomyManager>();

            yield return null;

            IDailyReportService resolved = ServiceLocator.Resolve<IDailyReportService>();
            Assert.IsNotNull(resolved, "DailyEconomyManager.Start must bootstrap IDailyReportService when UI_Canvas exists.");
            Assert.IsInstanceOf<DailyReportModalUI>(resolved);

            DailyReportModalUI modal = (DailyReportModalUI)resolved;
            Assert.AreSame(uiCanvas.transform, modal.transform.parent,
                "Bootstrapped DailyReportModalUI must be parented under UI_Canvas.");
            Assert.IsEmpty(_unexpectedErrorLogs, string.Join("\n", _unexpectedErrorLogs));
        }

        [UnityTest]
        public IEnumerator DailyReport_NightSleepWithFadeManager_FadesOutBeforeModalAndContinueClosesCleanly()
        {
            GameObject uiCanvas = Track(CreateTestUiCanvas());

            GameObject fadeGo = Track(new GameObject("FadePanel", typeof(RectTransform), typeof(Image)));
            fadeGo.transform.SetParent(uiCanvas.transform, false);
            Image fadeImg = fadeGo.GetComponent<Image>();
            fadeImg.color = new Color(0f, 0f, 0f, 0f);
            FadeManager fadeMgr = fadeGo.AddComponent<FadeManager>();
            typeof(FadeManager)
                .GetField("fadeImage", BindingFlags.Instance | BindingFlags.NonPublic)
                ?.SetValue(fadeMgr, fadeImg);

            var timeStub = new NightTimeServiceStub(startDay: 1);
            ServiceLocator.Register<ITimeService>(timeStub);

            Track(new GameObject("DailyEconomyManager")).AddComponent<DailyEconomyManager>();

            var playerGo = Track(new GameObject("Player"));
            var playerCtx = playerGo.AddComponent<PlayerContextStub>();
            ServiceLocator.Register<IPlayerContext>(playerCtx);

            var bedGo = Track(new GameObject("BedInteractable"));
            var bed = bedGo.AddComponent<BedInteractable>();

            yield return null;

            bed.Interact(playerGo);

            float deadline = Time.realtimeSinceStartup + 3.0f;
            DailyReportModalUI reportUI = DailyReportModalUI.Instance;
            while (!reportUI.IsOpen && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.IsTrue(reportUI.IsOpen, "DailyReportModalUI must open after night-sleep transition.");
            Assert.IsFalse(fadeImg.raycastTarget,
                "FadeManager must have faded out (raycastTarget == false) before DailyReportModalUI opens.");
            Assert.LessOrEqual(fadeImg.color.a, 0.05f,
                "FadeManager overlay alpha must be cleared before DailyReportModalUI opens.");
            Assert.AreEqual(uiCanvas.transform.childCount - 1, reportUI.transform.GetSiblingIndex(),
                "DailyReportModalUI must move to last sibling so no UI_Canvas overlay occludes it.");

            Button continueBtn = reportUI.transform.Find("Panel_DailyReport/Card_Dialog/Btn_Continue")?.GetComponent<Button>();
            Assert.IsNotNull(continueBtn, "Btn_Continue must exist inside DailyReportModalUI.");
            continueBtn.onClick.Invoke();

            yield return null;

            Assert.IsFalse(reportUI.IsOpen, "Clicking Btn_Continue must close DailyReportModalUI.");
            Assert.IsFalse(UIModalHelper.IsSleepTransitionInProgress,
                "Night-sleep transition lock must clear after DailyReport closes.");
            Assert.IsFalse(playerCtx.HasInputLock("DailyReportUI"),
                "'DailyReportUI' input lock must be released after clicking Continue.");
            Assert.IsFalse(playerCtx.HasInputLock("BedSleep"),
                "'BedSleep' input lock must be released after sleep transition completes.");
            Assert.AreEqual(2, timeStub.CurrentDay, "Night sleep must advance day to Day 2.");
            Assert.IsEmpty(_unexpectedErrorLogs, string.Join("\n", _unexpectedErrorLogs));
        }

        private sealed class NightTimeServiceStub : ITimeService
        {
            public int CurrentDay { get; private set; }
            public float TimeOfDay => 0.9f;
            public float CurrentHour => 22f;
            public DayPhase CurrentPhase { get; private set; } = DayPhase.Night;
            public bool IsNight => CurrentPhase == DayPhase.Night;
            public bool IsNightEncounterCleared => true;
            public bool UseContinuousTime => true;

            public event Action<int> OnMinuteChanged;
            public event Action<int, DayPhase> OnPhaseChanged;
            public event Action<int> OnDayChanged;

            public NightTimeServiceStub(int startDay)
            {
                CurrentDay = startDay;
            }

            public void StartNightPhase()
            {
                CurrentPhase = DayPhase.Night;
                OnPhaseChanged?.Invoke(CurrentDay, CurrentPhase);
            }

            public void AdvanceToNextDay()
            {
                CurrentDay++;
                CurrentPhase = DayPhase.Day;
                OnMinuteChanged?.Invoke(0);
                OnDayChanged?.Invoke(CurrentDay);
                OnPhaseChanged?.Invoke(CurrentDay, CurrentPhase);
            }
        }

        private sealed class PlayerContextStub : MonoBehaviour, IPlayerContext
        {
            private readonly HashSet<string> _locks = new HashSet<string>();

            public Transform Transform => transform;
            public bool IsInputLocked { get; set; }
            public bool IsGodMode => false;
            public int Health => 100;
            public float Stamina => 100f;
            public float Hunger => 100f;
            public float Thirst => 100f;

            public void PlayAnimation(string triggerName) { }
            public void TriggerPlantAnimation() { }
            public void TriggerWaterAnimation() { }
            public void TriggerHarvestAnimation() { }
            public void CancelFarmAction() { }
            public void ApplyKnockback(Vector3 direction, float force) { }
            public void ApplyStun(float duration) { }
            public void SetControlLock(bool locked) { IsInputLocked = locked; }

            public void AddInputLock(string source)
            {
                if (!string.IsNullOrEmpty(source)) _locks.Add(source);
                IsInputLocked = _locks.Count > 0;
            }

            public void RemoveInputLock(string source)
            {
                if (!string.IsNullOrEmpty(source)) _locks.Remove(source);
                IsInputLocked = _locks.Count > 0;
            }

            public void ClearAllInputLocks()
            {
                _locks.Clear();
                IsInputLocked = false;
            }

            public bool HasInputLock(string source) => !string.IsNullOrEmpty(source) && _locks.Contains(source);

            public bool HasLockOtherThan(string excludedSource)
            {
                foreach (var l in _locks)
                {
                    if (l != excludedSource) return true;
                }
                return false;
            }

            public void StopMovement() { }
            public void Teleport(Vector3 position, Quaternion rotation)
            {
                transform.position = position;
                transform.rotation = rotation;
            }
            public void RestoreStats(int health, float stamina, float hunger, float thirst) { }
            public void UpdateEquipmentVisual(int slotIndex) { }
            public T GetPlayerComponent<T>() where T : class => null;
        }
    }
}
