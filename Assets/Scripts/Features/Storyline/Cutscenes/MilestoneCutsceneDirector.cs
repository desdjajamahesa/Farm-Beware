using System;
using System.Collections;
using UnityEngine;
using FarmBeware.Core.Runtime;

namespace FeaturesStoryline.Cutscenes
{
    /// <summary>
    /// In-engine camera choreography + letterbox director for V0.5 100-Day campaign milestones:
    /// Cutscene #3 (Day 50 Heartroot Discovery) and Cutscene #4 (Day 100 Regulator Epilogue).
    /// Lazy-bootstrapped at runtime so MainScene.unity requires no manual Inspector wiring.
    /// </summary>
    public class MilestoneCutsceneDirector : CutsceneDirectorBase
    {
        public static MilestoneCutsceneDirector Instance { get; private set; }

        private CutsceneLetterboxUI _letterbox;
        private Coroutine _activeRoutine;
        private Action _onCompleteCallback;
        private CutsceneId _activeCutsceneId;
        private bool _isPlaying;
        private bool _skipRequested;
        private float _skipHoldTimer;

        /// <summary>Whether either Day 50 or Day 100 milestone cutscene is currently active.</summary>
        public bool IsPlaying => _isPlaying;

        /// <summary>
        /// Returns existing scene instance or lazily creates a dedicated director component at runtime.
        /// </summary>
        public static MilestoneCutsceneDirector EnsureInstance()
        {
            if (Instance != null) return Instance;

            var found = FindAnyObjectByType<MilestoneCutsceneDirector>(FindObjectsInactive.Include);
            if (found != null)
            {
                Instance = found;
                return Instance;
            }

            if (!Application.isPlaying) return null;

            GameObject host = new GameObject("MilestoneCutsceneDirector");
            Instance = host.AddComponent<MilestoneCutsceneDirector>();
            return Instance;
        }

        protected override void Awake()
        {
            base.Awake();
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
        }

        private void OnDestroy()
        {
            ForceTeardownIfActive();
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (!_isPlaying) return;
            UpdateStandardSkipInput(ref _skipHoldTimer, SkipActiveCutscene);
        }

        /// <summary>Plays Cutscene #3: Day 50 Heartroot Chamber Discovery.</summary>
        public void PlayDay50HeartrootCutscene(Action onComplete = null)
        {
            StartMilestoneCutscene(CutsceneId.Day50HeartrootDiscovery, onComplete);
        }

        /// <summary>Plays Cutscene #4: Day 100 Heartroot Regulator Epilogue (unlocks Day 101+ Endless).</summary>
        public void PlayDay100RegulatorEpilogueCutscene(Action onComplete = null)
        {
            StartMilestoneCutscene(CutsceneId.Day100RegulatorEpilogue, onComplete);
        }

        /// <summary>Immediately skips whichever milestone cutscene is currently playing.</summary>
        public void SkipActiveCutscene()
        {
            if (!_isPlaying) return;
            _skipRequested = true;
        }

        private void StartMilestoneCutscene(CutsceneId id, Action onComplete)
        {
            if (!Application.isPlaying)
            {
                onComplete?.Invoke();
                return;
            }

            if (_isPlaying)
            {
                SkipActiveCutscene();
                ForceTeardownIfActive();
            }

            _activeCutsceneId = id;
            _onCompleteCallback = onComplete;
            _isPlaying = true;
            _skipRequested = false;
            _skipHoldTimer = 0f;

            if (OpeningCutsceneController.HasInstance && OpeningCutsceneController.Instance != null)
            {
                OpeningCutsceneController.Instance.NotifyCutsceneStarted();
            }

            _activeRoutine = StartCoroutine(id == CutsceneId.Day50HeartrootDiscovery
                ? RoutineDay50Heartroot()
                : RoutineDay100RegulatorEpilogue());
        }

        private IEnumerator RoutineDay50Heartroot()
        {
            string lockId = "Day50HeartrootCutscene";
            AcquireCutsceneRuntimeLocks(lockId);
            EnsureLetterbox();

            Vector3 playerPos = GetPlayerFocusPoint();
            EnterCinematicCamera();

            try
            {
                if (_letterbox != null)
                {
                    _letterbox.SetLetterboxVisible(true, 0.45f);
                    _letterbox.SetSkipVisible(true);
                    _letterbox.SetSubtitle("Day 50 — The Greenhollow Seal cracks open, baring the pulsing Heartroot below...", 0.3f);
                }

                yield return RoutineMoveCamera(
                    playerPos + new Vector3(-2.5f, 6.2f, -5.5f),
                    playerPos + Vector3.up * 0.8f,
                    3.2f);
                if (_skipRequested) yield break;

                if (_letterbox != null)
                {
                    _letterbox.SetSubtitle("Ucup: \"Grandfather's journal was right... the Heartroot isn't poisoned. Its Stone Regulator has fractured.\"", 0.3f);
                }

                yield return RoutineMoveCamera(
                    playerPos + new Vector3(3.0f, 5.4f, -4.8f),
                    playerPos + Vector3.up * 0.9f,
                    3.6f);
                if (_skipRequested) yield break;

                if (_letterbox != null)
                {
                    _letterbox.SetSubtitle("Hold the valley until Day 100, break The Ranger's grip, and mend the Regulator.", 0.3f);
                }

                yield return WaitCutsceneSeconds(3.0f);
            }
            finally
            {
                CompleteAndTeardown(lockId);
            }
        }

