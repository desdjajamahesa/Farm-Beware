using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using FeaturesTime;
using FeaturesRendering.Lighting;
using FarmBeware.Core.Runtime;

namespace FeaturesTime.Atmosphere
{
    /// <summary>
    /// Dynamically and cinematically manages URP 17 Post-Processing Volume for the 24-hour Day/Night cycle.
    /// Adheres to Clean Architecture, SOLID, zero polling (Event-Driven OOP), and zero GC.
    ///
    /// Controls URP Volume Profile components:
    /// - Tonemapping (ACES)
    /// - Bloom (Responsive threshold for monster rim light & projectiles)
    /// - ColorAdjustments (Exposure EV, Contrast, Saturation, Color Filter)
    /// - WhiteBalance (Temperature ~5500K warm day vs ~8000K cool blue night, Tint)
    /// - Vignette (Circular perimeter for survival action focus)
    /// </summary>
    [DisallowMultipleComponent]
    public class DayNightVolumeController : MonoBehaviour
    {
        #region Sub-Types & Preset Struct

        [Serializable]
        public struct VolumePhaseSettings
        {
            [Header("Tonemapping")]
            [Tooltip("Mode Tonemapping URP. Standar filmik industri: TonemappingMode.ACES.")]
            public TonemappingMode tonemappingMode;

            [Header("Bloom")]
            [Tooltip("Batas luminansi minimum untuk memicu bloom. Siang: ~1.5 - 1.8, Malam/Senja: ~0.8 - 1.0 (menangkap rim light MonsterFresnelLit).")]
            [Min(0f)] public float bloomThreshold;

            [Tooltip("Intensitas pendaran cahaya bloom.")]
            [Min(0f)] public float bloomIntensity;

            [Tooltip("Penyebaran (scatter) pendaran bloom (0 - 1).")]
            [Range(0f, 1f)] public float bloomScatter;

            [Header("Color Adjustments")]
            [Tooltip("Kompensasi eksposur dalam EV (0.0 EV untuk siang, -0.8 s/d -1.2 EV untuk malam).")]
            public float postExposure;

            [Tooltip("Kontras warna (-100 s/d 100).")]
            [Range(-100f, 100f)] public float contrast;

            [Tooltip("Saturasi warna (-100 s/d 100).")]
            [Range(-100f, 100f)] public float saturation;

            [Tooltip("Filter warna global.")]
            public Color colorFilter;

            [Header("White Balance")]
            [Tooltip("Suhu warna White Balance (-100 dingin/kebiruan s/d +100 hangat/kekuningan). Siang: ~0 s/d +10 (hangat ~5500K), Malam: ~ -20 s/d -30 (dingin ~8000K).")]
            [Range(-100f, 100f)] public float temperature;

            [Tooltip("Tint White Balance (-100 hijau s/d +100 magenta). Malam sedikit negatif untuk nuansa cyan/dingin.")]
            [Range(-100f, 100f)] public float tint;

            [Header("Vignette")]
            [Tooltip("Intensitas vignette perimeter layar (Siang: ~0.15 - 0.20, Malam: ~0.35 - 0.45 untuk kesan klaustrofobik).")]
            [Range(0f, 1f)] public float vignetteIntensity;

            [Tooltip("Kehalusan gradasi ke ujung layar.")]
            [Range(0f, 1f)] public float vignetteSmoothness;

            [Tooltip("Warna vignette.")]
            public Color vignetteColor;

            [Header("Lift Gamma Gain (Shadows Midtones Highlights)")]
            [Tooltip("Offset warna bayangan (Lift). Malam: offset indigo/safir untuk mencegah blacks crush.")]
            public Vector4 lift;

            [Tooltip("Pengaturan midtone (Gamma).")]
            public Vector4 gamma;

            [Tooltip("Pengaturan highlight (Gain).")]
            public Vector4 gain;
        }

        #endregion

        #region Serialized Fields

        [Header("Volume References")]
        [Tooltip("Volume URP utama yang dikontrol. Jika kosong, otomatis mencari Volume pada objek ini atau scene.")]
        [SerializeField] private Volume baseVolume;

        [Tooltip("Volume sekunder opsional (misal volume khusus horor/encounter malam). Jika ada, weight akan di-lerp 1.0 saat Night dan 0.0 saat fase lainnya.")]
        [SerializeField] private Volume nightVolume;

