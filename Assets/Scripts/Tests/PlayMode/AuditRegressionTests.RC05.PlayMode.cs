using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using FarmBeware.Core.Runtime;
using FeaturesCombat;
using FeaturesCombat.Adapters;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace FarmBeware.PlayModeTests
{
    [TestFixture]
    public class AuditRegressionTests_RC05_PlayMode
    {
        private readonly List<UnityEngine.Object> _trackedObjects = new List<UnityEngine.Object>();
        private readonly List<string> _unexpectedLogs = new List<string>();
        private bool _capturingLogs;
        private PlayerControl _lockedPlayerControl;

        [SetUp]
        public void SetUp()
        {
            _unexpectedLogs.Clear();
            _capturingLogs = true;
            Application.logMessageReceived += HandleLogMessage;

            ResetHitstopSingleton();
            UIModalHelper.RemovePauseLock("RC05_Pause");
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

            if (_lockedPlayerControl != null)
            {
                _lockedPlayerControl.RemoveInputLock("RC05_Test");
                _lockedPlayerControl = null;
            }

            UIModalHelper.RemovePauseLock("RC05_Pause");

            for (int i = _trackedObjects.Count - 1; i >= 0; i--)
            {
                if (_trackedObjects[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(_trackedObjects[i]);
                }
            }
            _trackedObjects.Clear();

            ResetHitstopSingleton();
            ServiceLocator.Reset();

            Assert.IsEmpty(
                _unexpectedLogs,
                $"Unexpected error/exception/kinematic logs during RC-05 PlayMode test:\n{string.Join("\n", _unexpectedLogs)}");
        }

        private void HandleLogMessage(string condition, string stackTrace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            {
                _unexpectedLogs.Add($"[{type}] {condition}");
                return;
            }

            if (type == LogType.Warning &&
                (condition.Contains("kinematic body", StringComparison.OrdinalIgnoreCase) ||
                 condition.Contains("Setting linear velocity", StringComparison.OrdinalIgnoreCase)))
            {
                _unexpectedLogs.Add($"[PhysicsWarning] {condition}");
            }
        }

        private T Track<T>(T obj) where T : UnityEngine.Object
        {
            if (obj != null) _trackedObjects.Add(obj);
            return obj;
        }

        private static void ResetHitstopSingleton()
        {
            foreach (HitstopCoordinator existing in UnityEngine.Object.FindObjectsByType<HitstopCoordinator>(
                FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (existing != null)
                {
                    UnityEngine.Object.DestroyImmediate(existing.gameObject);
                }
            }

            MethodInfo resetMi = typeof(HitstopCoordinator).GetMethod("ResetStaticState", BindingFlags.Static | BindingFlags.NonPublic);
            resetMi?.Invoke(null, null);
        }

        [UnityTest]
        public IEnumerator RC05_PlayMode_HitstopCoordinator_AppliesDeferredImpulseInFixedUpdate_AndGuardsKinematicOrDestroyed()
        {
            MethodInfo fixedUpdateMi = typeof(HitstopCoordinator).GetMethod(
                "FixedUpdate",
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            Assert.IsNotNull(
                fixedUpdateMi,
                "HitstopCoordinator must define FixedUpdate() so deferred impulses execute inside physics ticks.");

            // Target A: Normal non-kinematic Rigidbody should receive impulse only after FixedUpdate drains queue.
            GameObject goA = Track(new GameObject("RC05_HitstopTargetA"));
            Rigidbody rbA = goA.AddComponent<Rigidbody>();
            rbA.useGravity = false;
            rbA.isKinematic = false;
            rbA.linearVelocity = Vector3.zero;

            // Target B: Becomes kinematic right as hitstop expires -> must emit zero warnings & drop impulse cleanly.
            GameObject goB = Track(new GameObject("RC05_HitstopTargetB"));
            Rigidbody rbB = goB.AddComponent<Rigidbody>();
            rbB.useGravity = false;
            rbB.isKinematic = false;
            rbB.linearVelocity = Vector3.zero;

            // Target C: Destroyed right as hitstop expires -> must throw zero exceptions in FixedUpdate.
            GameObject goC = Track(new GameObject("RC05_HitstopTargetC"));
            Rigidbody rbC = goC.AddComponent<Rigidbody>();
            rbC.useGravity = false;
            rbC.isKinematic = false;
            rbC.linearVelocity = Vector3.zero;

            yield return null;

            HitstopCoordinator coordinator = HitstopCoordinator.Instance;
            Track(coordinator.gameObject);

            coordinator.RegisterHitstop(goA, 0.04f, 0f);
            coordinator.QueueKnockbackOrApply(goA, Vector3.forward * 10f);

            coordinator.RegisterHitstop(goB, 0.04f, 0f);
            coordinator.QueueKnockbackOrApply(goB, Vector3.forward * 10f);

            coordinator.RegisterHitstop(goC, 0.04f, 0f);
            coordinator.QueueKnockbackOrApply(goC, Vector3.forward * 10f);

            float deadline = Time.realtimeSinceStartup + 1.5f;
            while ((coordinator.IsEntityInHitstop(goA) ||
                    coordinator.IsEntityInHitstop(goB) ||
                    coordinator.IsEntityInHitstop(goC)) &&
                   Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.IsFalse(coordinator.IsEntityInHitstop(goA), "Target A hitstop did not expire within timeout.");

            // Mutate Target B to kinematic and destroy Target C before the next FixedUpdate processes queued impulses.
            rbB.isKinematic = true;
            UnityEngine.Object.Destroy(goC);

            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();

            Assert.Greater(rbA.linearVelocity.z, 5f, "Deferred Hitstop impulse must accelerate non-kinematic Rigidbody in FixedUpdate.");

            // Un-kinematic B and verify the dropped impulse is not applied late.
            rbB.isKinematic = false;
            yield return new WaitForFixedUpdate();
            Assert.Less(rbB.linearVelocity.sqrMagnitude, 0.01f, "Impulse for a body that became kinematic must be safely discarded.");
        }

        [UnityTest]
        public IEnumerator RC05_PlayMode_EnemyBaseAndPlayerControl_MutateVelocityOnlyOnFixedUpdate_PreserveGravityAndBossStop()
        {
            // Dummy Player target outside house bounds so EnemyBase enters ChaseTarget along +X.
            GameObject dummyPlayer = Track(new GameObject("RC05_DummyPlayer"));
            dummyPlayer.tag = "Player";
            dummyPlayer.transform.position = new Vector3(60f, 0f, 50f);

            // 1. EnemyBase locomotion & vertical gravity preservation test
            GameObject enemyGo = Track(new GameObject("RC05_EnemyWalker"));
            enemyGo.transform.position = new Vector3(50f, 0f, 50f);
            BoxCollider enemyCol = enemyGo.AddComponent<BoxCollider>();
            enemyCol.isTrigger = true;
            Rigidbody enemyRb = enemyGo.AddComponent<Rigidbody>();
            enemyRb.useGravity = false;
            enemyRb.isKinematic = false;
            EnemyBase enemy = enemyGo.AddComponent<EnemyBase>();
            enemy.enemyType = EnemyType.TuberMaw;
            enemy.InitializeStatsByType();

            SetField(enemy, "playerTarget", dummyPlayer.transform);
            SetField(enemy, "aggroRange", 25f);
            SetField(enemy, "moveSpeed", 6f);
            SetField(enemy, "attackRange", 1.0f);

            yield return null;
            yield return new WaitForFixedUpdate();

            // Inject synthetic downward fall velocity between FixedUpdate and Update, then check at EndOfFrame
            // (guaranteed zero FixedUpdate ticks occur between WaitForFixedUpdate and WaitForEndOfFrame).
            enemyRb.linearVelocity = new Vector3(0f, -4.5f, 0f);
            yield return new WaitForEndOfFrame();

            Assert.Less(
                Mathf.Abs(enemyRb.linearVelocity.x),
                0.01f,
                "EnemyBase.Update() must NOT mutate rb.linearVelocity directly before FixedUpdate().");

            yield return new WaitForFixedUpdate();
            Assert.Greater(
                enemyRb.linearVelocity.x,
                0.05f,
                "EnemyBase.FixedUpdate() must apply horizontal chase velocity.");
            Assert.AreEqual(
                -4.5f,
                enemyRb.linearVelocity.y,
                0.05f,
                "EnemyBase.FixedUpdate() horizontal locomotion must preserve vertical (gravity) velocity.");

            // Destroy enemy cleanly before testing PlayerControl.
            UnityEngine.Object.DestroyImmediate(enemyGo);

            // 2. PlayerControl input lock velocity halt & vertical gravity preservation test
            GameObject playerGo = Track(new GameObject("RC05_PlayerControl"));
            playerGo.transform.position = new Vector3(50f, 0f, 60f);
            CapsuleCollider playerCol = playerGo.AddComponent<CapsuleCollider>();
            playerCol.isTrigger = true;
            Rigidbody playerRb = playerGo.AddComponent<Rigidbody>();
            playerRb.useGravity = false;
            playerRb.isKinematic = false;
            PlayerControl playerCtrl = playerGo.AddComponent<PlayerControl>();
            _lockedPlayerControl = playerCtrl;
            playerCtrl.AddInputLock("RC05_Test");

            yield return null;
            yield return new WaitForFixedUpdate();

            playerRb.linearVelocity = new Vector3(6f, -3.5f, 0f);
            yield return new WaitForEndOfFrame();

            Assert.Greater(
                playerRb.linearVelocity.x,
                5.5f,
                "PlayerControl.Update() must NOT mutate rb.linearVelocity directly when input is locked.");

            yield return new WaitForFixedUpdate();
            Assert.Less(
                Mathf.Abs(playerRb.linearVelocity.x),
                0.01f,
                "PlayerControl.FixedUpdate() must zero horizontal velocity when input is locked.");
            Assert.AreEqual(
                -3.5f,
                playerRb.linearVelocity.y,
                0.05f,
                "PlayerControl.FixedUpdate() stop must preserve vertical (gravity) velocity.");

            playerCtrl.RemoveInputLock("RC05_Test");
            _lockedPlayerControl = null;
            UnityEngine.Object.DestroyImmediate(playerGo);

            // 3. BossSummonAbility stop intent test
            GameObject bossGo = Track(new GameObject("RC05_BossSummon"));
            bossGo.transform.position = new Vector3(50f, 0f, 70f);
            BoxCollider bossCol = bossGo.AddComponent<BoxCollider>();
            bossCol.isTrigger = true;
            Rigidbody bossRb = bossGo.AddComponent<Rigidbody>();
            bossRb.useGravity = false;
            bossRb.isKinematic = false;
            EnemyBase bossEnemy = bossGo.AddComponent<EnemyBase>();
            bossEnemy.enemyType = EnemyType.TheRanger;
            bossEnemy.InitializeStatsByType();
            BossSummonAbility bossSummon = bossGo.AddComponent<BossSummonAbility>();
            bossSummon.Configure(EnemyType.TuberMaw, 0, 10f, 6, true, 0.2f);
            SetField(bossEnemy, "playerTarget", dummyPlayer.transform);

            yield return null;
            yield return new WaitForFixedUpdate();

            bossRb.linearVelocity = new Vector3(5f, 0f, 0f);
            MethodInfo summonRoutineMi = typeof(BossSummonAbility).GetMethod(
                "RoutineSummonMinions",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(summonRoutineMi, "Missing RoutineSummonMinions on BossSummonAbility.");

            IEnumerator routine = (IEnumerator)summonRoutineMi.Invoke(bossSummon, null);
            bossSummon.StartCoroutine(routine);

            // Immediately after StartCoroutine runs synchronously up to first yield return:
            Assert.Greater(
                bossRb.linearVelocity.x,
                4.5f,
                "BossSummonAbility must queue a FixedUpdate stop intent rather than mutating rb.linearVelocity immediately in coroutine Update.");

            yield return new WaitForFixedUpdate();
            Assert.Less(
                bossRb.linearVelocity.sqrMagnitude,
                0.01f,
                "BossSummonAbility stop request must halt boss Rigidbody velocity on the next FixedUpdate step.");

            bossSummon.StopAllCoroutines();
        }

        private static void SetField(object target, string fieldName, object value)
        {
            FieldInfo fi = target.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            Assert.IsNotNull(fi, $"Field '{fieldName}' not found on {target.GetType().Name}.");
            fi.SetValue(target, value);
        }
    }
}
