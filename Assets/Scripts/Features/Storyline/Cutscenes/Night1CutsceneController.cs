using System;
using System.Collections;
using UnityEngine;
using FarmBeware.Core.Runtime;
using FeaturesStoryline.Core;
using FeaturesStoryline.Data;

namespace FeaturesStoryline.Cutscenes
{
    /// <summary>
    /// In-engine cinematic cutscene controller for Night Day 1 ("WHAT IS THAT?!").
    /// Delegates camera/HUD guarding, obstacle-free probing, procedural audio, and idempotent
    /// teardown to <see cref="CutsceneCameraAndHudGuard"/> and <see cref="CutscenePlaybackGuardModel"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public class Night1CutsceneController : CutsceneDirectorBase, ICutsceneService
    {
        private static Night1CutsceneController _instance;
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
                    _instance = FindFirstObjectByType<Night1CutsceneController>(FindObjectsInactive.Include);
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
            _soilParticleMaterial = null;
            _mistParticleMaterial = null;
        }

        public static Night1CutsceneController Instance
        {
            get
            {
                if (!Application.isPlaying) _isQuitting = false;
                if (_instance == null)
                {
                    _instance = FindFirstObjectByType<Night1CutsceneController>(FindObjectsInactive.Include);
                    if (_instance == null && Application.isPlaying && !_isQuitting)
                    {
                        var activeScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
                        if (activeScene.isLoaded && activeScene.name != "MainMenuScene")
                        {
                            var systems = GameObject.Find("_SYSTEMS");
                            var go = new GameObject("Night1CutsceneController");
                            if (systems != null)
                            {
                                go.transform.SetParent(systems.transform, false);
                            }
                            _instance = go.AddComponent<Night1CutsceneController>();
                        }
                    }
                }
                return _instance;
            }
            private set => _instance = value;
        }

        [Header("Cinematic Coordinates")]
        [SerializeField] private Vector3 farmlandPlotsFocusPosition = new Vector3(31.20f, 0.40f, 36.50f);
        [SerializeField] private Vector3 shot1CamPosition = new Vector3(31.20f, 3.20f, 29.50f);
        [SerializeField] private Vector3 emergencePointPosition = new Vector3(31.20f, 0.05f, 36.50f);
        [SerializeField] private Vector3 shot2CamPosition = new Vector3(29.80f, 2.20f, 32.50f);
        [SerializeField] private Vector3 frontGatePosition = new Vector3(21.90f, 1.00f, 64.60f);
        [SerializeField] private Vector3 shot3CamPosition = new Vector3(21.90f, 4.00f, 45.00f);

        [Header("Timing Configuration")]
        [SerializeField] private float shot1Duration = 3.5f;
        [SerializeField] private float shot2Duration = 4.5f;
        [SerializeField] private float shot3Duration = 3.5f;
        [SerializeField] private float shot4Duration = 3.5f;

        [Header("Audio")]
        [SerializeField] private AudioSource audioSource;

        private readonly CutsceneCameraAndHudGuard _guard = new CutsceneCameraAndHudGuard();
        private bool _isCutscenePlaying = false;
        private float _skipHoldTimer = 0f;
        private Coroutine _cutsceneRoutine;
        private Action _onCompleteCallback;

        private GameObject _cinematicMutantActor;
        private GameObject _soilBurstVfxObj;
        private GameObject _gateMistVfxObj;
        private static Material _soilParticleMaterial;
        private static Material _mistParticleMaterial;

