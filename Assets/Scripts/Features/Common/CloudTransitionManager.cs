using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using FarmBeware.Core.Runtime;

namespace FeaturesCommon
{
    /// <summary>
    /// Manages a 100% full-viewport organic cloud transition.
    /// Completely blankets the camera viewport including all four corners and all edges
    /// using deeply overlapping, natural, irregular fluffy cloud formations.
    /// Pure horizontal movement (Left ⟷ Right), with zero box/rectangular panels or dark gaps.
    /// </summary>
    [DisallowMultipleComponent]
    public class CloudTransitionManager : MonoBehaviour
    {
        public enum CloudTransitionPhase
        {
            UncoveredIdle,
            ClosingToCover,
            CoveredHolding,
            OpeningToReveal
        }

        public static CloudTransitionManager Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Instance = null;
            cachedCoverClip = null;
            cachedRevealClip = null;
        }

        [Header("Cinematic Timing Settings")]
        [Tooltip("Durasi awan meluncur masuk menutup layar secara perlahan (detik)")]
        [SerializeField] private float coverDuration = 0.40f;

        [Tooltip("Durasi awan perlahan membuka ke arah luar layar (detik)")]
        [SerializeField] private float revealDuration = 0.40f;

        [Tooltip("Jeda waktu setelah scene selesai dimuat sebelum awan mulai membuka")]
        [SerializeField] private float revealDelayAfterSceneLoad = 0.05f;

        [Header("Cloud Sprites (Organic Feathered Silhouettes)")]
        [SerializeField] private Sprite spriteFoundA;
        [SerializeField] private Sprite spriteFoundB;
        [SerializeField] private Sprite spriteCorner;
        [SerializeField] private Sprite spriteLargeA;
        [SerializeField] private Sprite spriteLargeB;
        [SerializeField] private Sprite spriteMediumA;
        [SerializeField] private Sprite spriteMediumB;
        [SerializeField] private Sprite spritePuff;
        [SerializeField] private Sprite spriteWisp;

        [Header("Visual & Color")]
        [SerializeField] private Color cloudTintColor = new Color(0.98f, 0.99f, 1.0f, 1.0f);

        [Header("Audio Settings")]
        [SerializeField] private bool playSoundEffects = true;
        [SerializeField] private AudioClip customCoverSfx;
        [SerializeField] private AudioClip customRevealSfx;
        [Range(0f, 1f)]
        [SerializeField] private float sfxVolume = 0.50f;

        // UI hierarchy references
        private Canvas transitionCanvas;
        private CanvasScaler canvasScaler;
        private CanvasGroup canvasGroup;
        private RectTransform rootContainer;

        // Individual cloud item data
        private class CloudItem
        {
            public RectTransform rect;
            public Image image;
            public float fixedY;
            public float openX;
            public float closedX;
            public float speedWeight;
            public float baseAlpha;
            public float floatFreq;
            public float floatAmp;
            public float floatPhase;
        }

        private CloudItem[] leftClouds;
        private CloudItem[] rightClouds;

        private AudioSource audioSource;
        private Coroutine activeTransitionCoroutine;
        private CloudTransitionPhase _currentPhase = CloudTransitionPhase.UncoveredIdle;
        private bool isCoveringScreen = false;
        private bool isTransitioning = false;
        private bool isTransitioningToScene = false;
        private bool shouldRevealOnReady = false;
        private float idleTimer = 0f;

        public CloudTransitionPhase CurrentPhase => _currentPhase;
        public bool IsTransitioning => isTransitioning;
        public bool IsScreenCovered => isCoveringScreen;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void AutoInitialize()
        {
            EnsureInstance();
        }

