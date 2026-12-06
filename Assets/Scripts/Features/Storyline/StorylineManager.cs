using System;
using System.Collections.Generic;
using UnityEngine;
using FarmBeware.Core.Runtime;
using FeaturesStoryline.Data;
using FeaturesStoryline.UI;
using FeaturesTime;
using FeaturesCombat;
using FeaturesFarming;
using FeaturesRendering.Lighting;
using FeaturesStoryline.Core;
using FeaturesStoryline.Cutscenes;

namespace FeaturesStoryline
{
    /// <summary>
    /// Thin MonoBehaviour Adapter bridging Unity engine events to the pure StorylineEngine.
    /// Manages the Zero-GC Narrative Fact Blackboard, subscribes to domain telemetry events,
    /// evaluates salience-based QBN rules, and enforces input locking safety invariants.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-800)]
    public class StorylineManager : MonoBehaviour, IStorylineService, IMerchantDialogueProvider
    {
        private static StorylineManager _instance;
        public static StorylineManager Instance
        {
            get
            {
                if (_instance == null && Application.isPlaying)
                {
                    _instance = FindFirstObjectByType<StorylineManager>(FindObjectsInactive.Include);
                }
                return _instance;
            }
            set => _instance = value;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _instance = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            var activeScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (activeScene.name == "MainMenuScene")
            {
                return;
            }

            if (Instance == null && Application.isPlaying)
            {
                var existing = FindFirstObjectByType<StorylineManager>(FindObjectsInactive.Include);
                if (existing == null)
                {
                    var go = new GameObject("StorylineManager");
                    go.AddComponent<StorylineManager>();
                }
            }
        }

        [Header("Narrative Content Configuration")]
        [Tooltip("Catalog of all story beats. If empty, automatically populates from StoryDatabase defaults.")]
        [SerializeField] private List<StoryBeatData> storyBeats = new List<StoryBeatData>();

        [Tooltip("Catalog of all collectible journal entries. If empty, automatically populates from StoryDatabase defaults.")]
        [SerializeField] private List<JournalEntryData> journalEntries = new List<JournalEntryData>();

        [Header("Atmospheric Sky Control (Arc 10 Days 91-100 Crimson Sky)")]
        [SerializeField] private bool overrideDay5Atmosphere = true;
        [SerializeField] private Color day5AmbientColor = new Color(0.65f, 0.25f, 0.25f);

        private Color _baselineAmbientLight;
        private float _baselineFogDensity;
        private bool _baselineAtmosphereCached = false;
        private bool _isAtmosphereOverridden = false;
        private bool _pendingBaselineAtmosphereCapture = false;

        private readonly StorylineEngine _engine = new StorylineEngine();
        private StorylineEngine _wiredEngine;
        private readonly Queue<StoryBeatData> _pendingNonModalBeats = new Queue<StoryBeatData>();
        private INarrativeFactBoard _facts;
        private bool _isInitialized = false;
        private bool _pendingDay100EpilogueCutscene = false;
        private Vector3? _pendingBossFocusPosition = null;
        private bool _isSyncingAfterSaveLoad = false;
        private bool _hasExplicitDaySync = false;

        /// <summary>Raised when a story beat is actually dispatched to UI or BossIntro presentation.</summary>
        public event Action<string> OnBeatDispatched;

        // IStorylineService implementation
        public int CurrentChapter => _engine.CurrentChapter;
        public bool IsStoryComplete => _engine.IsStoryComplete;
        public bool HasCompletedDay100Ending => _engine.HasCompletedDay100Ending;
        public int UnlockedJournalCount => _engine.UnlockedJournalCount;
        public int UnreadJournalCount => _engine.UnreadJournalCount;
        public bool HasUnreadJournals => _engine.HasUnreadJournals;
        public bool IsJournalOpen => JournalUI.Instance != null && JournalUI.Instance.IsOpen;
        public bool IsBlockingDialogueActive =>
            StorylineUI.HasInstance &&
            StorylineUI.Instance != null &&
            (StorylineUI.Instance.CurrentDisplayState == StorylineUI.DialogueDisplayState.ModalTyping ||
             StorylineUI.Instance.CurrentDisplayState == StorylineUI.DialogueDisplayState.ModalWaitingContinue ||
             StorylineUI.Instance.CurrentDisplayState == StorylineUI.DialogueDisplayState.ModalWaitingChoice);
        public bool IsDreamPlaying =>
            StorylineUI.HasInstance &&
            StorylineUI.Instance != null &&
            StorylineUI.Instance.IsDreamPlaying;

        public string GetMerchantGreeting(int day, int arcChapter, bool isBossDay, bool isPostEnding)
        {
            return MerchantDialogueCatalog.ResolveGreeting(day, arcChapter, isBossDay, isPostEnding);
        }
        public IReadOnlyCollection<string> TriggeredBeatIds => _engine.TriggeredBeatIds;
        public IReadOnlyCollection<string> UnlockedJournalIds => _engine.UnlockedJournalIds;
        public IReadOnlyCollection<string> ReadJournalIds => _engine.ReadJournalIds;
        public int PendingNonModalBeatsCount => _pendingNonModalBeats.Count;

        public IReadOnlyList<StoryBeatData> AllStoryBeats => storyBeats;
        public IReadOnlyList<JournalEntryData> AllJournalEntries => journalEntries;
        public StorylineEngine Engine => _engine;
        public INarrativeFactBoard FactBoard => _facts;

        public event Action<string> OnStoryBeatTriggered;
        public event Action<string> OnJournalEntryUnlocked;
        public event Action<int> OnUnreadJournalCountChanged;
        public event Action<int> OnChapterChanged;
        public event Action OnStoryCompleted;

        private void Awake()
        {
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "MainMenuScene")
            {
                enabled = false;
                return;
            }

            if (Application.isPlaying && Instance != null && Instance != this)
            {
                enabled = false;
                Destroy(gameObject);
                return;
            }
            Instance = this;

            if (transform.parent != null && Application.isPlaying)
            {
                transform.SetParent(null);
            }

            if (Application.isPlaying)
            {
                DontDestroyOnLoad(gameObject);
            }

            _pendingBaselineAtmosphereCapture = true;
            Initialize();
        }

        public void CacheBaselineAtmosphere()
        {
            _pendingBaselineAtmosphereCapture = false;
            if (_baselineAtmosphereCached || _isAtmosphereOverridden)
            {
                return;
            }

            _baselineAmbientLight = RenderSettings.ambientLight;
            _baselineFogDensity = RenderSettings.fogDensity;
            _baselineAtmosphereCached = true;
            Debug.Log($"[StorylineManager] Cached baseline atmosphere: Ambient={_baselineAmbientLight}, Fog={_baselineFogDensity}");
        }

        public void RestoreAtmosphere()
        {
            if (!_isAtmosphereOverridden)
            {
                return;
            }

            _isAtmosphereOverridden = false;

            if (TryRestoreAtmosphereViaLightingSystem())
            {
                _baselineAmbientLight = RenderSettings.ambientLight;
                _baselineFogDensity = RenderSettings.fogDensity;
                _baselineAtmosphereCached = true;
                Debug.Log("[StorylineManager] Restored atmosphere via active lighting system.");
                return;
            }

            if (_baselineAtmosphereCached)
            {
                RenderSettings.ambientLight = _baselineAmbientLight;
                RenderSettings.fogDensity = _baselineFogDensity;
                Debug.Log("[StorylineManager] Restored baseline atmosphere settings.");
            }
        }

        private bool TryRestoreAtmosphereViaLightingSystem()
        {
            if (!Application.isPlaying)
            {
                return false;
            }

            var director = Features.Time.Atmosphere.LightingAndAtmosphereDirector.Instance;
            if (director != null && director.isActiveAndEnabled)
            {
                director.ForceSyncCurrentAtmosphere();
                return true;
            }

            var lightingController = FindFirstObjectByType<FeaturesTime.Atmosphere.DayNightLightingController>();
            if (lightingController != null && lightingController.isActiveAndEnabled)
            {
                lightingController.ApplyPresetInstant(IsNightPhase() ? TimeManager.DayPhase.Night : TimeManager.DayPhase.Day);
                return true;
            }

            return false;
        }

        public void Initialize()
        {
            if (Application.isPlaying && Instance != null && Instance != this)
            {
                enabled = false;
                Destroy(gameObject);
                return;
            }
            Instance = this;

            if (transform.parent == null && Application.isPlaying)
            {
                DontDestroyOnLoad(gameObject);
            }

            ServiceLocator.Register<IStorylineService>(this);
            ServiceLocator.Register<IMerchantDialogueProvider>(this);

            if (!ServiceLocator.TryResolve<INarrativeFactBoard>(out _facts) || _facts == null)
            {
                _facts = new NarrativeFactBoard();
                ServiceLocator.Register<INarrativeFactBoard>(_facts);
            }

            InitializeContent();
            WireEngineEvents();
        }

