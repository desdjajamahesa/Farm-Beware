using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using FarmBeware.Core.Runtime;
using FeaturesCommon.UI;

namespace FeaturesStoryline.Cutscenes
{
    /// <summary>
    /// Presentation layer for cinematic cutscenes.
    /// Manages 2.39:1 anamorphic letterbox bars, typography-styled subtitles,
    /// and a circular hold-to-skip visual progress gauge.
    /// </summary>
    [DisallowMultipleComponent]
    public class CutsceneLetterboxUI : MonoBehaviour
    {
        private static CutsceneLetterboxUI _instance;
        public static bool HasInstance => _instance != null;
        private static bool _isQuitting = false;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _instance = null;
            _isQuitting = false;
        }

        public static CutsceneLetterboxUI Instance
        {
            get
            {
                if (!Application.isPlaying) _isQuitting = false;
                else if (_isQuitting) return null;
                if (_instance == null)
                {
                    _instance = FindFirstObjectByType<CutsceneLetterboxUI>(FindObjectsInactive.Include);
                    if (_instance == null && Application.isPlaying)
                    {
                        var canvasObj = GameObject.Find("UI_Canvas");
                        var go = new GameObject("CutsceneLetterboxUI");
                        if (canvasObj != null)
                        {
                            go.transform.SetParent(canvasObj.transform, false);
                        }
                        _instance = go.AddComponent<CutsceneLetterboxUI>();
                    }
                }
                return _instance;
            }
            private set => _instance = value;
        }

        [Header("UI Canvas & Root")]
        [SerializeField] private Canvas targetCanvas;
        [SerializeField] private GameObject letterboxRoot;
        [SerializeField] private CanvasGroup letterboxCanvasGroup;

        [Header("Letterbox Bars")]
        [SerializeField] private RectTransform topBar;
        [SerializeField] private RectTransform bottomBar;
        [SerializeField] private float barHeight = 125f;

        [Header("Subtitles")]
        [SerializeField] private TextMeshProUGUI subtitleText;
        [SerializeField] private CanvasGroup subtitleCanvasGroup;

        [Header("Skip Gauge")]
        [SerializeField] private GameObject skipGaugeRoot;
        [SerializeField] private Image skipFillImage;
        [SerializeField] private TextMeshProUGUI skipPromptText;

        [Header("Intro Story Overlay")]
        [SerializeField] private GameObject introStoryRoot;
        [SerializeField] private CanvasGroup introStoryCanvasGroup;
        [SerializeField] private TextMeshProUGUI introStoryText;
        [SerializeField] private CanvasGroup introStoryTextCanvasGroup;
        [SerializeField] private GameObject[] storyCardObjects = new GameObject[4];
        public GameObject[] StoryCardObjects => storyCardObjects;
        public TextMeshProUGUI IntroStoryText => introStoryText;
        public GameObject IntroStoryRoot => introStoryRoot;
        public GameObject LetterboxRoot => letterboxRoot;
        public TextMeshProUGUI SubtitleText => subtitleText;
        public TextMeshProUGUI SkipPromptText => skipPromptText;
        public Canvas TargetCanvas { get => targetCanvas; set => targetCanvas = value; }
        public Canvas LetterboxCanvas => letterboxRoot != null ? letterboxRoot.GetComponent<Canvas>() : GetComponent<Canvas>();

