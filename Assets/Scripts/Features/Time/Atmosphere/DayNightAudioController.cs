using System.Collections;
using FarmBeware.Core.Runtime;
using UnityEngine;

namespace FeaturesTime.Atmosphere
{
    /// <summary>
    /// Manages ambient environmental audio between Day and Night.
    /// Supports smooth crossfading between audio sources.
    /// Provides procedural audio fallbacks (ambient breeze and horror drone) when no audio clip is assigned.
    /// </summary>
    public class DayNightAudioController : MonoBehaviour
    {
        public static DayNightAudioController Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Instance = null;
        }

        [Header("Audio Clips (Opsional)")]
        [SerializeField] private AudioClip dayAmbienceClip;
        [SerializeField] private AudioClip nightAmbienceClip;
        [SerializeField] private AudioClip duskBellClip;

        [Header("Procedural Fallback")]
        [Tooltip("Jika true dan audio clip kosong, akan menghasilkan audio sintetis latar. Default false agar tidak memunculkan suara berisik/desis kipas.")]
        [SerializeField] private bool enableProceduralFallback = false;

        [Header("Volume Settings")]
        [Range(0f, 1f)]
        [SerializeField] private float maxVolume = 0.5f;
        [SerializeField] private float crossfadeDuration = 3.0f;
        [Range(0f, 1f)]
        [SerializeField] private float bellVolume = 0.85f;

