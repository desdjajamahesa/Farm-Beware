using System;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using FarmBeware.Core.Runtime;
using FeaturesStoryline.Core;
using FeaturesStoryline.Cutscenes;
using NUnit.Framework;
using UnityEngine;

namespace FarmBeware.EditorTests
{
    [TestFixture]
    public class AuditRegressionTests_M33bCutscenes
    {
        private static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        [Test]
        public void M33b_CutscenePlaybackGuardModel_EnterExit_AndIdempotentTeardown()
        {
            var model = new CutscenePlaybackGuardModel();

            Assert.IsFalse(model.IsActive);
            Assert.IsTrue(model.TryBeginSession("OpeningCutscene"));
            Assert.IsTrue(model.IsActive);
            Assert.AreEqual("OpeningCutscene", model.ActiveLockId);
            Assert.IsFalse(model.TryBeginSession("DuplicateSession"),
                "Starting a second session while active must be rejected.");

            model.MarkLockAcquired();
            model.MarkCameraOverridden();
            model.MarkHudSuppressed();
            model.MarkLetterboxShown();

            CutsceneTeardownPlan firstExit = model.BeginIdempotentExit();
            Assert.IsTrue(firstExit.ShouldRunExit);
            Assert.IsTrue(firstExit.ReleaseLock);
            Assert.IsTrue(firstExit.RestoreCamera);
            Assert.IsTrue(firstExit.RestoreHud);
            Assert.IsTrue(firstExit.HideLetterbox);
            Assert.AreEqual("OpeningCutscene", firstExit.LockId);
            Assert.IsFalse(model.IsActive);
            Assert.IsFalse(model.HasLockToken);
            Assert.IsFalse(model.HasCameraOverride);
            Assert.IsFalse(model.HasHudSuppressed);
            Assert.IsFalse(model.HasLetterboxActive);

            CutsceneTeardownPlan secondExit = model.BeginIdempotentExit();
            Assert.IsFalse(secondExit.ShouldRunExit,
                "Second exit call must be an idempotent no-op.");

            Assert.IsTrue(CutscenePlaybackGuardModel.ShouldSuppressGameplayHudOnRestore(0, true));
            Assert.IsFalse(CutscenePlaybackGuardModel.ShouldSuppressGameplayHudOnRestore(1, true));
            Assert.IsFalse(CutscenePlaybackGuardModel.ShouldSuppressGameplayHudOnRestore(0, false));
        }

        [Test]
        public void M33b_CutscenePlaybackGuardModel_SkipGaugeEvaluation_AndOcpDispatchTable()
        {
            var model = new CutscenePlaybackGuardModel();
            Assert.IsTrue(model.TryBeginSession("Night1Cutscene"));

            // Pause menu lock must suppress skip progress
            SkipHoldEvalResult locked = model.EvaluateSkipHold(0.5f, 0.75f, instantSkipPressed: true, isHolding: true, isPauseMenuLocked: true);
            Assert.IsFalse(locked.Triggered);
            Assert.IsFalse(locked.ShouldUpdateGauge);

            // Hold-to-skip progress and threshold trigger
            SkipHoldEvalResult partial = model.EvaluateSkipHold(0.375f, 0.75f, instantSkipPressed: false, isHolding: true, isPauseMenuLocked: false);
            Assert.IsFalse(partial.Triggered);
            Assert.IsTrue(partial.ShouldUpdateGauge);
            Assert.AreEqual(0.5f, partial.Progress, 0.001f);

            // Releasing decays timer smoothly
            SkipHoldEvalResult decay = model.EvaluateSkipHold(0.05f, 0.75f, instantSkipPressed: false, isHolding: false, isPauseMenuLocked: false);
            Assert.IsFalse(decay.Triggered);
            Assert.IsTrue(decay.ShouldUpdateGauge);
            Assert.Less(decay.Progress, 0.5f);

            // Completing hold triggers skip
            SkipHoldEvalResult complete = model.EvaluateSkipHold(0.75f, 0.75f, instantSkipPressed: false, isHolding: true, isPauseMenuLocked: false);
            Assert.IsTrue(complete.Triggered);
            Assert.AreEqual(1f, complete.Progress, 0.001f);

            // Instant ESC skip triggers immediately
            SkipHoldEvalResult instant = model.EvaluateSkipHold(0f, 0.75f, instantSkipPressed: true, isHolding: false, isPauseMenuLocked: false);
            Assert.IsTrue(instant.Triggered);

            // OCP Dispatch Table covers all canonical V0.5 CutsceneId enum values
            Assert.IsTrue(CutscenePlaybackGuardModel.TryResolveCutsceneDispatch(CutsceneId.Day0Opening, out var t0));
            Assert.AreEqual(CutsceneDispatchTarget.Day0Opening, t0);
            Assert.IsTrue(CutscenePlaybackGuardModel.TryResolveCutsceneDispatch(CutsceneId.Night1FirstRaid, out var t1));
            Assert.AreEqual(CutsceneDispatchTarget.Night1FirstRaid, t1);
            Assert.IsTrue(CutscenePlaybackGuardModel.TryResolveCutsceneDispatch(CutsceneId.Day50HeartrootDiscovery, out var t50));
            Assert.AreEqual(CutsceneDispatchTarget.Day50Heartroot, t50);
            Assert.IsTrue(CutscenePlaybackGuardModel.TryResolveCutsceneDispatch(CutsceneId.Day100RegulatorEpilogue, out var t100));
            Assert.AreEqual(CutsceneDispatchTarget.Day100Regulator, t100);
            Assert.IsFalse(CutscenePlaybackGuardModel.TryResolveCutsceneDispatch((CutsceneId)99, out _));
        }

