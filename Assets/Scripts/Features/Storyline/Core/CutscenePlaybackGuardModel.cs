using FarmBeware.Core.Runtime;

namespace FeaturesStoryline.Core
{
    /// <summary>
    /// Normalized dispatch targets for canonical V0.5 cutscenes.
    /// </summary>
    public enum CutsceneDispatchTarget : byte
    {
        None = 0,
        Day0Opening = 1,
        Night1FirstRaid = 2,
        Day50Heartroot = 3,
        Day100Regulator = 4
    }

    /// <summary>
    /// Captures which subsystems require restoration during an idempotent cutscene exit.
    /// </summary>
    public readonly struct CutsceneTeardownPlan
    {
        public readonly bool ShouldRunExit;
        public readonly bool ReleaseLock;
        public readonly bool RestoreCamera;
        public readonly bool RestoreHud;
        public readonly bool HideLetterbox;
        public readonly string LockId;

        public CutsceneTeardownPlan(
            bool shouldRunExit,
            bool releaseLock,
            bool restoreCamera,
            bool restoreHud,
            bool hideLetterbox,
            string lockId)
        {
            ShouldRunExit = shouldRunExit;
            ReleaseLock = releaseLock;
            RestoreCamera = restoreCamera;
            RestoreHud = restoreHud;
            HideLetterbox = hideLetterbox;
            LockId = lockId;
        }
    }

    /// <summary>
    /// Result of evaluating skip input for a single cutscene frame.
    /// </summary>
    public readonly struct SkipHoldEvalResult
    {
        public readonly bool Triggered;
        public readonly float Progress;
        public readonly bool ShouldUpdateGauge;

        public SkipHoldEvalResult(bool triggered, float progress, bool shouldUpdateGauge)
        {
            Triggered = triggered;
            Progress = progress;
            ShouldUpdateGauge = shouldUpdateGauge;
        }
    }

    /// <summary>
    /// Pure C# Zero-GC state machine tracking cutscene playback, guard flags,
    /// idempotent exit planning, hold-to-skip gauge math, and OCP dispatch lookup.
    /// </summary>
    public sealed class CutscenePlaybackGuardModel
    {
        private static readonly CutsceneDispatchTarget[] DispatchTable =
        {
            CutsceneDispatchTarget.Day0Opening,
            CutsceneDispatchTarget.Night1FirstRaid,
            CutsceneDispatchTarget.Day50Heartroot,
            CutsceneDispatchTarget.Day100Regulator
        };

        public bool IsActive { get; private set; }
        public bool HasLockToken { get; private set; }
        public bool HasCameraOverride { get; private set; }
        public bool HasHudSuppressed { get; private set; }
        public bool HasLetterboxActive { get; private set; }
        public string ActiveLockId { get; private set; }
        public float SkipHoldTimer { get; set; }

        public bool TryBeginSession(string lockId)
        {
            if (IsActive)
            {
                return false;
            }

            IsActive = true;
            ActiveLockId = string.IsNullOrEmpty(lockId) ? "Cutscene" : lockId;
            HasLockToken = false;
            HasCameraOverride = false;
            HasHudSuppressed = false;
            HasLetterboxActive = false;
            SkipHoldTimer = 0f;
            return true;
        }

        public void MarkLockAcquired()
        {
            HasLockToken = true;
        }

        public void MarkCameraOverridden()
        {
            HasCameraOverride = true;
        }

        public void MarkHudSuppressed()
        {
            HasHudSuppressed = true;
        }

        public void MarkLetterboxShown()
        {
            HasLetterboxActive = true;
        }

        public CutsceneTeardownPlan BeginIdempotentExit(bool forceWhenInactive = false)
        {
            bool hasAnyFlag = HasLockToken || HasCameraOverride || HasHudSuppressed || HasLetterboxActive;
            if (!IsActive && !forceWhenInactive && !hasAnyFlag)
            {
                return default;
            }

            var plan = new CutsceneTeardownPlan(
                shouldRunExit: true,
                releaseLock: HasLockToken || forceWhenInactive,
                restoreCamera: HasCameraOverride || forceWhenInactive,
                restoreHud: HasHudSuppressed || forceWhenInactive,
                hideLetterbox: HasLetterboxActive || forceWhenInactive,
                lockId: ActiveLockId);

            IsActive = false;
            HasLockToken = false;
            HasCameraOverride = false;
            HasHudSuppressed = false;
            HasLetterboxActive = false;
            ActiveLockId = null;
            SkipHoldTimer = 0f;
            return plan;
        }

        public SkipHoldEvalResult EvaluateSkipHold(
            float deltaTime,
            float threshold,
            bool instantSkipPressed,
            bool isHolding,
            bool isPauseMenuLocked)
        {
            if (isPauseMenuLocked)
            {
                return default;
            }

            if (instantSkipPressed)
            {
                return new SkipHoldEvalResult(triggered: true, progress: 1f, shouldUpdateGauge: false);
            }

            float effectiveThreshold = threshold > 0.1f ? threshold : 0.1f;
            float dt = deltaTime > 0f ? deltaTime : 0f;

            if (isHolding)
            {
                SkipHoldTimer += dt;
                float progress = Clamp01(SkipHoldTimer / effectiveThreshold);
                bool triggered = SkipHoldTimer >= effectiveThreshold;
                return new SkipHoldEvalResult(triggered, progress, shouldUpdateGauge: true);
            }

            if (SkipHoldTimer > 0f)
            {
                float decayStep = dt * 4f;
                SkipHoldTimer = SkipHoldTimer > decayStep ? SkipHoldTimer - decayStep : 0f;
                float progress = Clamp01(SkipHoldTimer / effectiveThreshold);
                return new SkipHoldEvalResult(triggered: false, progress, shouldUpdateGauge: true);
            }

            return default;
        }

        public static bool ShouldSuppressGameplayHudOnRestore(int currentDay, bool enforceDay0Suppression)
        {
            return enforceDay0Suppression && currentDay == 0;
        }

        public static bool TryResolveCutsceneDispatch(CutsceneId id, out CutsceneDispatchTarget target)
        {
            int index = (int)id;
            if ((uint)index < (uint)DispatchTable.Length)
            {
                target = DispatchTable[index];
                return target != CutsceneDispatchTarget.None;
            }

            target = CutsceneDispatchTarget.None;
            return false;
        }

        private static float Clamp01(float value)
        {
            if (value <= 0f) return 0f;
            if (value >= 1f) return 1f;
            return value;
        }
    }
}
