using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using FarmBeware.Core.Runtime;
using FeaturesTime;
using FeaturesRendering.Lighting;

namespace FeaturesTime.UI
{
    public enum ClockDisplayMode
    {
        FullStep60s = 0,    // 60 real seconds = +40 game minutes (Default)
        HalfStep30s = 1,    // 30 real seconds = +20 game minutes (Half)
        QuarterStep15s = 2  // 15 real seconds = +10 game minutes (Quarter)
    }

    /// <summary>
    /// Displays the time phase (Day/Night) and combat wave tracker in the top-right HUD corner.
    /// Provides visual warnings at nightfall and receives wave data from the monster spawner.
    /// </summary>
    public class CombatPhaseTrackerUI : MonoBehaviour
    {
        [Header("UI Text References (TMP)")]
        [SerializeField] private TextMeshProUGUI dayText;
        [SerializeField] private TextMeshProUGUI phaseText;
        [SerializeField] private TextMeshProUGUI clockText;
        [SerializeField] private TextMeshProUGUI waveText;
        [SerializeField] private TextMeshProUGUI enemiesText;
        [SerializeField] private Image phaseBadgeBackground;

        [Header("Day Activity Timeline UI")]
        [SerializeField] private GameObject activityCardRoot;
        [SerializeField] private TextMeshProUGUI activityHeaderBadgeText;
        [SerializeField] private TextMeshProUGUI activityDetailText;

        [Header("Phase Colors")]
        [SerializeField] private Color dayBadgeColor = new Color(0.09f, 0.07f, 0.05f, 0.94f); // Warm Espresso Oak
        [SerializeField] private Color nightBadgeColor = new Color(0.16f, 0.05f, 0.07f, 0.95f); // Deep Crimson Oak

        [Header("Clock Display Settings")]
        [Tooltip("Mode tampilan interval jam digital (FullStep60s = 60s real / 40m game, HalfStep30s = 30s real / 20m game).")]
        [SerializeField] private ClockDisplayMode clockMode = ClockDisplayMode.FullStep60s;

        [Tooltip("Interval pembaruan tampilan jam digital dalam detik waktu nyata (default 60 detik / 1 menit real = 40 menit game). Jika > 0, jam digital memperbarui tampilannya tepat setiap interval detik ini.")]
        [SerializeField] private float clockUpdateIntervalRealSeconds = 60f;

        [Tooltip("Interval kelipatan menit in-game untuk tampilan jam digital jika clockUpdateIntervalRealSeconds <= 0 (default 15 menit: :00, :15, :30, :45).")]
        [Range(1, 60)]
        [SerializeField] private int clockMinuteStep = 15;

        public ClockDisplayMode CurrentClockMode => clockMode;

        public float ClockUpdateIntervalRealSeconds
        {
            get => clockUpdateIntervalRealSeconds;
            set => clockUpdateIntervalRealSeconds = value;
        }

        public int ClockMinuteStep
        {
            get => clockMinuteStep;
            set => clockMinuteStep = value;
        }

        [Header("Wave Tracking State")]
        private int currentWave = 1;
        private int totalWaves = 1;
        private int enemiesRemaining = 0;

        private Coroutine pulseCoroutine;
        private DayActivityTimelineManager _subscribedActivityManager;
        private DayNightTimeManager _subscribedTimeManager;
        private bool isSubscribedToLegacyDayEvent = false;
        private Image phaseBadgeOutlineTarget;
        private Outline phaseBadgeOutline;
        private Image phaseAccentBar;
        private Image phaseIconImage;
        private RectTransform dayProgressFillRt;
        private Image dayProgressFillImg;
        private GameObject dayProgressTrackGO;

        private static CombatPhaseTrackerUI _instance;
        public static CombatPhaseTrackerUI Instance
        {
            get
            {
                if (_instance == null)
                {
                    CombatPhaseTrackerUI[] found = FindObjectsByType<CombatPhaseTrackerUI>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                    if (found != null && found.Length > 0)
                        _instance = found[0];
                }
                return _instance;
            }
            private set => _instance = value;
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;

            NormalizeLegacyPhaseColors();
            EnsureUIReferences();
            ApplyCohesiveTrackerStyling();
        }

        private void NormalizeLegacyPhaseColors()
        {
            // Override bright yellow legacy color serialized in MainScene.unity
            if (dayBadgeColor.r > 0.45f && dayBadgeColor.g > 0.35f)
            {
                dayBadgeColor = new Color(0.09f, 0.07f, 0.05f, 0.94f);
            }
            if (nightBadgeColor.r > 0.45f)
            {
                nightBadgeColor = new Color(0.16f, 0.05f, 0.07f, 0.95f);
            }
        }

        private int GetResolvedCurrentDay()
        {
            int d1 = DayNightTimeManager.Instance != null ? DayNightTimeManager.Instance.CurrentDay : -1;
            int d2 = TimeManager.Instance != null ? TimeManager.Instance.currentDay : -1;
            int resolved = Mathf.Max(d1, d2);
            return resolved >= 0 ? resolved : 1;
        }

        private void Start()
        {
            int day = GetResolvedCurrentDay();

            if (day == 0)
            {
                gameObject.SetActive(false);
                return;
            }

            UpdateDayText(day);

            if (TimeManager.Instance != null)
            {
                UpdatePhaseDisplay(TimeManager.Instance.currentPhase);
            }
            else
            {
                UpdatePhaseDisplay(TimeManager.DayPhase.Day);
            }

            if (DayNightTimeManager.Instance != null)
            {
                GetDisplayTime(out int startH, out int startM);
                UpdateClockText(startH, startM);
            }
            else
            {
                UpdateClockText(6, 0);
            }

            if (DayActivityTimelineManager.Instance != null)
            {
                HandleActivityChanged(DayActivityTimelineManager.Instance.CurrentActivity);
            }
        }

