using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;
using FarmBeware.Core.Runtime;
using FarmBeware.Logic.Quests;
using FeaturesCommon.UI;
using FeaturesTime;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace FarmBeware.Features.Quest.UI
{
    /// <summary>
    /// Screen-space Quest Log modal displaying all quests received by the player,
    /// including onboarding side quests, storyline objectives, live progress bars,
    /// detailed step checklists, and Finished / Unfinished state filtering.
    /// Toggled with [Q] or by clicking the HUD Quest Card.
    /// </summary>
    [DisallowMultipleComponent]
    public class QuestLogUI : MonoBehaviour, IModalWindow
    {
        private static QuestLogUI _instance;
        public static bool HasInstance => _instance != null;
        private static bool _isQuitting = false;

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

            if (string.Equals(scene.name, SceneNames.MainMenuScene, System.StringComparison.Ordinal))
            {
                if (_instance != null && _instance.IsOpen)
                {
                    _instance.CloseQuestLog();
                }
                return;
            }

            EnsureInstanceForCurrentScene();
        }

        private static void EnsureInstanceForCurrentScene()
        {
            Scene active = SceneManager.GetActiveScene();
            if (string.Equals(active.name, SceneNames.MainMenuScene, System.StringComparison.Ordinal)) return;
            EnsureInstance();
        }

        /// <summary>
        /// Active singleton instance (searches inactive objects if needed).
        /// </summary>
        public static QuestLogUI Instance
        {
            get
            {
                if (!Application.isPlaying) _isQuitting = false;
                else if (_isQuitting) return null;

                if (_instance == null)
                {
                    _instance = FindFirstObjectByType<QuestLogUI>(FindObjectsInactive.Include);
                }
                return _instance;
            }
            private set => _instance = value;
        }

        /// <summary>
        /// Resolves or creates the QuestLogUI host under the main UI Canvas.
        /// </summary>
        public static QuestLogUI EnsureInstance()
        {
            if (Instance != null) return Instance;

            var host = new GameObject("QuestLogUI");
            Canvas mainCanvas = CanvasHelper.ResolveMainUICanvas();
            if (mainCanvas != null)
            {
                host.transform.SetParent(mainCanvas.transform, false);
            }
            return host.AddComponent<QuestLogUI>();
        }

        [Header("UI References (Auto-Built if Null)")]
        [SerializeField] private GameObject questLogRoot;
        [SerializeField] private Transform questsContent;
        [SerializeField] private TextMeshProUGUI summaryText;
        [SerializeField] private UnityEngine.UI.Button closeXButton;
        [SerializeField] private UnityEngine.UI.Button closeFooterButton;
        [SerializeField] private UnityEngine.UI.Button backdropButton;
        [SerializeField] private UnityEngine.UI.Button filterAllButton;
        [SerializeField] private UnityEngine.UI.Button filterUnfinishedButton;
        [SerializeField] private UnityEngine.UI.Button filterFinishedButton;
        [SerializeField] private TextMeshProUGUI filterAllLabel;
        [SerializeField] private TextMeshProUGUI filterUnfinishedLabel;
        [SerializeField] private TextMeshProUGUI filterFinishedLabel;
        [SerializeField] private UnityEngine.UI.ScrollRect scrollRect;

        private readonly List<QuestEntrySnapshot> _allEntries = new List<QuestEntrySnapshot>(16);
        private readonly List<QuestEntrySnapshot> _filteredEntries = new List<QuestEntrySnapshot>(16);

        private QuestStateFilter _currentFilter = QuestStateFilter.All;
        private QuestLogSummary _summary;
        private bool _isSubscribed;
        private bool _isOpen;
        private bool _ownsProceduralRoot;
        private INarrativeObjectiveService _subscribedObjectiveService;

        public bool IsOpen => _isOpen;
        public bool CanDismissWithEscape => true;
        public QuestStateFilter CurrentFilter => _currentFilter;
        public QuestLogSummary Summary => _summary;
        public IReadOnlyList<QuestEntrySnapshot> AllEntries => _allEntries;
        public IReadOnlyList<QuestEntrySnapshot> DisplayedEntries => _filteredEntries;

        void IModalWindow.OpenModal() => OpenQuestLog();
        void IModalWindow.CloseModal() => CloseQuestLog();

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
        }

        private void OnApplicationQuit()
        {
            _isQuitting = true;
        }

        private void ReleaseModalStateOnTeardown()
        {
            if (_isOpen)
            {
                _isOpen = false;
                if (questLogRoot != null) questLogRoot.SetActive(false);
                if (ModalStackManager.HasInstance && ModalStackManager.Instance != null)
                {
                    ModalStackManager.Instance.PopSpecific(this);
                }
                ServiceLocator.Resolve<IPlayerContext>()?.RemoveInputLock("QuestLogUI");
            }
        }

        private void OnDisable()
        {
            UnsubscribeEvents();
            ReleaseModalStateOnTeardown();
        }

        private void OnDestroy()
        {
            UnsubscribeEvents();
            ReleaseModalStateOnTeardown();

            if (_ownsProceduralRoot && questLogRoot != null)
            {
                RuntimeUnityHelpers.SafeDestroy(questLogRoot);
                questLogRoot = null;
                _ownsProceduralRoot = false;
            }

            if (_instance == this)
            {
                _instance = null;
            }
        }

        private void Update()
        {
            SimulateFrame(Time.unscaledDeltaTime);
        }

        /// <summary>
        /// Zero-GC frame tick checking the [Q] hotkey and Escape dismissal.
        /// Performs zero heap allocations per frame when idle.
        /// </summary>
        public void SimulateFrame(float deltaTime)
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current == null) return;

            if (Keyboard.current.qKey.wasPressedThisFrame)
            {
                if (_isOpen)
                {
                    CloseQuestLog();
                }
                else if (CanOpenWithHotkey())
                {
                    OpenQuestLog();
                }
            }
