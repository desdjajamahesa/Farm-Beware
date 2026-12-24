using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using FarmBeware.Core.Runtime;
using FeaturesCommon.UI;
using FeaturesStoryline.Cutscenes;

namespace FeaturesStoryline.UI
{
    /// <summary>
    /// Handles dramatic camera focus and title card splash sequences when major boss encounters appear.
    /// Focuses camera towards the spawn gate / boss position, displays red/gold boss title card,
    /// and smoothly restores gameplay.
    /// </summary>
    [DisallowMultipleComponent]
    public class BossIntroSequence : SingletonBehaviour<BossIntroSequence>
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState() => ResetSingletonState();

        public static BossIntroSequence Instance
        {
            get
            {
                var inst = FindOrCreateSingleton(autoCreate: false, persistAcrossScenes: false, respectQuitGuard: Application.isPlaying, includeInactive: true);
                if (inst == null && Application.isPlaying && !IsQuitting)
                {
                    var canvas = GameObject.Find("UI_Canvas");
                    if (canvas != null)
                    {
                        var go = new GameObject("BossIntroSequence");
                        go.transform.SetParent(canvas.transform, false);
                        RawInstance = go.AddComponent<BossIntroSequence>();
                        return RawInstance;
                    }
                }
                return inst;
            }
            set => RawInstance = value;
        }

        [Header("UI Canvas & Elements")]
        [SerializeField] private Canvas targetCanvas;
        [SerializeField] private GameObject bossCardPanel;
        [SerializeField] private TextMeshProUGUI bossTitleText;
        [SerializeField] private TextMeshProUGUI bossSubtitleText;
        [SerializeField] private TextMeshProUGUI bossLoreText;
        [SerializeField] private CanvasGroup bossCardCanvasGroup;

        private Coroutine _activeIntroRoutine;
        private Transform _cameraFocusPivot;
        private Transform _previousCameraTarget;
        private bool _isBossFocusActive = false;

        private struct DeferredBossIntroRequest
        {
            public bool HasValue;
            public string Title;
            public string Subtitle;
            public string Lore;
            public Vector3? FocusPos;
            public float Duration;
            public Action OnComplete;
        }

        private DeferredBossIntroRequest _pendingIntro;
        private DayTransitionUI _subscribedDayTransition;
        private ICutsceneService _subscribedCutsceneService;
        private OpeningCutsceneController _subscribedOpeningCutscene;
        private Night1CutsceneController _subscribedNight1Cutscene;

        public bool IsPlayingIntro => _activeIntroRoutine != null;
        public bool IsBossFocusActive => _isBossFocusActive;

        private void Awake()
        {
            if (!ClaimSingleton(persistAcrossScenes: false, destroyGameObjectOnDuplicate: true)) return;

            EnsureUIHierarchy();
            EnsureFocusPivot();
            HideImmediate();
        }

        private void Start()
        {
            EnsureUIHierarchy();
            HideImmediate();
        }

        private void OnEnable()
        {
            EnsureUIHierarchy();
            if (!IsPlayingIntro)
            {
                HideImmediate();
            }
        }

        private void OnDisable()
        {
            HideImmediate();
        }

        protected override void OnDestroy()
        {
            ClearDeferredSubscriptions();
            RestoreCameraTarget();
            base.OnDestroy();
        }

        private void ClearDeferredSubscriptions()
        {
            if (_subscribedDayTransition != null)
            {
                _subscribedDayTransition.OnTransitionCompleted -= HandleDeferredTransitionCompleted;
                _subscribedDayTransition = null;
            }
            if (_subscribedCutsceneService != null)
            {
                _subscribedCutsceneService.OnCutsceneEnded -= HandleDeferredCutsceneEnded;
                _subscribedCutsceneService = null;
            }
            if (_subscribedOpeningCutscene != null)
            {
                _subscribedOpeningCutscene.OnCutsceneEnded -= HandleDeferredCutsceneEnded;
                _subscribedOpeningCutscene = null;
            }
            if (_subscribedNight1Cutscene != null)
            {
                _subscribedNight1Cutscene.OnCutsceneEnded -= HandleDeferredCutsceneEnded;
                _subscribedNight1Cutscene = null;
            }
            _pendingIntro = default;
        }

        private void HandleDeferredTransitionCompleted()
        {
            DeferredBossIntroRequest req = _pendingIntro;
            ClearDeferredSubscriptions();
            if (!req.HasValue) return;
            PlayBossIntro(req.Title, req.Subtitle, req.Lore, req.FocusPos, req.Duration, req.OnComplete);
        }

        private void HandleDeferredCutsceneEnded()
        {
            DeferredBossIntroRequest req = _pendingIntro;
            ClearDeferredSubscriptions();
            if (!req.HasValue) return;
            PlayBossIntro(req.Title, req.Subtitle, req.Lore, req.FocusPos, req.Duration, req.OnComplete);
        }