        private void OnEnable()
        {
            SubscribeTimeEvents();
            SubscribeActivityTimeline(syncCurrentActivity: false);

            if (DayNightTimeManager.Instance != null || TimeManager.Instance != null)
            {
                UpdateDayText(GetResolvedCurrentDay());
                if (TimeManager.Instance != null)
                {
                    UpdatePhaseDisplay(TimeManager.Instance.currentPhase);
                }
            }
        }

        private void OnDisable()
        {
            UnsubscribeTimeEvents();
            UnsubscribeActivityTimeline();
        }

        private void OnDestroy()
        {
            UnsubscribeTimeEvents();
            UnsubscribeActivityTimeline();
            if (_instance == this)
            {
                _instance = null;
            }
        }

        private void SubscribeTimeEvents()
        {
            UnsubscribeTimeEvents();

            DayNightTimeManager current = DayNightTimeManager.Instance;
            if (current != null)
            {
                current.OnDayChanged += HandleDayChanged;
                current.OnMinuteChanged += HandleMinuteChanged;
                current.OnHourChanged += HandleHourChanged;
                _subscribedTimeManager = current;
                isSubscribedToLegacyDayEvent = false;
            }
            else
            {
                TimeManager.OnAnyDayChanged += HandleDayChanged;
                isSubscribedToLegacyDayEvent = true;
            }

            TimeManager.OnAnyPhaseChanged += HandlePhaseChanged;
        }

        private void UnsubscribeTimeEvents()
        {
            if (_subscribedTimeManager != null)
            {
                _subscribedTimeManager.OnDayChanged -= HandleDayChanged;
                _subscribedTimeManager.OnMinuteChanged -= HandleMinuteChanged;
                _subscribedTimeManager.OnHourChanged -= HandleHourChanged;
                _subscribedTimeManager = null;
            }

            if (isSubscribedToLegacyDayEvent)
            {
                TimeManager.OnAnyDayChanged -= HandleDayChanged;
                isSubscribedToLegacyDayEvent = false;
            }
            TimeManager.OnAnyPhaseChanged -= HandlePhaseChanged;
        }

        private void SubscribeActivityTimeline(bool syncCurrentActivity)
        {
            DayActivityTimelineManager current = DayActivityTimelineManager.Instance;
            if (_subscribedActivityManager == current && _subscribedActivityManager != null)
            {
                return;
            }

            UnsubscribeActivityTimeline();
            if (current == null)
            {
                return;
            }

            current.OnActivityChanged += HandleActivityChanged;
            _subscribedActivityManager = current;
            if (syncCurrentActivity)
            {
                HandleActivityChanged(current.CurrentActivity);
            }
        }

        private void UnsubscribeActivityTimeline()
        {
            if (_subscribedActivityManager != null)
            {
                _subscribedActivityManager.OnActivityChanged -= HandleActivityChanged;
            }
            _subscribedActivityManager = null;
        }

        private void GetDisplayTime(out int hour, out int minute)
        {
            bool isNight = (TimeManager.Instance != null && TimeManager.Instance.currentPhase == TimeManager.DayPhase.Night)
                || (DayNightTimeManager.Instance != null && DayNightTimeManager.Instance.CurrentPhase == EnvironmentPhase.Night);

            if (DayNightTimeManager.Instance != null && !isNight && clockUpdateIntervalRealSeconds > 0f)
            {
                float elapsed = DayNightTimeManager.Instance.DaytimeElapsedSeconds;
                float duration = DayNightTimeManager.Instance.DaytimeDurationRealSeconds;
                float steppedElapsed = Mathf.Floor(elapsed / clockUpdateIntervalRealSeconds) * clockUpdateIntervalRealSeconds;
                float steppedHourFloat = DayNightTimeManager.EvaluateDaytimeHour(steppedElapsed, duration);
                hour = Mathf.FloorToInt(steppedHourFloat) % 24;
                minute = Mathf.RoundToInt((steppedHourFloat - Mathf.Floor(steppedHourFloat)) * 60f);
                if (minute >= 60)
                {
                    minute = 0;
                    hour = (hour + 1) % 24;
                }
                return;
            }

            hour = DayNightTimeManager.Instance != null ? DayNightTimeManager.Instance.CurrentHourInt : 6;
            minute = FormatSteppedMinute(DayNightTimeManager.Instance != null ? DayNightTimeManager.Instance.CurrentMinuteInt : 0);
        }

        private int FormatSteppedMinute(int minute)
        {
            if (clockMinuteStep <= 1) return minute;
            return (minute / clockMinuteStep) * clockMinuteStep;
        }

        private void HandleMinuteChanged(int minute)
        {
            GetDisplayTime(out int h, out int m);
            if (h != lastDisplayHour || m != lastDisplayMinute)
            {
                lastDisplayHour = h;
                lastDisplayMinute = m;
                UpdateClockText(h, m);
            }
        }

        private void HandleHourChanged(int hour)
        {
            GetDisplayTime(out int h, out int m);
            if (h != lastDisplayHour || m != lastDisplayMinute)
            {
                lastDisplayHour = h;
                lastDisplayMinute = m;
                UpdateClockText(h, m);
            }
        }

        private int lastDisplayHour = -1;
        private int lastDisplayMinute = -1;
        private bool lastDisplayFastForward = false;

