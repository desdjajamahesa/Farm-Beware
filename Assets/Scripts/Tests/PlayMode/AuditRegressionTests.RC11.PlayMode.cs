using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using FarmBeware.Core.Runtime;
using FeaturesCombat.Adapters;
using FeaturesEconomy;
using FeaturesInteraction;
using FeaturesTime;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace FarmBeware.PlayModeTests
{
    [TestFixture]
    public class AuditRegressionTests_RC11_PlayMode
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

            ResetModalAndTimeState();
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
            ResetModalAndTimeState();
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

        private static void ResetModalAndTimeState()
        {
            MethodInfo resetMi = typeof(UIModalHelper).GetMethod("ResetStaticState", BindingFlags.Static | BindingFlags.NonPublic);
            resetMi?.Invoke(null, null);
            UIModalHelper.ClearAllPauseLocks();
            UIModalHelper.ClearAllPauseMenuBlocks();
            UIModalHelper.IsSaveUIOpen = false;
            Time.timeScale = 1f;
        }

        private static void CleanupSceneArtifacts()
        {
            DestroyAllOfType<BedInteractable>();
            DestroyAllOfType<BedSleepConfirmationUI>();
            DestroyAllOfType<DailyReportModalUI>();
            DestroyAllOfType<DayNightTimeManager>();
            DestroyAllOfType<TimeManager>();
            DestroyAllOfType<DayActivityTimelineManager>();
            DestroyAllOfType<PlayerRespawnController>();
            DestroyAllOfType<DeathScreenUI>();
            DestroyAllOfType<FeaturesSaveSystem.SaveSystemUI>();
            DestroyAllOfType<FeaturesSaveSystem.SaveSystemManager>();
            DestroyAllOfType<InventoryManagerUI>();
            DestroyAllOfType<HitstopCoordinator>();
            DestroyAllOfType<TraumaCameraShake>();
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

        private Canvas CreateTestUiCanvas()
        {
            var canvasGo = Track(new GameObject("UI_Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            return canvas;
        }

        [UnityTest]
        public IEnumerator RC11_BedInteractable_SpamAndAutoSleep_AllowsSingleSleepTransition()
        {
            // Sub-case A: Rapid double Interact() during Day 0 sleep must only start ONE sleep coroutine.
            var fadeStub = new TestFadeServiceStub();
            var timeStub = new TestTimeServiceStub(startDay: 0);
            var playerGoA = Track(new GameObject("Bed_Player_A"));
            var playerCtx = playerGoA.AddComponent<TestPlayerContextStub>();
            ServiceLocator.Register<IFadeService>(fadeStub);
            ServiceLocator.Register<ITimeService>(timeStub);
            ServiceLocator.Register<IPlayerContext>(playerCtx);

            var bedGoA = Track(new GameObject("Bed_SubcaseA"));
            var bedA = bedGoA.AddComponent<BedInteractable>();
            yield return null;

            bedA.Interact(playerCtx.Transform.gameObject);
            bedA.Interact(playerCtx.Transform.gameObject);

            yield return new WaitForSecondsRealtime(1.6f);

            Assert.AreEqual(1, fadeStub.FadeInCount, "Spamming BedInteractable.Interact() must trigger only 1 sleep fade.");
            Assert.AreEqual(1, timeStub.AdvanceToNextDayCount, "Spamming BedInteractable.Interact() must advance day only once.");

            // Clean up Sub-case A before testing Daytime Sleep + 18:00 Auto-Sleep collision
            DestroyAllOfType<BedInteractable>();
            ResetModalAndTimeState();
            ServiceLocator.Reset();

            // Sub-case B: Triggering 18:00 Auto-Sleep while RoutineDaytimeSleep fade is active must be blocked.
            var fadeStubB = new TestFadeServiceStub();
            var playerGoB = Track(new GameObject("Bed_Player_B"));
            var playerCtxB = playerGoB.AddComponent<TestPlayerContextStub>();
            ServiceLocator.Register<IFadeService>(fadeStubB);
            ServiceLocator.Register<IPlayerContext>(playerCtxB);

            var timeGo = Track(new GameObject("TimeManager_AutoSleep_Test"));
            timeGo.AddComponent<TimeManager>();
            var dnt = timeGo.AddComponent<DayNightTimeManager>();
            yield return null;
            dnt.SetDayAndTime(1, 17.95f);
            dnt.SetPaused(false);

            var bedGoB = Track(new GameObject("Bed_SubcaseB"));
            var bedB = bedGoB.AddComponent<BedInteractable>();
            yield return null;

            // Interact opens BedSleepConfirmationUI during daytime -> confirm sleep immediately.
            bedB.Interact(playerCtxB.Transform.gameObject);
            var confirmUI = UnityEngine.Object.FindFirstObjectByType<BedSleepConfirmationUI>(FindObjectsInactive.Include);
            Assert.IsNotNull(confirmUI, "BedSleepConfirmationUI must appear for daytime sleep.");
            MethodInfo confirmMi = typeof(BedSleepConfirmationUI).GetMethod("HandleConfirm", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(confirmMi, "BedSleepConfirmationUI.HandleConfirm method not found.");
            confirmMi.Invoke(confirmUI, null);

            // Wait one frame while RoutineDaytimeSleep is mid-fade before 18:00 triggers.
            yield return null;

            int autoSleepCount = 0;
            Action onAutoSleep = () => autoSleepCount++;
            dnt.OnAutoSleepTriggered += onAutoSleep;
            try
            {
                MethodInfo triggerAutoSleepMi = typeof(DayNightTimeManager).GetMethod("TriggerAutoSleep", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.IsNotNull(triggerAutoSleepMi, "DayNightTimeManager.TriggerAutoSleep method not found.");
                triggerAutoSleepMi.Invoke(dnt, null);

                Assert.AreEqual(0, autoSleepCount, "18:00 Auto-Sleep must NOT collide while BedInteractable daytime sleep fade is active.");
                Assert.IsFalse(dnt.IsAutoSleepTriggered, "IsAutoSleepTriggered must stay false while BedInteractable sleep is in progress.");
            }
            finally
            {
                dnt.OnAutoSleepTriggered -= onAutoSleep;
            }

            // Wait for daytime sleep to finish cleanly.
            yield return new WaitForSecondsRealtime(1.5f);
            Assert.IsFalse(playerCtxB.HasInputLock("BedSleep"));

            Assert.IsEmpty(_unexpectedErrorLogs, string.Join("\n", _unexpectedErrorLogs));
        }

        [UnityTest]
        public IEnumerator RC11_BedInteractable_DisableOrDestroyMidSleep_ReleasesBedSleepInputLock()
        {
            var fadeStub = new TestFadeServiceStub();
            var timeStub = new TestTimeServiceStub(startDay: 0);
            var playerGo = Track(new GameObject("Bed_Player_LockTest"));
            var playerCtx = playerGo.AddComponent<TestPlayerContextStub>();
            ServiceLocator.Register<IFadeService>(fadeStub);
            ServiceLocator.Register<ITimeService>(timeStub);
            ServiceLocator.Register<IPlayerContext>(playerCtx);

            var bedGo = Track(new GameObject("Bed_LockTest"));
            var bed = bedGo.AddComponent<BedInteractable>();
            yield return null;

            bed.Interact(playerCtx.Transform.gameObject);
            yield return null;

            Assert.IsTrue(playerCtx.HasInputLock("BedSleep"), "BedSleep input lock should be active during sleep.");
            Assert.IsTrue(UIModalHelper.HasPauseMenuBlock("BedSleep"), "BedSleep pause menu block should be active during sleep.");

            // Destroy BedInteractable mid-sleep before coroutine finishes its finally block.
            UnityEngine.Object.Destroy(bedGo);
            yield return null;

            Assert.IsFalse(playerCtx.HasInputLock("BedSleep"), "Destroying BedInteractable mid-sleep must release 'BedSleep' input lock.");
            Assert.IsFalse(UIModalHelper.HasPauseMenuBlock("BedSleep"), "Destroying BedInteractable mid-sleep must release 'BedSleep' pause menu block.");

            Assert.IsEmpty(_unexpectedErrorLogs, string.Join("\n", _unexpectedErrorLogs));
        }

        [UnityTest]
        public IEnumerator RC11_PauseStackIntegrity_RespawnAndDeathScreenAndInventoryRespectActivePauseLocks()
        {
            // Sub-case A: PlayerRespawnController must NOT wipe active PauseMenu lock with raw Time.timeScale = 1f.
            var fadeStub = new TestFadeServiceStub();
            ServiceLocator.Register<IFadeService>(fadeStub);

            var respawnGo = Track(new GameObject("Respawn_PauseStack_Test"));
            var respawn = respawnGo.AddComponent<PlayerRespawnController>();
            yield return null;

            UIModalHelper.AddPauseLock("PauseMenu");
            UIModalHelper.AddPauseLock("DeathScreenUI");
            Assert.AreEqual(0f, Time.timeScale, 0.0001f);

            respawn.ExecuteBedRespawn();
            yield return null;

            Assert.IsTrue(UIModalHelper.HasPauseLock("PauseMenu"), "PauseMenu pause lock must remain active.");
            Assert.AreEqual(0f, Time.timeScale, 0.0001f, "PlayerRespawnController must not reset Time.timeScale = 1f while another pause lock is held.");
            respawn.StopAllCoroutines();
            UnityEngine.Object.DestroyImmediate(respawnGo);
            DestroyAllOfType<DeathScreenUI>();
            yield return null;

            // Sub-case B: DeathScreenUI.Update must acquire pause lock via UIModalHelper rather than raw Time.timeScale = 0f.
            UIModalHelper.ClearAllPauseLocks();
            Assert.AreEqual(1f, Time.timeScale, 0.0001f);

            CreateTestUiCanvas();
            var deathGo = Track(new GameObject("DeathScreen_PauseStack_Test"));
            var deathUI = deathGo.AddComponent<DeathScreenUI>();
            deathUI.Open();
            Assert.IsTrue(UIModalHelper.HasPauseLock("DeathScreenUI"));

            // Simulate external pause lock release while DeathScreenUI remains open.
            UIModalHelper.RemovePauseLock("DeathScreenUI");
            Assert.AreEqual(1f, Time.timeScale, 0.0001f);

            yield return null;

            Assert.IsTrue(UIModalHelper.HasPauseLock("DeathScreenUI"), "DeathScreenUI.Update must restore pause state through UIModalHelper.AddPauseLock.");
            Assert.AreEqual(0f, Time.timeScale, 0.0001f);
            deathUI.CloseInstant();

            // Sub-case C: InventoryManagerUI.CloseAllUI must preserve Time.timeScale == 0f when PauseMenu holds lock.
            UIModalHelper.AddPauseLock("PauseMenu");
            var invUiGo = Track(new GameObject("InventoryUI_PauseStack_Test"));
            var invUI = invUiGo.AddComponent<InventoryManagerUI>();
            yield return null;

            invUI.CloseAllUI();
            Assert.IsTrue(UIModalHelper.HasPauseLock("PauseMenu"));
            Assert.AreEqual(0f, Time.timeScale, 0.0001f, "InventoryManagerUI.CloseAllUI must keep Time.timeScale == 0f while PauseMenu holds a pause lock.");

            UIModalHelper.RemovePauseLock("PauseMenu");
            Assert.AreEqual(1f, Time.timeScale, 0.0001f);

            Assert.IsEmpty(_unexpectedErrorLogs, string.Join("\n", _unexpectedErrorLogs));
        }

        [UnityTest]
        public IEnumerator RC11_ModalDestroyCleanup_ReleasesSaveUIFlagAndInputLocks()
        {
            // Sub-case A: Destroying BedSleepConfirmationUI while open must clear UIModalHelper.IsSaveUIOpen.
            CreateTestUiCanvas();
            BedSleepConfirmationUI.Show("1x Corn", null, null);
            Assert.IsTrue(UIModalHelper.IsSaveUIOpen, "Showing BedSleepConfirmationUI should set IsSaveUIOpen = true.");

            var sleepConfirm = UnityEngine.Object.FindFirstObjectByType<BedSleepConfirmationUI>(FindObjectsInactive.Include);
            Assert.IsNotNull(sleepConfirm);
            UnityEngine.Object.Destroy(sleepConfirm.gameObject);
            yield return null;

            Assert.IsFalse(UIModalHelper.IsSaveUIOpen, "Destroying BedSleepConfirmationUI while open must clear UIModalHelper.IsSaveUIOpen.");

            // Sub-case B: Destroying DailyReportModalUI while open must release "DailyReportUI" input lock.
            var reportPlayerGo = Track(new GameObject("Report_Player_Test"));
            var playerCtx = reportPlayerGo.AddComponent<TestPlayerContextStub>();
            ServiceLocator.Register<IPlayerContext>(playerCtx);

            var reportGo = Track(new GameObject("DailyReportModal_Test"));
            var report = reportGo.AddComponent<DailyReportModalUI>();
            yield return null;

            report.ShowReport(1, () => { });
            Assert.IsTrue(playerCtx.HasInputLock("DailyReportUI"), "ShowReport must acquire 'DailyReportUI' input lock.");

            UnityEngine.Object.Destroy(reportGo);
            yield return null;

            Assert.IsFalse(playerCtx.HasInputLock("DailyReportUI"), "Destroying DailyReportModalUI while open must release 'DailyReportUI' input lock.");

            Assert.IsEmpty(_unexpectedErrorLogs, string.Join("\n", _unexpectedErrorLogs));
        }

        [UnityTest]
        public IEnumerator RC11_HitstopCoordinator_FreezesCountdownAndDeferredKnockbackWhilePaused()
        {
            var targetGo = Track(new GameObject("HitstopTarget_Test"));
            var rb = targetGo.AddComponent<Rigidbody>();
            rb.useGravity = false;
            rb.isKinematic = false;
            rb.linearVelocity = Vector3.zero;
            yield return null;

            HitstopCoordinator.Instance.RegisterHitstop(targetGo, 0.08f, 0f);
            HitstopCoordinator.Instance.QueueKnockbackOrApply(targetGo, Vector3.forward * 10f);
            Assert.IsTrue(HitstopCoordinator.Instance.IsEntityInHitstop(targetGo));

            UIModalHelper.AddPauseLock("PauseMenu");
            Assert.AreEqual(0f, Time.timeScale, 0.0001f);

            yield return new WaitForSecondsRealtime(0.15f);

            Assert.IsTrue(HitstopCoordinator.Instance.IsEntityInHitstop(targetGo),
                "Hitstop countdown must freeze while game is paused (Time.timeScale == 0f / active pause lock).");
            Assert.Less(rb.linearVelocity.sqrMagnitude, 0.001f,
                "Deferred knockback must NOT fire while paused.");

            UIModalHelper.RemovePauseLock("PauseMenu");
            Assert.AreEqual(1f, Time.timeScale, 0.0001f);

            yield return new WaitForSecondsRealtime(0.15f);

            Assert.IsFalse(HitstopCoordinator.Instance.IsEntityInHitstop(targetGo),
                "Hitstop countdown must resume and complete once unpaused.");

            Assert.IsEmpty(_unexpectedErrorLogs, string.Join("\n", _unexpectedErrorLogs));
        }

        private sealed class TestFadeServiceStub : IFadeService
        {
            public int FadeInCount { get; private set; }
            public int FadeOutCount { get; private set; }

            public void FadeIn(float duration, Action onComplete = null)
            {
                FadeInCount++;
                onComplete?.Invoke();
            }

            public void FadeOut(float duration, Action onComplete = null)
            {
                FadeOutCount++;
                onComplete?.Invoke();
            }
        }

        private sealed class TestTimeServiceStub : ITimeService
        {
            public int CurrentDay { get; private set; }
            public int AdvanceToNextDayCount { get; private set; }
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
                AdvanceToNextDayCount++;
                CurrentDay++;
                OnMinuteChanged?.Invoke(0);
                OnDayChanged?.Invoke(CurrentDay);
                OnPhaseChanged?.Invoke(CurrentDay, FarmBeware.Core.Runtime.DayPhase.Day);
            }
        }

        private sealed class TestPlayerContextStub : MonoBehaviour, IPlayerContext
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
                if (Transform != null)
                {
                    Transform.position = position;
                    Transform.rotation = rotation;
                }
            }
            public void RestoreStats(int health, float stamina, float hunger, float thirst) { }
            public void UpdateEquipmentVisual(int slotIndex) { }
            public T GetPlayerComponent<T>() where T : class => null;
        }
    }
}
