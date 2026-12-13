using System;
using System.Collections;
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

        private float _skipHoldTimer = 0f;
        private bool _isCutscenePlaying = false;
        private bool _hasSwitchedToGateSilenceView = false;
        private Action _onCompleteCallback;
        private Coroutine _audioFadeRoutine;

        public bool IsOpeningCutscenePlaying => _isCutscenePlaying;
        public bool IsBossFocusActive => _guard.IsBossFocusActive();
        public bool IsCutscenePlaying
        {
            get
            {
                if (_isCutscenePlaying) return true;
                if (Night1CutsceneController.HasInstance && Night1CutsceneController.Instance.IsNight1CutscenePlaying) return true;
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
            _stageRef.Clear();
            _overlayRef.Clear();
            _guard.ClearCaches();
        }

        protected override void ForceTeardownIfActive()
        {
            if (!_isCutscenePlaying) return;
            _isCutscenePlaying = false;
            _skipHoldTimer = 0f;
            _guard.State.SkipHoldTimer = 0f;
            StopAudioRoutine();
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
                fallbackGlobalFind: false);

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
            _stageRef.Clear();
            _overlayRef.Clear();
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

            bool escPressed = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
            bool holdSkip = (Keyboard.current != null && Keyboard.current.tabKey.isPressed) ||
                            (Gamepad.current != null && Gamepad.current.startButton.isPressed);

            SkipHoldEvalResult skipEval = _guard.State.EvaluateSkipHold(dt, skipHoldThreshold, escPressed, holdSkip, isPauseLocked);
            _skipHoldTimer = _guard.State.SkipHoldTimer;
            if (skipEval.ShouldUpdateGauge && overlay != null) overlay.UpdateSkipProgress(skipEval.Progress);
            if (skipEval.Triggered) { SkipCurrentCutscene(); return; }
            if (isPauseLocked) return;

            if (overlay != null)
            {
                overlay.PollInputGlyphs();
                overlay.PollGameplayInputs(_beatModel);
            }

            _beatModel.Tick(dt, isPauseMenuLocked: false);

            if (_beatModel.Phase == NightDrivePhase.EngineOffSilence && !_hasSwitchedToGateSilenceView)
            {
                TransitionToGateSilenceArrival(stage);
            }
            else if (stage != null && stage.IsStageActive)
            {
                stage.TickStage(_beatModel.WrappedScrollPhase, _beatModel.CurrentSpeedMps, _beatModel.UseCloseCabinCamera, dt);
            }

            if (overlay != null) overlay.SyncFromModel();
            if (_beatModel.Phase == NightDrivePhase.Completed) CompleteCutscene(isSkipped: false);
        }

        public void PlayCutscene(CutsceneId cutsceneId, Action onComplete = null) =>
            CutsceneCameraAndHudGuard.DispatchCutscene(cutsceneId, onComplete, PlayOpeningCutscene, PlayNight1Cutscene);

        public void PlayNight1Cutscene(Action onComplete = null)
        {
            if (Night1CutsceneController.Instance != null) Night1CutsceneController.Instance.PlayNight1Cutscene(onComplete);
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
            _hasSwitchedToGateSilenceView = false;
            _skipHoldTimer = 0f;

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
            NightDriveTreadmillStage stage = ResolveStage();
            if (stage != null) stage.BeginStage(playerObj);

            OpeningVignetteOverlayUI overlay = ResolveOverlay();
            if (overlay != null)
            {
                WireOverlayCallbacks(overlay);
                overlay.BindModel(_beatModel, targetCanvas);
                overlay.Show(targetCanvas);
                overlay.SyncFromModel();
            }

            PlayAtmosphericAudio();
        }

        public void SkipCurrentCutscene()
        {
            UIModalHelper.LastFrameUIPanelClosed = Time.frameCount;
            if (!_isCutscenePlaying)
            {
                if (Night1CutsceneController.HasInstance && Night1CutsceneController.Instance.IsNight1CutscenePlaying)
                    Night1CutsceneController.Instance.SkipCurrentCutscene();
                else
                    CutsceneCameraAndHudGuard.TrySkipMilestoneCutscene();
                return;
            }

            _beatModel.MarkSkipped();
            if (playableDirector != null) { playableDirector.Stop(); playableDirector.time = 0; }
            CompleteCutscene(isSkipped: true);
        }

        public void SetGameplayHUDVisible(bool visible) =>
            _guard.SetGameplayHudVisible(visible, explicitCanvas: targetCanvas, enforceDay0Suppression: true, fallbackGlobalFind: false);

        public void RevealGameplayHUD() => SetGameplayHUDVisible(true);

        private void TransitionToGateSilenceArrival(NightDriveTreadmillStage stage)
        {
            _hasSwitchedToGateSilenceView = true;
            if (stage != null) stage.TeardownStage();
            NightDriveTreadmillStage.ParkTruckAndDismount(vehicleGateStopPosition, vehicleRoadRotationEuler);
            RepositionPlayerAtGate();

            Camera cam = CameraCacheUtility.Main;
            if (cam != null)
            {
                cam.orthographic = false;
                cam.fieldOfView = 45f;
                cam.transform.position = gateArrivalPosition + new Vector3(-3.4f, 2.3f, 4.4f);
                cam.transform.LookAt(gateArrivalPosition + Vector3.up * 1.0f, Vector3.up);
            }

            if (audioSource != null && audioSource.isPlaying)
            {
                StopAudioRoutine();
                _audioFadeRoutine = StartCoroutine(RoutineAudioFadeOut(audioSource, 0.45f));
            }
        }

        private void CompleteCutscene(bool isSkipped = false)
        {
            _isCutscenePlaying = false;
            _skipHoldTimer = 0f;
            _guard.State.SkipHoldTimer = 0f;
            StopAudioRoutine();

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

            if (audioSource != null && audioSource.isPlaying)
            {
                if (isSkipped) audioSource.Stop();
                else _audioFadeRoutine = StartCoroutine(RoutineAudioFadeOut(audioSource, 0.5f));
            }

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

        private NightDriveTreadmillStage ResolveStage(bool allowCreate = true)
        {
            NightDriveTreadmillStage stage = _stageRef.Resolve();
            if (stage != null) return stage;
            if (!TryGetComponent(out stage) && allowCreate) stage = gameObject.AddComponent<NightDriveTreadmillStage>();
            if (stage != null) _stageRef.Set(stage);
            return stage;
        }

        private OpeningVignetteOverlayUI ResolveOverlay(bool allowCreate = true)
        {
            OpeningVignetteOverlayUI overlay = _overlayRef.Resolve();
            if (overlay != null) return overlay;
            if (!TryGetComponent(out overlay) && allowCreate) overlay = gameObject.AddComponent<OpeningVignetteOverlayUI>();
            if (overlay != null) _overlayRef.Set(overlay);
            return overlay;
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
        }

        private void UnwireOverlayCallbacks()
        {
            OpeningVignetteOverlayUI overlay = _overlayRef.Resolve();
            if (overlay == null) return;
            overlay.OnChoiceRowClicked -= HandleChoiceRowClicked;
            overlay.OnConfirmClicked -= HandleConfirmClicked;
            overlay.OnBackClicked -= HandleBackClicked;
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

        private void PlayAtmosphericAudio()
        {
            if (audioSource == null) return;
            StopAudioRoutine();
            if (audioSource.clip == null)
            {
                AudioClip clip = Resources.Load<AudioClip>("Audio/OpeningDawnDrone");
                audioSource.clip = clip != null ? clip : CutsceneProceduralAudioHelper.CreateDawnDroneClip();
            }
            if (audioSource.clip != null)
            {
                audioSource.volume = 0.55f;
                audioSource.loop = true;
                audioSource.Play();
            }
        }

        private void StopAudioRoutine()
        {
            if (_audioFadeRoutine != null) { StopCoroutine(_audioFadeRoutine); _audioFadeRoutine = null; }
        }

        private IEnumerator RoutineAudioFadeOut(AudioSource src, float duration)
        {
            float startVol = src.volume;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                src.volume = Mathf.Lerp(startVol, 0f, elapsed / Mathf.Max(0.01f, duration));
                yield return null;
            }
            src.Stop();
            src.volume = startVol;
            _audioFadeRoutine = null;
        }
    }
}