        [Test]
        public void M33b_CutsceneCameraAndHudGuard_ExceptionSafeIdempotentTeardown_PreservesExternalLocks()
        {
            var tempCanvasGo = new GameObject("TempM33b_Canvas", typeof(Canvas));
            var hotbarPanel = new GameObject("HUD_HotbarPanel");
            hotbarPanel.transform.SetParent(tempCanvasGo.transform, false);
            hotbarPanel.SetActive(true);
            var statsPanel = new GameObject("HUD_PlayerStatsPanel");
            statsPanel.transform.SetParent(tempCanvasGo.transform, false);
            statsPanel.SetActive(true);

            var tempCanvas = tempCanvasGo.GetComponent<Canvas>();
            var guard = new CutsceneCameraAndHudGuard();
            const string externalLock = "M33b_ExternalLock";
            const string cutsceneLock = "M33b_CutsceneLock";

            try
            {
                UIModalHelper.AddPauseLock(externalLock);
                UIModalHelper.AddPauseLock(cutsceneLock);

                Assert.IsTrue(guard.State.TryBeginSession(cutsceneLock));
                guard.State.MarkLockAcquired();
                guard.State.MarkCameraOverridden();
                guard.SetGameplayHudVisible(false, explicitCanvas: tempCanvas, enforceDay0Suppression: false, fallbackGlobalFind: false);

                Assert.IsFalse(hotbarPanel.activeSelf);
                Assert.IsFalse(statsPanel.activeSelf);
                Assert.IsTrue(guard.State.HasHudSuppressed);

                int lockReleaseCount = 0;

                Assert.Throws<InvalidOperationException>(() =>
                {
                    guard.ExecuteIdempotentTeardown(
                        forceWhenInactive: false,
                        cleanupActors: () => throw new InvalidOperationException("Simulated actor cleanup failure"),
                        releaseLocks: () =>
                        {
                            lockReleaseCount++;
                            UIModalHelper.RemovePauseLock(cutsceneLock);
                        },
                        restoreClipPlanes: false,
                        clearSubtitle: false,
                        explicitCanvas: tempCanvas,
                        enforceDay0Suppression: false,
                        fallbackGlobalFind: false);
                });

                // Despite exception in cleanupActors, finally chain must restore HUD & release cutscene lock
                Assert.IsTrue(hotbarPanel.activeSelf, "HUD_HotbarPanel must be restored even if actor cleanup throws.");
                Assert.IsTrue(statsPanel.activeSelf, "HUD_PlayerStatsPanel must be restored even if actor cleanup throws.");
                Assert.AreEqual(1, lockReleaseCount);
                Assert.IsFalse(UIModalHelper.HasPauseLock(cutsceneLock), "Cutscene pause lock must be released.");
                Assert.IsTrue(UIModalHelper.HasPauseLock(externalLock), "External system lock must NOT be cleared.");
                Assert.IsFalse(guard.State.IsActive);

                // Second teardown must be a complete idempotent no-op
                CutsceneTeardownPlan secondPlan = guard.ExecuteIdempotentTeardown(
                    forceWhenInactive: false,
                    cleanupActors: () => lockReleaseCount += 100,
                    releaseLocks: () => lockReleaseCount += 100,
                    restoreClipPlanes: false,
                    clearSubtitle: false,
                    explicitCanvas: tempCanvas,
                    enforceDay0Suppression: false,
                    fallbackGlobalFind: false);

                Assert.IsFalse(secondPlan.ShouldRunExit);
                Assert.AreEqual(1, lockReleaseCount);
            }
            finally
            {
                guard.ClearCaches();
                UIModalHelper.RemovePauseLock(cutsceneLock);
                UIModalHelper.RemovePauseLock(externalLock);
                UnityEngine.Object.DestroyImmediate(tempCanvasGo);
            }
        }