        private Transform EnsureFocusPivot()
        {
            if (_cameraFocusPivot == null)
            {
                var existing = transform.Find("_BossCameraFocusPivot");
                if (existing != null)
                {
                    _cameraFocusPivot = existing;
                }
                else
                {
                    var pivotGo = new GameObject("_BossCameraFocusPivot");
                    pivotGo.transform.SetParent(transform, false);
                    _cameraFocusPivot = pivotGo.transform;
                }
            }
            return _cameraFocusPivot;
        }

        public void RestoreCameraTarget()
        {
            var isoCam = FeaturesCamera.IsometricCameraController.Instance;
            if (isoCam != null && _cameraFocusPivot != null && isoCam.target == _cameraFocusPivot)
            {
                if (_previousCameraTarget != null)
                {
                    isoCam.target = _previousCameraTarget;
                }
                else
                {
                    var player = ServiceLocator.Resolve<IPlayerContext>();
                    if (player != null && player.Transform != null)
                    {
                        isoCam.target = player.Transform;
                    }
                    else
                    {
                        var playerGo = GameObject.FindWithTag("Player");
                        if (playerGo == null) playerGo = GameObject.Find("Player");
                        if (playerGo != null) isoCam.target = playerGo.transform;
                    }
                }
            }
            _previousCameraTarget = null;
        }

        /// <summary>
        /// Immediately forces the boss card panel completely hidden and resets any active coroutine or camera targets.
        /// </summary>
        public void HideImmediate()
        {
            ClearDeferredSubscriptions();
            if (_activeIntroRoutine != null)
            {
                StopCoroutine(_activeIntroRoutine);
                _activeIntroRoutine = null;
            }
            _isBossFocusActive = false;
            UIModalHelper.RemovePauseLock("BossIntro");
            if (bossCardPanel != null)
            {
                bossCardPanel.SetActive(false);
            }
            if (bossCardCanvasGroup != null)
            {
                bossCardCanvasGroup.alpha = 0f;
                bossCardCanvasGroup.blocksRaycasts = false;
                bossCardCanvasGroup.interactable = false;
            }
            RestoreCameraTarget();
        }

        private bool IsCutsceneActive()
        {
            if (ServiceLocator.TryResolve<ICutsceneService>(out var cutscene) && cutscene != null && cutscene.IsCutscenePlaying)
                return true;
            if (OpeningCutsceneController.HasInstance && OpeningCutsceneController.Instance.IsCutscenePlaying)
                return true;
            if (Night1CutsceneController.HasInstance && Night1CutsceneController.Instance.IsCutscenePlaying)
                return true;
            return false;
        }

        public void PlayBossIntro(string bossTitle, string subtitle, string loreText, Vector3? focusWorldPosition = null, float duration = 3.5f, Action onComplete = null)
        {
            if (!Application.isPlaying)
            {
                onComplete?.Invoke();
                return;
            }
            EnsureUIHierarchy();

            // Gating 1: If DayTransitionUI is actively playing, defer boss intro presentation until transition completes
            if (DayTransitionUI.Instance != null && DayTransitionUI.Instance.IsPlayingTransition)
            {
                ClearDeferredSubscriptions();
                _pendingIntro = new DeferredBossIntroRequest
                {
                    HasValue = true,
                    Title = bossTitle,
                    Subtitle = subtitle,
                    Lore = loreText,
                    FocusPos = focusWorldPosition,
                    Duration = duration,
                    OnComplete = onComplete
                };
                _subscribedDayTransition = DayTransitionUI.Instance;
                _subscribedDayTransition.OnTransitionCompleted += HandleDeferredTransitionCompleted;
                return;
            }

            // Gating 2: If a cutscene is actively playing, defer boss intro presentation until cutscene completes
            if (IsCutsceneActive())
            {
                ClearDeferredSubscriptions();
                _pendingIntro = new DeferredBossIntroRequest
                {
                    HasValue = true,
                    Title = bossTitle,
                    Subtitle = subtitle,
                    Lore = loreText,
                    FocusPos = focusWorldPosition,
                    Duration = duration,
                    OnComplete = onComplete
                };

                if (ServiceLocator.TryResolve<ICutsceneService>(out var cutsceneService) && cutsceneService != null)
                {
                    _subscribedCutsceneService = cutsceneService;
                    _subscribedCutsceneService.OnCutsceneEnded += HandleDeferredCutsceneEnded;
                }
                if (OpeningCutsceneController.HasInstance)
                {
                    _subscribedOpeningCutscene = OpeningCutsceneController.Instance;
                    _subscribedOpeningCutscene.OnCutsceneEnded += HandleDeferredCutsceneEnded;
                }
                if (Night1CutsceneController.HasInstance)
                {
                    _subscribedNight1Cutscene = Night1CutsceneController.Instance;
                    _subscribedNight1Cutscene.OnCutsceneEnded += HandleDeferredCutsceneEnded;
                }

                return;
            }

            ClearDeferredSubscriptions();
            if (_activeIntroRoutine != null) StopCoroutine(_activeIntroRoutine);
            _activeIntroRoutine = StartCoroutine(RoutineBossIntro(bossTitle, subtitle, loreText, focusWorldPosition, duration, onComplete));
        }

