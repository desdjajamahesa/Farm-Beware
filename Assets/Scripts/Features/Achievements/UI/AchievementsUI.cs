using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using TMPro;
using FarmBeware.Core.Runtime;
using FeaturesAchievements.Core;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace FeaturesAchievements.UI
{
    /// <summary>
    /// Procedural WoodenBoard_TwoColumn modal displaying all 74 achievements with category tabs,
    /// Unlocked/Locked filters, numeric progress bars, reward highlights, and [K] hotkey / Esc handling.
    /// Operates strictly against narrow ISP contracts (IAchievementQuery / IAchievementRewardActions).
    /// </summary>
    [DisallowMultipleComponent]
    public class AchievementsUI : MonoBehaviour, IModalWindow
    {
        private sealed class CardRowWidgets
        {
            public string BoundAchievementId;
            public GameObject Root;
            public UnityEngine.UI.Image Background;
            public UnityEngine.UI.Image AccentStripe;
            public TextMeshProUGUI HeaderText;
            public UnityEngine.UI.Image DifficultyBadgeBg;
            public TextMeshProUGUI DifficultyBadgeText;
            public TextMeshProUGUI RequirementText;
            public GameObject RewardContainer;
            public TextMeshProUGUI RewardText;
            public UnityEngine.UI.Button ClaimButton;
            public UnityEngine.UI.Image ClaimButtonBg;
            public TextMeshProUGUI ClaimButtonText;
            public UnityEngine.UI.Image ProgressFill;
            public TextMeshProUGUI ProgressText;
            public UnityAction ClaimAction;
        }

        private readonly struct StateFilterTabDefinition
        {
            public readonly string ButtonName;
            public readonly string Label;
            public readonly AchievementStateFilter Filter;

            public StateFilterTabDefinition(string buttonName, string label, AchievementStateFilter filter)
            {
                ButtonName = buttonName;
                Label = label;
                Filter = filter;
            }
        }

        private static readonly StateFilterTabDefinition[] StateFilterTabs =
        {
            new StateFilterTabDefinition("Btn_State_All", "All", AchievementStateFilter.All),
            new StateFilterTabDefinition("Btn_State_Unlocked", "Unlocked", AchievementStateFilter.Unlocked),
            new StateFilterTabDefinition("Btn_State_Claimable", "Claim", AchievementStateFilter.Claimable),
            new StateFilterTabDefinition("Btn_State_Locked", "Locked", AchievementStateFilter.Locked)
        };

        private static readonly AchievementCategory[] CategoryOrder =
        {
            AchievementCategory.Farming,
            AchievementCategory.Economy,
            AchievementCategory.Cooking,
            AchievementCategory.Combat,
            AchievementCategory.Boss,
            AchievementCategory.WeaponUpgrade,
            AchievementCategory.Survival,
            AchievementCategory.Special
        };

        private static AchievementsUI _instance;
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

            if (string.Equals(scene.name, SceneNames.MainMenuScene, StringComparison.Ordinal))
            {
                if (_instance != null && _instance.IsOpen)
                {
                    _instance.CloseAchievements();
                }
                return;
            }

            EnsureInstanceForCurrentScene();
        }

        private static void EnsureInstanceForCurrentScene()
        {
            Scene active = SceneManager.GetActiveScene();
            if (string.Equals(active.name, SceneNames.MainMenuScene, StringComparison.Ordinal)) return;
            EnsureInstance();
        }

        public static AchievementsUI Instance
        {
            get
            {
                if (!Application.isPlaying) _isQuitting = false;
                else if (_isQuitting) return null;

                if (_instance == null)
                {
                    _instance = FindFirstObjectByType<AchievementsUI>(FindObjectsInactive.Include);
                }
                return _instance;
            }
            private set => _instance = value;
        }

        public static AchievementsUI EnsureInstance()
        {
            if (Instance != null) return Instance;

            var host = new GameObject("AchievementsUI");
            Canvas mainCanvas = CanvasHelper.ResolveMainUICanvas();
            if (mainCanvas != null)
            {
                host.transform.SetParent(mainCanvas.transform, false);
            }
            return host.AddComponent<AchievementsUI>();
        }

        [Header("UI References (Auto-Built if Null)")]
        [SerializeField] private GameObject panelRoot;
        [SerializeField] private Transform achievementsContent;
        [SerializeField] private TextMeshProUGUI summaryText;
        [SerializeField] private UnityEngine.UI.Button closeXButton;
        [SerializeField] private UnityEngine.UI.Button closeFooterButton;
        [SerializeField] private UnityEngine.UI.Button backdropButton;
        [SerializeField] private UnityEngine.UI.ScrollRect scrollRect;

        private readonly List<AchievementEntrySnapshot> _allEntries = new List<AchievementEntrySnapshot>(74);
        private readonly List<AchievementEntrySnapshot> _filteredEntries = new List<AchievementEntrySnapshot>(74);
        private readonly List<CardRowWidgets> _cardPool = new List<CardRowWidgets>(74);

        private readonly UnityEngine.UI.Button[] _stateButtons = new UnityEngine.UI.Button[4];
        private readonly TextMeshProUGUI[] _stateLabels = new TextMeshProUGUI[4];
        private readonly UnityEngine.UI.Button[] _categoryButtons = new UnityEngine.UI.Button[9];
        private readonly TextMeshProUGUI[] _categoryLabels = new TextMeshProUGUI[9];
        private readonly int[] _catUnlockedCounts = new int[8];
        private readonly int[] _catTotalCounts = new int[8];

        private UnityEngine.UI.Button claimAllButton;
        private UnityEngine.UI.Image claimAllButtonBg;
        private TextMeshProUGUI claimAllButtonText;
        private GameObject bossTrophyStrip;
        private TextMeshProUGUI bossTrophyStripText;
        private RectTransform scrollViewRect;

        private AchievementStateFilter _stateFilter = AchievementStateFilter.All;
        private AchievementCategory? _categoryFilter = null;
        private AchievementSummarySnapshot _summary;
        private IAchievementQuery _subscribedQuery;
        private bool _isOpen;
        private bool _ownsProceduralRoot;

        // Cached lazy DIP services (cleared in OnDisable/OnDestroy)
        private IAchievementQuery _cachedQuery;
        private IAchievementRewardActions _cachedActions;
        private IModalStackService _cachedModalStack;
        private IPlayerInputLockService _cachedInputLock;
        private ICutsceneService _cachedCutscene;
        private ITrophyService _cachedTrophy;
        private INarrativeFactBoard _cachedFactBoard;

        private UnityAction[] _stateFilterHandlers;
        private UnityAction[] _categoryFilterHandlers;

        public bool IsOpen => _isOpen;
        public bool CanDismissWithEscape => true;
        public AchievementStateFilter CurrentStateFilter => _stateFilter;
        public AchievementCategory? CurrentCategoryFilter => _categoryFilter;
        public AchievementSummarySnapshot Summary => _summary;
        public IReadOnlyList<AchievementEntrySnapshot> AllEntries => _allEntries;
        public IReadOnlyList<AchievementEntrySnapshot> DisplayedEntries => _filteredEntries;
        public int PooledRowCount => _cardPool.Count;
        public bool IsBossTrophyStripVisible => bossTrophyStrip != null && bossTrophyStrip.activeSelf;
        public string BossTrophyStripText => bossTrophyStripText != null ? bossTrophyStripText.text : string.Empty;
        public bool CanOpenNow => CanOpenWithHotkey();

        void IModalWindow.OpenModal() => OpenAchievements();
        void IModalWindow.CloseModal() => CloseAchievements();

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
        }

        private void OnDisable()
        {
            UnsubscribeEvents();
            ClearCachedServices();
        }

        private void OnApplicationQuit()
        {
            _isQuitting = true;
        }

        private void OnDestroy()
        {
            UnsubscribeEvents();
            UnbindAllButtonListeners();

            if (_isOpen)
            {
                _isOpen = false;
                IModalStackService modalStack = ResolveModalStackService();
                if (modalStack != null) modalStack.PopSpecific(this);

                IPlayerInputLockService inputLock = ResolveInputLockService();
                if (inputLock != null) inputLock.RemoveInputLock("AchievementsUI");
            }

            ClearCachedServices();

            if (_ownsProceduralRoot && panelRoot != null)
            {
                if (Application.isPlaying) Destroy(panelRoot);
                else DestroyImmediate(panelRoot);
                panelRoot = null;
                _ownsProceduralRoot = false;
            }

            if (_instance == this)
            {
                _instance = null;
            }
        }

        private static T ResolveCachedService<T>(ref T cache) where T : class
        {
            if (cache is UnityEngine.Object unityObj && unityObj == null) cache = null;
            if (cache == null) ServiceLocator.TryGet(out cache);
            return cache;
        }

        private void ClearCachedServices()
        {
            _cachedQuery = null;
            _cachedActions = null;
            _cachedModalStack = null;
            _cachedInputLock = null;
            _cachedCutscene = null;
            _cachedTrophy = null;
            _cachedFactBoard = null;
        }

        private static bool TryGetAchievementManagerFallback<T>(out T service) where T : class
        {
            AchievementManager mgr = AchievementManager.Instance;
            if (mgr is T typed)
            {
                service = typed;
                return true;
            }

            service = null;
            return false;
        }

        private IAchievementQuery ResolveAchievementQuery()
        {
            IAchievementQuery query = ResolveCachedService(ref _cachedQuery);
            if (query == null && TryGetAchievementManagerFallback(out IAchievementQuery fallback))
            {
                _cachedQuery = fallback;
                query = fallback;
            }
            return query;
        }

        private IAchievementRewardActions ResolveAchievementActions()
        {
            IAchievementRewardActions actions = ResolveCachedService(ref _cachedActions);
            if (actions == null && TryGetAchievementManagerFallback(out IAchievementRewardActions fallback))
            {
                _cachedActions = fallback;
                actions = fallback;
            }
            return actions;
        }

        private IModalStackService ResolveModalStackService()
        {
            IModalStackService stack = ResolveCachedService(ref _cachedModalStack);
            if (stack == null && ModalStackManager.HasInstance)
            {
                ModalStackManager fallback = ModalStackManager.Instance;
                if (fallback != null)
                {
                    _cachedModalStack = fallback;
                    stack = fallback;
                }
            }
            return stack;
        }

        private IPlayerInputLockService ResolveInputLockService() => ResolveCachedService(ref _cachedInputLock);
        private ICutsceneService ResolveCutsceneService() => ResolveCachedService(ref _cachedCutscene);
        private ITrophyService ResolveTrophyService() => ResolveCachedService(ref _cachedTrophy);
        private INarrativeFactBoard ResolveNarrativeFactBoard() => ResolveCachedService(ref _cachedFactBoard);

        private void Update()
        {
            SimulateFrame(Time.unscaledDeltaTime);
        }

        /// <summary>
        /// Zero-GC frame tick checking the [K] hotkey. Escape dismissal is delegated exclusively to ModalStackManager (LIFO).
        /// </summary>
        public void SimulateFrame(float deltaTime)
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current == null) return;

            if (Keyboard.current.kKey.wasPressedThisFrame)
            {
                if (_isOpen)
                {
                    CloseAchievements();
                }
                else if (CanOpenWithHotkey())
                {
                    OpenAchievements();
                }
            }
