using System;
using System.IO;
using System.Text.RegularExpressions;
using FarmBeware.Core.Runtime;
using FarmBeware.Player.Core;
using NUnit.Framework;
using UnityEngine;

namespace FarmBeware.EditorTests
{
    /// <summary>
    /// Characterization and static SOLID/DIP/Zero-GC audits for M3.1c (PlayerControl).
    /// </summary>
    [TestFixture]
    public class AuditRegressionTests_M31cPlayerControl
    {
        private static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        [Test]
        public void M31c_PlayerInputLockModel_OverlappingMultiToken_IdempotentRelease_ClearAll_AndLegacyParity()
        {
            var lockModel = new PlayerInputLockModel();
            Assert.IsFalse(lockModel.IsLocallyLocked);
            Assert.IsFalse(lockModel.IsEffectivelyLocked(hasActiveModal: false));
            Assert.IsTrue(lockModel.IsEffectivelyLocked(hasActiveModal: true), "Modal stack active must lock input.");

            lockModel.AddLock("Dialogue");
            lockModel.AddLock("Dialogue");
            Assert.AreEqual(1, lockModel.ActiveLockCount, "Duplicate token add must be idempotent.");
            Assert.IsTrue(lockModel.HasLock("Dialogue"));
            Assert.IsFalse(lockModel.HasLockOtherThan("Dialogue"));

            lockModel.AddLock("Cutscene");
            Assert.AreEqual(2, lockModel.ActiveLockCount);
            Assert.IsTrue(lockModel.HasLockOtherThan("Dialogue"));

            Assert.IsTrue(lockModel.RemoveLock("Dialogue"), "Removing one token must keep remaining lock active.");
            Assert.IsFalse(lockModel.HasLock("Dialogue"));
            Assert.IsTrue(lockModel.HasLock("Cutscene"));

            Assert.IsTrue(lockModel.RemoveLock("Dialogue"), "Releasing missing token must remain idempotent and not drop Cutscene.");
            Assert.IsFalse(lockModel.RemoveLock("Cutscene"), "Removing last token must unlock input.");
            Assert.IsFalse(lockModel.IsLocallyLocked);

            Assert.IsTrue(lockModel.SetControlLock(true));
            lockModel.AddLock("Stun");
            Assert.IsTrue(lockModel.SetControlLock(false), "Legacy bool unlock must not clear explicit token Stun.");
            Assert.IsTrue(lockModel.HasLock("Stun"));

            lockModel.ClearAll();
            Assert.AreEqual(0, lockModel.ActiveLockCount);
            Assert.IsFalse(lockModel.IsLocallyLocked);
        }

        [Test]
        public void M31c_PlayerLocomotionMath_IsometricProjection_45DegFallback_DiagonalClamp_AndTurnDampening()
        {
            Assert.AreEqual(Vector3.zero, PlayerLocomotionMath.NormalizeMoveInput(new Vector2(0.02f, -0.02f)));

            Vector3 diagInput = PlayerLocomotionMath.NormalizeMoveInput(new Vector2(1f, 1f));
            Assert.AreEqual(1f, diagInput.magnitude, 0.0001f, "Diagonal raw input magnitude must clamp to 1.0.");

            Vector3 fallbackFwd = PlayerLocomotionMath.ProjectCameraRelativeInput(
                new Vector3(0f, 0f, 1f),
                hasCamera: false,
                cameraForward: Vector3.forward,
                cameraRight: Vector3.right);
            float invSqrt2 = 1f / Mathf.Sqrt(2f);
            Assert.AreEqual(invSqrt2, fallbackFwd.x, 0.001f);
            Assert.AreEqual(0f, fallbackFwd.y, 0.0001f);
            Assert.AreEqual(invSqrt2, fallbackFwd.z, 0.001f);

            Quaternion camRot = Quaternion.Euler(35f, 45f, 0f);
            Vector3 pitchedFwd = camRot * Vector3.forward;
            Vector3 pitchedRight = camRot * Vector3.right;
            Vector3 camProjected = PlayerLocomotionMath.ProjectCameraRelativeInput(
                new Vector3(0f, 0f, 0.5f),
                hasCamera: true,
                cameraForward: pitchedFwd,
                cameraRight: pitchedRight);
            Assert.AreEqual(0.5f, camProjected.magnitude, 0.001f, "Analog half-tilt magnitude must be preserved.");
            Assert.AreEqual(0f, camProjected.y, 0.0001f);
            Assert.AreEqual(invSqrt2 * 0.5f, camProjected.x, 0.001f);

            Assert.AreEqual(1f, PlayerLocomotionMath.ComputeTurnSpeedDampening(Vector3.forward, Vector3.right), 0.001f);
            Assert.AreEqual(0.65f, PlayerLocomotionMath.ComputeTurnSpeedDampening(Vector3.forward, Vector3.back), 0.001f);
        }