        private IEnumerator RoutineBossIntro(string title, string subtitle, string lore, Vector3? focusPos, float duration, Action onComplete)
        {
            _isBossFocusActive = true;
            UIModalHelper.AddPauseLock("BossIntro");

            var isoCam = FeaturesCamera.IsometricCameraController.Instance;
            if (focusPos.HasValue && isoCam != null)
            {
                _previousCameraTarget = isoCam.target;
                var pivot = EnsureFocusPivot();
                pivot.position = focusPos.Value;
                isoCam.target = pivot;
            }

            try
            {
                if (bossTitleText != null) bossTitleText.text = title;
                if (bossSubtitleText != null) bossSubtitleText.text = subtitle;
                if (bossLoreText != null) bossLoreText.text = lore;

                if (bossCardPanel != null)
                {
                    bossCardPanel.SetActive(true);
                    if (bossCardCanvasGroup != null) bossCardCanvasGroup.alpha = 0f;
                }

                // Fade in card (unscaled time so PauseLock Time.timeScale=0f does not freeze intro)
                float t = 0f;
                while (t < 0.25f)
                {
                    t += Time.unscaledDeltaTime;
                    if (bossCardCanvasGroup != null) bossCardCanvasGroup.alpha = Mathf.Clamp01(t / 0.25f);
                    yield return null;
                }
                if (bossCardCanvasGroup != null) bossCardCanvasGroup.alpha = 1f;

                // Focus hold (~1.5s camera focus window)
                float holdDuration = Mathf.Clamp(duration, 0.8f, 1.8f);
                float holdElapsed = 0f;
                while (holdElapsed < holdDuration)
                {
                    holdElapsed += Time.unscaledDeltaTime;
                    yield return null;
                }

                // Fade out
                t = 0f;
                while (t < 0.25f)
                {
                    t += Time.unscaledDeltaTime;
                    if (bossCardCanvasGroup != null) bossCardCanvasGroup.alpha = 1f - Mathf.Clamp01(t / 0.25f);
                    yield return null;
                }
            }
            finally
            {
                _isBossFocusActive = false;
                UIModalHelper.RemovePauseLock("BossIntro");
                if (bossCardPanel != null) bossCardPanel.SetActive(false);
                RestoreCameraTarget();
                _activeIntroRoutine = null;
                onComplete?.Invoke();
            }
        }

        private void EnsureUIHierarchy()
        {
            if (targetCanvas == null)
            {
                targetCanvas = GetComponentInParent<Canvas>();
                if (targetCanvas == null) targetCanvas = CanvasHelper.ResolveMainUICanvas();
            }

            if (bossCardPanel == null && targetCanvas != null)
            {
                var existing = targetCanvas.transform.Find("BossIntroPanel");
                if (existing != null)
                {
                    bossCardPanel = existing.gameObject;
                    bossCardCanvasGroup = bossCardPanel.GetComponent<CanvasGroup>();
                }
                else
                {
                    Vector2 anchor = new Vector2(0.5f, 0.7f);
                    bossCardPanel = ProceduralUIFactory.CreatePanel("BossIntroPanel", targetCanvas.transform, anchor, anchor, new Color(0.12f, 0.02f, 0.02f, 0.90f), raycastTarget: false);
                    ProceduralUIFactory.SetAnchoredRect(bossCardPanel.GetComponent<RectTransform>(), anchor, anchor, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(800f, 150f));
                    bossCardCanvasGroup = ProceduralUIFactory.EnsureCanvasGroup(bossCardPanel);
                    bossCardCanvasGroup.blocksRaycasts = false;

                    bossTitleText = ProceduralUIFactory.CreateLabelOffset("Title", bossCardPanel.transform,
                        new Vector2(0f, 0.6f), new Vector2(1f, 1f), 20f, 0f, 20f, 8f,
                        string.Empty, 28f, new Color(1f, 0.25f, 0.25f), TextAlignmentOptions.Center, FontStyles.Bold);
                    bossSubtitleText = ProceduralUIFactory.CreateLabelOffset("Subtitle", bossCardPanel.transform,
                        new Vector2(0f, 0.35f), new Vector2(1f, 0.65f), 20f, 0f, 20f, 0f,
                        string.Empty, 17f, new Color(1f, 0.85f, 0.4f), TextAlignmentOptions.Center, FontStyles.Italic);
                    bossLoreText = ProceduralUIFactory.CreateLabelOffset("Lore", bossCardPanel.transform,
                        new Vector2(0f, 0f), new Vector2(1f, 0.35f), 20f, 6f, 20f, 0f,
                        string.Empty, 14f, new Color(0.85f, 0.85f, 0.85f), TextAlignmentOptions.Center);

                    bossCardPanel.SetActive(false);
                }
            }

            if (bossCardPanel != null && !IsPlayingIntro)
            {
                bossCardPanel.SetActive(false);
                if (bossCardCanvasGroup != null)
                {
                    bossCardCanvasGroup.alpha = 0f;
                    bossCardCanvasGroup.blocksRaycasts = false;
                    bossCardCanvasGroup.interactable = false;
                }
            }
        }
    }
}