using System;
using FeaturesRendering.Lighting;
using UnityEngine;

namespace FeaturesTime
{
    /// <summary>
    /// Independent and decoupled 24-hour environmental time simulation manager.
    /// Adheres to Clean Architecture, SOLID (SRP & IoC), and Event-Driven OOP.
    ///
    /// IMPORTANT (Design Principle):
    /// This component purely manages time progression math and event emission.
    /// It NEVER modifies graphics parameters, URP, Directional Light,
    /// or RenderSettings inside Update(). All visual adjustments
    /// are handled in isolation by Observer/Listener components (Phase 2).
    /// </summary>
    [DisallowMultipleComponent]
    public class DayNightTimeManager : MonoBehaviour, IDayNightTimeService, FarmBeware.Core.Runtime.ITimeService, FarmBeware.Core.Runtime.IDuskStateProvider
    {
        public static event Action<int> OnAnyDayTransitioned;
        public static event Action OnAnyAutoSleepTriggered;
        #region Singleton (Awake-Safe Pattern §1.1)

        private static DayNightTimeManager _instance;
        private static bool _isApplicationQuitting = false;
        public static bool HasInstance => _instance != null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _instance = null;
            _isApplicationQuitting = false;
            OnAnyAutoSleepTriggered = null;
        }

        public static DayNightTimeManager Instance
        {
            get
            {
                if (!Application.isPlaying) _isApplicationQuitting = false;
                if (_isApplicationQuitting) return _instance;

                if (_instance == null)
                {
                    DayNightTimeManager[] found = FindObjectsByType<DayNightTimeManager>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                    if (found != null && found.Length > 0)
                    {
                        _instance = found[0];
                    }
                    else
                    {
                        var tm = FindFirstObjectByType<TimeManager>();
                        if (tm != null)
                        {
                            _instance = tm.gameObject.AddComponent<DayNightTimeManager>();
                        }
                    }
                    if (_instance != null)
                    {
                        FarmBeware.Core.Runtime.ServiceLocator.Register<FarmBeware.Core.Runtime.ITimeService>(_instance);
                        FarmBeware.Core.Runtime.ServiceLocator.Register<IDayNightTimeService>(_instance);
                    }
                }
                return _instance;
            }
            set
            {
                _instance = value;
                if (_instance != null)
                {
                    FarmBeware.Core.Runtime.ServiceLocator.Register<FarmBeware.Core.Runtime.ITimeService>(_instance);
                    FarmBeware.Core.Runtime.ServiceLocator.Register<IDayNightTimeService>(_instance);
                }
            }
        }

        #endregion

        #region Serialized Configuration

        [Header("1. Time Progression Settings")]
        [Tooltip("Total durasi dunia nyata (dalam detik) untuk fase siang (06:00 s/d 18:00). Default 1080 detik = 18 menit real.")]
        [SerializeField] private float daytimeDurationRealSeconds = 1080f;

        [Tooltip("Jika true, simulasi waktu berjalan secara realtime kontinu pada siang hari sesuai linimasa (18 menit real = 12 jam in-game).")]
        [SerializeField] private bool useContinuousTime = true;

        [Tooltip("Hari awal kalender saat game dimulai.")]
        [Min(1)]
        [SerializeField] private int initialDay = 1;

        [Tooltip("Apakah simulasi waktu otomatis berjalan saat Start().")]
        [SerializeField] private bool autoStart = true;

        [Header("2. Phase Thresholds (24h Clock)")]
        [Tooltip("Jam dimulainya Fajar (Dawn). Default: 5.0 (05:00).")]
        [Range(0f, 24f)]
        [SerializeField] private float dawnStartHour = 5.0f;

        [Tooltip("Jam dimulainya Siang (Day). Default: 6.0 (06:00).")]
        [Range(0f, 24f)]
        [SerializeField] private float dayStartHour = 6.0f;

        [Tooltip("Jam dimulainya Senja (Dusk / Dusk Bell). Default: 16.0 (16:00).")]
        [Range(0f, 24f)]
        [SerializeField] private float duskStartHour = 16.0f;

        [Tooltip("Jam dimulainya Malam / Auto-Sleep (Night). Default: 18.0 (18:00).")]
        [Range(0f, 24f)]
        [SerializeField] private float nightStartHour = 18.0f;

        [Header("3. Dusk Bell & Auto-Sleep Settings")]
        [Tooltip("Jam dibunyikannya lonceng senja (Dusk Bell). Default: 16.0 (16:00 in-game / menit real 15:00).")]
        [Range(0f, 24f)]
        [SerializeField] private float duskWarningHour = 16.0f;