        public static CloudTransitionManager EnsureInstance()
        {
            if (Instance != null) return Instance;

            var existing = FindFirstObjectByType<CloudTransitionManager>();
            if (existing != null)
            {
                Instance = existing;
                existing.Initialize();
                return Instance;
            }

            var prefab = Resources.Load<GameObject>("Prefabs/CloudTransitionCanvas");
            if (prefab != null)
            {
                var instantiated = Instantiate(prefab);
                instantiated.name = "CloudTransitionManager";
                Instance = instantiated.GetComponent<CloudTransitionManager>();
                if (Instance != null)
                {
                    Instance.Initialize();
                    return Instance;
                }
            }

            GameObject fallbackGo = new GameObject("CloudTransitionManager");
            var manager = fallbackGo.AddComponent<CloudTransitionManager>();
            manager.Initialize();
            return manager;
        }

        private void Awake()
        {
            Initialize();
        }

        public void Initialize()
        {
            if (Instance != null && Instance != this)
            {
                RuntimeUnityHelpers.SafeDestroy(gameObject);
                return;
            }

            Instance = this;
            transform.SetParent(null);
            if (Application.isPlaying)
                DontDestroyOnLoad(gameObject);

            LoadSpritesIfNeeded();
            SetupUI();
            SetupAudio();

            if (Application.isPlaying)
            {
                SceneManager.sceneLoaded -= HandleSceneLoaded;
                SceneManager.sceneLoaded += HandleSceneLoaded;
            }
        }

        private void OnDestroy()
        {
            UnlockPlayer();
            if (Instance == this)
            {
                SceneManager.sceneLoaded -= HandleSceneLoaded;
                Instance = null;
            }
        }

        private void Update()
        {
            // Pure horizontal calm drifting while holding full coverage
            if (isCoveringScreen && !isTransitioning)
            {
                idleTimer += Time.unscaledDeltaTime;
                SetCloudProgress(1f, idleTimer);
            }
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (isTransitioningToScene)
            {
                // RoutineTransitionToScene is already orchestrating the load and reveal flow
                return;
            }

            if (isCoveringScreen || isTransitioning)
            {
                shouldRevealOnReady = true;
                StartCoroutine(RoutineAutoRevealOnSceneLoad());
            }
        }

        private IEnumerator RoutineAutoRevealOnSceneLoad()
        {
            while (isTransitioning && !isCoveringScreen)
            {
                yield return null;
            }

            yield return new WaitForSecondsRealtime(revealDelayAfterSceneLoad);

            if (shouldRevealOnReady && isCoveringScreen)
            {
                shouldRevealOnReady = false;
                PlayReveal(revealDuration);
            }
        }

        private void LoadSpritesIfNeeded()
        {
            if (spriteFoundA == null) spriteFoundA = Resources.Load<Sprite>("Textures/Clouds/Cloud_Massive_Foundation_A");
            if (spriteFoundB == null) spriteFoundB = Resources.Load<Sprite>("Textures/Clouds/Cloud_Massive_Foundation_B");
            if (spriteCorner == null) spriteCorner = Resources.Load<Sprite>("Textures/Clouds/Cloud_Corner_Billow");
            if (spriteLargeA == null) spriteLargeA = Resources.Load<Sprite>("Textures/Clouds/Cloud_Organic_Large_A");
            if (spriteLargeB == null) spriteLargeB = Resources.Load<Sprite>("Textures/Clouds/Cloud_Organic_Large_B");
            if (spriteMediumA == null) spriteMediumA = Resources.Load<Sprite>("Textures/Clouds/Cloud_Organic_Medium_A");
            if (spriteMediumB == null) spriteMediumB = Resources.Load<Sprite>("Textures/Clouds/Cloud_Organic_Medium_B");
            if (spritePuff == null) spritePuff = Resources.Load<Sprite>("Textures/Clouds/Cloud_Organic_Puff");
            if (spriteWisp == null) spriteWisp = Resources.Load<Sprite>("Textures/Clouds/Cloud_Organic_Wisp");
        }

        private void SetupAudio()
        {
            audioSource = RuntimeUnityHelpers.EnsureAudioSource(gameObject);
        }

