using System;
using System.Collections;
using System.Collections.Generic;
using FeaturesCombat;
using FeaturesCombat.Core.Physics;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace FarmBeware.PlayModeTests
{
    [TestFixture]
    public class AuditRegressionTests_RC04_PlayMode
    {
        private sealed class TestEnemyDamageable : MonoBehaviour, IDamageable
        {
            public int HitCount { get; private set; }
            public int TotalDamage { get; private set; }
            public bool IsDead => false;

            public void TakeDamage(int damage, Vector3 hitPoint, Vector3 hitDirection)
            {
                HitCount++;
                TotalDamage += damage;
            }
        }

        private readonly List<UnityEngine.Object> _trackedObjects = new List<UnityEngine.Object>();
        private readonly List<string> _unexpectedErrorLogs = new List<string>();
        private bool _capturingLogs;

        [SetUp]
        public void SetUp()
        {
            _unexpectedErrorLogs.Clear();
            _capturingLogs = true;
            Application.logMessageReceived += HandleLogMessage;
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

            Assert.IsEmpty(
                _unexpectedErrorLogs,
                $"Unexpected error/exception logs during PlayMode test:\n{string.Join("\n", _unexpectedErrorLogs)}");
        }

        private void HandleLogMessage(string condition, string stackTrace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            {
                _unexpectedErrorLogs.Add($"[{type}] {condition}");
            }
        }

        [UnityTest]
        public IEnumerator RC04_PlayMode_SharedBuffer16_DetectsEnemyThrough20ClutterColliders()
        {
            int enemyLayer = LayerMask.NameToLayer("Enemy");
            int targetLayer = enemyLayer >= 0 ? enemyLayer : 0;

            // Spawn 20 trigger clutter colliders right at origin on Default layer to saturate SharedBuffer[16]
            // whenever AirborneHazardEntity falls back to ~0 instead of filtering by Enemy layer.
            for (int i = 0; i < 20; i++)
            {
                GameObject clutter = new GameObject($"RC04_Clutter_{i}");
                clutter.layer = 0;
                clutter.transform.position = Vector3.zero;
                SphereCollider col = clutter.AddComponent<SphereCollider>();
                col.isTrigger = true;
                col.radius = 0.05f;
                _trackedObjects.Add(clutter);
            }

            // Spawn the target Enemy AFTER clutter colliders so an unfiltered ~0 query drops it past index 15.
            GameObject targetEnemy = new GameObject("RC04_TargetEnemy");
            targetEnemy.layer = targetLayer;
            targetEnemy.transform.position = new Vector3(0f, 0f, 0.35f);
            SphereCollider enemyCol = targetEnemy.AddComponent<SphereCollider>();
            enemyCol.isTrigger = true;
            enemyCol.radius = 0.25f;
            TestEnemyDamageable damageable = targetEnemy.AddComponent<TestEnemyDamageable>();
            _trackedObjects.Add(targetEnemy);

            // Spawn AirborneHazardEntity with Rigidbody launching upward along Y so clutter does not block path.
            GameObject hazardObj = new GameObject("RC04_AirborneHazard");
            hazardObj.layer = targetLayer;
            hazardObj.transform.position = Vector3.zero;
            Rigidbody rb = hazardObj.AddComponent<Rigidbody>();
            rb.useGravity = false;
            AirborneHazardEntity hazard = hazardObj.AddComponent<AirborneHazardEntity>();
            _trackedObjects.Add(hazardObj);

            yield return null;

            rb.linearVelocity = Vector3.up * 6f;
            hazard.LaunchAsHazard(Vector3.up * 2f);

            // Advance several FixedUpdates past scanInterval (0.05s) while hazard stays inside 0.85f radius of targetEnemy.
            for (int step = 0; step < 6; step++)
            {
                yield return new WaitForFixedUpdate();
            }

            Assert.GreaterOrEqual(enemyLayer, 8, "Official 'Enemy' layer must be defined so AirborneHazardEntity does not fall back to ~0.");
            Assert.Greater(
                damageable.HitCount,
                0,
                "AirborneHazardEntity must still detect the Enemy through 20 surrounding non-enemy clutter colliders.");
        }

        [UnityTest]
        public IEnumerator RC04_PlayMode_PreviewLayerIgnoresPhysicalCollision_AndSnapPointRaycastStillHits()
        {
            int previewLayer = LayerMask.NameToLayer("PreviewLayer");
            int snapPointLayer = LayerMask.NameToLayer("SnapPoint");
            Assert.GreaterOrEqual(previewLayer, 0, "'PreviewLayer' must exist.");
            Assert.GreaterOrEqual(snapPointLayer, 0, "'SnapPoint' must exist.");

            // Solid preview blocker on PreviewLayer placed directly in front of moving sphere.
            GameObject previewBlocker = new GameObject("RC04_PreviewBlocker");
            previewBlocker.layer = previewLayer;
            previewBlocker.transform.position = new Vector3(0f, 0f, 1.5f);
            BoxCollider previewCol = previewBlocker.AddComponent<BoxCollider>();
            previewCol.isTrigger = false;
            previewCol.size = new Vector3(4f, 4f, 0.5f);
            _trackedObjects.Add(previewBlocker);

            // SnapPoint collider placed in front of moving sphere and aligned for explicit raycast.
            GameObject snapTarget = new GameObject("RC04_SnapTarget");
            snapTarget.layer = snapPointLayer;
            snapTarget.transform.position = new Vector3(0f, 0f, 2.0f);
            BoxCollider snapCol = snapTarget.AddComponent<BoxCollider>();
            snapCol.isTrigger = false;
            snapCol.size = new Vector3(2f, 2f, 0.25f);
            _trackedObjects.Add(snapTarget);

            // Moving dynamic sphere on Default layer (0) propelled along +Z.
            GameObject mover = new GameObject("RC04_DynamicMover");
            mover.layer = 0;
            mover.transform.position = new Vector3(0f, 0f, 0f);
            SphereCollider moverCol = mover.AddComponent<SphereCollider>();
            moverCol.isTrigger = false;
            moverCol.radius = 0.25f;
            Rigidbody rb = mover.AddComponent<Rigidbody>();
            rb.useGravity = false;
            rb.linearVelocity = Vector3.forward * 8f;
            _trackedObjects.Add(mover);

            for (int step = 0; step < 25; step++)
            {
                yield return new WaitForFixedUpdate();
            }

            Assert.Greater(
                mover.transform.position.z,
                2.5f,
                $"PreviewLayer/SnapPoint colliders must not physically block Default movement (stopped at z={mover.transform.position.z:F2}).");

            int snapMask = LayerMask.GetMask("SnapPoint");
            bool rayHitSnap = Physics.Raycast(
                new Vector3(0f, 0f, -1f),
                Vector3.forward,
                out RaycastHit hit,
                10f,
                snapMask,
                QueryTriggerInteraction.Collide);

            Assert.IsTrue(rayHitSnap, "Explicit SnapPoint raycast must continue to hit SnapPoint colliders.");
            Assert.AreEqual(snapTarget, hit.collider.gameObject);
        }
    }
}