        private void OnEnable()
        {
            if (Application.isPlaying)
            {
                UnityEngine.SceneManagement.SceneManager.sceneLoaded -= HandleSceneLoaded;
                UnityEngine.SceneManagement.SceneManager.sceneLoaded += HandleSceneLoaded;
            }
            SubscribeToGameEvents();
        }

        private void OnDisable()
        {
            if (Instance == this)
            {
                if (Application.isPlaying)
                {
                    UnityEngine.SceneManagement.SceneManager.sceneLoaded -= HandleSceneLoaded;
                }
                RestoreAtmosphere();
                UnsubscribeFromGameEvents();
            }
        }

        private void OnDestroy()
        {
            UnwireEngineEvents();

            if (_instance == this)
            {
                if (Application.isPlaying)
                {
                    UnityEngine.SceneManagement.SceneManager.sceneLoaded -= HandleSceneLoaded;
                }
                RestoreAtmosphere();
                UnsubscribeFromGameEvents();
                ServiceLocator.Unregister<IStorylineService>();
                ServiceLocator.Unregister<IMerchantDialogueProvider>();
                ServiceLocator.Unregister<INarrativeFactBoard>();
                _instance = null;
            }
        }

        public void HandleSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
        {
            if (Instance != this) return;
            if (scene.name == "MainMenuScene")
            {
                enabled = false;
                return;
            }
            enabled = true;

            _baselineAtmosphereCached = false;
            _isAtmosphereOverridden = false;
            _pendingBaselineAtmosphereCapture = true;

            SubscribeToGameEvents();

            int currentDay = GetCurrentGameDay();
            SyncDayProgress(currentDay);

            int threats = _facts != null ? _facts.GetFact(NarrativeFactKey.ActiveCombatThreatCount) : 0;
            if (threats == 0)
            {
                FlushPendingModalBeats();
            }
        }

        private void Start()
        {
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "MainMenuScene")
            {
                enabled = false;
                return;
            }

            // Failsafe re-subscription if DefaultExecutionOrder(-800) evaluated before Order 0 managers
            SubscribeToGameEvents();

            int currentDay = GetCurrentGameDay();
            _facts?.SetFact(NarrativeFactKey.CurrentDay, currentDay);
            AssignDailyStoryObjectives(currentDay);

            bool isCutsceneRunningOrPending = currentDay == 0 ||
                                              FarmBeware.Core.Runtime.GameSessionState.IsPendingNewGameIntroCutscene ||
                                              IsCutsceneActive();

            if (!isCutsceneRunningOrPending)
            {
                if (currentDay >= 1 && !IsNightPhase())
                {
                    _facts?.SetFact(NarrativeFactKey.IntroCutsceneCompleted, 1);
                    EvaluateTrigger(StoryTriggerType.Dawn, currentDay);
                }
            }

