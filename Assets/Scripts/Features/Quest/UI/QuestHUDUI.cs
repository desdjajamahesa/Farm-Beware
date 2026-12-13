using UnityEngine;
using UnityEngine.UI;
using TMPro;
using FarmBeware.Core.Runtime;
using FarmBeware.Logic.Quests;
using FeaturesCommon.UI;
using FeaturesTime.UI;

namespace FarmBeware.Features.Quest.UI
{
    /// <summary>
    /// Displays the active Side Quest tracker card in the HUD directly underneath the Activity card.
    /// Follows the visual aesthetic of CombatPhaseTrackerUI with rich text progress indicators.
    /// </summary>
    public class QuestHUDUI : MonoBehaviour
    {
        [Header("Procedural References")]
        [SerializeField] private GameObject questCardRoot;
        [SerializeField] private TextMeshProUGUI questHeaderBadgeText;
        [SerializeField] private TextMeshProUGUI questDetailText;

        private bool _isSubscribed = false;
        private Image _questAccentBar;
        private Image _storyAccentBar;
        private Image _storyDividerLine;
        private RectTransform _questAccentBarRt;
        private INarrativeObjectiveService _objectiveService;
        private FeaturesTime.DayNightTimeManager _subscribedDayNight;
        private ITimeService _subscribedTimeService;
        private int _cachedStage = -1;
        private int _cachedFlagsMask = -1;
        private int _cachedPlanted = -1;
        private int _cachedWatered = -1;
        private int _cachedDayHidden = -1;
        private int _cachedObjectiveVersion = -1;
        private int _lastRenderedObjectiveVersion = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoAttachToHUD()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= HandleSceneLoaded;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += HandleSceneLoaded;
            EnsureInstance();
        }

        private static void HandleSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
        {
            EnsureInstance();
        }

        public static QuestHUDUI EnsureInstance()
        {
            var tracker = CombatPhaseTrackerUI.Instance;
            if (tracker == null)
            {
                var found = UnityEngine.Object.FindObjectsByType<CombatPhaseTrackerUI>(UnityEngine.FindObjectsInactive.Include, UnityEngine.FindObjectsSortMode.None);
                if (found != null && found.Length > 0)
                {
                    tracker = found[0];
                }
            }

            if (tracker != null)
            {
                var existing = tracker.GetComponentInChildren<QuestHUDUI>(true);
                if (existing != null) return existing;

                var hud = tracker.gameObject.AddComponent<QuestHUDUI>();
                return hud;
            }
            return null;
        }

        private void Awake()
        {
            EnsureUIHierarchy();
        }

        private void Start()
        {
            EnsureUIHierarchy();
            TrySubscribe();
            RefreshDisplay();
        }

