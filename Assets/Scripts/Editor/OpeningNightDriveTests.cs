using System;
using System.IO;
using System.Text.RegularExpressions;
using FarmBeware.Core.Runtime;
using FeaturesStoryline.Core;
using FeaturesStoryline.Cutscenes;
using NUnit.Framework;
using UnityEngine;

namespace FarmBeware.EditorTests
{
    [TestFixture]
    public class OpeningNightDriveTests
    {
        private static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        private static readonly string[] LegacyForbiddenTerms =
        {
            "old factory",
            "nexaphyto",
            "reagent 7",
            "factory dossiers",
            "no more war",
            "ten years in the army"
        };

        [Test]
        public void BeatModel_TwoPressSubmit_CompletesActiveVoicesFirst_ThenAdvancesBeat()
        {
            var model = new OpeningNightDriveBeatModel();
            model.Begin();

            Assert.AreEqual(NightDrivePhase.ColdOpenRoll, model.Phase);
            Assert.AreEqual(0, model.CurrentBeatIndex);

            // Advance past 2.2s cold open into Beat 1 TypingPrimary
            model.Tick(2.3f, isPauseMenuLocked: false);
            Assert.AreEqual(NightDrivePhase.TypingPrimary, model.Phase);
            Assert.AreEqual(1, model.CurrentBeatIndex);

            // Type partially
            model.Tick(0.25f, isPauseMenuLocked: false);
            Assert.Less(model.PrimaryVisibleChars, model.PrimaryTotalChars);

            // 1st Submit while typing: completes text cleanly, does NOT skip beat
            Assert.IsTrue(model.TrySubmit());
            Assert.AreEqual(NightDrivePhase.WaitingAdvance, model.Phase);
            Assert.AreEqual(1, model.CurrentBeatIndex);
            Assert.AreEqual(model.PrimaryTotalChars, model.PrimaryVisibleChars);

            // Immediate bounce within 0.12s debounce is rejected
            Assert.IsFalse(model.TrySubmit());

            // Advance past debounce -> 2nd Submit moves to Beat 2
            model.Tick(0.15f, isPauseMenuLocked: false);
            Assert.IsTrue(model.TrySubmit());
            Assert.AreEqual(2, model.CurrentBeatIndex);
            Assert.AreEqual(NightDrivePhase.TypingPrimary, model.Phase);

            // Beat 2 has both Primary and SideQuote -> 1st Submit completes both voices into WaitingAdvance
            model.Tick(0.15f, isPauseMenuLocked: false);
            Assert.IsTrue(model.TrySubmit());
            Assert.AreEqual(NightDrivePhase.WaitingAdvance, model.Phase);
            Assert.AreEqual(2, model.CurrentBeatIndex);
            Assert.AreEqual(model.PrimaryTotalChars, model.PrimaryVisibleChars);
            Assert.AreEqual(model.SideTotalChars, model.SideVisibleChars);
        }

        [Test]
        public void BeatModel_ChoiceConfirmAndBack_TransitionsCleanly()
        {
            var model = new OpeningNightDriveBeatModel();
            model.Begin();
            model.Tick(2.3f, isPauseMenuLocked: false);

            // Step cleanly through Beats 1..4 to Beat 5 (MicroInteraction)
            for (int beat = 1; beat <= 4; beat++)
            {
                model.Tick(0.15f, isPauseMenuLocked: false);
                Assert.IsTrue(model.TrySubmit(), $"1st Submit failed on Beat {beat}");
                model.Tick(0.15f, isPauseMenuLocked: false);
                Assert.IsTrue(model.TrySubmit(), $"2nd Submit failed on Beat {beat}");
            }

            Assert.AreEqual(5, model.CurrentBeatIndex);
            Assert.IsTrue(model.UseCloseCabinCamera);
            Assert.AreEqual(NightDrivePhase.TypingPrimary, model.Phase);

            // Complete Beat 5 prompt -> enters ChoiceSelect
            model.Tick(0.15f, isPauseMenuLocked: false);
            Assert.IsTrue(model.TrySubmit());
            Assert.AreEqual(NightDrivePhase.ChoiceSelect, model.Phase);
            Assert.AreEqual(0, model.SelectedChoiceIndex);

            // Navigate to choice index 1 (id 2), inspect -> ChoiceConfirm, then Back -> ChoiceSelect
            Assert.IsTrue(model.TryNavigateChoice(1));
            Assert.AreEqual(1, model.SelectedChoiceIndex);
            model.Tick(0.15f, isPauseMenuLocked: false);
            Assert.IsTrue(model.TrySubmit());
            Assert.AreEqual(NightDrivePhase.ChoiceConfirm, model.Phase);
            Assert.AreEqual(0, model.ConfirmedChoiceId, "ConfirmedChoiceId must remain 0 before confirmation.");

            Assert.IsTrue(model.TryBack());
            Assert.AreEqual(NightDrivePhase.ChoiceSelect, model.Phase);
            Assert.AreEqual(0, model.ConfirmedChoiceId);

            // Navigate to choice index 2 (id 3), inspect and confirm -> commits 3 and advances to Beat 6
            Assert.IsTrue(model.TryNavigateChoice(1));
            Assert.AreEqual(2, model.SelectedChoiceIndex);
            model.Tick(0.15f, isPauseMenuLocked: false);
            Assert.IsTrue(model.TrySubmit());
            Assert.AreEqual(NightDrivePhase.ChoiceConfirm, model.Phase);
            model.Tick(0.15f, isPauseMenuLocked: false);
            Assert.IsTrue(model.TrySubmit());

            Assert.AreEqual(3, model.ConfirmedChoiceId);
            Assert.AreEqual(6, model.CurrentBeatIndex);
            Assert.IsFalse(model.UseCloseCabinCamera);
        }