        private void SetupUI()
        {
            transitionCanvas = RuntimeUnityHelpers.EnsureComponent<Canvas>(gameObject);
            transitionCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            transitionCanvas.sortingOrder = 32760;

            canvasScaler = RuntimeUnityHelpers.EnsureComponent<CanvasScaler>(gameObject);
            canvasScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            canvasScaler.referenceResolution = new Vector2(1920f, 1080f);
            canvasScaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            canvasScaler.matchWidthOrHeight = 0.5f;

            RuntimeUnityHelpers.EnsureComponent<GraphicRaycaster>(gameObject);

            canvasGroup = RuntimeUnityHelpers.EnsureComponent<CanvasGroup>(gameObject);
            canvasGroup.alpha = 0f;
            canvasGroup.blocksRaycasts = false;
            canvasGroup.interactable = false;

            var existingRoot = transform.Find("CloudRoot");
            if (existingRoot != null) RuntimeUnityHelpers.SafeDestroy(existingRoot.gameObject);

            GameObject rootGo = new GameObject("CloudRoot", typeof(RectTransform));
            rootGo.transform.SetParent(transform, false);
            rootContainer = rootGo.GetComponent<RectTransform>();
            rootContainer.anchorMin = Vector2.zero;
            rootContainer.anchorMax = Vector2.one;
            rootContainer.sizeDelta = Vector2.zero;
            rootContainer.anchoredPosition = Vector2.zero;

            BuildCloudFormations();
            SetCloudProgress(0f);
        }

        private readonly struct CloudSpec
        {
            public readonly string name;
            public readonly Sprite sprite;
            public readonly float w, h, y, openX, closedX, speed, alpha, freq, amp, phase;

            public CloudSpec(string name, Sprite sprite, float w, float h, float y, float openX, float closedX, float speed, float alpha, float freq, float amp, float phase)
            {
                this.name = name; this.sprite = sprite; this.w = w; this.h = h; this.y = y;
                this.openX = openX; this.closedX = closedX; this.speed = speed; this.alpha = alpha;
                this.freq = freq; this.amp = amp; this.phase = phase;
            }
        }

        private CloudItem[] BuildCloudArray(CloudSpec[] specs)
        {
            var items = new CloudItem[specs.Length];
            for (int i = 0; i < specs.Length; i++)
            {
                var s = specs[i];
                items[i] = CreateCloudItem(s.name, s.sprite, new Vector2(s.w, s.h), s.y, s.openX, s.closedX, s.speed, s.alpha, s.freq, s.amp, s.phase);
            }
            return items;
        }