        [Tooltip("Jika true, saat waktu siang mencapai jam 18:00 (18:00 menit real), sistem otomatis memicu tidur dan memulai Night Brawl.")]
        [SerializeField] private bool autoSleepAtNightfall = true;

        [Header("4. Integration Bridge")]
        [Tooltip("Jika true, menyinkronkan event fase dengan TimeManager legacy di project.")]
        [SerializeField] private bool syncWithLegacyTimeManager = true;

        [Header("5. Fast-Forward Debug Settings (Key '0': 8x Fast-Forward)")]
        [Tooltip("Pengali kecepatan waktu saat mode cepat 8x aktif (Shortcut: '0').")]
        [SerializeField] private float fastForwardMultiplier8x = 8.0f;

        [SerializeField] private float currentSpeedMultiplier = 1.0f;

        /// <summary>
        /// Flag indicating if legacy time manager synchronization is enabled.
        /// </summary>
        public bool SyncWithLegacyTimeManager => syncWithLegacyTimeManager;

        /// <summary>
        /// Daytime start hour (default 6.0f / 06:00).
        /// </summary>
        public float DayStartHour => dayStartHour;

        /// <summary>
        /// Whether time fast-forward mode (> 1.0x) is currently active.
        /// </summary>
        public bool IsFastForwardActive => currentSpeedMultiplier > 1.01f;

        /// <summary>
        /// Currently active time speed multiplier.
        /// </summary>
        public float FastForwardMultiplier => currentSpeedMultiplier;

        /// <summary>
        /// 8x fast-forward speed multiplier.
        /// </summary>
        public float Multiplier8x => fastForwardMultiplier8x;

        #endregion

        #region State Fields

        [Header("Runtime Debug View (Read-Only)")]
        [SerializeField] private float currentHour = 6.0f;
        [SerializeField] private int currentDay = 1;
        [SerializeField] private EnvironmentPhase currentPhase = EnvironmentPhase.Day;
        [SerializeField] private bool isPaused = false;
        [SerializeField] private float daytimeElapsedSeconds = 0f;
        [SerializeField] private bool duskWarningTriggered = false;
        [SerializeField] private bool autoSleepTriggered = false;

        public bool IsDuskWarningTriggered => duskWarningTriggered;
        public bool IsAutoSleepTriggered => autoSleepTriggered;

        private int lastEmittedHour = -1;
        private int lastEmittedMinute = -1;
        private EnvironmentPhase lastEmittedPhase = (EnvironmentPhase)(-1);
        private bool _suppressTimeManagerMirrorCallbacks = false;

        #endregion

        #region Events (IDayNightTimeService Implementation)

        public event Action<int> OnHourChanged;
        public event Action<int> OnMinuteChanged;
        public event Action<EnvironmentPhase> OnTimePhaseChanged;
        public event Action OnDuskWarning;
        public event Action OnAutoSleepTriggered;
        public event Action<int> OnDayChanged;
        public event Action<float> OnNormalizedTimeChanged;

        private Action<int, FarmBeware.Core.Runtime.DayPhase> _corePhaseChanged;
        event Action<int, FarmBeware.Core.Runtime.DayPhase> FarmBeware.Core.Runtime.ITimeService.OnPhaseChanged
        {
            add => _corePhaseChanged += value;
            remove => _corePhaseChanged -= value;
        }

        #endregion

        #region Public Properties

        public float CurrentHour => currentHour;
        public int CurrentHourInt => Mathf.FloorToInt(currentHour) % 24;
        public int CurrentMinuteInt => Mathf.FloorToInt((currentHour - Mathf.Floor(currentHour)) * 60f) % 60;
        public int CurrentDay => currentDay;
        public EnvironmentPhase CurrentPhase => currentPhase;
        public bool IsNight => currentPhase == EnvironmentPhase.Night;
        public float NormalizedTime => Mathf.Clamp01(currentHour / 24.0f);
        public bool IsPaused => isPaused;
        public bool UseContinuousTime
        {
            get => useContinuousTime;
            set => useContinuousTime = value;
        }
        public float DaytimeDurationRealSeconds => daytimeDurationRealSeconds;
        public float DaytimeElapsedSeconds => daytimeElapsedSeconds;
        public float DaytimeRemainingSeconds => Mathf.Max(0f, daytimeDurationRealSeconds - daytimeElapsedSeconds);

        float FarmBeware.Core.Runtime.ITimeService.TimeOfDay => currentHour;
        FarmBeware.Core.Runtime.DayPhase FarmBeware.Core.Runtime.ITimeService.CurrentPhase => (FarmBeware.Core.Runtime.DayPhase)currentPhase;
        bool FarmBeware.Core.Runtime.ITimeService.IsNight => currentPhase == EnvironmentPhase.Night;
        bool FarmBeware.Core.Runtime.ITimeService.IsNightEncounterCleared => TimeManager.Instance != null ? TimeManager.Instance.isNightEncounterCleared : true;
        bool FarmBeware.Core.Runtime.ITimeService.UseContinuousTime => useContinuousTime;