        [Test]
        public void BeatModel_TimeScaleZeroAdvances_And_PauseMenuLockFreezes()
        {
            float prevTimeScale = Time.timeScale;
            try
            {
                Time.timeScale = 0f;
                var model = new OpeningNightDriveBeatModel();
                model.Begin();

                // Progresses cleanly on unscaled delta even while Time.timeScale == 0f
                model.Tick(2.3f, isPauseMenuLocked: false);
                Assert.AreEqual(NightDrivePhase.TypingPrimary, model.Phase);

                float phaseBeforePause = model.WrappedScrollPhase;
                int charsBeforePause = model.PrimaryVisibleChars;

                // Freezes completely while PauseMenu lock is active
                for (int i = 0; i < 30; i++)
                {
                    model.Tick(0.05f, isPauseMenuLocked: true);
                }
                Assert.AreEqual(phaseBeforePause, model.WrappedScrollPhase, 0.00001f);
                Assert.AreEqual(charsBeforePause, model.PrimaryVisibleChars);

                // Resumes cleanly once unlocked
                model.Tick(0.1f, isPauseMenuLocked: false);
                Assert.Greater(model.PrimaryVisibleChars, charsBeforePause);
                Assert.AreNotEqual(phaseBeforePause, model.WrappedScrollPhase);
            }
            finally
            {
                Time.timeScale = prevTimeScale;
            }
        }

        [Test]
        public void TreadmillModuloMath_TenHoursContinuousRun_ZeroFloatingPointDrift()
        {
            float phase = 0f;
            const float dt = 0.02f;
            const int totalSteps = 1800000; // 36,000 seconds (10 hours) at 50 Hz
            float halfSpan = OpeningNightDriveBeatModel.DefaultLoopSpanMeters * 0.5f;

            for (int i = 0; i < totalSteps; i++)
            {
                phase = OpeningNightDriveBeatModel.AdvanceWrappedPhase(
                    phase,
                    OpeningNightDriveBeatModel.DefaultCruiseSpeedMps,
                    dt,
                    OpeningNightDriveBeatModel.DefaultLoopSpanMeters);
            }

            Assert.IsFalse(float.IsNaN(phase) || float.IsInfinity(phase));
            Assert.GreaterOrEqual(phase, 0f);
            Assert.Less(phase, OpeningNightDriveBeatModel.DefaultLoopSpanMeters);

            float[] sampleOffsets = { 0f, 12f, 24f, 36f, 48f, 60f };
            for (int i = 0; i < sampleOffsets.Length; i++)
            {
                float x = OpeningNightDriveBeatModel.ComputeWrappedLocalX(sampleOffsets[i], phase);
                Assert.IsFalse(float.IsNaN(x));
                Assert.GreaterOrEqual(x, -halfSpan - 0.001f);
                Assert.LessOrEqual(x, halfSpan + 0.001f);
            }
        }

