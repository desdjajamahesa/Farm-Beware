using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;
using FarmBeware.Core.Runtime;
using FeaturesStoryline.Core;
using FeaturesStoryline.Data;

namespace FeaturesStoryline.Cutscenes
{
    /// <summary>
    /// Thin MonoBehaviour Adapter orchestrating the Unity Timeline opening cutscene.
    /// Delegates camera/HUD guarding, DIP resolution, and idempotent teardown to
    /// <see cref="CutsceneCameraAndHudGuard"/> and <see cref="CutscenePlaybackGuardModel"/>.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayableDirector))]
    public class OpeningCutsceneController : CutsceneDirectorBase, ICutsceneService
    {
        private static OpeningCutsceneController _instance;
        private static int _lastSearchedSceneHandle = -1;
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
        private static bool _isQuitting = false;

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
                            if (systems != null)
                            {
                                go.transform.SetParent(systems.transform, false);
                            }
                            _instance = go.AddComponent<OpeningCutsceneController>();
                        }
                    }
                }
                return _instance;
            }
            private set => _instance = value;
        }

        [Header("Timeline Configuration")]
        [SerializeField] private PlayableDirector playableDirector;
        [SerializeField] private PlayableAsset openingTimelineAsset;

        [Header("UI Canvas")]
        [SerializeField] private Canvas targetCanvas;
        public Canvas TargetCanvas
        {
            get => targetCanvas;
            set => targetCanvas = value;
        }

        [Header("Spawn Position (Outside Gate)")]
        [SerializeField] private Vector3 gateArrivalPosition = new Vector3(22.40f, 0.04f, 53.50f);
        [SerializeField] private Vector3 gateArrivalRotationEuler = new Vector3(0f, 180f, 0f);

        [Header("Vehicle Arrival Path (Left to Right along Road)")]
        [SerializeField] private Vector3 vehicleRoadStartPosition = new Vector3(-2.00f, 0.04f, 53.50f);
        [SerializeField] private Vector3 vehicleGateStopPosition = new Vector3(20.40f, 0.04f, 53.50f);
        [SerializeField] private Vector3 vehicleRoadRotationEuler = new Vector3(0f, 90f, 0f);

        [Header("Audio")]
        [SerializeField] private AudioSource audioSource;

        private readonly CutsceneCameraAndHudGuard _guard = new CutsceneCameraAndHudGuard();
        private float _skipHoldTimer = 0f;
        private bool _isCutscenePlaying = false;
        private Coroutine _cutsceneRoutine;
        private Action _onCompleteCallback;

        public bool IsOpeningCutscenePlaying => _isCutscenePlaying;
        public bool IsBossFocusActive => _guard.IsBossFocusActive();
        public bool IsCutscenePlaying
        {
            get
            {
                if (_isCutscenePlaying) return true;
                if (Night1CutsceneController.HasInstance && Night1CutsceneController.Instance.IsNight1CutscenePlaying)
                {
                    return true;
                }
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
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;

            ServiceLocator.Register<ICutsceneService>(this);

            if (playableDirector == null)
            {
                TryGetComponent(out playableDirector);
            }
            if (playableDirector != null)
            {
                playableDirector.playOnAwake = false;
            }

            audioSource = CutsceneCameraAndHudGuard.Ensure2DAudioSource(gameObject, audioSource);
            EnsureTimelineAssetLoaded();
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
            _guard.ClearCaches();
        }

        protected override void ForceTeardownIfActive()
        {
            if (!_isCutscenePlaying) return;

            _isCutscenePlaying = false;
            _skipHoldTimer = 0f;
            _guard.State.SkipHoldTimer = 0f;
            StopAllCoroutines();
            _cutsceneRoutine = null;

            _guard.ExecuteIdempotentTeardown(
                forceWhenInactive: true,
                cleanupActors: () => _guard.CleanupMainCameraAnimator(),
                releaseLocks: () => ReleaseCutsceneRuntimeLocks("OpeningCutscene"),
                restoreClipPlanes: true,
                clearSubtitle: false,
                explicitCanvas: targetCanvas,
                enforceDay0Suppression: true,
                fallbackGlobalFind: false);

            OnCutsceneEnded?.Invoke();
            var cb = _onCompleteCallback;
            _onCompleteCallback = null;
            cb?.Invoke();
        }

        private void OnApplicationQuit()
        {
            _isQuitting = true;
        }

        private void OnDestroy()
        {
            _guard.CleanupMainCameraAnimator();
            if (!_isQuitting)
            {
                IPlayerContext player = _guard.ResolveValidPlayerContext(_isQuitting, gameObject.scene.isLoaded);
                if (player != null)
                {
                    player.RemoveInputLock("OpeningCutscene");
                }
            }
            _guard.ClearCaches();
            if (_instance == this)
            {
                if (ServiceLocator.TryResolve<ICutsceneService>(out var registered) && ReferenceEquals(registered, this))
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
            UpdateStandardSkipInput(ref _skipHoldTimer, SkipCurrentCutscene);
            _guard.State.SkipHoldTimer = _skipHoldTimer;
        }

        private IEnumerator WaitCutsceneSeconds(float duration)
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += GetCutsceneDeltaTime();
                yield return null;
            }
        }

        /// <summary>
        /// Unified ICutsceneService router dispatching all V0.5 canonical cutscenes.
        /// </summary>
        public void PlayCutscene(CutsceneId cutsceneId, Action onComplete = null)
        {
            CutsceneCameraAndHudGuard.DispatchCutscene(
                cutsceneId,
                onComplete,
                PlayOpeningCutscene,
                PlayNight1Cutscene);
        }

        /// <summary>
        /// Plays the Night Day 1 in-engine cinematic cutscene via Night1CutsceneController.
        /// </summary>
        public void PlayNight1Cutscene(Action onComplete = null)
        {
            if (Night1CutsceneController.Instance != null)
            {
                Night1CutsceneController.Instance.PlayNight1Cutscene(onComplete);
            }
            else
            {
                onComplete?.Invoke();
            }
        }

        /// <summary>
        /// Initiates the Day 0 Arrival Timeline sequence.
        /// Repositions player outside the gate, locks movement input, switches camera to Cinematic,
        /// and coordinates widescreen letterbox subtitles.
        /// </summary>
        public void PlayOpeningCutscene(Action onComplete = null)
        {
            if (_isCutscenePlaying) return;
            if (!Application.isPlaying)
            {
                onComplete?.Invoke();
                return;
            }

            string activeSceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            if (activeSceneName != "MainScene" && activeSceneName != "StagingScene")
            {
                Debug.LogWarning("[OpeningCutsceneController] Opening cutscene only permitted in MainScene.");
                onComplete?.Invoke();
                return;
            }

            if (ServiceLocator.TryResolve<INarrativeFactBoard>(out var facts) &&
                facts != null &&
                facts.GetFact(NarrativeFactKey.IntroCutsceneCompleted) == 1)
            {
                Debug.Log("[OpeningCutsceneController] Opening cutscene already completed. Suppressing replay.");
                onComplete?.Invoke();
                return;
            }

            int currentDay = _guard.ResolveCurrentDay();
            if (currentDay >= 1)
            {
                Debug.Log($"[OpeningCutsceneController] Opening cutscene skipped (Day {currentDay}). Only permitted on Day 0.");
                onComplete?.Invoke();
                return;
            }

            if (_guard.State.IsActive)
            {
                _guard.State.BeginIdempotentExit(false);
            }

            _onCompleteCallback = onComplete;
            EnsureTimelineAssetLoaded();

            _guard.State.TryBeginSession("OpeningCutscene");
            _isCutscenePlaying = true;
            _skipHoldTimer = 0f;

            _guard.DismissActiveDialogueIfOpen();
            OnCutsceneStarted?.Invoke();

            SetGameplayHUDVisible(false);
            InitializeVehicleAndPlayerForCutscene();

            IPlayerContext player = _guard.ResolveValidPlayerContext(_isQuitting, gameObject.scene.isLoaded);
            AcquireCutsceneRuntimeLocks("OpeningCutscene", CutsceneCameraAndHudGuard.ResolvePlayerGameObject(player));
            _guard.State.MarkLockAcquired();

            _guard.EnterCinematicCamera(50.0f, 0.3f, 1000.0f);
            _guard.ShowLetterbox(ensureStoryCards: true, fadeDuration: 0f);
            SetGameplayHUDVisible(false);

            BindAndStartTimelineOrFallbackAudio();

            if (_cutsceneRoutine != null) StopCoroutine(_cutsceneRoutine);
            _cutsceneRoutine = StartCoroutine(RoutineCutsceneSequence());
        }

        private void BindAndStartTimelineOrFallbackAudio()
        {
            if (playableDirector == null || openingTimelineAsset == null)
            {
                PlayAtmosphericAudio();
                return;
            }

            playableDirector.playableAsset = openingTimelineAsset;
            CutsceneLetterboxUI letterbox = _guard.ResolveLetterbox(allowCreate: false);
            GameObject[] cards = letterbox != null ? letterbox.StoryCardObjects : null;
            int cardIndex = 0;

            foreach (var output in openingTimelineAsset.outputs)
            {
                if (output.sourceObject is ActivationTrack actTrack && cards != null && cardIndex < cards.Length)
                {
                    if (cards[cardIndex] != null)
                    {
                        playableDirector.SetGenericBinding(actTrack, cards[cardIndex]);
                    }
                    cardIndex++;
                }
                else if (output.sourceObject is AudioTrack audioTrack && audioSource != null)
                {
                    playableDirector.SetGenericBinding(audioTrack, audioSource.gameObject);
                }
            }

            playableDirector.timeUpdateMode = DirectorUpdateMode.UnscaledGameTime;
            playableDirector.time = 0;
            playableDirector.Play();
        }

        private void PurgePlayerEquipmentAndInventoryForDay0(GameObject playerObj)
        {
            if (playerObj == null) return;

            if (playerObj.TryGetComponent<InventoryComponent>(out var inv) && inv.slots != null)
            {
                for (int i = 0; i < inv.slots.Count; i++)
                {
                    inv.slots[i] = new InventorySlot();
                }
                inv.selectedHotbarIndex = 0;
                inv.OnInventoryChanged?.Invoke();
            }

            Component equip = playerObj.GetComponent("PlayerEquipment");
            if (equip != null)
            {
                equip.GetType().GetMethod("DestroyCurrentWeapon")?.Invoke(equip, null);
                equip.GetType().GetMethod("UpdateEquipmentVisual")?.Invoke(equip, new object[] { 0 });
            }

            if (playerObj.TryGetComponent<IStarterKitProvider>(out var starterKit))
            {
                starterKit.EnsureStarterKit(0);
            }
        }

        private void InitializeVehicleAndPlayerForCutscene()
        {
            GameObject truckObj = GameObject.Find("OldFarmPickup_Truck");
            IPlayerContext playerCtx = _guard.ResolveValidPlayerContext(_isQuitting, gameObject.scene.isLoaded);
            GameObject playerObj = CutsceneCameraAndHudGuard.ResolvePlayerGameObject(playerCtx);

            IVehicleActor vehicleCtrl = null;
            if (truckObj != null)
            {
                truckObj.TryGetComponent(out vehicleCtrl);
            }

            if (playerObj != null)
            {
                PurgePlayerEquipmentAndInventoryForDay0(playerObj);
            }

            if (truckObj != null && vehicleCtrl != null)
            {
                vehicleCtrl.Teleport(vehicleRoadStartPosition, Quaternion.Euler(vehicleRoadRotationEuler));
                if (playerObj != null && !vehicleCtrl.IsDriverOccupied)
                {
                    vehicleCtrl.EnterVehicle(playerObj);
                }
                vehicleCtrl.SetHeadlights(true);
            }
            else if (playerObj != null)
            {
                RepositionPlayerAtGate();
            }
        }

        /// <summary>
        /// Immediately skips the active cutscene, restoring gameplay mode and positioning.
        /// </summary>
        public void SkipCurrentCutscene()
        {
            UIModalHelper.LastFrameUIPanelClosed = Time.frameCount;

            if (!_isCutscenePlaying)
            {
                if (Night1CutsceneController.HasInstance && Night1CutsceneController.Instance.IsNight1CutscenePlaying)
                {
                    Night1CutsceneController.Instance.SkipCurrentCutscene();
                }
                else
                {
                    CutsceneCameraAndHudGuard.TrySkipMilestoneCutscene();
                }
                return;
            }

            StopAllCoroutines();
            _cutsceneRoutine = null;

            if (playableDirector != null)
            {
                playableDirector.Stop();
                playableDirector.time = 0;
            }

            _guard.CleanupMainCameraAnimator();
            ParkTruckAndDismount();
            CompleteCutscene(isSkipped: true);
        }

        private void ParkTruckAndDismount()
        {
            GameObject truckObj = GameObject.Find("OldFarmPickup_Truck");
            if (truckObj != null && truckObj.TryGetComponent<IVehicleActor>(out var vehicleCtrl))
            {
                vehicleCtrl.Teleport(vehicleGateStopPosition, Quaternion.Euler(vehicleRoadRotationEuler));
                if (vehicleCtrl.IsDriverOccupied)
                {
                    vehicleCtrl.ExitVehicle();
                }
            }
        }

        private IEnumerator RoutineCutsceneSequence()
        {
            Camera cam = CameraCacheUtility.Main;
            Transform camTransform = cam != null ? cam.transform : null;

            GameObject truckObj = GameObject.Find("OldFarmPickup_Truck");
            IVehicleActor vehicleCtrl = null;
            if (truckObj != null)
            {
                truckObj.TryGetComponent(out vehicleCtrl);
            }
            GameObject playerObj = CutsceneCameraAndHudGuard.FindPlayerObject();
            Quaternion roadRot = Quaternion.Euler(vehicleRoadRotationEuler);

            if (vehicleCtrl != null)
            {
                vehicleCtrl.Teleport(vehicleRoadStartPosition, roadRot);
                if (playerObj != null && !vehicleCtrl.IsDriverOccupied)
                {
                    vehicleCtrl.EnterVehicle(playerObj);
                }
                vehicleCtrl.SetHeadlights(true);
            }

            // PHASE 1: Intro story timeline or fallback cards
            _guard.ResolveLetterbox(allowCreate: false)?.SetIntroBackdropVisible(true, 0.1f);
            if (playableDirector != null && playableDirector.playableAsset != null && playableDirector.state == PlayState.Playing)
            {
                double targetDuration = playableDirector.duration > 0 ? playableDirector.duration : 14.5;
                while (playableDirector != null && playableDirector.state == PlayState.Playing && playableDirector.time < targetDuration)
                {
                    yield return null;
                }
            }
            else
            {
                yield return RunFallbackIntroCards();
            }

            _guard.ResolveLetterbox(allowCreate: false)?.SetIntroBackdropVisible(false, 1.0f);

            // PHASE 2: 3D Vehicle arrival (4 shots)
            _guard.SetSubtitle("Finally back from town with the last box of supplies and fresh seeds.");
            Vector3 shot1CamStart = new Vector3(4.0f, 3.8f, 62.5f);
            Vector3 shot1CamEnd = new Vector3(12.0f, 3.5f, 61.2f);
            if (camTransform != null)
            {
                camTransform.position = shot1CamStart;
                camTransform.rotation = Quaternion.LookRotation((vehicleRoadStartPosition + Vector3.up * 1.1f) - camTransform.position);
            }

            const float shot1Duration = 4.5f;
            float elapsed1 = 0f;
            Vector3 shot1TruckEnd = Vector3.Lerp(vehicleRoadStartPosition, vehicleGateStopPosition, 0.55f);
            while (elapsed1 < shot1Duration)
            {
                float dt = GetCutsceneDeltaTime();
                elapsed1 += dt;
                float smoothT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed1 / shot1Duration));
                if (truckObj != null && vehicleCtrl != null)
                {
                    vehicleCtrl.Teleport(Vector3.Lerp(vehicleRoadStartPosition, shot1TruckEnd, smoothT), roadRot);
                }
                Vector3 look1 = truckObj != null ? truckObj.transform.position + Vector3.up * 1.1f : new Vector3(10.0f, 1.2f, 53.5f);
                CutsceneCameraAndHudGuard.StepCameraLookInterpolated(camTransform, Vector3.Lerp(shot1CamStart, shot1CamEnd, smoothT), look1, 4f, 6f, dt);
                yield return null;
            }

            _guard.SetSubtitle("Grandfather carved out this Greenhollow valley long ago—the soil still hums beneath the frost.");
            const float shot2Duration = 4.5f;
            float elapsed2 = 0f;
            Vector3 shot2CamEnd = new Vector3(16.5f, 2.8f, 59.5f);
            while (elapsed2 < shot2Duration)
            {
                float dt = GetCutsceneDeltaTime();
                elapsed2 += dt;
                float easeOutT = 1f - Mathf.Pow(1f - Mathf.Clamp01(elapsed2 / shot2Duration), 3f);
                if (truckObj != null && vehicleCtrl != null)
                {
                    vehicleCtrl.Teleport(Vector3.Lerp(shot1TruckEnd, vehicleGateStopPosition, easeOutT), roadRot);
                }
                Vector3 look2 = truckObj != null ? truckObj.transform.position + Vector3.up * 1.1f : vehicleGateStopPosition + Vector3.up * 1.0f;
                CutsceneCameraAndHudGuard.StepCameraLookInterpolated(camTransform, Vector3.Lerp(shot1CamEnd, shot2CamEnd, easeOutT), look2, 3f, 5f, dt);
                yield return null;
            }

            if (truckObj != null && vehicleCtrl != null)
            {
                vehicleCtrl.Teleport(vehicleGateStopPosition, roadRot);
            }

            _guard.SetSubtitle("Years away kept my instincts sharp—now all that matters is restoring Grandfather's homestead.");
            StopTruckEngineAudio(truckObj);

            const float shot3Duration = 4.0f;
            float elapsed3 = 0f;
            Vector3 shot3CamEnd = new Vector3(18.2f, 2.2f, 57.5f);
            Vector3 driverFocusPoint = new Vector3(20.4f, 1.1f, 54.0f);
            while (elapsed3 < shot3Duration)
            {
                float dt = GetCutsceneDeltaTime();
                elapsed3 += dt;
                float smoothT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed3 / shot3Duration));
                CutsceneCameraAndHudGuard.StepCameraLookInterpolated(camTransform, Vector3.Lerp(shot2CamEnd, shot3CamEnd, smoothT), driverFocusPoint, 4f, 6f, dt);
                yield return null;
            }

            _guard.SetSubtitle("Getting late. I'll get some sleep inside, and tomorrow I'll open up that new plot of dirt.");
            if (vehicleCtrl != null && vehicleCtrl.IsDriverOccupied)
            {
                vehicleCtrl.ExitVehicle();
                PurgePlayerEquipmentAndInventoryForDay0(playerObj);
            }
            else if (playerObj != null)
            {
                RepositionPlayerAtGate();
                PurgePlayerEquipmentAndInventoryForDay0(playerObj);
            }

            const float shot4Duration = 3.5f;
            float elapsed4 = 0f;
            Vector3 shot4CamEnd = new Vector3(18.8f, 2.4f, 58.2f);
            while (elapsed4 < shot4Duration)
            {
                float dt4 = GetCutsceneDeltaTime();
                elapsed4 += dt4;
                float smoothT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed4 / shot4Duration));
                if (playerObj != null)
                {
                    CutsceneCameraAndHudGuard.StepCameraLookInterpolated(
                        camTransform,
                        Vector3.Lerp(shot3CamEnd, shot4CamEnd, smoothT),
                        playerObj.transform.position + Vector3.up * 1.0f,
                        3f,
                        5f,
                        dt4);
                }
                yield return null;
            }

            _guard.ClearSubtitle(0.3f);
            yield return WaitCutsceneSeconds(0.5f);

            CompleteCutscene(isSkipped: false);
        }

        private IEnumerator RunFallbackIntroCards()
        {
            CutsceneLetterboxUI ui = _guard.ResolveLetterbox(allowCreate: false);
            string[] cards =
            {
                "Years away from Greenhollow kept my blades sharp, but Grandfather's last letter called me home.",
                "He wrote that the old valley soil remembers every hand that tended it—and that the Heartroot needs a keeper.",
                "I cleared the overgrown weeds and rebuilt the first terrace beds. For a quiet moment, the homestead breathed again.",
                "Until one dusk when I unearthed the stone Seal beneath the field and felt something ancient stir beneath the roots."
            };

            for (int i = 0; i < cards.Length; i++)
            {
                if (ui != null) ui.SetIntroStoryCard(cards[i], 0.6f);
                yield return WaitCutsceneSeconds(3.2f);
                if (ui != null) ui.ClearIntroStoryCard(0.4f);
                yield return WaitCutsceneSeconds(0.4f);
            }
        }

        private static void StopTruckEngineAudio(GameObject truckObj)
        {
            if (truckObj == null) return;

            AudioSource engAudio = null;
            Transform audioChild = truckObj.transform.Find("Audio/Engine_Audio");
            if (audioChild != null)
            {
                audioChild.TryGetComponent(out engAudio);
            }
            if (engAudio == null)
            {
                engAudio = truckObj.GetComponentInChildren<AudioSource>();
            }
            if (engAudio != null && engAudio.isPlaying)
            {
                engAudio.Stop();
            }
        }

        private void CompleteCutscene(bool isSkipped = false)
        {
            _isCutscenePlaying = false;
            _skipHoldTimer = 0f;
            _guard.State.SkipHoldTimer = 0f;

            StopAllCoroutines();
            _cutsceneRoutine = null;

            _guard.ExecuteIdempotentTeardown(
                forceWhenInactive: true,
                cleanupActors: () =>
                {
                    _guard.CleanupMainCameraAnimator();
                    ParkTruckAndDismount();
                    RepositionPlayerAtGate();
                    IPlayerContext playerCtx = _guard.ResolveValidPlayerContext(_isQuitting, gameObject.scene.isLoaded);
                    PurgePlayerEquipmentAndInventoryForDay0(CutsceneCameraAndHudGuard.ResolvePlayerGameObject(playerCtx));
                },
                releaseLocks: () => ReleaseCutsceneRuntimeLocks("OpeningCutscene"),
                restoreClipPlanes: true,
                clearSubtitle: false,
                explicitCanvas: targetCanvas,
                enforceDay0Suppression: true,
                fallbackGlobalFind: false);

            _guard.RecordStoryBeatAndFacts(NarrativeFactKey.IntroCutsceneCompleted, 1, "PROLOGUE");

            if (audioSource != null && audioSource.isPlaying)
            {
                if (isSkipped)
                {
                    audioSource.Stop();
                }
                else
                {
                    StartCoroutine(RoutineAudioFadeOut(audioSource, 0.5f));
                }
            }

            OnCutsceneEnded?.Invoke();
            _onCompleteCallback?.Invoke();
            _onCompleteCallback = null;

            Debug.Log("[OpeningCutsceneController] ✅ Opening Cutscene completed. Day 0 gameplay begins.");
        }

        private void RepositionPlayerAtGate()
        {
            IPlayerContext player = _guard.ResolveValidPlayerContext(_isQuitting, gameObject.scene.isLoaded);
            if (player != null)
            {
                player.Teleport(gateArrivalPosition, Quaternion.Euler(gateArrivalRotationEuler));
                return;
            }

            GameObject playerObj = CutsceneCameraAndHudGuard.FindPlayerObject();
            if (playerObj != null)
            {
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
        }

        private void EnsureTimelineAssetLoaded()
        {
            if (openingTimelineAsset == null)
            {
                openingTimelineAsset = Resources.Load<PlayableAsset>("Timelines/OpeningCutsceneTimeline");
            }
        }

        private void PlayAtmosphericAudio()
        {
            if (audioSource == null) return;

            if (audioSource.clip == null)
            {
                AudioClip clip = Resources.Load<AudioClip>("Audio/OpeningDawnDrone");
                audioSource.clip = clip != null ? clip : CutsceneProceduralAudioHelper.CreateDawnDroneClip();
            }

            if (audioSource.clip != null)
            {
                audioSource.volume = 0.6f;
                audioSource.loop = false;
                audioSource.Play();
            }
        }

        private IEnumerator RoutineAudioFadeOut(AudioSource src, float duration)
        {
            float startVol = src.volume;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                src.volume = Mathf.Lerp(startVol, 0f, elapsed / duration);
                yield return null;
            }
            src.Stop();
            src.volume = startVol;
        }

        public void SetGameplayHUDVisible(bool visible)
        {
            _guard.SetGameplayHudVisible(
                visible,
                explicitCanvas: targetCanvas,
                enforceDay0Suppression: true,
                fallbackGlobalFind: false);
        }

        /// <summary>
        /// Explicit helper to reveal gameplay HUD (e.g., when transitioning from Day 0 to Day 1).
        /// </summary>
        public void RevealGameplayHUD()
        {
            SetGameplayHUDVisible(true);
        }
    }
}