        [Header("Transition Settings")]
        [Tooltip("Durasi transisi interpolasi halus (lerp) dalam detik.")]
        [Min(0.1f)]
        [SerializeField] private float transitionDuration = 3.5f;

        [Tooltip("Kurva transisi visual organik (opsional). Jika tidak diisi, menggunakan kurva Mathf.SmoothStep.")]
        [SerializeField] private AnimationCurve transitionCurve;

        [Header("Phase Presets")]
        [SerializeField] private VolumePhaseSettings dawnSettings = CreateDefaultDawnSettings();
        [SerializeField] private VolumePhaseSettings daySettings = CreateDefaultDaySettings();
        [SerializeField] private VolumePhaseSettings duskSettings = CreateDefaultDuskSettings();
        [SerializeField] private VolumePhaseSettings nightSettings = CreateDefaultNightSettings();

        [Header("Combat Juice & Impact Settings")]
        [Tooltip("Jika aktif, otomatis mendengarkan event damage player untuk memicu getaran aberasi kromatik.")]
        [SerializeField] private bool bindPlayerDamageEvent = true;

        [Tooltip("Intensitas puncak getaran aberasi kromatik saat player terkena damage.")]
        [Range(0f, 1f)]
        [SerializeField] private float playerDamagePeakIntensity = 0.65f;

        [Tooltip("Durasi getaran aberasi kromatik player damage dalam detik.")]
        [Range(0.05f, 1f)]
        [SerializeField] private float playerDamageDuration = 0.30f;

        [Header("Runtime Debug View (Read-Only)")]
        [SerializeField] private EnvironmentPhase currentActivePhase = EnvironmentPhase.Day;
        [SerializeField] private bool isTransitioning = false;

        #endregion

        #region Singleton Accessor

        private static DayNightVolumeController _instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _instance = null;
        }

        public static DayNightVolumeController Instance
        {
            get
            {
                if (_instance == null)
                {
                    var found = FindObjectsByType<DayNightVolumeController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                    if (found != null && found.Length > 0)
                        _instance = found[0];
                }
                return _instance;
            }
            private set => _instance = value;
        }

        #endregion

        #region Private Cached Overrides & State

        private VolumeProfile _runtimeProfile;
        private Tonemapping _tonemapping;
        private Bloom _bloom;
        private ColorAdjustments _colorAdjustments;
        private WhiteBalance _whiteBalance;
        private Vignette _vignette;
        private ChromaticAberration _chromaticAberration;
        private LiftGammaGain _liftGammaGain;

        private Coroutine _transitionCoroutine;
        private Coroutine _impulseCoroutine;
        private IPlayerDamageNotifier _cachedPlayerStats;

        #endregion

        #region Public Properties

        public EnvironmentPhase CurrentActivePhase => currentActivePhase;
        public bool IsTransitioning => isTransitioning;
        public float TransitionDuration { get => transitionDuration; set => transitionDuration = Mathf.Max(0.1f, value); }
        public ChromaticAberration ChromaticAberrationOverride => _chromaticAberration;

        #endregion

        #region Factory Presets (Calibrated Defaults)

        public static VolumePhaseSettings CreateDefaultDawnSettings()
        {
            return new VolumePhaseSettings
            {
                tonemappingMode = TonemappingMode.ACES,
                bloomThreshold = 1.15f,
                bloomIntensity = 0.25f,
                bloomScatter = 0.65f,
                postExposure = -0.2f,
                contrast = 8f,
                saturation = 5f,
                colorFilter = new Color(1.0f, 0.95f, 0.90f),
                temperature = 8f,
                tint = 0f,
                vignetteIntensity = 0.18f,
                vignetteSmoothness = 0.35f,
                vignetteColor = Color.black,
                lift = Vector4.zero,
                gamma = Vector4.zero,
                gain = Vector4.one
            };
        }

        public static VolumePhaseSettings CreateDefaultDaySettings()
        {
            return new VolumePhaseSettings
            {
                tonemappingMode = TonemappingMode.ACES,
                bloomThreshold = 1.15f,
                bloomIntensity = 0.35f,
                bloomScatter = 0.70f,
                postExposure = 0.0f,
                contrast = 10f,
                saturation = 8f,
                colorFilter = Color.white,
                temperature = 5f,
                tint = 0f,
                vignetteIntensity = 0.16f,
                vignetteSmoothness = 0.35f,
                vignetteColor = Color.black,
                lift = Vector4.zero,
                gamma = Vector4.zero,
                gain = Vector4.one
            };
        }

