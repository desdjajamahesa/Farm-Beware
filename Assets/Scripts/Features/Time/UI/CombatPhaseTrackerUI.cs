using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using FarmBeware.Core.Runtime;
using FeaturesCommon.UI;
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
        [SerializeField] private Color dayBadgeColor = new Color(0.094f, 0.082f, 0.071f, 0.90f); // Warm Dark Charcoal
        [SerializeField] private Color nightBadgeColor = new Color(0.15f, 0.06f, 0.07f, 0.92f); // Deep Crimson Charcoal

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
        private static readonly WaitForSeconds WaitPulsePause = new WaitForSeconds(0.1f);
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

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _instance = null;
        }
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
            // Normalize legacy scene-serialized fill colors to unified warm dark charcoal / crimson charcoal
            if (dayBadgeColor.r > 0.45f || dayBadgeColor.b < 0.06f)
            {
                dayBadgeColor = new Color(0.094f, 0.082f, 0.071f, 0.90f);
            }
            if (nightBadgeColor.r > 0.45f || nightBadgeColor.a > 0.93f)
            {
                nightBadgeColor = new Color(0.15f, 0.06f, 0.07f, 0.92f);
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
                string nextHeader = $"ACTIVITY • {entry.timeRangeText}";
                if (!string.Equals(activityHeaderBadgeText.text, nextHeader, StringComparison.Ordinal))
                {
                    activityHeaderBadgeText.text = nextHeader;
                }
            }
            if (activityDetailText != null)
            {
                if (!string.Equals(activityDetailText.text, entry.activityDescription, StringComparison.Ordinal))
                {
                    activityDetailText.text = entry.activityDescription;
                }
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
                dayText.color = isNight ? new Color(1f, 0.58f, 0.58f) : new Color(0.902f, 0.773f, 0.529f, 1f);
            }

            if (phaseText != null)
            {
                phaseText.text = isNight ? "NIGHT" : string.Empty;
                phaseText.color = isNight ? new Color(1f, 0.52f, 0.52f) : new Color(0.957f, 0.945f, 0.918f, 0.85f);
            }

            if (clockText != null)
            {
                clockText.color = isNight ? new Color(1f, 0.88f, 0.88f) : new Color(0.957f, 0.945f, 0.918f, 1f);
            }

            if (phaseBadgeBackground != null)
            {
                phaseBadgeBackground.color = isNight ? nightBadgeColor : dayBadgeColor;
            }
            if (phaseBadgeOutline != null)
            {
                phaseBadgeOutline.effectColor = isNight
                    ? new Color(0.90f, 0.30f, 0.32f, 0.90f)
                    : new Color(0.722f, 0.596f, 0.345f, 0.88f);
            }
            if (phaseAccentBar != null)
            {
                phaseAccentBar.gameObject.SetActive(false);
            }
            if (phaseIconImage != null)
            {
                phaseIconImage.sprite = isNight
                    ? ProceduralUIAssetCache.GetMoonIconSprite()
                    : ProceduralUIAssetCache.GetSunIconSprite();
                phaseIconImage.color = isNight
                    ? new Color(0.75f, 0.86f, 1f, 1f)
                    : new Color(0.902f, 0.773f, 0.529f, 1f);
            }

            float curHour = DayNightTimeManager.Instance != null ? DayNightTimeManager.Instance.CurrentHour : 6f;
            UpdateDaylightProgressBar(curHour, isNight);

            if (waveText != null)
            {
                if (isNight)
                {
                    waveText.gameObject.SetActive(true);
                    waveText.text = totalWaves > 1 ? $"Wave {currentWave} / {totalWaves}" : "Beware of Monsters!";
                    waveText.color = new Color(1f, 0.72f, 0.72f);
                }
                else
                {
                    waveText.gameObject.SetActive(true);
                    waveText.text = "Safe & Farming";
                    waveText.color = new Color(0.957f, 0.945f, 0.918f, 0.92f);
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
                yield return WaitPulsePause;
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
            Color borderGold = new Color(0.722f, 0.596f, 0.345f, 0.88f);
            Color cardCharcoal = dayBadgeColor;
            Color warmGoldText = new Color(0.902f, 0.773f, 0.529f, 1f);
            Color ivoryText = new Color(0.957f, 0.945f, 0.918f, 1f);

            if (TryGetComponent<RectTransform>(out var rootRt))
            {
                ProceduralUIFactory.SetAnchoredRect(rootRt,
                    Vector2.one, Vector2.one, Vector2.one,
                    new Vector2(-20f, -20f), new Vector2(272f, 82f));
            }

            if (phaseBadgeBackground != null)
            {
                ProceduralUIFactory.ApplyRoundedBorderedCardStyle(
                    phaseBadgeBackground, cardCharcoal, borderGold, borderThickness: 1.6f, addShadow: true);
                phaseBadgeOutlineTarget = phaseBadgeBackground;
                phaseBadgeBackground.TryGetComponent<Outline>(out phaseBadgeOutline);

                Transform badgeTr = phaseBadgeBackground.transform;
                EnsureTrackerDecorations(badgeTr);
            }

            if (dayText != null)
            {
                var rt = dayText.rectTransform;
                rt.anchorMin = new Vector2(0.17f, 0.52f);
                rt.anchorMax = new Vector2(0.54f, 0.90f);
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                dayText.fontSize = 15.5f;
                dayText.fontStyle = FontStyles.Bold;
                dayText.color = warmGoldText;
                dayText.alignment = TextAlignmentOptions.Left;
            }

            if (phaseText != null)
            {
                var rt = phaseText.rectTransform;
                rt.anchorMin = new Vector2(0.42f, 0.54f);
                rt.anchorMax = new Vector2(0.58f, 0.90f);
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                phaseText.fontSize = 11.5f;
                phaseText.fontStyle = FontStyles.Bold;
            }

            if (clockText != null)
            {
                var rt = clockText.rectTransform;
                rt.anchorMin = new Vector2(0.54f, 0.44f);
                rt.anchorMax = new Vector2(0.94f, 0.92f);
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                clockText.fontSize = 24f;
                clockText.fontStyle = FontStyles.Bold;
                clockText.color = ivoryText;
                clockText.alignment = TextAlignmentOptions.Right;
                if (!clockText.TryGetComponent<Outline>(out var clkOutline))
                {
                    clkOutline = clockText.gameObject.AddComponent<Outline>();
                }
                clkOutline.effectColor = new Color(0.04f, 0.03f, 0.02f, 0.95f);
                clkOutline.effectDistance = new Vector2(1.2f, -1.2f);
            }

            if (waveText != null)
            {
                var rt = waveText.rectTransform;
                rt.anchorMin = new Vector2(0.17f, 0.18f);
                rt.anchorMax = new Vector2(0.62f, 0.50f);
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                waveText.fontSize = 12f;
                waveText.fontStyle = FontStyles.Bold;
                waveText.color = new Color(0.957f, 0.945f, 0.918f, 0.92f);
                waveText.alignment = TextAlignmentOptions.Left;
            }

            if (enemiesText != null)
            {
                var rt = enemiesText.rectTransform;
                rt.anchorMin = new Vector2(0.60f, 0.18f);
                rt.anchorMax = new Vector2(0.94f, 0.46f);
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                enemiesText.fontSize = 11.5f;
                enemiesText.fontStyle = FontStyles.Bold;
                enemiesText.alignment = TextAlignmentOptions.Right;
            }

            if (activityCardRoot != null)
            {
                if (activityCardRoot.TryGetComponent<RectTransform>(out var actRt))
                {
                    // Row 1 Left: 12px left of Day & Clock Card, flush top-Y and matching 82px height
                    ProceduralUIFactory.SetAnchoredRect(actRt,
                        new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(1f, 1f),
                        new Vector2(-12f, 0f), new Vector2(284f, 82f));
                }
                if (activityCardRoot.TryGetComponent<Image>(out var actImg))
                {
                    ProceduralUIFactory.ApplyRoundedBorderedCardStyle(
                        actImg, cardCharcoal, borderGold, borderThickness: 1.6f, addShadow: true);
                }

                Transform actAccent = activityCardRoot.transform.Find("ActivityAccentBar");
                if (actAccent != null)
                {
                    actAccent.gameObject.SetActive(false);
                }
            }

            if (activityHeaderBadgeText != null)
            {
                var rt = activityHeaderBadgeText.rectTransform;
                rt.anchorMin = new Vector2(0.055f, 0.60f);
                rt.anchorMax = new Vector2(0.945f, 0.92f);
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                activityHeaderBadgeText.fontSize = 12f;
                activityHeaderBadgeText.fontStyle = FontStyles.Bold;
                activityHeaderBadgeText.color = warmGoldText;
                activityHeaderBadgeText.alignment = TextAlignmentOptions.Left;
            }

            if (activityDetailText != null)
            {
                var rt = activityDetailText.rectTransform;
                rt.anchorMin = new Vector2(0.055f, 0.10f);
                rt.anchorMax = new Vector2(0.945f, 0.58f);
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                activityDetailText.fontSize = 12.5f;
                activityDetailText.lineSpacing = 2f;
                activityDetailText.color = ivoryText;
                activityDetailText.textWrappingMode = TextWrappingModes.Normal;
                activityDetailText.overflowMode = TextOverflowModes.Ellipsis;
                activityDetailText.alignment = TextAlignmentOptions.TopLeft;
            }
        }

        private void EnsureTrackerDecorations(Transform badgeTr)
        {
            Transform accentTr = badgeTr.Find("PhaseAccentBar");
            if (accentTr != null)
            {
                phaseAccentBar = accentTr.GetComponent<Image>();
                accentTr.gameObject.SetActive(false);
            }

            Transform iconTr = badgeTr.Find("PhaseIcon");
            phaseIconImage = iconTr != null
                ? iconTr.GetComponent<Image>()
                : ProceduralUIFactory.CreateImage("PhaseIcon", badgeTr, new Vector2(0f, 0.54f), new Vector2(0f, 0.54f), preserveAspect: true, raycastTarget: false);
            if (phaseIconImage != null)
            {
                ProceduralUIFactory.SetAnchoredRect(phaseIconImage.rectTransform,
                    new Vector2(0f, 0.54f), new Vector2(0f, 0.54f), new Vector2(0f, 0.5f),
                    new Vector2(14f, 0f), new Vector2(26f, 26f));
                phaseIconImage.sprite = ProceduralUIAssetCache.GetSunIconSprite();
                phaseIconImage.preserveAspect = true;
                phaseIconImage.color = new Color(0.902f, 0.773f, 0.529f, 1f);
                phaseIconImage.raycastTarget = false;
            }

            Transform trackTr = badgeTr.Find("DayProgressTrack");
            if (trackTr == null)
            {
                Sprite barSprite = ProceduralUIAssetCache.GetRoundedBarSprite();
                var trackImg = ProceduralUIFactory.CreateImage("DayProgressTrack", badgeTr, new Vector2(0.05f, 0.08f), new Vector2(0.95f, 0.08f), raycastTarget: false);
                ProceduralUIFactory.SetAnchoredRect(trackImg.rectTransform, new Vector2(0.05f, 0.08f), new Vector2(0.95f, 0.08f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 3f));
                trackImg.sprite = barSprite;
                trackImg.type = Image.Type.Sliced;
                trackImg.color = new Color(0.04f, 0.03f, 0.02f, 0.85f);

                var fimg = ProceduralUIFactory.CreateImage("DayProgressFill", trackImg.transform, Vector2.zero, new Vector2(0f, 1f), raycastTarget: false);
                fimg.sprite = barSprite;
                fimg.type = Image.Type.Sliced;
                fimg.color = new Color(0.902f, 0.773f, 0.529f, 1f);

                // Dusk Bell marker at 16:00 (10/12 of daytime = 0.8333)
                var dimg = ProceduralUIFactory.CreateImage("DuskMarker", trackImg.transform, new Vector2(0.8333f, 0f), new Vector2(0.8333f, 1f), raycastTarget: false);
                ProceduralUIFactory.SetAnchoredRect(dimg.rectTransform, new Vector2(0.8333f, 0f), new Vector2(0.8333f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2f, 2f));
                dimg.color = new Color(1f, 0.45f, 0.2f, 0.95f);

                trackTr = trackImg.transform;
            }
            else if (trackTr.TryGetComponent<RectTransform>(out var existingTrt))
            {
                existingTrt.anchorMin = new Vector2(0.05f, 0.08f);
                existingTrt.anchorMax = new Vector2(0.95f, 0.08f);
                existingTrt.sizeDelta = new Vector2(0f, 3f);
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
            activityCardRoot = ProceduralUIFactory.CreatePanel("ActivityCard", transform, new Vector2(0f, 1f), new Vector2(0f, 1f), dayBadgeColor);
            ProceduralUIFactory.SetAnchoredRect(activityCardRoot.GetComponent<RectTransform>(),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(-12f, 0f), new Vector2(284f, 82f));
            Image bg = activityCardRoot.GetComponent<Image>();
            bg.sprite = ProceduralUIAssetCache.GetBeveledPanelSprite();
            bg.type = Image.Type.Sliced;

            activityHeaderBadgeText = ProceduralUIFactory.CreateLabel("ActivityHeader", activityCardRoot.transform,
                new Vector2(0.055f, 0.60f), new Vector2(0.945f, 0.92f), "ACTIVITY • 06:00 - 06:40",
                12f, new Color(0.902f, 0.773f, 0.529f, 1f), TextAlignmentOptions.Left, FontStyles.Bold, wordWrap: false);

            activityDetailText = ProceduralUIFactory.CreateLabel("ActivityDetail", activityCardRoot.transform,
                new Vector2(0.055f, 0.10f), new Vector2(0.945f, 0.58f), "Collect overnight harvest, sell, plant Taro/Corn + Sweet Potato",
                12.5f, new Color(0.957f, 0.945f, 0.918f, 1f), TextAlignmentOptions.TopLeft);
            activityDetailText.overflowMode = TextOverflowModes.Ellipsis;

            ApplyCohesiveTrackerStyling();
        }

        private void CreateProceduralClockText(Transform parent)
        {
            clockText = ProceduralUIFactory.CreateLabel("ClockText", parent,
                new Vector2(0.54f, 0.44f), new Vector2(0.94f, 0.92f), "06:00",
                24f, new Color(0.957f, 0.945f, 0.918f, 1f), TextAlignmentOptions.Right, FontStyles.Bold, wordWrap: false);
        }

        private void BuildProceduralTrackerUI()
        {
            RectTransform rootRt = ProceduralUIFactory.EnsureComponent<RectTransform>(gameObject);
            ProceduralUIFactory.SetAnchoredRect(rootRt, Vector2.one, Vector2.one, Vector2.one, new Vector2(-20f, -20f), new Vector2(272f, 82f));

            phaseBadgeBackground = ProceduralUIFactory.CreatePanel("TrackerBadge", transform, Vector2.zero, Vector2.one, dayBadgeColor).GetComponent<Image>();
            phaseBadgeBackground.sprite = ProceduralUIAssetCache.GetBeveledPanelSprite();
            phaseBadgeBackground.type = Image.Type.Sliced;

            int initialDay = DayNightTimeManager.Instance != null
                ? DayNightTimeManager.Instance.CurrentDay
                : (TimeManager.Instance != null ? TimeManager.Instance.currentDay : 1);
            dayText = ProceduralUIFactory.CreateLabel("DayText", phaseBadgeBackground.transform,
                new Vector2(0.17f, 0.52f), new Vector2(0.54f, 0.90f), $"DAY {initialDay}",
                15.5f, new Color(0.902f, 0.773f, 0.529f, 1f), TextAlignmentOptions.Left, FontStyles.Bold, wordWrap: false);

            phaseText = ProceduralUIFactory.CreateLabel("PhaseText", phaseBadgeBackground.transform,
                new Vector2(0.42f, 0.54f), new Vector2(0.58f, 0.90f), string.Empty,
                11.5f, new Color(0.957f, 0.945f, 0.918f, 0.85f), TextAlignmentOptions.Left, FontStyles.Bold, wordWrap: false);

            CreateProceduralClockText(phaseBadgeBackground.transform);

            waveText = ProceduralUIFactory.CreateLabel("WaveText", phaseBadgeBackground.transform,
                new Vector2(0.17f, 0.18f), new Vector2(0.62f, 0.50f), "Safe & Farming",
                12f, new Color(0.957f, 0.945f, 0.918f, 0.92f), TextAlignmentOptions.Left, wordWrap: false);

            enemiesText = ProceduralUIFactory.CreateLabel("EnemyText", phaseBadgeBackground.transform,
                new Vector2(0.60f, 0.18f), new Vector2(0.94f, 0.46f), "",
                11.5f, new Color(1f, 0.45f, 0.45f), TextAlignmentOptions.Right, wordWrap: false);
        }
    }
}
