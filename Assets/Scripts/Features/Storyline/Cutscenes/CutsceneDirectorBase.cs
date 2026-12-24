using System;
using UnityEngine;
using UnityEngine.InputSystem;
using FarmBeware.Core.Runtime;
using FeaturesCamera;
using FeaturesTime;

namespace FeaturesStoryline.Cutscenes
{
    /// <summary>
    /// Unified base adapter for all V0.5 in-engine and Timeline cutscenes.
    /// Enforces deterministic runtime lock acquisition/release (Time pause, PauseLock,
    /// PauseMenuBlock, Player input lock, AnimatorUpdateMode preservation), uniform
    /// 0.75s hold-to-skip / ESC instant-skip input, and leak-proof OnDisable teardown.
    /// </summary>
    public abstract class CutsceneDirectorBase : MonoBehaviour
    {
        public const float DefaultSkipHoldThreshold = 0.75f;

        [Header("Unified Cutscene Skip")]
        [SerializeField] protected float skipHoldThreshold = DefaultSkipHoldThreshold;

        /// <summary>Normalized hold-to-skip duration (0.75s) across all cutscenes.</summary>
        public float SkipHoldThreshold => skipHoldThreshold;

        internal float SkipHoldThresholdInternal
        {
            get => skipHoldThreshold;
            set => skipHoldThreshold = value;
        }

        internal void InvokeOnEnableForTests() => OnEnable();

        protected virtual void Awake()
        {
            // Normalize legacy scene overrides (e.g. 1.0f / 0.5f) to unified V0.5 threshold.
            skipHoldThreshold = DefaultSkipHoldThreshold;
        }

        protected virtual void OnEnable()
        {
            skipHoldThreshold = DefaultSkipHoldThreshold;
        }

        private bool _hasAcquiredLocks = false;
        private string _activeLockId = null;
        private bool _wasTimePausedBeforeCutscene = false;
        private Animator _cachedPlayerAnimator = null;
        private AnimatorUpdateMode _originalAnimatorUpdateMode = AnimatorUpdateMode.Normal;
        private bool _capturedAnimatorMode = false;

        /// <summary>
        /// Frame delta for cutscene playback that respects the Pause Menu while remaining
        /// independent of gameplay Time.timeScale = 0f.
        /// </summary>
        protected static float GetCutsceneDeltaTime()
        {
            return UIModalHelper.HasPauseLock("PauseMenu") ? 0f : Time.unscaledDeltaTime;
        }

        /// <summary>
        /// Configures a ParticleSystem to advance on unscaled time while Time.timeScale is paused.
        /// </summary>
        protected static void ConfigureUnscaledParticleSystem(ParticleSystem ps)
        {
            if (ps == null) return;
            var main = ps.main;
            main.useUnscaledTime = true;
        }

        /// <summary>
        /// Acquires all runtime safety locks atomically before starting a cutscene.
        /// </summary>
        protected void AcquireCutsceneRuntimeLocks(string lockId, GameObject playerObj = null)
        {
            if (_hasAcquiredLocks) return;

            _activeLockId = string.IsNullOrEmpty(lockId) ? "Cutscene" : lockId;
            _hasAcquiredLocks = true;

            if (DayNightTimeManager.Instance != null)
            {
                _wasTimePausedBeforeCutscene = DayNightTimeManager.Instance.IsPaused;
                DayNightTimeManager.Instance.SetPaused(true);
            }
            else
            {
                _wasTimePausedBeforeCutscene = false;
            }

            UIModalHelper.AddPauseLock(_activeLockId);
            UIModalHelper.AddPauseMenuBlock(_activeLockId);

            var playerCtx = ServiceLocator.Resolve<IPlayerContext>();
            if (playerCtx != null && (playerCtx as Component) != null)
            {
                playerCtx.AddInputLock(_activeLockId);
            }
            else if (playerObj != null && playerObj.TryGetComponent<IPlayerContext>(out var objCtx))
            {
                objCtx.AddInputLock(_activeLockId);
            }

            GameObject targetPlayer = playerObj != null ? playerObj : (playerCtx as Component)?.gameObject;
            if (targetPlayer == null) targetPlayer = GameObject.FindWithTag("Player");
            if (targetPlayer == null) targetPlayer = GameObject.Find("Player");
            if (targetPlayer != null)
            {
                _cachedPlayerAnimator = targetPlayer.GetComponentInChildren<Animator>();
                if (_cachedPlayerAnimator != null)
                {
                    _originalAnimatorUpdateMode = _cachedPlayerAnimator.updateMode;
                    _capturedAnimatorMode = true;
                    _cachedPlayerAnimator.updateMode = AnimatorUpdateMode.UnscaledTime;
                }
            }
        }

