using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using FarmBeware.Core.Runtime;
using FarmBeware.Features.Quest;
using FarmBeware.Features.Vehicles;
using FeaturesAchievements;
using FeaturesCommon;
using FeaturesStoryline;
using FeaturesStoryline.Core;
using FeaturesStoryline.Cutscenes;
using FeaturesTime;
using FeaturesTime.Atmosphere;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace FarmBeware.PlayModeTests
{
    [TestFixture]
    public class OpeningNightDrivePlayModeTests
    {
        private static int _teardownSceneCounter;

        private readonly HashSet<GameObject> _preExistingDdolRoots = new HashSet<GameObject>();
        private readonly List<string> _unexpectedErrorLogs = new List<string>();
        private bool _capturingLogs;

        private struct EnvironmentSnapshot
        {
            public UnityEngine.Rendering.AmbientMode AmbientMode;
            public Color AmbientSky;
            public Color AmbientEquator;
            public Color AmbientGround;
            public Color AmbientLight;
            public bool Fog;
            public FogMode FogMode;
            public Color FogColor;
            public float FogStart;
            public float FogEnd;
            public float FogDensity;
            public Light DirLight;
            public Color DirColor;
            public float DirIntensity;
            public Quaternion DirRotation;
            public bool DirEnabled;
            public Rigidbody TruckRb;
            public bool TruckKinematic;
            public bool TruckUseGravity;
            public ArcadeVehicleController TruckVehicle;
            public bool TruckVehicleWasEnabled;
            public Light[] TruckSpotlights;
            public float[] SpotIntensities;
            public float[] SpotRanges;
            public float[] SpotAngles;
            public Quaternion[] SpotLocalRotations;
        }

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _preExistingDdolRoots.Clear();
            CaptureDdolRoots(_preExistingDdolRoots);
            EnsureAfterSceneLoadServicesReady();

            _unexpectedErrorLogs.Clear();
            _capturingLogs = true;
            Application.logMessageReceived += HandleLogMessage;

            Time.timeScale = 1f;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_capturingLogs)
            {
                Application.logMessageReceived -= HandleLogMessage;
                _capturingLogs = false;
            }

            Time.timeScale = 1f;

            if (ServiceLocator.TryResolve<IModalStackService>(out var modalStack) && modalStack != null)
            {
                modalStack.CloseAll();
            }

            if (OpeningCutsceneController.HasInstance &&
                OpeningCutsceneController.Instance != null &&
                OpeningCutsceneController.Instance.IsOpeningCutscenePlaying)
            {
                OpeningCutsceneController.Instance.SkipCurrentCutscene();
            }

            if (Night1CutsceneController.HasInstance &&
                Night1CutsceneController.Instance != null &&
                Night1CutsceneController.Instance.IsNight1CutscenePlaying)
            {
                Night1CutsceneController.Instance.SkipCurrentCutscene();
            }

            if (DayTransitionUI.HasInstance && DayTransitionUI.Instance != null && DayTransitionUI.Instance.IsPlayingTransition)
            {
                DayTransitionUI.Instance.CancelTransition();
            }

            UIModalHelper.ClearAllPauseLocks();
            UIModalHelper.ClearAllPauseMenuBlocks();
            UIModalHelper.IsSleepTransitionInProgress = false;
            UIModalHelper.IsSaveUIOpen = false;

            Scene emptyScene = SceneManager.CreateScene("NightDriveTest_Teardown_" + _teardownSceneCounter++);
            SceneManager.SetActiveScene(emptyScene);

            Scene mainScene = SceneManager.GetSceneByName(SceneNames.MainScene);
            if (mainScene.IsValid() && mainScene.isLoaded)
            {
                AsyncOperation unloadOp = SceneManager.UnloadSceneAsync(mainScene);
                if (unloadOp != null)
                {
                    while (!unloadOp.isDone)
                    {
                        yield return null;
                    }
                }
            }

            DestroyNewDdolRoots(_preExistingDdolRoots);
            _preExistingDdolRoots.Clear();

            yield return null;

            ServiceLocator.Reset();
            CanvasHelper.ClearCache();
            CameraCacheUtility.Invalidate();
            InvokeRuntimeStaticResets();
            Time.timeScale = 1f;
        }

        [UnityTest]
        public IEnumerator PlayMode_NightDriveVignette_FullInteractiveRun_HandsOffCleanlyToDay0()
        {
            yield return LoadMainSceneAndResetToDay0();

            EnvironmentSnapshot snap = CaptureEnvironmentSnapshot();
            OpeningCutsceneController ctrl = OpeningCutsceneController.Instance;
            Assert.IsNotNull(ctrl, "OpeningCutsceneController must exist in MainScene.");
            INarrativeFactBoard facts = ServiceLocator.Resolve<INarrativeFactBoard>();
            Assert.IsNotNull(facts);

            Time.timeScale = 0f;
            bool completed = false;
            ctrl.PlayOpeningCutscene(() => completed = true);

            OpeningNightDriveBeatModel model = ctrl.ActiveBeatModel;
            NightDriveTreadmillStage stage = ctrl.ActiveStage;
            NightDriveAudioController audioCtrl = ctrl.ActiveAudioController;
            Assert.IsNotNull(model);
            Assert.IsNotNull(stage);
            Assert.IsNotNull(audioCtrl);
            Assert.IsTrue(ctrl.IsOpeningCutscenePlaying);
            Assert.IsTrue(stage.IsStageActive);
            Assert.IsTrue(stage.IsCinemachineBrainEnabled);

            // 1. Wait through Beat 0 Cold Open roll into Beat 1 TypingPrimary (with Time.timeScale == 0f!)
            yield return WaitUntilReal(() => model.CurrentBeatIndex >= 1 && model.Phase == NightDrivePhase.TypingPrimary, 5f);
            Assert.AreEqual(1, model.CurrentBeatIndex);
            Assert.AreEqual(NightDrivePhase.TypingPrimary, model.Phase);

            // Live Beat 1 stage, UI gauge, and lighting/vehicle isolation checks
            OpeningVignetteOverlayUI overlay = UnityEngine.Object.FindFirstObjectByType<OpeningVignetteOverlayUI>();
            Assert.IsNotNull(overlay, "OpeningVignetteOverlayUI must exist during Beat 1.");
            Assert.AreEqual(0f, overlay.SkipFillAmount, 0.0001f);
            Assert.IsNotNull(overlay.SkipFillImage);
            Assert.IsNotNull(overlay.SkipFillImage.sprite);
            Assert.IsFalse(overlay.SkipFillImage.enabled);
            Assert.IsNotNull(overlay.ChoicePanelRoot);
            Assert.IsFalse(overlay.ChoicePanelRoot.activeSelf);

            Assert.IsTrue(snap.TruckVehicle == null || !snap.TruckVehicle.enabled, "ArcadeVehicleController must be suspended during stage.");
            DayNightLightingController dnlc = UnityEngine.Object.FindFirstObjectByType<DayNightLightingController>(FindObjectsInactive.Exclude);
            Assert.IsTrue(dnlc == null || dnlc.IsCutsceneAtmosphereOverridden, "DayNightLightingController override must be active during stage.");
            Assert.IsTrue(LightingAndAtmosphereDirector.Instance == null ||
                          LightingAndAtmosphereDirector.Instance.IsCutsceneAtmosphereOverridden,
                          "LightingAndAtmosphereDirector override must be active during stage.");
            Camera beat1Cam = CameraCacheUtility.Main;
            Assert.IsNotNull(beat1Cam);
            Assert.IsFalse(beat1Cam.orthographic, "Cutscene camera must remain perspective during Beat 1.");
            AssertNoStrayActiveGraphicsAtBeat1(overlay);

            // 2. Two-press Submit rule during Beat 1 typing: 1st completes voice, 2nd advances to Beat 2
            yield return WaitRealSeconds(0.15f);
            Assert.Less(model.PrimaryVisibleChars, model.PrimaryTotalChars);
            Assert.IsTrue(model.TrySubmit(), "1st Submit should finish Beat 1 text.");
            Assert.AreEqual(NightDrivePhase.WaitingAdvance, model.Phase);
            Assert.AreEqual(1, model.CurrentBeatIndex);

            yield return WaitRealSeconds(0.16f);
            Assert.IsTrue(model.TrySubmit(), "2nd Submit should advance to Beat 2.");
            Assert.AreEqual(2, model.CurrentBeatIndex);

            // 3. Step through Beats 2, 3, 4; verify Beat 4 reaches 'teeth' cue
            for (int beat = 2; beat <= 4; beat++)
            {
                yield return WaitRealSeconds(0.15f);
                Assert.IsTrue(model.TrySubmit(), $"1st Submit failed on Beat {beat}.");
                Assert.AreEqual(NightDrivePhase.WaitingAdvance, model.Phase);
                yield return WaitRealSeconds(0.15f);
                Assert.IsTrue(model.TrySubmit(), $"2nd Submit failed on Beat {beat}.");
            }

            Assert.IsTrue(model.HasTriggeredBeat4TeethCue, "Beat 4 'teeth' flicker/rumble cue must trigger before leaving Beat 4.");
            Assert.AreEqual(5, model.CurrentBeatIndex);
            Assert.IsTrue(model.UseCloseCabinCamera);

            // 4. Beat 5 MicroInteraction: complete prompt -> Select(1) -> Confirm -> Back (fact stays 0) -> Select(2) -> Confirm (fact == 3)
            yield return WaitRealSeconds(0.15f);
            Assert.IsTrue(model.TrySubmit(), "Beat 5 prompt Submit should open ChoiceSelect.");
            Assert.AreEqual(NightDrivePhase.ChoiceSelect, model.Phase);

            Assert.IsTrue(model.TrySelectChoiceIndex(1));
            yield return WaitRealSeconds(0.15f);
            Assert.IsTrue(model.TrySubmit());
            Assert.AreEqual(NightDrivePhase.ChoiceConfirm, model.Phase);
            Assert.AreEqual(0, facts.GetFact(NarrativeFactKey.IntroKeepsakeChoice));

            yield return WaitRealSeconds(0.15f);
            Assert.IsTrue(model.TryBack());
            Assert.AreEqual(NightDrivePhase.ChoiceSelect, model.Phase);
            Assert.AreEqual(0, facts.GetFact(NarrativeFactKey.IntroKeepsakeChoice));

            Assert.IsTrue(model.TrySelectChoiceIndex(2)); // TiedSeedTwine = 3
            yield return WaitRealSeconds(0.15f);
            Assert.IsTrue(model.TrySubmit());
            Assert.AreEqual(NightDrivePhase.ChoiceConfirm, model.Phase);

            yield return WaitRealSeconds(0.15f);
            Assert.IsTrue(model.TrySubmit());
            Assert.AreEqual(3, facts.GetFact(NarrativeFactKey.IntroKeepsakeChoice));
            Assert.AreEqual(6, model.CurrentBeatIndex);

            // 5. Beat 6 -> Bridge CrossfadeOut -> DrivingIn (real road motion) -> ParkedBeat7 -> EngineOffSilence (1.8s)
            yield return WaitRealSeconds(0.15f);
            Assert.IsTrue(model.TrySubmit()); // finish Beat 6 voices
            yield return WaitRealSeconds(0.15f);
            Assert.IsTrue(model.TrySubmit()); // advance to Beat 7 -> triggers OpeningTruckArrivalSequence
            Assert.AreEqual(7, model.CurrentBeatIndex);

            yield return WaitUntilReal(() =>
                ctrl.ActiveArrivalSequence != null &&
                ctrl.ActiveArrivalSequence.Phase == TruckArrivalPhase.DrivingIn, 3.0f);

            OpeningTruckArrivalSequence arrival = ctrl.ActiveArrivalSequence;
            Assert.IsFalse(stage.IsStageActive, "Treadmill stage must tear down once road arrival begins.");

            GameObject truck = GameObject.Find("OldFarmPickup_Truck");
            Assert.IsNotNull(truck);
            float minObservedX = float.MaxValue;
            float maxObservedX = float.MinValue;
            int motionFrames = 0;
            float driveDeadline = Time.realtimeSinceStartup + 8.0f;
            while (arrival.Phase == TruckArrivalPhase.DrivingIn && Time.realtimeSinceStartup < driveDeadline)
            {
                float tx = truck.transform.position.x;
                if (tx < minObservedX) minObservedX = tx;
                if (tx > maxObservedX) maxObservedX = tx;
                motionFrames++;
                yield return null;
            }

            Assert.AreEqual(TruckArrivalPhase.ParkedBeat7, arrival.Phase, "Arrival must reach ParkedBeat7 after smooth drive-in.");
            Assert.GreaterOrEqual(motionFrames, 4, "Truck arrival must animate across multiple frames rather than teleporting.");
            Assert.Less(minObservedX, 5.0f, $"Truck should begin near (-2.00, 0.04, 53.50); observed minX={minObservedX}.");
            Assert.Greater(maxObservedX - minObservedX, 5.0f, $"Truck should travel smoothly forward; minX={minObservedX}, maxX={maxObservedX}.");
            Assert.Less(Vector3.Distance(truck.transform.position, new Vector3(20.40f, 0.04f, 53.50f)), 0.25f);

            yield return WaitRealSeconds(0.15f);
            Assert.IsTrue(model.TrySubmit()); // finish Beat 7 voice
            yield return WaitRealSeconds(0.15f);
            Assert.IsTrue(model.TrySubmit()); // advance -> enters EngineOffSilence / SilenceHold

            // Wait through 1.8s silence + handoff completion while Time.timeScale == 0f
            yield return WaitUntilReal(() => completed, 5.0f);
            yield return null;

            Assert.IsFalse(arrival.IsActive, "Arrival sequence must be torn down after completion.");
            AssertCleanHandoffAndTeardown(ctrl, stage, audioCtrl, facts, snap, completed, expectedChoiceId: 3);
        }

        [UnityTest]
        public IEnumerator PlayMode_NightDriveVignette_HoldSkipMidBeat_IdempotentTeardownAndDefaultKeepsake()
        {
            yield return LoadMainSceneAndResetToDay0();

            EnvironmentSnapshot snap = CaptureEnvironmentSnapshot();
            OpeningCutsceneController ctrl = OpeningCutsceneController.Instance;
            Assert.IsNotNull(ctrl, "OpeningCutsceneController must exist in MainScene.");
            INarrativeFactBoard facts = ServiceLocator.Resolve<INarrativeFactBoard>();
            Assert.IsNotNull(facts);

            bool completed = false;
            ctrl.PlayOpeningCutscene(() => completed = true);

            OpeningNightDriveBeatModel model = ctrl.ActiveBeatModel;
            NightDriveTreadmillStage stage = ctrl.ActiveStage;
            NightDriveAudioController audioCtrl = ctrl.ActiveAudioController;

            yield return WaitUntilReal(() => model.CurrentBeatIndex >= 1 && model.Phase == NightDrivePhase.TypingPrimary, 5f);
            for (int beat = 1; beat <= 2; beat++)
            {
                yield return WaitRealSeconds(0.15f);
                model.TrySubmit();
                yield return WaitRealSeconds(0.15f);
                model.TrySubmit();
            }
            Assert.AreEqual(3, model.CurrentBeatIndex);

            // Hold Skip mid-Beat 3 before Beat 5
            ctrl.SkipCurrentCutscene();
            yield return null;
            yield return null;

            AssertCleanHandoffAndTeardown(ctrl, stage, audioCtrl, facts, snap, completed, expectedChoiceId: 1);
        }

        [UnityTest]
        public IEnumerator PlayMode_NightDriveVignette_SkipMidTruckArrivalDriveIn_IdempotentTeardownAndCleanRestore()
        {
            yield return LoadMainSceneAndResetToDay0();

            EnvironmentSnapshot snap = CaptureEnvironmentSnapshot();
            OpeningCutsceneController ctrl = OpeningCutsceneController.Instance;
            Assert.IsNotNull(ctrl, "OpeningCutsceneController must exist in MainScene.");
            INarrativeFactBoard facts = ServiceLocator.Resolve<INarrativeFactBoard>();
            Assert.IsNotNull(facts);

            bool completed = false;
            ctrl.PlayOpeningCutscene(() => completed = true);

            OpeningNightDriveBeatModel model = ctrl.ActiveBeatModel;
            NightDriveTreadmillStage stage = ctrl.ActiveStage;
            NightDriveAudioController audioCtrl = ctrl.ActiveAudioController;

            yield return WaitUntilReal(() => model.CurrentBeatIndex >= 1 && model.Phase == NightDrivePhase.TypingPrimary, 5f);
            for (int beat = 1; beat <= 4; beat++)
            {
                yield return WaitRealSeconds(0.15f);
                Assert.IsTrue(model.TrySubmit());
                yield return WaitRealSeconds(0.15f);
                Assert.IsTrue(model.TrySubmit());
            }

            // Beat 5: pick SubsoilSurveySlip (index 1 -> id 2)
            yield return WaitRealSeconds(0.15f);
            Assert.IsTrue(model.TrySubmit());
            Assert.IsTrue(model.TrySelectChoiceIndex(1));
            yield return WaitRealSeconds(0.15f);
            Assert.IsTrue(model.TrySubmit());
            yield return WaitRealSeconds(0.15f);
            Assert.IsTrue(model.TrySubmit());
            Assert.AreEqual(6, model.CurrentBeatIndex);

            // Beat 6 -> Bridge into DrivingIn
            yield return WaitRealSeconds(0.15f);
            Assert.IsTrue(model.TrySubmit());
            yield return WaitRealSeconds(0.15f);
            Assert.IsTrue(model.TrySubmit());

            yield return WaitUntilReal(() =>
                ctrl.ActiveArrivalSequence != null &&
                ctrl.ActiveArrivalSequence.Phase == TruckArrivalPhase.DrivingIn &&
                ctrl.ActiveArrivalSequence.DriveNormalizedTime >= 0.15f, 4.0f);

            GameObject truck = GameObject.Find("OldFarmPickup_Truck");
            Assert.IsNotNull(truck);
            Assert.Less(truck.transform.position.x, 18.0f, "Truck should still be driving in before Skip is pressed.");

            ctrl.SkipCurrentCutscene();
            yield return null;
            yield return null;

            Assert.IsFalse(ctrl.ActiveArrivalSequence.IsActive, "Arrival sequence must be inactive after mid-drive-in Skip.");
            AssertCleanHandoffAndTeardown(ctrl, stage, audioCtrl, facts, snap, completed, expectedChoiceId: 2);
        }

        private static IEnumerator LoadMainSceneAndResetToDay0()
        {
            AsyncOperation loadOp = SceneManager.LoadSceneAsync(SceneNames.MainScene, LoadSceneMode.Single);
            Assert.IsNotNull(loadOp, "MainScene must be loadable from Build Settings.");
            while (!loadOp.isDone)
            {
                yield return null;
            }

            for (int i = 0; i < 4; i++)
            {
                yield return null;
            }

            if (OpeningCutsceneController.HasInstance &&
                OpeningCutsceneController.Instance != null &&
                OpeningCutsceneController.Instance.IsOpeningCutscenePlaying)
            {
                OpeningCutsceneController.Instance.SkipCurrentCutscene();
                yield return null;
            }

            if (DayTransitionUI.HasInstance && DayTransitionUI.Instance != null && DayTransitionUI.Instance.IsPlayingTransition)
            {
                DayTransitionUI.Instance.CancelTransition();
            }

            if (StorylineManager.Instance != null)
            {
                StorylineManager.Instance.ResetStorylineState();
                StorylineManager.Instance.SyncDayProgress(0);
            }

            if (DayNightTimeManager.Instance != null)
            {
                DayNightTimeManager.Instance.SetDayAndTime(0, 16.0f, notifyEvents: false);
                DayNightTimeManager.Instance.SetPaused(true);
            }
            if (TimeManager.Instance != null)
            {
                TimeManager.Instance.SetTimeState(0, TimeManager.DayPhase.Day, false, notifyPhaseChanged: false, notifyDayChanged: false);
            }

            if (ServiceLocator.TryResolve<INarrativeFactBoard>(out var facts) && facts != null)
            {
                facts.SetFact(NarrativeFactKey.IntroCutsceneCompleted, 0);
                facts.SetFact(NarrativeFactKey.IntroKeepsakeChoice, 0);
                facts.SetFact(NarrativeFactKey.CurrentDay, 0);
            }

            yield return null;
        }

        private static EnvironmentSnapshot CaptureEnvironmentSnapshot()
        {
            var snap = new EnvironmentSnapshot
            {
                AmbientMode = RenderSettings.ambientMode,
                AmbientSky = RenderSettings.ambientSkyColor,
                AmbientEquator = RenderSettings.ambientEquatorColor,
                AmbientGround = RenderSettings.ambientGroundColor,
                AmbientLight = RenderSettings.ambientLight,
                Fog = RenderSettings.fog,
                FogMode = RenderSettings.fogMode,
                FogColor = RenderSettings.fogColor,
                FogStart = RenderSettings.fogStartDistance,
                FogEnd = RenderSettings.fogEndDistance,
                FogDensity = RenderSettings.fogDensity
            };

            Light[] lights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] != null && lights[i].type == LightType.Directional)
                {
                    snap.DirLight = lights[i];
                    snap.DirColor = lights[i].color;
                    snap.DirIntensity = lights[i].intensity;
                    snap.DirRotation = lights[i].transform.rotation;
                    snap.DirEnabled = lights[i].enabled;
                    break;
                }
            }

            GameObject truck = GameObject.Find("OldFarmPickup_Truck");
            if (truck != null && truck.TryGetComponent<Rigidbody>(out var rb))
            {
                snap.TruckRb = rb;
                snap.TruckKinematic = rb.isKinematic;
                snap.TruckUseGravity = rb.useGravity;
            }
            if (truck != null && truck.TryGetComponent<ArcadeVehicleController>(out var avc))
            {
                snap.TruckVehicle = avc;
                snap.TruckVehicleWasEnabled = avc.enabled;
            }
            if (truck != null)
            {
                Light[] truckLights = truck.GetComponentsInChildren<Light>(true);
                var spots = new List<Light>(4);
                for (int i = 0; i < truckLights.Length; i++)
                {
                    if (truckLights[i] != null && truckLights[i].type == LightType.Spot)
                    {
                        spots.Add(truckLights[i]);
                    }
                }
                snap.TruckSpotlights = spots.ToArray();
                snap.SpotIntensities = new float[snap.TruckSpotlights.Length];
                snap.SpotRanges = new float[snap.TruckSpotlights.Length];
                snap.SpotAngles = new float[snap.TruckSpotlights.Length];
                snap.SpotLocalRotations = new Quaternion[snap.TruckSpotlights.Length];
                for (int i = 0; i < snap.TruckSpotlights.Length; i++)
                {
                    Light s = snap.TruckSpotlights[i];
                    snap.SpotIntensities[i] = s.intensity;
                    snap.SpotRanges[i] = s.range;
                    snap.SpotAngles[i] = s.spotAngle;
                    snap.SpotLocalRotations[i] = s.transform.localRotation;
                }
            }

            return snap;
        }

        private void AssertCleanHandoffAndTeardown(
            OpeningCutsceneController ctrl,
            NightDriveTreadmillStage stage,
            NightDriveAudioController audioCtrl,
            INarrativeFactBoard facts,
            EnvironmentSnapshot snap,
            bool completed,
            int expectedChoiceId)
        {
            Assert.IsTrue(completed, "Cutscene onComplete callback must fire cleanly.");

            FieldInfo playingField = typeof(OpeningCutsceneController).GetField("_isCutscenePlaying", BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(playingField);
            Assert.IsFalse((bool)playingField.GetValue(ctrl), "_isCutscenePlaying must be false after handoff.");
            Assert.IsFalse(ctrl.IsOpeningCutscenePlaying, "IsOpeningCutscenePlaying must be false.");
            Assert.AreEqual(expectedChoiceId, facts.GetFact(NarrativeFactKey.IntroKeepsakeChoice));
            Assert.AreEqual(1, facts.GetFact(NarrativeFactKey.IntroCutsceneCompleted));

            Assert.IsFalse(stage.IsStageActive, "NightDriveTreadmillStage must be torn down.");
            Assert.IsTrue(stage.StageRoot == null || !stage.StageRoot.activeSelf, "_CUTSCENE_NIGHT_DRIVE_STAGE must be inactive.");
            Assert.IsFalse(stage.IsCinemachineBrainEnabled, "CinemachineBrain must be disabled after handoff.");

            Camera mainCam = CameraCacheUtility.Main;
            Assert.IsNotNull(mainCam);
            Assert.IsTrue(mainCam.orthographic, "Gameplay camera must return to orthographic mode.");

            // RenderSettings & Directional Light 100% restored
            Assert.AreEqual(snap.AmbientMode, RenderSettings.ambientMode);
            AssertColorClose(snap.AmbientSky, RenderSettings.ambientSkyColor, "AmbientSkyColor");
            AssertColorClose(snap.AmbientEquator, RenderSettings.ambientEquatorColor, "AmbientEquatorColor");
            AssertColorClose(snap.AmbientGround, RenderSettings.ambientGroundColor, "AmbientGroundColor");
            AssertColorClose(snap.AmbientLight, RenderSettings.ambientLight, "AmbientLight");
            Assert.AreEqual(snap.Fog, RenderSettings.fog);
            Assert.AreEqual(snap.FogMode, RenderSettings.fogMode);
            AssertColorClose(snap.FogColor, RenderSettings.fogColor, "FogColor");
            Assert.AreEqual(snap.FogStart, RenderSettings.fogStartDistance, 0.01f);
            Assert.AreEqual(snap.FogEnd, RenderSettings.fogEndDistance, 0.01f);
            Assert.AreEqual(snap.FogDensity, RenderSettings.fogDensity, 0.001f);

            if (snap.DirLight != null)
            {
                AssertColorClose(snap.DirColor, snap.DirLight.color, "DirectionalLight.color");
                Assert.AreEqual(snap.DirIntensity, snap.DirLight.intensity, 0.005f);
                Assert.AreEqual(snap.DirEnabled, snap.DirLight.enabled);
                Assert.Less(Quaternion.Angle(snap.DirRotation, snap.DirLight.transform.rotation), 0.1f);
            }

            // Truck parked & dismounted, physics restored
            GameObject truck = GameObject.Find("OldFarmPickup_Truck");
            if (truck != null)
            {
                Vector3 expectedTruckPos = new Vector3(20.40f, 0.04f, 53.50f);
                Assert.Less(Vector3.Distance(truck.transform.position, expectedTruckPos), 0.25f,
                    $"Truck position {truck.transform.position} drifted from {expectedTruckPos}.");
                if (truck.TryGetComponent<IVehicleActor>(out var vehicle))
                {
                    Assert.IsFalse(vehicle.IsDriverOccupied, "Player must be dismounted from pickup truck.");
                }
                if (snap.TruckRb != null)
                {
                    Assert.AreEqual(snap.TruckKinematic, snap.TruckRb.isKinematic, "Truck Rigidbody.isKinematic must be restored.");
                    Assert.AreEqual(snap.TruckUseGravity, snap.TruckRb.useGravity, "Truck Rigidbody.useGravity must be restored.");
                }
                if (snap.TruckVehicle != null)
                {
                    Assert.AreEqual(snap.TruckVehicleWasEnabled, snap.TruckVehicle.enabled, "ArcadeVehicleController.enabled must be restored.");
                }
                if (snap.TruckSpotlights != null)
                {
                    for (int i = 0; i < snap.TruckSpotlights.Length; i++)
                    {
                        Light s = snap.TruckSpotlights[i];
                        if (s == null) continue;
                        Assert.AreEqual(snap.SpotIntensities[i], s.intensity, 0.02f, $"Spotlight {s.name} intensity mismatch");
                        Assert.AreEqual(snap.SpotRanges[i], s.range, 0.02f, $"Spotlight {s.name} range mismatch");
                        Assert.AreEqual(snap.SpotAngles[i], s.spotAngle, 0.02f, $"Spotlight {s.name} spotAngle mismatch");
                        Assert.Less(Quaternion.Angle(snap.SpotLocalRotations[i], s.transform.localRotation), 0.1f, $"Spotlight {s.name} rotation mismatch");
                    }
                }
            }

            DayNightLightingController dnlc = UnityEngine.Object.FindFirstObjectByType<DayNightLightingController>(FindObjectsInactive.Exclude);
            Assert.IsTrue(dnlc == null || !dnlc.IsCutsceneAtmosphereOverridden, "DayNightLightingController override must be cleared after handoff.");
            Assert.IsTrue(LightingAndAtmosphereDirector.Instance == null ||
                          !LightingAndAtmosphereDirector.Instance.IsCutsceneAtmosphereOverridden,
                          "LightingAndAtmosphereDirector override must be cleared after handoff.");

            // Player outside gate
            GameObject player = GameObject.FindWithTag("Player");
            if (player != null)
            {
                Vector3 expectedGatePos = new Vector3(20.40f, 0.04f, 52.00f);
                Assert.Less(Vector3.Distance(player.transform.position, expectedGatePos), 0.50f,
                    $"Player position {player.transform.position} expected near {expectedGatePos}.");
            }

            // Input lock released & FadeManager non-blocking
            Assert.IsFalse(UIModalHelper.HasPauseLock("OpeningCutscene"), "OpeningCutscene pause lock must be released.");
            if (ServiceLocator.TryResolve<IFadeService>(out var fadeSvc) && fadeSvc is FadeManager fm && fm != null)
            {
                FieldInfo fadeImgField = typeof(FadeManager).GetField("fadeImage", BindingFlags.NonPublic | BindingFlags.Instance);
                Image fadeImg = fadeImgField != null ? fadeImgField.GetValue(fm) as Image : null;
                if (fadeImg != null)
                {
                    Assert.LessOrEqual(fadeImg.color.a, 0.01f, "FadeManager alpha must be 0.");
                    Assert.IsFalse(fadeImg.raycastTarget, "FadeManager raycastTarget must be false.");
                }
            }

            // All Night-Drive AudioSources stopped cleanly
            Assert.IsTrue(audioCtrl == null || audioCtrl.AreAllSourcesStopped, "All NightDriveAudioController sources must stop cleanly on completion.");

            Assert.IsEmpty(_unexpectedErrorLogs, "Unexpected errors during NightDrive PlayMode test:\n" + string.Join("\n", _unexpectedErrorLogs));
        }

        private static void AssertNoStrayActiveGraphicsAtBeat1(OpeningVignetteOverlayUI overlay)
        {
            Graphic[] graphics = UnityEngine.Object.FindObjectsByType<Graphic>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            Transform overlayTr = overlay != null && overlay.OverlayRoot != null ? overlay.OverlayRoot.transform : null;
            var stray = new List<string>();

            for (int i = 0; i < graphics.Length; i++)
            {
                Graphic g = graphics[i];
                if (g == null || !g.enabled || g.color.a < 0.02f) continue;
                if (overlayTr != null && g.transform.IsChildOf(overlayTr)) continue;

                Canvas parentCanvas = g.canvas;
                if (parentCanvas != null && (!parentCanvas.enabled || !parentCanvas.gameObject.activeInHierarchy)) continue;
                if (g.TryGetComponent<CanvasGroup>(out var selfCg) && selfCg.alpha < 0.02f) continue;

                bool ancestorGroupHidden = false;
                Transform cursor = g.transform.parent;
                while (cursor != null)
                {
                    if (cursor.TryGetComponent<CanvasGroup>(out var cg) && cg.alpha < 0.02f)
                    {
                        ancestorGroupHidden = true;
                        break;
                    }
                    cursor = cursor.parent;
                }
                if (ancestorGroupHidden) continue;

                RectTransform rt = g.rectTransform;
                string path = g.name;
                Transform p = g.transform.parent;
                while (p != null) { path = p.name + "/" + path; p = p.parent; }
                stray.Add($"{path} ({g.GetType().Name}) col=({g.color.r:F2},{g.color.g:F2},{g.color.b:F2},{g.color.a:F2}) anc=({rt.anchorMin}->{rt.anchorMax}) pos={rt.anchoredPosition} sz={rt.sizeDelta}");
            }

            Assert.IsEmpty(stray, "Unexpected visible graphics active during Beat 1:\n" + string.Join("\n", stray));
        }

        private static void AssertColorClose(Color expected, Color actual, string label)
        {
            Assert.AreEqual(expected.r, actual.r, 0.01f, $"{label}.r mismatch");
            Assert.AreEqual(expected.g, actual.g, 0.01f, $"{label}.g mismatch");
            Assert.AreEqual(expected.b, actual.b, 0.01f, $"{label}.b mismatch");
            Assert.AreEqual(expected.a, actual.a, 0.01f, $"{label}.a mismatch");
        }

        private static IEnumerator WaitRealSeconds(float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end)
            {
                yield return null;
            }
        }

        private static IEnumerator WaitUntilReal(Func<bool> predicate, float timeoutSeconds)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!predicate() && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }
            Assert.IsTrue(predicate(), $"Timed out after {timeoutSeconds}s waiting for condition.");
        }

        private void HandleLogMessage(string condition, string stackTrace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Assert || type == LogType.Exception)
            {
                _unexpectedErrorLogs.Add($"[{type}] {condition}");
            }
        }

        private static void EnsureAfterSceneLoadServicesReady()
        {
            const BindingFlags staticFlags = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;

            if (ServiceLocator.Resolve<INarrativeObjectiveService>() == null)
            {
                QuestManager[] existingQuests = UnityEngine.Object.FindObjectsByType<QuestManager>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                for (int i = 0; i < existingQuests.Length; i++)
                {
                    if (existingQuests[i] != null) UnityEngine.Object.DestroyImmediate(existingQuests[i].gameObject);
                }
                typeof(QuestManager).GetMethod("ResetStaticState", staticFlags)?.Invoke(null, null);
                typeof(QuestManager).GetMethod("AutoBootstrap", staticFlags)?.Invoke(null, null);
            }

            if (ServiceLocator.Resolve<IAchievementService>() == null)
            {
                AchievementManager[] existingAch = UnityEngine.Object.FindObjectsByType<AchievementManager>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                for (int i = 0; i < existingAch.Length; i++)
                {
                    if (existingAch[i] != null) UnityEngine.Object.DestroyImmediate(existingAch[i].gameObject);
                }
                typeof(AchievementManager).GetMethod("ResetStaticState", staticFlags)?.Invoke(null, null);
                typeof(AchievementManager).GetMethod("AutoBootstrap", staticFlags)?.Invoke(null, null);
            }

            if (ServiceLocator.Resolve<INarrativeFactBoard>() == null || ServiceLocator.Resolve<IStorylineService>() == null)
            {
                StorylineManager[] existingStory = UnityEngine.Object.FindObjectsByType<StorylineManager>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                for (int i = 0; i < existingStory.Length; i++)
                {
                    if (existingStory[i] != null) UnityEngine.Object.DestroyImmediate(existingStory[i].gameObject);
                }
                typeof(StorylineManager).GetMethod("ResetStaticState", staticFlags)?.Invoke(null, null);
                typeof(StorylineManager).GetMethod("AutoBootstrap", staticFlags)?.Invoke(null, null);
            }
        }

        private static void CaptureDdolRoots(HashSet<GameObject> target)
        {
            var probe = new GameObject("NightDriveTest_DdolProbe");
            UnityEngine.Object.DontDestroyOnLoad(probe);
            Scene ddolScene = probe.scene;
            UnityEngine.Object.DestroyImmediate(probe);

            if (!ddolScene.IsValid() || !ddolScene.isLoaded) return;

            GameObject[] roots = ddolScene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i] != null) target.Add(roots[i]);
            }
        }

        private static void DestroyNewDdolRoots(HashSet<GameObject> preExisting)
        {
            var probe = new GameObject("NightDriveTest_DdolProbe");
            UnityEngine.Object.DontDestroyOnLoad(probe);
            Scene ddolScene = probe.scene;
            UnityEngine.Object.DestroyImmediate(probe);

            if (!ddolScene.IsValid() || !ddolScene.isLoaded) return;

            GameObject[] roots = ddolScene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                GameObject root = roots[i];
                if (root == null || preExisting.Contains(root) || IsTestRunnerObject(root)) continue;
                UnityEngine.Object.Destroy(root);
            }
        }

        private static bool IsTestRunnerObject(GameObject root)
        {
            if (root.name.IndexOf("tests runner", StringComparison.OrdinalIgnoreCase) >= 0) return true;

            MonoBehaviour[] components = root.GetComponentsInChildren<MonoBehaviour>(true);
            for (int i = 0; i < components.Length; i++)
            {
                if (components[i] == null) continue;
                string typeName = components[i].GetType().Name;
                if (typeName.IndexOf("PlaymodeTestsController", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    typeName.IndexOf("TestRunner", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }
            return false;
        }

        private static void InvokeRuntimeStaticResets()
        {
            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int a = 0; a < assemblies.Length; a++)
            {
                string asmName = assemblies[a].GetName().Name;
                if (!asmName.StartsWith("FarmBeware.", StringComparison.Ordinal) ||
                    asmName.Contains("Tests") ||
                    asmName.Contains("Editor"))
                {
                    continue;
                }

                Type[] types = assemblies[a].GetTypes();
                for (int t = 0; t < types.Length; t++)
                {
                    const BindingFlags flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
                    MethodInfo resetA = types[t].GetMethod("ResetStaticState", flags, null, Type.EmptyTypes, null);
                    if (resetA != null) resetA.Invoke(null, null);
                    MethodInfo resetB = types[t].GetMethod("ResetStatics", flags, null, Type.EmptyTypes, null);
                    if (resetB != null) resetB.Invoke(null, null);
                }
            }
        }
    }
}