#endif
        }

        /// <summary>
        /// Toggles visibility of the Quest Log modal.
        /// </summary>
        public void ToggleQuestLog()
        {
            if (_isOpen) CloseQuestLog();
            else OpenQuestLog();
        }

        /// <summary>
        /// Opens the Quest Log modal, locks player movement input, registers on the modal stack,
        /// and refreshes all received quest entries and progress bars.
        /// </summary>
        public void OpenQuestLog()
        {
            EnsureUIHierarchy();
            if (questLogRoot == null) return;

            SubscribeEvents();

            var playerCtx = ServiceLocator.Resolve<IPlayerContext>();
            playerCtx?.AddInputLock("QuestLogUI");

            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;

            _isOpen = true;
            questLogRoot.SetActive(true);
            questLogRoot.transform.SetAsLastSibling();

            if (ModalStackManager.HasInstance && ModalStackManager.Instance != null)
            {
                ModalStackManager.Instance.Push(this);
            }

            RefreshQuestList();
            if (scrollRect != null)
            {
                scrollRect.verticalNormalizedPosition = 1f;
            }
        }

        /// <summary>
        /// Closes the Quest Log modal and releases its input lock cleanly.
        /// </summary>
        public void CloseQuestLog()
        {
            bool wasOpen = _isOpen || (questLogRoot != null && questLogRoot.activeSelf);
            _isOpen = false;

            if (questLogRoot != null)
            {
                questLogRoot.SetActive(false);
            }

            UnsubscribeEvents();

            if (wasOpen)
            {
                UIModalHelper.LastFrameUIPanelClosed = Time.frameCount;
                if (ModalStackManager.HasInstance && ModalStackManager.Instance != null)
                {
                    ModalStackManager.Instance.PopSpecific(this);
                }
                ServiceLocator.Resolve<IPlayerContext>()?.RemoveInputLock("QuestLogUI");

                Cursor.visible = true;
                Cursor.lockState = CursorLockMode.None;
            }
        }

        /// <summary>
        /// Switches the active state filter (All, Unfinished, Finished) and redraws the quest list.
        /// </summary>
        public void SetFilter(QuestStateFilter filter)
        {
            _currentFilter = filter;
            RefreshQuestList();
        }

        /// <summary>
        /// Rebuilds the snapshot of all quests received by the player and updates the rendered UI cards.
        /// </summary>
        public void RefreshQuestList()
        {
            EnsureUIHierarchy();

            QuestProgressModel model = QuestManager.HasInstance && QuestManager.Instance != null
                ? QuestManager.Instance.Model
                : null;
            INarrativeObjectiveService objService = _subscribedObjectiveService ?? ServiceLocator.Resolve<INarrativeObjectiveService>();
            if (objService == null && QuestManager.HasInstance)
            {
                objService = QuestManager.Instance;
            }
            IReadOnlyList<NarrativeObjective> objectives = objService != null ? objService.ActiveObjectives : null;
            int currentDay = ResolveCurrentGameDay();

            QuestLogAggregator.BuildEntries(model, objectives, currentDay, _allEntries);
            _summary = QuestLogAggregator.ComputeSummary(_allEntries);
            QuestLogAggregator.FilterEntries(_allEntries, _currentFilter, _filteredEntries);

            UpdateSummaryAndTabs();
            RebuildQuestCards();
        }

        /// <summary>
        /// Builds the procedural uGUI Panel_QuestLog hierarchy under UI_Canvas if not already constructed.
        /// </summary>
        public void EnsureUIHierarchy()
        {
            if (questLogRoot != null)
            {
                ResolveExistingReferences();
                BindButtons();
                return;
            }

            Canvas canvas = CanvasHelper.ResolveMainUICanvas();
            if (canvas == null) return;

            Transform existing = canvas.transform.Find("Panel_QuestLog");
            if (existing != null)
            {
                questLogRoot = existing.gameObject;
                _ownsProceduralRoot = false;
                ResolveExistingReferences();
                BindButtons();
                return;
            }

            WoodenBoardModalRefs shell = ProceduralUIFactory.CreateWoodenBoardModalShell(
                "Panel_QuestLog", canvas.transform, "QuestLogModalCard", new Vector2(1280f, 715f),
                "QUEST BOARD [Q]", 22f, addOverrideCanvas: true, sortingOrder: 700,
                createHeaderBar: true, backdropName: "BackdropDimmer");
            questLogRoot = shell.Root;
            _ownsProceduralRoot = true;
            backdropButton = shell.BackdropButton;
            closeXButton = shell.CloseXButton;
            Transform cardTr = shell.Card.transform;

            GameObject filterBar = CreateAnchoredBar(
                cardTr, "FilterSummaryBar",
                new Vector2(WoodenBoardStyle.LeftPaneMin.x, 0.225f),
                new Vector2(WoodenBoardStyle.LeftPaneMax.x, WoodenBoardStyle.LeftPaneMax.y),
                new Vector2(-12f, -12f), WoodenBoardStyle.DarkOakOverlay);

            summaryText = CreateLabel(
                filterBar.transform, "SummaryText", "Accepted: 0\nUnfinished: 0\nFinished: 0", 14f, FontStyles.Bold,
                WoodenBoardStyle.TextCream, TextAlignmentOptions.Center, new Vector2(0.06f, 0.66f), new Vector2(0.94f, 0.96f), Vector2.zero);

            GameObject tabsRow = CreateAnchoredBar(
                filterBar.transform, "FilterTabs", new Vector2(0.06f, 0.04f), new Vector2(0.94f, 0.62f), Vector2.zero, Color.clear);
            var tabsVlg = tabsRow.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            ProceduralUIFactory.ConfigureVerticalLayout(tabsVlg, 6, 8, 10f, true, false, true, false);
            tabsVlg.childAlignment = TextAnchor.UpperCenter;

            filterAllButton = CreateFilterTabButton(tabsRow.transform, "Btn_Filter_All", "All (0)", 220f, out filterAllLabel);
            filterUnfinishedButton = CreateFilterTabButton(tabsRow.transform, "Btn_Filter_Unfinished", "Unfinished (0)", 220f, out filterUnfinishedLabel);
            filterFinishedButton = CreateFilterTabButton(tabsRow.transform, "Btn_Filter_Finished", "Finished (0)", 220f, out filterFinishedLabel);

            scrollRect = ProceduralUIFactory.CreateRectMaskScrollView(
                "QuestScrollView", cardTr, WoodenBoardStyle.RightPaneMin, WoodenBoardStyle.RightPaneMax,
                10f, 8f, 10f, 8f, WoodenBoardStyle.DarkOakOverlay, out RectTransform contentRt,
                contentName: "QuestsContent", padH: 12, padV: 12, spacing: 10f, scrollSensitivity: 28f, childControlHeight: true);
            contentRt.GetComponent<UnityEngine.UI.VerticalLayoutGroup>().childAlignment = TextAnchor.UpperCenter;
            questsContent = contentRt;

            GameObject footerBar = CreateAnchoredBar(
                cardTr, "FooterBar",
                new Vector2(WoodenBoardStyle.LeftPaneMin.x, WoodenBoardStyle.LeftPaneMin.y),
                new Vector2(WoodenBoardStyle.LeftPaneMax.x, 0.215f),
                new Vector2(-12f, -4f), Color.clear);

            CreateLabel(
                footerBar.transform, "FooterHint", "Active quests appear first.\nAdvance by farming & cooking.",
                11.5f, FontStyles.Normal, WoodenBoardStyle.TextMutedWarm, TextAlignmentOptions.Top,
                new Vector2(0.04f, 0.45f), new Vector2(0.96f, 0.96f), Vector2.zero);

            closeFooterButton = ProceduralUIFactory.CreateRoundedButton(
                "Btn_CloseFooter", footerBar.transform, "Close [Q]", WoodenBoardStyle.BtnSecondary, 14f,
                out _, WoodenBoardStyle.TextCream, new Vector2(200f, 36f));
            ProceduralUIFactory.SetAnchors(closeFooterButton.GetComponent<RectTransform>(), new Vector2(0.06f, 0.04f), new Vector2(0.94f, 0.42f));

            BindButtons();
            questLogRoot.SetActive(false);
        }

        private bool CanOpenWithHotkey()
        {
            Scene active = SceneManager.GetActiveScene();
            if (string.Equals(active.name, SceneNames.MainMenuScene, System.StringComparison.Ordinal)) return false;
            if (UIModalHelper.IsSaveUIOpen) return false;
            if (Time.frameCount == UIModalHelper.LastFrameUIPanelClosed) return false;

            if (ServiceLocator.TryResolve<ICutsceneService>(out var cutscene) && cutscene != null && cutscene.IsCutscenePlaying)
            {
                return false;
            }

            if (ModalStackManager.HasInstance && ModalStackManager.Instance != null && ModalStackManager.Instance.HasActiveModal)
            {
                return false;
            }

            var player = ServiceLocator.Resolve<IPlayerContext>();
            if (player != null && player.IsInputLocked)
            {
                return false;
            }

            return true;
        }

        private int ResolveCurrentGameDay()
        {
            if (ServiceLocator.TryResolve<ITimeService>(out var timeService) && timeService != null)
            {
                return timeService.CurrentDay;
            }
            if (DayNightTimeManager.Instance != null)
            {
                return DayNightTimeManager.Instance.CurrentDay;
            }
            return 1;
        }

        private void SubscribeEvents()
        {
            if (!_isSubscribed && QuestManager.Instance != null)
            {
                QuestManager.Instance.OnQuestUpdated += HandleQuestDataChanged;
                _isSubscribed = true;
            }

            if (_subscribedObjectiveService == null)
            {
                INarrativeObjectiveService objSvc = ServiceLocator.Resolve<INarrativeObjectiveService>();
                if (objSvc == null && QuestManager.HasInstance)
                {
                    objSvc = QuestManager.Instance;
                }
                if (objSvc != null)
                {
                    _subscribedObjectiveService = objSvc;
                    _subscribedObjectiveService.OnObjectiveStateChanged += HandleObjectiveDataChanged;
                }
            }
        }

        private void UnsubscribeEvents()
        {
            if (_isSubscribed)
            {
                if (QuestManager.HasInstance && QuestManager.Instance != null)
                {
                    QuestManager.Instance.OnQuestUpdated -= HandleQuestDataChanged;
                }
                _isSubscribed = false;
            }

            if (_subscribedObjectiveService != null)
            {
                _subscribedObjectiveService.OnObjectiveStateChanged -= HandleObjectiveDataChanged;
                _subscribedObjectiveService = null;
            }
        }

        private void HandleQuestDataChanged(QuestProgressModel _)
        {
            if (_isOpen) RefreshQuestList();
        }

        private void HandleObjectiveDataChanged(string _, bool __)
        {
            if (_isOpen) RefreshQuestList();
        }

        private void UpdateSummaryAndTabs()
        {
            if (summaryText != null)
            {
                summaryText.text =
                    $"Accepted: <b>{_summary.TotalCount}</b>\n" +
                    $"<color=#FFB74D>Unfinished: {_summary.UnfinishedCount}</color>\n" +
                    $"<color=#81C784>Finished: {_summary.FinishedCount}</color>";
            }

            UpdateFilterTabStyle(filterAllButton, filterAllLabel, _currentFilter == QuestStateFilter.All, $"All ({_summary.TotalCount})");
            UpdateFilterTabStyle(filterUnfinishedButton, filterUnfinishedLabel, _currentFilter == QuestStateFilter.Unfinished, $"Unfinished ({_summary.UnfinishedCount})");
            UpdateFilterTabStyle(filterFinishedButton, filterFinishedLabel, _currentFilter == QuestStateFilter.Finished, $"Finished ({_summary.FinishedCount})");
        }

        private static void UpdateFilterTabStyle(UnityEngine.UI.Button btn, TextMeshProUGUI label, bool active, string text)
        {
            if (label != null)
            {
                label.text = text;
                label.color = active ? new Color(0.14f, 0.08f, 0.03f, 1f) : WoodenBoardStyle.TextCream;
            }
            if (btn != null && btn.TryGetComponent<UnityEngine.UI.Image>(out var img))
            {
                img.color = active ? WoodenBoardStyle.TextGoldAccent : WoodenBoardStyle.TabInactive;
            }
        }

        private void RebuildQuestCards()
        {
            if (questsContent == null) return;
            ClearContainer(questsContent);

            if (_filteredEntries.Count == 0)
            {
                BuildEmptyStateCard(GetEmptyStateMessage());
                return;
            }

            for (int i = 0; i < _filteredEntries.Count; i++)
            {
                BuildQuestCard(_filteredEntries[i]);
            }
        }

        private string GetEmptyStateMessage()
        {
            if (_summary.TotalCount == 0)
            {
                return "No quests received yet.\nComplete Day 0 arrival to unlock your first quests on Day 1.";
            }

            switch (_currentFilter)
            {
                case QuestStateFilter.Unfinished:
                    return "No unfinished quests remaining - all received quests are finished!";
                case QuestStateFilter.Finished:
                    return "No finished quests yet.\nComplete objectives on the farm to record finished quests here.";
                default:
                    return "No quests match the current filter.";
            }
        }

        private void BuildEmptyStateCard(string message)
        {
            var tmp = ProceduralUIFactory.CreateLabel("EmptyState", questsContent, Vector2.zero, Vector2.one,
                message, 15.5f, new Color(0.66f, 0.74f, 0.84f, 0.9f), TextAlignmentOptions.Center);
            ProceduralUIFactory.EnsureLayoutSize(tmp.transform, flexibleWidth: 1f, minHeight: 140f, preferredHeight: 140f);
        }

        private void BuildQuestCard(QuestEntrySnapshot entry)
        {
            if (entry == null) return;

            bool isFinished = entry.IsFinished;
            Color cardBgColor = isFinished ? new Color(0.14f, 0.22f, 0.14f, 0.78f) : WoodenBoardStyle.DarkOakSubtle;
            Color stateAccentColor = isFinished ? new Color(0.32f, 0.90f, 0.54f, 1f) : new Color(1.00f, 0.62f, 0.26f, 1f);
            int stepLineCount = CountLines(entry.StepsDetail);
            float stepsHeight = Mathf.Max(24f, stepLineCount * 20f);
            float totalCardHeight = 28f + 22f + stepsHeight + 24f + 38f;

            var cardImg = ProceduralUIFactory.CreateRoundedPanel($"QuestRow_{entry.QuestId}", questsContent, cardBgColor);
            ProceduralUIFactory.EnsureLayoutSize(cardImg.transform, flexibleWidth: 1f, minHeight: totalCardHeight, preferredHeight: totalCardHeight);

            ProceduralUIFactory.CreateAnchoredBar("StateStripe", cardImg.transform, Vector2.zero, new Vector2(0f, 1f), 0f, 6f, -6f, 6f, stateAccentColor, rounded: false);

            var innerGO = ProceduralUIFactory.CreateContainer("Content", cardImg.transform, Vector2.zero, Vector2.one);
            ProceduralUIFactory.StretchFull(innerGO.GetComponent<RectTransform>(), new Vector2(18f, 10f), new Vector2(-16f, -10f));
            var innerVlg = innerGO.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            ProceduralUIFactory.ConfigureVerticalLayout(innerVlg, 0, 0, 5f, true, true, true, false);
            innerVlg.childAlignment = TextAnchor.UpperLeft;

            var topRowGO = ProceduralUIFactory.CreateContainer("TopRow", innerGO.transform, Vector2.zero, Vector2.one);
            ProceduralUIFactory.EnsureLayoutHeight(topRowGO.transform, 26f, 26f);
            ProceduralUIFactory.ConfigureHorizontalLayout(topRowGO.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>(), 0, 0, 8f, TextAnchor.MiddleLeft, false, true, false, false);

            string catHex = ColorUtility.ToHtmlStringRGB(GetCategoryColor(entry.Category));
            var titleTmp = ProceduralUIFactory.CreateLabel("QuestTitle", topRowGO.transform, Vector2.zero, Vector2.one,
                $"<color=#{catHex}>[{QuestLogAggregator.GetCategoryLabel(entry.Category)}]</color>  <b>{entry.Title}</b>",
                16f, Color.white, TextAlignmentOptions.MidlineLeft, wordWrap: false);
            ProceduralUIFactory.EnsureLayoutSize(titleTmp.transform, minWidth: 380f, flexibleWidth: 1f);

            var stateImg = ProceduralUIFactory.CreateRoundedPanel("StateBadge", topRowGO.transform,
                isFinished ? new Color(0.14f, 0.45f, 0.25f, 1f) : new Color(0.46f, 0.26f, 0.12f, 1f));
            ProceduralUIFactory.EnsureLayoutSize(stateImg.transform, minWidth: 114f, preferredWidth: 114f, minHeight: 24f, preferredHeight: 24f);
            CreateLabel(stateImg.transform, "StateText", QuestLogAggregator.GetStateLabel(entry.State), 12f, FontStyles.Bold, stateAccentColor, TextAlignmentOptions.Center, Vector2.zero, Vector2.one, Vector2.zero);

            var descTmp = ProceduralUIFactory.CreateLabel("QuestDescription", innerGO.transform, Vector2.zero, Vector2.one,
                entry.Description, 12.5f, new Color(0.75f, 0.82f, 0.90f, 1f), TextAlignmentOptions.MidlineLeft, wordWrap: false);
            ProceduralUIFactory.EnsureLayoutHeight(descTmp.transform, 20f, 20f);

            if (!string.IsNullOrEmpty(entry.StepsDetail))
            {
                var stepsTmp = ProceduralUIFactory.CreateLabel("QuestSteps", innerGO.transform, Vector2.zero, Vector2.one,
                    entry.StepsDetail, 13f, new Color(0.92f, 0.95f, 0.98f, 1f), TextAlignmentOptions.TopLeft);
                ProceduralUIFactory.EnsureLayoutHeight(stepsTmp.transform, stepsHeight, stepsHeight);
            }

            var progRowGO = ProceduralUIFactory.CreateContainer("ProgressRow", innerGO.transform, Vector2.zero, Vector2.one);
            ProceduralUIFactory.EnsureLayoutHeight(progRowGO.transform, 20f, 20f);
            ProceduralUIFactory.ConfigureHorizontalLayout(progRowGO.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>(), 0, 0, 12f, TextAnchor.MiddleLeft, false, true, false, false);

            var trackImg = ProceduralUIFactory.CreateProgressBar("ProgressTrack", progRowGO.transform, Vector2.zero, Vector2.one,
                new Color(0.04f, 0.06f, 0.09f, 0.95f),
                isFinished ? new Color(0.28f, 0.85f, 0.50f, 1f) : new Color(0.26f, 0.68f, 0.96f, 1f),
                out UnityEngine.UI.Image fillImg, fillName: "ProgressFill");
            ProceduralUIFactory.EnsureLayoutSize(trackImg.transform, minWidth: 300f, flexibleWidth: 1f, minHeight: 12f, preferredHeight: 12f);
            fillImg.rectTransform.anchorMax = new Vector2(entry.ProgressRatio, 1f);

            var countTmp = ProceduralUIFactory.CreateLabel("ProgressCount", progRowGO.transform, Vector2.zero, Vector2.one,
                $"{entry.CurrentProgress}/{entry.TargetProgress} ({entry.ProgressPercent}%)", 12.5f, stateAccentColor,
                TextAlignmentOptions.MidlineRight, FontStyles.Bold, wordWrap: false);
            ProceduralUIFactory.EnsureLayoutSize(countTmp.transform, minWidth: 112f, preferredWidth: 112f);
        }

        private static Color GetCategoryColor(NarrativeObjectiveCategory category)
        {
            switch (category)
            {
                case NarrativeObjectiveCategory.SideQuest:
                    return new Color(0.32f, 0.82f, 1.0f, 1f);
                case NarrativeObjectiveCategory.SurvivalPrep:
                    return new Color(0.45f, 0.92f, 0.58f, 1f);
                case NarrativeObjectiveCategory.MainStory:
                default:
                    return new Color(1.0f, 0.78f, 0.30f, 1f);
            }
        }

        private static int CountLines(string text)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            int count = 1;
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] == '\n') count++;
            }
            return count;
        }

        private static void ClearContainer(Transform container) =>
            ProceduralUIFactory.ClearChildren(container);

        private static T FindChildComponent<T>(Transform parent, string path) where T : Component =>
            ProceduralUIFactory.FindChildComponent<T>(parent, path);

        private void ResolveExistingReferences()
        {
            if (questLogRoot == null) return;

            Transform card = questLogRoot.transform.Find("QuestLogModalCard");
            if (card == null) return;

            if (summaryText == null) summaryText = FindChildComponent<TextMeshProUGUI>(card, "FilterSummaryBar/SummaryText");
            if (closeXButton == null) closeXButton = FindChildComponent<UnityEngine.UI.Button>(card, "HeaderBar/Btn_XClose");
            if (closeFooterButton == null) closeFooterButton = FindChildComponent<UnityEngine.UI.Button>(card, "FooterBar/Btn_CloseFooter");
            if (backdropButton == null) backdropButton = FindChildComponent<UnityEngine.UI.Button>(questLogRoot.transform, "BackdropDimmer");
            if (filterAllButton == null) filterAllButton = FindChildComponent<UnityEngine.UI.Button>(card, "FilterSummaryBar/FilterTabs/Btn_Filter_All");
            if (filterUnfinishedButton == null) filterUnfinishedButton = FindChildComponent<UnityEngine.UI.Button>(card, "FilterSummaryBar/FilterTabs/Btn_Filter_Unfinished");
            if (filterFinishedButton == null) filterFinishedButton = FindChildComponent<UnityEngine.UI.Button>(card, "FilterSummaryBar/FilterTabs/Btn_Filter_Finished");
            if (filterAllLabel == null && filterAllButton != null) filterAllLabel = filterAllButton.GetComponentInChildren<TextMeshProUGUI>(true);
            if (filterUnfinishedLabel == null && filterUnfinishedButton != null) filterUnfinishedLabel = filterUnfinishedButton.GetComponentInChildren<TextMeshProUGUI>(true);
            if (filterFinishedLabel == null && filterFinishedButton != null) filterFinishedLabel = filterFinishedButton.GetComponentInChildren<TextMeshProUGUI>(true);
            if (scrollRect == null) scrollRect = FindChildComponent<UnityEngine.UI.ScrollRect>(card, "QuestScrollView");
            if (questsContent == null) questsContent = card.Find("QuestScrollView/Viewport/QuestsContent");
        }

        private void BindButtons()
        {
            Rebind(closeXButton, CloseQuestLog);
            Rebind(closeFooterButton, CloseQuestLog);
            Rebind(backdropButton, CloseQuestLog);
            Rebind(filterAllButton, () => SetFilter(QuestStateFilter.All));
            Rebind(filterUnfinishedButton, () => SetFilter(QuestStateFilter.Unfinished));
            Rebind(filterFinishedButton, () => SetFilter(QuestStateFilter.Finished));
        }

        private static void Rebind(UnityEngine.UI.Button btn, UnityEngine.Events.UnityAction action)
        {
            if (btn == null) return;
            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(action);
        }

        private static GameObject CreateAnchoredBar(
            Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 sizeDelta, Color bgColor)
        {
            GameObject go = bgColor.a > 0f
                ? ProceduralUIFactory.CreateRoundedPanel(name, parent, bgColor).gameObject
                : ProceduralUIFactory.CreateContainer(name, parent, anchorMin, anchorMax);
            ProceduralUIFactory.SetAnchoredRect(go.GetComponent<RectTransform>(), anchorMin, anchorMax, new Vector2(0.5f, 0.5f), Vector2.zero, sizeDelta);
            return go;
        }

        private static TextMeshProUGUI CreateLabel(
            Transform parent, string name, string text, float fontSize, FontStyles style, Color color,
            TextAlignmentOptions alignment, Vector2 anchorMin, Vector2 anchorMax, Vector2 sizeDelta)
        {
            var tmp = ProceduralUIFactory.CreateLabel(name, parent, anchorMin, anchorMax, text, fontSize, color, alignment, style);
            tmp.rectTransform.sizeDelta = sizeDelta;
            tmp.richText = true;
            return tmp;
        }

        private static UnityEngine.UI.Button CreateFilterTabButton(
            Transform parent, string name, string label, float width, out TextMeshProUGUI labelOut)
        {
            var btn = ProceduralUIFactory.CreateRoundedButton(
                name, parent, label, new Color(0.18f, 0.23f, 0.32f, 0.95f), 12.5f, out labelOut, Color.white, new Vector2(width, 32f));
            ProceduralUIFactory.EnsureLayoutSize(btn.transform, minWidth: width, preferredWidth: width, minHeight: 32f, preferredHeight: 32f);
            return btn;
        }
    }
}
