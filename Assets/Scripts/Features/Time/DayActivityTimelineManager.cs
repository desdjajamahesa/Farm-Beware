using System;
using UnityEngine;
using FarmBeware.Core.Runtime;
using FeaturesRendering.Lighting;

namespace FeaturesTime
{
    /// <summary>
    /// Daily activity entry model based on the 18-minute timeline (06:00 - 18:00).
    /// </summary>
    [System.Serializable]
    public struct DayActivityEntry
    {
        public float startHour;
        public float endHour;
        public string timeRangeText;
        public string activityDescription;

        public DayActivityEntry(float startHour, float endHour, string timeRangeText, string activityDescription)
        {
            this.startHour = startHour;
            this.endHour = endHour;
            this.timeRangeText = timeRangeText;
            this.activityDescription = activityDescription;
        }
    }

    /// <summary>
    /// Manages the 18-minute daytime activity timeline (Day Phase Timeline).
    /// Emits daily activity change notifications and maintains the active
    /// activity status on the HUD uninterrupted throughout the day phase.
    /// </summary>
    [DisallowMultipleComponent]
    public class DayActivityTimelineManager : SingletonBehaviour<DayActivityTimelineManager>
    {
        public static DayActivityTimelineManager Instance
        {
            get => RawInstance;
            private set => RawInstance = value;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState() { ResetSingletonState(); cachedChimeClip = null; }

        public event Action<DayActivityEntry> OnActivityChanged;

        private static readonly DayActivityEntry[] Activities = new DayActivityEntry[]
        {
            new DayActivityEntry(6.0f, 6.6667f, "06:00 - 06:40", "Collect overnight harvest, sell, plant Taro/Corn + Sweet Potato"),
            new DayActivityEntry(6.6667f, 8.0f, "06:40 - 08:00", "Fetch water, start the pot (cooking runs in the background)"),
            new DayActivityEntry(8.0f, 10.3333f, "08:00 - 10:20", "Upgrade at the Workbench, trade"),
            new DayActivityEntry(10.3333f, 11.0f, "10:20 - 11:00", "Sweet Potato cycle 1 ripens: harvest, sell, replant"),
            new DayActivityEntry(11.0f, 14.3333f, "11:00 - 14:20", "Cook food, upgrade, expand"),
            new DayActivityEntry(14.3333f, 15.0f, "14:20 - 15:00", "Sweet Potato cycle 2 ripens: harvest, replant"),
            new DayActivityEntry(15.0f, 16.0f, "15:00 - 16:00", "Prepare battle foods, check water"),
            new DayActivityEntry(16.0f, 16.3333f, "16:00 - 16:20", "Dusk bell DING DONG (3 minutes until nightfall!)"),
            new DayActivityEntry(16.3333f, 17.0f, "16:20 - 17:00", "Taro/Corn ripen: harvest, sell, replant"),
            new DayActivityEntry(17.0f, 18.0f, "17:00 - 18:00", "Go home, eat buff food, go to bed")
        };

        private int currentActivityIndex = -1;
        public DayActivityEntry CurrentActivity => (currentActivityIndex >= 0 && currentActivityIndex < Activities.Length)
            ? Activities[currentActivityIndex]
            : Activities[0];

        private AudioSource audioSource;
        private static AudioClip cachedChimeClip;

        private void Awake()
        {
            if (!ClaimSingleton(persistAcrossScenes: false, destroyGameObjectOnDuplicate: false)) return;

            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0f;
            audioSource.volume = 0.65f;
        }

        private void Start()
        {
            EvaluateCurrentActivity(forceNotify: true);
        }

        private void OnEnable()
        {
            if (DayNightTimeManager.Instance != null)
            {
                DayNightTimeManager.Instance.OnMinuteChanged += HandleMinuteChanged;
                DayNightTimeManager.Instance.OnHourChanged += HandleHourChanged;
                DayNightTimeManager.Instance.OnTimePhaseChanged += HandlePhaseChanged;
            }
        }

        private void OnDisable()
        {
            if (DayNightTimeManager.Instance != null)
            {
                DayNightTimeManager.Instance.OnMinuteChanged -= HandleMinuteChanged;
                DayNightTimeManager.Instance.OnHourChanged -= HandleHourChanged;
                DayNightTimeManager.Instance.OnTimePhaseChanged -= HandlePhaseChanged;
            }
        }

        private void HandleMinuteChanged(int minute)
        {
            EvaluateCurrentActivity(forceNotify: false);
        }

        private void HandleHourChanged(int hour)
        {
            EvaluateCurrentActivity(forceNotify: false);
        }

        private void HandlePhaseChanged(EnvironmentPhase phase)
        {
            if (phase == EnvironmentPhase.Day)
            {
                currentActivityIndex = -1;
                EvaluateCurrentActivity(forceNotify: true);
            }
        }

        public void EvaluateCurrentActivity(bool forceNotify = false)
        {
            if (DayNightTimeManager.Instance == null) return;

            // Evaluate during daytime and dusk hours (skip Night Brawl)
            if (DayNightTimeManager.Instance.CurrentPhase == EnvironmentPhase.Night)
                return;

            float currentHour = DayNightTimeManager.Instance.CurrentHour;
            int matchedIndex = -1;

            for (int i = 0; i < Activities.Length; i++)
            {
                if (currentHour >= Activities[i].startHour && currentHour < Activities[i].endHour)
                {
                    matchedIndex = i;
                    break;
                }
            }

            if (matchedIndex < 0)
            {
                // Fallback boundary clamp
                matchedIndex = currentHour >= 18.0f ? Activities.Length - 1 : 0;
            }

            if (matchedIndex != currentActivityIndex || forceNotify)
            {
                currentActivityIndex = matchedIndex;
                DayActivityEntry active = Activities[currentActivityIndex];

                OnActivityChanged?.Invoke(active);

                if (!forceNotify)
                {
                    NotifyPlayerOfNewActivity(active);
                }
            }
        }

        private void NotifyPlayerOfNewActivity(DayActivityEntry entry)
        {
            // 1. Play pleasant melodic chime
            PlayActivityChime();

            // 2. Spawn alert toast notification on screen
            var floatingText = ServiceLocator.Resolve<IFloatingTextService>();
            var player = ServiceLocator.Resolve<IPlayerContext>();
            if (floatingText != null && player != null && player.Transform != null)
            {
                floatingText.SpawnText(
                    player.Transform.position + Vector3.up * 1.8f,
                    $"[{entry.timeRangeText}] {entry.activityDescription}",
                    new Color(1f, 0.85f, 0.35f));
            }

            Debug.Log($"[DayActivityTimelineManager] 📋 New Activity [{entry.timeRangeText}]: {entry.activityDescription}");
        }

        private void PlayActivityChime()
        {
            if (audioSource == null) return;

            if (cachedChimeClip == null)
            {
                cachedChimeClip = CreateProceduralChimeClip();
            }

            if (cachedChimeClip != null)
            {
                audioSource.PlayOneShot(cachedChimeClip, 0.65f);
            }
        }

        /// <summary>
        /// Generates a pleasant two-tone musical chime (G5 -> C6 ascending interval).
        /// </summary>
        private static AudioClip CreateProceduralChimeClip() =>
            ProceduralAudioSynth.CreateBellSequence(
                "ProceduralActivityChime",
                new[] { 0.0f, 0.22f },
                new[] { 783.99f, 1046.50f },
                new[] { 1f, 2f, 3f },
                new[] { 0.50f, 0.18f, 0.08f },
                maxNoteDuration: 0.85f,
                expDecayRate: 4.0f,
                strikeGain: 0.40f,
                totalDuration: 1.2f);
    }
}