        private AudioSource daySource;
        private AudioSource nightSource;
        private AudioSource bellSource;
        private Coroutine crossfadeCoroutine;

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }
            else if (Instance != this)
            {
                Destroy(this);
                return;
            }

            daySource = gameObject.AddComponent<AudioSource>();
            daySource.loop = true;
            daySource.playOnAwake = false;
            daySource.spatialBlend = 0f; // 2D background ambience

            nightSource = gameObject.AddComponent<AudioSource>();
            nightSource.loop = true;
            nightSource.playOnAwake = false;
            nightSource.spatialBlend = 0f;

            bellSource = gameObject.AddComponent<AudioSource>();
            bellSource.loop = false;
            bellSource.playOnAwake = false;
            bellSource.spatialBlend = 0f;

            // Setup clips
            if (dayAmbienceClip != null)
            {
                daySource.clip = dayAmbienceClip;
            }
            else if (enableProceduralFallback)
            {
                daySource.clip = CreateProceduralDayClip();
            }

            if (nightAmbienceClip != null)
            {
                nightSource.clip = nightAmbienceClip;
            }
            else if (enableProceduralFallback)
            {
                nightSource.clip = CreateProceduralNightClip();
            }

            if (duskBellClip == null)
            {
                duskBellClip = CreateProceduralDuskBellClip();
            }
            bellSource.clip = duskBellClip;
        }

        private void Start()
        {
            if (daySource.clip != null) daySource.Play();
            if (nightSource.clip != null) nightSource.Play();

            bool isNight = (TimeManager.Instance != null && TimeManager.Instance.currentPhase == TimeManager.DayPhase.Night);
            daySource.volume = (isNight || daySource.clip == null) ? 0f : maxVolume;
            nightSource.volume = (!isNight || nightSource.clip == null) ? 0f : maxVolume;
        }

        private void OnEnable()
        {
            if (TimeManager.Instance != null)
            {
                TimeManager.Instance.OnPhaseChanged += HandlePhaseChanged;
            }

            if (DayNightTimeManager.Instance != null)
            {
                DayNightTimeManager.Instance.OnDuskWarning += PlayDuskBell;
            }
        }

        private void OnDisable()
        {
            if (TimeManager.Instance != null)
            {
                TimeManager.Instance.OnPhaseChanged -= HandlePhaseChanged;
            }

            if (DayNightTimeManager.Instance != null)
            {
                DayNightTimeManager.Instance.OnDuskWarning -= PlayDuskBell;
            }
        }

        private void OnDestroy()
        {
            if (crossfadeCoroutine != null)
            {
                StopCoroutine(crossfadeCoroutine);
                crossfadeCoroutine = null;
            }
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public void SuspendAmbienceForCutscene(float fadeDuration = 0.35f)
        {
            if (crossfadeCoroutine != null)
            {
                StopCoroutine(crossfadeCoroutine);
                crossfadeCoroutine = null;
            }

            if (fadeDuration <= 0.01f || !isActiveAndEnabled)
            {
                if (daySource != null) daySource.volume = 0f;
                if (nightSource != null) nightSource.volume = 0f;
                return;
            }

            crossfadeCoroutine = StartCoroutine(UnscaledVolumeFadeRoutine(0f, 0f, fadeDuration));
        }

        public void CrossfadeResumeAmbience(float fadeDuration = 1.2f)
        {
            if (crossfadeCoroutine != null)
            {
                StopCoroutine(crossfadeCoroutine);
                crossfadeCoroutine = null;
            }

            var timeService = FarmBeware.Core.Runtime.ServiceLocator.Resolve<FarmBeware.Core.Runtime.ITimeService>();
            bool isNight;
            if (timeService != null)
            {
                isNight = timeService.IsNight;
            }
            else
            {
                var legacyTime = FindFirstObjectByType<TimeManager>(FindObjectsInactive.Include);
                isNight = legacyTime != null && legacyTime.currentPhase == TimeManager.DayPhase.Night;
            }
            float targetDay = (isNight || daySource == null || daySource.clip == null) ? 0f : maxVolume;
            float targetNight = (!isNight || nightSource == null || nightSource.clip == null) ? 0f : maxVolume;

            if (fadeDuration <= 0.01f || !isActiveAndEnabled)
            {
                if (daySource != null) daySource.volume = targetDay;
                if (nightSource != null) nightSource.volume = targetNight;
                return;
            }

            crossfadeCoroutine = StartCoroutine(UnscaledVolumeFadeRoutine(targetDay, targetNight, fadeDuration));
        }

        private IEnumerator UnscaledVolumeFadeRoutine(float targetDayVol, float targetNightVol, float duration)
        {
            float startDayVol = daySource != null ? daySource.volume : 0f;
            float startNightVol = nightSource != null ? nightSource.volume : 0f;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, duration));
                if (daySource != null) daySource.volume = Mathf.Lerp(startDayVol, targetDayVol, t);
                if (nightSource != null) nightSource.volume = Mathf.Lerp(startNightVol, targetNightVol, t);
                yield return null;
            }

            if (daySource != null) daySource.volume = targetDayVol;
            if (nightSource != null) nightSource.volume = targetNightVol;
            crossfadeCoroutine = null;
        }

        public void PlayDuskBell()
        {
            if (bellSource == null) return;
            if (bellSource.clip != null)
            {
                bellSource.PlayOneShot(bellSource.clip, bellVolume);
                Debug.Log("[DayNightAudioController] 🔔 Dusk Bell Chime played (DING DONG DING DONG)");
            }
        }

        private void HandlePhaseChanged(TimeManager.DayPhase newPhase)
        {
            if (crossfadeCoroutine != null)
                StopCoroutine(crossfadeCoroutine);

            crossfadeCoroutine = StartCoroutine(CrossfadeRoutine(newPhase == TimeManager.DayPhase.Night));
        }

        public void ApplyInstant(TimeManager.DayPhase phase)
        {
            if (crossfadeCoroutine != null)
            {
                StopCoroutine(crossfadeCoroutine);
                crossfadeCoroutine = null;
            }

            bool isNight = (phase == TimeManager.DayPhase.Night);
            if (daySource != null) daySource.volume = (isNight || daySource.clip == null) ? 0f : maxVolume;
            if (nightSource != null) nightSource.volume = (!isNight || nightSource.clip == null) ? 0f : maxVolume;
        }

        private IEnumerator CrossfadeRoutine(bool toNight)
        {
            float targetDayVol = toNight ? 0f : maxVolume;
            float targetNightVol = toNight ? maxVolume : 0f;

            float startDayVol = daySource.volume;
            float startNightVol = nightSource.volume;

            float elapsed = 0f;
            while (elapsed < crossfadeDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / crossfadeDuration);

                daySource.volume = Mathf.Lerp(startDayVol, targetDayVol, t);
                nightSource.volume = Mathf.Lerp(startNightVol, targetNightVol, t);

                yield return null;
            }

            daySource.volume = targetDayVol;
            nightSource.volume = targetNightVol;
            crossfadeCoroutine = null;
        }

        // --- PROCEDURAL AUDIO FALLBACKS ---
        private static AudioClip CreateProceduralDayClip() =>
            ProceduralAudioSynth.CreatePinkNoiseLoop(
                "ProceduralDayAmbience", 3f, ProceduralAudioSynth.StandardSampleRate,
                0.99886f, 0.99332f, 0.96900f,
                0.0555179f, 0.0750759f, 0.1538520f, 0.5362f,
                0.04f);

        private static AudioClip CreateProceduralNightClip() =>
            ProceduralAudioSynth.Synthesize("ProceduralNightHorrorDrone", 4f, ProceduralAudioSynth.StandardSampleRate, (t, _) =>
            {
                float freq1 = 55f + Mathf.Sin(t * 1.5f) * 3f;
                return Mathf.Sin(2f * Mathf.PI * freq1 * t) * 0.08f + Mathf.Sin(2f * Mathf.PI * 58.5f * t) * 0.05f;
            });

        private static AudioClip CreateProceduralDuskBellClip() =>
            ProceduralAudioSynth.CreateBellSequence(
                "ProceduralDuskBellChime",
                new[] { 0.0f, 0.75f, 1.50f, 2.25f },
                new[] { 659.25f, 523.25f, 587.33f, 392.00f },
                new[] { 1.0f, 1.2f, 1.5f, 2.0f, 2.75f },
                new[] { 0.40f, 0.25f, 0.15f, 0.12f, 0.08f },
                maxNoteDuration: 3.0f,
                expDecayRate: 2.8f,
                strikeGain: 0.45f,
                totalDuration: 4.2f,
                normalizePeak: true,
                peakTarget: 0.85f);
    }
}
