using System;
using System.Collections.Generic;
using UnityEngine;
using FarmBeware.Core.Runtime;
using FeaturesCamera;
using FeaturesStoryline;
using FeaturesStoryline.Cutscenes;
using FeaturesStoryline.Data;
using FeaturesStoryline.UI;
using FeaturesTime;

namespace FeaturesStoryline.Core
{
    /// <summary>
    /// Shared Unity-facing guard coordinating camera override/restoration, HUD suppression,
    /// letterbox presentation, player/day DIP resolution, and exception-safe idempotent teardown
    /// across cinematic cutscene controllers.
    /// </summary>
    public sealed class CutsceneCameraAndHudGuard
    {
        private static readonly string[] GameplayHudPanelNames =
        {
            "HUD_HotbarPanel",
            "HUD_Hotbar",
            "HUD_CombatPhaseTracker",
            "HUD_BuffBar",
            "HUD_PlayerStatsPanel",
            "HUD_EnemyIndicators",
            "HUD_NightBrawlWaveTracker"
        };

        private static readonly string[] ModalPanelNames =
        {
            "BossIntroPanel",
            "StoryBannerPanel",
            "StoryDialoguePanel",
            "StoryOverlayPanel",
            "StoryDreamPanel"
        };

        private static readonly RaycastHit[] ProbeHitBuffer = new RaycastHit[32];

        private readonly List<GameObject> _hiddenHudPanels = new List<GameObject>(16);

        private CachedServiceRef<CutsceneLetterboxUI> _letterboxRef;
        private CachedServiceRef<StorylineUI> _storylineUiRef;
        private CachedServiceRef<BossIntroSequence> _bossIntroRef;
        private CachedServiceRef<IsometricCameraController> _isoCamRef;
        private CachedServiceRef<InventoryManagerUI> _inventoryUiRef;

        public CutscenePlaybackGuardModel State { get; } = new CutscenePlaybackGuardModel();

        public void ClearCaches()
        {
            _letterboxRef.Clear();
            _storylineUiRef.Clear();
            _bossIntroRef.Clear();
            _isoCamRef.Clear();
            _inventoryUiRef.Clear();
        }

        public CutsceneLetterboxUI ResolveLetterbox(bool allowCreate = true)
        {
            if (allowCreate)
            {
                return _letterboxRef.ResolveOrFallback(() => CutsceneLetterboxUI.Instance);
            }

            if (_letterboxRef.HasLiveValue)
            {
                return _letterboxRef.Resolve();
            }

            return CutsceneLetterboxUI.HasInstance ? CutsceneLetterboxUI.Instance : null;
        }

        public StorylineUI ResolveStorylineUI()
        {
            return _storylineUiRef.ResolveOrFallback(() =>
                StorylineUI.HasInstance ? StorylineUI.Instance : null);
        }

        public BossIntroSequence ResolveBossIntro()
        {
            return _bossIntroRef.ResolveOrFallback(() =>
                BossIntroSequence.HasInstance ? BossIntroSequence.Instance : null);
        }

        public IsometricCameraController ResolveIsoCamera()
        {
            return _isoCamRef.ResolveOrFallback(() => IsometricCameraController.Instance);
        }

        public InventoryManagerUI ResolveInventoryUI()
        {
            return _inventoryUiRef.ResolveOrFallback(() =>
                UnityEngine.Object.FindFirstObjectByType<InventoryManagerUI>());
        }

        public bool IsBossFocusActive()
        {
            var bossIntro = ResolveBossIntro();
            return bossIntro != null && bossIntro.IsBossFocusActive;
        }

        public int ResolveCurrentDay()
        {
            if (ServiceLocator.TryResolve<IDayNightClockReader>(out var clockReader) && clockReader != null)
            {
                return clockReader.CurrentDay;
            }

            if (ServiceLocator.TryResolve<ITimeService>(out var timeService) && timeService != null)
            {
                return timeService.CurrentDay;
            }

            if (DayNightTimeManager.Instance != null)
            {
                return DayNightTimeManager.Instance.CurrentDay;
            }

            if (TimeManager.Instance != null)
            {
                return TimeManager.Instance.currentDay;
            }

            return 0;
        }