        private void Update()
        {
            if (UnityEngine.InputSystem.Keyboard.current != null && !FarmBeware.Core.Runtime.UIModalHelper.IsSaveUIOpen)
            {
                var kb = UnityEngine.InputSystem.Keyboard.current;
                if (kb.tKey.wasPressedThisFrame || kb.digit9Key.wasPressedThisFrame || kb.numpad9Key.wasPressedThisFrame)
                {
                    ToggleClockMode();
                }
            }

            if (_subscribedActivityManager != DayActivityTimelineManager.Instance)
            {
                SubscribeActivityTimeline(syncCurrentActivity: true);
            }

            if (DayNightTimeManager.Instance != null && clockText != null)
            {
                GetDisplayTime(out int h, out int m);
                bool ff = DayNightTimeManager.Instance.IsFastForwardActive;
                if (h != lastDisplayHour || m != lastDisplayMinute || ff != lastDisplayFastForward)
                {
                    lastDisplayHour = h;
                    lastDisplayMinute = m;
                    lastDisplayFastForward = ff;
                    UpdateClockText(h, m);
                }
            }
        }

        /// <summary>
        /// Sets the digital clock display mode (FullStep60s = 60s real/40m game, HalfStep30s = 30s real/20m game, QuarterStep15s = 15s real/10m game).
        /// </summary>
        public void SetClockMode(ClockDisplayMode newMode, bool showFeedback = true)
        {
            clockMode = newMode;
            switch (clockMode)
            {
                case ClockDisplayMode.QuarterStep15s:
                    clockUpdateIntervalRealSeconds = 15f;
                    break;
                case ClockDisplayMode.HalfStep30s:
                    clockUpdateIntervalRealSeconds = 30f;
                    break;
                case ClockDisplayMode.FullStep60s:
                default:
                    clockUpdateIntervalRealSeconds = 60f;
                    break;
            }

            if (showFeedback)
            {
                string msg;
                Color col;
                switch (clockMode)
                {
                    case ClockDisplayMode.QuarterStep15s:
                        msg = "Clock Display: 15s Real = 10m Game (Quarter Step)";
                        col = new Color(0.35f, 0.95f, 0.55f); // Bright Emerald
                        break;
                    case ClockDisplayMode.HalfStep30s:
                        msg = "Clock Display: 30s Real = 20m Game (Half Step)";
                        col = new Color(0.25f, 0.85f, 1f); // Cyan
                        break;
                    case ClockDisplayMode.FullStep60s:
                    default:
                        msg = "Clock Display: 60s Real = 40m Game (Full Step)";
                        col = new Color(0.95f, 0.95f, 0.95f); // Silver/White
                        break;
                }

                var floatingText = FarmBeware.Core.Runtime.ServiceLocator.Resolve<FarmBeware.Core.Runtime.IFloatingTextService>();
                var player = FarmBeware.Core.Runtime.ServiceLocator.Resolve<FarmBeware.Core.Runtime.IPlayerContext>();
                if (floatingText != null && player != null && player.Transform != null)
                {
                    floatingText.SpawnText(player.Transform.position + Vector3.up * 1.8f, msg, col);
                }

                Debug.Log($"[CombatPhaseTrackerUI] {msg}");
            }

            // Invalidate display cache for immediate visual update
            lastDisplayHour = -1;
            lastDisplayMinute = -1;
            GetDisplayTime(out int h, out int m);
            UpdateClockText(h, m);
        }

        /// <summary>
        /// Cycles sequentially through Mode 1 (60s real = 40m game), Mode 2 (30s real = 20m game), and Mode 3 (15s real = 10m game).
        /// </summary>
        public void ToggleClockMode()
        {
            ClockDisplayMode nextMode;
            switch (clockMode)
            {
                case ClockDisplayMode.FullStep60s:
                    nextMode = ClockDisplayMode.HalfStep30s;
                    break;
                case ClockDisplayMode.HalfStep30s:
                    nextMode = ClockDisplayMode.QuarterStep15s;
                    break;
                case ClockDisplayMode.QuarterStep15s:
                default:
                    nextMode = ClockDisplayMode.FullStep60s;
                    break;
            }
            SetClockMode(nextMode, showFeedback: true);
        }

        public void HandleActivityChanged(DayActivityEntry entry)
        {
            if (activityHeaderBadgeText != null)
            {
                activityHeaderBadgeText.text = $"ACTIVITY: {entry.timeRangeText}";
            }
            if (activityDetailText != null)
            {
                activityDetailText.text = entry.activityDescription;
            }
        }

        public void UpdateClockText(int hour, int minute)
        {
            if (clockText != null)
            {
                int displayMinute = clockUpdateIntervalRealSeconds > 0f ? minute : FormatSteppedMinute(minute);
                string ffTag = (DayNightTimeManager.Instance != null && DayNightTimeManager.Instance.IsFastForwardActive)
                    ? $" <size=65%><color=#38BDF8>>> {DayNightTimeManager.Instance.FastForwardMultiplier:0.##}x</color></size>"
                    : "";
                clockText.text = $"{hour:D2}:{displayMinute:D2}{ffTag}";
            }

            bool isNightNow = (TimeManager.Instance != null && TimeManager.Instance.currentPhase == TimeManager.DayPhase.Night)
                || (DayNightTimeManager.Instance != null && DayNightTimeManager.Instance.CurrentPhase == EnvironmentPhase.Night);
            UpdateDaylightProgressBar(hour + (minute / 60f), isNightNow);
        }