        public static VolumePhaseSettings CreateDefaultDuskSettings()
        {
            return new VolumePhaseSettings
            {
                tonemappingMode = TonemappingMode.ACES,
                bloomThreshold = 1.05f,
                bloomIntensity = 0.30f,
                bloomScatter = 0.65f,
                postExposure = -0.4f,
                contrast = 12f,
                saturation = 12f,
                colorFilter = new Color(1.0f, 0.90f, 0.82f),
                temperature = 14f,
                tint = -2f,
                vignetteIntensity = 0.22f,
                vignetteSmoothness = 0.38f,
                vignetteColor = Color.black,
                lift = new Vector4(0.01f, 0.005f, 0.0f, 0.0f),
                gamma = Vector4.zero,
                gain = Vector4.one
            };
        }

        public static VolumePhaseSettings CreateDefaultNightSettings()
        {
            return new VolumePhaseSettings
            {
                tonemappingMode = TonemappingMode.ACES,
                bloomThreshold = 1.05f,
                bloomIntensity = 0.32f,
                bloomScatter = 0.65f,
                postExposure = -0.30f,
                contrast = 8f,
                saturation = 4f,
                colorFilter = new Color(0.92f, 0.95f, 1.0f),
                temperature = -14f,
                tint = -3f,
                vignetteIntensity = 0.22f,
                vignetteSmoothness = 0.35f,
                vignetteColor = Color.black,
                lift = new Vector4(0.015f, 0.025f, 0.065f, 0.0f),
                gamma = Vector4.zero,
                gain = Vector4.one
            };
        }

        #endregion