        public IPlayerContext ResolveValidPlayerContext(bool isQuitting, bool isSceneLoaded)
        {
            if (ServiceLocator.TryResolve<IPlayerContext>(out var ctx) &&
                ctx is Component ctxComp &&
                ctxComp != null)
            {
                return ctx;
            }

            if (!Application.isPlaying || isQuitting || !isSceneLoaded)
            {
                return null;
            }

            GameObject playerObj = FindPlayerObject();
            if (playerObj != null && playerObj.TryGetComponent<IPlayerContext>(out var foundCtx))
            {
                return foundCtx;
            }

            return null;
        }

        public static GameObject FindPlayerObject()
        {
            GameObject tagged = GameObject.FindWithTag("Player");
            if (tagged != null)
            {
                return tagged;
            }

            return GameObject.Find("Player");
        }

        public static GameObject ResolvePlayerGameObject(IPlayerContext playerCtx)
        {
            if (playerCtx is Component comp && comp != null)
            {
                return comp.gameObject;
            }

            return FindPlayerObject();
        }

        public static AudioSource Ensure2DAudioSource(GameObject host, AudioSource existing)
        {
            if (existing != null)
            {
                return existing;
            }

            if (host == null)
            {
                return null;
            }

            if (!host.TryGetComponent<AudioSource>(out var src))
            {
                src = host.AddComponent<AudioSource>();
            }

            src.playOnAwake = false;
            src.spatialBlend = 0f;
            return src;
        }