        private void UpdateDaylightProgressBar(float hourFloat, bool isNight)
        {
            if (dayProgressTrackGO != null && dayProgressTrackGO.activeSelf == isNight)
            {
                dayProgressTrackGO.SetActive(!isNight);
            }
            if (isNight || dayProgressFillRt == null) return;

            float progress = Mathf.Clamp01((hourFloat - 6f) / 12f);
            dayProgressFillRt.anchorMax = new Vector2(progress, 1f);
            if (dayProgressFillImg != null)
            {
                dayProgressFillImg.color = hourFloat >= 16f
                    ? new Color(0.96f, 0.56f, 0.18f, 1f)
                    : new Color(0.95f, 0.78f, 0.28f, 1f);
            }
        }

        private void HandleDayChanged(int day)
        {
            UpdateDayText(day);
        }

        private void HandlePhaseChanged(TimeManager.DayPhase phase)
        {
            UpdatePhaseDisplay(phase);

            if (phase == TimeManager.DayPhase.Night)
            {
                if (pulseCoroutine != null) StopCoroutine(pulseCoroutine);
                pulseCoroutine = StartCoroutine(NightAlertPulseRoutine());
            }
        }

        private void UpdateDayText(int day)
        {
            if (dayText != null)
            {
                dayText.gameObject.SetActive(true);
                dayText.text = $"DAY {day}";
            }
        }

        public void UpdatePhaseDisplay(TimeManager.DayPhase phase)
        {
            bool isNight = (phase == TimeManager.DayPhase.Night);

            if (activityCardRoot != null)
            {
                activityCardRoot.SetActive(!isNight);
            }

            if (dayText != null)
            {
                dayText.gameObject.SetActive(true);
                int day = GetResolvedCurrentDay();
                dayText.text = $"DAY {day}";
                dayText.color = isNight ? new Color(1f, 0.55f, 0.55f) : new Color(1f, 0.84f, 0.25f);
            }

            if (phaseText != null)
            {
                phaseText.text = isNight ? "• NIGHT" : "• DAY";
                phaseText.color = isNight ? new Color(1f, 0.52f, 0.52f) : new Color(0.75f, 0.96f, 0.78f);
            }

            if (clockText != null)
            {
                clockText.color = isNight ? new Color(1f, 0.86f, 0.86f) : new Color(1f, 0.97f, 0.90f);
            }

            if (phaseBadgeBackground != null)
            {
                phaseBadgeBackground.color = isNight ? nightBadgeColor : dayBadgeColor;
            }
            if (phaseBadgeOutline != null)
            {
                phaseBadgeOutline.effectColor = isNight
                    ? new Color(0.92f, 0.28f, 0.30f, 0.92f)
                    : new Color(0.83f, 0.65f, 0.29f, 0.90f);
            }
            if (phaseAccentBar != null)
            {
                phaseAccentBar.color = isNight
                    ? new Color(0.94f, 0.26f, 0.30f, 1f)
                    : new Color(0.96f, 0.76f, 0.26f, 1f);
            }
            if (phaseIconImage != null)
            {
                phaseIconImage.sprite = isNight
                    ? ProceduralUIAssetCache.GetMoonIconSprite()
                    : ProceduralUIAssetCache.GetSunIconSprite();
                phaseIconImage.color = isNight
                    ? new Color(0.75f, 0.86f, 1f, 1f)
                    : new Color(1f, 0.84f, 0.32f, 1f);
            }

            float curHour = DayNightTimeManager.Instance != null ? DayNightTimeManager.Instance.CurrentHour : 6f;
            UpdateDaylightProgressBar(curHour, isNight);

            if (waveText != null)
            {
                if (isNight)
                {
                    waveText.gameObject.SetActive(true);
                    waveText.text = totalWaves > 1 ? $"Wave {currentWave} / {totalWaves}" : "Beware of Monsters!";
                    waveText.color = new Color(1f, 0.70f, 0.70f);
                }
                else
                {
                    waveText.gameObject.SetActive(true);
                    waveText.text = "Safe & Farming";
                    waveText.color = new Color(0.70f, 0.92f, 0.75f);
                }
            }

            if (enemiesText != null)
            {
                if (isNight)
                {
                    enemiesText.gameObject.SetActive(true);
                    enemiesText.text = $"Enemies: {enemiesRemaining}";
                }
                else
                {
                    enemiesText.gameObject.SetActive(false);
                }
            }
        }

        public void SetWaveInfo(int wave, int maxWaves)
        {
            currentWave = wave;
            totalWaves = maxWaves;

            if (waveText != null && TimeManager.Instance != null && TimeManager.Instance.currentPhase == TimeManager.DayPhase.Night)
            {
                waveText.text = $"Wave: {currentWave} / {totalWaves}";
            }
        }

        public void SetEnemiesRemaining(int remaining)
        {
            enemiesRemaining = remaining;

            if (enemiesText != null && TimeManager.Instance != null && TimeManager.Instance.currentPhase == TimeManager.DayPhase.Night)
            {
                enemiesText.text = $"Enemies: {enemiesRemaining}";
            }
        }

        private int _lastIntermissionSeconds = -1;
        private int _lastIntermissionNextWave = -1;

        public void SetIntermissionCountdown(int secondsRemaining, int nextWave, int maxWaves)
        {
            if (secondsRemaining == _lastIntermissionSeconds && nextWave == _lastIntermissionNextWave)
                return;

            _lastIntermissionSeconds = secondsRemaining;
            _lastIntermissionNextWave = nextWave;

            if (waveText != null)
            {
                waveText.text = $"Prep: {secondsRemaining}s (Next W{nextWave})";
            }
            if (enemiesText != null)
            {
                enemiesText.text = "Prep Time ([Enter] / [N] to Skip)";
            }
        }