        #region Unity Lifecycle (Event-Driven Registration)

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }
            else if (Instance != this)
            {
                Debug.LogWarning("[DayNightVolumeController] Duplicate instance detected on " + gameObject.name);
            }

            ValidatePresetsIntegrity();
            CacheOverrides();
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void OnEnable()
        {
            // Subscribe to DayNightTimeManager.Instance.OnTimePhaseChanged
            if (DayNightTimeManager.Instance != null)
            {
                DayNightTimeManager.Instance.OnTimePhaseChanged += HandleTimePhaseChanged;
            }

            if (bindPlayerDamageEvent)
            {
                BindPlayerStats();
            }
        }

        private void OnDisable()
        {
            // Unsubscribe cleanly when disabled to prevent dangling delegates / memory leaks
            if (DayNightTimeManager.Instance != null)
            {
                DayNightTimeManager.Instance.OnTimePhaseChanged -= HandleTimePhaseChanged;
            }

            UnbindPlayerStats();

            if (_transitionCoroutine != null)
            {
                StopCoroutine(_transitionCoroutine);
                _transitionCoroutine = null;
                isTransitioning = false;
            }

            if (_impulseCoroutine != null)
            {
                StopCoroutine(_impulseCoroutine);
                _impulseCoroutine = null;
            }

            if (_chromaticAberration != null)
            {
                _chromaticAberration.intensity.value = 0f;
            }
        }

        private void Start()
        {
            if (bindPlayerDamageEvent && _cachedPlayerStats == null)
            {
                BindPlayerStats();
            }

            // Defensive resolution: ensure event is registered if DayNightTimeManager was not ready during Awake/OnEnable
            if (DayNightTimeManager.Instance != null)
            {
                DayNightTimeManager.Instance.OnTimePhaseChanged -= HandleTimePhaseChanged;
                DayNightTimeManager.Instance.OnTimePhaseChanged += HandleTimePhaseChanged;

                // Initial sync on active phase
                ApplyPhaseSettingsInstant(DayNightTimeManager.Instance.CurrentPhase);
            }
            else if (TimeManager.Instance != null)
            {
                // Compatibility fallback for legacy TimeManager
                EnvironmentPhase legacyPhase = TimeManager.Instance.currentPhase == TimeManager.DayPhase.Night
                    ? EnvironmentPhase.Night
                    : EnvironmentPhase.Day;
                ApplyPhaseSettingsInstant(legacyPhase);
            }
            else
            {
                ApplyPhaseSettingsInstant(EnvironmentPhase.Day);
            }
        }

        // ARCHITECTURE NOTE:
        // Update() IS EXPLICITLY OMITTED.
        // This component is purely event-driven with zero per-frame CPU polling.

        #endregion

        #region Profile & Overrides Caching (Zero GC & Profile Safety)

        private T GetOrAddOverride<T>() where T : VolumeComponent
        {
            if (!_runtimeProfile.TryGet(out T comp)) comp = _runtimeProfile.Add<T>(true);
            comp.active = true;
            return comp;
        }

        private void CacheOverrides()
        {
            if (baseVolume == null)
            {
                baseVolume = GetComponent<Volume>();
                if (baseVolume == null)
                    baseVolume = FindFirstObjectByType<Volume>();
            }

            if (baseVolume == null)
            {
                Debug.LogWarning("[DayNightVolumeController] No Volume component found to control.");
                return;
            }

            // Fetch runtime instanced profile (not sharedProfile) so modifications are safe and do not mutate disk assets
            _runtimeProfile = baseVolume.profile;
            if (_runtimeProfile == null)
            {
                Debug.LogWarning("[DayNightVolumeController] Volume does not have a valid profile.");
                return;
            }

            _tonemapping = GetOrAddOverride<Tonemapping>();
            _tonemapping.mode.overrideState = true;
            _tonemapping.mode.value = TonemappingMode.ACES;

            _bloom = GetOrAddOverride<Bloom>();
            _bloom.threshold.overrideState = _bloom.intensity.overrideState = _bloom.scatter.overrideState = true;

            _colorAdjustments = GetOrAddOverride<ColorAdjustments>();
            _colorAdjustments.postExposure.overrideState = _colorAdjustments.contrast.overrideState =
                _colorAdjustments.saturation.overrideState = _colorAdjustments.colorFilter.overrideState = true;

            _whiteBalance = GetOrAddOverride<WhiteBalance>();
            _whiteBalance.temperature.overrideState = _whiteBalance.tint.overrideState = true;

            _vignette = GetOrAddOverride<Vignette>();
            _vignette.intensity.overrideState = _vignette.smoothness.overrideState = _vignette.color.overrideState = true;

            _chromaticAberration = GetOrAddOverride<ChromaticAberration>();
            _chromaticAberration.intensity.overrideState = true;
            _chromaticAberration.intensity.value = 0f;

            _liftGammaGain = GetOrAddOverride<LiftGammaGain>();
            _liftGammaGain.lift.overrideState = _liftGammaGain.gamma.overrideState = _liftGammaGain.gain.overrideState = true;
        }

        private void ValidatePresetsIntegrity()
        {
            // Guard: if an older scene has empty/zero-reset presets
            if (daySettings.bloomThreshold <= 0.001f && daySettings.bloomIntensity <= 0.001f)
                daySettings = CreateDefaultDaySettings();

            if (nightSettings.bloomThreshold <= 0.001f && nightSettings.bloomIntensity <= 0.001f)
                nightSettings = CreateDefaultNightSettings();

            if (dawnSettings.bloomThreshold <= 0.001f && dawnSettings.bloomIntensity <= 0.001f)
                dawnSettings = CreateDefaultDawnSettings();

            if (duskSettings.bloomThreshold <= 0.001f && duskSettings.bloomIntensity <= 0.001f)
                duskSettings = CreateDefaultDuskSettings();
        }

        #endregion

        #region Event Handlers & Smooth Transition (Zero GC Coroutine)

        private void HandleTimePhaseChanged(EnvironmentPhase newPhase)
        {
            if (newPhase == currentActivePhase && !isTransitioning)
            {
                return;
            }

            if (_transitionCoroutine != null)
            {
                StopCoroutine(_transitionCoroutine);
                _transitionCoroutine = null;
            }

            if (transitionDuration <= 0.05f)
            {
                ApplyPhaseSettingsInstant(newPhase);
            }
            else
            {
                _transitionCoroutine = StartCoroutine(TransitionToPhaseRoutine(newPhase));
            }
        }

        private VolumePhaseSettings CaptureCurrentSettings(in VolumePhaseSettings fallback) => new VolumePhaseSettings
        {
            tonemappingMode = _tonemapping != null ? _tonemapping.mode.value : fallback.tonemappingMode,
            bloomThreshold = _bloom != null ? _bloom.threshold.value : fallback.bloomThreshold,
            bloomIntensity = _bloom != null ? _bloom.intensity.value : fallback.bloomIntensity,
            bloomScatter = _bloom != null ? _bloom.scatter.value : fallback.bloomScatter,
            postExposure = _colorAdjustments != null ? _colorAdjustments.postExposure.value : fallback.postExposure,
            contrast = _colorAdjustments != null ? _colorAdjustments.contrast.value : fallback.contrast,
            saturation = _colorAdjustments != null ? _colorAdjustments.saturation.value : fallback.saturation,
            colorFilter = _colorAdjustments != null ? _colorAdjustments.colorFilter.value : fallback.colorFilter,
            temperature = _whiteBalance != null ? _whiteBalance.temperature.value : fallback.temperature,
            tint = _whiteBalance != null ? _whiteBalance.tint.value : fallback.tint,
            vignetteIntensity = _vignette != null ? _vignette.intensity.value : fallback.vignetteIntensity,
            vignetteSmoothness = _vignette != null ? _vignette.smoothness.value : fallback.vignetteSmoothness,
            vignetteColor = _vignette != null ? _vignette.color.value : fallback.vignetteColor,
            lift = _liftGammaGain != null ? _liftGammaGain.lift.value : fallback.lift,
            gamma = _liftGammaGain != null ? _liftGammaGain.gamma.value : fallback.gamma,
            gain = _liftGammaGain != null ? _liftGammaGain.gain.value : fallback.gain
        };

        private void ApplySettings(in VolumePhaseSettings s)
        {
            if (_tonemapping != null) _tonemapping.mode.value = s.tonemappingMode;
            if (_bloom != null) { _bloom.threshold.value = s.bloomThreshold; _bloom.intensity.value = s.bloomIntensity; _bloom.scatter.value = s.bloomScatter; }
            if (_colorAdjustments != null) { _colorAdjustments.postExposure.value = s.postExposure; _colorAdjustments.contrast.value = s.contrast; _colorAdjustments.saturation.value = s.saturation; _colorAdjustments.colorFilter.value = s.colorFilter; }
            if (_whiteBalance != null) { _whiteBalance.temperature.value = s.temperature; _whiteBalance.tint.value = s.tint; }
            if (_vignette != null) { _vignette.intensity.value = s.vignetteIntensity; _vignette.smoothness.value = s.vignetteSmoothness; _vignette.color.value = s.vignetteColor; }
            if (_liftGammaGain != null) { _liftGammaGain.lift.value = s.lift; _liftGammaGain.gamma.value = s.gamma; _liftGammaGain.gain.value = s.gain; }
        }

        private IEnumerator TransitionToPhaseRoutine(EnvironmentPhase targetPhase)
        {
            isTransitioning = true;
            currentActivePhase = targetPhase;
            VolumePhaseSettings target = GetSettingsForPhase(targetPhase);
            VolumePhaseSettings start = CaptureCurrentSettings(in target);
            float startNightWeight = nightVolume != null ? nightVolume.weight : 0f;
            float targetNightWeight = (targetPhase == EnvironmentPhase.Night) ? 1.0f : 0.0f;

            float elapsed = 0f;
            while (elapsed < transitionDuration)
            {
                elapsed += Time.deltaTime;
                float progress = Mathf.Clamp01(elapsed / transitionDuration);
                float blend = (transitionCurve != null && transitionCurve.length > 1)
                    ? transitionCurve.Evaluate(progress)
                    : Mathf.SmoothStep(0f, 1f, progress);

                if (nightVolume != null) nightVolume.weight = Mathf.Lerp(startNightWeight, targetNightWeight, blend);
                ApplySettings(new VolumePhaseSettings
                {
                    tonemappingMode = target.tonemappingMode,
                    bloomThreshold = Mathf.Lerp(start.bloomThreshold, target.bloomThreshold, blend),
                    bloomIntensity = Mathf.Lerp(start.bloomIntensity, target.bloomIntensity, blend),
                    bloomScatter = Mathf.Lerp(start.bloomScatter, target.bloomScatter, blend),
                    postExposure = Mathf.Lerp(start.postExposure, target.postExposure, blend),
                    contrast = Mathf.Lerp(start.contrast, target.contrast, blend),
                    saturation = Mathf.Lerp(start.saturation, target.saturation, blend),
                    colorFilter = Color.Lerp(start.colorFilter, target.colorFilter, blend),
                    temperature = Mathf.Lerp(start.temperature, target.temperature, blend),
                    tint = Mathf.Lerp(start.tint, target.tint, blend),
                    vignetteIntensity = Mathf.Lerp(start.vignetteIntensity, target.vignetteIntensity, blend),
                    vignetteSmoothness = Mathf.Lerp(start.vignetteSmoothness, target.vignetteSmoothness, blend),
                    vignetteColor = Color.Lerp(start.vignetteColor, target.vignetteColor, blend),
                    lift = Vector4.Lerp(start.lift, target.lift, blend),
                    gamma = Vector4.Lerp(start.gamma, target.gamma, blend),
                    gain = Vector4.Lerp(start.gain, target.gain, blend)
                });
                yield return null;
            }

            ApplyPhaseSettingsInstant(targetPhase);
            _transitionCoroutine = null;
            isTransitioning = false;
        }

        #endregion

        #region Public Commands & Instant Application

        /// <summary>
        /// Applies phase post-processing settings immediately without interpolation.
        /// </summary>
        public void ApplyPhaseSettingsInstant(EnvironmentPhase phase)
        {
            if (_transitionCoroutine != null) { StopCoroutine(_transitionCoroutine); _transitionCoroutine = null; isTransitioning = false; }
            if (_impulseCoroutine != null) { StopCoroutine(_impulseCoroutine); _impulseCoroutine = null; }
            if (_runtimeProfile == null) { ValidatePresetsIntegrity(); CacheOverrides(); }

            currentActivePhase = phase;
            if (nightVolume != null) nightVolume.weight = (phase == EnvironmentPhase.Night) ? 1.0f : 0.0f;
            VolumePhaseSettings target = GetSettingsForPhase(phase);
            ApplySettings(in target);
            if (_chromaticAberration != null) _chromaticAberration.intensity.value = 0f;
        }

        /// <summary>
        /// Gets the preset configuration struct for the specified phase.
        /// </summary>
        public VolumePhaseSettings GetSettingsForPhase(EnvironmentPhase phase)
        {
            switch (phase)
            {
                case EnvironmentPhase.Dawn: return dawnSettings;
                case EnvironmentPhase.Day: return daySettings;
                case EnvironmentPhase.Dusk: return duskSettings;
                case EnvironmentPhase.Night: return nightSettings;
                default: return daySettings;
            }
        }

        /// <summary>
        /// Sets the preset configuration struct for a specific phase at runtime / for testing.
        /// </summary>
        public void SetSettingsForPhase(EnvironmentPhase phase, VolumePhaseSettings settings)
        {
            switch (phase)
            {
                case EnvironmentPhase.Dawn: dawnSettings = settings; break;
                case EnvironmentPhase.Day: daySettings = settings; break;
                case EnvironmentPhase.Dusk: duskSettings = settings; break;
                case EnvironmentPhase.Night: nightSettings = settings; break;
            }
        }

        #endregion

        #region Combat Juice & Chromatic Impulse

        /// <summary>
        /// Triggers a sharp chromatic aberration spike with organic smooth decay
        /// to provide tactile impact feedback (e.g., when taking critical damage or when a boss/Taro Colossus spawns).
        /// Zero GC: runs purely using stack value types and frame-time interpolation.
        /// </summary>
        /// <param name="peakIntensity">Peak chromatic aberration intensity (0.0 to 1.0).</param>
        /// <param name="duration">Total impulse duration in seconds.</param>
        /// <summary>
        /// Triggers a brief cinematic chromatic aberration impulse for heavy melee combat tactile feedback (juice).
        /// </summary>
        public void TriggerCombatImpulse(float intensity = 0.85f, float duration = 0.25f)
        {
            TriggerChromaticImpulse(intensity, duration);
        }

        public void TriggerChromaticImpulse(float peakIntensity = 0.75f, float duration = 0.35f)
        {
            if (_runtimeProfile == null)
            {
                CacheOverrides();
            }

            if (_chromaticAberration == null)
                return;

            // Stop previous impulse coroutine if still active to prevent overlap
            if (_impulseCoroutine != null)
            {
                StopCoroutine(_impulseCoroutine);
                _impulseCoroutine = null;
            }

            if (!gameObject.activeInHierarchy || !enabled || duration <= 0.001f)
            {
                _chromaticAberration.intensity.value = 0f;
                return;
            }

            _impulseCoroutine = StartCoroutine(ChromaticImpulseRoutine(peakIntensity, duration));
        }

        private IEnumerator ChromaticImpulseRoutine(float peakIntensity, float totalDuration)
        {
            // Attack phase: ~20% duration (sharp interpolation up to peak)
            // Decay phase : ~80% duration (smooth decay back to 0f)
            float attackDuration = totalDuration * 0.20f;
            float decayDuration = totalDuration - attackDuration;
            float elapsed = 0f;

            while (elapsed < totalDuration)
            {
                elapsed += Time.deltaTime;

                if (elapsed <= attackDuration)
                {
                    float tAttack = Mathf.Clamp01(elapsed / attackDuration);
                    _chromaticAberration.intensity.value = Mathf.Lerp(0f, peakIntensity, tAttack);
                }
                else
                {
                    float tDecay = Mathf.Clamp01((elapsed - attackDuration) / decayDuration);
                    _chromaticAberration.intensity.value = Mathf.SmoothStep(peakIntensity, 0f, tDecay);
                }

                yield return null;
            }

            // Ensure baseline returns cleanly to 0f
            _chromaticAberration.intensity.value = 0f;
            _impulseCoroutine = null;
        }

        private void BindPlayerStats()
        {
            if (_cachedPlayerStats == null)
            {
                _cachedPlayerStats = ServiceLocator.Resolve<IPlayerDamageNotifier>();
                if (_cachedPlayerStats == null)
                {
                    var allBehaviors = FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None);
                    for (int i = 0; i < allBehaviors.Length; i++)
                    {
                        if (allBehaviors[i] is IPlayerDamageNotifier notifier)
                        {
                            _cachedPlayerStats = notifier;
                            break;
                        }
                    }
                }
            }

            if (_cachedPlayerStats != null)
            {
                _cachedPlayerStats.OnDamageTaken -= HandlePlayerDamageTaken;
                _cachedPlayerStats.OnDamageTaken += HandlePlayerDamageTaken;
            }
        }

        private void UnbindPlayerStats()
        {
            if (_cachedPlayerStats != null)
            {
                _cachedPlayerStats.OnDamageTaken -= HandlePlayerDamageTaken;
            }
        }

        private void HandlePlayerDamageTaken(int damageAmount)
        {
            TriggerChromaticImpulse(playerDamagePeakIntensity, playerDamageDuration);
        }

        #endregion

        #region Backward Compatibility Overloads

        /// <summary>
        /// Compatibility overload for EnvironmentPhase-based callers.
        /// </summary>
        public void ApplyInstant(EnvironmentPhase phase) => ApplyPhaseSettingsInstant(phase);

        /// <summary>
        /// Compatibility overload for legacy callers using TimeManager.DayPhase.
        /// </summary>
        public void ApplyInstant(TimeManager.DayPhase phase)
        {
            ApplyPhaseSettingsInstant(phase == TimeManager.DayPhase.Night ? EnvironmentPhase.Night : EnvironmentPhase.Day);
        }

        #endregion

        #region Context Menu Testing Helpers

        [ContextMenu("Jump To: Dawn Settings")]
        private void JumpToDawn() => ApplyPhaseSettingsInstant(EnvironmentPhase.Dawn);

        [ContextMenu("Jump To: Day Settings")]
        private void JumpToDay() => ApplyPhaseSettingsInstant(EnvironmentPhase.Day);

        [ContextMenu("Jump To: Dusk Settings")]
        private void JumpToDusk() => ApplyPhaseSettingsInstant(EnvironmentPhase.Dusk);

        [ContextMenu("Jump To: Night Settings")]
        private void JumpToNight() => ApplyPhaseSettingsInstant(EnvironmentPhase.Night);

        [ContextMenu("Test Chromatic Aberration Impulse (0.75, 0.35s)")]
        private void TestChromaticImpulse() => TriggerChromaticImpulse(0.75f, 0.35f);

        #endregion

        #region Editor Validation & Reset

        private void Reset()
        {
            dawnSettings = CreateDefaultDawnSettings();
            daySettings = CreateDefaultDaySettings();
            duskSettings = CreateDefaultDuskSettings();
            nightSettings = CreateDefaultNightSettings();
            transitionDuration = 3.5f;

            if (baseVolume == null)
                baseVolume = GetComponent<Volume>();
        }

        private void OnValidate()
        {
            if (transitionDuration < 0.1f)
                transitionDuration = 0.1f;
        }

        #endregion
    }
}