        private void BuildCloudFormations()
        {
            // 1920x1080 viewport: X [-960..+960], Y [-540..+540]; clouds overlap past center & corners.
            leftClouds = BuildCloudArray(new[]
            {
                new CloudSpec("L_Base_Core",      spriteFoundA,  2400f, 1500f,    0f, -2550f, -450f, 1.00f, 1.00f, 0.35f, 12f, 0.0f),
                new CloudSpec("L_Base_TopSpan",   spriteFoundB,  2200f, 1300f,  320f, -2500f, -500f, 0.96f, 0.98f, 0.38f, 10f, 1.1f),
                new CloudSpec("L_Base_BotSpan",   spriteFoundB,  2200f, 1300f, -320f, -2500f, -500f, 0.96f, 0.98f, 0.36f, 10f, 2.2f),
                new CloudSpec("L_Corner_TopLeft", spriteCorner,  1800f, 1250f,  420f, -2450f, -550f, 0.94f, 1.00f, 0.40f, 10f, 0.8f),
                new CloudSpec("L_Corner_BotLeft", spriteCorner,  1800f, 1250f, -420f, -2450f, -550f, 0.94f, 1.00f, 0.42f, 10f, 2.7f),
                new CloudSpec("L_Mid_Upper",      spriteLargeA,  1600f, 1000f,  200f, -2350f, -350f, 1.02f, 1.00f, 0.48f, 14f, 1.5f),
                new CloudSpec("L_Mid_Center",     spriteLargeB,  1700f, 1100f,    0f, -2400f, -300f, 1.03f, 1.00f, 0.44f, 16f, 0.4f),
                new CloudSpec("L_Mid_Lower",      spriteLargeA,  1600f, 1000f, -200f, -2350f, -350f, 1.02f, 1.00f, 0.50f, 14f, 3.1f),
                new CloudSpec("L_Puff_High",      spriteMediumA, 1250f,  850f,  380f, -2250f, -380f, 1.05f, 0.98f, 0.55f, 12f, 1.8f),
                new CloudSpec("L_Puff_MidHigh",   spriteMediumB, 1250f,  850f,  120f, -2200f, -280f, 1.06f, 0.98f, 0.52f, 14f, 2.4f),
                new CloudSpec("L_Puff_MidLow",    spriteMediumA, 1250f,  850f, -120f, -2200f, -280f, 1.06f, 0.98f, 0.54f, 14f, 3.8f),
                new CloudSpec("L_Puff_Low",       spriteMediumB, 1250f,  850f, -380f, -2250f, -380f, 1.05f, 0.98f, 0.56f, 12f, 0.6f),
                new CloudSpec("L_Wisp_Top",       spriteWisp,    1350f,  650f,  180f, -2300f, -220f, 1.14f, 0.85f, 0.60f, 16f, 1.2f),
                new CloudSpec("L_Wisp_Bot",       spriteWisp,    1350f,  650f, -180f, -2300f, -220f, 1.15f, 0.85f, 0.58f, 16f, 2.9f),
                new CloudSpec("L_Near_Puff",      spritePuff,     950f,  950f,  -20f, -2150f, -250f, 1.12f, 0.92f, 0.65f, 15f, 0.3f)
            });

            rightClouds = BuildCloudArray(new[]
            {
                new CloudSpec("R_Base_Core",       spriteFoundB,  2400f, 1500f,    0f, 2550f, 450f, 1.00f, 1.00f, 0.35f, 12f, 0.7f),
                new CloudSpec("R_Base_TopSpan",    spriteFoundA,  2200f, 1300f,  340f, 2500f, 500f, 0.96f, 0.98f, 0.37f, 10f, 1.9f),
                new CloudSpec("R_Base_BotSpan",    spriteFoundA,  2200f, 1300f, -340f, 2500f, 500f, 0.96f, 0.98f, 0.39f, 10f, 3.0f),
                new CloudSpec("R_Corner_TopRight", spriteCorner,  1800f, 1250f,  430f, 2450f, 550f, 0.94f, 1.00f, 0.41f, 10f, 1.4f),
                new CloudSpec("R_Corner_BotRight", spriteCorner,  1800f, 1250f, -430f, 2450f, 550f, 0.94f, 1.00f, 0.43f, 10f, 0.3f),
                new CloudSpec("R_Mid_Upper",       spriteLargeB,  1600f, 1000f,  220f, 2350f, 350f, 1.02f, 1.00f, 0.47f, 14f, 2.0f),
                new CloudSpec("R_Mid_Center",      spriteLargeA,  1700f, 1100f,  -10f, 2400f, 300f, 1.03f, 1.00f, 0.45f, 16f, 0.9f),
                new CloudSpec("R_Mid_Lower",       spriteLargeB,  1600f, 1000f, -220f, 2350f, 350f, 1.02f, 1.00f, 0.49f, 14f, 2.5f),
                new CloudSpec("R_Puff_High",       spriteMediumB, 1250f,  850f,  390f, 2250f, 380f, 1.05f, 0.98f, 0.54f, 12f, 2.2f),
                new CloudSpec("R_Puff_MidHigh",    spriteMediumA, 1250f,  850f,  130f, 2200f, 280f, 1.06f, 0.98f, 0.51f, 14f, 0.5f),
                new CloudSpec("R_Puff_MidLow",     spriteMediumB, 1250f,  850f, -130f, 2200f, 280f, 1.06f, 0.98f, 0.53f, 14f, 1.7f),
                new CloudSpec("R_Puff_Low",        spriteMediumA, 1250f,  850f, -390f, 2250f, 380f, 1.05f, 0.98f, 0.55f, 12f, 3.3f),
                new CloudSpec("R_Wisp_Top",        spriteWisp,    1350f,  650f,  170f, 2300f, 220f, 1.14f, 0.85f, 0.61f, 16f, 2.6f),
                new CloudSpec("R_Wisp_Bot",        spriteWisp,    1350f,  650f, -190f, 2300f, 220f, 1.15f, 0.85f, 0.57f, 16f, 0.8f),
                new CloudSpec("R_Near_Puff",       spritePuff,     950f,  950f,   30f, 2150f, 250f, 1.12f, 0.92f, 0.64f, 15f, 1.9f)
            });
        }