        public void ClearIntermissionCountdown()
        {
            _lastIntermissionSeconds = -1;
            _lastIntermissionNextWave = -1;

            if (waveText != null)
            {
                waveText.text = $"Wave: {currentWave} / {totalWaves}";
            }
            if (enemiesText != null)
            {
                enemiesText.text = $"Enemies: {enemiesRemaining}";
            }
        }

        private IEnumerator NightAlertPulseRoutine()
        {
            if (phaseBadgeBackground == null) yield break;

            Vector3 baseScale = Vector3.one;
            Transform t = phaseBadgeBackground.transform;

            for (int p = 0; p < 3; p++)
            {
                float dur = 0.25f;
                for (float time = 0; time < dur; time += Time.deltaTime)
                {
                    float factor = Mathf.Sin((time / dur) * Mathf.PI) * 0.15f;
                    t.localScale = baseScale + new Vector3(factor, factor, 0f);
                    yield return null;
                }
                t.localScale = baseScale;
                yield return new WaitForSeconds(0.1f);
            }

            t.localScale = baseScale;
            pulseCoroutine = null;
        }

        private void EnsureUIReferences()
        {
            if (dayText == null || phaseText == null || clockText == null)
            {
                var tmps = GetComponentsInChildren<TextMeshProUGUI>(true);
                foreach (var t in tmps)
                {
                    if (t.gameObject.name.Equals("DayText", System.StringComparison.OrdinalIgnoreCase)) dayText = t;
                    else if (t.gameObject.name.Equals("PhaseText", System.StringComparison.OrdinalIgnoreCase)) phaseText = t;
                    else if (t.gameObject.name.Equals("ClockText", System.StringComparison.OrdinalIgnoreCase)) clockText = t;
                    else if (t.gameObject.name.Equals("WaveText", System.StringComparison.OrdinalIgnoreCase)) waveText = t;
                    else if (t.gameObject.name.Equals("EnemyText", System.StringComparison.OrdinalIgnoreCase)) enemiesText = t;
                }

                if (phaseText == null)
                {
                    BuildProceduralTrackerUI();
                }
                else if (clockText == null)
                {
                    Transform parent = phaseBadgeBackground != null ? phaseBadgeBackground.transform : transform;
                    CreateProceduralClockText(parent);
                }
            }

            if (phaseBadgeBackground == null)
            {
                var badgeTr = transform.Find("TrackerBadge");
                if (badgeTr != null) phaseBadgeBackground = badgeTr.GetComponent<Image>();
            }

            EnsureActivityUIReferences();
        }

        private void ApplyCohesiveTrackerStyling()
        {
            if (TryGetComponent<RectTransform>(out var rootRt))
            {
                rootRt.sizeDelta = new Vector2(340f, 90f);
                rootRt.anchoredPosition = new Vector2(-20f, -20f);
            }

            if (phaseBadgeBackground != null)
            {
                phaseBadgeBackground.sprite = ProceduralUIAssetCache.GetBeveledPanelSprite();
                phaseBadgeBackground.type = Image.Type.Sliced;
                phaseBadgeBackground.color = dayBadgeColor;

                phaseBadgeOutlineTarget = phaseBadgeBackground;
                phaseBadgeOutline = phaseBadgeBackground.GetComponent<Outline>() ?? phaseBadgeBackground.gameObject.AddComponent<Outline>();
                phaseBadgeOutline.effectColor = new Color(0.83f, 0.65f, 0.29f, 0.90f);
                phaseBadgeOutline.effectDistance = new Vector2(1.5f, -1.5f);

                var shadow = phaseBadgeBackground.GetComponent<Shadow>() ?? phaseBadgeBackground.gameObject.AddComponent<Shadow>();
                shadow.effectColor = new Color(0f, 0f, 0f, 0.55f);
                shadow.effectDistance = new Vector2(2f, -3f);

                Transform badgeTr = phaseBadgeBackground.transform;
                EnsureTrackerDecorations(badgeTr);
            }

            if (dayText != null)
            {
                var rt = dayText.rectTransform;
                rt.anchorMin = new Vector2(0.14f, 0.54f);
                rt.anchorMax = new Vector2(0.40f, 0.92f);
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                dayText.fontSize = 15f;
                dayText.fontStyle = FontStyles.Bold;
            }

            if (phaseText != null)
            {
                var rt = phaseText.rectTransform;
                rt.anchorMin = new Vector2(0.40f, 0.54f);
                rt.anchorMax = new Vector2(0.64f, 0.92f);
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                phaseText.fontSize = 13.5f;
                phaseText.fontStyle = FontStyles.Bold;
            }

            if (clockText != null)
            {
                var rt = clockText.rectTransform;
                rt.anchorMin = new Vector2(0.62f, 0.46f);
                rt.anchorMax = new Vector2(0.95f, 0.94f);
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                clockText.fontSize = 24f;
                clockText.fontStyle = FontStyles.Bold;
                var clkOutline = clockText.GetComponent<Outline>() ?? clockText.gameObject.AddComponent<Outline>();
                clkOutline.effectColor = new Color(0.04f, 0.03f, 0.02f, 0.95f);
                clkOutline.effectDistance = new Vector2(1.2f, -1.2f);
            }

            if (waveText != null)
            {
                var rt = waveText.rectTransform;
                rt.anchorMin = new Vector2(0.14f, 0.16f);
                rt.anchorMax = new Vector2(0.64f, 0.50f);
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                waveText.fontSize = 13f;
                waveText.fontStyle = FontStyles.Bold;
            }

            if (enemiesText != null)
            {
                var rt = enemiesText.rectTransform;
                rt.anchorMin = new Vector2(0.62f, 0.16f);
                rt.anchorMax = new Vector2(0.95f, 0.50f);
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                enemiesText.fontSize = 13f;
                enemiesText.fontStyle = FontStyles.Bold;
            }

            if (activityCardRoot != null)
            {
                if (activityCardRoot.TryGetComponent<RectTransform>(out var actRt))
                {
                    actRt.anchoredPosition = new Vector2(0f, -8f);
                    actRt.sizeDelta = new Vector2(0f, 74f);
                }
                if (activityCardRoot.TryGetComponent<Image>(out var actImg))
                {
                    actImg.sprite = ProceduralUIAssetCache.GetBeveledPanelSprite();
                    actImg.type = Image.Type.Sliced;
                    actImg.color = new Color(0.08f, 0.06f, 0.05f, 0.93f);
                    var actOutline = actImg.GetComponent<Outline>() ?? actImg.gameObject.AddComponent<Outline>();
                    actOutline.effectColor = new Color(0.83f, 0.65f, 0.29f, 0.65f);
                    actOutline.effectDistance = new Vector2(1.2f, -1.2f);
                }

                if (activityCardRoot.transform.Find("ActivityAccentBar") == null)
                {
                    var barGO = new GameObject("ActivityAccentBar", typeof(RectTransform), typeof(Image));
                    barGO.transform.SetParent(activityCardRoot.transform, false);
                    var barRt = barGO.GetComponent<RectTransform>();
                    barRt.anchorMin = new Vector2(0f, 0.12f);
                    barRt.anchorMax = new Vector2(0f, 0.88f);
                    barRt.pivot = new Vector2(0f, 0.5f);
                    barRt.anchoredPosition = new Vector2(4f, 0f);
                    barRt.sizeDelta = new Vector2(4f, 0f);
                    var barImg = barGO.GetComponent<Image>();
                    barImg.color = new Color(0.96f, 0.76f, 0.26f, 1f);
                    barImg.raycastTarget = false;
                }
            }

            if (activityHeaderBadgeText != null)
            {
                var rt = activityHeaderBadgeText.rectTransform;
                rt.anchorMin = new Vector2(0.055f, 0.62f);
                rt.anchorMax = new Vector2(0.96f, 0.94f);
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                activityHeaderBadgeText.fontSize = 13f;
            }

            if (activityDetailText != null)
            {
                var rt = activityDetailText.rectTransform;
                rt.anchorMin = new Vector2(0.055f, 0.08f);
                rt.anchorMax = new Vector2(0.96f, 0.60f);
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                activityDetailText.fontSize = 13f;
                activityDetailText.lineSpacing = 2f;
            }
        }