        public static void SafeDestroy(GameObject go)
        {
            if (go == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(go);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        public static void DispatchCutscene(
            CutsceneId cutsceneId,
            Action onComplete,
            Action<Action> playOpening,
            Action<Action> playNight1)
        {
            if (!CutscenePlaybackGuardModel.TryResolveCutsceneDispatch(cutsceneId, out var target))
            {
                onComplete?.Invoke();
                return;
            }

            if (target == CutsceneDispatchTarget.Day0Opening)
            {
                playOpening?.Invoke(onComplete);
                return;
            }

            if (target == CutsceneDispatchTarget.Night1FirstRaid)
            {
                playNight1?.Invoke(onComplete);
                return;
            }

            var milestone = MilestoneCutsceneDirector.EnsureInstance();
            if (milestone == null)
            {
                onComplete?.Invoke();
                return;
            }

            if (target == CutsceneDispatchTarget.Day50Heartroot)
            {
                milestone.PlayDay50HeartrootCutscene(onComplete);
                return;
            }

            if (target == CutsceneDispatchTarget.Day100Regulator)
            {
                milestone.PlayDay100RegulatorEpilogueCutscene(onComplete);
                return;
            }

            onComplete?.Invoke();
        }

        public static bool IsMilestoneCutscenePlaying()
        {
            return MilestoneCutsceneDirector.Instance != null && MilestoneCutsceneDirector.Instance.IsPlaying;
        }

        public static bool TrySkipMilestoneCutscene()
        {
            if (MilestoneCutsceneDirector.Instance == null || !MilestoneCutsceneDirector.Instance.IsPlaying)
            {
                return false;
            }

            MilestoneCutsceneDirector.Instance.SkipActiveCutscene();
            return true;
        }

        public static void StepCameraLookInterpolated(
            Transform camTransform,
            Vector3 targetPos,
            Vector3 targetLook,
            float posSpeed,
            float rotSpeed,
            float deltaTime)
        {
            if (camTransform == null)
            {
                return;
            }

            camTransform.position = Vector3.Lerp(camTransform.position, targetPos, deltaTime * posSpeed);
            Vector3 dir = targetLook - camTransform.position;
            if (dir.sqrMagnitude > 0.001f)
            {
                camTransform.rotation = Quaternion.Slerp(camTransform.rotation, Quaternion.LookRotation(dir), deltaTime * rotSpeed);
            }
        }

        public void EnterCinematicCamera(float fieldOfView = 50f, float nearClip = -1f, float farClip = -1f)
        {
            if (ServiceLocator.TryResolve<ICameraService>(out var camSvc) && camSvc != null)
            {
                camSvc.SetMode(CameraMode.Cinematic);
            }

            Camera mainCam = CameraCacheUtility.Main;
            if (mainCam != null)
            {
                mainCam.orthographic = false;
                mainCam.fieldOfView = fieldOfView;
                if (nearClip > 0f)
                {
                    mainCam.nearClipPlane = nearClip;
                }
                if (farClip > 0f)
                {
                    mainCam.farClipPlane = farClip;
                }
            }

            State.MarkCameraOverridden();
        }

        public void RestoreGameplayCamera(bool restoreClipPlanes = false)
        {
            if (ServiceLocator.TryResolve<ICameraService>(out var camSvc) && camSvc != null)
            {
                camSvc.SetMode(CameraMode.Gameplay);
            }

            IsometricCameraController isoCam = ResolveIsoCamera();
            if (isoCam != null)
            {
                isoCam.SnapToTarget();
            }

            Camera mainCam = CameraCacheUtility.Main;
            if (mainCam != null)
            {
                bool isOrtho = true;
                float orthoSize = 6.0f;
                if (isoCam != null)
                {
                    isOrtho = isoCam.isOrthographic;
                    if (isoCam.orthographicSize > 0f)
                    {
                        orthoSize = isoCam.orthographicSize;
                    }
                }

                mainCam.orthographic = isOrtho;
                if (restoreClipPlanes)
                {
                    mainCam.orthographicSize = orthoSize;
                    mainCam.nearClipPlane = 0.08f;
                    mainCam.farClipPlane = 1000.0f;
                }
            }
        }

        public void CleanupMainCameraAnimator()
        {
            Camera mainCam = CameraCacheUtility.Main;
            if (mainCam == null)
            {
                return;
            }

            if (!mainCam.TryGetComponent<Animator>(out var anim) || anim == null)
            {
                return;
            }

            anim.enabled = false;
            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(anim);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(anim);
            }
        }

        public void ShowLetterbox(bool ensureStoryCards, float fadeDuration)
        {
            CutsceneLetterboxUI letterbox = ResolveLetterbox(allowCreate: true);
            if (letterbox == null)
            {
                return;
            }

            if (ensureStoryCards)
            {
                letterbox.EnsureStoryCardObjects();
            }

            letterbox.SetLetterboxVisible(true, fadeDuration);
            letterbox.SetSkipVisible(true);
            letterbox.UpdateSkipProgress(0f);
            State.MarkLetterboxShown();
        }

        public void SnapLetterboxHidden(bool clearSubtitle = false)
        {
            CutsceneLetterboxUI letterbox = ResolveLetterbox(allowCreate: false);
            if (letterbox == null)
            {
                return;
            }

            if (clearSubtitle)
            {
                letterbox.ClearSubtitle(0.1f);
            }

            letterbox.SnapLetterboxHidden();
        }

        public void SetSubtitle(string text, float fadeDuration = -1f)
        {
            CutsceneLetterboxUI letterbox = ResolveLetterbox(allowCreate: false);
            if (letterbox == null)
            {
                return;
            }

            if (fadeDuration >= 0f)
            {
                letterbox.SetSubtitle(text, fadeDuration);
            }
            else
            {
                letterbox.SetSubtitle(text);
            }
        }

        public void ClearSubtitle(float fadeDuration)
        {
            CutsceneLetterboxUI letterbox = ResolveLetterbox(allowCreate: false);
            if (letterbox != null)
            {
                letterbox.ClearSubtitle(fadeDuration);
            }
        }

        public void DismissActiveDialogueIfOpen()
        {
            StorylineUI ui = ResolveStorylineUI();
            if (ui != null)
            {
                ui.DismissDialogue();
            }
        }

        public void SuppressDialogueAndModals()
        {
            DismissActiveDialogueIfOpen();

            if (ServiceLocator.TryResolve<IModalStackService>(out var modalStack) && modalStack != null)
            {
                modalStack.CloseAll();
            }

            BossIntroSequence bossIntro = ResolveBossIntro();
            if (bossIntro != null)
            {
                bossIntro.HideImmediate();
            }
        }

        public void SyncHotbarVisibility()
        {
            InventoryManagerUI invUI = ResolveInventoryUI();
            if (invUI != null && invUI.playerHotbarContainer != null)
            {
                invUI.playerHotbarContainer.gameObject.SetActive(invUI.ShouldHotbarBeVisible());
            }
        }

        public void SetGameplayHudVisible(
            bool visible,
            Canvas explicitCanvas,
            bool enforceDay0Suppression,
            bool fallbackGlobalFind,
            bool allowSceneSearch = true)
        {
            bool canSearchScene = allowSceneSearch &&
                                  UnityEngine.SceneManagement.SceneManager.GetActiveScene().isLoaded;
            GameObject canvas = ResolveHudCanvasGameObject(explicitCanvas, fallbackGlobalFind, canSearchScene);

            if (visible && CutscenePlaybackGuardModel.ShouldSuppressGameplayHudOnRestore(ResolveCurrentDay(), enforceDay0Suppression))
            {
                visible = false;
            }

            if (!visible)
            {
                if (!canSearchScene)
                {
                    return;
                }

                HideGameplayHudPanels(canvas, fallbackGlobalFind, canSearchScene);
                State.MarkHudSuppressed();
                return;
            }

            RestoreGameplayHudPanels(canvas, fallbackGlobalFind, canSearchScene);
        }

        public void RecordStoryBeatAndFacts(NarrativeFactKey primaryFlag, int heartrootTruthLevel, string beatId)
        {
            if (ServiceLocator.TryResolve<INarrativeFactBoard>(out var facts) && facts != null)
            {
                facts.SetFact(primaryFlag, 1);
                facts.SetFact(NarrativeFactKey.HeartrootTruthLevel, heartrootTruthLevel);
            }
            else if (StorylineManager.Instance != null && StorylineManager.Instance.FactBoard != null)
            {
                StorylineManager.Instance.FactBoard.SetFact(primaryFlag, 1);
                StorylineManager.Instance.FactBoard.SetFact(NarrativeFactKey.HeartrootTruthLevel, heartrootTruthLevel);
            }

            if (string.IsNullOrEmpty(beatId))
            {
                return;
            }

            if (ServiceLocator.TryResolve<IStorylineDispatcher>(out var dispatcher) && dispatcher != null)
            {
                dispatcher.RecordBeatTriggered(beatId);
            }
            else if (ServiceLocator.TryResolve<IStorylineService>(out var storySvc) && storySvc != null)
            {
                storySvc.RecordBeatTriggered(beatId);
            }
            else if (StorylineManager.Instance != null)
            {
                StorylineManager.Instance.RecordBeatTriggered(beatId);
            }
        }

        public void HandOffActiveCutsceneServiceToOpening(ICutsceneService currentController)
        {
            if (ServiceLocator.TryResolve<ICutsceneService>(out var registered) &&
                ReferenceEquals(registered, currentController))
            {
                if (OpeningCutsceneController.HasInstance && OpeningCutsceneController.Instance != null)
                {
                    ServiceLocator.Register<ICutsceneService>(OpeningCutsceneController.Instance);
                }
                else
                {
                    ServiceLocator.Unregister<ICutsceneService>();
                }
            }
        }

        public CutsceneTeardownPlan ExecuteIdempotentTeardown(
            bool forceWhenInactive,
            Action cleanupActors,
            Action releaseLocks,
            bool restoreClipPlanes,
            bool clearSubtitle,
            Canvas explicitCanvas,
            bool enforceDay0Suppression,
            bool fallbackGlobalFind,
            bool allowSceneSearch = true)
        {
            var plan = State.BeginIdempotentExit(forceWhenInactive);
            if (!plan.ShouldRunExit)
            {
                return plan;
            }

            try
            {
                cleanupActors?.Invoke();
            }
            finally
            {
                try
                {
                    if (plan.HideLetterbox || forceWhenInactive)
                    {
                        SnapLetterboxHidden(clearSubtitle);
                    }
                }
                finally
                {
                    try
                    {
                        if (plan.RestoreHud || forceWhenInactive)
                        {
                            SetGameplayHudVisible(true, explicitCanvas, enforceDay0Suppression, fallbackGlobalFind, allowSceneSearch);
                        }
                    }
                    finally
                    {
                        try
                        {
                            if (plan.RestoreCamera || forceWhenInactive)
                            {
                                RestoreGameplayCamera(restoreClipPlanes);
                            }
                        }
                        finally
                        {
                            if (plan.ReleaseLock || forceWhenInactive)
                            {
                                releaseLocks?.Invoke();
                            }
                        }
                    }
                }
            }

            return plan;
        }

        public static Vector3 CalculateObstacleFreeCamPos(Vector3 focusPoint, Vector3 idealCamPos, GameObject playerObj)
        {
            Vector3 offset = idealCamPos - focusPoint;
            float maxDist = offset.magnitude;
            if (maxDist < 0.05f)
            {
                return idealCamPos;
            }

            Vector3 dir = offset / maxDist;
            int mask = ~LayerMask.GetMask("Ignore Raycast", "UI", "TransparentFX", "PreviewLayer");

            float closestValidDist = SphereCastClosestIgnoringPlayer(focusPoint, 0.18f, dir, maxDist, mask, playerObj);

            if (closestValidDist >= 1.25f && closestValidDist >= maxDist * 0.85f)
            {
                return idealCamPos;
            }

            Vector3 bestPos = Vector3.zero;
            float bestClearance = 0f;
            float bestScore = -9999f;
            Vector3 idealHorizDir = new Vector3(dir.x, 0f, dir.z).normalized;
            if (idealHorizDir.sqrMagnitude < 0.001f)
            {
                idealHorizDir = Vector3.forward;
            }

            for (int i = 0; i < 16; i++)
            {
                float rad = (i * 22.5f) * Mathf.Deg2Rad;
                Vector3 horizDir = new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad));
                Vector3 testDir = (horizDir + Vector3.up * 0.35f).normalized;
                float testDist = Mathf.Max(1.80f, maxDist);

                float candClearance = SphereCastClosestIgnoringPlayer(focusPoint, 0.18f, testDir, testDist, mask, playerObj);
                if (candClearance >= 1.15f)
                {
                    float alignment = Vector3.Dot(horizDir, idealHorizDir);
                    float score = candClearance + alignment * 0.6f;
                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestClearance = candClearance;
                        bestPos = focusPoint + testDir * (candClearance - 0.15f);
                    }
                }
            }