        private void OnEnable()
        {
            TrySubscribe();
            RefreshDisplay();
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        /// <summary>
        /// Zero-GC Update loop. Performs zero per-frame string allocations.
        /// State transitions and text updates are driven strictly via events.
        /// </summary>
        private void Update()
        {
            SimulateFrame(Time.unscaledDeltaTime);
        }

        /// <summary>
        /// Frame simulation entry point for automated Zero-GC profiling tests.
        /// Guarantees 0 B GC allocation per call when event state has not mutated.
        /// </summary>
        public void SimulateFrame(float deltaTime)
        {
            if (!_isSubscribed || _objectiveService == null || (_subscribedTimeService == null && _subscribedDayNight == null))
            {
                TrySubscribe();
            }
        }

        private void TrySubscribe()
        {
            bool newlySubscribed = false;

            if (!_isSubscribed && QuestManager.Instance != null)
            {
                QuestManager.Instance.OnQuestUpdated -= HandleQuestUpdated;
                QuestManager.Instance.OnQuestUpdated += HandleQuestUpdated;
                _isSubscribed = true;
                newlySubscribed = true;
            }

            if (_objectiveService == null)
            {
                INarrativeObjectiveService svc = ServiceLocator.Resolve<INarrativeObjectiveService>();
                if (svc == null && QuestManager.HasInstance)
                {
                    svc = QuestManager.Instance;
                }
                if (svc != null)
                {
                    _objectiveService = svc;
                    _objectiveService.OnObjectiveStateChanged -= HandleObjectiveStateChanged;
                    _objectiveService.OnObjectiveStateChanged += HandleObjectiveStateChanged;
                    newlySubscribed = true;
                }
            }

            if (_subscribedTimeService == null && ServiceLocator.TryResolve<ITimeService>(out var timeSvc) && timeSvc != null)
            {
                _subscribedTimeService = timeSvc;
                _subscribedTimeService.OnDayChanged -= HandleDayChanged;
                _subscribedTimeService.OnDayChanged += HandleDayChanged;
                newlySubscribed = true;
            }

            if (_subscribedDayNight == null && FeaturesTime.DayNightTimeManager.Instance != null)
            {
                _subscribedDayNight = FeaturesTime.DayNightTimeManager.Instance;
                _subscribedDayNight.OnDayChanged -= HandleDayChanged;
                _subscribedDayNight.OnDayChanged += HandleDayChanged;
                newlySubscribed = true;
            }

            if (newlySubscribed)
            {
                RefreshDisplay();
            }
        }

        private void Unsubscribe()
        {
            if (_isSubscribed)
            {
                if (QuestManager.HasInstance && QuestManager.Instance != null)
                {
                    QuestManager.Instance.OnQuestUpdated -= HandleQuestUpdated;
                }
                _isSubscribed = false;
            }
            if (_objectiveService != null)
            {
                _objectiveService.OnObjectiveStateChanged -= HandleObjectiveStateChanged;
                _objectiveService = null;
            }
            if (_subscribedTimeService != null)
            {
                _subscribedTimeService.OnDayChanged -= HandleDayChanged;
                _subscribedTimeService = null;
            }
            if (_subscribedDayNight != null)
            {
                _subscribedDayNight.OnDayChanged -= HandleDayChanged;
                _subscribedDayNight = null;
            }
        }

        private void HandleDayChanged(int day)
        {
            _cachedObjectiveVersion++;
            RefreshDisplay();
        }

        private void HandleObjectiveStateChanged(string objectiveId, bool isCompleted)
        {
            _cachedObjectiveVersion++;
            RefreshDisplay();
        }

        private void HandleQuestUpdated(QuestProgressModel model)
        {
            if (model == null) return;

            int stage = (int)model.CurrentStage;
            int flagsMask = ComputeFlagsMask(model);
            int planted = model.PlantedCount;
            int watered = model.WateredCount;
            int dayHidden = ResolveCurrentGameDay() == 0 ? 1 : 0;

            // Zero string formatting if state has not mutated
            if (stage == _cachedStage &&
                flagsMask == _cachedFlagsMask &&
                planted == _cachedPlanted &&
                watered == _cachedWatered &&
                dayHidden == _cachedDayHidden &&
                _lastRenderedObjectiveVersion == _cachedObjectiveVersion)
            {
                return;
            }

            UpdateDisplayFromModel(model);
        }

        private static int ComputeFlagsMask(QuestProgressModel model)
        {
            int mask = 0;
            if (model.HasHoe) mask |= 1 << 0;
            if (model.HasPlantWaterer) mask |= 1 << 1;
            if (model.HasWaterBottle) mask |= 1 << 2;
            if (model.HasSweetPotatoSeed) mask |= 1 << 3;
            if (model.HasPlantedCrop) mask |= 1 << 4;
            if (model.HasWateredCrop) mask |= 1 << 5;
            if (model.IsCompleted) mask |= 1 << 6;
            if (model.HasEnteredKitchen) mask |= 1 << 7;
            if (model.HasTaro) mask |= 1 << 8;
            if (model.HasCoconut) mask |= 1 << 9;
            if (model.HasCookedStew) mask |= 1 << 10;
            if (model.HasConsumedStew) mask |= 1 << 11;
            return mask;
        }

        private static int ResolveCurrentGameDay()
        {
            if (ServiceLocator.TryResolve<ITimeService>(out var timeService) && timeService != null)
            {
                return timeService.CurrentDay;
            }
            if (FeaturesTime.DayNightTimeManager.Instance != null)
            {
                return FeaturesTime.DayNightTimeManager.Instance.CurrentDay;
            }
            return 1;
        }

        public void RefreshDisplay()
        {
            if (QuestManager.Instance != null && QuestManager.Instance.Model != null)
            {
                UpdateDisplayFromModel(QuestManager.Instance.Model);
            }
        }

        public void UpdateDisplayFromModel(QuestProgressModel model)
        {
            if (model == null) return;

            int currentDay = ResolveCurrentGameDay();
            _cachedStage = (int)model.CurrentStage;
            _cachedFlagsMask = ComputeFlagsMask(model);
            _cachedPlanted = model.PlantedCount;
            _cachedWatered = model.WateredCount;
            _cachedDayHidden = currentDay == 0 ? 1 : 0;
            _lastRenderedObjectiveVersion = _cachedObjectiveVersion;

            if (currentDay == 0)
            {
                if (questCardRoot != null && questCardRoot.activeSelf)
                {
                    questCardRoot.SetActive(false);
                }
                return;
            }
            else
            {
                if (questCardRoot != null && !questCardRoot.activeSelf)
                {
                    questCardRoot.SetActive(true);
                }
            }

            if (questHeaderBadgeText != null)
            {
                string titleLabel;
                if (model.CurrentStage >= QuestStage.EnterKitchen)
                {
                    titleLabel = model.CurrentStage == QuestStage.CookingQuestCompleted ? "COMPLETED" : "HOME COOKING";
                }
                else
                {
                    titleLabel = model.IsCompleted ? "COMPLETED" : "FIRST STEPS";
                }
                questHeaderBadgeText.text = $"<size=78%><color=#8BA6B8>SIDE QUEST</color></size>  {titleLabel}<pos=86%><color=#E6C587>[Q]</color>";
                questHeaderBadgeText.color = (model.CurrentStage == QuestStage.Completed || model.CurrentStage == QuestStage.CookingQuestCompleted)
                    ? new Color(0.902f, 0.773f, 0.529f, 1f)
                    : new Color(0.353f, 0.663f, 0.902f, 1f);
            }

            if (questDetailText != null)
            {
                string baseText = model.GetFormattedObjectiveDetails();
                bool hasActiveStory = false;

                if (_objectiveService != null && _objectiveService.ActiveObjectives.Count > 0)
                {
                    NarrativeObjective activeStoryObj = null;
                    for (int i = 0; i < _objectiveService.ActiveObjectives.Count; i++)
                    {
                        var obj = _objectiveService.ActiveObjectives[i];
                        if (obj != null && !obj.isCompleted)
                        {
                            activeStoryObj = obj;
                            break;
                        }
                    }

                    if (activeStoryObj != null)
                    {
                        hasActiveStory = true;
                        UpdateStorySegmentDecorations(true);
                        questDetailText.text = $"{baseText}\n<color=#E6C587>• STORY:</color> {activeStoryObj.title} ({activeStoryObj.currentCount}/{activeStoryObj.targetCount})";
                        return;
                    }
                }

                UpdateStorySegmentDecorations(hasActiveStory);
                questDetailText.text = baseText;
            }
        }

        private void UpdateStorySegmentDecorations(bool showStorySegment)
        {
            if (_storyDividerLine != null && _storyDividerLine.gameObject.activeSelf != showStorySegment)
            {
                _storyDividerLine.gameObject.SetActive(showStorySegment);
            }
            if (_storyAccentBar != null && _storyAccentBar.gameObject.activeSelf != showStorySegment)
            {
                _storyAccentBar.gameObject.SetActive(showStorySegment);
            }
            if (_questAccentBarRt != null)
            {
                _questAccentBarRt.anchorMin = new Vector2(0f, showStorySegment ? 0.28f : 0.10f);
                _questAccentBarRt.anchorMax = new Vector2(0f, 0.90f);
            }
        }

        public void EnsureUIHierarchy()
        {
            Transform existingCard = transform.Find("QuestCard");
            if (existingCard != null)
            {
                questCardRoot = existingCard.gameObject;
                var tmps = existingCard.GetComponentsInChildren<TextMeshProUGUI>(true);
                foreach (var t in tmps)
                {
                    if (t.gameObject.name.Equals("QuestHeader", System.StringComparison.OrdinalIgnoreCase)) questHeaderBadgeText = t;
                    else if (t.gameObject.name.Equals("QuestDetail", System.StringComparison.OrdinalIgnoreCase)) questDetailText = t;
                }
                AttachQuestCardClickHandler();
                ApplyCardLayout();
            }
            else
            {
                BuildProceduralQuestUI();
            }
        }

        private void ApplyCardLayout()
        {
            Color charcoalFill = new Color(0.094f, 0.082f, 0.071f, 0.90f);
            Color goldBorder = new Color(0.722f, 0.596f, 0.345f, 0.88f);
            Color skyBlue = new Color(0.353f, 0.663f, 0.902f, 1f);
            Color warmGold = new Color(0.902f, 0.773f, 0.529f, 1f);
            Color ivory = new Color(0.957f, 0.945f, 0.918f, 1f);

            if (questCardRoot != null && questCardRoot.TryGetComponent<RectTransform>(out var cardRt))
            {
                // Row 2 Right: directly below Day & Clock Card (10px gap, matching width 272px)
                ProceduralUIFactory.SetAnchoredRect(cardRt,
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -10f), new Vector2(0f, 126f));
            }
            if (questCardRoot != null && questCardRoot.TryGetComponent<Image>(out var bg))
            {
                ProceduralUIFactory.ApplyRoundedBorderedCardStyle(
                    bg, charcoalFill, goldBorder, borderThickness: 1.6f, addShadow: true);

                Transform existingAccent = questCardRoot.transform.Find("QuestAccentBar");
                GameObject barGO;
                if (existingAccent != null)
                {
                    barGO = existingAccent.gameObject;
                }
                else
                {
                    barGO = new GameObject("QuestAccentBar", typeof(RectTransform), typeof(Image));
                    barGO.transform.SetParent(questCardRoot.transform, false);
                }
                if (barGO.TryGetComponent<RectTransform>(out _questAccentBarRt))
                {
                    ProceduralUIFactory.SetAnchoredRect(_questAccentBarRt,
                        new Vector2(0f, 0.10f), new Vector2(0f, 0.90f), new Vector2(0f, 0.5f),
                        new Vector2(6f, 0f), new Vector2(3f, 0f));
                }
                if (barGO.TryGetComponent<Image>(out _questAccentBar))
                {
                    _questAccentBar.color = skyBlue;
                    _questAccentBar.raycastTarget = false;
                }

                Transform existingStoryBar = questCardRoot.transform.Find("StoryAccentBar");
                GameObject storyBarGO;
                if (existingStoryBar != null)
                {
                    storyBarGO = existingStoryBar.gameObject;
                }
                else
                {
                    storyBarGO = new GameObject("StoryAccentBar", typeof(RectTransform), typeof(Image));
                    storyBarGO.transform.SetParent(questCardRoot.transform, false);
                }
                if (storyBarGO.TryGetComponent<RectTransform>(out var storyBarRt))
                {
                    ProceduralUIFactory.SetAnchoredRect(storyBarRt,
                        new Vector2(0f, 0.08f), new Vector2(0f, 0.22f), new Vector2(0f, 0.5f),
                        new Vector2(6f, 0f), new Vector2(3f, 0f));
                }
                if (storyBarGO.TryGetComponent<Image>(out _storyAccentBar))
                {
                    _storyAccentBar.color = warmGold;
                    _storyAccentBar.raycastTarget = false;
                }

                _storyDividerLine = ProceduralUIFactory.EnsureHairlineDivider(
                    questCardRoot.transform, "QuestStoryDivider",
                    new Vector2(0f, 0.25f), new Vector2(1f, 0.25f),
                    new Color(0.722f, 0.596f, 0.345f, 0.35f), height: 1f, padLeft: 14f, padRight: 12f);

                UpdateStorySegmentDecorations(false);
            }
            if (questHeaderBadgeText != null)
            {
                RectTransform headerRt = questHeaderBadgeText.rectTransform;
                headerRt.anchorMin = new Vector2(0.06f, 0.76f);
                headerRt.anchorMax = new Vector2(0.95f, 0.95f);
                headerRt.offsetMin = Vector2.zero;
                headerRt.offsetMax = Vector2.zero;
                questHeaderBadgeText.fontSize = 12.5f;
                questHeaderBadgeText.fontStyle = FontStyles.Bold;
                questHeaderBadgeText.color = skyBlue;
                questHeaderBadgeText.alignment = TextAlignmentOptions.MidlineLeft;
                questHeaderBadgeText.richText = true;
            }
            if (questDetailText != null)
            {
                RectTransform detailRt = questDetailText.rectTransform;
                detailRt.anchorMin = new Vector2(0.06f, 0.06f);
                detailRt.anchorMax = new Vector2(0.95f, 0.74f);
                detailRt.offsetMin = Vector2.zero;
                detailRt.offsetMax = Vector2.zero;
                questDetailText.fontSize = 12f;
                questDetailText.lineSpacing = 3f;
                questDetailText.color = ivory;
            }
        }