        private void EnsureTrackerDecorations(Transform badgeTr)
        {
            Transform accentTr = badgeTr.Find("PhaseAccentBar");
            if (accentTr == null)
            {
                var go = new GameObject("PhaseAccentBar", typeof(RectTransform), typeof(Image));
                go.transform.SetParent(badgeTr, false);
                var rt = go.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0f, 0.12f);
                rt.anchorMax = new Vector2(0f, 0.88f);
                rt.pivot = new Vector2(0f, 0.5f);
                rt.anchoredPosition = new Vector2(4f, 0f);
                rt.sizeDelta = new Vector2(4f, 0f);
                accentTr = go.transform;
            }
            phaseAccentBar = accentTr.GetComponent<Image>();
            if (phaseAccentBar != null)
            {
                phaseAccentBar.color = new Color(0.96f, 0.76f, 0.26f, 1f);
                phaseAccentBar.raycastTarget = false;
            }

            Transform iconTr = badgeTr.Find("PhaseIcon");
            if (iconTr == null)
            {
                var go = new GameObject("PhaseIcon", typeof(RectTransform), typeof(Image));
                go.transform.SetParent(badgeTr, false);
                var rt = go.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.045f, 0.52f);
                rt.anchorMax = new Vector2(0.045f, 0.52f);
                rt.pivot = new Vector2(0f, 0.5f);
                rt.anchoredPosition = Vector2.zero;
                rt.sizeDelta = new Vector2(24f, 24f);
                iconTr = go.transform;
            }
            phaseIconImage = iconTr.GetComponent<Image>();
            if (phaseIconImage != null)
            {
                phaseIconImage.sprite = ProceduralUIAssetCache.GetSunIconSprite();
                phaseIconImage.preserveAspect = true;
                phaseIconImage.color = new Color(1f, 0.84f, 0.32f, 1f);
                phaseIconImage.raycastTarget = false;
            }