            if (!_baselineAtmosphereCached && !_isAtmosphereOverridden)
            {
                _pendingBaselineAtmosphereCapture = true;
            }
        }

        private void Update()
        {
            if (!_pendingBaselineAtmosphereCapture)
            {
                return;
            }

            _pendingBaselineAtmosphereCapture = false;

            if (!_baselineAtmosphereCached && !_isAtmosphereOverridden)
            {
                CacheBaselineAtmosphere();
            }

            int currentDay = GetCurrentGameDay();
            if (currentDay >= 91 && !_engine.HasCompletedDay100Ending)
            {
                ApplyAtmosphericEffects(currentDay);
            }
        }

        /// <summary>
        /// Fully resets the narrative engine, blackboard facts, and triggered beats for a fresh session.
        /// Prevents stale facts (such as IntroCutsceneCompleted) from leaking into a New Game.
        /// </summary>
        public void ResetStorylineState()
        {
            _engine.Reset();
            if (_facts != null)
            {
                _facts.ResetFacts();
            }
            _pendingNonModalBeats.Clear();
            _pendingDay100EpilogueCutscene = false;
            _pendingBossFocusPosition = null;
            RestoreAtmosphere();
            _isAtmosphereOverridden = false;
            Debug.Log("[StorylineManager] 🔄 Narrative state and FactBoard fully reset for fresh session.");
        }

        private void InitializeContent()
        {
            if (_isInitialized) return;

            // 1. Check Resources if Inspector lists are empty
            if (journalEntries == null || journalEntries.Count == 0)
            {
                var resJournals = Resources.LoadAll<JournalEntryData>("Storyline/Journals");
                if (resJournals != null && resJournals.Length > 0)
                {
                    journalEntries = new List<JournalEntryData>(resJournals);
                    journalEntries.Sort((a, b) =>
                    {
                        int cmp = a.sortOrder.CompareTo(b.sortOrder);
                        return cmp != 0 ? cmp : string.Compare(a.entryId, b.entryId, StringComparison.OrdinalIgnoreCase);
                    });
                }
                else
                {
                    journalEntries = StoryDatabase.CreateDefaultJournalEntries();
                }
            }

            if (storyBeats == null || storyBeats.Count == 0)
            {
                var resBeats = Resources.LoadAll<StoryBeatData>("Storyline/Beats");
                if (resBeats != null && resBeats.Length > 0)
                {
                    storyBeats = new List<StoryBeatData>(resBeats);
                }
                else
                {
                    storyBeats = StoryDatabase.CreateDefaultStoryBeats(journalEntries);
                }
            }

            for (int i = 0; i < storyBeats.Count; i++)
            {
                var beat = storyBeats[i];
                if (beat != null && string.Equals(beat.beatId, "EPILOGUE_STATS", StringComparison.OrdinalIgnoreCase))
                {
                    if (beat.criteria == null || beat.criteria.Length == 0)
                    {
                        beat.criteria = new[] { new NarrativeFactCondition(NarrativeFactKey.TheRangerSlayed, FactOperator.GreaterOrEqual, 1) };
                    }
                }
            }

            StoryDatabase.BakeTriggerBuckets(storyBeats);
            _isInitialized = true;
        }

        private void WireEngineEvents()
        {
            UnwireEngineEvents();
            if (_engine == null) return;

            _engine.OnBeatTriggered += HandleEngineBeatTriggered;
            _engine.OnJournalUnlocked += HandleEngineJournalUnlocked;
            _engine.OnUnreadJournalCountChanged += HandleEngineUnreadJournalCountChanged;
            _engine.OnChapterChanged += HandleEngineChapterChanged;
            _engine.OnStoryCompleted += HandleEngineStoryCompleted;
            _wiredEngine = _engine;
        }

        private void UnwireEngineEvents()
        {
            if (_wiredEngine == null) return;

            _wiredEngine.OnBeatTriggered -= HandleEngineBeatTriggered;
            _wiredEngine.OnJournalUnlocked -= HandleEngineJournalUnlocked;
            _wiredEngine.OnUnreadJournalCountChanged -= HandleEngineUnreadJournalCountChanged;
            _wiredEngine.OnChapterChanged -= HandleEngineChapterChanged;
            _wiredEngine.OnStoryCompleted -= HandleEngineStoryCompleted;
            _wiredEngine = null;
        }

        private void HandleEngineBeatTriggered(string beatId) => OnStoryBeatTriggered?.Invoke(beatId);
        private void HandleEngineJournalUnlocked(string entryId) => OnJournalEntryUnlocked?.Invoke(entryId);
        private void HandleEngineUnreadJournalCountChanged(int count) => OnUnreadJournalCountChanged?.Invoke(count);
        private void HandleEngineChapterChanged(int chapter) => OnChapterChanged?.Invoke(chapter);
        private void HandleEngineStoryCompleted() => OnStoryCompleted?.Invoke();

        private void SubscribeToGameEvents()
        {
            UnsubscribeFromGameEvents();

            // 1. Time Progression
            if (DayNightTimeManager.Instance != null)
            {
                DayNightTimeManager.Instance.OnTimePhaseChanged += HandleTimePhaseChanged;
                DayNightTimeManager.Instance.OnDayChanged += HandleDayChanged;
                DayNightTimeManager.Instance.OnDuskWarning += HandleDuskWarning;
            }

            // 2. Boss Deaths
            EnemyBase.OnAnyEnemyDied += HandleAnyEnemyDied;

            // 3. Combat Waves & Spawns
            if (NightBrawlManager.Instance != null && NightBrawlManager.Instance.WaveEngine != null)
            {
                NightBrawlManager.Instance.WaveEngine.OnWaveStarted += HandleWaveStarted;
                NightBrawlManager.Instance.WaveEngine.OnAllWavesCleared += HandleAllWavesCleared;
            }
            if (NightBrawlManager.Instance != null)
            {
                NightBrawlManager.Instance.OnEnemySpawned += HandleEnemySpawned;
            }

            // 4. Sleep Hook
            FeaturesInteraction.BedInteractable.OnBedSleepExecuted += HandleBedSleep;

            // 5. Farmland Hooks
            FarmlandTile.OnAnySoilTilled += HandleSoilTilled;
            FarmlandTile.OnAnyCropPlanted += HandleCropPlanted;
            FarmlandTile.OnAnyCropHarvested += HandleCropHarvested;

            // 6. Well Refill Telemetry
            WaterWellInteractable.OnWaterWellRefilled += HandleWellWaterRefilled;

            // 7. Kitchen Sink Telemetry (via Core Telemetry)
            NarrativeTelemetry.OnCropWashed += HandleCropWashed;

            // 8. Interior Safe House State (via Core Telemetry)
            NarrativeTelemetry.OnPlayerSafeZoneChanged += HandleInteriorStateChanged;

            // 9. Weapon Upgrades (via Core Telemetry)
            NarrativeTelemetry.OnWeaponUpgraded += HandleWeaponUpgradesChanged;
            NarrativeTelemetry.OnWeaponProgressChanged += HandleWeaponProgressChanged;

            // 10. Cross-subsystem Narrative Telemetry Hooks
            NarrativeTelemetryHooks.OnMerchantOpened += HandleMerchantOpened;
            NarrativeTelemetryHooks.OnTrophyInspected += HandleTrophyInspected;
            NarrativeTelemetryHooks.OnCookingCompleted += HandleCookingCompleted;
            NarrativeTelemetryHooks.OnCropWithered += HandleCropWithered;

            // 11. Day/Night Environmental Transition Gating
            if (DayTransitionUI.Instance != null)
            {
                DayTransitionUI.Instance.OnTransitionCompleted -= HandleDayTransitionCompleted;
                DayTransitionUI.Instance.OnTransitionCompleted += HandleDayTransitionCompleted;
            }

            // 12. Cutscene Service Hook
            SubscribeCutsceneEnded();
        }

        private void UnsubscribeFromGameEvents()
        {
            if (DayNightTimeManager.Instance != null)
            {
                DayNightTimeManager.Instance.OnTimePhaseChanged -= HandleTimePhaseChanged;
                DayNightTimeManager.Instance.OnDayChanged -= HandleDayChanged;
                DayNightTimeManager.Instance.OnDuskWarning -= HandleDuskWarning;
            }

            EnemyBase.OnAnyEnemyDied -= HandleAnyEnemyDied;

            if (NightBrawlManager.Instance != null && NightBrawlManager.Instance.WaveEngine != null)
            {
                NightBrawlManager.Instance.WaveEngine.OnWaveStarted -= HandleWaveStarted;
                NightBrawlManager.Instance.WaveEngine.OnAllWavesCleared -= HandleAllWavesCleared;
            }
            if (NightBrawlManager.Instance != null)
            {
                NightBrawlManager.Instance.OnEnemySpawned -= HandleEnemySpawned;
            }

            FeaturesInteraction.BedInteractable.OnBedSleepExecuted -= HandleBedSleep;
            FarmlandTile.OnAnySoilTilled -= HandleSoilTilled;
            FarmlandTile.OnAnyCropPlanted -= HandleCropPlanted;
            FarmlandTile.OnAnyCropHarvested -= HandleCropHarvested;
            WaterWellInteractable.OnWaterWellRefilled -= HandleWellWaterRefilled;
            NarrativeTelemetry.OnCropWashed -= HandleCropWashed;
            NarrativeTelemetry.OnPlayerSafeZoneChanged -= HandleInteriorStateChanged;
            NarrativeTelemetry.OnWeaponUpgraded -= HandleWeaponUpgradesChanged;
            NarrativeTelemetry.OnWeaponProgressChanged -= HandleWeaponProgressChanged;
            NarrativeTelemetryHooks.OnMerchantOpened -= HandleMerchantOpened;
            NarrativeTelemetryHooks.OnTrophyInspected -= HandleTrophyInspected;
            NarrativeTelemetryHooks.OnCookingCompleted -= HandleCookingCompleted;
            NarrativeTelemetryHooks.OnCropWithered -= HandleCropWithered;

            if (DayTransitionUI.Instance != null)
            {
                DayTransitionUI.Instance.OnTransitionCompleted -= HandleDayTransitionCompleted;
            }

            UnsubscribeCutsceneEnded();
        }

        #region Event Handlers

        private void HandleDuskWarning()
        {
            int currentDay = GetCurrentGameDay();
            EvaluateTrigger(StoryTriggerType.DuskApproaching, currentDay);
        }

        private void HandleTimePhaseChanged(EnvironmentPhase phase)
        {
            int currentDay = GetCurrentGameDay();
            _facts?.SetFact(NarrativeFactKey.CurrentDay, currentDay);
            _facts?.SetFact(NarrativeFactKey.CurrentDayPhase, (int)phase);

            if (phase == EnvironmentPhase.Dawn)
            {
                if (!IsCutsceneActive() && !FarmBeware.Core.Runtime.GameSessionState.IsPendingNewGameIntroCutscene)
                {
                    EvaluateTrigger(StoryTriggerType.Dawn, currentDay);
                }
                ApplyAtmosphericEffects(currentDay);
            }
            else if (phase == EnvironmentPhase.Dusk)
            {
                EvaluateTrigger(StoryTriggerType.Dusk, currentDay);
            }
        }

        /// <summary>
        /// Explicitly transitions the narrative engine to a specific story chapter without overwriting CurrentDay.
        /// </summary>
        public void SetChapter(int chapter)
        {
            _engine?.SetChapter(chapter);
        }

        /// <summary>
        /// Synchronizes both the exact game day fact and the 10-day Greenhollow story arc chapter (1-10).
        /// </summary>
        public void SyncDayProgress(int day)
        {
            int sanitizedDay = Mathf.Max(0, day);
            _hasExplicitDaySync = true;
            _facts?.SetFact(NarrativeFactKey.CurrentDay, sanitizedDay);
            _engine?.SyncChapterForDay(sanitizedDay);
        }

        private void HandleDayChanged(int newDay)
        {
            SyncDayProgress(newDay);
            ApplyAtmosphericEffects(newDay);
            AssignDailyStoryObjectives(newDay);

            if (newDay >= 1)
            {
                if (!IsCutsceneActive() && !FarmBeware.Core.Runtime.GameSessionState.IsPendingNewGameIntroCutscene)
                {
                    if (newDay == 50 &&
                        Application.isPlaying &&
                        (_facts == null || _facts.GetFact(NarrativeFactKey.Day50CutsceneCompleted) == 0) &&
                        ServiceLocator.TryResolve<ICutsceneService>(out var cutscene) &&
                        cutscene != null)
                    {
                        cutscene.PlayCutscene(CutsceneId.Day50HeartrootDiscovery, () =>
                        {
                            _facts?.SetFact(NarrativeFactKey.Day50CutsceneCompleted, 1);
                            EvaluateTrigger(StoryTriggerType.Dawn, 50);
                        });
                        return;
                    }

                    EvaluateTrigger(StoryTriggerType.Dawn, newDay);

                    int threats = _facts != null ? _facts.GetFact(NarrativeFactKey.ActiveCombatThreatCount) : 0;
                    if (threats == 0 && _engine.HasPendingModalBeats)
                    {
                        FlushPendingModalBeats();
                    }
                }
            }
        }

        /// <summary>
        /// Dispatches daily and arc-milestone storyline objectives to INarrativeObjectiveService across Days 1-100.
        /// </summary>
        public void AssignDailyStoryObjectives(int day)
        {
            var objService = ServiceLocator.Resolve<INarrativeObjectiveService>();
            if (objService == null || day < 1) return;

            if (day >= 4 && day <= 5)
            {
                objService.AssignStoryObjective(
                    "OBJ_D4_WORKBENCH_UPGRADE",
                    NarrativeObjectiveCategory.MainStory,
                    "Workbench: Harden Weapon",
                    "Upgrade weapon to Level 2 at the Workbench before Dusk",
                    2,
                    NarrativeFactKey.WeaponBaseLevel);
                if (_facts != null)
                {
                    int wLvl = _facts.GetFact(NarrativeFactKey.WeaponBaseLevel);
                    if (wLvl >= 2) objService.CompleteStoryObjective("OBJ_D4_WORKBENCH_UPGRADE");
                    else if (wLvl > 0) objService.UpdateObjectiveProgress("OBJ_D4_WORKBENCH_UPGRADE", wLvl);
                }
            }
            else if (day >= 11 && day <= 12)
            {
                objService.AssignStoryObjective(
                    "OBJ_D11_WASH_TARO",
                    NarrativeObjectiveCategory.MainStory,
                    "Armored Harvest: Clean Taro",
                    "Harvest Taro and wash 3 roots at the Kitchen Sink",
                    3,
                    NarrativeFactKey.WashedCount_Taro);
                if (_facts != null)
                {
                    int washed = _facts.GetFact(NarrativeFactKey.WashedCount_Taro);
                    if (washed >= 3) objService.CompleteStoryObjective("OBJ_D11_WASH_TARO");
                    else if (washed > 0) objService.UpdateObjectiveProgress("OBJ_D11_WASH_TARO", washed);
                }
            }
            else if (day >= 35 && day <= 39)
            {
                objService.AssignStoryObjective(
                    "OBJ_D35_SIEGE_COOKING",
                    NarrativeObjectiveCategory.MainStory,
                    "Siege Prep: Cook Battle Food",
                    "Cook 3 combat buff dishes at the Kitchen Stove before Day 40",
                    3,
                    NarrativeFactKey.MealsCookedCount);
                if (_facts != null)
                {
                    int meals = _facts.GetFact(NarrativeFactKey.MealsCookedCount);
                    if (meals >= 3) objService.CompleteStoryObjective("OBJ_D35_SIEGE_COOKING");
                    else if (meals > 0) objService.UpdateObjectiveProgress("OBJ_D35_SIEGE_COOKING", meals);
                }
            }

            switch (day)
            {
                case 1:
                    UpdatePlantedCropCounts();
                    objService.AssignStoryObjective(
                        "OBJ_D1_FIRST_STEPS",
                        NarrativeObjectiveCategory.MainStory,
                        "First Steps: Till & Plant",
                        "Till 1 plot, draw well water, and plant Sweet Potato",
                        1,
                        NarrativeFactKey.PlantedCount_SweetPotato);
                    if (_facts != null)
                    {
                        int sp = _facts.GetFact(NarrativeFactKey.PlantedCount_SweetPotato);
                        if (sp > 0) objService.UpdateObjectiveProgress("OBJ_D1_FIRST_STEPS", sp);
                    }
                    break;

                case 10:
                    objService.AssignStoryObjective(
                        "OBJ_D10_THE_RETURN",
                        NarrativeObjectiveCategory.MainStory,
                        "The Return: Hold Ten Nights",
                        "Endure the tenth night in Greenhollow as surface anomalies intensify",
                        1,
                        NarrativeFactKey.CurrentDay);
                    break;

                case 20:
                    objService.AssignStoryObjective(
                        "OBJ_D20_CORRUPTED_SOIL",
                        NarrativeObjectiveCategory.MainStory,
                        "Corrupted Soil: Grandfather's Research",
                        "Uncover subterranean soil telemetry and cleanse Taro harvests",
                        1,
                        NarrativeFactKey.DirtyCropsWashedCount);
                    break;

                case 30:
                    UpdatePlantedCropCounts();
                    objService.AssignStoryObjective(
                        "OBJ_D30_THREE_SEEDS",
                        NarrativeObjectiveCategory.MainStory,
                        "The Three Seeds: Balanced Harvest",
                        "Grow Sweet Potato, Taro, and Corn on Greenhollow terraces",
                        3,
                        NarrativeFactKey.PlantedCount_Corn);
                    break;

                case 50:
                    objService.AssignStoryObjective(
                        "OBJ_D50_THE_UNDERGROUND",
                        NarrativeObjectiveCategory.MainStory,
                        "The Underground: Trace the Heartroot",
                        "Follow the south sinkhole passage to the living Heartroot",
                        1,
                        NarrativeFactKey.NexaPhytoTruthLevel);
                    break;

                case 60:
                    objService.AssignStoryObjective(
                        "OBJ_D60_BROKEN_REGULATOR",
                        NarrativeObjectiveCategory.MainStory,
                        "The Broken Regulator: Inspect Core",
                        "Examine Grandfather's schematics for the cracked Heartroot Regulator",
                        1,
                        NarrativeFactKey.NexaPhytoTruthLevel);
                    break;

                case 80:
                    objService.AssignStoryObjective(
                        "OBJ_D80_DEEPENING_CORRUPTION",
                        NarrativeObjectiveCategory.MainStory,
                        "Deepening Corruption: Stabilize Terraces",
                        "Weather escalating Heartroot surges and stockpile rations",
                        1,
                        NarrativeFactKey.NexaPhytoCorruptionLevel);
                    break;

                case 90:
                    objService.AssignStoryObjective(
                        "OBJ_D90_FINAL_PREPARATION",
                        NarrativeObjectiveCategory.MainStory,
                        "Final Preparation: Forge Regulator Seals",
                        "Prepare workbench gear and supplies before Arc 10 begins",
                        1,
                        NarrativeFactKey.CurrentDay);
                    break;
            }

            if (day >= 31 && day <= 40)
            {
                objService.AssignStoryObjective(
                    "OBJ_D40_FIRST_GUARDIAN",
                    NarrativeObjectiveCategory.MainStory,
                    "The First Guardian: Cyclops Tuber Maw",
                    "Defeat Cyclops Tuber Maw on Day 40 to breach the underground cavern",
                    1,
                    NarrativeFactKey.TrophyUnlockedBitmask);
                if (_facts != null && (_facts.GetFact(NarrativeFactKey.TrophyUnlockedBitmask) & 1) != 0)
                {
                    objService.CompleteStoryObjective("OBJ_D40_FIRST_GUARDIAN");
                }
            }
            else if (day >= 61 && day <= 70)
            {
                objService.AssignStoryObjective(
                    "OBJ_D70_TARO_COLOSSUS",
                    NarrativeObjectiveCategory.MainStory,
                    "The Colossus: Shatter the Warden",
                    "Defeat Taro Colossus on Day 70 to clear the Regulator chamber",
                    1,
                    NarrativeFactKey.TrophyUnlockedBitmask);
                if (_facts != null && (_facts.GetFact(NarrativeFactKey.TrophyUnlockedBitmask) & 2) != 0)
                {
                    objService.CompleteStoryObjective("OBJ_D70_TARO_COLOSSUS");
                }
            }
            else if (day >= 91)
            {
                objService.AssignStoryObjective(
                    "OBJ_D100_HEARTROOT_REGULATOR",
                    NarrativeObjectiveCategory.MainStory,
                    "The Last Harvest: Repair Heartroot Regulator",
                    "Defeat The Ranger on Day 100 and stabilize the Heartroot Regulator",
                    1,
                    NarrativeFactKey.TheRangerSlayed);
                if (_facts != null && _facts.GetFact(NarrativeFactKey.TheRangerSlayed) > 0)
                {
                    objService.CompleteStoryObjective("OBJ_D100_HEARTROOT_REGULATOR");
                }
            }
        }

        private void HandleMerchantOpened()
        {
            int currentDay = GetCurrentGameDay();
            EvaluateTrigger(StoryTriggerType.MerchantOpen, currentDay);
        }

        private void HandleTrophyInspected()
        {
            int currentDay = GetCurrentGameDay();
            EvaluateTrigger(StoryTriggerType.TrophyInspected, currentDay);
        }

        private void HandleCookingCompleted()
        {
            if (_facts != null)
            {
                int meals = _facts.GetFact(NarrativeFactKey.MealsCookedCount);
                ServiceLocator.Resolve<INarrativeObjectiveService>()?.UpdateObjectiveProgress("OBJ_D35_SIEGE_COOKING", meals);
            }
        }

        private void HandleCropWithered()
        {
            _facts?.AddFact(NarrativeFactKey.DeadCropsCount, 1);
            ServiceLocator.Resolve<INarrativeObjectiveService>()?.ReportProgress(NarrativeFactKey.DeadCropsCount, 1);
        }

        private void HandleWellWaterRefilled(int liters)
        {
            _facts?.AddFact(NarrativeFactKey.TotalWellWaterDrawnLiters, liters);
            _facts?.SetFact(NarrativeFactKey.WaterBottleCurrentLiters, 100);
            EvaluateTrigger(StoryTriggerType.WellWaterRefilled, GetCurrentGameDay());
        }

        private void HandleCropWashed(string cropName, int count)
        {
            _facts?.AddFact(NarrativeFactKey.DirtyCropsWashedCount, count);
            if (!string.IsNullOrEmpty(cropName) && cropName.IndexOf("Taro", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                _facts?.AddFact(NarrativeFactKey.WashedCount_Taro, count);
                int washed = _facts != null ? _facts.GetFact(NarrativeFactKey.WashedCount_Taro) : 0;
                ServiceLocator.Resolve<INarrativeObjectiveService>()?.UpdateObjectiveProgress("OBJ_D11_WASH_TARO", washed);
            }
            EvaluateTrigger(StoryTriggerType.CropWashedInSink, GetCurrentGameDay());
        }

        private void HandleInteriorStateChanged(bool isInside)
        {
            _facts?.SetFact(NarrativeFactKey.PlayerInHouseSafeZone, isInside ? 1 : 0);
            if (isInside)
            {
                FlushPendingModalBeats();
            }
        }

        private void HandleWeaponUpgradesChanged(int level, bool sweetPotato, bool taro, bool corn)
        {
            _facts?.SetFact(NarrativeFactKey.WeaponBaseLevel, level);
            _facts?.SetFact(NarrativeFactKey.WeaponUpgradeTier_Speed, sweetPotato ? 1 : 0);
            _facts?.SetFact(NarrativeFactKey.WeaponUpgradeTier_Power, taro ? 1 : 0);
            _facts?.SetFact(NarrativeFactKey.WeaponUpgradeTier_Ballistic, corn ? 1 : 0);
            var objSvc = ServiceLocator.Resolve<INarrativeObjectiveService>();
            if (level >= 2) objSvc?.CompleteStoryObjective("OBJ_D4_WORKBENCH_UPGRADE");
            else if (level > 0) objSvc?.UpdateObjectiveProgress("OBJ_D4_WORKBENCH_UPGRADE", level);
            EvaluateTrigger(StoryTriggerType.WeaponUpgradedAtBench, GetCurrentGameDay());
        }

        private void HandleWeaponProgressChanged(int weaponLevel, int specializationPath, int specNodeLevel)
        {
            _facts?.SetFact(NarrativeFactKey.WeaponBaseLevel, weaponLevel);
            _facts?.SetFact(NarrativeFactKey.ActiveSpecPath, specializationPath);
            _facts?.SetFact(NarrativeFactKey.ActiveSpecNodeLevel, specNodeLevel);
            var objSvc = ServiceLocator.Resolve<INarrativeObjectiveService>();
            if (weaponLevel >= 2) objSvc?.CompleteStoryObjective("OBJ_D4_WORKBENCH_UPGRADE");
            else if (weaponLevel > 0) objSvc?.UpdateObjectiveProgress("OBJ_D4_WORKBENCH_UPGRADE", weaponLevel);
            EvaluateTrigger(StoryTriggerType.WeaponUpgradedAtBench, GetCurrentGameDay());
        }

        private void HandleWaveStarted(int day, int waveIndex)
        {
            if (NightBrawlManager.Instance != null)
            {
                _facts?.SetFact(NarrativeFactKey.ActiveCombatThreatCount, NightBrawlManager.Instance.ActiveEnemiesCount);
            }
            EvaluateTrigger(StoryTriggerType.WaveStart, day, waveIndex);
        }

        private void HandleAllWavesCleared(int day)
        {
            _facts?.SetFact(NarrativeFactKey.ActiveCombatThreatCount, 0);

            bool shouldPlayDay100Epilogue = _pendingDay100EpilogueCutscene ||
                (day >= 100 && _facts != null &&
                 _facts.GetFact(NarrativeFactKey.TheRangerSlayed) > 0 &&
                 _facts.GetFact(NarrativeFactKey.Day100CutsceneCompleted) == 0);

            if (shouldPlayDay100Epilogue)
            {
                _pendingDay100EpilogueCutscene = false;
                ApplyAtmosphericEffects(day);
                if (Application.isPlaying &&
                    ServiceLocator.TryResolve<ICutsceneService>(out var cutscene) &&
                    cutscene != null)
                {
                    cutscene.PlayCutscene(CutsceneId.Day100RegulatorEpilogue, () =>
                    {
                        TriggerBeat("EPILOGUE_STATS");
                        FlushPendingModalBeats();
                    });
                    return;
                }

                _facts?.SetFact(NarrativeFactKey.Day100CutsceneCompleted, 1);
                TriggerBeat("EPILOGUE_STATS");
                FlushPendingModalBeats();
                return;
            }

            EvaluateTrigger(StoryTriggerType.WaveCleared, day);
            FlushPendingModalBeats();
        }

        private void HandleEnemySpawned(EnemyBase enemy)
        {
            if (enemy == null) return;
            _facts?.AddFact(NarrativeFactKey.ActiveCombatThreatCount, 1);

            if (enemy.isBoss || FeaturesCombat.Wave.WaveProgressionEngine.IsBossType(enemy.enemyType))
            {
                int currentDay = GetCurrentGameDay();
                int currentWave = NightBrawlManager.Instance != null ? NightBrawlManager.Instance.CurrentWave : 1;
                _pendingBossFocusPosition = enemy.transform.position;
                try
                {
                    EvaluateTrigger(StoryTriggerType.BossSpawn, currentDay, currentWave, enemy.enemyType);
                }
                finally
                {
                    _pendingBossFocusPosition = null;
                }
            }
        }

        private void HandleAnyEnemyDied(EnemyBase enemy)
        {
            if (enemy == null) return;
            _facts?.AddFact(NarrativeFactKey.ActiveCombatThreatCount, -1);
            if (_facts != null && _facts.GetFact(NarrativeFactKey.ActiveCombatThreatCount) < 0)
            {
                _facts.SetFact(NarrativeFactKey.ActiveCombatThreatCount, 0);
            }
            if (_facts != null && _facts.GetFact(NarrativeFactKey.ActiveCombatThreatCount) == 0)
            {
                FlushPendingModalBeats();
            }

            if (enemy.isBoss || FeaturesCombat.Wave.WaveProgressionEngine.IsBossType(enemy.enemyType))
            {
                int currentDay = GetCurrentGameDay();
                int currentWave = NightBrawlManager.Instance != null ? NightBrawlManager.Instance.CurrentWave : 1;
                EvaluateTrigger(StoryTriggerType.BossDeath, currentDay, currentWave, enemy.enemyType);

                var objService = ServiceLocator.Resolve<INarrativeObjectiveService>();
                if (enemy.enemyType == EnemyType.CyclopsTuberMaw)
                {
                    _facts?.ApplyMutation(new NarrativeFactMutation(NarrativeFactKey.TrophyUnlockedBitmask, FactMutationOp.BitwiseOr, 1));
                    objService?.CompleteStoryObjective("OBJ_D40_FIRST_GUARDIAN");
                }
                else if (enemy.enemyType == EnemyType.TaroColossus)
                {
                    _facts?.ApplyMutation(new NarrativeFactMutation(NarrativeFactKey.TrophyUnlockedBitmask, FactMutationOp.BitwiseOr, 2));
                    objService?.CompleteStoryObjective("OBJ_D70_TARO_COLOSSUS");
                }
                else if (BossNarrativeEvaluator.IsFinalEndingBossKill(currentDay, enemy.enemyType))
                {
                    _facts?.SetFact(NarrativeFactKey.TheRangerSlayed, 1);
                    _facts?.ApplyMutation(new NarrativeFactMutation(NarrativeFactKey.TrophyUnlockedBitmask, FactMutationOp.BitwiseOr, 4));
                    objService?.CompleteStoryObjective("OBJ_D100_HEARTROOT_REGULATOR");
                    _engine.MarkDay100EndingCompleted();
                    _pendingDay100EpilogueCutscene = true;
                    ApplyAtmosphericEffects(currentDay);
                }
            }
        }

        private void HandleBedSleep()
        {
            int currentDay = GetCurrentGameDay();
            EvaluateTrigger(StoryTriggerType.Sleep, currentDay);
        }

        private void HandleSoilTilled(FarmlandTile tile)
        {
            int currentDay = GetCurrentGameDay();
            EvaluateTrigger(StoryTriggerType.FirstTill, currentDay);
        }

        public void HandleCropPlanted(SeedItemData seed)
        {
            HandleCropPlanted(null, seed);
        }

        public void HandleCropPlanted(FarmlandTile tile, SeedItemData seed)
        {
            int currentDay = GetCurrentGameDay();

            if (tile != null)
            {
                UpdatePlantedCropCounts();
            }
            else if (_facts != null && seed != null)
            {
                string name = seed.itemName;
                if (!string.IsNullOrEmpty(name))
                {
                    if (name.IndexOf("SweetPotato", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        name.IndexOf("Sweet Potato", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        name.IndexOf("sweet_potato", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        _facts.SetFact(NarrativeFactKey.PlantedCount_SweetPotato, _facts.GetFact(NarrativeFactKey.PlantedCount_SweetPotato) + 1);
                    }
                    else if (name.IndexOf("Taro", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        _facts.SetFact(NarrativeFactKey.PlantedCount_Taro, _facts.GetFact(NarrativeFactKey.PlantedCount_Taro) + 1);
                    }
                    else if (name.IndexOf("Corn", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        _facts.SetFact(NarrativeFactKey.PlantedCount_Corn, _facts.GetFact(NarrativeFactKey.PlantedCount_Corn) + 1);
                    }
                }
            }
            else
            {
                UpdatePlantedCropCounts();
            }

            int sp = _facts != null ? _facts.GetFact(NarrativeFactKey.PlantedCount_SweetPotato) : 0;
            var objService = ServiceLocator.Resolve<INarrativeObjectiveService>();
            objService?.UpdateObjectiveProgress("OBJ_D1_FIRST_STEPS", sp);

            EvaluateTrigger(StoryTriggerType.FirstPlant, currentDay);
        }

        private void HandleCropHarvested(FarmlandTile tile, ItemData crop, int count)
        {
            int currentDay = GetCurrentGameDay();
            UpdatePlantedCropCounts();
            EvaluateTrigger(StoryTriggerType.FirstHarvest, currentDay);
        }

        private void UpdatePlantedCropCounts()
        {
            if (_facts == null) return;

            int sp = 0, taro = 0, corn = 0;

            if (FarmingManager.Instance != null && FarmingManager.Instance.FarmTiles != null && FarmingManager.Instance.FarmTiles.Count > 0)
            {
                var tiles = FarmingManager.Instance.FarmTiles;
                for (int i = 0; i < tiles.Count; i++)
                {
                    var t = tiles[i];
                    if (t == null || t.PlantedSeed == null) continue;
                    string name = t.PlantedSeed.itemName;
                    if (string.IsNullOrEmpty(name)) continue;

                    if (name.IndexOf("SweetPotato", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        name.IndexOf("Sweet Potato", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        name.IndexOf("sweet_potato", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        sp++;
                    }
                    else if (name.IndexOf("Taro", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        taro++;
                    }
                    else if (name.IndexOf("Corn", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        corn++;
                    }
                }
            }
            else
            {
                var tiles = FindObjectsByType<FarmlandTile>(FindObjectsSortMode.None);
                if (tiles != null)
                {
                    for (int i = 0; i < tiles.Length; i++)
                    {
                        var t = tiles[i];
                        if (t == null || t.PlantedSeed == null) continue;
                        string name = t.PlantedSeed.itemName;
                        if (string.IsNullOrEmpty(name)) continue;

                        if (name.IndexOf("SweetPotato", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            name.IndexOf("Sweet Potato", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            name.IndexOf("sweet_potato", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            sp++;
                        }
                        else if (name.IndexOf("Taro", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            taro++;
                        }
                        else if (name.IndexOf("Corn", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            corn++;
                        }
                    }
                }
            }

            _facts.SetFact(NarrativeFactKey.PlantedCount_SweetPotato, sp);
            _facts.SetFact(NarrativeFactKey.PlantedCount_Taro, taro);
            _facts.SetFact(NarrativeFactKey.PlantedCount_Corn, corn);
        }

        #endregion

        #region Trigger Evaluation & Delivery

        /// <summary>
        /// Evaluates candidates using the Salience-Based QBN Matcher on INarrativeFactBoard.
        /// </summary>
        public void EvaluateTrigger(StoryTriggerType triggerType, int day, int wave = 0, EnemyType? bossType = null)
        {
            InitializeContent();
            _facts?.SetFact(NarrativeFactKey.CurrentDay, day);

            var candidates = StoryDatabase.GetBeatsForTrigger(triggerType);
            if (candidates == null || candidates.Count == 0)
            {
                candidates = storyBeats;
            }

            var winningBeat = _engine.EvaluateTrigger(triggerType, _facts, candidates, day, wave, bossType);
            if (winningBeat != null)
            {
                SyncMilestoneObjectiveOnBeat(winningBeat.beatId);
                DeliverStoryBeat(winningBeat);
            }
        }

        private static void SyncMilestoneObjectiveOnBeat(string beatId)
        {
            if (string.IsNullOrEmpty(beatId)) return;
            var objService = ServiceLocator.Resolve<INarrativeObjectiveService>();
            if (objService == null) return;

            string targetObjectiveId = beatId switch
            {
                "D10_ARC1_MILESTONE" => "OBJ_D10_THE_RETURN",
                "D20_ARC2_MILESTONE" => "OBJ_D20_CORRUPTED_SOIL",
                "D50_HEARTROOT_DISCOVERY" => "OBJ_D50_THE_UNDERGROUND",
                "D60_REGULATOR_TRUTH" => "OBJ_D60_BROKEN_REGULATOR",
                "D80_CORRUPTION_PEAK" => "OBJ_D80_DEEPENING_CORRUPTION",
                "D90_FINAL_PREP_MILESTONE" => "OBJ_D90_FINAL_PREPARATION",
                _ => null
            };

            if (!string.IsNullOrEmpty(targetObjectiveId))
            {
                objService.CompleteStoryObjective(targetObjectiveId);
            }
        }

        private void DeliverStoryBeat(StoryBeatData beat)
        {
            if (beat == null) return;

            if (beat.triggerType == StoryTriggerType.Dawn && IsNightPhase())
            {
                Debug.Log($"[StorylineManager] Suppressed Dawn story beat '{beat.beatId}' during Night phase.");
                return;
            }

            _engine.RecordBeatTriggered(beat.beatId);
            if (beat.unlocksJournalEntry && beat.journalEntry != null)
            {
                _engine.UnlockJournal(beat.journalEntry.entryId);
            }

            // Gating Invariant 1: Day/Night Environmental Transition & Cutscene Gating
            // When DayTransitionUI is actively playing its cinematic day/night transition,
            // or when an in-engine/timeline cutscene is active, all story deliveries (modal and non-modal)
            // must be safely deferred to avoid visual clipping, text overlapping, and player input locking contention.
            bool isTransitioning = DayTransitionUI.Instance != null && DayTransitionUI.Instance.IsPlayingTransition;
            bool isCutscene = IsCutsceneActive();
            if (isTransitioning || isCutscene)
            {
                // Invariant: If a cutscene is already running or intro cutscene completed,
                // do not enqueue redundant timeline cutscene beats into the modal queue.
                if (beat.deliveryType == StoryDeliveryType.TimelineCutscene)
                {
                    Debug.LogWarning($"[StorylineManager] Suppressed redundant cutscene beat '{beat.beatId}' while another cutscene or transition is active.");
                    return;
                }

                if (isTransitioning && DayTransitionUI.Instance != null)
                {
                    DayTransitionUI.Instance.OnTransitionCompleted -= HandleDayTransitionCompleted;
                    DayTransitionUI.Instance.OnTransitionCompleted += HandleDayTransitionCompleted;
                }
                if (isCutscene)
                {
                    SubscribeCutsceneEnded();
                }

                bool isNonModalItem = beat.IsNonBlockingDelivery;

                if (isNonModalItem)
                {
                    _pendingNonModalBeats.Enqueue(beat);
                    Debug.Log($"[StorylineManager] ⏳ Gating Invariant: Deferred non-modal story beat '{beat.beatId}' ({beat.title}) until transition/cutscene finishes.");
                }
                else
                {
                    _engine.EnqueuePendingModalBeat(beat);
                    Debug.Log($"[StorylineManager] ⏳ Gating Invariant: Deferred modal story beat '{beat.beatId}' ({beat.title}) until transition/cutscene finishes.");
                }
                return;
            }

            // Non-modal channel (0.0s input lock, completely uninhibited movement)
            if (beat.IsNonBlockingDelivery)
            {
                DispatchToUI(beat);
                return;
            }

            // Modal channel: enforce Hard Safety Invariant (exempt BossIntro so climax bosses always pan & announce immediately)
            int threats = _facts != null ? _facts.GetFact(NarrativeFactKey.ActiveCombatThreatCount) : 0;

            if (threats > 0 && beat.deliveryType != StoryDeliveryType.BossIntro)
            {
                _engine.EnqueuePendingModalBeat(beat);
                Debug.Log($"[StorylineManager] 🛡️ Hard Safety Invariant: Deferred modal beat '{beat.beatId}' to safe zone queue (Threats: {threats}).");

                var ui = StorylineUI.Instance;
                if (ui == null) ui = FindFirstObjectByType<StorylineUI>(FindObjectsInactive.Include);
                if (ui != null)
                {
                    ui.ShowBanner("Archival Log Discovered", "New dossier recovered. Read safely after combat.", 3.5f);
                }
                return;
            }

            // Safe state: deliver immediately
            DispatchToUI(beat);
        }

        /// <summary>
        /// Returns true if any cinematic cutscene (Opening or Night 1) is currently playing.
        /// Used by Storyline and Narrative subsystems to defer modal/dialogue presentations until the cutscene ends.
        /// </summary>
        public bool IsCutsceneActive()
        {
            if (ServiceLocator.TryResolve<ICutsceneService>(out var cutscene) && cutscene != null && cutscene.IsCutscenePlaying)
            {
                return true;
            }
            if (OpeningCutsceneController.HasInstance && OpeningCutsceneController.Instance.IsCutscenePlaying)
            {
                return true;
            }
            if (Night1CutsceneController.HasInstance && Night1CutsceneController.Instance.IsCutscenePlaying)
            {
                return true;
            }
            return false;
        }

        private void SubscribeCutsceneEnded()
        {
            if (ServiceLocator.TryResolve<ICutsceneService>(out var cutsceneService) && cutsceneService != null)
            {
                cutsceneService.OnCutsceneEnded -= HandleCutsceneEnded;
                cutsceneService.OnCutsceneEnded += HandleCutsceneEnded;
            }
            if (Night1CutsceneController.HasInstance && Night1CutsceneController.Instance != null)
            {
                Night1CutsceneController.Instance.OnCutsceneEnded -= HandleCutsceneEnded;
                Night1CutsceneController.Instance.OnCutsceneEnded += HandleCutsceneEnded;
            }
            if (OpeningCutsceneController.HasInstance && OpeningCutsceneController.Instance != null)
            {
                OpeningCutsceneController.Instance.OnCutsceneEnded -= HandleCutsceneEnded;
                OpeningCutsceneController.Instance.OnCutsceneEnded += HandleCutsceneEnded;
            }
        }

        private void UnsubscribeCutsceneEnded()
        {
            if (ServiceLocator.TryResolve<ICutsceneService>(out var cutsceneService) && cutsceneService != null)
            {
                cutsceneService.OnCutsceneEnded -= HandleCutsceneEnded;
            }
            if (Night1CutsceneController.HasInstance && Night1CutsceneController.Instance != null)
            {
                Night1CutsceneController.Instance.OnCutsceneEnded -= HandleCutsceneEnded;
            }
            if (OpeningCutsceneController.HasInstance && OpeningCutsceneController.Instance != null)
            {
                OpeningCutsceneController.Instance.OnCutsceneEnded -= HandleCutsceneEnded;
            }
        }

        private void HandleCutsceneEnded()
        {
            // 1. Flush non-modal beats deferred during cutscene
            while (_pendingNonModalBeats.Count > 0)
            {
                var nonModalBeat = _pendingNonModalBeats.Dequeue();
                if (nonModalBeat != null)
                {
                    DispatchToUI(nonModalBeat);
                }
            }

            // 2. Evaluate Dawn beat ONLY on Day 1+ during daytime when narrative facts indicate cutscene completed
            int currentDay = GetCurrentGameDay();
            if (currentDay >= 1 && !IsNightPhase() && !HasTriggered("D1_MANIFEST_FOUND") && _facts != null && _facts.GetFact(NarrativeFactKey.IntroCutsceneCompleted) == 1)
            {
                EvaluateTrigger(StoryTriggerType.Dawn, currentDay);
            }

            // 3. Flush pending modal beats if combat state is safe and no cutscene is active
            int threats = _facts != null ? _facts.GetFact(NarrativeFactKey.ActiveCombatThreatCount) : 0;
            if (threats == 0 && !IsCutsceneActive())
            {
                FlushPendingModalBeats();
            }
        }

        public void FlushPendingModalBeats()
        {
            // Cannot flush if environmental transition is currently running
            if (DayTransitionUI.HasInstance && DayTransitionUI.Instance != null && DayTransitionUI.Instance.IsPlayingTransition)
            {
                return;
            }

            if (IsCutsceneActive() || FarmBeware.Core.Runtime.GameSessionState.IsPendingNewGameIntroCutscene)
            {
                return;
            }

            if (IsBlockingDialogueActive)
            {
                return;
            }

            int threats = _facts != null ? _facts.GetFact(NarrativeFactKey.ActiveCombatThreatCount) : 0;

            // Cannot flush if still in combat
            if (threats > 0) return;

            int currentDay = GetCurrentGameDay();

            while (_engine.HasPendingModalBeats)
            {
                var nextBeat = _engine.PeekPendingModalBeat();
                if (nextBeat != null && nextBeat.triggerDay > 0 && currentDay < nextBeat.triggerDay)
                {
                    break;
                }

                var beat = _engine.DequeuePendingModalBeat();
                if (beat != null)
                {
                    if (beat.triggerType == StoryTriggerType.Dawn && IsNightPhase())
                    {
                        Debug.Log($"[StorylineManager] Discarded stale Dawn beat '{beat.beatId}' because it is now Night.");
                        continue;
                    }
                    DispatchToUI(beat);
                    break; // Deliver one modal window at a time to prevent modal stacking collisions
                }
            }
        }

        private void HandleDayTransitionCompleted()
        {
            int currentDay = GetCurrentGameDay();
            bool isNightTransition = IsNightPhase() || (DayTransitionUI.Instance != null && DayTransitionUI.Instance.LastPlayedPhase == TimeManager.DayPhase.Night);
            bool isNight1Pending = isNightTransition && currentDay == 1 && (_facts == null || _facts.GetFact(NarrativeFactKey.Night1CutsceneCompleted) == 0);

            // 1. Flush non-modal beats deferred during environmental transition (if no cutscene running or pending)
            if (!IsCutsceneActive() && !isNight1Pending)
            {
                while (_pendingNonModalBeats.Count > 0)
                {
                    var nonModalBeat = _pendingNonModalBeats.Dequeue();
                    if (nonModalBeat != null)
                    {
                        DispatchToUI(nonModalBeat);
                    }
                }
            }

            // 2. Flush pending modal beats if combat state is safe, no cutscene is active, and Night 1 cutscene is not pending
            int threats = _facts != null ? _facts.GetFact(NarrativeFactKey.ActiveCombatThreatCount) : 0;
            if (threats == 0 && !IsCutsceneActive() && !isNight1Pending)
            {
                FlushPendingModalBeats();
            }
        }

        private void DispatchToUI(StoryBeatData beat)
        {
            Debug.Log($"[StorylineManager] 🎭 Delivering Story Beat: '{beat.beatId}' ({beat.title}) - Delivery: {beat.deliveryType}");

            if (beat.deliveryType == StoryDeliveryType.TimelineCutscene)
            {
                int currentDay = GetCurrentGameDay();
                int introFact = _facts != null ? _facts.GetFact(NarrativeFactKey.IntroCutsceneCompleted) : 0;
                if (currentDay >= 1 || introFact == 1)
                {
                    Debug.Log($"[StorylineManager] TimelineCutscene '{beat.beatId}' suppressed on Day {currentDay} (IntroCutsceneCompleted={introFact}).");
                    return;
                }

                var cutscene = ServiceLocator.Resolve<ICutsceneService>();
                if (cutscene != null)
                {
                    cutscene.PlayOpeningCutscene();
                    return;
                }
                var cutsceneMb = FindFirstObjectByType<FeaturesStoryline.Cutscenes.OpeningCutsceneController>(FindObjectsInactive.Include);
                if (cutsceneMb != null)
                {
                    if (!cutsceneMb.gameObject.activeInHierarchy) cutsceneMb.gameObject.SetActive(true);
                    cutsceneMb.PlayOpeningCutscene();
                    return;
                }
            }

            Vector3? bossFocusPos = _pendingBossFocusPosition;

            Action chainedBeatComplete = () =>
            {
                if (!_isSyncingAfterSaveLoad && _engine != null && _engine.HasPendingModalBeats)
                {
                    FlushPendingModalBeats();
                }
            };

            OnBeatDispatched?.Invoke(beat.beatId);

            if (beat.deliveryType == StoryDeliveryType.BossIntro)
            {
                var bossIntro = BossIntroSequence.Instance;
                if (bossIntro == null)
                {
                    bossIntro = FindFirstObjectByType<BossIntroSequence>(FindObjectsInactive.Include);
                }
                if (bossIntro != null)
                {
                    if (!bossIntro.gameObject.activeInHierarchy) bossIntro.gameObject.SetActive(true);
                    bossIntro.PlayBossIntro(
                        beat.title,
                        beat.speakerName,
                        beat.FormatNarrativeText(_facts),
                        focusWorldPosition: bossFocusPos,
                        duration: 1.5f,
                        onComplete: chainedBeatComplete
                    );
                    return;
                }
            }

            var targetUI = StorylineUI.Instance;
            if (targetUI == null)
            {
                targetUI = FindFirstObjectByType<StorylineUI>(FindObjectsInactive.Include);
            }

            if (targetUI != null)
            {
                if (!targetUI.gameObject.activeInHierarchy) targetUI.gameObject.SetActive(true);
                targetUI.enabled = true;
                targetUI.DisplayBeat(beat, chainedBeatComplete);
            }
            else
            {
                var canvas = GameObject.Find("UI_Canvas");
                var uiGO = new GameObject("StorylineUI", typeof(StorylineUI));
                if (canvas != null)
                {
                    uiGO.transform.SetParent(canvas.transform, false);
                }
                if (!Application.isPlaying)
                {
                    uiGO.hideFlags = HideFlags.DontSave;
                }
                var ui = uiGO.GetComponent<StorylineUI>();
                ui.DisplayBeat(beat, chainedBeatComplete);
            }
        }

        /// <summary>
        /// Applies Arc 10 endgame crimson corruption atmosphere (Days 91-100).
        /// </summary>
        public void ApplyEndgameAtmosphere()
        {
            ApplyAtmosphericEffects(100);
        }

        /// <summary>
        /// Backwards-compatible alias forwarding to endgame crimson corruption atmosphere.
        /// </summary>
        public void ApplyDay5Atmosphere()
        {
            ApplyAtmosphericEffects(91);
        }

        private void ApplyAtmosphericEffects(int day)
        {
            if (!overrideDay5Atmosphere) return;

            if (day >= 91 && !_engine.HasCompletedDay100Ending)
            {
                _pendingBaselineAtmosphereCapture = false;
                if (!_baselineAtmosphereCached)
                {
                    CacheBaselineAtmosphere();
                }

                RenderSettings.ambientLight = day5AmbientColor;
                _isAtmosphereOverridden = true;
                Debug.Log("[StorylineManager] Applied Arc 10 (Days 91-100) Crimson Horizon atmosphere.");
            }
            else if (_isAtmosphereOverridden)
            {
                RestoreAtmosphere();
            }
        }

        private bool IsNightPhase()
        {
            if (ServiceLocator.TryResolve<ITimeService>(out var timeService) && timeService != null)
            {
                return timeService.IsNight || timeService.CurrentPhase == DayPhase.Night;
            }
            if (DayNightTimeManager.Instance != null)
            {
                return DayNightTimeManager.Instance.IsNight;
            }
            if (TimeManager.Instance != null)
            {
                return TimeManager.Instance.currentPhase == TimeManager.DayPhase.Night;
            }
            if (_facts != null)
            {
                return _facts.GetFact(NarrativeFactKey.CurrentDayPhase) == (int)EnvironmentPhase.Night;
            }
            return false;
        }

        private int GetCurrentGameDay()
        {
            if (ServiceLocator.TryResolve<ITimeService>(out var timeService) && timeService != null)
                return timeService.CurrentDay;
            if (DayNightTimeManager.Instance != null)
                return DayNightTimeManager.Instance.CurrentDay;
            if (TimeManager.Instance != null)
                return TimeManager.Instance.currentDay;
            if (_facts != null)
            {
                int factDay = _facts.GetFact(NarrativeFactKey.CurrentDay);
                if (factDay > 0 || _hasExplicitDaySync) return factDay;
            }
            return _engine.CurrentChapter;
        }

        #endregion

        #region IStorylineService Implementation

        public bool HasTriggered(string beatId) => _engine.HasTriggered(beatId);

        public bool HasJournalEntry(string entryId) => _engine.HasJournalEntry(entryId);

        public void MarkJournalRead(string entryId) => _engine.MarkJournalRead(entryId);

        public bool TriggerBeat(string beatId)
        {
            InitializeContent();
            for (int i = 0; i < storyBeats.Count; i++)
            {
                var beat = storyBeats[i];
                if (beat != null && string.Equals(beat.beatId, beatId, StringComparison.OrdinalIgnoreCase))
                {
                    if (_facts != null && beat.mutations != null && beat.mutations.Length > 0)
                    {
                        for (int m = 0; m < beat.mutations.Length; m++)
                        {
                            _facts.ApplyMutation(beat.mutations[m]);
                        }
                    }
                    DeliverStoryBeat(beat);
                    return true;
                }
            }

            return _engine.RecordBeatTriggered(beatId);
        }

        public bool RecordBeatTriggered(string beatId)
        {
            if (_engine == null) return false;
            return _engine.RecordBeatTriggered(beatId);
        }

        public void ShowJournal()
        {
            var jUI = JournalUI.Instance;
            if (jUI == null)
            {
                jUI = FindFirstObjectByType<JournalUI>(FindObjectsInactive.Include);
            }

            if (jUI != null)
            {
                if (!jUI.gameObject.activeInHierarchy) jUI.gameObject.SetActive(true);
                jUI.OpenJournal();
            }
            else
            {
                var canvas = GameObject.Find("UI_Canvas");
                var jGO = new GameObject("JournalUI", typeof(JournalUI));
                if (canvas != null)
                {
                    jGO.transform.SetParent(canvas.transform, false);
                }
                var j = jGO.GetComponent<JournalUI>();
                j.OpenJournal();
            }
        }

        private static JournalUI ResolveJournalUI()
        {
            var jUI = JournalUI.Instance;
            if (jUI == null) jUI = FindFirstObjectByType<JournalUI>(FindObjectsInactive.Include);
            return jUI;
        }

        public void HideJournal()
        {
            var jUI = ResolveJournalUI();
            if (jUI != null)
            {
                jUI.CloseJournal();
            }
        }

        public void RestoreState(int chapter, IEnumerable<string> beats, IEnumerable<string> journals, bool isComplete)
        {
            RestoreState(chapter, beats, journals, isComplete, null, null, null, null, null, isComplete);
        }

        public void RestoreState(
            int chapter,
            IEnumerable<string> beats,
            IEnumerable<string> journals,
            bool isComplete,
            int[] rawFacts,
            IList<string> lastPlayedKeys,
            IList<int> lastPlayedDays)
        {
            RestoreState(chapter, beats, journals, isComplete, rawFacts, lastPlayedKeys, lastPlayedDays, null, null, isComplete);
        }

        public void RestoreState(
            int chapter,
            IEnumerable<string> beats,
            IEnumerable<string> journals,
            bool isComplete,
            int[] rawFacts,
            IList<string> lastPlayedKeys,
            IList<int> lastPlayedDays,
            IList<string> pendingModalBeatIds)
        {
            RestoreState(chapter, beats, journals, isComplete, rawFacts, lastPlayedKeys, lastPlayedDays, pendingModalBeatIds, null, isComplete);
        }

        public void RestoreState(
            int chapter,
            IEnumerable<string> beats,
            IEnumerable<string> journals,
            bool isComplete,
            int[] rawFacts,
            IList<string> lastPlayedKeys,
            IList<int> lastPlayedDays,
            IList<string> pendingModalBeatIds,
            IEnumerable<string> readJournals,
            bool hasCompletedDay100Ending)
        {
            InitializeContent();
            var payload = new StorylineSavePayload(
                chapter,
                beats,
                journals,
                isComplete,
                rawFacts,
                null,
                pendingModalBeatIds,
                readJournals,
                hasCompletedDay100Ending);
            if (lastPlayedKeys != null && lastPlayedDays != null)
            {
                payload.lastPlayedBeatKeys = new List<string>(lastPlayedKeys);
                payload.lastPlayedDays = new List<int>(lastPlayedDays);
            }
            _engine.RestoreState(payload, _facts, storyBeats);

            var jUI = ResolveJournalUI();
            if (jUI != null)
            {
                jUI.SetEntries(journalEntries, _engine.UnlockedJournalIds);
            }
        }

        public void SyncAfterSaveLoad(int currentDay, int activeCombatThreats)
        {
            InitializeContent();
            SyncDayProgress(currentDay);

            int sanitizedThreats = Mathf.Max(0, activeCombatThreats);
            if (_facts != null)
            {
                _facts.SetFact(NarrativeFactKey.ActiveCombatThreatCount, sanitizedThreats);
                _facts.SetFact(NarrativeFactKey.CurrentDayPhase, IsNightPhase() ? (int)EnvironmentPhase.Night : (int)EnvironmentPhase.Dawn);
            }

            _pendingNonModalBeats.Clear();
            _isSyncingAfterSaveLoad = true;
            try
            {
                if (StorylineUI.HasInstance && StorylineUI.Instance != null)
                {
                    StorylineUI.Instance.DismissDialogue();
                    StorylineUI.Instance.DismissOverlay();
                }
            }
            finally
            {
                _isSyncingAfterSaveLoad = false;
            }

            ApplyAtmosphericEffects(currentDay);

            var jUI = ResolveJournalUI();
            if (jUI != null)
            {
                jUI.SetEntries(journalEntries, _engine.UnlockedJournalIds);
            }

            if (sanitizedThreats == 0 && _engine.HasPendingModalBeats)
            {
                FlushPendingModalBeats();
            }
        }

        public void ExportCooldowns(out List<string> keys, out List<int> days)
        {
            var payload = _engine.CreateSavePayload(_facts);
            keys = new List<string>(payload.lastPlayedBeatKeys);
            days = new List<int>(payload.lastPlayedDays);
        }

        public void ExportPendingModals(out List<string> pendingBeats)
        {
            var payload = _engine.CreateSavePayload(_facts);
            pendingBeats = new List<string>(payload.pendingModalBeatIds);
        }

        public void RegisterStoryBeat(StoryBeatData beat)
        {
            if (beat == null || storyBeats.Contains(beat)) return;
            storyBeats.Add(beat);
            StoryDatabase.BakeTriggerBuckets(storyBeats);
        }

        public void RegisterJournalEntry(JournalEntryData entry)
        {
            if (entry == null || journalEntries.Contains(entry)) return;
            journalEntries.Add(entry);
        }

        /// <summary>
        /// Resets the engine, narrative facts, and journal for fresh test or session state.
        /// </summary>
        public void ResetStorylineSession()
        {
            _hasExplicitDaySync = false;
            _isSyncingAfterSaveLoad = false;
            _engine?.Reset();
            _facts?.ResetFacts();
            _facts?.SetFact(NarrativeFactKey.CurrentDay, 1);
            _facts?.SetFact(NarrativeFactKey.CurrentDayPhase, 0);
            _pendingDay100EpilogueCutscene = false;
            _pendingBossFocusPosition = null;
            var jUI = ResolveJournalUI();
            if (jUI != null)
            {
                jUI.SetEntries(journalEntries, _engine != null ? _engine.UnlockedJournalIds : null);
            }
        }

        #endregion
    }
}
