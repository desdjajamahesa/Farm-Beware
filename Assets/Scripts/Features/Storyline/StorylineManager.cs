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
    /// Thin MonoBehaviour Adapter bridging Unity engine events to pure C# Storyline collaborators
    /// (StorylineCoordinatorCore, StorylineEngine, StoryObjectiveCatalog).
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
        private StorylineCoordinatorCore _coordinator;
        private StorylineEngine _wiredEngine;
        private readonly List<DailyObjectiveSpec> _dailyObjectiveBuffer = new List<DailyObjectiveSpec>(8);
        private INarrativeFactBoard _facts;
        private bool _isInitialized = false;
        private bool _pendingDay100EpilogueCutscene = false;
        private Vector3? _pendingBossFocusPosition = null;
        private bool _isSyncingAfterSaveLoad = false;
        private bool _hasExplicitDaySync = false;

        // Cached DIP service / MonoBehaviour references (invalidated automatically when destroyed & cleared on teardown)
        private CachedServiceRef<IDayNightClockEvents> _dayNightEventsRef;
        private CachedServiceRef<IDayNightClockReader> _dayNightClockRef;
        private CachedServiceRef<TimeManager> _timeManagerRef;
        private CachedServiceRef<NightBrawlManager> _nightBrawlRef;
        private CachedServiceRef<DayTransitionUI> _dayTransitionUIRef;
        private CachedServiceRef<StorylineUI> _storylineUIRef;
        private CachedServiceRef<JournalUI> _journalUIRef;
        private CachedServiceRef<OpeningCutsceneController> _openingCutsceneRef;
        private CachedServiceRef<Night1CutsceneController> _night1CutsceneRef;
        private CachedServiceRef<FarmingManager> _farmingManagerRef;
        private CachedServiceRef<Features.Time.Atmosphere.LightingAndAtmosphereDirector> _atmosphereDirectorRef;
        private CachedServiceRef<BossIntroSequence> _bossIntroRef;

        private StorylineCoordinatorCore Coordinator => _coordinator ?? (_coordinator = new StorylineCoordinatorCore(_engine));

        /// <summary>Raised when a story beat is actually dispatched to UI or BossIntro presentation.</summary>
        public event Action<string> OnBeatDispatched;

        // IStorylineService implementation
        public int CurrentChapter => Coordinator.CurrentChapter;
        public bool IsStoryComplete => Coordinator.IsStoryComplete;
        public bool HasCompletedDay100Ending => Coordinator.HasCompletedDay100Ending;
        public int UnlockedJournalCount => Coordinator.UnlockedJournalCount;
        public int UnreadJournalCount => Coordinator.UnreadJournalCount;
        public bool HasUnreadJournals => Coordinator.HasUnreadJournals;
        public bool IsJournalOpen
        {
            get
            {
                var jUI = ResolveJournalUI(includeFindFallback: false);
                return jUI != null && jUI.IsOpen;
            }
        }
        public bool IsBlockingDialogueActive
        {
            get
            {
                var ui = ResolveStorylineUI(checkHasInstance: true);
                return ui != null &&
                       (ui.CurrentDisplayState == StorylineUI.DialogueDisplayState.ModalTyping ||
                        ui.CurrentDisplayState == StorylineUI.DialogueDisplayState.ModalWaitingContinue ||
                        ui.CurrentDisplayState == StorylineUI.DialogueDisplayState.ModalWaitingChoice);
            }
        }
        public bool IsDreamPlaying
        {
            get
            {
                var ui = ResolveStorylineUI(checkHasInstance: true);
                return ui != null && ui.IsDreamPlaying;
            }
        }

        public string GetMerchantGreeting(int day, int arcChapter, bool isBossDay, bool isPostEnding)
        {
            return MerchantDialogueCatalog.ResolveGreeting(day, arcChapter, isBossDay, isPostEnding);
        }
        public IReadOnlyCollection<string> TriggeredBeatIds => Coordinator.TriggeredBeatIds;
        public IReadOnlyCollection<string> UnlockedJournalIds => Coordinator.UnlockedJournalIds;
        public IReadOnlyCollection<string> ReadJournalIds => Coordinator.ReadJournalIds;
        public int PendingNonModalBeatsCount => Coordinator.PendingNonModalBeatsCount;

        public IReadOnlyList<StoryBeatData> AllStoryBeats => storyBeats;
        public IReadOnlyList<JournalEntryData> AllJournalEntries => journalEntries;
        public StorylineEngine Engine => _engine;
        public INarrativeFactBoard FactBoard => _facts;

        public event Action<string> OnStoryBeatTriggered;
        public event Action<string> OnJournalEntryUnlocked;
        public event Action<int> OnUnreadJournalCountChanged;
        public event Action<int> OnChapterChanged;
        public event Action OnStoryCompleted;

        #region DIP Resolvers

        private IDayNightClockEvents ResolveDayNightEvents() =>
            ServiceLocator.TryResolve<IDayNightClockEvents>(out var svc) && svc != null
                ? svc
                : _dayNightEventsRef.ResolveOrFallback(() => DayNightTimeManager.Instance);

        private IDayNightClockReader ResolveDayNightClock() =>
            ServiceLocator.TryResolve<IDayNightClockReader>(out var svc) && svc != null
                ? svc
                : _dayNightClockRef.ResolveOrFallback(() => ResolveDayNightEvents() as IDayNightClockReader);

        private TimeManager ResolveTimeManager() =>
            _timeManagerRef.ResolveOrFallback(() => TimeManager.Instance);

        private NightBrawlManager ResolveNightBrawl() =>
            _nightBrawlRef.ResolveOrFallback(() => NightBrawlManager.Instance);

        private DayTransitionUI ResolveDayTransitionUI(bool checkHasInstance = false) =>
            checkHasInstance && !DayTransitionUI.HasInstance
                ? null
                : _dayTransitionUIRef.ResolveOrFallback(() => DayTransitionUI.Instance);

        private StorylineUI ResolveStorylineUI(bool checkHasInstance = true) =>
            checkHasInstance && !StorylineUI.HasInstance
                ? null
                : _storylineUIRef.ResolveOrFallback(() => StorylineUI.Instance);

        private JournalUI ResolveJournalUI(bool includeFindFallback = true)
        {
            var resolved = _journalUIRef.ResolveOrFallback(() => JournalUI.Instance);
            if (resolved == null && includeFindFallback)
            {
                resolved = FindFirstObjectByType<JournalUI>(FindObjectsInactive.Include);
                if (resolved != null) _journalUIRef.Set(resolved);
            }
            return resolved;
        }

        private OpeningCutsceneController ResolveOpeningCutscene() =>
            OpeningCutsceneController.HasInstance
                ? _openingCutsceneRef.ResolveOrFallback(() => OpeningCutsceneController.Instance)
                : null;

        private Night1CutsceneController ResolveNight1Cutscene() =>
            Night1CutsceneController.HasInstance
                ? _night1CutsceneRef.ResolveOrFallback(() => Night1CutsceneController.Instance)
                : null;

        private FarmingManager ResolveFarmingManager()
        {
            if (ServiceLocator.TryResolve<IFarmingService>(out var svc) && svc is FarmingManager fm && fm != null)
            {
                _farmingManagerRef.Set(fm);
                return fm;
            }
            return _farmingManagerRef.ResolveOrFallback(() => FarmingManager.Instance);
        }

        private Features.Time.Atmosphere.LightingAndAtmosphereDirector ResolveAtmosphereDirector() =>
            _atmosphereDirectorRef.ResolveOrFallback(
                () => Features.Time.Atmosphere.LightingAndAtmosphereDirector.Instance);

        private BossIntroSequence ResolveBossIntroSequence() =>
            _bossIntroRef.ResolveOrFallback(() => BossIntroSequence.Instance);

        private void ClearCachedServices()
        {
            _dayNightEventsRef.Clear();
            _dayNightClockRef.Clear();
            _timeManagerRef.Clear();
            _nightBrawlRef.Clear();
            _dayTransitionUIRef.Clear();
            _storylineUIRef.Clear();
            _journalUIRef.Clear();
            _openingCutsceneRef.Clear();
            _night1CutsceneRef.Clear();
            _farmingManagerRef.Clear();
            _atmosphereDirectorRef.Clear();
            _bossIntroRef.Clear();
        }

        #endregion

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

            var director = ResolveAtmosphereDirector();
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

            _coordinator = new StorylineCoordinatorCore(_engine);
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
                ClearCachedServices();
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
                ClearCachedServices();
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
            ClearCachedServices();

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
                                              GameSessionState.IsPendingNewGameIntroCutscene ||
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
            if (currentDay >= 91 && !Coordinator.HasCompletedDay100Ending)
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
            Coordinator.ResetSession(_facts, resetFacts: true);
            _pendingDay100EpilogueCutscene = false;
            _pendingBossFocusPosition = null;
            RestoreAtmosphere();
            _isAtmosphereOverridden = false;
            Debug.Log("[StorylineManager] Narrative state and FactBoard fully reset for fresh session.");
        }

        private void InitializeContent()
        {
            if (_isInitialized) return;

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

            var clockEvents = ResolveDayNightEvents();
            if (clockEvents != null)
            {
                clockEvents.OnTimePhaseChanged += HandleTimePhaseChanged;
                clockEvents.OnDayChanged += HandleDayChanged;
                clockEvents.OnDuskWarning += HandleDuskWarning;
            }

            EnemyBase.OnAnyEnemyDied += HandleAnyEnemyDied;

            var nightBrawl = ResolveNightBrawl();
            if (nightBrawl != null && nightBrawl.WaveEngine != null)
            {
                nightBrawl.WaveEngine.OnWaveStarted += HandleWaveStarted;
                nightBrawl.WaveEngine.OnAllWavesCleared += HandleAllWavesCleared;
            }
            if (nightBrawl != null)
            {
                nightBrawl.OnEnemySpawned += HandleEnemySpawned;
            }

            FeaturesInteraction.BedInteractable.OnBedSleepExecuted += HandleBedSleep;
            FarmlandTile.OnAnySoilTilled += HandleSoilTilled;
            FarmlandTile.OnAnyCropPlanted += HandleCropPlanted;
            FarmlandTile.OnAnyCropHarvested += HandleCropHarvested;
            WaterWellInteractable.OnWaterWellRefilled += HandleWellWaterRefilled;
            NarrativeTelemetry.OnCropWashed += HandleCropWashed;
            NarrativeTelemetry.OnPlayerSafeZoneChanged += HandleInteriorStateChanged;
            NarrativeTelemetry.OnWeaponUpgraded += HandleWeaponUpgradesChanged;
            NarrativeTelemetry.OnWeaponProgressChanged += HandleWeaponProgressChanged;
            NarrativeTelemetryHooks.OnMerchantOpened += HandleMerchantOpened;
            NarrativeTelemetryHooks.OnTrophyInspected += HandleTrophyInspected;
            NarrativeTelemetryHooks.OnCookingCompleted += HandleCookingCompleted;
            NarrativeTelemetryHooks.OnCropWithered += HandleCropWithered;

            var dayTransition = ResolveDayTransitionUI(checkHasInstance: false);
            if (dayTransition != null)
            {
                dayTransition.OnTransitionCompleted -= HandleDayTransitionCompleted;
                dayTransition.OnTransitionCompleted += HandleDayTransitionCompleted;
            }

            SubscribeCutsceneEnded();
        }

        private void UnsubscribeFromGameEvents()
        {
            var clockEvents = ResolveDayNightEvents();
            if (clockEvents != null)
            {
                clockEvents.OnTimePhaseChanged -= HandleTimePhaseChanged;
                clockEvents.OnDayChanged -= HandleDayChanged;
                clockEvents.OnDuskWarning -= HandleDuskWarning;
            }

            EnemyBase.OnAnyEnemyDied -= HandleAnyEnemyDied;

            var nightBrawl = ResolveNightBrawl();
            if (nightBrawl != null && nightBrawl.WaveEngine != null)
            {
                nightBrawl.WaveEngine.OnWaveStarted -= HandleWaveStarted;
                nightBrawl.WaveEngine.OnAllWavesCleared -= HandleAllWavesCleared;
            }
            if (nightBrawl != null)
            {
                nightBrawl.OnEnemySpawned -= HandleEnemySpawned;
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

            var dayTransition = ResolveDayTransitionUI(checkHasInstance: true);
            if (dayTransition != null)
            {
                dayTransition.OnTransitionCompleted -= HandleDayTransitionCompleted;
            }

            UnsubscribeCutsceneEnded();
        }

        #region Event Handlers

        private void HandleDuskWarning()
        {
            EvaluateTrigger(StoryTriggerType.DuskApproaching, GetCurrentGameDay());
        }

        private void HandleTimePhaseChanged(EnvironmentPhase phase)
        {
            int currentDay = GetCurrentGameDay();
            _facts?.SetFact(NarrativeFactKey.CurrentDay, currentDay);
            _facts?.SetFact(NarrativeFactKey.CurrentDayPhase, (int)phase);

            if (phase == EnvironmentPhase.Dawn)
            {
                if (!IsCutsceneActive() && !GameSessionState.IsPendingNewGameIntroCutscene)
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
            Coordinator.SetChapter(chapter);
        }

        /// <summary>
        /// Synchronizes both the exact game day fact and the 10-day Greenhollow story arc chapter (1-10).
        /// </summary>
        public void SyncDayProgress(int day)
        {
            int sanitizedDay = Mathf.Max(0, day);
            _hasExplicitDaySync = true;
            _facts?.SetFact(NarrativeFactKey.CurrentDay, sanitizedDay);
            Coordinator.SyncChapterForDay(sanitizedDay);
        }

        private void HandleDayChanged(int newDay)
        {
            SyncDayProgress(newDay);
            ApplyAtmosphericEffects(newDay);
            AssignDailyStoryObjectives(newDay);

            if (newDay >= 1 && !IsCutsceneActive() && !GameSessionState.IsPendingNewGameIntroCutscene)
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
                if (threats == 0 && Coordinator.HasPendingModalBeats)
                {
                    FlushPendingModalBeats();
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

            StoryObjectiveCatalog.CollectObjectivesForDay(day, _dailyObjectiveBuffer);
            for (int i = 0; i < _dailyObjectiveBuffer.Count; i++)
            {
                DailyObjectiveSpec spec = _dailyObjectiveBuffer[i];
                if (spec.RefreshPlantedCropCounts)
                {
                    UpdatePlantedCropCounts();
                }

                objService.AssignStoryObjective(
                    spec.ObjectiveId,
                    NarrativeObjectiveCategory.MainStory,
                    spec.Title,
                    spec.Description,
                    spec.TargetCount,
                    spec.FactKey);

                if (_facts == null || !spec.SyncFactProgress)
                {
                    continue;
                }

                int factVal = _facts.GetFact(spec.FactKey);
                if (spec.UseBitmaskCheck)
                {
                    if ((factVal & spec.CompletionBitmask) != 0)
                    {
                        objService.CompleteStoryObjective(spec.ObjectiveId);
                    }
                    continue;
                }

                if (spec.CompleteWhenTargetReached && factVal >= spec.TargetCount)
                {
                    objService.CompleteStoryObjective(spec.ObjectiveId);
                }
                else if (factVal > 0)
                {
                    objService.UpdateObjectiveProgress(spec.ObjectiveId, factVal);
                }
            }
        }

        private void HandleMerchantOpened()
        {
            EvaluateTrigger(StoryTriggerType.MerchantOpen, GetCurrentGameDay());
        }

        private void HandleTrophyInspected()
        {
            EvaluateTrigger(StoryTriggerType.TrophyInspected, GetCurrentGameDay());
        }

        private void HandleCookingCompleted()
        {
            if (_facts == null) return;
            int meals = _facts.GetFact(NarrativeFactKey.MealsCookedCount);
            var objSvc = ServiceLocator.Resolve<INarrativeObjectiveService>();
            if (objSvc != null) objSvc.UpdateObjectiveProgress("OBJ_D35_SIEGE_COOKING", meals);
        }

        private void HandleCropWithered()
        {
            _facts?.AddFact(NarrativeFactKey.DeadCropsCount, 1);
            var objSvc = ServiceLocator.Resolve<INarrativeObjectiveService>();
            if (objSvc != null) objSvc.ReportProgress(NarrativeFactKey.DeadCropsCount, 1);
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
            if (StoryObjectiveCatalog.ClassifyCropName(cropName) == StoryCropKind.Taro)
            {
                _facts?.AddFact(NarrativeFactKey.WashedCount_Taro, count);
                int washed = _facts != null ? _facts.GetFact(NarrativeFactKey.WashedCount_Taro) : 0;
                var objSvc = ServiceLocator.Resolve<INarrativeObjectiveService>();
                if (objSvc != null) objSvc.UpdateObjectiveProgress("OBJ_D11_WASH_TARO", washed);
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

        private void SyncWeaponUpgradeObjective(int weaponLevel)
        {
            var objSvc = ServiceLocator.Resolve<INarrativeObjectiveService>();
            if (objSvc == null) return;
            if (weaponLevel >= 2) objSvc.CompleteStoryObjective("OBJ_D4_WORKBENCH_UPGRADE");
            else if (weaponLevel > 0) objSvc.UpdateObjectiveProgress("OBJ_D4_WORKBENCH_UPGRADE", weaponLevel);
        }

        private void HandleWeaponUpgradesChanged(int level, bool sweetPotato, bool taro, bool corn)
        {
            _facts?.SetFact(NarrativeFactKey.WeaponBaseLevel, level);
            _facts?.SetFact(NarrativeFactKey.WeaponUpgradeTier_Speed, sweetPotato ? 1 : 0);
            _facts?.SetFact(NarrativeFactKey.WeaponUpgradeTier_Power, taro ? 1 : 0);
            _facts?.SetFact(NarrativeFactKey.WeaponUpgradeTier_Ballistic, corn ? 1 : 0);
            SyncWeaponUpgradeObjective(level);
            EvaluateTrigger(StoryTriggerType.WeaponUpgradedAtBench, GetCurrentGameDay());
        }

        private void HandleWeaponProgressChanged(int weaponLevel, int specializationPath, int specNodeLevel)
        {
            _facts?.SetFact(NarrativeFactKey.WeaponBaseLevel, weaponLevel);
            _facts?.SetFact(NarrativeFactKey.ActiveSpecPath, specializationPath);
            _facts?.SetFact(NarrativeFactKey.ActiveSpecNodeLevel, specNodeLevel);
            SyncWeaponUpgradeObjective(weaponLevel);
            EvaluateTrigger(StoryTriggerType.WeaponUpgradedAtBench, GetCurrentGameDay());
        }

        private void HandleWaveStarted(int day, int waveIndex)
        {
            var nightBrawl = ResolveNightBrawl();
            if (nightBrawl != null)
            {
                _facts?.SetFact(NarrativeFactKey.ActiveCombatThreatCount, nightBrawl.ActiveEnemiesCount);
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
                var nightBrawl = ResolveNightBrawl();
                int currentWave = nightBrawl != null ? nightBrawl.CurrentWave : 1;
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
                var nightBrawl = ResolveNightBrawl();
                int currentWave = nightBrawl != null ? nightBrawl.CurrentWave : 1;
                EvaluateTrigger(StoryTriggerType.BossDeath, currentDay, currentWave, enemy.enemyType);

                BossKillDirective directive = StoryObjectiveCatalog.ResolveBossKill(currentDay, enemy.enemyType);
                if (!directive.Matched) return;

                var objService = ServiceLocator.Resolve<INarrativeObjectiveService>();
                if (directive.IsFinalEndingKill)
                {
                    _facts?.SetFact(NarrativeFactKey.TheRangerSlayed, 1);
                }

                _facts?.ApplyMutation(new NarrativeFactMutation(NarrativeFactKey.TrophyUnlockedBitmask, FactMutationOp.BitwiseOr, directive.TrophyBit));
                if (objService != null && !string.IsNullOrEmpty(directive.ObjectiveId))
                {
                    objService.CompleteStoryObjective(directive.ObjectiveId);
                }

                if (directive.IsFinalEndingKill)
                {
                    Coordinator.MarkDay100EndingCompleted();
                    _pendingDay100EpilogueCutscene = true;
                    ApplyAtmosphericEffects(currentDay);
                }
            }
        }

        private void HandleBedSleep()
        {
            EvaluateTrigger(StoryTriggerType.Sleep, GetCurrentGameDay());
        }

        private void HandleSoilTilled(FarmlandTile tile)
        {
            EvaluateTrigger(StoryTriggerType.FirstTill, GetCurrentGameDay());
        }

        public void HandleCropPlanted(SeedItemData seed)
        {
            HandleCropPlanted(null, seed);
        }

        public void HandleCropPlanted(FarmlandTile tile, SeedItemData seed)
        {
            int currentDay = GetCurrentGameDay();

            if (tile == null && _facts != null && seed != null)
            {
                StoryCropKind kind = StoryObjectiveCatalog.ClassifyCropName(seed.itemName);
                if (kind == StoryCropKind.SweetPotato)
                {
                    _facts.SetFact(NarrativeFactKey.PlantedCount_SweetPotato, _facts.GetFact(NarrativeFactKey.PlantedCount_SweetPotato) + 1);
                }
                else if (kind == StoryCropKind.Taro)
                {
                    _facts.SetFact(NarrativeFactKey.PlantedCount_Taro, _facts.GetFact(NarrativeFactKey.PlantedCount_Taro) + 1);
                }
                else if (kind == StoryCropKind.Corn)
                {
                    _facts.SetFact(NarrativeFactKey.PlantedCount_Corn, _facts.GetFact(NarrativeFactKey.PlantedCount_Corn) + 1);
                }
            }
            else
            {
                UpdatePlantedCropCounts();
            }

            int sp = _facts != null ? _facts.GetFact(NarrativeFactKey.PlantedCount_SweetPotato) : 0;
            var objService = ServiceLocator.Resolve<INarrativeObjectiveService>();
            if (objService != null) objService.UpdateObjectiveProgress("OBJ_D1_FIRST_STEPS", sp);

            EvaluateTrigger(StoryTriggerType.FirstPlant, currentDay);
        }

        private void HandleCropHarvested(FarmlandTile tile, ItemData crop, int count)
        {
            UpdatePlantedCropCounts();
            EvaluateTrigger(StoryTriggerType.FirstHarvest, GetCurrentGameDay());
        }

        private static void CountCropTile(FarmlandTile tile, ref int sp, ref int taro, ref int corn)
        {
            if (tile == null || tile.PlantedSeed == null) return;
            StoryCropKind kind = StoryObjectiveCatalog.ClassifyCropName(tile.PlantedSeed.itemName);
            if (kind == StoryCropKind.SweetPotato) sp++;
            else if (kind == StoryCropKind.Taro) taro++;
            else if (kind == StoryCropKind.Corn) corn++;
        }

        private void UpdatePlantedCropCounts()
        {
            if (_facts == null) return;

            int sp = 0, taro = 0, corn = 0;
            var farming = ResolveFarmingManager();
            if (farming != null && farming.FarmTiles != null && farming.FarmTiles.Count > 0)
            {
                var tiles = farming.FarmTiles;
                for (int i = 0; i < tiles.Count; i++)
                {
                    CountCropTile(tiles[i], ref sp, ref taro, ref corn);
                }
            }
            else
            {
                var tiles = FindObjectsByType<FarmlandTile>(FindObjectsSortMode.None);
                if (tiles != null)
                {
                    for (int i = 0; i < tiles.Length; i++)
                    {
                        CountCropTile(tiles[i], ref sp, ref taro, ref corn);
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
            if (!StoryObjectiveCatalog.TryGetMilestoneObjective(beatId, out string targetObjectiveId)) return;
            var objService = ServiceLocator.Resolve<INarrativeObjectiveService>();
            if (objService != null)
            {
                objService.CompleteStoryObjective(targetObjectiveId);
            }
        }

        private void DeliverStoryBeat(StoryBeatData beat)
        {
            if (beat == null) return;

            bool isNight = IsNightPhase();
            if (beat.triggerType == StoryTriggerType.Dawn && isNight)
            {
                Debug.Log($"[StorylineManager] Suppressed Dawn story beat '{beat.beatId}' during Night phase.");
                return;
            }

            Coordinator.RecordBeatTriggered(beat.beatId);
            if (beat.unlocksJournalEntry && beat.journalEntry != null)
            {
                Coordinator.UnlockJournal(beat.journalEntry.entryId);
            }

            var dayTransition = ResolveDayTransitionUI(checkHasInstance: false);
            bool isTransitioning = dayTransition != null && dayTransition.IsPlayingTransition;
            bool isCutscene = IsCutsceneActive();
            int threats = _facts != null ? _facts.GetFact(NarrativeFactKey.ActiveCombatThreatCount) : 0;

            BeatDeliveryAction action = StorylineCoordinatorCore.EvaluateDeliveryAction(
                beat,
                isNight,
                isTransitioning || isCutscene,
                threats);

            if (action == BeatDeliveryAction.Suppress)
            {
                Debug.LogWarning($"[StorylineManager] Suppressed redundant cutscene beat '{beat.beatId}' while another cutscene or transition is active.");
                return;
            }

            if (action == BeatDeliveryAction.DeferDuringBlock)
            {
                if (isTransitioning && dayTransition != null)
                {
                    dayTransition.OnTransitionCompleted -= HandleDayTransitionCompleted;
                    dayTransition.OnTransitionCompleted += HandleDayTransitionCompleted;
                }
                if (isCutscene)
                {
                    SubscribeCutsceneEnded();
                }

                Coordinator.EnqueueDeferredBeat(beat);
                string channelLabel = beat.IsNonBlockingDelivery ? "non-modal" : "modal";
                Debug.Log($"[StorylineManager] Gating Invariant: Deferred {channelLabel} story beat '{beat.beatId}' ({beat.title}) until transition/cutscene finishes.");
                return;
            }

            if (action == BeatDeliveryAction.DeferCombatModal)
            {
                Coordinator.EnqueueDeferredBeat(beat);
                Debug.Log($"[StorylineManager] Hard Safety Invariant: Deferred modal beat '{beat.beatId}' to safe zone queue (Threats: {threats}).");

                var ui = ResolveStorylineUI(checkHasInstance: false);
                if (ui == null) ui = FindFirstObjectByType<StorylineUI>(FindObjectsInactive.Include);
                if (ui != null)
                {
                    ui.ShowBanner("Archival Log Discovered", "New dossier recovered. Read safely after combat.", 3.5f);
                }
                return;
            }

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
            var opening = ResolveOpeningCutscene();
            if (opening != null && opening.IsCutscenePlaying)
            {
                return true;
            }
            var night1 = ResolveNight1Cutscene();
            if (night1 != null && night1.IsCutscenePlaying)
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
            var night1 = ResolveNight1Cutscene();
            if (night1 != null)
            {
                night1.OnCutsceneEnded -= HandleCutsceneEnded;
                night1.OnCutsceneEnded += HandleCutsceneEnded;
            }
            var opening = ResolveOpeningCutscene();
            if (opening != null)
            {
                opening.OnCutsceneEnded -= HandleCutsceneEnded;
                opening.OnCutsceneEnded += HandleCutsceneEnded;
            }
        }

        private void UnsubscribeCutsceneEnded()
        {
            if (ServiceLocator.TryResolve<ICutsceneService>(out var cutsceneService) && cutsceneService != null)
            {
                cutsceneService.OnCutsceneEnded -= HandleCutsceneEnded;
            }
            var night1 = ResolveNight1Cutscene();
            if (night1 != null)
            {
                night1.OnCutsceneEnded -= HandleCutsceneEnded;
            }
            var opening = ResolveOpeningCutscene();
            if (opening != null)
            {
                opening.OnCutsceneEnded -= HandleCutsceneEnded;
            }
        }

        private void FlushDeferredNonModalBeats()
        {
            while (Coordinator.PendingNonModalBeatsCount > 0)
            {
                var nonModalBeat = Coordinator.DequeuePendingNonModalBeat();
                if (nonModalBeat != null)
                {
                    DispatchToUI(nonModalBeat);
                }
            }
        }

        private void HandleCutsceneEnded()
        {
            FlushDeferredNonModalBeats();

            int currentDay = GetCurrentGameDay();
            if (currentDay == 0 && !IsCutsceneActive() && !HasTriggered("D0_GATE_ARRIVAL") && _facts != null && _facts.GetFact(NarrativeFactKey.IntroCutsceneCompleted) == 1)
            {
                DispatchDay0GateArrivalMonologue();
            }
            else if (currentDay >= 1 && !IsNightPhase() && !HasTriggered("D1_MANIFEST_FOUND") && _facts != null && _facts.GetFact(NarrativeFactKey.IntroCutsceneCompleted) == 1)
            {
                EvaluateTrigger(StoryTriggerType.Dawn, currentDay);
            }

            int threats = _facts != null ? _facts.GetFact(NarrativeFactKey.ActiveCombatThreatCount) : 0;
            if (threats == 0 && !IsCutsceneActive())
            {
                FlushPendingModalBeats();
            }
        }

        public void FlushPendingModalBeats()
        {
            var dayTransition = ResolveDayTransitionUI(checkHasInstance: true);
            if (dayTransition != null && dayTransition.IsPlayingTransition)
            {
                return;
            }

            if (IsCutsceneActive() || GameSessionState.IsPendingNewGameIntroCutscene)
            {
                return;
            }

            if (IsBlockingDialogueActive)
            {
                return;
            }

            int threats = _facts != null ? _facts.GetFact(NarrativeFactKey.ActiveCombatThreatCount) : 0;
            if (threats > 0) return;

            int currentDay = GetCurrentGameDay();
            bool isNight = IsNightPhase();

            while (Coordinator.HasPendingModalBeats)
            {
                FlushModalResult step = Coordinator.TryStepFlushModalBeat(currentDay, isNight);
                if (step.DiscardedStaleBeat != null)
                {
                    Debug.Log($"[StorylineManager] Discarded stale Dawn beat '{step.DiscardedStaleBeat.beatId}' because it is now Night.");
                }
                if (step.BeatToDispatch != null)
                {
                    DispatchToUI(step.BeatToDispatch);
                }
                if (step.ShouldStop)
                {
                    break;
                }
            }
        }

        private void HandleDayTransitionCompleted()
        {
            int currentDay = GetCurrentGameDay();
            var dayTransition = ResolveDayTransitionUI(checkHasInstance: true);
            bool isNightTransition = IsNightPhase() || (dayTransition != null && dayTransition.LastPlayedPhase == TimeManager.DayPhase.Night);
            bool isNight1Pending = isNightTransition && currentDay == 1 && (_facts == null || _facts.GetFact(NarrativeFactKey.Night1CutsceneCompleted) == 0);

            if (!IsCutsceneActive() && !isNight1Pending)
            {
                FlushDeferredNonModalBeats();

                int threats = _facts != null ? _facts.GetFact(NarrativeFactKey.ActiveCombatThreatCount) : 0;
                if (threats == 0)
                {
                    FlushPendingModalBeats();
                }
            }
        }

        private void DispatchToUI(StoryBeatData beat)
        {
            Debug.Log($"[StorylineManager] Delivering Story Beat: '{beat.beatId}' ({beat.title}) - Delivery: {beat.deliveryType}");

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
                var cutsceneMb = FindFirstObjectByType<OpeningCutsceneController>(FindObjectsInactive.Include);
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
                if (!_isSyncingAfterSaveLoad && Coordinator.HasPendingModalBeats)
                {
                    FlushPendingModalBeats();
                }
            };

            OnBeatDispatched?.Invoke(beat.beatId);

            if (beat.deliveryType == StoryDeliveryType.BossIntro)
            {
                var bossIntro = ResolveBossIntroSequence();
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

            var ui = ResolveOrCreateStorylineUI(createIfMissing: true);
            if (ui != null) ui.DisplayBeat(beat, chainedBeatComplete);
        }

        private void DispatchDay0GateArrivalMonologue()
        {
            if (!Coordinator.RecordBeatTriggered("D0_GATE_ARRIVAL")) return;
            OnBeatDispatched?.Invoke("D0_GATE_ARRIVAL");
            var ui = ResolveOrCreateStorylineUI(createIfMissing: Application.isPlaying);
            if (ui != null) ui.ShowBanner("Outside Greenhollow Gate", OpeningNightDriveCatalog.ResolveDay0ArrivalMonologue(_facts), 5.5f);
        }

        private StorylineUI ResolveOrCreateStorylineUI(bool createIfMissing)
        {
            var ui = ResolveStorylineUI(checkHasInstance: false);
            if (ui == null) ui = FindFirstObjectByType<StorylineUI>(FindObjectsInactive.Include);
            if (ui != null)
            {
                if (!ui.gameObject.activeInHierarchy) ui.gameObject.SetActive(true);
                ui.enabled = true;
                return ui;
            }
            if (!createIfMissing) return null;
            var canvas = GameObject.Find("UI_Canvas");
            var uiGO = new GameObject("StorylineUI", typeof(StorylineUI));
            if (canvas != null) uiGO.transform.SetParent(canvas.transform, false);
            if (!Application.isPlaying) uiGO.hideFlags = HideFlags.DontSave;
            ui = uiGO.GetComponent<StorylineUI>();
            _storylineUIRef.Set(ui);
            return ui;
        }

        /// <summary>
        /// Applies Arc 10 endgame crimson corruption atmosphere (Days 91-100).
        /// </summary>
        public void ApplyEndgameAtmosphere() => ApplyAtmosphericEffects(100);

        /// <summary>
        /// Backwards-compatible alias forwarding to endgame crimson corruption atmosphere.
        /// </summary>
        public void ApplyDay5Atmosphere() => ApplyAtmosphericEffects(91);

        private void ApplyAtmosphericEffects(int day)
        {
            if (!overrideDay5Atmosphere) return;

            if (day >= 91 && !Coordinator.HasCompletedDay100Ending)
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
            var clockReader = ResolveDayNightClock();
            if (clockReader != null)
            {
                return clockReader.CurrentPhase == EnvironmentPhase.Night;
            }
            var legacyTime = ResolveTimeManager();
            if (legacyTime != null)
            {
                return legacyTime.currentPhase == TimeManager.DayPhase.Night;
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
            {
                return timeService.CurrentDay;
            }
            var clockReader = ResolveDayNightClock();
            if (clockReader != null)
            {
                return clockReader.CurrentDay;
            }
            var legacyTime = ResolveTimeManager();
            if (legacyTime != null)
            {
                return legacyTime.currentDay;
            }
            if (_facts != null)
            {
                int factDay = _facts.GetFact(NarrativeFactKey.CurrentDay);
                if (factDay > 0 || _hasExplicitDaySync) return factDay;
            }
            return Coordinator.CurrentChapter;
        }

        #endregion

        #region IStorylineService Implementation

        public bool HasTriggered(string beatId) => Coordinator.HasTriggered(beatId);

        public bool HasJournalEntry(string entryId) => Coordinator.HasJournalEntry(entryId);

        public void MarkJournalRead(string entryId) => Coordinator.MarkJournalRead(entryId);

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

            return Coordinator.RecordBeatTriggered(beatId);
        }

        public bool RecordBeatTriggered(string beatId) => Coordinator.RecordBeatTriggered(beatId);

        public void ShowJournal()
        {
            var jUI = ResolveJournalUI(includeFindFallback: true);
            if (jUI != null)
            {
                if (!jUI.gameObject.activeInHierarchy) jUI.gameObject.SetActive(true);
                jUI.OpenJournal();
                return;
            }

            var canvas = GameObject.Find("UI_Canvas");
            var jGO = new GameObject("JournalUI", typeof(JournalUI));
            if (canvas != null)
            {
                jGO.transform.SetParent(canvas.transform, false);
            }
            var j = jGO.GetComponent<JournalUI>();
            _journalUIRef.Set(j);
            j.OpenJournal();
        }

        public void HideJournal()
        {
            var jUI = ResolveJournalUI(includeFindFallback: true);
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
            Coordinator.RestoreFromPayload(payload, _facts, storyBeats);

            var jUI = ResolveJournalUI(includeFindFallback: true);
            if (jUI != null)
            {
                jUI.SetEntries(journalEntries, Coordinator.UnlockedJournalIds);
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

            Coordinator.ClearPendingNonModalBeats();
            _isSyncingAfterSaveLoad = true;
            try
            {
                var ui = ResolveStorylineUI(checkHasInstance: true);
                if (ui != null)
                {
                    ui.DismissDialogue();
                    ui.DismissOverlay();
                }
            }
            finally
            {
                _isSyncingAfterSaveLoad = false;
            }

            ApplyAtmosphericEffects(currentDay);

            var jUI = ResolveJournalUI(includeFindFallback: true);
            if (jUI != null)
            {
                jUI.SetEntries(journalEntries, Coordinator.UnlockedJournalIds);
            }

            if (sanitizedThreats == 0 && Coordinator.HasPendingModalBeats)
            {
                FlushPendingModalBeats();
            }
        }

        public void ExportCooldowns(out List<string> keys, out List<int> days)
        {
            Coordinator.ExportCooldowns(_facts, out keys, out days);
        }

        public void ExportPendingModals(out List<string> pendingBeats)
        {
            Coordinator.ExportPendingModals(_facts, out pendingBeats);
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
            Coordinator.ResetSession(_facts, resetFacts: true);
            _facts?.SetFact(NarrativeFactKey.CurrentDay, 1);
            _facts?.SetFact(NarrativeFactKey.CurrentDayPhase, 0);
            _pendingDay100EpilogueCutscene = false;
            _pendingBossFocusPosition = null;
            var jUI = ResolveJournalUI(includeFindFallback: true);
            if (jUI != null)
            {
                jUI.SetEntries(journalEntries, Coordinator.UnlockedJournalIds);
            }
        }

        #endregion
    }
}