            Transform trackTr = badgeTr.Find("DayProgressTrack");
            if (trackTr == null)
            {
                var trackGO = new GameObject("DayProgressTrack", typeof(RectTransform), typeof(Image));
                trackGO.transform.SetParent(badgeTr, false);
                var trt = trackGO.GetComponent<RectTransform>();
                trt.anchorMin = new Vector2(0.05f, 0.05f);
                trt.anchorMax = new Vector2(0.95f, 0.05f);
                trt.pivot = new Vector2(0.5f, 0f);
                trt.anchoredPosition = Vector2.zero;
                trt.sizeDelta = new Vector2(0f, 4f);
                var trackImg = trackGO.GetComponent<Image>();
                trackImg.sprite = ProceduralUIAssetCache.GetRoundedBarSprite();
                trackImg.type = Image.Type.Sliced;
                trackImg.color = new Color(0.04f, 0.03f, 0.02f, 0.85f);
                trackImg.raycastTarget = false;

                var fillGO = new GameObject("DayProgressFill", typeof(RectTransform), typeof(Image));
                fillGO.transform.SetParent(trackGO.transform, false);
                var frt = fillGO.GetComponent<RectTransform>();
                frt.anchorMin = Vector2.zero;
                frt.anchorMax = new Vector2(0f, 1f);
                frt.offsetMin = Vector2.zero;
                frt.offsetMax = Vector2.zero;
                var fimg = fillGO.GetComponent<Image>();
                fimg.sprite = ProceduralUIAssetCache.GetRoundedBarSprite();
                fimg.type = Image.Type.Sliced;
                fimg.color = new Color(0.95f, 0.78f, 0.28f, 1f);
                fimg.raycastTarget = false;

                // Dusk Bell marker at 16:00 (10/12 of daytime = 0.8333)
                var duskGO = new GameObject("DuskMarker", typeof(RectTransform), typeof(Image));
                duskGO.transform.SetParent(trackGO.transform, false);
                var drt = duskGO.GetComponent<RectTransform>();
                drt.anchorMin = new Vector2(0.8333f, 0f);
                drt.anchorMax = new Vector2(0.8333f, 1f);
                drt.pivot = new Vector2(0.5f, 0.5f);
                drt.sizeDelta = new Vector2(2f, 2f);
                var dimg = duskGO.GetComponent<Image>();
                dimg.color = new Color(1f, 0.45f, 0.2f, 0.95f);
                dimg.raycastTarget = false;

                trackTr = trackGO.transform;
            }