        private void AttachQuestCardClickHandler()
        {
            if (questCardRoot == null) return;

            if (questCardRoot.TryGetComponent<Image>(out var bgImg))
            {
                bgImg.raycastTarget = true;
            }
            if (questHeaderBadgeText != null) questHeaderBadgeText.raycastTarget = false;
            if (questDetailText != null) questDetailText.raycastTarget = false;

            if (!questCardRoot.TryGetComponent<Button>(out var cardBtn))
            {
                cardBtn = questCardRoot.AddComponent<Button>();
            }
            cardBtn.transition = Selectable.Transition.None;
            cardBtn.onClick.RemoveListener(HandleQuestCardClicked);
            cardBtn.onClick.AddListener(HandleQuestCardClicked);
        }

        private static void HandleQuestCardClicked()
        {
            var questLog = QuestLogUI.EnsureInstance();
            if (questLog != null)
            {
                questLog.ToggleQuestLog();
            }
        }

        public void BuildProceduralQuestUI()
        {
            questCardRoot = new GameObject("QuestCard", typeof(RectTransform), typeof(Image));
            questCardRoot.transform.SetParent(transform, false);

            RectTransform cardRt = questCardRoot.GetComponent<RectTransform>();
            ProceduralUIFactory.SetAnchoredRect(cardRt,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 1f),
                new Vector2(0f, -10f), new Vector2(0f, 126f));