        private IEnumerator RoutineDay100RegulatorEpilogue()
        {
            string lockId = "Day100RegulatorEpilogue";
            AcquireCutsceneRuntimeLocks(lockId);
            EnsureLetterbox();

            Vector3 playerPos = GetPlayerFocusPoint();
            EnterCinematicCamera();

            try
            {
                if (_letterbox != null)
                {
                    _letterbox.SetLetterboxVisible(true, 0.45f);
                    _letterbox.SetSkipVisible(true);
                    _letterbox.SetSubtitle("With The Ranger defeated, Ucup sets the final Heartroot Regulator stone back in place.", 0.3f);
                }

                yield return RoutineMoveCamera(
                    playerPos + new Vector3(0f, 5.8f, -5.2f),
                    playerPos + Vector3.up * 1.0f,
                    3.4f);
                if (_skipRequested) yield break;

                if (_letterbox != null)
                {
                    _letterbox.SetSubtitle("Sapphire light sweeps across Greenhollow's terraces. The crimson storm clears from the ridge.", 0.3f);
                }

                yield return RoutineMoveCamera(
                    playerPos + new Vector3(-2.0f, 8.2f, -7.8f),
                    playerPos + Vector3.up * 1.0f,
                    3.5f);
                if (_skipRequested) yield break;

                if (_letterbox != null)
                {
                    _letterbox.SetSubtitle("Grandfather's homestead is whole again—and Day 101+ Endless Free-Farm lies wide open ahead.", 0.3f);
                }

                yield return WaitCutsceneSeconds(3.2f);
            }
            finally
            {
                CompleteAndTeardown(lockId);
            }
        }

        private Vector3 GetPlayerFocusPoint()
        {
            var playerCtx = ServiceLocator.Resolve<IPlayerContext>();
            if (playerCtx != null && (playerCtx as Component) != null)
            {
                return (playerCtx as Component).transform.position;
            }
            var playerGo = GameObject.FindWithTag("Player");
            if (playerGo == null) playerGo = GameObject.Find("Player");
            return playerGo != null ? playerGo.transform.position : Vector3.zero;
        }

        private void EnterCinematicCamera()
        {
            var cam = ServiceLocator.Resolve<ICameraService>();
            if (cam != null)
            {
                cam.SetMode(CameraMode.Cinematic);
            }
            var mainCam = CameraCacheUtility.Main;
            if (mainCam != null)
            {
                mainCam.orthographic = false;
                mainCam.fieldOfView = 50f;
                mainCam.nearClipPlane = 0.3f;
                mainCam.farClipPlane = 1000f;
            }
        }

        private IEnumerator RoutineMoveCamera(Vector3 targetPos, Vector3 lookTarget, float duration)
        {
            var mainCam = CameraCacheUtility.Main;
            Transform camTransform = mainCam != null ? mainCam.transform : null;
            Vector3 startPos = camTransform != null ? camTransform.position : targetPos;
            Quaternion startRot = camTransform != null ? camTransform.rotation : Quaternion.identity;
            Vector3 dir = lookTarget - targetPos;
            Quaternion endRot = dir.sqrMagnitude > 0.001f ? Quaternion.LookRotation(dir) : startRot;

            float elapsed = 0f;
            while (elapsed < duration && !_skipRequested)
            {
                float dt = GetCutsceneDeltaTime();
                elapsed += dt;
                float t = duration > 0.001f ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration)) : 1f;
                if (camTransform != null)
                {
                    camTransform.position = Vector3.Lerp(startPos, targetPos, t);
                    camTransform.rotation = Quaternion.Slerp(startRot, endRot, t);
                }
                yield return null;
            }
        }

        private IEnumerator WaitCutsceneSeconds(float duration)
        {
            float elapsed = 0f;
            while (elapsed < duration && !_skipRequested)
            {
                elapsed += GetCutsceneDeltaTime();
                yield return null;
            }
        }

        private void EnsureLetterbox()
        {
            if (_letterbox == null)
            {
                _letterbox = FindAnyObjectByType<CutsceneLetterboxUI>(FindObjectsInactive.Include);
            }
            if (_letterbox != null)
            {
                _letterbox.UpdateSkipProgress(0f);
            }
        }

        private void CompleteAndTeardown(string lockId)
        {
            if (_letterbox != null)
            {
                _letterbox.UpdateSkipProgress(0f);
                _letterbox.SetSkipVisible(false);
                _letterbox.ClearSubtitle(0.15f);
                _letterbox.SnapLetterboxHidden();
            }

            RestoreGameplayCameraSafe();
            ReleaseCutsceneRuntimeLocks(lockId);

            if (ServiceLocator.TryResolve<INarrativeFactBoard>(out var facts) && facts != null)
            {
                if (_activeCutsceneId == CutsceneId.Day50HeartrootDiscovery)
                {
                    facts.SetFact(NarrativeFactKey.Day50CutsceneCompleted, 1);
                }
                else if (_activeCutsceneId == CutsceneId.Day100RegulatorEpilogue)
                {
                    facts.SetFact(NarrativeFactKey.Day100CutsceneCompleted, 1);
                }
            }

            _isPlaying = false;
            _skipRequested = false;
            _skipHoldTimer = 0f;
            _activeRoutine = null;

            if (OpeningCutsceneController.HasInstance && OpeningCutsceneController.Instance != null)
            {
                OpeningCutsceneController.Instance.NotifyCutsceneEnded();
            }

            Action cb = _onCompleteCallback;
            _onCompleteCallback = null;
            cb?.Invoke();
        }

        protected override void ForceTeardownIfActive()
        {
            if (!_isPlaying) return;
            if (_activeRoutine != null)
            {
                StopCoroutine(_activeRoutine);
                _activeRoutine = null;
            }
            string lockId = _activeCutsceneId == CutsceneId.Day50HeartrootDiscovery
                ? "Day50HeartrootCutscene"
                : "Day100RegulatorEpilogue";
            CompleteAndTeardown(lockId);
        }
    }
}