        [Test]
        public void OverlayTypewriter_ActiveTypingFrames_ZeroBytesGCAllocated()
        {
            var canvasGo = new GameObject("TestOverlayCanvas", typeof(Canvas));
            var hostGo = new GameObject("TestOverlayHost");

            try
            {
                var canvas = canvasGo.GetComponent<Canvas>();
                var overlay = hostGo.AddComponent<OpeningVignetteOverlayUI>();
                var model = new OpeningNightDriveBeatModel();
                model.Begin();

                overlay.BindModel(model, canvas);
                overlay.Show(canvas);

                // Advance out of ColdOpenRoll into Beat 1 TypingPrimary and warm up TMP mesh
                overlay.SimulateFrame(2.3f);
                overlay.SimulateFrame(0.05f);
                Assert.AreEqual(NightDrivePhase.TypingPrimary, model.Phase);

                long before = GC.GetAllocatedBytesForCurrentThread();
                for (int i = 0; i < 60; i++)
                {
                    overlay.SimulateFrame(0.016f);
                }
                long after = GC.GetAllocatedBytesForCurrentThread();
                long allocated = after - before;

                Debug.Log($"[OpeningNightDriveTests] Active typewriter GC over 60 frames = {allocated} bytes.");
                Assert.AreEqual(NightDrivePhase.TypingPrimary, model.Phase, "Test expects Beat 1 to stay actively typing during 60-frame window.");
                Assert.AreEqual(0L, allocated, $"Active typewriter frames must allocate 0 bytes, got {allocated} bytes.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(hostGo);
                UnityEngine.Object.DestroyImmediate(canvasGo);
            }
        }

        [Test]
        public void OpeningVignette_CanonicalLoreAndM33bBudget_ZeroViolations()
        {
            // 1. Canonical Lore Audit on all catalog strings
            for (int i = 0; i < OpeningNightDriveCatalog.DefaultBeats.Length; i++)
            {
                NightDriveBeatSpec b = OpeningNightDriveCatalog.DefaultBeats[i];
                AssertNoForbiddenLore(b.PrimaryText, $"Beat[{i}].PrimaryText");
                AssertNoForbiddenLore(b.SideQuoteText, $"Beat[{i}].SideQuoteText");
                AssertNoForbiddenLore(b.SideAttributionText, $"Beat[{i}].SideAttributionText");
            }
            for (int i = 0; i < OpeningNightDriveCatalog.DefaultChoices.Length; i++)
            {
                KeepsakeChoiceSpec c = OpeningNightDriveCatalog.DefaultChoices[i];
                AssertNoForbiddenLore(c.Title, $"Choice[{i}].Title");
                AssertNoForbiddenLore(c.Tagline, $"Choice[{i}].Tagline");
                AssertNoForbiddenLore(c.InspectDetail, $"Choice[{i}].InspectDetail");
            }

            // 2. Runtime static hygiene & M33b budget across Opening + new Stage 1 files
            string[] stage1RuntimeFiles =
            {
                "Assets/Scripts/Features/Storyline/Core/OpeningNightDriveCatalog.cs",
                "Assets/Scripts/Features/Storyline/Core/OpeningNightDriveBeatModel.cs",
                "Assets/Scripts/Features/Storyline/Cutscenes/NightDriveTreadmillStage.cs",
                "Assets/Scripts/Features/Storyline/Cutscenes/OpeningVignetteOverlayUI.cs",
                "Assets/Scripts/Features/Storyline/Cutscenes/OpeningCutsceneController.cs"
            };

            for (int i = 0; i < stage1RuntimeFiles.Length; i++)
            {
                string fullPath = Path.Combine(ProjectRoot, stage1RuntimeFiles[i]);
                Assert.IsTrue(File.Exists(fullPath), $"Missing Stage 1 file: {stage1RuntimeFiles[i]}");
                string src = File.ReadAllText(fullPath);

                Assert.IsFalse(src.Contains("using System.Linq;"), $"{stage1RuntimeFiles[i]} must not use System.Linq.");
                Assert.IsFalse(src.Contains("AssetDatabase"), $"{stage1RuntimeFiles[i]} must not reference AssetDatabase.");
                Assert.IsFalse(Regex.IsMatch(src, @"\bCamera\.main\b"), $"{stage1RuntimeFiles[i]} must not use Camera.main.");
                Assert.IsFalse(Regex.IsMatch(src, @"\bswitch\s*\("), $"{stage1RuntimeFiles[i]} must avoid switch statements.");
            }

            string openingPath = Path.Combine(ProjectRoot, "Assets/Scripts/Features/Storyline/Cutscenes/OpeningCutsceneController.cs");
            string night1Path = Path.Combine(ProjectRoot, "Assets/Scripts/Features/Storyline/Cutscenes/Night1CutsceneController.cs");
            int openingLoc = File.ReadAllLines(openingPath).Length;
            int night1Loc = File.ReadAllLines(night1Path).Length;

            Assert.Less(openingLoc, 600, $"OpeningCutsceneController.cs LOC must be < 600; got {openingLoc}.");
            Assert.Less(openingLoc + night1Loc, 1750, $"Combined controller LOC must be < 1750; got {openingLoc + night1Loc}.");
        }

        private static void AssertNoForbiddenLore(string text, string label)
        {
            if (string.IsNullOrEmpty(text)) return;
            string lower = text.ToLowerInvariant();
            for (int i = 0; i < LegacyForbiddenTerms.Length; i++)
            {
                Assert.IsFalse(lower.Contains(LegacyForbiddenTerms[i]),
                    $"{label} contains forbidden legacy term '{LegacyForbiddenTerms[i]}'.");
            }
        }
    }
}