        private Coroutine _fadeRoutine;
        private Coroutine _subtitleFadeRoutine;
        private Coroutine _introTextFadeRoutine;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            EnsureUIHierarchy();
        }

        private void OnEnable()
        {
            EnsureUIHierarchy();
        }

        private void OnApplicationQuit()
        {
            _isQuitting = true;
        }

        private void OnDestroy()
        {
            if (_instance == this)
            {
                _instance = null;
            }
        }

        /// <summary>
        /// Smoothly fades the cinematic letterbox in or out.
        /// </summary>
        public void SetLetterboxVisible(bool visible, float duration = 0.5f, Action onComplete = null)
        {
            EnsureUIHierarchy();
            if (letterboxRoot == null || letterboxCanvasGroup == null) return;

            letterboxRoot.SetActive(true);
            if (skipGaugeRoot != null)
            {
                skipGaugeRoot.SetActive(visible);
            }

            if (duration <= 0.05f)
            {
                if (_fadeRoutine != null)
                {
                    StopCoroutine(_fadeRoutine);
                    _fadeRoutine = null;
                }
                letterboxCanvasGroup.alpha = visible ? 1f : 0f;
                if (!visible && letterboxRoot != null)
                {
                    letterboxRoot.SetActive(false);
                }
                onComplete?.Invoke();
                return;
            }

            if (_fadeRoutine != null) StopCoroutine(_fadeRoutine);
            _fadeRoutine = StartCoroutine(RoutineFadeCanvasGroup(letterboxCanvasGroup, visible ? 1f : 0f, duration, () =>
            {
                if (!visible && letterboxRoot != null)
                {
                    letterboxRoot.SetActive(false);
                }
                onComplete?.Invoke();
            }));
        }

        /// <summary>
        /// Updates the subtitle text with a smooth crossfade.
        /// </summary>
        public void SetSubtitle(string text, float fadeDuration = 0.25f)
        {
            EnsureUIHierarchy();
            if (subtitleText == null || subtitleCanvasGroup == null) return;

            if (_subtitleFadeRoutine != null) StopCoroutine(_subtitleFadeRoutine);

            if (string.IsNullOrEmpty(text))
            {
                _subtitleFadeRoutine = StartCoroutine(RoutineFadeCanvasGroup(subtitleCanvasGroup, 0f, fadeDuration, () =>
                {
                    if (subtitleText != null) subtitleText.text = string.Empty;
                }));
                return;
            }

            _subtitleFadeRoutine = StartCoroutine(RoutineCrossfadeSubtitle(text, fadeDuration));
        }

        /// <summary>
        /// Clears active subtitle text.
        /// </summary>
        public void ClearSubtitle(float fadeDuration = 0.25f)
        {
            SetSubtitle(string.Empty, fadeDuration);
        }

        /// <summary>
        /// Updates the visual fill of the hold-to-skip circular gauge.
        /// </summary>
        /// <param name="progress">Normalized value between 0.0 and 1.0</param>
        public void UpdateSkipProgress(float progress)
        {
            EnsureUIHierarchy();
            if (skipFillImage != null)
            {
                skipFillImage.fillAmount = Mathf.Clamp01(progress);
            }
        }

        /// <summary>
        /// Controls whether the skip prompt text and gauge are displayed.
        /// </summary>
        public void SetSkipVisible(bool visible)
        {
            EnsureUIHierarchy();
            if (skipGaugeRoot != null)
            {
                skipGaugeRoot.SetActive(visible);
            }
        }

        /// <summary>
        /// Instantly hides letterbox bars, active subtitles, and skip gauge with zero fade latency.
        /// </summary>
        public void SnapLetterboxHidden()
        {
            EnsureUIHierarchy();
            if (_fadeRoutine != null)
            {
                StopCoroutine(_fadeRoutine);
                _fadeRoutine = null;
            }
            if (_subtitleFadeRoutine != null)
            {
                StopCoroutine(_subtitleFadeRoutine);
                _subtitleFadeRoutine = null;
            }

            if (letterboxCanvasGroup != null)
            {
                letterboxCanvasGroup.alpha = 0f;
            }
            if (letterboxRoot != null)
            {
                letterboxRoot.SetActive(false);
            }
            if (skipGaugeRoot != null)
            {
                skipGaugeRoot.SetActive(false);
            }
            if (subtitleText != null)
            {
                subtitleText.text = string.Empty;
            }
            if (introStoryCanvasGroup != null)
            {
                introStoryCanvasGroup.alpha = 0f;
            }
            if (introStoryRoot != null)
            {
                introStoryRoot.SetActive(false);
            }
            if (introStoryText != null)
            {
                introStoryText.text = string.Empty;
            }
            if (introStoryTextCanvasGroup != null)
            {
                introStoryTextCanvasGroup.alpha = 0f;
            }
        }

        /// <summary>
        /// Smoothly fades the fullscreen intro story black backdrop in or out.
        /// </summary>
        public void SetIntroBackdropVisible(bool visible, float duration = 0.5f, Action onComplete = null)
        {
            EnsureUIHierarchy();
            if (introStoryRoot == null || introStoryCanvasGroup == null)
            {
                onComplete?.Invoke();
                return;
            }

            introStoryRoot.SetActive(true);

            if (duration <= 0.05f)
            {
                introStoryCanvasGroup.alpha = visible ? 1f : 0f;
                if (!visible) introStoryRoot.SetActive(false);
                onComplete?.Invoke();
                return;
            }

            StartCoroutine(RoutineFadeCanvasGroup(introStoryCanvasGroup, visible ? 1f : 0f, duration, () =>
            {
                if (!visible && introStoryRoot != null) introStoryRoot.SetActive(false);
                onComplete?.Invoke();
            }));
        }

        /// <summary>
        /// Displays an intro story sentence card with smooth alpha fade-in.
        /// </summary>
        public void SetIntroStoryCard(string text, float fadeIn = 0.5f, Action onComplete = null)
        {
            EnsureUIHierarchy();
            if (introStoryText == null || introStoryTextCanvasGroup == null)
            {
                onComplete?.Invoke();
                return;
            }

            if (_introTextFadeRoutine != null) StopCoroutine(_introTextFadeRoutine);

            if (!string.IsNullOrEmpty(text) && !text.StartsWith("“") && !text.StartsWith("\""))
            {
                introStoryText.text = $"“{text}”";
            }
            else
            {
                introStoryText.text = text;
            }

            _introTextFadeRoutine = StartCoroutine(RoutineFadeCanvasGroup(introStoryTextCanvasGroup, 1f, fadeIn, onComplete));
        }

        /// <summary>
        /// Clears the active intro story sentence card with smooth alpha fade-out.
        /// </summary>
        public void ClearIntroStoryCard(float fadeOut = 0.5f, Action onComplete = null)
        {
            EnsureUIHierarchy();
            if (introStoryTextCanvasGroup == null)
            {
                onComplete?.Invoke();
                return;
            }

            if (_introTextFadeRoutine != null) StopCoroutine(_introTextFadeRoutine);

            _introTextFadeRoutine = StartCoroutine(RoutineFadeCanvasGroup(introStoryTextCanvasGroup, 0f, fadeOut, () =>
            {
                if (introStoryText != null) introStoryText.text = string.Empty;
                onComplete?.Invoke();
            }));
        }

        private IEnumerator RoutineFadeCanvasGroup(CanvasGroup cg, float targetAlpha, float duration, Action onComplete)
        {
            if (cg == null)
            {
                onComplete?.Invoke();
                yield break;
            }

            float startAlpha = cg.alpha;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                cg.alpha = Mathf.Lerp(startAlpha, targetAlpha, elapsed / Mathf.Max(0.01f, duration));
                yield return null;
            }

            cg.alpha = targetAlpha;
            onComplete?.Invoke();
        }

        private IEnumerator RoutineCrossfadeSubtitle(string newText, float duration)
        {
            float halfDuration = duration * 0.5f;
            if (subtitleCanvasGroup.alpha > 0.05f)
            {
                yield return RoutineFadeCanvasGroup(subtitleCanvasGroup, 0f, halfDuration, null);
            }

            string formattedText = newText;
            if (!string.IsNullOrEmpty(formattedText) && !formattedText.StartsWith("“") && !formattedText.StartsWith("\"") && !formattedText.StartsWith("<"))
            {
                formattedText = $"“{formattedText}”";
            }
            subtitleText.text = formattedText;
            yield return RoutineFadeCanvasGroup(subtitleCanvasGroup, 1f, halfDuration, null);
        }

        private static void StyleIntroCardTMP(TextMeshProUGUI tmp)
        {
            if (tmp == null) return;
            ProceduralUIFactory.SetAnchors(tmp.rectTransform, new Vector2(0.10f, 0.25f), new Vector2(0.90f, 0.75f));
            tmp.fontSize = 36f;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 26f;
            tmp.fontSizeMax = 42f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = new Color(0.98f, 0.97f, 0.95f, 1f);
            tmp.lineSpacing = 18f;
            tmp.characterSpacing = 1.2f;
            tmp.fontStyle = FontStyles.Bold;
        }

        private static void StyleSubtitleTMP(TextMeshProUGUI tmp)
        {
            if (tmp == null) return;
            ProceduralUIFactory.SetAnchoredRect(tmp.rectTransform, new Vector2(0.12f, 0f), new Vector2(0.88f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(0f, 76f));
            tmp.fontSize = 28f;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 22f;
            tmp.fontSizeMax = 32f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = new Color(0.98f, 0.97f, 0.94f, 1f);
            tmp.characterSpacing = 1.2f;
            tmp.lineSpacing = 6f;
        }

        private static void StyleSkipPromptTMP(TextMeshProUGUI tmp)
        {
            if (tmp == null) return;
            ProceduralUIFactory.SetAnchors(tmp.rectTransform, Vector2.zero, new Vector2(0.85f, 1f));
            tmp.fontSize = 15f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Right;
            tmp.color = new Color(0.85f, 0.88f, 0.92f, 0.95f);
            tmp.text = "<color=#F5D166><b>[ESC]</b></color> / HOLD <color=#F5D166><b>[SPACE]</b></color> TO SKIP";
        }

        public void EnsureUIHierarchy()
        {
            if (targetCanvas == null)
            {
                targetCanvas = GetComponentInParent<Canvas>();
                if (targetCanvas == null)
                {
                    var canvasObj = GameObject.Find("UI_Canvas");
                    if (canvasObj != null) targetCanvas = canvasObj.GetComponent<Canvas>();
                }
                if (targetCanvas == null) targetCanvas = FindFirstObjectByType<Canvas>();
            }

            if (letterboxRoot == null && targetCanvas != null)
            {
                var existing = targetCanvas.transform.Find("CutsceneLetterboxPanel");
                if (existing != null)
                {
                    letterboxRoot = existing.gameObject;
                }
                else
                {
                    BuildProceduralLetterboxUI();
                }
            }

            if (letterboxRoot != null)
            {
                ProceduralUIFactory.EnsureCanvasOverlay(letterboxRoot, 750);
                if (letterboxCanvasGroup == null) letterboxCanvasGroup = letterboxRoot.GetComponent<CanvasGroup>();
                if (topBar == null) topBar = ProceduralUIFactory.FindChildComponent<RectTransform>(letterboxRoot.transform, "TopBar");
                if (bottomBar == null) bottomBar = ProceduralUIFactory.FindChildComponent<RectTransform>(letterboxRoot.transform, "BottomBar");
                if (topBar != null) topBar.sizeDelta = new Vector2(0f, barHeight);
                if (bottomBar != null) bottomBar.sizeDelta = new Vector2(0f, barHeight);

                if (subtitleText == null || subtitleCanvasGroup == null)
                {
                    subtitleText = ProceduralUIFactory.FindChildComponent<TextMeshProUGUI>(letterboxRoot.transform, "SubtitleText");
                    if (subtitleText != null) subtitleCanvasGroup = subtitleText.GetComponent<CanvasGroup>();
                }
                if (subtitleText != null)
                {
                    StyleSubtitleTMP(subtitleText);
                    EnsureSubtitleBackdropPlate(subtitleText.transform);
                }

                if (skipGaugeRoot == null)
                {
                    var gauge = letterboxRoot.transform.Find("SkipGaugeRoot");
                    if (gauge != null)
                    {
                        skipGaugeRoot = gauge.gameObject;
                        skipFillImage = ProceduralUIFactory.FindChildComponent<Image>(gauge, "SkipFill");
                        skipPromptText = ProceduralUIFactory.FindChildComponent<TextMeshProUGUI>(gauge, "SkipPrompt");
                    }
                }

                var intro = letterboxRoot.transform.Find("IntroStoryPanel");
                if (intro != null)
                {
                    introStoryRoot = intro.gameObject;
                    introStoryCanvasGroup = intro.GetComponent<CanvasGroup>();
                    introStoryText = ProceduralUIFactory.FindChildComponent<TextMeshProUGUI>(intro, "IntroStoryCardText");
                    if (introStoryText != null) introStoryTextCanvasGroup = introStoryText.GetComponent<CanvasGroup>();
                    StyleIntroCardTMP(introStoryText);
                    EnsureStoryCardObjects(intro);
                }
                else
                {
                    BuildProceduralIntroStoryPanel(letterboxRoot.transform);
                }

                StyleSkipPromptTMP(skipPromptText);
            }
        }

        private void EnsureSubtitleBackdropPlate(Transform subTransform)
        {
            if (subTransform == null || letterboxRoot == null) return;

            bool existed = letterboxRoot.transform.Find("SubtitlePlate") != null;
            Image img = ProceduralUIFactory.EnsureChild<Image>(letterboxRoot.transform, "SubtitlePlate");
            if (!existed) img.transform.SetSiblingIndex(subTransform.GetSiblingIndex());
            ProceduralUIFactory.SetAnchoredRect(img.rectTransform, new Vector2(0.10f, 0f), new Vector2(0.90f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(0f, 88f));
            img.color = new Color(0.03f, 0.04f, 0.06f, 0.78f);
            img.raycastTarget = false;

            Image lineImg = ProceduralUIFactory.EnsureChild<Image>(img.transform, "TopAccentLine");
            ProceduralUIFactory.SetAnchoredRect(lineImg.rectTransform, new Vector2(0.25f, 1f), new Vector2(0.75f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 2f));
            lineImg.color = new Color(0.95f, 0.78f, 0.32f, 0.85f);
            lineImg.raycastTarget = false;

            if (TryGetComponent<Canvas>(out var selfCanvas))
            {
                selfCanvas.overrideSorting = true;
                selfCanvas.sortingOrder = 750;
            }
        }

        private void BuildProceduralLetterboxUI()
        {
            letterboxRoot = ProceduralUIFactory.CreateContainer("CutsceneLetterboxPanel", targetCanvas.transform, Vector2.zero, Vector2.one);
            ProceduralUIFactory.EnsureCanvasOverlay(letterboxRoot, 750);
            letterboxCanvasGroup = ProceduralUIFactory.EnsureCanvasGroup(letterboxRoot);
            letterboxCanvasGroup.alpha = 0f;
            letterboxCanvasGroup.blocksRaycasts = false;
            letterboxCanvasGroup.interactable = false;

            Color barColor = new Color(0.04f, 0.05f, 0.08f, 1.0f);
            topBar = ProceduralUIFactory.CreatePanel("TopBar", letterboxRoot.transform, new Vector2(0f, 1f), Vector2.one, barColor).GetComponent<RectTransform>();
            ProceduralUIFactory.SetAnchoredRect(topBar, new Vector2(0f, 1f), Vector2.one, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, barHeight));
            bottomBar = ProceduralUIFactory.CreatePanel("BottomBar", letterboxRoot.transform, Vector2.zero, new Vector2(1f, 0f), barColor).GetComponent<RectTransform>();
            ProceduralUIFactory.SetAnchoredRect(bottomBar, Vector2.zero, new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, barHeight));

            subtitleText = ProceduralUIFactory.CreateLabel("SubtitleText", letterboxRoot.transform, Vector2.zero, Vector2.one, string.Empty, 28f, Color.white, TextAlignmentOptions.Center);
            StyleSubtitleTMP(subtitleText);
            subtitleCanvasGroup = ProceduralUIFactory.EnsureCanvasGroup(subtitleText.gameObject);
            subtitleCanvasGroup.alpha = 0f;
            EnsureSubtitleBackdropPlate(subtitleText.transform);

            skipGaugeRoot = ProceduralUIFactory.CreateContainer("SkipGaugeRoot", letterboxRoot.transform, new Vector2(1f, 0f), new Vector2(1f, 0f));
            ProceduralUIFactory.SetAnchoredRect(skipGaugeRoot.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-28f, 26f), new Vector2(280f, 40f));

            skipPromptText = ProceduralUIFactory.CreateLabel("SkipPrompt", skipGaugeRoot.transform, Vector2.zero, new Vector2(0.85f, 1f), "", 15f, Color.white, TextAlignmentOptions.Right);
            StyleSkipPromptTMP(skipPromptText);

            Vector2 ringAnchor = new Vector2(0.85f, 0.5f);
            Image ringBgImg = ProceduralUIFactory.CreateImage("SkipRingBg", skipGaugeRoot.transform, ringAnchor, ringAnchor, false);
            ProceduralUIFactory.SetAnchoredRect(ringBgImg.rectTransform, ringAnchor, ringAnchor, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(28f, 28f));
            ringBgImg.color = new Color(0.2f, 0.22f, 0.28f, 0.6f);

            skipFillImage = ProceduralUIFactory.CreateImage("SkipFill", skipGaugeRoot.transform, ringAnchor, ringAnchor, false);
            ProceduralUIFactory.SetAnchoredRect(skipFillImage.rectTransform, ringAnchor, ringAnchor, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(28f, 28f));
            skipFillImage.color = new Color(0.96f, 0.62f, 0.15f, 1f);
            skipFillImage.type = Image.Type.Filled;
            skipFillImage.fillMethod = Image.FillMethod.Radial360;
            skipFillImage.fillOrigin = (int)Image.Origin360.Top;
            skipFillImage.fillClockwise = true;
            skipFillImage.fillAmount = 0f;

            BuildProceduralIntroStoryPanel(letterboxRoot.transform);
            skipGaugeRoot.SetActive(false);
            if (introStoryRoot != null) introStoryRoot.SetActive(false);
            letterboxRoot.SetActive(false);
        }

        private void BuildProceduralIntroStoryPanel(Transform parent)
        {
            introStoryRoot = ProceduralUIFactory.CreatePanel("IntroStoryPanel", parent, Vector2.zero, Vector2.one, new Color(0.02f, 0.03f, 0.04f, 1f));
            introStoryCanvasGroup = ProceduralUIFactory.EnsureCanvasGroup(introStoryRoot);
            introStoryCanvasGroup.alpha = 0f;
            introStoryCanvasGroup.blocksRaycasts = false;
            introStoryCanvasGroup.interactable = false;

            introStoryText = ProceduralUIFactory.CreateLabel("IntroStoryCardText", introStoryRoot.transform, Vector2.zero, Vector2.one, string.Empty, 36f, Color.white, TextAlignmentOptions.Center);
            StyleIntroCardTMP(introStoryText);
            introStoryTextCanvasGroup = ProceduralUIFactory.EnsureCanvasGroup(introStoryText.gameObject);
            introStoryTextCanvasGroup.alpha = 0f;
            EnsureStoryCardObjects(introStoryRoot.transform);
        }

        public void EnsureStoryCardObjects(Transform introTransform = null)
        {
            if (introTransform == null && introStoryRoot != null) introTransform = introStoryRoot.transform;
            if (storyCardObjects == null || storyCardObjects.Length != 4) storyCardObjects = new GameObject[4];

            string[] cardTexts =
            {
                "\"Years away from Greenhollow kept my blades sharp,\nbut Grandfather's last letter called me home.\"",
                "\"He wrote that the old valley soil still remembers every hand\nthat tended it—and that the Heartroot needs a keeper.\"",
                "\"I cleared the overgrown weeds and rebuilt the first terrace beds.\nFor a quiet moment, the homestead breathed again.\"",
                "\"Until one dusk when I unearthed the stone Seal beneath the field\nand felt something ancient stir beneath the roots.\""
            };

            for (int i = 0; i < 4; i++)
            {
                string cardName = $"IntroStoryCard_{i + 1}";
                Transform existingCard = introTransform != null ? introTransform.Find(cardName) : null;
                if (existingCard == null && storyCardObjects[i] != null) existingCard = storyCardObjects[i].transform;

                TextMeshProUGUI tmp = null;
                if (existingCard != null)
                {
                    storyCardObjects[i] = existingCard.gameObject;
                    tmp = existingCard.GetComponent<TextMeshProUGUI>();
                }
                else if (introTransform != null)
                {
                    tmp = ProceduralUIFactory.CreateLabel(cardName, introTransform, Vector2.zero, Vector2.one, cardTexts[i], 36f, Color.white, TextAlignmentOptions.Center);
                    tmp.gameObject.SetActive(false);
                    storyCardObjects[i] = tmp.gameObject;
                }

                if (tmp != null)
                {
                    StyleIntroCardTMP(tmp);
                    tmp.text = cardTexts[i];
                }
            }
        }
    }
}