        private CloudItem CreateCloudItem(string name, Sprite sprite, Vector2 size, float fixedY, float openX, float closedX, float speedWeight, float baseAlpha, float floatFreq, float floatAmp, float floatPhase)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(rootContainer, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            // Pure horizontal: fixed Y elevation, initial offscreen X
            rt.anchoredPosition = new Vector2(openX, fixedY);

            Image img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.color = new Color(cloudTintColor.r, cloudTintColor.g, cloudTintColor.b, 0f);
            img.raycastTarget = false;

            return new CloudItem
            {
                rect = rt,
                image = img,
                fixedY = fixedY,
                openX = openX,
                closedX = closedX,
                speedWeight = speedWeight,
                baseAlpha = baseAlpha,
                floatFreq = floatFreq,
                floatAmp = floatAmp,
                floatPhase = floatPhase
            };
        }

        /// <summary>
        /// Updates pure horizontal positions of all organic cloud items.
        /// Progress: 0.0 (fully open/offscreen) to 1.0 (fully closed/overlapping across center).
        /// </summary>
        public void SetCloudProgress(float progress, float idleTime = 0f)
        {
            float baseEase = SmootherStep(progress);
            float alphaMul = Mathf.Clamp01(progress * 4f);
            bool drift = progress >= 0.95f && idleTime > 0f;
            UpdateCloudGroup(leftClouds, baseEase, alphaMul, drift, idleTime, useSin: true);
            UpdateCloudGroup(rightClouds, baseEase, alphaMul, drift, idleTime, useSin: false);
        }

        private static void UpdateCloudGroup(CloudItem[] group, float baseEase, float alphaMul, bool drift, float idleTime, bool useSin)
        {
            if (group == null) return;
            for (int i = 0; i < group.Length; i++)
            {
                var c = group[i];
                if (c.rect == null) continue;
                float layerProgress = Mathf.Approximately(c.speedWeight, 1f) ? baseEase : Mathf.Pow(baseEase, 1f / Mathf.Max(0.1f, c.speedWeight));
                float curX = Mathf.Lerp(c.openX, c.closedX, layerProgress);
                if (drift)
                {
                    float phase = idleTime * c.floatFreq + c.floatPhase;
                    curX += (useSin ? Mathf.Sin(phase) : Mathf.Cos(phase)) * c.floatAmp;
                }
                c.rect.anchoredPosition = new Vector2(curX, c.fixedY);
                if (c.image != null)
                {
                    Color col = c.image.color;
                    col.a = c.baseAlpha * alphaMul;
                    c.image.color = col;
                }
            }
        }

        private static float SmootherStep(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * t * (t * (6f * t - 15f) + 10f);
        }

        #region Public Transition Controls

        /// <summary>
        /// Plays slow, smooth horizontal cloud cover animation.
        /// </summary>
        public Coroutine PlayCover(float duration = -1f, Action onComplete = null)
        {
            if (duration <= 0f) duration = coverDuration;
            if (activeTransitionCoroutine != null) StopCoroutine(activeTransitionCoroutine);
            activeTransitionCoroutine = StartCoroutine(RoutinePlayCover(duration, onComplete));
            return activeTransitionCoroutine;
        }