        void FarmBeware.Core.Runtime.ITimeService.StartNightPhase()
        {
            if (TimeManager.Instance != null)
                TimeManager.Instance.StartNightPhase();

            SetTime(nightStartHour);
        }

        void FarmBeware.Core.Runtime.ITimeService.AdvanceToNextDay()
        {
            AdvanceToNextDay();
        }

        #endregion

        #region Unity Lifecycle

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            _isApplicationQuitting = false;
            Instance = this;
            FarmBeware.Core.Runtime.ServiceLocator.Register<FarmBeware.Core.Runtime.ITimeService>(this);
            FarmBeware.Core.Runtime.ServiceLocator.Register<IDayNightTimeService>(this);

            // Enforce daytime continuous progression & day boundaries
            useContinuousTime = true;
            dayStartHour = 6.0f;
            nightStartHour = 18.0f;
            duskStartHour = 16.0f;
            duskWarningHour = 16.0f;

            daytimeDurationRealSeconds = 1080f;
            currentSpeedMultiplier = 1.0f;

            if (GetComponent<DayActivityTimelineManager>() == null)
            {
                gameObject.AddComponent<DayActivityTimelineManager>();
            }

            if (currentHour < 6.0f)
            {
                currentHour = dayStartHour;
            }

            if (FarmBeware.Core.Runtime.GameSessionState.IsPendingNewGameIntroCutscene)
            {
                initialDay = 0;
                currentDay = 0;
            }
            else
            {
                currentDay = initialDay;
            }
            isPaused = !autoStart;
            daytimeElapsedSeconds = EvaluateElapsedSecondsFromHour(currentHour, daytimeDurationRealSeconds);
            currentPhase = EvaluatePhase(currentHour);
        }

        private void Start()
        {
            if (TimeManager.Instance != null)
            {
                currentDay = TimeManager.Instance.currentDay;
                if (TimeManager.Instance.currentPhase == TimeManager.DayPhase.Night)
                {
                    SetTime(nightStartHour);
                }
                else
                {
                    // If currentHour is uninitialized, align to dayStartHour (06:00)
                    if (currentHour < 6.0f)
                    {
                        SetTime(dayStartHour);
                    }
                    else
                    {
                        SetTime(currentHour);
                    }
                }
            }
            else
            {
                SetTime(currentHour);
            }

            // Emit initial values to all registered listeners
            int hourInt = CurrentHourInt;
            int minuteInt = CurrentMinuteInt;

            lastEmittedHour = hourInt;
            lastEmittedMinute = minuteInt;
            lastEmittedPhase = currentPhase;

            OnHourChanged?.Invoke(hourInt);
            OnMinuteChanged?.Invoke(minuteInt);
            OnTimePhaseChanged?.Invoke(currentPhase);
            _corePhaseChanged?.Invoke(currentDay, (FarmBeware.Core.Runtime.DayPhase)currentPhase);
            OnDayChanged?.Invoke(currentDay);
            OnNormalizedTimeChanged?.Invoke(NormalizedTime);

            if (currentDay == 0)
            {
                isPaused = true;
                SetGameplayHUDState(false);
            }
        }

        private void OnEnable()
        {
            TimeManager.OnAnyPhaseChanged -= HandleTimeManagerPhaseChanged;
            TimeManager.OnAnyPhaseChanged += HandleTimeManagerPhaseChanged;
            TimeManager.OnAnyDayChanged -= HandleTimeManagerDayChanged;
            TimeManager.OnAnyDayChanged += HandleTimeManagerDayChanged;
        }

        private void OnDisable()
        {
            TimeManager.OnAnyPhaseChanged -= HandleTimeManagerPhaseChanged;
            TimeManager.OnAnyDayChanged -= HandleTimeManagerDayChanged;
        }

        private void HandleTimeManagerPhaseChanged(TimeManager.DayPhase phase)
        {
            if (_suppressTimeManagerMirrorCallbacks) return;

            if (phase == TimeManager.DayPhase.Night)
            {
                currentSpeedMultiplier = 1.0f;
                SetTime(nightStartHour);
            }
            else if (phase == TimeManager.DayPhase.Day)
            {
                daytimeElapsedSeconds = 0f;
                duskWarningTriggered = false;
                autoSleepTriggered = false;
                SetTime(dayStartHour);
            }
        }

        private void HandleTimeManagerDayChanged(int newDay)
        {
            if (_suppressTimeManagerMirrorCallbacks) return;

            currentDay = newDay;
            daytimeElapsedSeconds = 0f;
            duskWarningTriggered = false;
            autoSleepTriggered = false;
            OnDayChanged?.Invoke(currentDay);
            OnAnyDayTransitioned?.Invoke(currentDay);
        }

        private void Update()
        {
            if (Time.timeScale <= 0f || FarmBeware.Core.Runtime.UIModalHelper.IsSaveUIOpen || FarmBeware.Core.Runtime.UIModalHelper.IsSleepTransitionInProgress)
                return;

            if (FarmBeware.Core.Runtime.ServiceLocator.TryResolve<FarmBeware.Core.Runtime.ICutsceneService>(out var cutscene) &&
                cutscene != null &&
                (cutscene.IsCutscenePlaying || cutscene.IsBossFocusActive))
            {
                return;
            }

            bool isDay = (TimeManager.Instance == null || TimeManager.Instance.currentPhase == TimeManager.DayPhase.Day) && currentPhase != EnvironmentPhase.Night;

            // Shortcut keybinds:
            // '0' -> Toggle 8x Fast-Forward mode (18 minutes complete in 2.25 minutes) - Day Phase only
            if (UnityEngine.InputSystem.Keyboard.current != null)
            {
                var kb = UnityEngine.InputSystem.Keyboard.current;
                if (kb.digit0Key.wasPressedThisFrame || kb.numpad0Key.wasPressedThisFrame)
                {
                    if (currentDay == 0)
                    {
                        var floatingText = FarmBeware.Core.Runtime.ServiceLocator.Resolve<FarmBeware.Core.Runtime.IFloatingTextService>();
                        var player = FarmBeware.Core.Runtime.ServiceLocator.Resolve<FarmBeware.Core.Runtime.IPlayerContext>();
                        if (floatingText != null && player != null && player.Transform != null)
                        {
                            floatingText.SpawnText(player.Transform.position + Vector3.up * 1.5f, "Rest first. The harvest begins tomorrow.", new Color(1f, 0.8f, 0.4f));
                        }
                    }
                    else if (isDay)
                    {
                        ToggleSpeedMode(fastForwardMultiplier8x, "Fast-Forward Mode");
                    }
                    else
                    {
                        var floatingText = FarmBeware.Core.Runtime.ServiceLocator.Resolve<FarmBeware.Core.Runtime.IFloatingTextService>();
                        var player = FarmBeware.Core.Runtime.ServiceLocator.Resolve<FarmBeware.Core.Runtime.IPlayerContext>();
                        if (floatingText != null && player != null && player.Transform != null)
                        {
                            floatingText.SpawnText(player.Transform.position + Vector3.up * 1.5f, "Fast-forward is only available during the day!", new Color(1f, 0.45f, 0.45f));
                        }
                    }
                }
            }

            if (currentDay == 0 || !useContinuousTime || isPaused)
                return;

            if (isDay)
            {
                // Advance real daytime timer scaled by active speed multiplier
                float timeStep = Time.deltaTime * currentSpeedMultiplier;
                daytimeElapsedSeconds += timeStep;
                float targetHour = EvaluateDaytimeHour(daytimeElapsedSeconds, daytimeDurationRealSeconds);
                ApplyHourInternal(targetHour);

                // 1. Dusk Bell Trigger (16:00 in-game / 15:00 real minutes / 900s default)
                float duskTriggerSec = 900f * (daytimeDurationRealSeconds / 1080f);
                if (!duskWarningTriggered && (daytimeElapsedSeconds >= duskTriggerSec || currentHour >= duskWarningHour))
                {
                    TriggerDuskWarning();
                }

                // 2. Auto-Sleep Trigger (18:00 in-game / 18:00 real minutes / 1080s default)
                if (autoSleepAtNightfall && !autoSleepTriggered && (daytimeElapsedSeconds >= daytimeDurationRealSeconds || currentHour >= nightStartHour))
                {
                    TriggerAutoSleep();
                }
            }
        }

        /// <summary>
        /// Toggles time fast-forward mode (e.g., 8x Fast-Forward).
        /// </summary>
        public void ToggleSpeedMode(float targetMultiplier, string modeName)
        {
            if (currentPhase == EnvironmentPhase.Night || (TimeManager.Instance != null && TimeManager.Instance.currentPhase == TimeManager.DayPhase.Night))
            {
                currentSpeedMultiplier = 1.0f;
                return;
            }

            if (Mathf.Approximately(currentSpeedMultiplier, targetMultiplier))
            {
                // If the same mode is already active, revert back to normal 1x
                currentSpeedMultiplier = 1.0f;
            }
            else
            {
                currentSpeedMultiplier = targetMultiplier;
            }

            bool isActive = IsFastForwardActive;
            string msg = isActive
                ? $">> Time Speed: {currentSpeedMultiplier:0.##}x ({modeName})"
                : "> Time Speed: 1x (Normal 18-Minute Day)";
            Color col = isActive ? new Color(0.2f, 0.85f, 1f) : new Color(0.85f, 0.85f, 0.85f);

            var floatingText = FarmBeware.Core.Runtime.ServiceLocator.Resolve<FarmBeware.Core.Runtime.IFloatingTextService>();
            var player = FarmBeware.Core.Runtime.ServiceLocator.Resolve<FarmBeware.Core.Runtime.IPlayerContext>();
            if (floatingText != null && player != null && player.Transform != null)
            {
                floatingText.SpawnText(player.Transform.position + Vector3.up * 1.5f, msg, col);
            }

            Debug.Log($"[DayNightTimeManager] {msg}");
        }

        /// <summary>
        /// Toggles 8x time fast-forward mode (backward-compatible helper).
        /// </summary>
        public void ToggleFastForward()
        {
            ToggleSpeedMode(fastForwardMultiplier8x, "Fast-Forward Mode");
        }

        private void TriggerDuskWarning()
        {
            duskWarningTriggered = true;
            OnDuskWarning?.Invoke();

            // Floating text announcement above player
            var floatingText = FarmBeware.Core.Runtime.ServiceLocator.Resolve<FarmBeware.Core.Runtime.IFloatingTextService>();
            var player = FarmBeware.Core.Runtime.ServiceLocator.Resolve<FarmBeware.Core.Runtime.IPlayerContext>();
            if (floatingText != null && player != null && player.Transform != null)
            {
                floatingText.SpawnText(
                    player.Transform.position + Vector3.up * 1.5f,
                    "[Dusk Bell] 2 minutes until nightfall! Prepare for battle!",
                    new Color(1f, 0.70f, 0.25f));
            }

            Debug.Log($"[DayNightTimeManager] 🔔 Dusk Bell triggered at {CurrentHourInt:D2}:{CurrentMinuteInt:D2} (2 minutes left until nightfall)");
        }

        private void TriggerAutoSleep()
        {
            if (autoSleepTriggered || FarmBeware.Core.Runtime.UIModalHelper.IsSleepTransitionInProgress)
            {
                return;
            }

            currentSpeedMultiplier = 1.0f;
            autoSleepTriggered = true;

            Debug.Log("[DayNightTimeManager] 🌙 Auto-Sleep triggered at 18:00! Night begins.");

            // 1. Dismiss all active UI modals (Shop, Cooking, Inventory, etc.) and clear any lingering pause locks.
            var modalStack = FarmBeware.Core.Runtime.ServiceLocator.Resolve<FarmBeware.Core.Runtime.IModalStackService>();
            if (modalStack == null && FarmBeware.Core.Runtime.ModalStackManager.HasInstance)
            {
                modalStack = FarmBeware.Core.Runtime.ModalStackManager.Instance;
            }
            if (modalStack != null && modalStack.HasActiveModal)
            {
                modalStack.CloseAll();
            }
            FarmBeware.Core.Runtime.UIModalHelper.ClearAllPauseLocks();

            // 2. Notify decoupled subscribers (e.g., PlayerControl cancels active dodge/combat actions) before teleporting.
            OnAutoSleepTriggered?.Invoke();
            OnAnyAutoSleepTriggered?.Invoke();

            // Floating text alert
            var floatingText = FarmBeware.Core.Runtime.ServiceLocator.Resolve<FarmBeware.Core.Runtime.IFloatingTextService>();
            var player = FarmBeware.Core.Runtime.ServiceLocator.Resolve<FarmBeware.Core.Runtime.IPlayerContext>();
            if (floatingText != null && player != null && player.Transform != null)
            {
                floatingText.SpawnText(
                    player.Transform.position + Vector3.up * 1.5f,
                    "18:00 — Darkness falls! Night Brawl begins!",
                    new Color(1f, 0.45f, 0.45f));
            }

            // 3. Teleport player safely into the farmhouse kitchen per MVP design
            TeleportPlayerToKitchen();

            // 4. Transition to night phase
            if (TimeManager.Instance != null)
            {
                TimeManager.Instance.StartNightPhase();
            }
            else
            {
                SetTime(nightStartHour);
            }
        }

        /// <summary>
        /// Locates the appropriate indoor kitchen spawn position.
        /// </summary>
        public static Vector3 GetKitchenSpawnPosition()
        {
            var spawnInside = GameObject.Find("KitchenBackDoorSpawn_Inside");
            if (spawnInside != null) return spawnInside.transform.position;

            var zone = GameObject.Find("KitchenZone");
            if (zone != null) return zone.transform.position + Vector3.up * 0.05f;

            var fridge = GameObject.Find("Refrigerator") ?? GameObject.Find("Interactable_Refrigerator");
            if (fridge != null) return fridge.transform.position + fridge.transform.forward * 1.2f;

            var stove = GameObject.Find("KitchenStove") ?? GameObject.Find("Interactable_Stove");
            if (stove != null) return stove.transform.position + stove.transform.forward * 1.2f;

            return new Vector3(14.85f, 0.05f, 8.86f);
        }

        private void TeleportPlayerToKitchen()
        {
            var playerObj = GameObject.FindWithTag("Player") ?? GameObject.Find("Player");
            if (playerObj == null) return;

            Vector3 kitchenPos = GetKitchenSpawnPosition();

            var pc = playerObj.GetComponent<FarmBeware.Core.Runtime.IPlayerContext>();
            if (pc != null)
            {
                pc.StopMovement();
            }

            var charCtrl = playerObj.GetComponent<CharacterController>();
            if (charCtrl != null) charCtrl.enabled = false;

            var rb = playerObj.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.position = kitchenPos;
            }

            playerObj.transform.position = kitchenPos;
            if (charCtrl != null) charCtrl.enabled = true;

            Debug.Log($"[DayNightTimeManager] 🏠 Teleported player to farmhouse kitchen at {kitchenPos} upon 18:00 nightfall.");
        }

        private void OnApplicationQuit()
        {
            _isApplicationQuitting = true;
        }

        private void OnDestroy()
        {
            if (_instance == this)
            {
                if (ReferenceEquals(FarmBeware.Core.Runtime.ServiceLocator.Resolve<FarmBeware.Core.Runtime.ITimeService>(), this))
                {
                    FarmBeware.Core.Runtime.ServiceLocator.Unregister<FarmBeware.Core.Runtime.ITimeService>();
                }
                if (ReferenceEquals(FarmBeware.Core.Runtime.ServiceLocator.Resolve<IDayNightTimeService>(), this))
                {
                    FarmBeware.Core.Runtime.ServiceLocator.Unregister<IDayNightTimeService>();
                }
                _instance = null;
            }
        }

        #endregion

        #region Core Time Simulation Logic

        // Keyframe timeline table: Real Minutes (Seconds) vs In-Game 24h Clock
        // Aligned 100% with MVP Version Guideline V0.1 Section 2 (18 minutes = 1080 seconds):
        // 0s (0:00) -> 06:00
        // 60s (1:00) -> 06:40
        // 180s (3:00) -> 08:00
        // 360s (6:00) -> 10:00
        // 390s (6:30) -> 10:20
        // 450s (7:30) -> 11:00
        // 720s (12:00) -> 14:00
        // 750s (12:30) -> 14:20
        // 810s (13:30) -> 15:00
        // 900s (15:00) -> 16:00 (Dusk bell)
        // 930s (15:30) -> 16:20
        // 990s (16:30) -> 17:00
        // 1080s (18:00) -> 18:00 (Nightfall)
        private static readonly float[] TimelineRealSeconds = 
        { 
            0f, 60f, 180f, 360f, 390f, 450f, 720f, 750f, 810f, 900f, 930f, 990f, 1080f 
        };
        private static readonly float[] TimelineInGameHours = 
        { 
            6.00f, 6.6667f, 8.00f, 10.00f, 10.3333f, 11.00f, 14.00f, 14.3333f, 15.00f, 16.00f, 16.3333f, 17.00f, 18.00f 
        };

        /// <summary>
        /// Evaluates in-game hour monotonically across the 18-minute day phase timeline.
        /// </summary>
        public static float EvaluateDaytimeHour(float elapsedSeconds, float totalDuration = 1080f)
        {
            float scale = totalDuration / 1080f;
            float clamped = Mathf.Clamp(elapsedSeconds, 0f, totalDuration);

            for (int i = 0; i < TimelineRealSeconds.Length - 1; i++)
            {
                float t0 = TimelineRealSeconds[i] * scale;
                float t1 = TimelineRealSeconds[i + 1] * scale;
                if (clamped <= t1 || i == TimelineRealSeconds.Length - 2)
                {
                    float segFraction = (t1 > t0) ? (clamped - t0) / (t1 - t0) : 0f;
                    return Mathf.Lerp(TimelineInGameHours[i], TimelineInGameHours[i + 1], segFraction);
                }
            }
            return 18.0f;
        }

        public static float EvaluateElapsedSecondsFromHour(float targetHour, float totalDuration = 1080f)
        {
            float scale = totalDuration / 1080f;
            float clampedHour = Mathf.Clamp(targetHour, 6.00f, 18.00f);

            for (int i = 0; i < TimelineInGameHours.Length - 1; i++)
            {
                float h0 = TimelineInGameHours[i];
                float h1 = TimelineInGameHours[i + 1];
                if (clampedHour <= h1 || i == TimelineInGameHours.Length - 2)
                {
                    float frac = (h1 > h0) ? (clampedHour - h0) / (h1 - h0) : 0f;
                    float t0 = TimelineRealSeconds[i] * scale;
                    float t1 = TimelineRealSeconds[i + 1] * scale;
                    return Mathf.Lerp(t0, t1, frac);
                }
            }
            return totalDuration;
        }

        private void ApplyHourInternal(float newHour)
        {
            currentHour = Mathf.Repeat(newHour, 24.0f);

            // Normalized time
            OnNormalizedTimeChanged?.Invoke(NormalizedTime);

            // Hour Check
            int hourInt = CurrentHourInt;
            if (hourInt != lastEmittedHour)
            {
                lastEmittedHour = hourInt;
                OnHourChanged?.Invoke(hourInt);
            }

            // Minute Check
            int minuteInt = CurrentMinuteInt;
            if (minuteInt != lastEmittedMinute)
            {
                lastEmittedMinute = minuteInt;
                OnMinuteChanged?.Invoke(minuteInt);
            }

            // Phase Check
            EnvironmentPhase newPhase = EvaluatePhase(currentHour);
            if (newPhase != lastEmittedPhase)
            {
                currentPhase = newPhase;
                lastEmittedPhase = newPhase;
                OnTimePhaseChanged?.Invoke(currentPhase);
                _corePhaseChanged?.Invoke(currentDay, (FarmBeware.Core.Runtime.DayPhase)currentPhase);
            }
        }

        /// <summary>
        /// Classifies a 24-hour value into the 4 environmental phase quadrants (Dawn, Day, Dusk, Night).
        /// </summary>
        public EnvironmentPhase EvaluatePhase(float hour)
        {
            if (hour >= dawnStartHour && hour < dayStartHour)
                return EnvironmentPhase.Dawn;
            if (hour >= dayStartHour && hour < duskStartHour)
                return EnvironmentPhase.Day;
            if (hour >= duskStartHour && hour < nightStartHour)
                return EnvironmentPhase.Dusk;

            // Night range: nightStartHour to 24:00 OR 00:00 to dawnStartHour
            return EnvironmentPhase.Night;
        }

        #endregion

        #region IDayNightTimeService Public Commands

        public void SetTime(float targetHour)
        {
            SetTime(targetHour, true);
        }

        public void SetTime(float targetHour, bool notifyEvents)
        {
            currentHour = Mathf.Repeat(targetHour, 24.0f);
            currentPhase = EvaluatePhase(currentHour);

            daytimeElapsedSeconds = EvaluateElapsedSecondsFromHour(currentHour, daytimeDurationRealSeconds);
            duskWarningTriggered = (currentHour >= duskWarningHour);
            autoSleepTriggered = (currentHour >= nightStartHour);

            lastEmittedHour = CurrentHourInt;
            lastEmittedMinute = CurrentMinuteInt;
            lastEmittedPhase = currentPhase;

            if (TimeManager.Instance != null)
            {
                if (notifyEvents)
                {
                    if (currentPhase == EnvironmentPhase.Night && TimeManager.Instance.currentPhase != TimeManager.DayPhase.Night)
                    {
                        TimeManager.Instance.StartNightPhase();
                    }
                    else if ((currentPhase == EnvironmentPhase.Day || currentPhase == EnvironmentPhase.Dawn) && TimeManager.Instance.currentPhase != TimeManager.DayPhase.Day)
                    {
                        TimeManager.Instance.SetTimeState(TimeManager.Instance.currentDay, TimeManager.DayPhase.Day, false, notifyPhaseChanged: true);
                    }
                }
                else
                {
                    TimeManager.DayPhase mappedPhase = currentPhase == EnvironmentPhase.Night ? TimeManager.DayPhase.Night : TimeManager.DayPhase.Day;
                    TimeManager.Instance.SetTimeState(currentDay, mappedPhase, TimeManager.Instance.isNightEncounterCleared, notifyPhaseChanged: false, notifyDayChanged: false);
                }
            }

            OnNormalizedTimeChanged?.Invoke(NormalizedTime);
            OnHourChanged?.Invoke(lastEmittedHour);
            OnMinuteChanged?.Invoke(lastEmittedMinute);
            if (notifyEvents)
            {
                OnTimePhaseChanged?.Invoke(currentPhase);
                _corePhaseChanged?.Invoke(currentDay, (FarmBeware.Core.Runtime.DayPhase)currentPhase);
            }
        }

        public void SetDayAndTime(int day, float targetHour)
        {
            SetDayAndTime(day, targetHour, true);
        }

        public void SetDayAndTime(int day, float targetHour, bool notifyEvents)
        {
            currentDay = Mathf.Max(0, day);
            if (TimeManager.Instance != null)
            {
                TimeManager.Instance.SetTimeState(currentDay, targetHour >= nightStartHour ? TimeManager.DayPhase.Night : TimeManager.DayPhase.Day, false, notifyPhaseChanged: false, notifyDayChanged: false);
            }
            SetTime(targetHour, notifyEvents);
            if (notifyEvents)
            {
                OnDayChanged?.Invoke(currentDay);
                OnAnyDayTransitioned?.Invoke(currentDay);
            }
        }

        public void SetPaused(bool paused)
        {
            isPaused = paused;
        }

        public void AdvanceHour(float hours)
        {
            SetTime(currentHour + hours);
        }

        public void AdvanceToNextDay()
        {
            daytimeElapsedSeconds = 0f;
            duskWarningTriggered = false;
            autoSleepTriggered = false;
            isPaused = false;

            currentHour = dayStartHour;
            if (TimeManager.Instance != null)
            {
                _suppressTimeManagerMirrorCallbacks = true;
                try
                {
                    currentDay = TimeManager.Instance.currentDay + 1;
                    TimeManager.Instance.AdvanceToNextDay();
                    currentDay = TimeManager.Instance.currentDay;
                }
                finally
                {
                    _suppressTimeManagerMirrorCallbacks = false;
                }
            }
            else
            {
                currentDay++;
                FarmBeware.Core.Runtime.AchievementTelemetryHooks.ReportDayChanged(currentDay);
            }
            currentPhase = EvaluatePhase(currentHour);

            lastEmittedHour = CurrentHourInt;
            lastEmittedMinute = CurrentMinuteInt;
            lastEmittedPhase = currentPhase;

            OnDayChanged?.Invoke(currentDay);
            OnAnyDayTransitioned?.Invoke(currentDay);
            OnNormalizedTimeChanged?.Invoke(NormalizedTime);
            OnHourChanged?.Invoke(lastEmittedHour);
            OnMinuteChanged?.Invoke(lastEmittedMinute);
            OnTimePhaseChanged?.Invoke(currentPhase);
            _corePhaseChanged?.Invoke(currentDay, (FarmBeware.Core.Runtime.DayPhase)currentPhase);

            // If transitioning to Day 1+, reveal gameplay HUD!
            if (currentDay >= 1)
            {
                SetGameplayHUDState(true);
            }
        }

        public void SetGameplayHUDState(bool visible)
        {
            var mainCanvas = FarmBeware.Core.Runtime.CanvasHelper.ResolveMainUICanvas();
            var canvas = mainCanvas != null ? mainCanvas.gameObject : GameObject.Find("UI_Canvas");
            if (canvas == null) return;

            string[] hudPanelNames = {
                "HUD_HotbarPanel",
                "HUD_Hotbar",
                "HUD_CombatPhaseTracker",
                "HUD_BuffBar",
                "HUD_PlayerStatsPanel",
                "HUD_EnemyIndicators",
                "HUD_NightBrawlWaveTracker"
            };

            foreach (var name in hudPanelNames)
            {
                var t = canvas.transform.Find(name);
                if (t != null)
                {
                    t.gameObject.SetActive(visible);
                }
            }
        }

        public void SkipToNight()
        {
            SetTime(nightStartHour);
            Debug.Log($"[DayNightTimeManager] Mode Malam visual aktif (Jam: {currentHour:F1}, Fase: {currentPhase})");
        }

        #endregion

        #region Context Menu Testing Helpers

        [ContextMenu("Jump To: Dawn (05:30)")]
        private void JumpToDawn() => SetTime(5.5f);

        [ContextMenu("Jump To: Noon (12:00)")]
        private void JumpToNoon() => SetTime(12.0f);

        [ContextMenu("Jump To: Dusk (18:00)")]
        private void JumpToDusk() => SetTime(18.0f);

        [ContextMenu("Jump To: Midnight (00:00)")]
        private void JumpToMidnight() => SetTime(0.0f);

        [ContextMenu("Toggle Pause")]
        private void TogglePause() => SetPaused(!isPaused);

        #endregion
    }
}