        /// <summary>
        /// Idempotently releases all runtime safety locks and restores original Animator &amp; time state.
        /// Safe to call from finally blocks, skip handlers, and OnDisable/OnDestroy.
        /// </summary>
        protected void ReleaseCutsceneRuntimeLocks(string lockId = null, GameObject playerObj = null)
        {
            string resolvedLockId = !string.IsNullOrEmpty(lockId) ? lockId : (_activeLockId ?? "Cutscene");

            if (_capturedAnimatorMode && _cachedPlayerAnimator != null)
            {
                _cachedPlayerAnimator.updateMode = _originalAnimatorUpdateMode;
            }
            _capturedAnimatorMode = false;
            _cachedPlayerAnimator = null;

            var playerCtx = ServiceLocator.Resolve<IPlayerContext>();
            if (playerCtx != null && (playerCtx as Component) != null)
            {
                playerCtx.RemoveInputLock(resolvedLockId);
            }
            else if (playerObj != null && playerObj.TryGetComponent<IPlayerContext>(out var objCtx))
            {
                objCtx.RemoveInputLock(resolvedLockId);
            }

            UIModalHelper.RemovePauseMenuBlock(resolvedLockId);
            UIModalHelper.RemovePauseLock(resolvedLockId);

            if (_hasAcquiredLocks && DayNightTimeManager.Instance != null)
            {
                DayNightTimeManager.Instance.SetPaused(_wasTimePausedBeforeCutscene);
            }

            _hasAcquiredLocks = false;
            _activeLockId = null;
        }

        /// <summary>
        /// Evaluates ESC instant-skip and Space/LMB hold-to-skip against the unified threshold.
        /// </summary>
        protected void UpdateStandardSkipInput(ref float skipHoldTimer, Action onSkip)
        {
            if (UIModalHelper.HasPauseLock("PauseMenu")) return;

            bool instantSkip = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
            if (instantSkip)
            {
                onSkip?.Invoke();
                return;
            }

            bool isHolding = (Keyboard.current != null && Keyboard.current.spaceKey.isPressed) ||
                             (Mouse.current != null && Mouse.current.leftButton.isPressed);

            float threshold = Mathf.Max(0.1f, skipHoldThreshold);
            float dt = GetCutsceneDeltaTime();

            if (isHolding)
            {
                skipHoldTimer += dt;
                float progress = Mathf.Clamp01(skipHoldTimer / threshold);
                if (CutsceneLetterboxUI.HasInstance && CutsceneLetterboxUI.Instance != null)
                {
                    CutsceneLetterboxUI.Instance.UpdateSkipProgress(progress);
                }

                if (skipHoldTimer >= threshold)
                {
                    onSkip?.Invoke();
                }
            }
            else if (skipHoldTimer > 0f)
            {
                skipHoldTimer = Mathf.MoveTowards(skipHoldTimer, 0f, dt * 4f);
                float progress = Mathf.Clamp01(skipHoldTimer / threshold);
                if (CutsceneLetterboxUI.HasInstance && CutsceneLetterboxUI.Instance != null)
                {
                    CutsceneLetterboxUI.Instance.UpdateSkipProgress(progress);
                }
            }
        }

        /// <summary>
        /// Restores Gameplay camera mode, orthographic projection, and target snap safely.
        /// </summary>
        protected static void RestoreGameplayCameraSafe()
        {
            var cam = ServiceLocator.Resolve<ICameraService>();
            if (cam != null)
            {
                cam.SetMode(CameraMode.Gameplay);
            }
            if (IsometricCameraController.Instance != null)
            {
                IsometricCameraController.Instance.SnapToTarget();
            }

            var mainCam = CameraCacheUtility.Main;
            if (mainCam != null)
            {
                bool isOrtho = true;
                float orthoSize = 6.0f;
                if (IsometricCameraController.Instance != null)
                {
                    isOrtho = IsometricCameraController.Instance.isOrthographic;
                    if (IsometricCameraController.Instance.orthographicSize > 0f)
                    {
                        orthoSize = IsometricCameraController.Instance.orthographicSize;
                    }
                }
                mainCam.orthographic = isOrtho;
                mainCam.orthographicSize = orthoSize;
                mainCam.nearClipPlane = 0.08f;
                mainCam.farClipPlane = 1000.0f;
            }
        }

        /// <summary>
        /// Hook invoked by OnDisable/OnDestroy to guarantee zero state leaks if disabled mid-cutscene.
        /// </summary>
        protected abstract void ForceTeardownIfActive();

        protected virtual void OnDisable()
        {
            ForceTeardownIfActive();
        }
    }
}
