using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Playables;
using FarmBeware.Core.Runtime;
using FeaturesCommon;
using FeaturesStoryline.Core;

namespace FeaturesStoryline.Cutscenes
{
    /// <summary>
    /// Thin MonoBehaviour Adapter orchestrating the Day 0 Interactive Night-Drive Vignette.
    /// Delegates beat state to <see cref="OpeningNightDriveBeatModel"/>, 3D modulo road stage
    /// to <see cref="NightDriveTreadmillStage"/>, overlay presentation to <see cref="OpeningVignetteOverlayUI"/>,
    /// and camera/HUD/lock teardown to <see cref="CutsceneCameraAndHudGuard"/>.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayableDirector))]
    public class OpeningCutsceneController : CutsceneDirectorBase, ICutsceneService
    {
        private static OpeningCutsceneController _instance;
        private static int _lastSearchedSceneHandle = -1;
        private static bool _isQuitting = false;

        public static bool HasInstance
        {
            get
            {
                if (_instance != null) return true;
                int activeHandle = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
                if (_lastSearchedSceneHandle != activeHandle)
                {
                    _lastSearchedSceneHandle = activeHandle;
                    _instance = FindFirstObjectByType<OpeningCutsceneController>(FindObjectsInactive.Include);
                }
                return _instance != null;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _instance = null;
            _lastSearchedSceneHandle = -1;
            _isQuitting = false;
        }

        public static OpeningCutsceneController Instance
        {
            get
            {
                if (!Application.isPlaying) _isQuitting = false;
                if (_instance == null)
                {
                    _instance = FindFirstObjectByType<OpeningCutsceneController>(FindObjectsInactive.Include);
                    if (_instance == null && Application.isPlaying && !_isQuitting)
                    {
                        var activeScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
                        if (activeScene.isLoaded && activeScene.name != "MainMenuScene")
                        {
                            var systems = GameObject.Find("_SYSTEMS");
                            var go = new GameObject("OpeningCutsceneController");
                            if (systems != null) go.transform.SetParent(systems.transform, false);
                            _instance = go.AddComponent<OpeningCutsceneController>();
                        }
                    }
                }
                return _instance;
            }
            private set => _instance = value;
        }

        [Header("Legacy Timeline References (Preserved)")]
        [SerializeField] private PlayableDirector playableDirector;
        [SerializeField] private PlayableAsset openingTimelineAsset;

        [Header("UI Canvas")]
        [SerializeField] private Canvas targetCanvas;
        public Canvas TargetCanvas { get => targetCanvas; set => targetCanvas = value; }

        [Header("Spawn Position (Outside Gate)")]
        [SerializeField] private Vector3 gateArrivalPosition = new Vector3(20.40f, 0.04f, 52.00f);
        [SerializeField] private Vector3 gateArrivalRotationEuler = new Vector3(0f, 180f, 0f);

        [Header("Vehicle Arrival Path")]
        [SerializeField] private Vector3 vehicleRoadStartPosition = new Vector3(-2.00f, 0.04f, 53.50f);
        [SerializeField] private Vector3 vehicleGateStopPosition = new Vector3(20.40f, 0.04f, 53.50f);
        [SerializeField] private Vector3 vehicleRoadRotationEuler = new Vector3(0f, 90f, 0f);

        [Header("Audio")]
        [SerializeField] private AudioSource audioSource;

        private readonly CutsceneCameraAndHudGuard _guard = new CutsceneCameraAndHudGuard();
        private readonly OpeningNightDriveBeatModel _beatModel = new OpeningNightDriveBeatModel();
        private CachedServiceRef<NightDriveTreadmillStage> _stageRef;
        private CachedServiceRef<OpeningVignetteOverlayUI> _overlayRef;
        private CachedServiceRef<NightDriveAudioController> _audioRef;
        private CachedServiceRef<OpeningTruckArrivalSequence> _arrivalRef;
        private CachedServiceRef<Night1CutsceneController> _night1Ref;

        private Night1CutsceneController ResolveNight1Controller(bool allowSceneSearch)
        {
            Night1CutsceneController r = _night1Ref.Resolve();
            if (r != null || (!allowSceneSearch && !Night1CutsceneController.HasInstance)) return r;
            return _night1Ref.ResolveOrFallback(() => FindFirstObjectByType<Night1CutsceneController>(FindObjectsInactive.Include));
        }

        private float _skipHoldTimer = 0f;
        private bool _isCutscenePlaying = false;
        private NightDrivePhase _lastObservedPhase = NightDrivePhase.Inactive;
        private int _lastObservedChoiceIndex = -1;
        private Action _onCompleteCallback;

        public OpeningNightDriveBeatModel ActiveBeatModel => _beatModel;
        public NightDriveTreadmillStage ActiveStage => _stageRef.Resolve();
        public NightDriveAudioController ActiveAudioController => _audioRef.Resolve();
        public OpeningTruckArrivalSequence ActiveArrivalSequence => _arrivalRef.Resolve();

        public bool IsOpeningCutscenePlaying => _isCutscenePlaying;
        public bool IsBossFocusActive => _guard.IsBossFocusActive();
        public bool IsCutscenePlaying
        {
            get
            {
                if (_isCutscenePlaying) return true;
                Night1CutsceneController night1 = ResolveNight1Controller(allowSceneSearch: false);
                if (night1 != null && night1.IsNight1CutscenePlaying) return true;
                return CutsceneCameraAndHudGuard.IsMilestoneCutscenePlaying();
            }
        }

        public event Action OnCutsceneStarted;
        public event Action OnCutsceneEnded;

        public void NotifyCutsceneStarted() => OnCutsceneStarted?.Invoke();
        public void NotifyCutsceneEnded() => OnCutsceneEnded?.Invoke();

        protected override void Awake()
        {
            base.Awake();
            _isQuitting = false;
            if (_instance != null && _instance != this) { Destroy(gameObject); return; }
            _instance = this;
            ServiceLocator.Register<ICutsceneService>(this);

            if (playableDirector == null) TryGetComponent(out playableDirector);
            if (playableDirector != null) playableDirector.playOnAwake = false;
            audioSource = CutsceneCameraAndHudGuard.Ensure2DAudioSource(gameObject, audioSource);
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            _isQuitting = false;
            if (_instance == null || _instance == this)
            {
                _instance = this;
                ServiceLocator.Register<ICutsceneService>(this);
            }
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            UnwireOverlayCallbacks();
            NightDriveAudioController audioCtrl = _audioRef.Resolve();
            if (audioCtrl != null) audioCtrl.StopImmediate(restoreDayNightAmbience: true);
            OpeningTruckArrivalSequence arrival = _arrivalRef.Resolve();
            if (arrival != null && arrival.IsActive) arrival.TeardownArrival();
            _stageRef.Clear(); _overlayRef.Clear(); _audioRef.Clear(); _arrivalRef.Clear(); _night1Ref.Clear();
            _guard.ClearCaches();
        }

        protected override void ForceTeardownIfActive()
        {
            if (!_isCutscenePlaying) return;
            _isCutscenePlaying = false;
            _skipHoldTimer = 0f;
            _guard.State.SkipHoldTimer = 0f;
            NightDriveAudioController audioCtrl = ResolveAudio(allowCreate: false);
            if (audioCtrl != null) audioCtrl.StopImmediate(restoreDayNightAmbience: true);
            if (audioSource != null && audioSource.isPlaying) audioSource.Stop();
            _beatModel.ResetToInactive();

            TeardownPresentationAndStage(cleanupGateActors: false);
            _guard.ExecuteIdempotentTeardown(
                forceWhenInactive: true,
                cleanupActors: () => _guard.CleanupMainCameraAnimator(),
                releaseLocks: () => ReleaseCutsceneRuntimeLocks("OpeningCutscene"),
                restoreClipPlanes: true,
                clearSubtitle: false,
                explicitCanvas: targetCanvas,
                enforceDay0Suppression: true,
                fallbackGlobalFind: false,
                allowSceneSearch: false);

            EnsureFadeCleared();
            OnCutsceneEnded?.Invoke();
            Action cb = _onCompleteCallback;
            _onCompleteCallback = null;
            cb?.Invoke();
        }

        private void OnApplicationQuit() => _isQuitting = true;

        private void OnDestroy()
        {
            UnwireOverlayCallbacks();
            _guard.CleanupMainCameraAnimator();
            if (!_isQuitting)
            {
                IPlayerContext player = _guard.ResolveValidPlayerContext(_isQuitting, gameObject.scene.isLoaded);
                if (player != null) player.RemoveInputLock("OpeningCutscene");
            }
            _stageRef.Clear(); _overlayRef.Clear(); _audioRef.Clear(); _arrivalRef.Clear(); _night1Ref.Clear();
            _guard.ClearCaches();

            if (_instance == this)
            {
                if (ServiceLocator.TryResolve<ICutsceneService>(out var reg) && ReferenceEquals(reg, this))
                {
                    ServiceLocator.Unregister<ICutsceneService>();
                }
                _instance = null;
            }
        }

        private void Update()
        {
            if (!_isCutscenePlaying) return;
            _guard.DismissActiveDialogueIfOpen();

            bool isPauseLocked = UIModalHelper.HasPauseLock("PauseMenu");
            float rawDt = GetCutsceneDeltaTime();
            float dt = rawDt > 0.1f ? 0.1f : rawDt;

            OpeningVignetteOverlayUI overlay = ResolveOverlay();
            NightDriveTreadmillStage stage = ResolveStage();
            NightDriveAudioController audioCtrl = ResolveAudio(allowCreate: false);

            bool escPressed = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
            bool holdSkip = (Keyboard.current != null && Keyboard.current.tabKey.isPressed) ||
                            (Gamepad.current != null && Gamepad.current.startButton.isPressed);

            SkipHoldEvalResult skipEval = _guard.State.EvaluateSkipHold(dt, skipHoldThreshold, escPressed, holdSkip, isPauseLocked);
            _skipHoldTimer = _guard.State.SkipHoldTimer;
            if (skipEval.ShouldUpdateGauge && overlay != null) overlay.UpdateSkipProgress(skipEval.Progress);
            if (skipEval.Triggered) { SkipCurrentCutscene(); return; }
            if (isPauseLocked) return;

            OpeningTruckArrivalSequence arrival = ResolveArrival(allowCreate: false);
            bool holdingForDriveIn = arrival != null && arrival.IsHoldingBeat7;

            if (overlay != null)
            {
                overlay.PollInputGlyphs();
                if (!holdingForDriveIn) overlay.PollGameplayInputs(_beatModel);
            }

            if (_beatModel.CurrentBeatIndex == 7)
            {
                if (arrival == null) arrival = ResolveArrival(allowCreate: true);
                if (arrival != null && arrival.Phase == TruckArrivalPhase.Inactive)
                {
                    GameObject pObj = CutsceneCameraAndHudGuard.ResolvePlayerGameObject(
                        _guard.ResolveValidPlayerContext(_isQuitting, gameObject.scene.isLoaded));
                    arrival.BeginArrival(stage, overlay, targetCanvas, pObj,
                        vehicleRoadStartPosition, vehicleGateStopPosition, vehicleRoadRotationEuler);
                    holdingForDriveIn = arrival.IsHoldingBeat7;
                }
            }

            if (holdingForDriveIn)
            {
                arrival.TickArrival(dt, audioCtrl);
                return;
            }

            _beatModel.Tick(dt, isPauseMenuLocked: false);

            NightDrivePhase phase = _beatModel.Phase;
            bool sideVisible = (phase == NightDrivePhase.TypingSideQuote || phase == NightDrivePhase.WaitingAdvance) &&
                               !string.IsNullOrEmpty(_beatModel.CurrentBeat.SideQuoteText);

            if (audioCtrl != null)
            {
                DispatchBeatAndChoiceAudioCues(audioCtrl, phase);
                if (_beatModel.ConsumeBeat4TeethCuePending())
                {
                    audioCtrl.PlayGroundRumble();
                    if (stage != null) stage.TriggerHeadlightFlicker();
                }
                if (arrival == null || !arrival.IsActive)
                {
                    audioCtrl.TickAudio(_beatModel.CurrentBeatIndex, phase, _beatModel.CurrentSpeedMps, _beatModel.UseCloseCabinCamera, sideVisible, dt);
                }
            }
            else if (_beatModel.ConsumeBeat4TeethCuePending() && stage != null)
            {
                stage.TriggerHeadlightFlicker();
            }

            if (arrival != null && arrival.IsActive)
            {
                if (phase == NightDrivePhase.ArrivalDeceleration)
                {
                    _beatModel.EnterEngineOffSilenceImmediate();
                    arrival.EnterSilenceHold(overlay, audioCtrl);
                }
                arrival.TickArrival(dt, audioCtrl);
            }
            else if (stage != null && stage.IsStageActive)
            {
                stage.TickStage(_beatModel.WrappedScrollPhase, _beatModel.CurrentSpeedMps, _beatModel.UseCloseCabinCamera, dt, _beatModel.CurrentBeatIndex);
            }

            if (overlay != null && (arrival == null || arrival.Phase != TruckArrivalPhase.SilenceHold))
            {
                overlay.SyncFromModel();
                overlay.TickVisualPulse(dt);
            }
            if (_beatModel.Phase == NightDrivePhase.Completed) CompleteCutscene(isSkipped: false);
        }

        public void PlayCutscene(CutsceneId cutsceneId, Action onComplete = null) =>
            CutsceneCameraAndHudGuard.DispatchCutscene(cutsceneId, onComplete, PlayOpeningCutscene, PlayNight1Cutscene);

        public void PlayNight1Cutscene(Action onComplete = null)
        {
            Night1CutsceneController night1 = ResolveNight1Controller(allowSceneSearch: true);
            if (night1 != null) night1.PlayNight1Cutscene(onComplete);
            else onComplete?.Invoke();
        }

        public void PlayOpeningCutscene(Action onComplete = null)
        {
            if (_isCutscenePlaying) return;
            if (!Application.isPlaying) { onComplete?.Invoke(); return; }

            string activeSceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            if (activeSceneName != "MainScene" && activeSceneName != "StagingScene") { onComplete?.Invoke(); return; }

            if (ServiceLocator.TryResolve<INarrativeFactBoard>(out var facts) &&
                facts != null && facts.GetFact(NarrativeFactKey.IntroCutsceneCompleted) == 1)
            {
                onComplete?.Invoke();
                return;
            }
            if (_guard.ResolveCurrentDay() >= 1) { onComplete?.Invoke(); return; }
            if (_guard.State.IsActive) _guard.State.BeginIdempotentExit(false);

            _onCompleteCallback = onComplete;
            _guard.State.TryBeginSession("OpeningCutscene");
            _isCutscenePlaying = true; // Must precede EnterVehicle so DrivingHUD stays suppressed
            _skipHoldTimer = 0f;

            OpeningTruckArrivalSequence prevArrival = ResolveArrival(allowCreate: false);
            if (prevArrival != null && prevArrival.IsActive) prevArrival.TeardownArrival();

            _guard.DismissActiveDialogueIfOpen();
            OnCutsceneStarted?.Invoke();
            SetGameplayHUDVisible(false);

            IPlayerContext playerCtx = _guard.ResolveValidPlayerContext(_isQuitting, gameObject.scene.isLoaded);
            GameObject playerObj = CutsceneCameraAndHudGuard.ResolvePlayerGameObject(playerCtx);
            NightDriveTreadmillStage.PurgePlayerDay0Inventory(playerObj);

            AcquireCutsceneRuntimeLocks("OpeningCutscene", playerObj);
            _guard.State.MarkLockAcquired();
            _guard.EnterCinematicCamera(40.0f, 0.2f, 120.0f);
            SetGameplayHUDVisible(false);

            _beatModel.Begin(factBoard: ResolveFactBoard());
            _lastObservedPhase = _beatModel.Phase;
            _lastObservedChoiceIndex = _beatModel.SelectedChoiceIndex;

            NightDriveTreadmillStage stage = ResolveStage();
            if (stage != null) stage.BeginStage(playerObj);

            NightDriveAudioController audioCtrl = ResolveAudio(allowCreate: true);
            if (audioCtrl != null) audioCtrl.BeginAudio();

            OpeningVignetteOverlayUI overlay = ResolveOverlay();
            if (overlay != null)
            {
                WireOverlayCallbacks(overlay);
                overlay.BindModel(_beatModel, targetCanvas);
                overlay.Show(targetCanvas);
                overlay.SyncFromModel();
            }
        }

        public void SkipCurrentCutscene()
        {
            UIModalHelper.LastFrameUIPanelClosed = Time.frameCount;
            if (!_isCutscenePlaying)
            {
                Night1CutsceneController night1 = ResolveNight1Controller(false);
                if (night1 != null && night1.IsNight1CutscenePlaying) night1.SkipCurrentCutscene();
                else CutsceneCameraAndHudGuard.TrySkipMilestoneCutscene();
                return;
            }

            _beatModel.MarkSkipped();
            if (playableDirector != null) { playableDirector.Stop(); playableDirector.time = 0; }
            CompleteCutscene(isSkipped: true);
        }

        public void SetGameplayHUDVisible(bool visible) =>
            _guard.SetGameplayHudVisible(visible, explicitCanvas: targetCanvas, enforceDay0Suppression: true, fallbackGlobalFind: false);

        public void RevealGameplayHUD() => SetGameplayHUDVisible(true);

        private void CompleteCutscene(bool isSkipped = false)
        {
            _isCutscenePlaying = false;
            _skipHoldTimer = 0f;
            _guard.State.SkipHoldTimer = 0f;

            _guard.ExecuteIdempotentTeardown(
                forceWhenInactive: true,
                cleanupActors: () =>
                {
                    TeardownPresentationAndStage(cleanupGateActors: true);
                    _guard.CleanupMainCameraAnimator();
                },
                releaseLocks: () => ReleaseCutsceneRuntimeLocks("OpeningCutscene"),
                restoreClipPlanes: true,
                clearSubtitle: false,
                explicitCanvas: targetCanvas,
                enforceDay0Suppression: true,
                fallbackGlobalFind: false);

            EnsureFadeCleared();
            _beatModel.EnsureFactCommitted(ResolveFactBoard(), isSkipped);
            _guard.RecordStoryBeatAndFacts(NarrativeFactKey.IntroCutsceneCompleted, 1, "PROLOGUE");

            NightDriveAudioController audioCtrl = ResolveAudio(allowCreate: false);
            if (audioCtrl != null) audioCtrl.CompleteAndCrossfadeToDayNight(isSkipped);
            if (audioSource != null && audioSource.isPlaying) audioSource.Stop();

            OnCutsceneEnded?.Invoke();
            Action cb = _onCompleteCallback;
            _onCompleteCallback = null;
            cb?.Invoke();
        }

        private void TeardownPresentationAndStage(bool cleanupGateActors)
        {
            UnwireOverlayCallbacks();
            OpeningVignetteOverlayUI overlay = ResolveOverlay(allowCreate: false);
            if (overlay != null) overlay.Hide();

            OpeningTruckArrivalSequence arrival = ResolveArrival(allowCreate: false);
            if (arrival != null) arrival.TeardownArrival();

            NightDriveTreadmillStage stage = ResolveStage(allowCreate: false);
            if (stage != null) stage.TeardownStage();

            if (cleanupGateActors)
            {
                NightDriveTreadmillStage.ParkTruckAndDismount(vehicleGateStopPosition, vehicleRoadRotationEuler);
                RepositionPlayerAtGate();
                IPlayerContext playerCtx = _guard.ResolveValidPlayerContext(_isQuitting, gameObject.scene.isLoaded);
                NightDriveTreadmillStage.PurgePlayerDay0Inventory(CutsceneCameraAndHudGuard.ResolvePlayerGameObject(playerCtx));
            }
        }

        private NightDriveTreadmillStage ResolveStage(bool allowCreate = true) => ResolveSubComponent(ref _stageRef, allowCreate);
        private OpeningVignetteOverlayUI ResolveOverlay(bool allowCreate = true) => ResolveSubComponent(ref _overlayRef, allowCreate);
        private NightDriveAudioController ResolveAudio(bool allowCreate = true) => ResolveSubComponent(ref _audioRef, allowCreate);
        private OpeningTruckArrivalSequence ResolveArrival(bool allowCreate = true) => ResolveSubComponent(ref _arrivalRef, allowCreate);

        private T ResolveSubComponent<T>(ref CachedServiceRef<T> cache, bool allowCreate) where T : Component
        {
            T comp = cache.Resolve();
            if (comp != null) return comp;
            if (!TryGetComponent(out comp) && allowCreate) comp = gameObject.AddComponent<T>();
            if (comp != null) cache.Set(comp);
            return comp;
        }

        private void WireOverlayCallbacks(OpeningVignetteOverlayUI overlay)
        {
            if (overlay == null) return;
            overlay.OnChoiceRowClicked -= HandleChoiceRowClicked;
            overlay.OnChoiceRowClicked += HandleChoiceRowClicked;
            overlay.OnConfirmClicked -= HandleConfirmClicked;
            overlay.OnConfirmClicked += HandleConfirmClicked;
            overlay.OnBackClicked -= HandleBackClicked;
            overlay.OnBackClicked += HandleBackClicked;
            overlay.OnTypewriterCharRevealed -= HandleTypewriterCharRevealed;
            overlay.OnTypewriterCharRevealed += HandleTypewriterCharRevealed;
        }

        private void UnwireOverlayCallbacks()
        {
            OpeningVignetteOverlayUI overlay = _overlayRef.Resolve();
            if (overlay == null) return;
            overlay.OnChoiceRowClicked -= HandleChoiceRowClicked;
            overlay.OnConfirmClicked -= HandleConfirmClicked;
            overlay.OnBackClicked -= HandleBackClicked;
            overlay.OnTypewriterCharRevealed -= HandleTypewriterCharRevealed;
        }

        private void HandleTypewriterCharRevealed(char ch)
        {
            NightDriveAudioController audioCtrl = ResolveAudio(allowCreate: false);
            if (audioCtrl != null) audioCtrl.NotifyTypewriterChar(ch);
        }

        private void DispatchBeatAndChoiceAudioCues(NightDriveAudioController audioCtrl, NightDrivePhase phase)
        {
            NightDrivePhase prevPhase = _lastObservedPhase;
            int choiceIndex = _beatModel.SelectedChoiceIndex;

            if (prevPhase != phase)
            {
                if (phase == NightDrivePhase.TypingSideQuote) audioCtrl.PlayPaperRustle();
                else if (prevPhase == NightDrivePhase.ChoiceSelect && phase == NightDrivePhase.ChoiceConfirm) audioCtrl.PlayKeepsakeSelectionCue(_beatModel.SelectedChoice.ChoiceId);
                else if (prevPhase == NightDrivePhase.ChoiceConfirm && phase == NightDrivePhase.ChoiceSelect) audioCtrl.PlayBackCue();
                else if (prevPhase == NightDrivePhase.ChoiceConfirm && _beatModel.ConfirmedChoiceId > 0) audioCtrl.PlayConfirmCue();
                _lastObservedPhase = phase;
                _lastObservedChoiceIndex = choiceIndex;
                return;
            }

            if (phase == NightDrivePhase.ChoiceSelect && _lastObservedChoiceIndex != choiceIndex)
            {
                audioCtrl.PlayKeepsakeSelectionCue(_beatModel.SelectedChoice.ChoiceId);
                _lastObservedChoiceIndex = choiceIndex;
            }
        }

        private void HandleChoiceRowClicked(int index)
        {
            if (!_isCutscenePlaying || !_beatModel.TrySelectChoiceIndex(index)) return;
            _beatModel.TrySubmit();
            OpeningVignetteOverlayUI overlay = ResolveOverlay(allowCreate: false);
            if (overlay != null) overlay.SyncFromModel();
        }

        private void HandleConfirmClicked()
        {
            if (!_isCutscenePlaying || _beatModel.Phase != NightDrivePhase.ChoiceConfirm) return;
            if (_beatModel.TrySubmit())
            {
                OpeningVignetteOverlayUI overlay = ResolveOverlay(allowCreate: false);
                if (overlay != null) overlay.SyncFromModel();
            }
        }

        private void HandleBackClicked()
        {
            if (!_isCutscenePlaying || !_beatModel.TryBack()) return;
            OpeningVignetteOverlayUI overlay = ResolveOverlay(allowCreate: false);
            if (overlay != null) overlay.SyncFromModel();
        }

        private void RepositionPlayerAtGate()
        {
            IPlayerContext player = _guard.ResolveValidPlayerContext(_isQuitting, gameObject.scene.isLoaded);
            if (player != null) { player.Teleport(gateArrivalPosition, Quaternion.Euler(gateArrivalRotationEuler)); return; }

            GameObject playerObj = CutsceneCameraAndHudGuard.FindPlayerObject();
            if (playerObj == null) return;
            if (playerObj.TryGetComponent<Rigidbody>(out var rb))
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.position = gateArrivalPosition;
                rb.rotation = Quaternion.Euler(gateArrivalRotationEuler);
            }
            playerObj.transform.position = gateArrivalPosition;
            playerObj.transform.rotation = Quaternion.Euler(gateArrivalRotationEuler);
            Physics.SyncTransforms();
        }

        private static INarrativeFactBoard ResolveFactBoard()
        {
            return ServiceLocator.TryResolve<INarrativeFactBoard>(out var facts) && facts != null ? facts : null;
        }

        private static void EnsureFadeCleared()
        {
            if (ServiceLocator.TryResolve<IFadeService>(out var fadeSvc) && fadeSvc is FadeManager fm && fm != null)
            {
                fm.SetFadeInstant(0f);
            }
        }
    }
}
