using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using FarmBeware.Core.Runtime;
using FeaturesCombat;
using FeaturesCombat.Adapters;
using FeaturesEconomy;
using FeaturesFarming;
using FeaturesKitchen;
using FeaturesSaveSystem;
using FeaturesTime;
using FeaturesWorkbench;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace FarmBeware.PlayModeTests
{
    [TestFixture]
    public class AuditRegressionTests_RC12_PlayMode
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

            ResetStaticState();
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
            ResetStaticState();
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

        private static void ResetStaticState()
        {
            MethodInfo resetModalMi = typeof(UIModalHelper).GetMethod("ResetStaticState", BindingFlags.Static | BindingFlags.NonPublic);
            resetModalMi?.Invoke(null, null);
            UIModalHelper.ClearAllPauseLocks();
            UIModalHelper.ClearAllPauseMenuBlocks();
            UIModalHelper.IsSaveUIOpen = false;

            MethodInfo resetDeathMi = typeof(DeathScreenUI).GetMethod("ResetStaticState", BindingFlags.Static | BindingFlags.NonPublic);
            resetDeathMi?.Invoke(null, null);

            MethodInfo resetHitstopMi = typeof(HitstopCoordinator).GetMethod("ResetStaticState", BindingFlags.Static | BindingFlags.NonPublic);
            resetHitstopMi?.Invoke(null, null);

            MethodInfo resetStackMi = typeof(ModalStackManager).GetMethod("ResetStaticState", BindingFlags.Static | BindingFlags.NonPublic);
            resetStackMi?.Invoke(null, null);

            Time.timeScale = 1f;
        }

        private static void CleanupSceneArtifacts()
        {
            DestroyAllOfType<ColossusGrappleAbility>();
            DestroyAllOfType<EnemyBase>();
            DestroyAllOfType<PlayerRespawnController>();
            DestroyAllOfType<PlayerControl>();
            DestroyAllOfType<PlayerStats>();
            DestroyAllOfType<PlayerWallet>();
            DestroyAllOfType<PlantWaterer>();
            DestroyAllOfType<PlayerWaterBottle>();
            DestroyAllOfType<PlayerArmorUpgradeState>();
            DestroyAllOfType<PlayerWeaponUpgradeState>();
            DestroyAllOfType<DeathScreenUI>();
            DestroyAllOfType<SaveSystemUI>();
            DestroyAllOfType<SaveSystemManager>();
            DestroyAllOfType<HitstopCoordinator>();
            DestroyAllOfType<TraumaCameraShake>();
            DestroyAllOfType<ModalStackManager>();
            DestroyAllOfType<DayNightTimeManager>();
            DestroyAllOfType<TimeManager>();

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

        private Canvas CreateTestUiCanvas()
        {
            GameObject canvasGo = Track(new GameObject("UI_Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)));
            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            return canvas;
        }

        private sealed class TestModalWindow : IModalWindow
        {
            private readonly IPlayerContext _playerContext;
            private readonly string _lockName;

            public bool IsOpen { get; private set; }
            public bool CloseModalCalled { get; private set; }
            public bool CanDismissWithEscape => true;

            public TestModalWindow(IPlayerContext playerContext, string lockName)
            {
                _playerContext = playerContext;
                _lockName = lockName;
                IsOpen = true;
                _playerContext?.AddInputLock(_lockName);
                UIModalHelper.AddPauseLock(_lockName);
            }

            public void OpenModal()
            {
                IsOpen = true;
            }

            public void CloseModal()
            {
                CloseModalCalled = true;
                IsOpen = false;
                _playerContext?.RemoveInputLock(_lockName);
                UIModalHelper.RemovePauseLock(_lockName);
            }
        }

        private sealed class InstantFadeServiceStub : IFadeService
        {
            public bool IsFading => false;

            public void FadeIn(float duration = 0.5f, Action onComplete = null)
            {
                onComplete?.Invoke();
            }

            public void FadeOut(float duration = 0.5f, Action onComplete = null)
            {
                onComplete?.Invoke();
            }

            public void FadeToBlackAndBack(float fadeOutDuration = 0.4f, float holdDuration = 0.2f, float fadeInDuration = 0.4f, Action onBlackScreen = null, Action onComplete = null)
            {
                onBlackScreen?.Invoke();
                onComplete?.Invoke();
            }
        }

        [UnityTest]
        public IEnumerator RC12_DeathAndBedRespawn_CleansHitstopModalsAndResidualCombatLocks()
        {
            CreateTestUiCanvas();
            ServiceLocator.Register<IFadeService>(new InstantFadeServiceStub());

            GameObject playerGo = Track(new GameObject("Player_RC12_DeathCleanup"));
            playerGo.transform.position = Vector3.zero;
            Rigidbody rb = playerGo.AddComponent<Rigidbody>();
            rb.useGravity = false;
            rb.linearDamping = 0.25f;

            Animator anim = playerGo.AddComponent<Animator>();
            anim.speed = 1.35f;

            PlayerStats playerStats = playerGo.AddComponent<PlayerStats>();
            playerStats.maxHealth = 100;
            playerStats.currentHealth = 100;
            playerStats.takeDamageWhenEmpty = false;

            PlayerControl playerControl = playerGo.AddComponent<PlayerControl>();
            PlayerRespawnController respawnCtrl = playerGo.GetComponent<PlayerRespawnController>() ?? playerGo.AddComponent<PlayerRespawnController>();

            yield return null;

            // Register active hitstop + deferred knockback impulse on the player before death.
            HitstopCoordinator.Instance.RegisterHitstop(playerGo, 2.0f, 0.0f);
            HitstopCoordinator.Instance.QueueKnockbackOrApply(playerGo, new Vector3(12f, 0f, 0f));

            Assert.IsTrue(HitstopCoordinator.Instance.IsEntityInHitstop(playerGo), "Precondition: player should be in active hitstop.");
            Assert.AreEqual(0f, anim.speed, 0.001f, "Precondition: hitstop should freeze Animator.speed.");
            Assert.AreEqual(12f, rb.linearDamping, 0.001f, "Precondition: hitstop should set linearDamping = 12f.");

            // Open an active modal and attach residual combat locks.
            var dummyModal = new TestModalWindow(playerControl, "TestActiveModal");
            ModalStackManager.Instance.Push(dummyModal);

            playerControl.ApplyStun(5.0f);
            playerControl.AddInputLock("ColossusGrapple");

            Assert.IsTrue(playerControl.HasInputLock("Stun"), "Precondition: Stun lock should be active.");
            Assert.IsTrue(playerControl.HasInputLock("ColossusGrapple"), "Precondition: ColossusGrapple lock should be active.");
            Assert.IsTrue(playerControl.HasInputLock("TestActiveModal"), "Precondition: TestActiveModal lock should be active.");

            // Kill player -> triggers HandlePlayerDied.
            playerStats.TakeDamage(999);

            Assert.IsTrue(playerStats.IsDead, "Player should be dead after lethal damage.");
            Assert.IsFalse(HitstopCoordinator.Instance.IsEntityInHitstop(playerGo),
                "Death must unregister player from HitstopCoordinator immediately.");
            Assert.AreEqual(1.35f, anim.speed, 0.01f,
                "Death hitstop cleanup must restore original Animator.speed.");
            Assert.AreEqual(0.25f, rb.linearDamping, 0.01f,
                "Death hitstop cleanup must restore original Rigidbody.linearDamping.");

            Assert.IsTrue(dummyModal.CloseModalCalled,
                "All active modals must be closed before DeathScreenUI opens.");
            Assert.IsFalse(dummyModal.IsOpen,
                "Active modal should no longer be open after death cleanup.");
            Assert.AreEqual(1, ModalStackManager.Instance.OpenModalCount,
                "Only DeathScreenUI should remain on ModalStackManager after death cleanup.");

            Assert.IsFalse(playerControl.HasInputLock("Stun"),
                "Residual 'Stun' lock must be cleared on player death.");
            Assert.IsFalse(playerControl.HasInputLock("ColossusGrapple"),
                "Residual 'ColossusGrapple' lock must be cleared on player death.");
            Assert.IsFalse(playerControl.HasInputLock("TestActiveModal"),
                "Residual modal input lock must be cleared when CloseAll runs before DeathScreenUI opens.");
            Assert.IsTrue(playerControl.HasInputLock("Respawn"),
                "Death handler should keep 'Respawn' input lock active while DeathScreenUI is shown.");
            Assert.Less(rb.linearVelocity.magnitude, 0.1f,
                "Death cleanup must discard deferred hitstop knockback so player velocity stays zero.");

            bool respawnCompleted = false;
            respawnCtrl.ExecuteBedRespawn(() => respawnCompleted = true);

            float deadline = Time.realtimeSinceStartup + 5.0f;
            while (!respawnCompleted && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }
            yield return new WaitForFixedUpdate();

            Assert.IsTrue(respawnCompleted, "Bed respawn sequence should complete within timeout.");
            Assert.IsFalse(respawnCtrl.IsRespawning, "IsRespawning must return false after respawn completion.");
            Assert.IsFalse(HitstopCoordinator.Instance.IsEntityInHitstop(playerGo),
                "Player must not remain registered in HitstopCoordinator after respawn.");
            Assert.IsFalse(ModalStackManager.Instance.HasActiveModal,
                "No modal windows may remain open on ModalStackManager after respawn.");
            Assert.IsFalse(UIModalHelper.HasActivePauseLock,
                "No pause locks may remain active after respawn.");
            Assert.AreEqual(1f, Time.timeScale, 0.001f,
                "Time.timeScale must be restored to 1.0 after respawn.");

            Assert.IsFalse(playerControl.HasInputLock("Respawn"),
                "'Respawn' input lock must be released after respawn completion.");
            Assert.IsFalse(playerControl.HasInputLock("Stun"),
                "'Stun' input lock must remain absent after respawn.");
            Assert.IsFalse(playerControl.HasInputLock("ColossusGrapple"),
                "'ColossusGrapple' input lock must remain absent after respawn.");
            Assert.IsFalse(playerControl.isInputLocked,
                "Player input must be unlocked after respawn completes.");

            Assert.IsFalse(playerStats.IsDead, "Player must be alive after bed respawn.");
            Assert.AreEqual(playerStats.maxHealth, playerStats.currentHealth,
                "Player health must be restored to maxHealth on bed respawn.");
            Assert.AreEqual(1.0f, anim.speed, 0.01f,
                "Animator.speed must be normalized to 1.0 (not frozen) after respawn.");
            Assert.AreEqual(0.25f, rb.linearDamping, 0.01f,
                "Rigidbody.linearDamping must remain restored after respawn.");
            Assert.Less(rb.linearVelocity.magnitude, 0.1f,
                "Deferred hitstop knockback must not launch the player after respawn.");

            Assert.IsEmpty(_unexpectedErrorLogs, "Unexpected error/assert/exception logs encountered during test.");
        }

        [UnityTest]
        public IEnumerator RC12_LethalColossusGrappleSlam_DoesNotApplyPostDeathStunOrLeaveLocks()
        {
            // Keep player outdoors (house bounds are X:[9.5,31.5], Z:[4.5,26.5]).
            GameObject playerGo = Track(new GameObject("Player_RC12_GrappleVictim"));
            playerGo.transform.position = Vector3.zero;
            Rigidbody playerRb = playerGo.AddComponent<Rigidbody>();
            playerRb.useGravity = false;

            PlayerStats playerStats = playerGo.AddComponent<PlayerStats>();
            playerStats.maxHealth = 100;
            playerStats.takeDamageWhenEmpty = false;

            PlayerControl playerControl = playerGo.AddComponent<PlayerControl>();

            GameObject bossGo = Track(new GameObject("Boss_Colossus_RC12"));
            bossGo.transform.position = new Vector3(0f, 0f, 1.0f);
            Rigidbody bossRb = bossGo.AddComponent<Rigidbody>();
            bossRb.useGravity = false;
            bossGo.AddComponent<BoxCollider>();

            EnemyBase bossEnemy = bossGo.AddComponent<EnemyBase>();
            ColossusGrappleAbility grapple = bossGo.AddComponent<ColossusGrappleAbility>();

            yield return null;

            // Set low HP after Start() initializes full health, and freeze EnemyBase locomotion while keeping it alive.
            playerStats.currentHealth = 10;
            bossEnemy.enabled = false;

            FieldInfo playerTargetField = typeof(EnemyBase).GetField("playerTarget", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(playerTargetField, "Expected private field 'playerTarget' on EnemyBase.");
            playerTargetField.SetValue(bossEnemy, playerGo.transform);

            SetPrivateField(grapple, "grappleDamage", 50);
            SetPrivateField(grapple, "holdDuration", 0.05f);
            SetPrivateField(grapple, "stunDuration", 2.0f);
            SetPrivateField(grapple, "lastGrappleTime", Time.time - 100f);

            float deadline = Time.realtimeSinceStartup + 2.5f;
            while (!playerStats.IsDead && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }
            yield return null;

            Assert.IsTrue(playerStats.IsDead, "Colossus grapple slam should have killed the 10-HP player.");
            Assert.IsFalse(playerControl.HasInputLock("Stun"),
                "Lethal grapple slam must NOT call ApplyStun() or leave a 'Stun' input lock on dead player.");
            Assert.IsFalse(playerControl.HasInputLock("ColossusGrapple"),
                "Lethal grapple slam must cleanly release the 'ColossusGrapple' input lock.");

            FieldInfo stunCoroutineField = typeof(PlayerControl).GetField("stunCoroutine", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(stunCoroutineField, "Expected private field 'stunCoroutine' on PlayerControl.");
            Assert.IsNull(stunCoroutineField.GetValue(playerControl),
                "No post-death stunCoroutine should be running on PlayerControl after a lethal slam.");

            Assert.IsEmpty(_unexpectedErrorLogs, "Unexpected error/assert/exception logs encountered during test.");
        }

        [UnityTest]
        public IEnumerator RC12_ExternalPlayerDeathDuringActiveGrapple_ReleasesGrappleAndLock()
        {
            GameObject playerGo = Track(new GameObject("Player_RC12_MidGrappleDeath"));
            playerGo.transform.position = Vector3.zero;
            Rigidbody playerRb = playerGo.AddComponent<Rigidbody>();
            playerRb.useGravity = false;

            PlayerStats playerStats = playerGo.AddComponent<PlayerStats>();
            playerStats.maxHealth = 100;
            playerStats.takeDamageWhenEmpty = false;

            PlayerControl playerControl = playerGo.AddComponent<PlayerControl>();

            GameObject bossGo = Track(new GameObject("Boss_Colossus_RC12_Mid"));
            bossGo.transform.position = new Vector3(0f, 0f, 1.0f);
            Rigidbody bossRb = bossGo.AddComponent<Rigidbody>();
            bossRb.useGravity = false;
            bossGo.AddComponent<BoxCollider>();

            EnemyBase bossEnemy = bossGo.AddComponent<EnemyBase>();
            ColossusGrappleAbility grapple = bossGo.AddComponent<ColossusGrappleAbility>();

            yield return null;

            playerStats.currentHealth = 100;
            bossEnemy.enabled = false;

            FieldInfo playerTargetField = typeof(EnemyBase).GetField("playerTarget", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(playerTargetField, "Expected private field 'playerTarget' on EnemyBase.");
            playerTargetField.SetValue(bossEnemy, playerGo.transform);

            SetPrivateField(grapple, "grappleDamage", 10);
            SetPrivateField(grapple, "holdDuration", 2.0f);
            SetPrivateField(grapple, "stunDuration", 1.5f);
            SetPrivateField(grapple, "lastGrappleTime", Time.time - 100f);

            float grabDeadline = Time.realtimeSinceStartup + 2.0f;
            while ((!grapple.IsGrappling || !playerControl.HasInputLock("ColossusGrapple")) && Time.realtimeSinceStartup < grabDeadline)
            {
                yield return null;
            }

            Assert.IsTrue(grapple.IsGrappling, "Precondition: Colossus grapple should be active during hold phase.");
            Assert.IsTrue(playerControl.HasInputLock("ColossusGrapple"), "Precondition: 'ColossusGrapple' lock should be active during hold phase.");

            // Kill the player externally mid-grapple.
            playerStats.TakeDamage(999);
            yield return null;

            Assert.IsTrue(playerStats.IsDead, "Player should be dead after external lethal damage.");
            Assert.IsFalse(grapple.IsGrappling,
                "Active ColossusGrappleAbility must release immediately when player dies mid-grapple.");
            Assert.IsFalse(bossEnemy.IsPerformingSkill,
                "Boss IsPerformingSkill must reset when player dies mid-grapple.");
            Assert.IsFalse(playerControl.HasInputLock("ColossusGrapple"),
                "'ColossusGrapple' lock must be cleared immediately when player dies mid-grapple.");
            Assert.IsFalse(playerControl.HasInputLock("Stun"),
                "'Stun' lock must not exist after mid-grapple death.");

            Assert.IsEmpty(_unexpectedErrorLogs, "Unexpected error/assert/exception logs encountered during test.");
        }

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            FieldInfo fi = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(fi, $"Expected private field '{fieldName}' on {target.GetType().Name}.");
            fi.SetValue(target, value);
        }
    }
}