#endif
        }

        public void ToggleAchievements()
        {
            if (_isOpen) CloseAchievements();
            else OpenAchievements();
        }

        public void OpenAchievements()
        {
            EnsureUIHierarchy();
            if (panelRoot == null) return;

            SubscribeEvents();

            IPlayerInputLockService inputLock = ResolveInputLockService();
            if (inputLock != null) inputLock.AddInputLock("AchievementsUI");

            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;

            _isOpen = true;
            panelRoot.SetActive(true);
            panelRoot.transform.SetAsLastSibling();

            IModalStackService modalStack = ResolveModalStackService();
            if (modalStack != null) modalStack.Push(this);

            IAchievementRewardActions actions = ResolveAchievementActions();
            if (actions != null) actions.MarkAllRead();

            RefreshAchievements();
            if (scrollRect != null)
            {
                scrollRect.verticalNormalizedPosition = 1f;
            }
        }

        public void CloseAchievements()
        {
            bool wasOpen = _isOpen || (panelRoot != null && panelRoot.activeSelf);
            _isOpen = false;

            if (panelRoot != null)
            {
                panelRoot.SetActive(false);
            }

            UnsubscribeEvents();

            if (wasOpen)
            {
                UIModalHelper.LastFrameUIPanelClosed = Time.frameCount;

                IModalStackService modalStack = ResolveModalStackService();
                if (modalStack != null) modalStack.PopSpecific(this);

                IPlayerInputLockService inputLock = ResolveInputLockService();
                if (inputLock != null) inputLock.RemoveInputLock("AchievementsUI");

                Cursor.visible = true;
                Cursor.lockState = CursorLockMode.None;
            }
        }

        public void SetStateFilter(AchievementStateFilter stateFilter)
        {
            _stateFilter = stateFilter;
            RefreshAchievements();
            if (scrollRect != null) scrollRect.verticalNormalizedPosition = 1f;
        }

        public void SetCategoryFilter(AchievementCategory? categoryFilter)
        {
            _categoryFilter = categoryFilter;
            RefreshAchievements();
            if (scrollRect != null) scrollRect.verticalNormalizedPosition = 1f;
        }

        public void RefreshAchievements()
        {
            EnsureUIHierarchy();

            IAchievementQuery query = ResolveAchievementQuery();
            INarrativeFactBoard factBoard = ResolveNarrativeFactBoard();
            _summary = AchievementViewAggregator.BuildEntries(query, _allEntries, factBoard);
            AchievementViewAggregator.FilterEntries(_allEntries, _categoryFilter, _stateFilter, _filteredEntries);

            UpdateBossTrophyStrip();
            UpdateSummaryAndTabs();
            SyncCardPool();
        }

        public void EnsureUIHierarchy()
        {
            if (panelRoot != null)
            {
                BindButtons();
                return;
            }

            Canvas canvas = CanvasHelper.ResolveMainUICanvas();
            if (canvas == null) return;

            Transform existing = canvas.transform.Find("Panel_Achievements");
            if (existing != null)
            {
                panelRoot = existing.gameObject;
                _ownsProceduralRoot = false;
                ResolveExistingReferences();
                BindButtons();
                return;
            }

            panelRoot = new GameObject("Panel_Achievements", typeof(RectTransform), typeof(Canvas), typeof(UnityEngine.UI.GraphicRaycaster));
            _ownsProceduralRoot = true;
            panelRoot.transform.SetParent(canvas.transform, false);

            var rootRt = panelRoot.GetComponent<RectTransform>();
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero;
            rootRt.offsetMax = Vector2.zero;

            var overrideCanvas = panelRoot.GetComponent<Canvas>();
            overrideCanvas.overrideSorting = true;
            overrideCanvas.sortingOrder = 710;

            var backdropGO = new GameObject("BackdropDimmer", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button));
            backdropGO.transform.SetParent(panelRoot.transform, false);
            var bdRt = backdropGO.GetComponent<RectTransform>();
            bdRt.anchorMin = Vector2.zero;
            bdRt.anchorMax = Vector2.one;
            bdRt.offsetMin = Vector2.zero;
            bdRt.offsetMax = Vector2.zero;
            var bdImg = backdropGO.GetComponent<UnityEngine.UI.Image>();
            bdImg.color = WoodenBoardStyle.DimBackdrop;
            bdImg.raycastTarget = true;
            backdropButton = backdropGO.GetComponent<UnityEngine.UI.Button>();
            backdropButton.transition = UnityEngine.UI.Selectable.Transition.None;

            var cardGO = new GameObject("AchievementsModalCard", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            cardGO.transform.SetParent(panelRoot.transform, false);
            var cardRt = cardGO.GetComponent<RectTransform>();
            cardRt.anchorMin = new Vector2(0.5f, 0.5f);
            cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            cardRt.pivot = new Vector2(0.5f, 0.5f);
            cardRt.sizeDelta = new Vector2(1280f, 715f);
            var cardImg = cardGO.GetComponent<UnityEngine.UI.Image>();
            WoodenBoardStyle.ApplyBoardBackground(cardImg);
            cardImg.raycastTarget = true;

            var plaqueTmp = WoodenBoardStyle.EnsurePlaqueTitle<TextMeshProUGUI>(cardGO.transform);
            if (plaqueTmp != null)
            {
                plaqueTmp.text = "ACHIEVEMENTS [K]";
                plaqueTmp.fontSize = 22f;
                plaqueTmp.fontStyle = FontStyles.Bold;
                plaqueTmp.alignment = TextAlignmentOptions.Center;
            }

            GameObject headerBar = CreateAnchoredBar(
                cardGO.transform,
                "HeaderBar",
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero,
                new Color(0f, 0f, 0f, 0f));

            closeXButton = CreateButton(
                headerBar.transform,
                "Btn_XClose",
                "X",
                36f,
                36f,
                WoodenBoardStyle.BtnDanger,
                Color.white,
                17f);
            var xRt = closeXButton.GetComponent<RectTransform>();
            xRt.anchorMin = WoodenBoardStyle.CloseButtonAnchor;
            xRt.anchorMax = WoodenBoardStyle.CloseButtonAnchor;
            xRt.pivot = new Vector2(0.5f, 0.5f);
            xRt.anchoredPosition = Vector2.zero;

            GameObject filterBar = CreateAnchoredBar(
                cardGO.transform,
                "FilterSummaryBar",
                new Vector2(WoodenBoardStyle.LeftPaneMin.x, 0.165f),
                new Vector2(WoodenBoardStyle.LeftPaneMax.x, WoodenBoardStyle.LeftPaneMax.y),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(-12f, -10f),
                WoodenBoardStyle.DarkOakOverlay);

            summaryText = CreateLabel(
                filterBar.transform,
                "SummaryText",
                "Unlocked: 0 / 74 (0%)",
                13f,
                FontStyles.Bold,
                WoodenBoardStyle.TextCream,
                TextAlignmentOptions.Center,
                new Vector2(0.05f, 0.855f),
                new Vector2(0.95f, 0.985f),
                Vector2.zero);

            claimAllButton = CreateButton(
                filterBar.transform,
                "Btn_ClaimAll",
                "ALL REWARDS CLAIMED",
                200f,
                28f,
                WoodenBoardStyle.BtnDisabled,
                Color.white,
                11.5f);
            claimAllButtonBg = claimAllButton.GetComponent<UnityEngine.UI.Image>();
            claimAllButtonText = claimAllButton.GetComponentInChildren<TextMeshProUGUI>(true);
            var claimAllRt = claimAllButton.GetComponent<RectTransform>();
            claimAllRt.anchorMin = new Vector2(0.05f, 0.775f);
            claimAllRt.anchorMax = new Vector2(0.95f, 0.845f);
            claimAllRt.offsetMin = Vector2.zero;
            claimAllRt.offsetMax = Vector2.zero;

            GameObject stateRow = CreateAnchoredBar(
                filterBar.transform,
                "StateFilterRow",
                new Vector2(0.05f, 0.685f),
                new Vector2(0.95f, 0.765f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero,
                new Color(0f, 0f, 0f, 0f));
            var stateHlg = stateRow.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            stateHlg.spacing = 4f;
            stateHlg.childAlignment = TextAnchor.MiddleCenter;
            stateHlg.childControlWidth = true;
            stateHlg.childControlHeight = true;
            stateHlg.childForceExpandWidth = true;
            stateHlg.childForceExpandHeight = true;

            for (int i = 0; i < StateFilterTabs.Length; i++)
            {
                _stateButtons[i] = CreateStateButton(
                    stateRow.transform,
                    StateFilterTabs[i].ButtonName,
                    StateFilterTabs[i].Label,
                    out _stateLabels[i]);
            }

            GameObject catTabs = CreateAnchoredBar(
                filterBar.transform,
                "CategoryTabs",
                new Vector2(0.05f, 0.02f),
                new Vector2(0.95f, 0.675f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero,
                new Color(0f, 0f, 0f, 0f));
            var catVlg = catTabs.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            catVlg.padding = new RectOffset(4, 4, 4, 4);
            catVlg.spacing = 4f;
            catVlg.childAlignment = TextAnchor.UpperCenter;
            catVlg.childControlWidth = true;
            catVlg.childControlHeight = true;
            catVlg.childForceExpandWidth = true;
            catVlg.childForceExpandHeight = true;

            _categoryButtons[0] = CreateCategoryButton(catTabs.transform, "Btn_Cat_All", "All Categories", out _categoryLabels[0]);
            for (int i = 0; i < CategoryOrder.Length; i++)
            {
                AchievementCategory cat = CategoryOrder[i];
                _categoryButtons[i + 1] = CreateCategoryButton(
                    catTabs.transform,
                    $"Btn_Cat_{cat}",
                    AchievementViewAggregator.GetCategoryLabel(cat),
                    out _categoryLabels[i + 1]);
            }

            GameObject footerBar = CreateAnchoredBar(
                cardGO.transform,
                "FooterBar",
                new Vector2(WoodenBoardStyle.LeftPaneMin.x, WoodenBoardStyle.LeftPaneMin.y),
                new Vector2(WoodenBoardStyle.LeftPaneMax.x, 0.160f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(-12f, -4f),
                new Color(0f, 0f, 0f, 0f));

            closeFooterButton = CreateButton(
                footerBar.transform,
                "Btn_CloseFooter",
                "Close [K]",
                200f,
                34f,
                WoodenBoardStyle.BtnSecondary,
                WoodenBoardStyle.TextCream,
                14f);
            var fCloseRt = closeFooterButton.GetComponent<RectTransform>();
            fCloseRt.anchorMin = new Vector2(0.06f, 0.10f);
            fCloseRt.anchorMax = new Vector2(0.94f, 0.85f);
            fCloseRt.offsetMin = Vector2.zero;
            fCloseRt.offsetMax = Vector2.zero;

            bossTrophyStrip = new GameObject("BossTrophyStrip", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Outline));
            bossTrophyStrip.transform.SetParent(cardGO.transform, false);
            var stripRt = bossTrophyStrip.GetComponent<RectTransform>();
            WoodenBoardStyle.SetAnchorRegion(
                stripRt,
                new Vector2(WoodenBoardStyle.RightPaneMin.x, 0.785f),
                WoodenBoardStyle.RightPaneMax,
                10f, 2f, 10f, 8f);
            var stripBg = bossTrophyStrip.GetComponent<UnityEngine.UI.Image>();
            stripBg.sprite = ProceduralUIAssetCache.GetRoundedBarSprite();
            stripBg.type = UnityEngine.UI.Image.Type.Sliced;
            stripBg.color = WoodenBoardStyle.DarkOakHeader;
            stripBg.raycastTarget = false;
            var stripOutline = bossTrophyStrip.GetComponent<UnityEngine.UI.Outline>();
            stripOutline.effectColor = WoodenBoardStyle.GoldTrim;
            stripOutline.effectDistance = new Vector2(1.5f, -1.5f);

            bossTrophyStripText = CreateLabel(
                bossTrophyStrip.transform,
                "BossTrophyText",
                "BOSS TROPHIES: 0 / 3",
                12.5f,
                FontStyles.Bold,
                WoodenBoardStyle.TextCream,
                TextAlignmentOptions.Center,
                new Vector2(0.02f, 0.05f),
                new Vector2(0.98f, 0.95f),
                Vector2.zero);
            bossTrophyStrip.SetActive(false);

            var scrollGO = new GameObject("AchievementsScrollView", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.ScrollRect));
            scrollGO.transform.SetParent(cardGO.transform, false);
            scrollViewRect = scrollGO.GetComponent<RectTransform>();
            WoodenBoardStyle.SetAnchorRegion(scrollViewRect, WoodenBoardStyle.RightPaneMin, WoodenBoardStyle.RightPaneMax, 10f, 8f, 10f, 8f);
            var sBg = scrollGO.GetComponent<UnityEngine.UI.Image>();
            sBg.sprite = ProceduralUIAssetCache.GetRoundedBarSprite();
            sBg.type = UnityEngine.UI.Image.Type.Sliced;
            sBg.color = WoodenBoardStyle.DarkOakOverlay;
            sBg.raycastTarget = true;

            scrollRect = scrollGO.GetComponent<UnityEngine.UI.ScrollRect>();
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.movementType = UnityEngine.UI.ScrollRect.MovementType.Clamped;
            scrollRect.scrollSensitivity = 32f;

            var viewportGO = new GameObject("Viewport", typeof(RectTransform), typeof(UnityEngine.UI.RectMask2D));
            viewportGO.transform.SetParent(scrollGO.transform, false);
            var vpRt = viewportGO.GetComponent<RectTransform>();
            vpRt.anchorMin = Vector2.zero;
            vpRt.anchorMax = Vector2.one;
            vpRt.offsetMin = Vector2.zero;
            vpRt.offsetMax = Vector2.zero;
            scrollRect.viewport = vpRt;

            var contentGO = new GameObject("AchievementsContent", typeof(RectTransform), typeof(UnityEngine.UI.VerticalLayoutGroup), typeof(UnityEngine.UI.ContentSizeFitter));
            contentGO.transform.SetParent(viewportGO.transform, false);
            var contentRt = contentGO.GetComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.anchoredPosition = Vector2.zero;
            contentRt.sizeDelta = Vector2.zero;

            var contentVlg = contentGO.GetComponent<UnityEngine.UI.VerticalLayoutGroup>();
            contentVlg.padding = new RectOffset(12, 12, 12, 12);
            contentVlg.spacing = 8f;
            contentVlg.childAlignment = TextAnchor.UpperCenter;
            contentVlg.childControlWidth = true;
            contentVlg.childControlHeight = true;
            contentVlg.childForceExpandWidth = true;
            contentVlg.childForceExpandHeight = false;

            var csf = contentGO.GetComponent<UnityEngine.UI.ContentSizeFitter>();
            csf.horizontalFit = UnityEngine.UI.ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;

            scrollRect.content = contentRt;
            achievementsContent = contentGO.transform;

            BindButtons();
            panelRoot.SetActive(false);
        }

        private bool CanOpenWithHotkey()
        {
            Scene active = SceneManager.GetActiveScene();
            if (string.Equals(active.name, SceneNames.MainMenuScene, StringComparison.Ordinal)) return false;
            if (UIModalHelper.IsSaveUIOpen || UIModalHelper.HasActivePauseLock || UIModalHelper.IsPauseMenuBlocked) return false;
            if (Time.frameCount == UIModalHelper.LastFrameUIPanelClosed) return false;

            ICutsceneService cutscene = ResolveCutsceneService();
            if (cutscene != null && (cutscene.IsCutscenePlaying || cutscene.IsBossFocusActive))
            {
                return false;
            }

            ITrophyService trophy = ResolveTrophyService();
            if (trophy != null && trophy.IsInTrophyMode) return false;

            IModalStackService modalStack = ResolveModalStackService();
            if (modalStack != null && modalStack.HasActiveModal) return false;

            IPlayerInputLockService inputLock = ResolveInputLockService();
            if (inputLock != null && inputLock.IsInputLocked) return false;

            return true;
        }

        private void SubscribeEvents()
        {
            IAchievementQuery query = ResolveAchievementQuery();
            if (query != null && !ReferenceEquals(_subscribedQuery, query))
            {
                UnsubscribeEvents();
                _subscribedQuery = query;
                _subscribedQuery.OnAchievementsChanged += HandleAchievementsChanged;
            }
        }

        private void UnsubscribeEvents()
        {
            if (_subscribedQuery != null)
            {
                _subscribedQuery.OnAchievementsChanged -= HandleAchievementsChanged;
                _subscribedQuery = null;
            }
        }

        private void HandleAchievementsChanged()
        {
            if (_isOpen) RefreshAchievements();
        }

        private void UpdateBossTrophyStrip()
        {
            if (bossTrophyStrip == null || scrollViewRect == null) return;

            bool showBossStrip = _categoryFilter.HasValue && _categoryFilter.Value == AchievementCategory.Boss;
            bossTrophyStrip.SetActive(showBossStrip);

            if (showBossStrip)
            {
                WoodenBoardStyle.SetAnchorRegion(
                    scrollViewRect,
                    WoodenBoardStyle.RightPaneMin,
                    new Vector2(WoodenBoardStyle.RightPaneMax.x, 0.780f),
                    10f, 8f, 10f, 4f);

                if (bossTrophyStripText != null)
                {
                    bossTrophyStripText.text = AchievementTextFormatter.FormatBossTrophyStripText(
                        _summary.BossTrophiesUnlockedCount,
                        _summary.BossTrophyBitmask);
                }
            }
            else
            {
                WoodenBoardStyle.SetAnchorRegion(
                    scrollViewRect,
                    WoodenBoardStyle.RightPaneMin,
                    WoodenBoardStyle.RightPaneMax,
                    10f, 8f, 10f, 8f);
            }
        }

        private void UpdateSummaryAndTabs()
        {
            if (summaryText != null)
            {
                summaryText.text = AchievementTextFormatter.FormatSummaryText(
                    _summary.UnlockedCount,
                    _summary.TotalCount,
                    _summary.CompletionPercent,
                    _summary.LockedCount);
            }

            if (claimAllButton != null)
            {
                bool hasClaimable = _summary.UnclaimedRewardCount > 0;
                claimAllButton.interactable = hasClaimable;
                if (claimAllButtonBg != null)
                {
                    claimAllButtonBg.color = hasClaimable ? WoodenBoardStyle.BtnPrimary : WoodenBoardStyle.BtnDisabled;
                }
                if (claimAllButtonText != null)
                {
                    claimAllButtonText.text = AchievementTextFormatter.FormatClaimAllLabel(_summary.UnclaimedRewardCount);
                }
            }

            for (int i = 0; i < StateFilterTabs.Length; i++)
            {
                UpdateTabVisual(_stateButtons[i], _stateLabels[i], _stateFilter == StateFilterTabs[i].Filter);
            }

            AchievementViewAggregator.ComputeCategoryCounts(_allEntries, _catUnlockedCounts, _catTotalCounts);

            if (_categoryLabels[0] != null)
            {
                _categoryLabels[0].text = AchievementTextFormatter.FormatAllCategoriesLabel(_summary.UnlockedCount, _summary.TotalCount);
            }
            UpdateTabVisual(_categoryButtons[0], _categoryLabels[0], !_categoryFilter.HasValue);

            for (int i = 0; i < CategoryOrder.Length; i++)
            {
                AchievementCategory cat = CategoryOrder[i];
                bool active = _categoryFilter.HasValue && _categoryFilter.Value == cat;
                if (_categoryLabels[i + 1] != null)
                {
                    _categoryLabels[i + 1].text = AchievementTextFormatter.FormatCategoryTabLabel(
                        AchievementViewAggregator.GetCategoryLabel(cat),
                        AchievementViewAggregator.GetCategoryAccentHex(cat),
                        _catUnlockedCounts[(int)cat],
                        _catTotalCounts[(int)cat],
                        active);
                }
                UpdateTabVisual(_categoryButtons[i + 1], _categoryLabels[i + 1], active);
            }
        }

        private static void UpdateTabVisual(UnityEngine.UI.Button btn, TextMeshProUGUI label, bool active)
        {
            if (label != null)
            {
                label.color = active ? new Color(0.14f, 0.08f, 0.03f, 1f) : WoodenBoardStyle.TextCream;
            }
            if (btn != null && btn.TryGetComponent<UnityEngine.UI.Image>(out var img))
            {
                img.color = active ? WoodenBoardStyle.TextGoldAccent : WoodenBoardStyle.TabInactive;
            }
        }

        private void SyncCardPool()
        {
            if (achievementsContent == null) return;

            int needed = _filteredEntries.Count;
            while (_cardPool.Count < needed)
            {
                _cardPool.Add(CreateCardRow(_cardPool.Count));
            }

            for (int i = 0; i < _cardPool.Count; i++)
            {
                CardRowWidgets row = _cardPool[i];
                if (i < needed)
                {
                    row.Root.SetActive(true);
                    PopulateCardRow(row, _filteredEntries[i]);
                }
                else
                {
                    row.Root.SetActive(false);
                }
            }
        }

        private CardRowWidgets CreateCardRow(int index)
        {
            var cardGO = new GameObject($"AchievementCard_{index}", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.LayoutElement));
            cardGO.transform.SetParent(achievementsContent, false);

            var le = cardGO.GetComponent<UnityEngine.UI.LayoutElement>();
            le.minHeight = 90f;
            le.preferredHeight = 90f;

            var bgImg = cardGO.GetComponent<UnityEngine.UI.Image>();
            bgImg.sprite = ProceduralUIAssetCache.GetRoundedBarSprite();
            bgImg.type = UnityEngine.UI.Image.Type.Sliced;
            bgImg.raycastTarget = false;

            var stripeGO = new GameObject("AccentStripe", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            stripeGO.transform.SetParent(cardGO.transform, false);
            var sRt = stripeGO.GetComponent<RectTransform>();
            sRt.anchorMin = Vector2.zero;
            sRt.anchorMax = new Vector2(0f, 1f);
            sRt.pivot = new Vector2(0f, 0.5f);
            sRt.sizeDelta = new Vector2(7f, 0f);
            var stripeImg = stripeGO.GetComponent<UnityEngine.UI.Image>();
            stripeImg.raycastTarget = false;

            var innerGO = new GameObject("Inner", typeof(RectTransform));
            innerGO.transform.SetParent(cardGO.transform, false);
            var innerRt = innerGO.GetComponent<RectTransform>();
            innerRt.anchorMin = Vector2.zero;
            innerRt.anchorMax = Vector2.one;
            innerRt.offsetMin = new Vector2(18f, 8f);
            innerRt.offsetMax = new Vector2(-14f, -8f);

            var headerTmp = CreateLabel(
                innerGO.transform,
                "Title",
                string.Empty,
                15f,
                FontStyles.Bold,
                Color.white,
                TextAlignmentOptions.MidlineLeft,
                new Vector2(0f, 0.64f),
                new Vector2(0.80f, 1.0f),
                Vector2.zero);

            var diffGO = new GameObject("DifficultyBadge", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            diffGO.transform.SetParent(innerGO.transform, false);
            var dRt = diffGO.GetComponent<RectTransform>();
            dRt.anchorMin = new Vector2(0.81f, 0.67f);
            dRt.anchorMax = new Vector2(1.0f, 0.98f);
            dRt.offsetMin = Vector2.zero;
            dRt.offsetMax = Vector2.zero;
            var diffBg = diffGO.GetComponent<UnityEngine.UI.Image>();
            diffBg.sprite = ProceduralUIAssetCache.GetRoundedBarSprite();
            diffBg.type = UnityEngine.UI.Image.Type.Sliced;
            diffBg.raycastTarget = false;

            var diffTmp = CreateLabel(
                diffGO.transform,
                "DifficultyText",
                string.Empty,
                11.5f,
                FontStyles.Bold,
                Color.white,
                TextAlignmentOptions.Center,
                Vector2.zero,
                Vector2.one,
                Vector2.zero);

            var reqTmp = CreateLabel(
                innerGO.transform,
                "Requirement",
                string.Empty,
                12.5f,
                FontStyles.Normal,
                WoodenBoardStyle.TextCream,
                TextAlignmentOptions.MidlineLeft,
                new Vector2(0f, 0.34f),
                new Vector2(0.68f, 0.63f),
                Vector2.zero);

            var rewardGO = new GameObject("RewardBadge", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            rewardGO.transform.SetParent(innerGO.transform, false);
            var rwRt = rewardGO.GetComponent<RectTransform>();
            rwRt.anchorMin = new Vector2(0.69f, 0.35f);
            rwRt.anchorMax = new Vector2(1.0f, 0.63f);
            rwRt.offsetMin = Vector2.zero;
            rwRt.offsetMax = Vector2.zero;
            var rwBg = rewardGO.GetComponent<UnityEngine.UI.Image>();
            rwBg.sprite = ProceduralUIAssetCache.GetRoundedBarSprite();
            rwBg.type = UnityEngine.UI.Image.Type.Sliced;
            rwBg.color = new Color(0.45f, 0.32f, 0.08f, 0.92f);
            rwBg.raycastTarget = false;

            var rwTmp = CreateLabel(
                rewardGO.transform,
                "RewardText",
                string.Empty,
                11f,
                FontStyles.Bold,
                WoodenBoardStyle.TextGoldAccent,
                TextAlignmentOptions.Center,
                Vector2.zero,
                Vector2.one,
                Vector2.zero);

            var claimBtn = CreateButton(
                innerGO.transform,
                "Btn_Claim",
                "CLAIM",
                160f,
                26f,
                WoodenBoardStyle.BtnPrimary,
                Color.white,
                10.5f);
            var claimRt = claimBtn.GetComponent<RectTransform>();
            claimRt.anchorMin = new Vector2(0.69f, 0.34f);
            claimRt.anchorMax = new Vector2(1.0f, 0.64f);
            claimRt.offsetMin = Vector2.zero;
            claimRt.offsetMax = Vector2.zero;
            var claimBg = claimBtn.GetComponent<UnityEngine.UI.Image>();
            var claimTmp = claimBtn.GetComponentInChildren<TextMeshProUGUI>(true);
            if (claimTmp != null)
            {
                claimTmp.enableAutoSizing = true;
                claimTmp.fontSizeMin = 8.5f;
                claimTmp.fontSizeMax = 11f;
                claimTmp.textWrappingMode = TextWrappingModes.NoWrap;
                claimTmp.overflowMode = TextOverflowModes.Ellipsis;
            }
            claimBtn.gameObject.SetActive(false);

            var trackGO = new GameObject("ProgressTrack", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            trackGO.transform.SetParent(innerGO.transform, false);
            var trRt = trackGO.GetComponent<RectTransform>();
            trRt.anchorMin = new Vector2(0f, 0.06f);
            trRt.anchorMax = new Vector2(0.76f, 0.25f);
            trRt.offsetMin = Vector2.zero;
            trRt.offsetMax = Vector2.zero;
            var trImg = trackGO.GetComponent<UnityEngine.UI.Image>();
            trImg.sprite = ProceduralUIAssetCache.GetRoundedBarSprite();
            trImg.type = UnityEngine.UI.Image.Type.Sliced;
            trImg.color = new Color(0.08f, 0.05f, 0.03f, 0.92f);
            trImg.raycastTarget = false;

            var fillGO = new GameObject("ProgressFill", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            fillGO.transform.SetParent(trackGO.transform, false);
            var fillRt = fillGO.GetComponent<RectTransform>();
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = new Vector2(0f, 1f);
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;
            var fillImg = fillGO.GetComponent<UnityEngine.UI.Image>();
            fillImg.sprite = ProceduralUIAssetCache.GetRoundedBarSprite();
            fillImg.type = UnityEngine.UI.Image.Type.Sliced;
            fillImg.raycastTarget = false;

            var progTmp = CreateLabel(
                innerGO.transform,
                "ProgressText",
                string.Empty,
                12f,
                FontStyles.Bold,
                WoodenBoardStyle.TextCream,
                TextAlignmentOptions.MidlineRight,
                new Vector2(0.77f, 0.0f),
                new Vector2(1.0f, 0.30f),
                Vector2.zero);

            var widgets = new CardRowWidgets
            {
                BoundAchievementId = string.Empty,
                Root = cardGO,
                Background = bgImg,
                AccentStripe = stripeImg,
                HeaderText = headerTmp,
                DifficultyBadgeBg = diffBg,
                DifficultyBadgeText = diffTmp,
                RequirementText = reqTmp,
                RewardContainer = rewardGO,
                RewardText = rwTmp,
                ClaimButton = claimBtn,
                ClaimButtonBg = claimBg,
                ClaimButtonText = claimTmp,
                ProgressFill = fillImg,
                ProgressText = progTmp
            };

            widgets.ClaimAction = () => HandleClaimRowClicked(widgets);
            claimBtn.onClick.AddListener(widgets.ClaimAction);
            return widgets;
        }

        private void HandleClaimRowClicked(CardRowWidgets row)
        {
            if (row == null || string.IsNullOrEmpty(row.BoundAchievementId)) return;
            IAchievementQuery query = ResolveAchievementQuery();
            IAchievementRewardActions actions = ResolveAchievementActions();
            if (AchievementTextFormatter.TryClaimSingleIdempotent(query, actions, row.BoundAchievementId))
            {
                RefreshAchievements();
            }
        }

        private void HandleClaimAllClicked()
        {
            IAchievementQuery query = ResolveAchievementQuery();
            IAchievementRewardActions actions = ResolveAchievementActions();
            if (AchievementTextFormatter.TryClaimAllIdempotent(query, actions) > 0)
            {
                RefreshAchievements();
            }
        }

        private static void PopulateCardRow(CardRowWidgets row, AchievementEntrySnapshot entry)
        {
            row.BoundAchievementId = entry.Id;

            Color catColor = AchievementViewAggregator.GetCategoryAccentColor(entry.Category);
            string catHex = AchievementViewAggregator.GetCategoryAccentHex(entry.Category);
            Color stateAccent = entry.IsUnlocked
                ? new Color(0.28f, 0.86f, 0.44f, 1f)
                : catColor;

            row.Background.color = entry.IsUnlocked
                ? new Color(0.16f, 0.22f, 0.14f, 0.90f)
                : WoodenBoardStyle.DarkOakSubtle;
            row.AccentStripe.color = stateAccent;

            row.HeaderText.text = AchievementTextFormatter.FormatCardHeader(
                AchievementViewAggregator.GetCategoryLabel(entry.Category),
                catHex,
                entry.Title,
                entry.IsClaimable,
                entry.IsUnlocked);

            row.DifficultyBadgeBg.color = entry.IsUnlocked
                ? new Color(0.16f, 0.44f, 0.24f, 1f)
                : WoodenBoardStyle.DarkOakHeader;
            row.DifficultyBadgeText.color = AchievementViewAggregator.GetDifficultyColor(entry.Difficulty);
            row.DifficultyBadgeText.text = AchievementViewAggregator.GetDifficultyLabel(entry.Difficulty);

            row.RequirementText.text = entry.Requirement;

            if (entry.IsClaimable && row.ClaimButton != null)
            {
                row.RewardContainer.SetActive(false);
                row.ClaimButton.gameObject.SetActive(true);
                row.ClaimButton.interactable = true;
                if (row.ClaimButtonBg != null) row.ClaimButtonBg.color = WoodenBoardStyle.BtnPrimary;
                if (row.ClaimButtonText != null) row.ClaimButtonText.text = AchievementTextFormatter.FormatClaimButtonLabel(entry.RewardSummary, true);
            }
            else if (entry.HasReward && entry.RewardClaimed && row.ClaimButton != null)
            {
                row.RewardContainer.SetActive(false);
                row.ClaimButton.gameObject.SetActive(true);
                row.ClaimButton.interactable = false;
                if (row.ClaimButtonBg != null) row.ClaimButtonBg.color = new Color(0.16f, 0.38f, 0.22f, 0.85f);
                if (row.ClaimButtonText != null) row.ClaimButtonText.text = AchievementTextFormatter.FormatClaimButtonLabel(entry.RewardSummary, false);
            }
            else
            {
                if (row.ClaimButton != null) row.ClaimButton.gameObject.SetActive(false);
                bool hasReward = !string.IsNullOrEmpty(entry.RewardSummary);
                row.RewardContainer.SetActive(hasReward);
                if (hasReward)
                {
                    row.RewardText.text = entry.RewardSummary;
                }
            }

            float ratio = entry.TargetProgress > 0 ? Mathf.Clamp01((float)entry.CurrentProgress / entry.TargetProgress) : 0f;
            row.ProgressFill.rectTransform.anchorMax = new Vector2(ratio, 1f);
            row.ProgressFill.color = entry.IsUnlocked
                ? new Color(0.25f, 0.78f, 0.36f, 1f)
                : new Color(0.86f, 0.64f, 0.22f, 1f);

            row.ProgressText.text = AchievementTextFormatter.FormatProgressText(
                entry.CurrentProgress,
                entry.TargetProgress,
                entry.ProgressPercent);
            row.ProgressText.color = entry.IsUnlocked ? new Color(0.55f, 0.92f, 0.58f, 1f) : WoodenBoardStyle.TextMutedWarm;
        }

        private static T FindChildComponent<T>(Transform parent, string path) where T : Component
        {
            if (parent == null || string.IsNullOrEmpty(path)) return null;
            Transform child = parent.Find(path);
            return child != null ? child.GetComponent<T>() : null;
        }

        private void ResolveExistingReferences()
        {
            if (panelRoot == null) return;
            Transform card = panelRoot.transform.Find("AchievementsModalCard");
            if (card == null) return;

            if (summaryText == null) summaryText = FindChildComponent<TextMeshProUGUI>(card, "FilterSummaryBar/SummaryText");
            if (claimAllButton == null) claimAllButton = FindChildComponent<UnityEngine.UI.Button>(card, "FilterSummaryBar/Btn_ClaimAll");
            if (claimAllButtonBg == null && claimAllButton != null) claimAllButtonBg = claimAllButton.GetComponent<UnityEngine.UI.Image>();
            if (claimAllButtonText == null && claimAllButton != null) claimAllButtonText = claimAllButton.GetComponentInChildren<TextMeshProUGUI>(true);
            if (bossTrophyStrip == null)
            {
                Transform trophyTransform = card.Find("BossTrophyStrip");
                if (trophyTransform != null) bossTrophyStrip = trophyTransform.gameObject;
            }
            if (bossTrophyStripText == null && bossTrophyStrip != null)
            {
                bossTrophyStripText = FindChildComponent<TextMeshProUGUI>(bossTrophyStrip.transform, "BossTrophyText");
            }
            if (closeXButton == null) closeXButton = FindChildComponent<UnityEngine.UI.Button>(card, "HeaderBar/Btn_XClose");
            if (closeFooterButton == null) closeFooterButton = FindChildComponent<UnityEngine.UI.Button>(card, "FooterBar/Btn_CloseFooter");
            if (backdropButton == null) backdropButton = FindChildComponent<UnityEngine.UI.Button>(panelRoot.transform, "BackdropDimmer");
            if (scrollRect == null) scrollRect = FindChildComponent<UnityEngine.UI.ScrollRect>(card, "AchievementsScrollView");
            if (scrollViewRect == null && scrollRect != null) scrollViewRect = scrollRect.GetComponent<RectTransform>();
            if (achievementsContent == null) achievementsContent = card.Find("AchievementsScrollView/Viewport/AchievementsContent");

            for (int i = 0; i < StateFilterTabs.Length; i++)
            {
                if (_stateButtons[i] == null)
                {
                    _stateButtons[i] = FindChildComponent<UnityEngine.UI.Button>(
                        card,
                        $"FilterSummaryBar/StateFilterRow/{StateFilterTabs[i].ButtonName}");
                }
                if (_stateLabels[i] == null && _stateButtons[i] != null)
                {
                    _stateLabels[i] = _stateButtons[i].GetComponentInChildren<TextMeshProUGUI>(true);
                }
            }

            if (_categoryButtons[0] == null) _categoryButtons[0] = FindChildComponent<UnityEngine.UI.Button>(card, "FilterSummaryBar/CategoryTabs/Btn_Cat_All");
            if (_categoryLabels[0] == null && _categoryButtons[0] != null)
            {
                _categoryLabels[0] = _categoryButtons[0].GetComponentInChildren<TextMeshProUGUI>(true);
            }
            for (int i = 0; i < CategoryOrder.Length; i++)
            {
                if (_categoryButtons[i + 1] == null)
                {
                    _categoryButtons[i + 1] = FindChildComponent<UnityEngine.UI.Button>(card, $"FilterSummaryBar/CategoryTabs/Btn_Cat_{CategoryOrder[i]}");
                }
                if (_categoryLabels[i + 1] == null && _categoryButtons[i + 1] != null)
                {
                    _categoryLabels[i + 1] = _categoryButtons[i + 1].GetComponentInChildren<TextMeshProUGUI>(true);
                }
            }
        }

        private void EnsureFilterHandlers()
        {
            if (_stateFilterHandlers == null)
            {
                _stateFilterHandlers = new UnityAction[]
                {
                    () => SetStateFilter(AchievementStateFilter.All),
                    () => SetStateFilter(AchievementStateFilter.Unlocked),
                    () => SetStateFilter(AchievementStateFilter.Claimable),
                    () => SetStateFilter(AchievementStateFilter.Locked)
                };
            }

            if (_categoryFilterHandlers == null)
            {
                _categoryFilterHandlers = new UnityAction[1 + CategoryOrder.Length];
                _categoryFilterHandlers[0] = () => SetCategoryFilter(null);
                for (int i = 0; i < CategoryOrder.Length; i++)
                {
                    AchievementCategory captured = CategoryOrder[i];
                    _categoryFilterHandlers[i + 1] = () => SetCategoryFilter(captured);
                }
            }
        }

        private void BindButtons()
        {
            EnsureFilterHandlers();

            Rebind(closeXButton, CloseAchievements);
            Rebind(closeFooterButton, CloseAchievements);
            Rebind(backdropButton, CloseAchievements);
            Rebind(claimAllButton, HandleClaimAllClicked);

            for (int i = 0; i < _stateButtons.Length && i < _stateFilterHandlers.Length; i++)
            {
                Rebind(_stateButtons[i], _stateFilterHandlers[i]);
            }

            for (int i = 0; i < _categoryButtons.Length && i < _categoryFilterHandlers.Length; i++)
            {
                Rebind(_categoryButtons[i], _categoryFilterHandlers[i]);
            }
        }

        private void UnbindAllButtonListeners()
        {
            if (closeXButton != null) closeXButton.onClick.RemoveListener(CloseAchievements);
            if (closeFooterButton != null) closeFooterButton.onClick.RemoveListener(CloseAchievements);
            if (backdropButton != null) backdropButton.onClick.RemoveListener(CloseAchievements);
            if (claimAllButton != null) claimAllButton.onClick.RemoveListener(HandleClaimAllClicked);

            if (_stateFilterHandlers != null)
            {
                for (int i = 0; i < _stateButtons.Length && i < _stateFilterHandlers.Length; i++)
                {
                    if (_stateButtons[i] != null) _stateButtons[i].onClick.RemoveListener(_stateFilterHandlers[i]);
                }
            }

            if (_categoryFilterHandlers != null)
            {
                for (int i = 0; i < _categoryButtons.Length && i < _categoryFilterHandlers.Length; i++)
                {
                    if (_categoryButtons[i] != null) _categoryButtons[i].onClick.RemoveListener(_categoryFilterHandlers[i]);
                }
            }

            for (int i = 0; i < _cardPool.Count; i++)
            {
                CardRowWidgets row = _cardPool[i];
                if (row != null && row.ClaimButton != null && row.ClaimAction != null)
                {
                    row.ClaimButton.onClick.RemoveListener(row.ClaimAction);
                }
            }
        }

        private static void Rebind(UnityEngine.UI.Button btn, UnityAction action)
        {
            if (btn == null || action == null) return;
            btn.onClick.RemoveListener(action);
            btn.onClick.AddListener(action);
        }

        private static GameObject CreateAnchoredBar(
            Transform parent,
            string name,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPos,
            Vector2 sizeDelta,
            Color bgColor)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;

            if (bgColor.a > 0f)
            {
                var img = go.AddComponent<UnityEngine.UI.Image>();
                img.sprite = ProceduralUIAssetCache.GetRoundedBarSprite();
                img.type = UnityEngine.UI.Image.Type.Sliced;
                img.color = bgColor;
                img.raycastTarget = false;
            }

            return go;
        }

        private static TextMeshProUGUI CreateLabel(
            Transform parent,
            string name,
            string text,
            float fontSize,
            FontStyles style,
            Color color,
            TextAlignmentOptions alignment,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 sizeDelta)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            rt.sizeDelta = sizeDelta;

            var tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = alignment;
            tmp.richText = true;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static UnityEngine.UI.Button CreateButton(
            Transform parent,
            string name,
            string label,
            float width,
            float height,
            Color bgColor,
            Color textColor,
            float fontSize)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(width, height);

            var img = go.GetComponent<UnityEngine.UI.Image>();
            img.sprite = ProceduralUIAssetCache.GetRoundedBarSprite();
            img.type = UnityEngine.UI.Image.Type.Sliced;
            img.color = bgColor;
            img.raycastTarget = true;

            CreateLabel(go.transform, "Text", label, fontSize, FontStyles.Bold, textColor, TextAlignmentOptions.Center, Vector2.zero, Vector2.one, Vector2.zero);
            return go.GetComponent<UnityEngine.UI.Button>();
        }

        private static UnityEngine.UI.Button CreateStateButton(
            Transform parent,
            string name,
            string label,
            out TextMeshProUGUI labelOut)
        {
            var btn = CreateButton(parent, name, label, 64f, 28f, WoodenBoardStyle.TabInactive, WoodenBoardStyle.TextCream, 11.5f);
            labelOut = btn.GetComponentInChildren<TextMeshProUGUI>(true);
            return btn;
        }

        private static UnityEngine.UI.Button CreateCategoryButton(
            Transform parent,
            string name,
            string label,
            out TextMeshProUGUI labelOut)
        {
            var btn = CreateButton(parent, name, label, 210f, 26f, WoodenBoardStyle.TabInactive, WoodenBoardStyle.TextCream, 12f);
            var le = btn.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
            le.minHeight = 24f;
            le.preferredHeight = 26f;
            labelOut = btn.GetComponentInChildren<TextMeshProUGUI>(true);
            return btn;
        }
    }
}