            Image bg = questCardRoot.GetComponent<Image>();
            bg.sprite = ProceduralUIAssetCache.GetBeveledPanelSprite();
            bg.type = Image.Type.Sliced;
            bg.color = new Color(0.094f, 0.082f, 0.071f, 0.90f);
            bg.raycastTarget = true;

            GameObject headerObj = new GameObject("QuestHeader", typeof(RectTransform), typeof(TextMeshProUGUI));
            headerObj.transform.SetParent(questCardRoot.transform, false);
            RectTransform headerRt = headerObj.GetComponent<RectTransform>();
            headerRt.anchorMin = new Vector2(0.06f, 0.76f);
            headerRt.anchorMax = new Vector2(0.95f, 0.95f);
            headerRt.offsetMin = Vector2.zero;
            headerRt.offsetMax = Vector2.zero;
            questHeaderBadgeText = headerObj.GetComponent<TextMeshProUGUI>();
            questHeaderBadgeText.fontSize = 12.5f;
            questHeaderBadgeText.fontStyle = FontStyles.Bold;
            questHeaderBadgeText.color = new Color(0.353f, 0.663f, 0.902f, 1f);
            questHeaderBadgeText.alignment = TextAlignmentOptions.MidlineLeft;
            questHeaderBadgeText.richText = true;
            questHeaderBadgeText.raycastTarget = false;
            questHeaderBadgeText.text = "<size=78%><color=#8BA6B8>SIDE QUEST</color></size>  FIRST STEPS<pos=86%><color=#E6C587>[Q]</color>";