            if (bestScore > -9990f && bestClearance >= 1.15f)
            {
                return bestPos;
            }

            Vector3 highAngleFallback = focusPoint + Vector3.up * 1.85f + idealHorizDir * 0.50f;
            float highHitDist = SphereCastClosestIgnoringPlayer(
                focusPoint,
                0.15f,
                (highAngleFallback - focusPoint).normalized,
                1.90f,
                mask,
                playerObj);

            if (highHitDist >= 1.90f)
            {
                return highAngleFallback;
            }

            float safeDist = Mathf.Clamp(closestValidDist - 0.20f, 0.35f, maxDist);
            return focusPoint + dir * safeDist;
        }

        private static float SphereCastClosestIgnoringPlayer(
            Vector3 origin,
            float radius,
            Vector3 direction,
            float maxDistance,
            int layerMask,
            GameObject playerObj)
        {
            int count = Physics.SphereCastNonAlloc(
                origin,
                radius,
                direction,
                ProbeHitBuffer,
                maxDistance,
                layerMask,
                QueryTriggerInteraction.Ignore);

            float closest = maxDistance;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = ProbeHitBuffer[i];
                if (hit.collider == null)
                {
                    continue;
                }

                if (playerObj != null &&
                    (hit.collider.gameObject == playerObj || hit.collider.transform.IsChildOf(playerObj.transform)))
                {
                    continue;
                }

                if (hit.distance < closest)
                {
                    closest = hit.distance;
                }
            }

            return closest;
        }

        private GameObject ResolveHudCanvasGameObject(Canvas explicitCanvas, bool fallbackGlobalFind, bool canSearchScene)
        {
            if (explicitCanvas != null)
            {
                return explicitCanvas.gameObject;
            }

            CutsceneLetterboxUI letterbox = ResolveLetterbox(allowCreate: false);
            if (letterbox != null && letterbox.TargetCanvas != null)
            {
                return letterbox.TargetCanvas.gameObject;
            }

            if (!canSearchScene)
            {
                return null;
            }

            if (fallbackGlobalFind)
            {
                GameObject testCanvas = GameObject.Find("Test_UI_Canvas");
                if (testCanvas != null) return testCanvas;

                GameObject uiCanvas = GameObject.Find("UI_Canvas");
                if (uiCanvas != null) return uiCanvas;

                return GameObject.Find("_UI/UI_Canvas");
            }

            return GameObject.Find("UI_Canvas");
        }

        private void HideGameplayHudPanels(GameObject canvas, bool fallbackGlobalFind, bool canSearchScene)
        {
            if (!canSearchScene)
            {
                return;
            }

            DayTransitionUI dayTransition = UnityEngine.Object.FindFirstObjectByType<DayTransitionUI>(FindObjectsInactive.Include);
            if (dayTransition != null && dayTransition.IsPlayingTransition)
            {
                dayTransition.CancelTransition();
            }

            _hiddenHudPanels.Clear();

            for (int i = 0; i < GameplayHudPanelNames.Length; i++)
            {
                Transform panelTransform = FindHudPanelTransform(canvas, GameplayHudPanelNames[i], fallbackGlobalFind, canSearchScene);
                if (panelTransform != null && panelTransform.gameObject.activeSelf)
                {
                    _hiddenHudPanels.Add(panelTransform.gameObject);
                    panelTransform.gameObject.SetActive(false);
                }
            }

            InventoryManagerUI invUI = ResolveInventoryUI();
            if (invUI != null && invUI.playerHotbarContainer != null)
            {
                invUI.playerHotbarContainer.gameObject.SetActive(false);
            }

            GameObject hudHost = GameObject.Find("VehicleDrivingHUD_Host");
            if (hudHost != null && hudHost.TryGetComponent<ICutsceneSuppressibleHud>(out var hostHud))
            {
                hostHud.SnapHidden();
            }

            Canvas[] allCanvases = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < allCanvases.Length; i++)
            {
                Canvas currentCanvas = allCanvases[i];
                if (currentCanvas == null)
                {
                    continue;
                }

                if (currentCanvas.gameObject.name == "VehicleDrivingCanvas")
                {
                    if (currentCanvas.TryGetComponent<ICutsceneSuppressibleHud>(out var canvasHud))
                    {
                        canvasHud.SnapHidden();
                    }

                    currentCanvas.gameObject.SetActive(false);
                    currentCanvas.enabled = false;
                    if (currentCanvas.TryGetComponent<CanvasGroup>(out var driveCg))
                    {
                        driveCg.alpha = 0f;
                    }
                }

                for (int m = 0; m < ModalPanelNames.Length; m++)
                {
                    Transform modalTransform = currentCanvas.transform.Find(ModalPanelNames[m]);
                    if (modalTransform != null)
                    {
                        modalTransform.gameObject.SetActive(false);
                        if (modalTransform.TryGetComponent<CanvasGroup>(out var modalCg))
                        {
                            modalCg.alpha = 0f;
                            modalCg.blocksRaycasts = false;
                            modalCg.interactable = false;
                        }
                    }
                }
            }

            SuppressDialogueAndModals();
        }

        private void RestoreGameplayHudPanels(GameObject canvas, bool fallbackGlobalFind, bool canSearchScene)
        {
            for (int i = 0; i < _hiddenHudPanels.Count; i++)
            {
                GameObject panel = _hiddenHudPanels[i];
                if (panel != null && panel.scene.isLoaded)
                {
                    panel.SetActive(true);
                }
            }
            _hiddenHudPanels.Clear();

            if (!canSearchScene)
            {
                return;
            }

            for (int i = 0; i < GameplayHudPanelNames.Length; i++)
            {
                Transform panelTransform = FindHudPanelTransform(canvas, GameplayHudPanelNames[i], fallbackGlobalFind, canSearchScene);
                if (panelTransform != null && !panelTransform.gameObject.activeSelf)
                {
                    panelTransform.gameObject.SetActive(true);
                }
            }

            SyncHotbarVisibility();
        }

        private static Transform FindHudPanelTransform(GameObject canvas, string panelName, bool fallbackGlobalFind, bool canSearchScene)
        {
            if (canvas != null)
            {
                Transform child = canvas.transform.Find(panelName);
                if (child != null)
                {
                    return child;
                }
            }

            if (fallbackGlobalFind && canSearchScene)
            {
                GameObject found = GameObject.Find(panelName);
                if (found != null)
                {
                    return found.transform;
                }
            }

            return null;
        }
    }
}
