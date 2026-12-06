using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;
using FarmBeware.Core.Runtime;
using FeaturesAchievements.Core;

namespace FeaturesAchievements.UI
{
    /// <summary>
    /// Non-intrusive top-right Achievement Unlock toast banner with bounded FIFO queue,
    /// wooden/gold trim styling, click-to-open modal integration, and Zero-GC Update ticks.
    /// </summary>
    [DisallowMultipleComponent]
    public class AchievementToastUI : MonoBehaviour, ICutsceneSuppressibleHud
    {
        private enum ToastPhase : byte
        {
            Idle = 0,
            FadingIn = 1,
            Showing = 2,
            FadingOut = 3
        }

        private const int MaxQueuedToasts = 16;
        private const float FadeDurationSec = 0.25f;
        private const float HoldDurationSec = 3.5f;

        private static AchievementToastUI _instance;
        private static bool _isQuitting;
        public static bool HasInstance => _instance != null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _instance = null;
            _isQuitting = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            SceneManager.sceneLoaded += HandleSceneLoaded;

            if (_isQuitting || !Application.isPlaying) return;
            EnsureInstanceForCurrentScene();
        }

        private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (_isQuitting || !Application.isPlaying) return;
            if (string.Equals(scene.name, SceneNames.MainMenuScene, StringComparison.Ordinal)) return;
            EnsureInstanceForCurrentScene();
        }

        private static void EnsureInstanceForCurrentScene()
        {
            Scene active = SceneManager.GetActiveScene();
            if (string.Equals(active.name, SceneNames.MainMenuScene, StringComparison.Ordinal)) return;
            EnsureInstance();
        }

        public static AchievementToastUI Instance
        {
            get
            {
                if (!Application.isPlaying) _isQuitting = false;
                else if (_isQuitting) return null;

                if (_instance == null)
                {
                    _instance = FindFirstObjectByType<AchievementToastUI>(FindObjectsInactive.Include);
                }
                return _instance;
            }
            private set => _instance = value;
        }

        public static AchievementToastUI EnsureInstance()
        {
            if (Instance != null) return Instance;

            var host = new GameObject("AchievementToastUI");
            Canvas mainCanvas = CanvasHelper.ResolveMainUICanvas();
            if (mainCanvas != null)
            {
                host.transform.SetParent(mainCanvas.transform, false);
            }
            return host.AddComponent<AchievementToastUI>();
        }

        [Header("UI References (Auto-Built if Null)")]
        [SerializeField] private GameObject toastRoot;
        [SerializeField] private CanvasGroup toastCanvasGroup;
        [SerializeField] private TextMeshProUGUI headerText;
        [SerializeField] private TextMeshProUGUI titleText;
        [SerializeField] private TextMeshProUGUI detailText;
        [SerializeField] private UnityEngine.UI.Button toastButton;

        private readonly Queue<AchievementDefinition> _queue = new Queue<AchievementDefinition>(MaxQueuedToasts);
        private IAchievementService _subscribedService;
        private AchievementDefinition _activeDefinition;
        private ToastPhase _phase = ToastPhase.Idle;
        private float _phaseTimer;
        private bool _ownsProceduralRoot;
        private bool _isSuppressedByCutscene;

        public bool IsShowing => _phase != ToastPhase.Idle && toastRoot != null && toastRoot.activeSelf;
        public int QueuedCount => _queue.Count;
        public string ActiveTitle => _activeDefinition != null ? _activeDefinition.Title : string.Empty;
        public string ActiveDetail => detailText != null ? detailText.text : string.Empty;
        public int SortingOrder => toastRoot != null && toastRoot.TryGetComponent<Canvas>(out var c) ? c.sortingOrder : 0;

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
            EnsureUIHierarchy();
        }

        private void OnEnable()
        {
            SubscribeService();
        }

        private void Start()
        {
            SubscribeService();
        }

        private void OnDisable()
        {
            UnsubscribeService();
        }

        private void OnApplicationQuit()
        {
            _isQuitting = true;
        }

        private void OnDestroy()
        {
            UnsubscribeService();

            if (_ownsProceduralRoot && toastRoot != null)
            {
                if (Application.isPlaying) Destroy(toastRoot);
                else DestroyImmediate(toastRoot);
                toastRoot = null;
                _ownsProceduralRoot = false;
            }

            if (_instance == this)
            {
                _instance = null;
            }
        }

        private void Update()
        {
            SimulateToast(Time.unscaledDeltaTime);
        }

        public void SubscribeService()
        {
            IAchievementService svc = ServiceLocator.Resolve<IAchievementService>() ?? AchievementManager.Instance;
            if (svc == null || ReferenceEquals(_subscribedService, svc)) return;

            UnsubscribeService();
            _subscribedService = svc;
            _subscribedService.OnAchievementUnlocked += HandleAchievementUnlocked;
        }

        public void UnsubscribeService()
        {
            if (_subscribedService != null)
            {
                _subscribedService.OnAchievementUnlocked -= HandleAchievementUnlocked;
                _subscribedService = null;
            }
        }

        public void SnapHidden()
        {
            if (toastCanvasGroup != null) toastCanvasGroup.alpha = 0f;
            if (toastRoot != null) toastRoot.SetActive(false);
            if (_activeDefinition != null || _phase != ToastPhase.Idle)
            {
                _isSuppressedByCutscene = true;
                _phase = ToastPhase.FadingIn;
                _phaseTimer = 0f;
            }
        }

        private static bool IsCutsceneOrBossFocusActive()
        {
            return ServiceLocator.TryResolve<ICutsceneService>(out var cutscene) &&
                   cutscene != null &&
                   (cutscene.IsCutscenePlaying || cutscene.IsBossFocusActive);
        }

        public static bool CanOpenFromToast()
        {
            Scene active = SceneManager.GetActiveScene();
            if (string.Equals(active.name, SceneNames.MainMenuScene, StringComparison.Ordinal)) return false;
            if (IsCutsceneOrBossFocusActive()) return false;

            if (ServiceLocator.TryResolve<ITrophyService>(out var trophy) && trophy != null && trophy.IsInTrophyMode)
                return false;

            if (ModalStackManager.HasInstance && ModalStackManager.Instance != null && ModalStackManager.Instance.HasActiveModal)
                return false;

            if (UIModalHelper.IsSaveUIOpen || UIModalHelper.HasActivePauseLock || UIModalHelper.IsPauseMenuBlocked)
                return false;

            return true;
        }

        public void EnqueueToast(AchievementDefinition definition)
        {
            if (definition == null) return;
            EnsureUIHierarchy();
            if (toastRoot == null) return;

            if (_queue.Count >= MaxQueuedToasts)
            {
                _queue.Dequeue();
            }
            _queue.Enqueue(definition);

            if (_phase == ToastPhase.Idle && !IsCutsceneOrBossFocusActive())
            {
                BeginNextToast();
            }
        }

        public void SimulateToast(float deltaTime)
        {
            if (IsCutsceneOrBossFocusActive())
            {
                if (toastRoot != null && toastRoot.activeSelf)
                {
                    SnapHidden();
                }
                else if (_activeDefinition != null || _phase != ToastPhase.Idle)
                {
                    _isSuppressedByCutscene = true;
                }
                return;
            }

            if (_isSuppressedByCutscene)
            {
                _isSuppressedByCutscene = false;
                if (_activeDefinition != null && toastRoot != null)
                {
                    if (toastCanvasGroup != null) toastCanvasGroup.alpha = 0f;
                    toastRoot.SetActive(true);
                    toastRoot.transform.SetAsLastSibling();
                    _phase = ToastPhase.FadingIn;
                    _phaseTimer = 0f;
                }
            }

            if (_phase == ToastPhase.Idle)
            {
                if (_queue.Count > 0)
                {
                    BeginNextToast();
                }
                return;
            }

            _phaseTimer += Mathf.Max(0f, deltaTime);

            switch (_phase)
            {
                case ToastPhase.FadingIn:
                    float fadeInAlpha = Mathf.Clamp01(_phaseTimer / FadeDurationSec);
                    if (toastCanvasGroup != null) toastCanvasGroup.alpha = fadeInAlpha;
                    if (_phaseTimer >= FadeDurationSec)
                    {
                        _phase = ToastPhase.Showing;
                        _phaseTimer = 0f;
                        if (toastCanvasGroup != null) toastCanvasGroup.alpha = 1f;
                    }
                    break;

                case ToastPhase.Showing:
                    if (_phaseTimer >= HoldDurationSec)
                    {
                        _phase = ToastPhase.FadingOut;
                        _phaseTimer = 0f;
                    }
                    break;

                case ToastPhase.FadingOut:
                    float fadeOutAlpha = 1f - Mathf.Clamp01(_phaseTimer / FadeDurationSec);
                    if (toastCanvasGroup != null) toastCanvasGroup.alpha = fadeOutAlpha;
                    if (_phaseTimer >= FadeDurationSec)
                    {
                        _activeDefinition = null;
                        _phase = ToastPhase.Idle;
                        _phaseTimer = 0f;
                        if (toastRoot != null) toastRoot.SetActive(false);

                        if (_queue.Count > 0)
                        {
                            BeginNextToast();
                        }
                    }
                    break;
            }
        }

        public void EnsureUIHierarchy()
        {
            if (toastRoot != null)
            {
                BindButton();
                return;
            }

            Canvas canvas = CanvasHelper.ResolveMainUICanvas();
            if (canvas == null) return;

            Transform existing = canvas.transform.Find("Panel_AchievementToast");
            if (existing != null)
            {
                toastRoot = existing.gameObject;
                _ownsProceduralRoot = false;
                if (toastCanvasGroup == null) toastCanvasGroup = toastRoot.GetComponent<CanvasGroup>();
                if (toastButton == null) toastButton = toastRoot.GetComponent<UnityEngine.UI.Button>();
                if (headerText == null)
                {
                    Transform ht = toastRoot.transform.Find("HeaderText");
                    if (ht != null) headerText = ht.GetComponent<TextMeshProUGUI>();
                }
                if (titleText == null)
                {
                    Transform tt = toastRoot.transform.Find("TitleText");
                    if (tt != null) titleText = tt.GetComponent<TextMeshProUGUI>();
                }
                if (detailText == null)
                {
                    Transform dt = toastRoot.transform.Find("DetailText");
                    if (dt != null) detailText = dt.GetComponent<TextMeshProUGUI>();
                }
                BindButton();
                return;
            }

            toastRoot = new GameObject(
                "Panel_AchievementToast",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(UnityEngine.UI.GraphicRaycaster),
                typeof(CanvasGroup),
                typeof(UnityEngine.UI.Image),
                typeof(UnityEngine.UI.Outline),
                typeof(UnityEngine.UI.Button));
            _ownsProceduralRoot = true;
            toastRoot.transform.SetParent(canvas.transform, false);

            var overrideCanvas = toastRoot.GetComponent<Canvas>();
            overrideCanvas.overrideSorting = true;
            overrideCanvas.sortingOrder = 720;

            var rt = toastRoot.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-22f, -22f);
            rt.sizeDelta = new Vector2(390f, 94f);

            toastCanvasGroup = toastRoot.GetComponent<CanvasGroup>();
            toastCanvasGroup.alpha = 0f;
            toastCanvasGroup.blocksRaycasts = true;
            toastCanvasGroup.interactable = true;

            var bgImg = toastRoot.GetComponent<UnityEngine.UI.Image>();
            bgImg.sprite = ProceduralUIAssetCache.GetRoundedBarSprite();
            bgImg.type = UnityEngine.UI.Image.Type.Sliced;
            bgImg.color = WoodenBoardStyle.DarkOakHeader;
            bgImg.raycastTarget = true;

            var outline = toastRoot.GetComponent<UnityEngine.UI.Outline>();
            outline.effectColor = WoodenBoardStyle.GoldTrim;
            outline.effectDistance = new Vector2(2f, -2f);

            toastButton = toastRoot.GetComponent<UnityEngine.UI.Button>();
            toastButton.transition = UnityEngine.UI.Selectable.Transition.None;

            headerText = CreateLabel(
                toastRoot.transform,
                "HeaderText",
                "ACHIEVEMENT UNLOCKED  •  [K]",
                11.5f,
                FontStyles.Bold,
                WoodenBoardStyle.TextGoldAccent,
                new Vector2(0.05f, 0.70f),
                new Vector2(0.95f, 0.94f));

            titleText = CreateLabel(
                toastRoot.transform,
                "TitleText",
                string.Empty,
                16f,
                FontStyles.Bold,
                Color.white,
                new Vector2(0.05f, 0.36f),
                new Vector2(0.95f, 0.70f));

            detailText = CreateLabel(
                toastRoot.transform,
                "DetailText",
                string.Empty,
                12f,
                FontStyles.Normal,
                WoodenBoardStyle.TextCream,
                new Vector2(0.05f, 0.08f),
                new Vector2(0.95f, 0.36f));

            BindButton();
            toastRoot.SetActive(false);
        }

        private void HandleAchievementUnlocked(string achievementId)
        {
            AchievementDefinition def = AchievementDatabase.GetById(achievementId);
            if (def != null)
            {
                EnqueueToast(def);
            }
        }

        private void BeginNextToast()
        {
            if (_queue.Count == 0 || toastRoot == null) return;

            _activeDefinition = _queue.Dequeue();
            _phase = ToastPhase.FadingIn;
            _phaseTimer = 0f;

            if (titleText != null)
            {
                titleText.text = _activeDefinition.Title;
            }

            if (detailText != null)
            {
                detailText.text = !string.IsNullOrEmpty(_activeDefinition.RewardSummary)
                    ? $"{_activeDefinition.Requirement} (<color=#FFD54F>{_activeDefinition.RewardSummary}</color>) • Click or [K] to claim"
                    : _activeDefinition.Requirement;
            }

            if (toastCanvasGroup != null) toastCanvasGroup.alpha = 0f;
            toastRoot.SetActive(true);
            toastRoot.transform.SetAsLastSibling();
        }

        private void BindButton()
        {
            if (toastButton == null) return;
            toastButton.onClick.RemoveAllListeners();
            toastButton.onClick.AddListener(HandleToastClicked);
        }

        private static void HandleToastClicked()
        {
            if (!CanOpenFromToast()) return;
            AchievementsUI.EnsureInstance()?.OpenAchievements();
        }

        private static TextMeshProUGUI CreateLabel(
            Transform parent,
            string name,
            string text,
            float fontSize,
            FontStyles style,
            Color color,
            Vector2 anchorMin,
            Vector2 anchorMax)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            var tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = TextAlignmentOptions.MidlineLeft;
            tmp.richText = true;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Ellipsis;
            tmp.raycastTarget = false;
            return tmp;
        }
    }
}