        /// <summary>
        /// Plays slow, majestic cinematic cloud reveal outward horizontally.
        /// </summary>
        public Coroutine PlayReveal(float duration = -1f, Action onComplete = null)
        {
            if (duration <= 0f) duration = revealDuration;
            if (activeTransitionCoroutine != null) StopCoroutine(activeTransitionCoroutine);
            activeTransitionCoroutine = StartCoroutine(RoutinePlayReveal(duration, onComplete));
            return activeTransitionCoroutine;
        }

        /// <summary>
        /// Covers screen with organic clouds, asynchronously loads target scene, and reveals game.
        /// </summary>
        public void TransitionToScene(string targetSceneName, Action onCovered = null, Action onRevealed = null)
        {
            if (activeTransitionCoroutine != null) StopCoroutine(activeTransitionCoroutine);
            activeTransitionCoroutine = StartCoroutine(RoutineTransitionToScene(targetSceneName, onCovered, onRevealed));
        }

        public static void LoadSceneWithClouds(string sceneName)
        {
            EnsureInstance().TransitionToScene(sceneName);
        }

        public void PreviewProgress(float progress, float idleTime = 0f)
        {
            if (canvasGroup != null)
            {
                canvasGroup.alpha = progress > 0.001f ? 1f : 0f;
                canvasGroup.blocksRaycasts = progress > 0.5f;
            }
            SetCloudProgress(progress, idleTime);
        }

        #endregion

        #region Coroutines

        private void LockPlayer()
        {
            var player = ServiceLocator.Resolve<IPlayerContext>();
            if (player != null)
            {
                player.AddInputLock("CloudTransition");
            }
        }

        private void UnlockPlayer()
        {
            var player = ServiceLocator.Resolve<IPlayerContext>();
            if (player != null)
            {
                player.RemoveInputLock("CloudTransition");
            }
        }

        private IEnumerator RoutinePlayCover(float duration, Action onComplete)
        {
            _currentPhase = CloudTransitionPhase.ClosingToCover;
            isTransitioning = true;
            LockPlayer();
            canvasGroup.alpha = 1f;
            canvasGroup.blocksRaycasts = true;

            PlayCoverSound();

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);