        [Test]
        public void M33b_CutsceneControllers_ReflectionContracts_AndAggregateSolidGuards()
        {
            Type[] controllerTypes =
            {
                typeof(OpeningCutsceneController),
                typeof(Night1CutsceneController)
            };

            foreach (Type type in controllerTypes)
            {
                FieldInfo playingField = type.GetField("_isCutscenePlaying", BindingFlags.NonPublic | BindingFlags.Instance);
                Assert.IsNotNull(playingField, $"{type.Name}._isCutscenePlaying must be preserved for GameplayAndHUDTests reflection.");
                Assert.AreEqual(typeof(bool), playingField.FieldType);

                FieldInfo instanceField = type.GetField("_instance", BindingFlags.NonPublic | BindingFlags.Static);
                Assert.IsNotNull(instanceField, $"{type.Name}._instance must be preserved for GameplayAndHUDTests reflection.");
                Assert.AreEqual(type, instanceField.FieldType);

                FieldInfo quittingField = type.GetField("_isQuitting", BindingFlags.NonPublic | BindingFlags.Static);
                Assert.IsNotNull(quittingField, $"{type.Name}._isQuitting must be preserved for GameplayAndHUDTests reflection.");
                Assert.AreEqual(typeof(bool), quittingField.FieldType);

                MethodInfo resetMethod = type.GetMethod("ResetStaticState", BindingFlags.NonPublic | BindingFlags.Static);
                Assert.IsNotNull(resetMethod, $"{type.Name}.ResetStaticState must exist.");
                Assert.IsNotNull(resetMethod.GetCustomAttribute<RuntimeInitializeOnLoadMethodAttribute>(),
                    $"{type.Name}.ResetStaticState must carry RuntimeInitializeOnLoadMethod.");
            }

            string[] controllerPaths =
            {
                Path.Combine(ProjectRoot, "Assets/Scripts/Features/Storyline/Cutscenes/OpeningCutsceneController.cs"),
                Path.Combine(ProjectRoot, "Assets/Scripts/Features/Storyline/Cutscenes/Night1CutsceneController.cs")
            };

            int totalLoc = 0;
            int totalInstanceRefs = 0;
            int totalSwitches = 0;
            int totalCameraMain = 0;

            foreach (string path in controllerPaths)
            {
                Assert.IsTrue(File.Exists(path), $"Expected controller file at {path}");
                string source = File.ReadAllText(path);
                string fileName = Path.GetFileName(path);

                totalLoc += File.ReadAllLines(path).Length;
                totalInstanceRefs += Regex.Matches(source, @"\.Instance\b").Count;
                totalSwitches += Regex.Matches(source, @"\bswitch\s*\(").Count;
                totalCameraMain += Regex.Matches(source, @"\bCamera\.main\b").Count;

                Assert.IsFalse(source.Contains("using System.Linq;"), $"{fileName} must not use System.Linq.");
                Assert.IsFalse(Regex.IsMatch(source, @"GameObject\.Find\w*\([^)]*\)\s*\?\?"),
                    $"{fileName} must not use ?? on GameObject (UNT0007).");
                Assert.IsFalse(Regex.IsMatch(source, @"Shader\.Find\([^)]*\)\s*\?\?"),
                    $"{fileName} must not use ?? on Shader (UNT0007).");
                Assert.IsFalse(source.Contains("as Component)?."),
                    $"{fileName} must not use ?. on Unity Component (UNT0007).");
            }

            Assert.AreEqual(0, totalSwitches, "Controllers must use OCP dispatch lookup instead of switch/case.");
            Assert.AreEqual(0, totalCameraMain, "Controllers must use CameraCacheUtility.Main instead of Camera.main.");
            Assert.LessOrEqual(totalInstanceRefs, 30, $"Aggregate .Instance must be <= 30 (was 103); got {totalInstanceRefs}.");
            Assert.Less(totalLoc, 1750, $"Aggregate LOC must drop significantly from 2,411; got {totalLoc}.");
        }
    }
}