            GameObject detailObj = new GameObject("QuestDetail", typeof(RectTransform), typeof(TextMeshProUGUI));
            detailObj.transform.SetParent(questCardRoot.transform, false);
            RectTransform detailRt = detailObj.GetComponent<RectTransform>();
            detailRt.anchorMin = new Vector2(0.06f, 0.06f);
            detailRt.anchorMax = new Vector2(0.95f, 0.74f);
            detailRt.offsetMin = Vector2.zero;
            detailRt.offsetMax = Vector2.zero;
            questDetailText = detailObj.GetComponent<TextMeshProUGUI>();
            questDetailText.fontSize = 12f;
            questDetailText.lineSpacing = 3f;
            questDetailText.color = new Color(0.957f, 0.945f, 0.918f, 1f);
            questDetailText.richText = true;
            questDetailText.textWrappingMode = TextWrappingModes.Normal;
            questDetailText.overflowMode = TextOverflowModes.Ellipsis;
            questDetailText.alignment = TextAlignmentOptions.TopLeft;
            questDetailText.raycastTarget = false;
            questDetailText.text = "Take farming tools from Storage Chest:\n<color=#FFA0A0>[  ]</color> Hoe <color=#6E655A>|</color> <color=#FFA0A0>[  ]</color> Waterer\n<color=#FFA0A0>[  ]</color> Bottle <color=#6E655A>|</color> <color=#FFA0A0>[  ]</color> Sweet Potato Seed";

            ApplyCardLayout();
            AttachQuestCardClickHandler();
        }
    }
}