        public bool IsNight1CutscenePlaying => _isCutscenePlaying;
        public bool IsBossFocusActive => _guard.IsBossFocusActive();
        public bool IsCutscenePlaying
        {
            get
            {
                if (_isCutscenePlaying) return true;
                if (OpeningCutsceneController.HasInstance && OpeningCutsceneController.Instance.IsOpeningCutscenePlaying)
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
                CutsceneCameraAndHudGuard.SafeDestroy(gameObject);
                return;
            }
            _instance = this;

            if (!ServiceLocator.TryResolve<ICutsceneService>(out var existing) || existing == null)
            {
                ServiceLocator.Register<ICutsceneService>(this);
            }

            audioSource = CutsceneCameraAndHudGuard.Ensure2DAudioSource(gameObject, audioSource);
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            _isQuitting = false;
            if (!ServiceLocator.TryResolve<ICutsceneService>(out var existing) || existing == null)
            {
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
            TeardownCutscene();
        }

        private void OnApplicationQuit()
        {
            _isQuitting = true;
        }

        private void OnDestroy()
        {
            TeardownCutscene();
            _guard.HandOffActiveCutsceneServiceToOpening(this);
            _guard.ClearCaches();

            if (_instance == this)
            {
                _instance = null;
            }
        }

        /// <summary>
        /// Ensures complete, idempotent lifecycle teardown and state restoration if disabled or destroyed mid-cutscene.
        /// </summary>
        private void TeardownCutscene()
        {
            if (!_isCutscenePlaying)
            {
                CleanupCinematicActors();
                ReleaseCutsceneRuntimeLocks("Night1Cutscene");
                _guard.State.BeginIdempotentExit(false);
                return;
            }

            _isCutscenePlaying = false;
            _skipHoldTimer = 0f;
            _guard.State.SkipHoldTimer = 0f;

            if (_cutsceneRoutine != null)
            {
                StopCoroutine(_cutsceneRoutine);
                _cutsceneRoutine = null;
            }

            _guard.ExecuteIdempotentTeardown(
                forceWhenInactive: true,
                cleanupActors: CleanupCinematicActors,
                releaseLocks: () => ReleaseCutsceneRuntimeLocks("Night1Cutscene"),
                restoreClipPlanes: false,
                clearSubtitle: true,
                explicitCanvas: null,
                enforceDay0Suppression: false,
                fallbackGlobalFind: true);

            _guard.HandOffActiveCutsceneServiceToOpening(this);
            OnCutsceneEnded?.Invoke();

            if (!_isQuitting)
            {
                Action callback = _onCompleteCallback;
                _onCompleteCallback = null;
                callback?.Invoke();
            }
            else
            {
                _onCompleteCallback = null;
            }
        }

        private void Update()
        {
            if (!_isCutscenePlaying) return;

            UpdateStandardSkipInput(ref _skipHoldTimer, SkipCurrentCutscene);
            _guard.State.SkipHoldTimer = _skipHoldTimer;
        }

        /// <summary>
        /// Unified ICutsceneService router forwarding canonical cutscenes to the active controller.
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
        /// Plays the Night Day 1 in-engine cinematic cutscene.
        /// </summary>
        public void PlayNight1Cutscene(Action onComplete = null)
        {
            if (_isCutscenePlaying) return;
            if (!Application.isPlaying)
            {
                onComplete?.Invoke();
                return;
            }

            if (_guard.State.IsActive)
            {
                _guard.State.BeginIdempotentExit(false);
            }

            _onCompleteCallback = onComplete;
            _guard.State.TryBeginSession("Night1Cutscene");
            _isCutscenePlaying = true;
            _skipHoldTimer = 0f;

            ServiceLocator.Register<ICutsceneService>(this);
            OnCutsceneStarted?.Invoke();
            if (OpeningCutsceneController.HasInstance)
            {
                OpeningCutsceneController.Instance.NotifyCutsceneStarted();
            }

            SetGameplayHUDVisible(false);
            _guard.SuppressDialogueAndModals();

            IPlayerContext player = _guard.ResolveValidPlayerContext(_isQuitting, gameObject.scene.isLoaded);
            AcquireCutsceneRuntimeLocks("Night1Cutscene", CutsceneCameraAndHudGuard.ResolvePlayerGameObject(player));
            _guard.State.MarkLockAcquired();

            _guard.EnterCinematicCamera(50f);
            _guard.ShowLetterbox(ensureStoryCards: false, fadeDuration: 0.5f);

            if (_cutsceneRoutine != null)
            {
                StopCoroutine(_cutsceneRoutine);
            }
            _cutsceneRoutine = StartCoroutine(RoutineNight1CinematicSequence());
        }

        public void PlayOpeningCutscene(Action onComplete = null)
        {
            if (OpeningCutsceneController.Instance != null)
            {
                OpeningCutsceneController.Instance.PlayOpeningCutscene(onComplete);
            }
            else
            {
                onComplete?.Invoke();
            }
        }

        /// <summary>
        /// Instantly aborts the cutscene, restores gameplay camera and input locks, and marks completion.
        /// </summary>
        public void SkipCurrentCutscene()
        {
            UIModalHelper.LastFrameUIPanelClosed = Time.frameCount;
            if (!_isCutscenePlaying)
            {
                if (OpeningCutsceneController.HasInstance && OpeningCutsceneController.Instance.IsOpeningCutscenePlaying)
                {
                    OpeningCutsceneController.Instance.SkipCurrentCutscene();
                }
                else
                {
                    CutsceneCameraAndHudGuard.TrySkipMilestoneCutscene();
                }
                return;
            }

            Debug.Log("[Night1CutsceneController] ⏭️ Skipping Night 1 cutscene and transitioning into combat.");
            CompleteCutscene();
        }

        private IEnumerator RoutineNight1CinematicSequence()
        {
            Camera mainCam = CameraCacheUtility.Main;

            // SHOT 1: Farmland tremor
            Debug.Log("[Night1CutsceneController] 🎬 Shot 1: Farmland tremor and shaking crops.");
            PlayOneShotClip(CutsceneProceduralAudioHelper.CreateGroundRumbleClip(), 0.75f);
            _guard.SetSubtitle("<i>Wait... the ground beneath the crops is shaking?!</i>", 0.35f);

            float shot1Elapsed = 0f;
            while (shot1Elapsed < shot1Duration)
            {
                shot1Elapsed += GetCutsceneDeltaTime();
                if (mainCam != null)
                {
                    float jitterX = (Mathf.PerlinNoise(shot1Elapsed * 20f, 0f) - 0.5f) * 0.08f;
                    float jitterY = (Mathf.PerlinNoise(0f, shot1Elapsed * 20f) - 0.5f) * 0.08f;
                    mainCam.transform.position = shot1CamPosition + new Vector3(jitterX, jitterY, 0f);
                    mainCam.transform.LookAt(farmlandPlotsFocusPosition);
                }
                yield return null;
            }

            // SHOT 2: TuberMaw emergence
            Debug.Log("[Night1CutsceneController] 🎬 Shot 2: Sweet potato mutant emergence from soil.");
            TriggerSoilBurstVFX(emergencePointPosition);
            SpawnCinematicMutant(emergencePointPosition);
            PlayOneShotClip(CutsceneProceduralAudioHelper.CreateMutantRoarClip(), 0.90f);
            _guard.SetSubtitle("<b>WHAT IS THAT?!</b> The sweet potatoes just ripped themselves out of the ground!", 0.25f);

            float shot2Elapsed = 0f;
            while (shot2Elapsed < shot2Duration)
            {
                shot2Elapsed += GetCutsceneDeltaTime();
                float progress = Mathf.Clamp01(shot2Elapsed / 1.5f);

                if (_cinematicMutantActor != null)
                {
                    float scaleY = Mathf.Lerp(0.05f, 1.0f, progress);
                    float wobble = Mathf.Sin(shot2Elapsed * 15f) * 0.08f;
                    _cinematicMutantActor.transform.localScale = new Vector3(1f + wobble, scaleY, 1f - wobble);
                }

                if (mainCam != null)
                {
                    float shakeIntensity = Mathf.Lerp(0.25f, 0.04f, shot2Elapsed / shot2Duration);
                    float shakeX = (Mathf.PerlinNoise(shot2Elapsed * 28f, 10f) - 0.5f) * shakeIntensity;
                    float shakeY = (Mathf.PerlinNoise(10f, shot2Elapsed * 28f) - 0.5f) * shakeIntensity;
                    mainCam.transform.position = shot2CamPosition + new Vector3(shakeX, shakeY, 0f);
                    mainCam.transform.LookAt(emergencePointPosition + Vector3.up * Mathf.Lerp(0.2f, 1.2f, progress));
                }
                yield return null;
            }

            // SHOT 3: Front gate perimeter mist
            Debug.Log("[Night1CutsceneController] 🎬 Shot 3: Pan to front gate perimeter and silhouettes.");
            TriggerGateMistVFX(frontGatePosition);
            _guard.SetSubtitle("They turned into monsters! More are breaking through the front gate!", 0.35f);

            float shot3Elapsed = 0f;
            Vector3 startCamPos = mainCam != null ? mainCam.transform.position : shot3CamPosition;
            Quaternion startCamRot = mainCam != null ? mainCam.transform.rotation : Quaternion.identity;
            Quaternion targetCamRot = Quaternion.LookRotation(frontGatePosition - shot3CamPosition);

            while (shot3Elapsed < shot3Duration)
            {
                shot3Elapsed += GetCutsceneDeltaTime();
                float t = Mathf.SmoothStep(0f, 1f, shot3Elapsed / 1.2f);
                if (mainCam != null)
                {
                    mainCam.transform.position = Vector3.Lerp(startCamPos, shot3CamPosition, t);
                    mainCam.transform.rotation = Quaternion.Slerp(startCamRot, targetCamRot, t);
                }
                yield return null;
            }

            // SHOT 4: Player reaction & combat stance
            Debug.Log("[Night1CutsceneController] 🎬 Shot 4: Ucup shocked reaction and combat readiness.");
            GameObject playerObj = CutsceneCameraAndHudGuard.FindPlayerObject();
            Vector3 playerPos = playerObj != null ? playerObj.transform.position : new Vector3(22.4f, 0.04f, 53.5f);
            Animator playerAnimator = playerObj != null ? playerObj.GetComponentInChildren<Animator>() : null;

            Vector3 lookDir = emergencePointPosition - playerPos;
            lookDir.y = 0f;
            Vector3 playerForward = lookDir.sqrMagnitude > 0.01f
                ? lookDir.normalized
                : (playerObj != null ? playerObj.transform.forward : Vector3.forward);
            if (playerObj != null)
            {
                playerObj.transform.rotation = Quaternion.LookRotation(playerForward);
            }

            Vector3 playerRight = Vector3.Cross(Vector3.up, playerForward).normalized;
            Vector3 playerHead = playerPos + Vector3.up * 1.35f;
            Vector3 playerChest = playerPos + Vector3.up * 1.05f;
            float distScale = FeaturesCombat.NightBrawlManager.IsInsideHouse(playerPos) ? 0.65f : 1.0f;

            Vector3 idealCamPosStart = playerHead + (playerForward * (1.55f * distScale)) + (playerRight * (0.35f * distScale)) + Vector3.up * 0.12f;
            Vector3 idealCamPosHeroic = playerChest + (playerForward * (2.10f * distScale)) - (playerRight * (0.25f * distScale)) - Vector3.up * 0.15f;
            Vector3 shot4CamPosStart = CalculateObstacleFreeCamPos(playerHead, idealCamPosStart, playerObj);
            Vector3 shot4CamPosHeroic = CalculateObstacleFreeCamPos(playerChest, idealCamPosHeroic, playerObj);

            PlayOneShotClip(CutsceneProceduralAudioHelper.CreateShockStingerClip(), 0.85f);
            if (playerAnimator != null)
            {
                playerAnimator.SetTrigger("HitReact");
            }
            _guard.SetSubtitle("<i>Wh-what the hell is that?! The crops... they've turned into monsters?!</i>", 0.25f);

            float shot4Elapsed = 0f;
            bool enteredCombatStance = false;

            while (shot4Elapsed < shot4Duration)
            {
                shot4Elapsed += GetCutsceneDeltaTime();
                float progress = Mathf.Clamp01(shot4Elapsed / shot4Duration);

                if (shot4Elapsed >= 1.5f && !enteredCombatStance)
                {
                    enteredCombatStance = true;
                    TriggerPlayerParryStance(playerAnimator);
                    _guard.SetSubtitle("Years away kept my instincts sharp—stand fast and defend Greenhollow!", 0.25f);
                }

                if (mainCam != null)
                {
                    Vector3 currentTargetCam = Vector3.Lerp(shot4CamPosStart, shot4CamPosHeroic, progress);
                    Vector3 currentTargetLook = Vector3.Lerp(playerHead, playerChest, progress);
                    mainCam.transform.position = CalculateObstacleFreeCamPos(currentTargetLook, currentTargetCam, playerObj);
                    mainCam.transform.LookAt(currentTargetLook);
                }
                yield return null;
            }

            CompleteCutscene();
        }

        private static void TriggerPlayerParryStance(Animator playerAnimator)
        {
            if (playerAnimator == null) return;

            AnimatorControllerParameter[] animParams = playerAnimator.parameters;
            for (int pIdx = 0; pIdx < animParams.Length; pIdx++)
            {
                if (animParams[pIdx].type == AnimatorControllerParameterType.Bool && animParams[pIdx].name == "HasWeapon")
                {
                    playerAnimator.SetBool("HasWeapon", true);
                    break;
                }
            }
            playerAnimator.SetTrigger("Parry");
        }

        /// <summary>
        /// Zero-GC obstacle-free camera probe preserving public static API compatibility.
        /// </summary>
        public static Vector3 CalculateObstacleFreeCamPos(Vector3 focusPoint, Vector3 idealCamPos, GameObject playerObj)
        {
            return CutsceneCameraAndHudGuard.CalculateObstacleFreeCamPos(focusPoint, idealCamPos, playerObj);
        }

        private void CompleteCutscene()
        {
            if (_cutsceneRoutine != null)
            {
                StopCoroutine(_cutsceneRoutine);
                _cutsceneRoutine = null;
            }

            _isCutscenePlaying = false;
            _skipHoldTimer = 0f;
            _guard.State.SkipHoldTimer = 0f;

            _guard.ExecuteIdempotentTeardown(
                forceWhenInactive: true,
                cleanupActors: CleanupCinematicActors,
                releaseLocks: () => ReleaseCutsceneRuntimeLocks("Night1Cutscene"),
                restoreClipPlanes: false,
                clearSubtitle: true,
                explicitCanvas: null,
                enforceDay0Suppression: false,
                fallbackGlobalFind: true);

            _guard.RecordStoryBeatAndFacts(NarrativeFactKey.Night1CutsceneCompleted, 2, "D1_NIGHT_START");
            _guard.HandOffActiveCutsceneServiceToOpening(this);

            OnCutsceneEnded?.Invoke();
            Debug.Log("[Night1CutsceneController] ✅ Night 1 Cutscene completed. Launching Wave 1 combat.");
            _onCompleteCallback?.Invoke();
            _onCompleteCallback = null;
        }

        private void CleanupCinematicActors()
        {
            if (_cinematicMutantActor != null)
            {
                CutsceneCameraAndHudGuard.SafeDestroy(_cinematicMutantActor);
                _cinematicMutantActor = null;
            }
            if (_soilBurstVfxObj != null)
            {
                CutsceneCameraAndHudGuard.SafeDestroy(_soilBurstVfxObj);
                _soilBurstVfxObj = null;
            }
            if (_gateMistVfxObj != null)
            {
                CutsceneCameraAndHudGuard.SafeDestroy(_gateMistVfxObj);
                _gateMistVfxObj = null;
            }
        }

        private void TriggerSoilBurstVFX(Vector3 position)
        {
            if (_soilBurstVfxObj != null) CutsceneCameraAndHudGuard.SafeDestroy(_soilBurstVfxObj);

            _soilBurstVfxObj = new GameObject("VFX_SoilBurst_Cinematic");
            _soilBurstVfxObj.transform.SetParent(transform, true);
            _soilBurstVfxObj.transform.position = position;

            var ps = _soilBurstVfxObj.AddComponent<ParticleSystem>();
            ConfigureUnscaledParticleSystem(ps);
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 1.0f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(5f, 10f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.35f);
            main.startColor = new Color(0.32f, 0.20f, 0.12f, 1.0f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 3.0f;

            var emission = ps.emission;
            emission.rateOverTime = 0;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0.0f, 40), new ParticleSystem.Burst(0.2f, 25) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 25f;
            shape.radius = 0.4f;

            var renderer = _soilBurstVfxObj.GetComponent<ParticleSystemRenderer>();
            if (_soilParticleMaterial == null)
            {
                Shader s = FindUnlitParticleShader();
                if (s != null)
                {
                    _soilParticleMaterial = new Material(s);
                    _soilParticleMaterial.color = new Color(0.36f, 0.22f, 0.14f, 1f);
                }
            }
            if (_soilParticleMaterial != null)
            {
                renderer.material = _soilParticleMaterial;
            }

            ps.Play();
        }

        private void TriggerGateMistVFX(Vector3 position)
        {
            if (_gateMistVfxObj != null) CutsceneCameraAndHudGuard.SafeDestroy(_gateMistVfxObj);

            _gateMistVfxObj = new GameObject("VFX_GateMist_Cinematic");
            _gateMistVfxObj.transform.SetParent(transform, true);
            _gateMistVfxObj.transform.position = position;

            var ps = _gateMistVfxObj.AddComponent<ParticleSystem>();
            ConfigureUnscaledParticleSystem(ps);
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.duration = 2.0f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.0f, 3.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(1.5f, 3.0f);
            main.startColor = new Color(0.12f, 0.16f, 0.18f, 0.45f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = -0.05f;

            var emission = ps.emission;
            emission.rateOverTime = 15;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(8f, 1f, 4f);

            var renderer = _gateMistVfxObj.GetComponent<ParticleSystemRenderer>();
            if (_mistParticleMaterial == null)
            {
                Shader s = FindUnlitParticleShader();
                if (s != null)
                {
                    _mistParticleMaterial = new Material(s);
                    _mistParticleMaterial.color = new Color(0.15f, 0.18f, 0.20f, 0.4f);
                }
            }
            if (_mistParticleMaterial != null)
            {
                renderer.material = _mistParticleMaterial;
            }

            ps.Play();
        }

        private static Shader FindUnlitParticleShader()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            return shader != null ? shader : Shader.Find("Sprites/Default");
        }

        private void SpawnCinematicMutant(Vector3 position)
        {
            if (_cinematicMutantActor != null) CutsceneCameraAndHudGuard.SafeDestroy(_cinematicMutantActor);

            GameObject prefab = Resources.Load<GameObject>("Enemies/Enemy_TuberMaw");
            if (prefab != null)
            {
                _cinematicMutantActor = Instantiate(prefab, position, Quaternion.Euler(0f, 160f, 0f));
                _cinematicMutantActor.transform.SetParent(transform, true);
                if (_cinematicMutantActor.TryGetComponent<MonoBehaviour>(out _))
                {
                    Collider[] colliders = _cinematicMutantActor.GetComponentsInChildren<Collider>();
                    for (int i = 0; i < colliders.Length; i++) colliders[i].enabled = false;
                    Rigidbody[] rbs = _cinematicMutantActor.GetComponentsInChildren<Rigidbody>();
                    for (int i = 0; i < rbs.Length; i++) rbs[i].isKinematic = true;
                }
            }
            else
            {
                _cinematicMutantActor = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                _cinematicMutantActor.name = "Cinematic_TuberMaw_Standin";
                _cinematicMutantActor.transform.SetParent(transform, true);
                _cinematicMutantActor.transform.position = position + Vector3.up * 0.5f;
                _cinematicMutantActor.transform.rotation = Quaternion.Euler(0f, 160f, 0f);
                if (_cinematicMutantActor.TryGetComponent<Renderer>(out var rend))
                {
                    rend.material.color = new Color(0.55f, 0.20f, 0.45f);
                }
                if (_cinematicMutantActor.TryGetComponent<Collider>(out var col))
                {
                    col.enabled = false;
                }
            }

            _cinematicMutantActor.transform.localScale = new Vector3(1f, 0.05f, 1f);
        }

        private void PlayOneShotClip(AudioClip clip, float volume)
        {
            if (audioSource == null || clip == null) return;
            audioSource.PlayOneShot(clip, volume);
        }

        public void SetGameplayHUDVisible(bool visible)
        {
            _guard.SetGameplayHudVisible(
                visible,
                explicitCanvas: null,
                enforceDay0Suppression: false,
                fallbackGlobalFind: true);
        }
    }
}
