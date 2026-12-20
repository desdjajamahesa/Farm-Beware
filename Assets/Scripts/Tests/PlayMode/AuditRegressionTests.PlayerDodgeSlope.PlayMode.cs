using System.Collections;
using System.Reflection;
using FarmBeware.Core.Runtime;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace FarmBeware.PlayModeTests
{
    [TestFixture]
    public class AuditRegressionTests_PlayerDodgeSlope_PlayMode : PlayModeTestBase
    {
        private const BindingFlags InstanceNonPublic = BindingFlags.Instance | BindingFlags.NonPublic;

        [SetUp]
        public void SetUp()
        {
            BeginLogCapture();
            ServiceLocator.Reset();
            if (ModalStackManager.HasInstance) ModalStackManager.Instance.Clear();
            UIModalHelper.ClearAllPauseLocks();
        }

        [TearDown]
        public void TearDown()
        {
            if (ModalStackManager.HasInstance) ModalStackManager.Instance.Clear();
            UIModalHelper.ClearAllPauseLocks();
            DestroyTrackedObjects();
            ServiceLocator.Reset();
            EndLogCapture();
        }

        private (GameObject go, PlayerControl ctrl, Rigidbody rb, PlayerStats stats) CreateTestPlayer(Vector3 pos)
        {
            var playerGo = Track(new GameObject("PDS_TestPlayer"));
            playerGo.tag = "Player";
            playerGo.layer = LayerMask.NameToLayer("Player") >= 0 ? LayerMask.NameToLayer("Player") : 0;
            playerGo.transform.position = pos;

            var cap = playerGo.AddComponent<CapsuleCollider>();
            cap.radius = 0.4f;
            cap.height = 2.0f;
            cap.center = new Vector3(0f, 1.0f, 0f);

            var rb = playerGo.AddComponent<Rigidbody>();
            rb.useGravity = true;
            rb.mass = 1f;
            rb.constraints = RigidbodyConstraints.FreezeRotation;

            var stats = playerGo.AddComponent<PlayerStats>();
            stats.maxStamina = 100f;
            stats.currentStamina = 100f;

            var ctrl = playerGo.AddComponent<PlayerControl>();
            return (playerGo, ctrl, rb, stats);
        }

        [UnityTest]
        public IEnumerator DodgeUpSlope_StaysGrounded_AndDoesNotDropToFallState()
        {
            // Build flat ground leading directly onto a 14-degree walkable ramp (mirrors Cargo_Dock_Ramp).
            var ground = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
            ground.name = "PDS_Ground";
            ground.layer = 0;
            ground.transform.position = new Vector3(0f, -0.5f, 0f);
            ground.transform.localScale = new Vector3(20f, 1f, 30f);

            var ramp = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
            ramp.name = "PDS_Ramp14";
            ramp.layer = LayerMask.NameToLayer("Wall") >= 0 ? LayerMask.NameToLayer("Wall") : 0;
            ramp.transform.position = new Vector3(0f, 0.25f, 3.0f);
            ramp.transform.rotation = Quaternion.Euler(-14f, 0f, 0f);
            ramp.transform.localScale = new Vector3(6f, 0.5f, 8f);

            var (playerGo, ctrl, rb, stats) = CreateTestPlayer(new Vector3(0f, 0.05f, 0.0f));
            playerGo.transform.forward = Vector3.forward;
            Physics.SyncTransforms();

            // Let player settle onto the ground.
            for (int i = 0; i < 6; i++) yield return new WaitForFixedUpdate();
            yield return null;

            stats.currentStamina = 100f;
            Assert.IsTrue(ctrl.PerformDodgeRoll(), $"Dodge must start at base of ramp (locked={ctrl.isInputLocked}, stam={stats.currentStamina}, dodging={ctrl.IsDodging}, plant={ctrl.IsPlanting}).");

            var groundedField = typeof(PlayerControl).GetField("isGrounded", InstanceNonPublic);
            bool sawAirborneOnSlope = false;
            float maxY = 0f;
            float elapsed = 0f;

            while (elapsed < ctrl.dodgeDuration + 0.1f && ctrl.IsDodging)
            {
                yield return new WaitForFixedUpdate();
                yield return null;
                elapsed += Time.deltaTime;
                if (playerGo.transform.position.y > maxY) maxY = playerGo.transform.position.y;
                if (rb.linearVelocity.y > 0.55f && playerGo.transform.position.y > 0.15f)
                {
                    bool g = (bool)groundedField.GetValue(ctrl);
                    if (!g) sawAirborneOnSlope = true;
                }
            }

            Assert.Greater(maxY, 0.2f, $"Player should have dodged up the ramp (maxY={maxY:F3}).");
            Assert.IsFalse(sawAirborneOnSlope, "CheckGrounded() must remain grounded while dodging up a walkable 14-degree slope.");
            AssertNoUnexpectedErrorLogs(nameof(DodgeUpSlope_StaysGrounded_AndDoesNotDropToFallState));
        }

        [UnityTest]
        public IEnumerator DodgeDiagonallyAgainstWall_SlidesInsteadOfAbortingOnFirstFrame()
        {
            var ground = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
            ground.name = "PDS_Ground2";
            ground.layer = 0;
            ground.transform.position = new Vector3(0f, -0.5f, 0f);
            ground.transform.localScale = new Vector3(20f, 1f, 20f);

            int wallLayer = LayerMask.NameToLayer("Wall") >= 0 ? LayerMask.NameToLayer("Wall") : 0;
            var wall = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
            wall.name = "PDS_Wall2";
            wall.layer = wallLayer;
            wall.transform.position = new Vector3(0f, 1f, 0.85f);
            wall.transform.localScale = new Vector3(12f, 2f, 0.4f);

            var (playerGo, ctrl, _, stats) = CreateTestPlayer(new Vector3(0f, 0.05f, 0f));
            // Face diagonally toward the wall (45 degrees) so flat normal dot = -0.707.
            playerGo.transform.rotation = Quaternion.Euler(0f, 45f, 0f);
            Physics.SyncTransforms();
            for (int i = 0; i < 4; i++) yield return new WaitForFixedUpdate();

            float startX = playerGo.transform.position.x;
            stats.currentStamina = 100f;
            Assert.IsTrue(ctrl.PerformDodgeRoll(), $"Diagonal dodge near wall must start (locked={ctrl.isInputLocked}, stam={stats.currentStamina}).");

            yield return new WaitForSeconds(0.25f);

            Assert.IsTrue(ctrl.IsDodging, "Diagonal dodge against wall should slide along the wall instead of aborting early.");
            Assert.Greater(playerGo.transform.position.x - startX, 0.5f, "Player should slide laterally along the wall during diagonal dodge.");
            AssertNoUnexpectedErrorLogs(nameof(DodgeDiagonallyAgainstWall_SlidesInsteadOfAbortingOnFirstFrame));
        }

        [UnityTest]
        public IEnumerator DodgeOverSteppableLowObstacle_DoesNotCancelEarly()
        {
            var ground = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
            ground.name = "PDS_Ground3";
            ground.layer = 0;
            ground.transform.position = new Vector3(0f, -0.5f, 0f);
            ground.transform.localScale = new Vector3(20f, 1f, 20f);

            int wallLayer = LayerMask.NameToLayer("Wall") >= 0 ? LayerMask.NameToLayer("Wall") : 0;
            var step = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
            step.name = "PDS_Step";
            step.layer = wallLayer;
            // Top at y = 0.22m (below default stepUpHeight = 0.35m).
            step.transform.position = new Vector3(0f, 0.11f, 0.72f);
            step.transform.localScale = new Vector3(4f, 0.22f, 0.6f);

            var (playerGo, ctrl, _, stats) = CreateTestPlayer(new Vector3(0f, 0.05f, 0f));
            playerGo.transform.forward = Vector3.forward;
            Physics.SyncTransforms();
            for (int i = 0; i < 4; i++) yield return new WaitForFixedUpdate();

            stats.currentStamina = 100f;
            Assert.IsTrue(ctrl.PerformDodgeRoll(), $"Dodge in front of low step must start (locked={ctrl.isInputLocked}, stam={stats.currentStamina}).");

            yield return new WaitForSeconds(0.25f);

            Assert.IsTrue(ctrl.IsDodging, "Dodge must not cancel early on a steppable obstacle below stepUpHeight.");
            Assert.Greater(playerGo.transform.position.z, 0.7f, "Player should dodge onto/past the low step.");
            AssertNoUnexpectedErrorLogs(nameof(DodgeOverSteppableLowObstacle_DoesNotCancelEarly));
        }
    }
}