                SetCloudProgress(t, elapsed);
                yield return null;
            }

            SetCloudProgress(1f, 0f);
            isCoveringScreen = true;
            isTransitioning = false;
            _currentPhase = CloudTransitionPhase.CoveredHolding;
            activeTransitionCoroutine = null;

            onComplete?.Invoke();
        }

        private IEnumerator RoutinePlayReveal(float duration, Action onComplete)
        {
            _currentPhase = CloudTransitionPhase.OpeningToReveal;
            isTransitioning = true;
            canvasGroup.alpha = 1f;
            canvasGroup.blocksRaycasts = true;

            PlayRevealSound();

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);

                // Reversed smoother step: clouds gently glide outwards to the left & right
                float progress = 1f - t;
                SetCloudProgress(progress, elapsed);

                yield return null;
            }

            SetCloudProgress(0f, 0f);
            canvasGroup.alpha = 0f;
            canvasGroup.blocksRaycasts = false;
            isCoveringScreen = false;
            isTransitioning = false;
            _currentPhase = CloudTransitionPhase.UncoveredIdle;
            activeTransitionCoroutine = null;
            UnlockPlayer();

            onComplete?.Invoke();
        }

        private IEnumerator RoutineTransitionToScene(string targetSceneName, Action onCovered, Action onRevealed)
        {
            isTransitioningToScene = true;
            bool completedCleanly = false;
            try
            {
                yield return RoutinePlayCover(coverDuration, onCovered);

                // Screen is organically blanketed by clouds. Load scene in background.
                if (!string.IsNullOrEmpty(targetSceneName))
                {
                    AsyncOperation asyncLoad = SceneManager.LoadSceneAsync(targetSceneName);
                    if (asyncLoad == null)
                    {
                        Debug.LogError($"[CloudTransitionManager] LoadSceneAsync returned null for scene '{targetSceneName}'. Aborting transition cleanly.");
                        yield break;
                    }

                    float holdTime = 0f;
                    while (!asyncLoad.isDone)
                    {
                        holdTime += Time.unscaledDeltaTime;
                        SetCloudProgress(1f, holdTime);
                        yield return null;
                    }
                }

                // Cinematic settle pause
                yield return new WaitForSecondsRealtime(revealDelayAfterSceneLoad);
                yield return RoutinePlayReveal(revealDuration, onRevealed);
                completedCleanly = true;
            }
            finally
            {
                isTransitioningToScene = false;
                if (!completedCleanly)
                {
                    SetCloudProgress(0f, 0f);
                    if (canvasGroup != null)
                    {
                        canvasGroup.alpha = 0f;
                        canvasGroup.blocksRaycasts = false;
                    }
                    isCoveringScreen = false;
                    isTransitioning = false;
                    _currentPhase = CloudTransitionPhase.UncoveredIdle;
                    activeTransitionCoroutine = null;
                    UnlockPlayer();
                }
            }
        }

        private void OnDisable()
        {
            if (isTransitioning || isTransitioningToScene || isCoveringScreen)
            {
                SetCloudProgress(0f, 0f);
                if (canvasGroup != null)
                {
                    canvasGroup.alpha = 0f;
                    canvasGroup.blocksRaycasts = false;
                }
                isCoveringScreen = false;
                isTransitioning = false;
                isTransitioningToScene = false;
                _currentPhase = CloudTransitionPhase.UncoveredIdle;
                activeTransitionCoroutine = null;
                UnlockPlayer();
            }
        }

        #endregion

        #region Procedural Audio

        private void PlayCoverSound()
        {
            if (!playSoundEffects || audioSource == null) return;
            AudioClip clip = customCoverSfx != null ? customCoverSfx : GetOrCreateCoverClip();
            if (clip != null)
            {
                audioSource.PlayOneShot(clip, sfxVolume);
            }
        }

        private void PlayRevealSound()
        {
            if (!playSoundEffects || audioSource == null) return;
            AudioClip clip = customRevealSfx != null ? customRevealSfx : GetOrCreateRevealClip();
            if (clip != null)
            {
                audioSource.PlayOneShot(clip, sfxVolume * 0.85f);
            }
        }

        private static AudioClip cachedCoverClip;
        private static AudioClip GetOrCreateCoverClip()
        {
            if (cachedCoverClip != null) return cachedCoverClip;
            var rnd = new System.Random(42);
            cachedCoverClip = ProceduralAudioSynth.Synthesize("CinematicCloudWhoosh", 0.42f, ProceduralAudioSynth.StandardSampleRate, (t, progress) =>
            {
                float env = Mathf.Sin(progress * Mathf.PI);
                float noise = (float)(rnd.NextDouble() * 2.0 - 1.0);
                float hum = Mathf.Sin(2f * Mathf.PI * 135f * t);
                return (noise * 0.25f + hum * 0.18f) * env * 0.35f;
            });
            return cachedCoverClip;
        }

        private static AudioClip cachedRevealClip;
        private static AudioClip GetOrCreateRevealClip()
        {
            if (cachedRevealClip != null) return cachedRevealClip;
            float[] freqs = { 349.23f, 440.00f, 523.25f, 659.25f, 880.00f };
            cachedRevealClip = ProceduralAudioSynth.Synthesize("CinematicCloudChime", 0.45f, ProceduralAudioSynth.StandardSampleRate, (t, _) =>
            {
                float signal = 0f;
                for (int f = 0; f < freqs.Length; f++)
                {
                    float noteTime = Mathf.Max(0f, t - f * 0.04f);
                    signal += Mathf.Sin(2f * Mathf.PI * freqs[f] * noteTime) * Mathf.Exp(-noteTime * 6.0f) * 0.18f;
                }
                return (signal + Mathf.Sin(2f * Mathf.PI * 880f * t) * Mathf.Exp(-t * 5.0f) * 0.05f) * 0.35f;
            });
            return cachedRevealClip;
        }

        #endregion
    }
}
