using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using FarmBeware.Core.Runtime;
using FarmBeware.Features.Vehicles;
using FeaturesSaveSystem;
using FeaturesStoryline;
using FeaturesStoryline.Core;
using FeaturesStoryline.Cutscenes;
using FeaturesStoryline.Data;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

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
                var audioCtrl = hostGo.AddComponent<NightDriveAudioController>();
                audioCtrl.BeginAudio();
                overlay.OnTypewriterCharRevealed += audioCtrl.NotifyTypewriterChar;

                var model = new OpeningNightDriveBeatModel();
                model.Begin();

                overlay.BindModel(model, canvas);
                overlay.Show(canvas);

                // Advance out of ColdOpenRoll into Beat 1 TypingPrimary and warm up TMP mesh & audio tick path
                overlay.SimulateFrame(2.3f);
                overlay.SimulateFrame(0.08f);
                Assert.AreEqual(NightDrivePhase.TypingPrimary, model.Phase);

                long before = GC.GetAllocatedBytesForCurrentThread();
                for (int i = 0; i < 60; i++)
                {
                    overlay.SimulateFrame(0.016f);
                }
                long after = GC.GetAllocatedBytesForCurrentThread();
                long allocated = after - before;

                Debug.Log($"[OpeningNightDriveTests] Active typewriter + audio tick GC over 60 frames = {allocated} bytes.");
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
        public void ProceduralAudioClips_AllNightDriveGenerators_ProduceValidNonNaNPcmSamplesAndCleanUp()
        {
            AudioClip[] clips =
            {
                CutsceneProceduralAudioHelper.CreatePickupEngineLoopClip(),
                CutsceneProceduralAudioHelper.CreateGravelTireLoopClip(),
                CutsceneProceduralAudioHelper.CreateTypewriterTickClip(),
                CutsceneProceduralAudioHelper.CreatePaperRustleClip(),
                CutsceneProceduralAudioHelper.CreateBrassKeyClinkClip(),
                CutsceneProceduralAudioHelper.CreateTwineStretchClip(),
                CutsceneProceduralAudioHelper.CreateConfirmClickClip(),
                CutsceneProceduralAudioHelper.CreateBackClickClip(),
                CutsceneProceduralAudioHelper.CreateIgnitionOffClip()
            };

            try
            {
                for (int c = 0; c < clips.Length; c++)
                {
                    AudioClip clip = clips[c];
                    Assert.IsNotNull(clip, $"AudioClip at index {c} is null.");
                    Assert.Greater(clip.samples, 0, $"AudioClip '{clip.name}' has 0 samples.");
                    Assert.Greater(clip.length, 0f, $"AudioClip '{clip.name}' has 0 duration.");

                    float[] data = new float[clip.samples * clip.channels];
                    Assert.IsTrue(clip.GetData(data, 0), $"Failed to read PCM data from '{clip.name}'.");
                    float peak = 0f;
                    for (int s = 0; s < data.Length; s++)
                    {
                        Assert.IsFalse(float.IsNaN(data[s]) || float.IsInfinity(data[s]), $"Invalid sample in '{clip.name}' at {s}.");
                        float abs = Mathf.Abs(data[s]);
                        if (abs > peak) peak = abs;
                    }
                    Assert.Greater(peak, 0.005f, $"AudioClip '{clip.name}' appears silent.");
                    Assert.LessOrEqual(peak, 1.0f, $"AudioClip '{clip.name}' exceeded [-1, 1] PCM bounds.");
                }
            }
            finally
            {
                for (int c = 0; c < clips.Length; c++)
                {
                    if (clips[c] != null) UnityEngine.Object.DestroyImmediate(clips[c]);
                }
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

            // 2. Runtime static hygiene & M33b budget across all Stage 1-3 Night-Drive runtime files
            string[] runtimeFiles =
            {
                "Assets/Scripts/Features/Storyline/Core/CutsceneProceduralAudioHelper.cs",
                "Assets/Scripts/Features/Storyline/Core/OpeningNightDriveCatalog.cs",
                "Assets/Scripts/Features/Storyline/Core/OpeningNightDriveBeatModel.cs",
                "Assets/Scripts/Features/Storyline/Cutscenes/NightDriveAudioController.cs",
                "Assets/Scripts/Features/Storyline/Cutscenes/NightDriveTreadmillStage.cs",
                "Assets/Scripts/Features/Storyline/Cutscenes/OpeningTruckArrivalSequence.cs",
                "Assets/Scripts/Features/Storyline/Cutscenes/OpeningVignetteOverlayUI.cs",
                "Assets/Scripts/Features/Storyline/Cutscenes/OpeningCutsceneController.cs"
            };

            for (int i = 0; i < runtimeFiles.Length; i++)
            {
                string fullPath = Path.Combine(ProjectRoot, runtimeFiles[i]);
                Assert.IsTrue(File.Exists(fullPath), $"Missing runtime file: {runtimeFiles[i]}");
                string src = File.ReadAllText(fullPath);

                Assert.IsFalse(src.Contains("using System.Linq;"), $"{runtimeFiles[i]} must not use System.Linq.");
                Assert.IsFalse(src.Contains("AssetDatabase"), $"{runtimeFiles[i]} must not reference AssetDatabase.");
                Assert.IsFalse(Regex.IsMatch(src, @"\bCamera\.main\b"), $"{runtimeFiles[i]} must not use Camera.main.");
                Assert.IsFalse(Regex.IsMatch(src, @"\bswitch\s*\("), $"{runtimeFiles[i]} must avoid switch statements.");
                Assert.IsFalse(Regex.IsMatch(src, @"\.material\s*[=.]"), $"{runtimeFiles[i]} must not clone materials via .material.");
                if (src.Contains("using UnityEngine;"))
                {
                    Assert.IsFalse(Regex.IsMatch(src, @"\?\?"), $"{runtimeFiles[i]} must not use '??' on UnityEngine files (UNT0007).");
                    Assert.IsFalse(Regex.IsMatch(src, @"\?\.\s*(?:GetComponent|Find|transform|gameObject)"), $"{runtimeFiles[i]} must not use '?.' on UnityEngine.Object.");
                }
                Assert.IsFalse(src.Contains("RemoveAllListeners()"), $"{runtimeFiles[i]} must not call RemoveAllListeners().");
            }

            string openingPath = Path.Combine(ProjectRoot, "Assets/Scripts/Features/Storyline/Cutscenes/OpeningCutsceneController.cs");
            string night1Path = Path.Combine(ProjectRoot, "Assets/Scripts/Features/Storyline/Cutscenes/Night1CutsceneController.cs");
            int openingLoc = File.ReadAllLines(openingPath).Length;
            int night1Loc = File.ReadAllLines(night1Path).Length;

            Assert.Less(openingLoc, 600, $"OpeningCutsceneController.cs LOC must be < 600; got {openingLoc}.");
            Assert.Less(openingLoc + night1Loc, 1750, $"Combined controller LOC must be < 1750; got {openingLoc + night1Loc}.");
        }

        [Test]
        public void NarrativeFactBoard_IntroKeepsakeChoice_RoundTripsThroughSavePayloadWithoutDtoChanges()
        {
            Assert.AreEqual(29, (int)NarrativeFactKey.IntroKeepsakeChoice);
            Assert.IsNull(typeof(GameSaveData).GetField("introKeepsakeChoice"),
                "GameSaveData DTO must NOT add a dedicated field; IntroKeepsakeChoice must live inside narrativeFacts[29].");

            int[] testValues = { 0, 1, 2, 3 };
            for (int i = 0; i < testValues.Length; i++)
            {
                int val = testValues[i];
                var sourceFacts = new NarrativeFactBoard();
                sourceFacts.SetFact(NarrativeFactKey.IntroKeepsakeChoice, val);

                var saveData = new GameSaveData
                {
                    narrativeFacts = new int[(int)NarrativeFactKey.MaxCount]
                };
                sourceFacts.CopyRawFacts(saveData.narrativeFacts);

                string json = JsonUtility.ToJson(saveData);
                GameSaveData reloaded = JsonUtility.FromJson<GameSaveData>(json);
                Assert.IsNotNull(reloaded);
                Assert.IsNotNull(reloaded.narrativeFacts);
                Assert.AreEqual((int)NarrativeFactKey.MaxCount, reloaded.narrativeFacts.Length);
                Assert.AreEqual(val, reloaded.narrativeFacts[29]);

                var targetFacts = new NarrativeFactBoard();
                var coordinator = new StorylineCoordinatorCore(new StorylineEngine());
                var payload = new StorylineSavePayload(
                    chapter: 1,
                    beats: null,
                    journals: null,
                    isComplete: false,
                    facts: reloaded.narrativeFacts);
                coordinator.RestoreFromPayload(payload, targetFacts, null);

                Assert.AreEqual(val, targetFacts.GetFact(NarrativeFactKey.IntroKeepsakeChoice),
                    $"Round-trip failed for IntroKeepsakeChoice={val}.");
            }
        }

        [Test]
        public void KeepsakeCallbacks_AllThreeChoices_ReturnDistinctCanonicalDay0AndDay1Lines()
        {
            var day0Set = new HashSet<string>(StringComparer.Ordinal);
            var day1Set = new HashSet<string>(StringComparer.Ordinal);

            for (int id = 0; id <= 3; id++)
            {
                KeepsakeNarrativeCallbackSpec spec = OpeningNightDriveCatalog.GetKeepsakeCallback(id);
                Assert.IsFalse(string.IsNullOrEmpty(spec.Day0ArrivalLine), $"Day0ArrivalLine empty for id {id}");
                Assert.IsFalse(string.IsNullOrEmpty(spec.Day1ReflectionLine), $"Day1ReflectionLine empty for id {id}");
                AssertNoForbiddenLore(spec.Day0ArrivalLine, $"Keepsake[{id}].Day0ArrivalLine");
                AssertNoForbiddenLore(spec.Day1ReflectionLine, $"Keepsake[{id}].Day1ReflectionLine");
                Assert.IsTrue(day0Set.Add(spec.Day0ArrivalLine), $"Duplicate Day0ArrivalLine for id {id}");
                Assert.IsTrue(day1Set.Add(spec.Day1ReflectionLine), $"Duplicate Day1ReflectionLine for id {id}");
            }

            List<JournalEntryData> journals = StoryDatabase.CreateDefaultJournalEntries();
            List<StoryBeatData> beats = StoryDatabase.CreateDefaultStoryBeats(journals);
            try
            {
                StoryBeatData manifest = beats.Find(b => b.beatId == "D1_MANIFEST_FOUND");
                StoryBeatData firstTill = beats.Find(b => b.beatId == "D1_FIRST_TILL");
                StoryBeatData firstPlant = beats.Find(b => b.beatId == "D1_FIRST_PLANT");
                Assert.IsNotNull(manifest);
                Assert.IsNotNull(firstTill);
                Assert.IsNotNull(firstPlant);
                Assert.Greater(manifest.dialogueLines.Length, 0);

                var factsUnset = new NarrativeFactBoard();
                string baseManifestLine0 = manifest.FormatLineText(manifest.dialogueLines[0].text, factsUnset, 0);
                string baseTillText = firstTill.FormatNarrativeText(factsUnset);
                string basePlantText = firstPlant.FormatHudBannerText(factsUnset);

                // Choice 1 (BrassCabinKey) -> alters D1_MANIFEST_FOUND line 0 only
                var facts1 = new NarrativeFactBoard();
                facts1.SetFact(NarrativeFactKey.IntroKeepsakeChoice, 1);
                string m1 = manifest.FormatLineText(manifest.dialogueLines[0].text, facts1, 0);
                Assert.AreNotEqual(baseManifestLine0, m1);
                Assert.IsTrue(m1.ToLowerInvariant().Contains("brass cabin key"));
                Assert.AreEqual(baseTillText, firstTill.FormatNarrativeText(facts1));
                Assert.AreEqual(basePlantText, firstPlant.FormatHudBannerText(facts1));
                AssertNoForbiddenLore(m1, "D1_MANIFEST_FOUND[1]");

                // Choice 2 (SubsoilSurveySlip) -> alters D1_FIRST_TILL only
                var facts2 = new NarrativeFactBoard();
                facts2.SetFact(NarrativeFactKey.IntroKeepsakeChoice, 2);
                string t2 = firstTill.FormatNarrativeText(facts2);
                Assert.AreNotEqual(baseTillText, t2);
                Assert.IsTrue(t2.ToLowerInvariant().Contains("subsoil survey slip"));
                Assert.AreEqual(baseManifestLine0, manifest.FormatLineText(manifest.dialogueLines[0].text, facts2, 0));
                Assert.AreEqual(basePlantText, firstPlant.FormatHudBannerText(facts2));
                AssertNoForbiddenLore(t2, "D1_FIRST_TILL[2]");

                // Choice 3 (TiedSeedTwine) -> alters D1_FIRST_PLANT only
                var facts3 = new NarrativeFactBoard();
                facts3.SetFact(NarrativeFactKey.IntroKeepsakeChoice, 3);
                string p3 = firstPlant.FormatHudBannerText(facts3);
                Assert.AreNotEqual(basePlantText, p3);
                Assert.IsTrue(p3.ToLowerInvariant().Contains("seed twine"));
                Assert.AreEqual(baseManifestLine0, manifest.FormatLineText(manifest.dialogueLines[0].text, facts3, 0));
                Assert.AreEqual(baseTillText, firstTill.FormatNarrativeText(facts3));
                AssertNoForbiddenLore(p3, "D1_FIRST_PLANT[3]");
            }
            finally
            {
                for (int i = 0; i < beats.Count; i++) UnityEngine.Object.DestroyImmediate(beats[i]);
                for (int i = 0; i < journals.Count; i++) UnityEngine.Object.DestroyImmediate(journals[i]);
            }
        }

        [Test]
        public void BeatModel_CommitChoiceAndSkipDefault_WritesFactOnlyWhenAppropriate()
        {
            // 1. Back from ChoiceConfirm must NOT write fact; Confirm writes exact id 2
            var factsConfirm = new NarrativeFactBoard();
            var modelConfirm = new OpeningNightDriveBeatModel();
            modelConfirm.Begin(factBoard: factsConfirm);
            modelConfirm.Tick(2.3f, isPauseMenuLocked: false);
            for (int b = 1; b <= 4; b++)
            {
                modelConfirm.Tick(0.15f, false);
                Assert.IsTrue(modelConfirm.TrySubmit());
                modelConfirm.Tick(0.15f, false);
                Assert.IsTrue(modelConfirm.TrySubmit());
            }

            modelConfirm.Tick(0.15f, false);
            Assert.IsTrue(modelConfirm.TrySubmit());
            Assert.AreEqual(NightDrivePhase.ChoiceSelect, modelConfirm.Phase);

            Assert.IsTrue(modelConfirm.TrySelectChoiceIndex(1)); // choiceId = 2 (SubsoilSurveySlip)
            modelConfirm.Tick(0.15f, false);
            Assert.IsTrue(modelConfirm.TrySubmit());
            Assert.AreEqual(NightDrivePhase.ChoiceConfirm, modelConfirm.Phase);
            Assert.AreEqual(0, factsConfirm.GetFact(NarrativeFactKey.IntroKeepsakeChoice),
                "Inspecting ChoiceConfirm must not write IntroKeepsakeChoice prematurely.");

            Assert.IsTrue(modelConfirm.TryBack());
            Assert.AreEqual(NightDrivePhase.ChoiceSelect, modelConfirm.Phase);
            Assert.AreEqual(0, factsConfirm.GetFact(NarrativeFactKey.IntroKeepsakeChoice),
                "Backing out to ChoiceSelect must keep IntroKeepsakeChoice at 0.");

            modelConfirm.Tick(0.15f, false);
            Assert.IsTrue(modelConfirm.TrySubmit());
            modelConfirm.Tick(0.15f, false);
            Assert.IsTrue(modelConfirm.TrySubmit());

            Assert.AreEqual(2, factsConfirm.GetFact(NarrativeFactKey.IntroKeepsakeChoice));
            Assert.AreEqual(6, modelConfirm.CurrentBeatIndex);

            // 2. Skip before Beat 5 when fact == 0 writes canonical default 1
            var factsSkipDefault = new NarrativeFactBoard();
            var modelSkipDefault = new OpeningNightDriveBeatModel();
            modelSkipDefault.Begin(factBoard: factsSkipDefault);
            modelSkipDefault.Tick(2.3f, false);
            modelSkipDefault.MarkSkipped();
            modelSkipDefault.EnsureFactCommitted(factsSkipDefault, isSkipped: true);
            Assert.AreEqual(1, factsSkipDefault.GetFact(NarrativeFactKey.IntroKeepsakeChoice));

            // 3. Skip when fact already confirmed (e.g., 3) must NOT overwrite with default 1
            var factsSkipPreserve = new NarrativeFactBoard();
            factsSkipPreserve.SetFact(NarrativeFactKey.IntroKeepsakeChoice, 3);
            var modelSkipPreserve = new OpeningNightDriveBeatModel();
            modelSkipPreserve.Begin(factBoard: factsSkipPreserve);
            modelSkipPreserve.MarkSkipped();
            modelSkipPreserve.EnsureFactCommitted(factsSkipPreserve, isSkipped: true);
            Assert.AreEqual(3, factsSkipPreserve.GetFact(NarrativeFactKey.IntroKeepsakeChoice));
        }

        [Test]
        public void OverlayUI_Beat5Listeners_UseNamedHandlersWithoutRemoveAllListeners()
        {
            string overlayPath = Path.Combine(ProjectRoot, "Assets/Scripts/Features/Storyline/Cutscenes/OpeningVignetteOverlayUI.cs");
            string src = File.ReadAllText(overlayPath);

            Assert.IsFalse(src.Contains("RemoveAllListeners()"), "OpeningVignetteOverlayUI must NOT call RemoveAllListeners().");
            Assert.IsTrue(src.Contains("RemoveListener("), "OpeningVignetteOverlayUI must call RemoveListener() symmetrically.");
            Assert.IsTrue(src.Contains("AddListener("), "OpeningVignetteOverlayUI must call AddListener().");
            Assert.IsTrue(src.Contains("private void OnDisable()"), "OpeningVignetteOverlayUI must unwire listeners in OnDisable().");
            Assert.IsTrue(src.Contains("private void OnDestroy()"), "OpeningVignetteOverlayUI must unwire listeners in OnDestroy().");
            Assert.IsFalse(Regex.IsMatch(src, @"onClick\.AddListener\(\s*\(\s*\)\s*=>"),
                "OpeningVignetteOverlayUI must use named handlers instead of lambdas in AddListener.");
            Assert.IsTrue(src.Contains("[ESC] / HOLD [TAB] TO SKIP"), "Skip prompt must accurately reflect [ESC] / HOLD [TAB] TO SKIP.");
            Assert.IsFalse(src.Contains("HOLD [ESC]"), "Skip prompt must not contain misleading HOLD [ESC] text.");

            var canvasGo = new GameObject("TestListenerCanvas", typeof(Canvas));
            var hostGo = new GameObject("TestListenerHost");
            try
            {
                var canvas = canvasGo.GetComponent<Canvas>();
                var overlay = hostGo.AddComponent<OpeningVignetteOverlayUI>();
                var model = new OpeningNightDriveBeatModel();
                model.Begin();

                overlay.BindModel(model, canvas);
                overlay.Show(canvas);
                overlay.Show(canvas); // Repeated Show must NOT duplicate button listeners

                int clickedCount = 0;
                int lastIdx = -1;
                overlay.OnChoiceRowClicked += idx =>
                {
                    clickedCount++;
                    lastIdx = idx;
                };

                var buttonsField = typeof(OpeningVignetteOverlayUI).GetField("_choiceButtons", BindingFlags.NonPublic | BindingFlags.Instance);
                Assert.IsNotNull(buttonsField);
                var buttons = buttonsField.GetValue(overlay) as Button[];
                Assert.IsNotNull(buttons);
                Assert.AreEqual(3, buttons.Length);

                buttons[1].onClick.Invoke();
                Assert.AreEqual(1, clickedCount, "Repeated Show() must not attach duplicate choice listeners.");
                Assert.AreEqual(1, lastIdx);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(hostGo);
                UnityEngine.Object.DestroyImmediate(canvasGo);
            }
        }

        [Test]
        public void CutsceneGuard_TeardownWithoutSceneSearch_RestoresCachedPanelsWithZeroAssertions()
        {
            var logs = new List<string>();
            void OnLog(string condition, string stackTrace, LogType type)
            {
                if (type == LogType.Assert || type == LogType.Error || type == LogType.Exception)
                {
                    logs.Add($"[{type}] {condition}");
                }
            }

            var canvasGo = new GameObject("TestGuardCanvas", typeof(Canvas));
            var hotbarPanel = new GameObject("HUD_HotbarPanel");
            hotbarPanel.transform.SetParent(canvasGo.transform, false);
            hotbarPanel.SetActive(true);

            var guard = new CutsceneCameraAndHudGuard();
            Application.logMessageReceived += OnLog;
            try
            {
                Canvas canvas = canvasGo.GetComponent<Canvas>();

                Assert.IsTrue(guard.State.TryBeginSession("TestCutsceneLock"));
                guard.SetGameplayHudVisible(false, explicitCanvas: canvas, enforceDay0Suppression: false, fallbackGlobalFind: false);
                Assert.IsFalse(hotbarPanel.activeSelf);

                // Restore on non-Day0 suppression with allowSceneSearch = false restores cached list cleanly
                guard.ExecuteIdempotentTeardown(
                    forceWhenInactive: true,
                    cleanupActors: null,
                    releaseLocks: null,
                    restoreClipPlanes: false,
                    clearSubtitle: false,
                    explicitCanvas: canvas,
                    enforceDay0Suppression: false,
                    fallbackGlobalFind: false,
                    allowSceneSearch: false);
                Assert.IsTrue(hotbarPanel.activeSelf, "Cached HUD panel must be restored even when allowSceneSearch == false.");

                // Re-arm and test Day 0 suppression teardown without explicit canvas (OnDisable / quit path)
                Assert.IsTrue(guard.State.TryBeginSession("TestCutsceneLock"));
                guard.SetGameplayHudVisible(false, explicitCanvas: canvas, enforceDay0Suppression: false, fallbackGlobalFind: false);
                guard.ExecuteIdempotentTeardown(
                    forceWhenInactive: true,
                    cleanupActors: null,
                    releaseLocks: null,
                    restoreClipPlanes: false,
                    clearSubtitle: false,
                    explicitCanvas: null,
                    enforceDay0Suppression: true,
                    fallbackGlobalFind: false,
                    allowSceneSearch: false);

                Assert.IsEmpty(logs, "Teardown with allowSceneSearch=false must emit zero assertions or errors:\n" + string.Join("\n", logs));
            }
            finally
            {
                Application.logMessageReceived -= OnLog;
                guard.ClearCaches();
                UnityEngine.Object.DestroyImmediate(canvasGo);
            }
        }

        [Test]
        public void OverlayUI_Beat1State_SkipGaugeHiddenAndChoicePanelInactive()
        {
            var canvasGo = new GameObject("TestBeat1OverlayCanvas", typeof(Canvas));
            var hostGo = new GameObject("TestBeat1OverlayHost");
            try
            {
                Canvas canvas = canvasGo.GetComponent<Canvas>();
                OpeningVignetteOverlayUI overlay = hostGo.AddComponent<OpeningVignetteOverlayUI>();
                var model = new OpeningNightDriveBeatModel();
                model.Begin();

                overlay.BindModel(model, canvas);
                overlay.Show(canvas);

                // Advance past ColdOpenRoll (2.2s) into Beat 1 TypingPrimary
                model.Tick(2.3f, isPauseMenuLocked: false);
                overlay.SyncFromModel();

                Assert.AreEqual(1, model.CurrentBeatIndex);
                Assert.AreEqual(NightDrivePhase.TypingPrimary, model.Phase);
                Assert.AreEqual(0f, overlay.SkipFillAmount, 0.0001f);
                Assert.IsNotNull(overlay.SkipFillImage);
                Assert.IsNotNull(overlay.SkipFillImage.sprite, "SkipRingFill must use a valid cached sprite (no null-sprite solid box).");
                Assert.IsFalse(overlay.SkipFillImage.enabled, "SkipRingFill must remain disabled when hold progress is 0.");
                Assert.IsNotNull(overlay.ChoicePanelRoot);
                Assert.IsFalse(overlay.ChoicePanelRoot.activeSelf, "Beat 5 KeepsakeChoicePanel must remain inactive on Beat 1.");

                overlay.UpdateSkipProgress(0.5f);
                Assert.IsTrue(overlay.SkipFillImage.enabled);
                Assert.AreEqual(0.5f, overlay.SkipFillAmount, 0.001f);

                overlay.UpdateSkipProgress(0f);
                Assert.IsFalse(overlay.SkipFillImage.enabled);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(hostGo);
                UnityEngine.Object.DestroyImmediate(canvasGo);
            }
        }

        [Test]
        public void TruckArrivalSequence_KinematicMath_StartToStopMonotonicDecelerationAndPauseSafe()
        {
            Vector3 start = OpeningTruckArrivalSequence.DefaultRoadStartPosition;
            Vector3 stop = OpeningTruckArrivalSequence.DefaultGateStopPosition;
            float dist = Vector3.Distance(start, stop);
            float dur = OpeningTruckArrivalSequence.DriveInDuration;

            Assert.Less(Vector3.Distance(OpeningTruckArrivalSequence.EvaluateTruckPosition(start, stop, 0f), start), 0.0001f);
            Assert.Less(Vector3.Distance(OpeningTruckArrivalSequence.EvaluateTruckPosition(start, stop, 1f), stop), 0.0001f);

            float prevX = start.x - 0.001f;
            float prevSpeed = float.MaxValue;
            for (int step = 0; step <= 10; step++)
            {
                float u = step / 10f;
                Vector3 pos = OpeningTruckArrivalSequence.EvaluateTruckPosition(start, stop, u);
                float speed = OpeningTruckArrivalSequence.EvaluateSpeedMetersPerSecond(u, dist, dur);
                Assert.Greater(pos.x, prevX, $"Truck X must advance monotonically at u={u}.");
                Assert.LessOrEqual(speed, prevSpeed, $"Truck speed must decrease monotonically at u={u}.");
                prevX = pos.x;
                prevSpeed = speed;
            }
            Assert.AreEqual(0f, OpeningTruckArrivalSequence.EvaluateSpeedMetersPerSecond(1f, dist, dur), 0.0001f);

            // Pause-safe (unscaledDt == 0f freezes state without shifting truck or fade)
            var hostGo = new GameObject("TestArrivalPauseHost");
            try
            {
                var arrival = hostGo.AddComponent<OpeningTruckArrivalSequence>();
                arrival.BeginArrival(null, null, null, null, start, stop, OpeningTruckArrivalSequence.DefaultRoadRotationEuler);
                TruckArrivalPhase phaseBefore = arrival.Phase;
                float speedBefore = arrival.CurrentSpeedMps;
                arrival.TickArrival(0f, null);
                Assert.AreEqual(phaseBefore, arrival.Phase);
                Assert.AreEqual(speedBefore, arrival.CurrentSpeedMps, 0.0001f);
                arrival.TeardownArrival();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(hostGo);
            }
        }

        [Test]
        public void ArcadeVehicleController_TeleportOnKinematicRigidbody_EmitsZeroWarnings()
        {
            var logs = new List<string>();
            void OnLog(string condition, string stackTrace, LogType type)
            {
                if (type == LogType.Warning || type == LogType.Error || type == LogType.Assert || type == LogType.Exception)
                {
                    logs.Add($"[{type}] {condition}");
                }
            }

            var truckGo = new GameObject("TestKinematicTruck", typeof(Rigidbody), typeof(ArcadeVehicleController));
            Application.logMessageReceived += OnLog;
            try
            {
                var rb = truckGo.GetComponent<Rigidbody>();
                rb.isKinematic = true;
                var vehicle = truckGo.GetComponent<ArcadeVehicleController>();

                Vector3 targetPos = new Vector3(20.40f, 0.04f, 53.50f);
                Quaternion targetRot = Quaternion.Euler(0f, 90f, 0f);
                vehicle.Teleport(targetPos, targetRot);

                Assert.Less(Vector3.Distance(truckGo.transform.position, targetPos), 0.001f);
                Assert.IsEmpty(logs, "Teleport on kinematic Rigidbody must emit zero warnings/errors:\n" + string.Join("\n", logs));
                LogAssert.NoUnexpectedReceived();
            }
            finally
            {
                Application.logMessageReceived -= OnLog;
                UnityEngine.Object.DestroyImmediate(truckGo);
            }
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