        [Test]
        public void M31c_PlayerLocomotionMath_DodgeProgress_SpeedScaling_SprintGuards_AndWallSlide()
        {
            Assert.IsTrue(PlayerLocomotionMath.CanStartDodge(false, false, false, true));
            Assert.IsFalse(PlayerLocomotionMath.CanStartDodge(true, false, false, true));
            Assert.IsFalse(PlayerLocomotionMath.CanStartDodge(false, true, false, true));
            Assert.IsFalse(PlayerLocomotionMath.CanStartDodge(false, false, true, true));
            Assert.IsFalse(PlayerLocomotionMath.CanStartDodge(false, false, false, false));

            Assert.AreEqual(12f, PlayerLocomotionMath.ComputeEffectiveDodgeStaminaCost(15f, 0.20f), 0.001f);
            Assert.AreEqual(0f, PlayerLocomotionMath.ComputeDodgeProgress(false, 0.3f, 0.6f), 0.0001f);
            Assert.AreEqual(0.5f, PlayerLocomotionMath.ComputeDodgeProgress(true, 0.3f, 0.6f), 0.001f);

            Assert.AreEqual(1f, PlayerLocomotionMath.ComputeDodgeVelocityScale(0.30f, 0.62f), 0.001f);
            Assert.AreEqual(0.25f, PlayerLocomotionMath.ComputeDodgeVelocityScale(0.62f, 0.62f), 0.001f);

            Assert.IsTrue(PlayerLocomotionMath.CanSprint(true, true, false, true, true));
            Assert.IsFalse(PlayerLocomotionMath.CanSprint(true, true, true, true, true), "Attacking must block sprinting.");
            Assert.IsFalse(PlayerLocomotionMath.CanSprint(true, true, false, false, true), "Exhausted player must not sprint.");

            Assert.IsTrue(PlayerLocomotionMath.ShouldDrainSprintStamina(true, 0.10f, 0f), "Grace window allows takeoff drain.");
            Assert.IsFalse(PlayerLocomotionMath.ShouldDrainSprintStamina(true, 0.25f, 0.01f), "Blocked against wall after grace should not drain stamina.");
            Assert.IsTrue(PlayerLocomotionMath.ShouldDrainSprintStamina(true, 0.25f, 1.5f));

            Assert.AreEqual(8f, PlayerLocomotionMath.ComputeEffectiveMoveSpeed(5f, 8f, true, false, 0.4f, 1f), 0.001f);
            Assert.AreEqual(2f, PlayerLocomotionMath.ComputeEffectiveMoveSpeed(5f, 8f, true, true, 0.4f, 1f), 0.001f);

            Vector3 perpDesired = Vector3.forward;
            Vector3 wallBack = Vector3.back;
            Assert.AreEqual(perpDesired, PlayerLocomotionMath.ProjectWallSlideDirection(perpDesired, wallBack, zeroOnPerpendicular: false));
            Assert.AreEqual(Vector3.zero, PlayerLocomotionMath.ProjectWallSlideDirection(perpDesired, wallBack, zeroOnPerpendicular: true));
        }

        [Test]
        public void M31c_PlayerControl_AggregateStaticSolidDipHotPathLinqGuard()
        {
            string playerDir = Path.Combine(ProjectRoot, "Assets/Scripts/Player");
            string lockModelPath = Path.Combine(ProjectRoot, "Assets/Scripts/Player/Core/PlayerInputLockModel.cs");
            string locoMathPath = Path.Combine(ProjectRoot, "Assets/Scripts/Player/Core/PlayerLocomotionMath.cs");
            string[] controlFiles = Directory.GetFiles(playerDir, "PlayerControl*.cs", SearchOption.TopDirectoryOnly);

            Assert.AreEqual(3, controlFiles.Length, "Expected 3 PlayerControl*.cs files.");
            Assert.IsTrue(File.Exists(lockModelPath), "Expected PlayerInputLockModel.cs.");
            Assert.IsTrue(File.Exists(locoMathPath), "Expected PlayerLocomotionMath.cs.");

            Type pcType = typeof(PlayerControl);
            Assert.IsTrue(typeof(IPlayerContext).IsAssignableFrom(pcType));
            Assert.IsTrue(typeof(IPlayerInputLockService).IsAssignableFrom(pcType));
            Assert.IsTrue(typeof(IPlayerLocomotionService).IsAssignableFrom(pcType));
            Assert.IsTrue(typeof(IPlayerVitalsSnapshot).IsAssignableFrom(pcType));
            Assert.IsTrue(typeof(IPlayerActionFeedback).IsAssignableFrom(pcType));

            int totalInstances = 0;
            int totalSwitches = 0;
            int totalIsConcrete = 0;
            int totalCameraMain = 0;
            int totalUnsafeCoalesce = 0;

            foreach (string file in controlFiles)
            {
                string src = File.ReadAllText(file);
                totalInstances += Regex.Matches(src, @"\.Instance\b").Count;
                totalSwitches += Regex.Matches(src, @"\bswitch\s*\(").Count;
                totalIsConcrete += Regex.Matches(src, @"\bis\s+(?!null\b|not\b|true\b|false\b)[A-Z]\w*").Count;
                totalCameraMain += Regex.Matches(src, @"Camera\.main").Count;
                totalUnsafeCoalesce += Regex.Matches(src, @"GetComponent<[^>]+>\(\)\s*\?\?").Count;
                Assert.IsFalse(src.Contains("using System.Linq"), $"{Path.GetFileName(file)} must not import System.Linq.");
            }

            Assert.LessOrEqual(totalInstances, 9, $"Aggregate PlayerControl*.cs .Instance ({totalInstances}) must be <= 9 (baseline 26).");
            Assert.AreEqual(0, totalSwitches, "PlayerControl*.cs must have 0 switch statements.");
            Assert.AreEqual(0, totalIsConcrete, "PlayerControl*.cs must have 0 concrete 'is Type' checks.");
            Assert.AreEqual(0, totalCameraMain, "PlayerControl*.cs must have 0 Camera.main calls (baseline 3).");
            Assert.AreEqual(0, totalUnsafeCoalesce, "PlayerControl*.cs must have 0 UNT0007 'GetComponent<T>() ??' expressions.");
            Assert.IsFalse(File.ReadAllText(lockModelPath).Contains("using System.Linq"));
            Assert.IsFalse(File.ReadAllText(locoMathPath).Contains("using System.Linq"));
        }
    }
}