            dayProgressTrackGO = trackTr.gameObject;
            var fillChild = trackTr.Find("DayProgressFill");
            if (fillChild != null)
            {
                dayProgressFillRt = fillChild.GetComponent<RectTransform>();
                dayProgressFillImg = fillChild.GetComponent<Image>();
            }
        }

        private void EnsureActivityUIReferences()
        {
            if (activityCardRoot == null || activityHeaderBadgeText == null || activityDetailText == null)
            {
                var tmps = GetComponentsInChildren<TextMeshProUGUI>(true);
                foreach (var t in tmps)
                {
                    if (t.gameObject.name.Equals("ActivityHeader", System.StringComparison.OrdinalIgnoreCase)) activityHeaderBadgeText = t;
                    else if (t.gameObject.name.Equals("ActivityDetail", System.StringComparison.OrdinalIgnoreCase)) activityDetailText = t;
                }

                Transform existingCard = transform.Find("ActivityCard");
                if (existingCard != null)
                {
                    activityCardRoot = existingCard.gameObject;
                }
                else
                {
                    BuildProceduralActivityUI();
                }
            }
        }

        private void BuildProceduralActivityUI()
        {
            activityCardRoot = new GameObject("ActivityCard", typeof(RectTransform), typeof(Image));
            activityCardRoot.transform.SetParent(transform, false);
            RectTransform cardRt = activityCardRoot.GetComponent<RectTransform>();
            cardRt.anchorMin = new Vector2(0f, 0f);
            cardRt.anchorMax = new Vector2(1f, 0f);
            cardRt.pivot = new Vector2(0.5f, 1f);
            cardRt.anchoredPosition = new Vector2(0f, -8f);
            cardRt.sizeDelta = new Vector2(0f, 74f);

            Image bg = activityCardRoot.GetComponent<Image>();
            bg.sprite = ProceduralUIAssetCache.GetBeveledPanelSprite();
            bg.type = Image.Type.Sliced;
            bg.color = new Color(0.08f, 0.06f, 0.05f, 0.93f);

            GameObject headerObj = new GameObject("ActivityHeader", typeof(RectTransform), typeof(TextMeshProUGUI));
            headerObj.transform.SetParent(activityCardRoot.transform, false);
            RectTransform headerRt = headerObj.GetComponent<RectTransform>();
            headerRt.anchorMin = new Vector2(0.05f, 0.60f);
            headerRt.anchorMax = new Vector2(0.95f, 0.94f);
            headerRt.offsetMin = Vector2.zero;
            headerRt.offsetMax = Vector2.zero;
            activityHeaderBadgeText = headerObj.GetComponent<TextMeshProUGUI>();
            activityHeaderBadgeText.fontSize = 12f;
            activityHeaderBadgeText.fontStyle = FontStyles.Bold;
            activityHeaderBadgeText.color = new Color(1f, 0.78f, 0.20f);
            activityHeaderBadgeText.alignment = TextAlignmentOptions.Left;
            activityHeaderBadgeText.text = "ACTIVITY: 06:00 - 06:40";

            GameObject detailObj = new GameObject("ActivityDetail", typeof(RectTransform), typeof(TextMeshProUGUI));
            detailObj.transform.SetParent(activityCardRoot.transform, false);
            RectTransform detailRt = detailObj.GetComponent<RectTransform>();
            detailRt.anchorMin = new Vector2(0.05f, 0.08f);
            detailRt.anchorMax = new Vector2(0.95f, 0.60f);
            detailRt.offsetMin = Vector2.zero;
            detailRt.offsetMax = Vector2.zero;
            activityDetailText = detailObj.GetComponent<TextMeshProUGUI>();
            activityDetailText.fontSize = 11.5f;
            activityDetailText.color = new Color(0.95f, 0.96f, 0.98f);
            activityDetailText.textWrappingMode = TextWrappingModes.Normal;
            activityDetailText.overflowMode = TextOverflowModes.Ellipsis;
            activityDetailText.alignment = TextAlignmentOptions.TopLeft;
            activityDetailText.text = "Collect overnight harvest, sell, plant Taro/Corn + Sweet Potato";
        }

        private void CreateProceduralClockText(Transform parent)
        {
            GameObject clockObj = new GameObject("ClockText", typeof(RectTransform), typeof(TextMeshProUGUI));
            clockObj.transform.SetParent(parent, false);
            RectTransform clockRt = clockObj.GetComponent<RectTransform>();
            clockRt.anchorMin = new Vector2(0.58f, 0.50f);
            clockRt.anchorMax = new Vector2(0.95f, 0.94f);
            clockRt.offsetMin = Vector2.zero;
            clockRt.offsetMax = Vector2.zero;
            clockText = clockObj.GetComponent<TextMeshProUGUI>();
            clockText.fontSize = 18f;
            clockText.fontStyle = FontStyles.Bold;
            clockText.alignment = TextAlignmentOptions.Right;
            clockText.color = new Color(0.98f, 0.98f, 1f);
            clockText.text = "06:00";
        }

        private void BuildProceduralTrackerUI()
        {
            RectTransform rootRt = GetComponent<RectTransform>();
            if (rootRt == null)
                rootRt = gameObject.AddComponent<RectTransform>();

            rootRt.sizeDelta = new Vector2(340f, 90f);

            // Background Badge (Warm Dark-Oak container)
            GameObject badgeObj = new GameObject("TrackerBadge", typeof(RectTransform), typeof(Image));
            badgeObj.transform.SetParent(transform, false);
            RectTransform badgeRt = badgeObj.GetComponent<RectTransform>();
            badgeRt.anchorMin = Vector2.zero;
            badgeRt.anchorMax = Vector2.one;
            badgeRt.offsetMin = Vector2.zero;
            badgeRt.offsetMax = Vector2.zero;
            phaseBadgeBackground = badgeObj.GetComponent<Image>();
            phaseBadgeBackground.sprite = ProceduralUIAssetCache.GetBeveledPanelSprite();
            phaseBadgeBackground.type = Image.Type.Sliced;
            phaseBadgeBackground.color = dayBadgeColor;

            // Day Text (Top-left pill / tag)
            GameObject dayObj = new GameObject("DayText", typeof(RectTransform), typeof(TextMeshProUGUI));
            dayObj.transform.SetParent(badgeObj.transform, false);
            RectTransform dayRt = dayObj.GetComponent<RectTransform>();
            dayRt.anchorMin = new Vector2(0.05f, 0.52f);
            dayRt.anchorMax = new Vector2(0.32f, 0.92f);
            dayRt.offsetMin = Vector2.zero;
            dayRt.offsetMax = Vector2.zero;
            dayText = dayObj.GetComponent<TextMeshProUGUI>();
            dayText.fontSize = 13.5f;
            dayText.fontStyle = FontStyles.Bold;
            dayText.alignment = TextAlignmentOptions.Left;
            dayText.color = new Color(1f, 0.84f, 0.25f);
            int initialDay = DayNightTimeManager.Instance != null 
                ? DayNightTimeManager.Instance.CurrentDay 
                : (TimeManager.Instance != null ? TimeManager.Instance.currentDay : 1);
            dayText.text = $"DAY {initialDay}";
            dayObj.SetActive(true);

            // Phase Text (Adjacent to Day Text)
            GameObject phaseObj = new GameObject("PhaseText", typeof(RectTransform), typeof(TextMeshProUGUI));
            phaseObj.transform.SetParent(badgeObj.transform, false);
            RectTransform phaseRt = phaseObj.GetComponent<RectTransform>();
            phaseRt.anchorMin = new Vector2(0.32f, 0.52f);
            phaseRt.anchorMax = new Vector2(0.58f, 0.92f);
            phaseRt.offsetMin = Vector2.zero;
            phaseRt.offsetMax = Vector2.zero;
            phaseText = phaseObj.GetComponent<TextMeshProUGUI>();
            phaseText.fontSize = 13.5f;
            phaseText.fontStyle = FontStyles.Bold;
            phaseText.alignment = TextAlignmentOptions.Left;
            phaseText.color = new Color(0.95f, 0.96f, 0.98f);
            phaseText.text = "DAY";

            // Clock Text (Top-right: HH:mm)
            CreateProceduralClockText(badgeObj.transform);

            // Wave & Status Row (Bottom)
            GameObject waveObj = new GameObject("WaveText", typeof(RectTransform), typeof(TextMeshProUGUI));
            waveObj.transform.SetParent(badgeObj.transform, false);
            RectTransform waveRt = waveObj.GetComponent<RectTransform>();
            waveRt.anchorMin = new Vector2(0.05f, 0.08f);
            waveRt.anchorMax = new Vector2(0.60f, 0.44f);
            waveRt.offsetMin = Vector2.zero;
            waveRt.offsetMax = Vector2.zero;
            waveText = waveObj.GetComponent<TextMeshProUGUI>();
            waveText.fontSize = 11.5f;
            waveText.color = new Color(0.70f, 0.92f, 0.75f);
            waveText.alignment = TextAlignmentOptions.Left;
            waveText.text = "Safe & Farming";

            GameObject enemyObj = new GameObject("EnemyText", typeof(RectTransform), typeof(TextMeshProUGUI));
            enemyObj.transform.SetParent(badgeObj.transform, false);
            RectTransform enemyRt = enemyObj.GetComponent<RectTransform>();
            enemyRt.anchorMin = new Vector2(0.60f, 0.08f);
            enemyRt.anchorMax = new Vector2(0.95f, 0.44f);
            enemyRt.offsetMin = Vector2.zero;
            enemyRt.offsetMax = Vector2.zero;
            enemiesText = enemyObj.GetComponent<TextMeshProUGUI>();
            enemiesText.fontSize = 11.5f;
            enemiesText.color = new Color(1f, 0.45f, 0.45f);
            enemiesText.alignment = TextAlignmentOptions.Right;
            enemiesText.text = "";
        }
    }
}
