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
            [Tooltip("Offset warna bayangan (Lift). Neutral URP: (1, 1, 1, 0).")]
            public Vector4 lift;

            [Tooltip("Pengaturan midtone (Gamma). Neutral URP: (1, 1, 1, 0).")]
            public Vector4 gamma;

            [Tooltip("Pengaturan highlight (Gain). Neutral URP: (1, 1, 1, 0).")]
            public Vector4 gain;

            [Header("Film Grain")]
            [Range(0f, 1f)] public float filmGrainIntensity;
            [Range(0f, 1f)] public float filmGrainResponse;

            [Header("Split Toning")]
            public Color splitToningShadows;
            public Color splitToningHighlights;
            [Range(-100f, 100f)] public float splitToningBalance;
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

        [Header("Phase Presets (Normal: Mediterranean Toon)")]
        [SerializeField] private VolumePhaseSettings dawnSettings = CreateDefaultDawnSettings();
        [SerializeField] private VolumePhaseSettings daySettings = CreateDefaultDaySettings();
        [SerializeField] private VolumePhaseSettings duskSettings = CreateDefaultDuskSettings();
        [SerializeField] private VolumePhaseSettings nightSettings = CreateDefaultNightSettings();

        [Header("Harvest Moon Presets (Gothic Grimdark / Blood Moon)")]
        [SerializeField] private VolumePhaseSettings harvestMoonDawnSettings = CreateDefaultHarvestMoonDawnSettings();
        [SerializeField] private VolumePhaseSettings harvestMoonDaySettings = CreateDefaultHarvestMoonDaySettings();
        [SerializeField] private VolumePhaseSettings harvestMoonDuskSettings = CreateDefaultHarvestMoonDuskSettings();
        [SerializeField] private VolumePhaseSettings harvestMoonNightSettings = CreateDefaultHarvestMoonNightSettings();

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
        private FilmGrain _filmGrain;
        private SplitToning _splitToning;

        private Coroutine _transitionCoroutine;
        private Coroutine _impulseCoroutine;
        private IPlayerDamageNotifier _cachedPlayerStats;
        private bool _isHarvestMoonThemeActive;
        private bool _hasExplicitDirectorControl;

        #endregion

        #region Public Properties

        public EnvironmentPhase CurrentActivePhase => currentActivePhase;
        public bool IsHarvestMoonThemeActive => _isHarvestMoonThemeActive;
        public bool IsTransitioning => isTransitioning;
        public float TransitionDuration { get => transitionDuration; set => transitionDuration = Mathf.Max(0.1f, value); }
        public ChromaticAberration ChromaticAberrationOverride => _chromaticAberration;
        public FilmGrain FilmGrainOverride => _filmGrain;
        public ColorAdjustments ColorAdjustmentsOverride => _colorAdjustments;
        public Vignette VignetteOverride => _vignette;
        public Bloom BloomOverride => _bloom;

        #endregion

        #region Factory Presets (Calibrated Defaults)

        public static VolumePhaseSettings CreateDefaultDawnSettings()
        {
            return new VolumePhaseSettings
            {
                tonemappingMode = TonemappingMode.ACES,
                bloomThreshold = 0.85f,
                bloomIntensity = 0.35f,
                bloomScatter = 0.65f,
                postExposure = 0.05f,
                contrast = 4f,
                saturation = 14f,
                colorFilter = Color.white,
                temperature = 8f,
                tint = 0f,
                vignetteIntensity = 0.04f,
                vignetteSmoothness = 0.35f,
                vignetteColor = new Color(0.06f, 0.04f, 0.03f, 1f),
                lift = new Vector4(1f, 1f, 1f, 0f),
                gamma = new Vector4(1f, 1f, 1f, 0f),
                gain = new Vector4(1f, 1f, 1f, 0f),
                filmGrainIntensity = 0.0f,
                filmGrainResponse = 0.8f,
                splitToningShadows = Color.gray,
                splitToningHighlights = Color.gray,
                splitToningBalance = 0f
            };
        }

        public static VolumePhaseSettings CreateDefaultDaySettings()
        {
            return new VolumePhaseSettings
            {
                tonemappingMode = TonemappingMode.ACES,
                bloomThreshold = 0.90f,
                bloomIntensity = 0.25f,
                bloomScatter = 0.62f,
                postExposure = 0.11f,
                contrast = 2f,
                saturation = 12f,
                colorFilter = Color.white,
                temperature = 4f,
                tint = 0f,
                vignetteIntensity = 0.00f,
                vignetteSmoothness = 0.35f,
                vignetteColor = Color.black,
                lift = new Vector4(1f, 1f, 1f, 0f),
                gamma = new Vector4(1f, 1f, 1f, 0f),
                gain = new Vector4(1f, 1f, 1f, 0f),
                filmGrainIntensity = 0.0f,
                filmGrainResponse = 0.8f,
                splitToningShadows = Color.gray,
                splitToningHighlights = Color.gray,
                splitToningBalance = 0f
            };
        }

        public static VolumePhaseSettings CreateDefaultDuskSettings()
        {
            return new VolumePhaseSettings
            {
                tonemappingMode = TonemappingMode.ACES,
                bloomThreshold = 0.85f,
                bloomIntensity = 0.42f,
                bloomScatter = 0.65f,
                postExposure = 0.14f,
                contrast = 6f,
                saturation = 16f,
                colorFilter = new Color(1.0f, 0.95f, 0.90f),
                temperature = 14f,
                tint = -1f,
                vignetteIntensity = 0.06f,
                vignetteSmoothness = 0.36f,
                vignetteColor = new Color(0.05f, 0.03f, 0.06f, 1f),
                lift = new Vector4(1f, 1f, 1f, 0f),
                gamma = new Vector4(1f, 1f, 1f, 0f),
                gain = new Vector4(1f, 1f, 1f, 0f),
                filmGrainIntensity = 0.0f,
                filmGrainResponse = 0.8f,
                splitToningShadows = new Color(0.46f, 0.46f, 0.56f, 1f),
                splitToningHighlights = new Color(0.58f, 0.50f, 0.44f, 1f),
                splitToningBalance = 10f
            };
        }

        public static VolumePhaseSettings CreateDefaultNightSettings()
        {
            return new VolumePhaseSettings
            {
                tonemappingMode = TonemappingMode.ACES,
                bloomThreshold = 0.82f,
                bloomIntensity = 0.52f,
                bloomScatter = 0.66f,
                postExposure = 0.08f,
                contrast = 6f,
                saturation = 10f,
                colorFilter = new Color(0.92f, 0.96f, 1.0f),
                temperature = -14f,
                tint = -2f,
                vignetteIntensity = 0.10f,
                vignetteSmoothness = 0.40f,
                vignetteColor = new Color(0.02f, 0.05f, 0.14f, 1f),
                lift = new Vector4(0.98f, 1.00f, 1.05f, 0.0f),
                gamma = new Vector4(1f, 1f, 1f, 0f),
                gain = new Vector4(1f, 1f, 1f, 0f),
                filmGrainIntensity = 0.0f,
                filmGrainResponse = 0.8f,
                splitToningShadows = new Color(0.40f, 0.46f, 0.60f, 1f),
                splitToningHighlights = new Color(0.54f, 0.51f, 0.46f, 1f),
                splitToningBalance = -15f
            };
        }

        public static VolumePhaseSettings CreateDefaultHarvestMoonDawnSettings()
        {
            return new VolumePhaseSettings
            {
                tonemappingMode = TonemappingMode.ACES,
                bloomThreshold = 0.80f,
                bloomIntensity = 0.48f,
                bloomScatter = 0.68f,
                postExposure = -0.04f,
                contrast = 8f,
                saturation = -28f,
                colorFilter = new Color(0.97f, 0.94f, 0.94f),
                temperature = -4f,
                tint = 3f,
                vignetteIntensity = 0.20f,
                vignetteSmoothness = 0.38f,
                vignetteColor = new Color(0.08f, 0.02f, 0.03f, 1f),
                lift = new Vector4(1f, 0.98f, 0.98f, 0f),
                gamma = new Vector4(1f, 1f, 1f, 0f),
                gain = new Vector4(1f, 1f, 1f, 0f),
                filmGrainIntensity = 0.055f,
                filmGrainResponse = 0.78f,
                splitToningShadows = new Color(0.52f, 0.44f, 0.46f, 1f),
                splitToningHighlights = new Color(0.54f, 0.48f, 0.46f, 1f),
                splitToningBalance = -15f
            };
        }

        public static VolumePhaseSettings CreateDefaultHarvestMoonDaySettings()
        {
            return new VolumePhaseSettings
            {
                tonemappingMode = TonemappingMode.ACES,
                bloomThreshold = 0.85f,
                bloomIntensity = 0.35f,
                bloomScatter = 0.65f,
                postExposure = 0.08f,
                contrast = 5f,
                saturation = -35f,
                colorFilter = new Color(0.96f, 0.97f, 0.96f),
                temperature = -8f,
                tint = 0f,
                vignetteIntensity = 0.15f,
                vignetteSmoothness = 0.38f,
                vignetteColor = new Color(0.05f, 0.05f, 0.05f, 1f),
                lift = new Vector4(1f, 1f, 1f, 0f),
                gamma = new Vector4(1f, 1f, 1f, 0f),
                gain = new Vector4(1f, 1f, 1f, 0f),
                filmGrainIntensity = 0.05f,
                filmGrainResponse = 0.80f,
                splitToningShadows = new Color(0.47f, 0.49f, 0.48f, 1f),
                splitToningHighlights = new Color(0.51f, 0.51f, 0.50f, 1f),
                splitToningBalance = 0f
            };
        }

        public static VolumePhaseSettings CreateDefaultHarvestMoonDuskSettings()
        {
            return new VolumePhaseSettings
            {
                tonemappingMode = TonemappingMode.ACES,
                bloomThreshold = 0.75f,
                bloomIntensity = 0.65f,
                bloomScatter = 0.70f,
                postExposure = 0.00f,
                contrast = 12f,
                saturation = -20f,
                colorFilter = new Color(1.0f, 0.90f, 0.89f),
                temperature = 4f,
                tint = 6f,
                vignetteIntensity = 0.25f,
                vignetteSmoothness = 0.40f,
                vignetteColor = new Color(0.10f, 0.01f, 0.02f, 1f),
                lift = new Vector4(1.02f, 0.98f, 0.98f, 0f),
                gamma = new Vector4(1f, 1f, 1f, 0f),
                gain = new Vector4(1f, 1f, 1f, 0f),
                filmGrainIntensity = 0.058f,
                filmGrainResponse = 0.78f,
                splitToningShadows = new Color(0.56f, 0.42f, 0.44f, 1f),
                splitToningHighlights = new Color(0.58f, 0.46f, 0.42f, 1f),
                splitToningBalance = -10f
            };
        }

        public static VolumePhaseSettings CreateDefaultHarvestMoonNightSettings()
        {
            return new VolumePhaseSettings
            {
                tonemappingMode = TonemappingMode.ACES,
                bloomThreshold = 0.72f,
                bloomIntensity = 0.82f,
                bloomScatter = 0.70f,
                postExposure = 0.08f,
                contrast = 18f,
                saturation = 2f,
                colorFilter = new Color(1.0f, 0.90f, 0.91f),
                temperature = -2f,
                tint = 8f,
                vignetteIntensity = 0.32f,
                vignetteSmoothness = 0.42f,
                vignetteColor = new Color(0.10f, 0.01f, 0.02f, 1f),
                lift = new Vector4(1.02f, 0.96f, 0.97f, 0.0f),
                gamma = new Vector4(1f, 1f, 1f, 0f),
                gain = new Vector4(1.02f, 0.99f, 0.99f, 0f),
                filmGrainIntensity = 0.06f,
                filmGrainResponse = 0.75f,
                splitToningShadows = new Color(0.60f, 0.36f, 0.42f, 1f),
                splitToningHighlights = new Color(0.62f, 0.48f, 0.40f, 1f),
                splitToningBalance = -20f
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

        private bool ShouldYieldToDirector()
        {
            return _hasExplicitDirectorControl || Features.Time.Atmosphere.LightingAndAtmosphereDirector.Instance != null;
        }

        public void SetDirectorControl(bool active)
        {
            _hasExplicitDirectorControl = active;
            if (active && DayNightTimeManager.Instance != null)
            {
                DayNightTimeManager.Instance.OnTimePhaseChanged -= HandleTimePhaseChanged;
            }
        }

        private void OnEnable()
        {
            // Subscribe to DayNightTimeManager.Instance.OnTimePhaseChanged only when standalone
            if (!ShouldYieldToDirector() && DayNightTimeManager.Instance != null)
            {
                DayNightTimeManager.Instance.OnTimePhaseChanged -= HandleTimePhaseChanged;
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

            // Defensive resolution: ensure event is registered only when no LightingAndAtmosphereDirector owns transitions
            if (ShouldYieldToDirector())
            {
                if (DayNightTimeManager.Instance != null)
                {
                    DayNightTimeManager.Instance.OnTimePhaseChanged -= HandleTimePhaseChanged;
                }
                return;
            }

            if (DayNightTimeManager.Instance != null)
            {
                DayNightTimeManager.Instance.OnTimePhaseChanged -= HandleTimePhaseChanged;
                DayNightTimeManager.Instance.OnTimePhaseChanged += HandleTimePhaseChanged;

                // Initial sync on active phase
                bool hm = EnvironmentLightingTheme.IsHarvestMoonThemeActive(DayNightTimeManager.Instance.CurrentDay);
                ApplyPhaseSettingsInstant(DayNightTimeManager.Instance.CurrentPhase, hm);
            }
            else if (TimeManager.Instance != null)
            {
                // Compatibility fallback for legacy TimeManager
                EnvironmentPhase legacyPhase = TimeManager.Instance.currentPhase == TimeManager.DayPhase.Night
                    ? EnvironmentPhase.Night
                    : EnvironmentPhase.Day;
                bool hm = EnvironmentLightingTheme.IsHarvestMoonThemeActive(TimeManager.Instance.currentDay);
                ApplyPhaseSettingsInstant(legacyPhase, hm);
            }
            else
            {
                ApplyPhaseSettingsInstant(EnvironmentPhase.Day, false);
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

            _filmGrain = GetOrAddOverride<FilmGrain>();
            _filmGrain.type.overrideState = _filmGrain.intensity.overrideState = _filmGrain.response.overrideState = true;
            _filmGrain.type.value = FilmGrainLookup.Medium1;
            _filmGrain.intensity.value = 0f;

            _splitToning = GetOrAddOverride<SplitToning>();
            _splitToning.shadows.overrideState = _splitToning.highlights.overrideState = _splitToning.balance.overrideState = true;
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

            if (harvestMoonDawnSettings.bloomThreshold <= 0.001f && harvestMoonDawnSettings.bloomIntensity <= 0.001f)
                harvestMoonDawnSettings = CreateDefaultHarvestMoonDawnSettings();

            if (harvestMoonDaySettings.bloomThreshold <= 0.001f && harvestMoonDaySettings.bloomIntensity <= 0.001f)
                harvestMoonDaySettings = CreateDefaultHarvestMoonDaySettings();

            if (harvestMoonDuskSettings.bloomThreshold <= 0.001f && harvestMoonDuskSettings.bloomIntensity <= 0.001f)
                harvestMoonDuskSettings = CreateDefaultHarvestMoonDuskSettings();

            if (harvestMoonNightSettings.bloomThreshold <= 0.001f && harvestMoonNightSettings.bloomIntensity <= 0.001f)
                harvestMoonNightSettings = CreateDefaultHarvestMoonNightSettings();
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
            gain = _liftGammaGain != null ? _liftGammaGain.gain.value : fallback.gain,
            filmGrainIntensity = _filmGrain != null ? _filmGrain.intensity.value : fallback.filmGrainIntensity,
            filmGrainResponse = _filmGrain != null ? _filmGrain.response.value : fallback.filmGrainResponse,
            splitToningShadows = _splitToning != null ? _splitToning.shadows.value : fallback.splitToningShadows,
            splitToningHighlights = _splitToning != null ? _splitToning.highlights.value : fallback.splitToningHighlights,
            splitToningBalance = _splitToning != null ? _splitToning.balance.value : fallback.splitToningBalance
        };

        private void ApplySettings(in VolumePhaseSettings s)
        {
            if (_tonemapping != null) _tonemapping.mode.value = s.tonemappingMode;
            if (_bloom != null) { _bloom.threshold.value = s.bloomThreshold; _bloom.intensity.value = s.bloomIntensity; _bloom.scatter.value = s.bloomScatter; }
            if (_colorAdjustments != null) { _colorAdjustments.postExposure.value = s.postExposure; _colorAdjustments.contrast.value = s.contrast; _colorAdjustments.saturation.value = s.saturation; _colorAdjustments.colorFilter.value = s.colorFilter; }
            if (_whiteBalance != null) { _whiteBalance.temperature.value = s.temperature; _whiteBalance.tint.value = s.tint; }
            if (_vignette != null) { _vignette.intensity.value = s.vignetteIntensity; _vignette.smoothness.value = s.vignetteSmoothness; _vignette.color.value = s.vignetteColor; }
            if (_liftGammaGain != null) { _liftGammaGain.lift.value = s.lift; _liftGammaGain.gamma.value = s.gamma; _liftGammaGain.gain.value = s.gain; }
            if (_filmGrain != null)
            {
                _filmGrain.active = s.filmGrainIntensity > 0.001f;
                _filmGrain.intensity.value = s.filmGrainIntensity;
                _filmGrain.response.value = s.filmGrainResponse > 0.001f ? s.filmGrainResponse : 0.8f;
            }
            if (_splitToning != null)
            {
                _splitToning.shadows.value = s.splitToningShadows.a > 0f ? s.splitToningShadows : Color.gray;
                _splitToning.highlights.value = s.splitToningHighlights.a > 0f ? s.splitToningHighlights : Color.gray;
                _splitToning.balance.value = s.splitToningBalance;
            }
        }

        private IEnumerator TransitionToPhaseRoutine(EnvironmentPhase targetPhase)
        {
            isTransitioning = true;
            currentActivePhase = targetPhase;
            VolumePhaseSettings target = GetSettingsForPhase(targetPhase, _isHarvestMoonThemeActive);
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
                    gain = Vector4.Lerp(start.gain, target.gain, blend),
                    filmGrainIntensity = Mathf.Lerp(start.filmGrainIntensity, target.filmGrainIntensity, blend),
                    filmGrainResponse = Mathf.Lerp(start.filmGrainResponse, target.filmGrainResponse, blend),
                    splitToningShadows = Color.Lerp(start.splitToningShadows, target.splitToningShadows, blend),
                    splitToningHighlights = Color.Lerp(start.splitToningHighlights, target.splitToningHighlights, blend),
                    splitToningBalance = Mathf.Lerp(start.splitToningBalance, target.splitToningBalance, blend)
                });
                yield return null;
            }

            ApplyPhaseSettingsInstant(targetPhase, _isHarvestMoonThemeActive);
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
            ApplyPhaseSettingsInstant(phase, _isHarvestMoonThemeActive);
        }

        public void ApplyPhaseSettingsInstant(EnvironmentPhase phase, bool isHarvestMoon)
        {
            if (_transitionCoroutine != null) { StopCoroutine(_transitionCoroutine); _transitionCoroutine = null; isTransitioning = false; }
            if (_impulseCoroutine != null) { StopCoroutine(_impulseCoroutine); _impulseCoroutine = null; }
            if (_runtimeProfile == null) { ValidatePresetsIntegrity(); CacheOverrides(); }

            _isHarvestMoonThemeActive = isHarvestMoon;
            currentActivePhase = phase;
            if (nightVolume != null) nightVolume.weight = (phase == EnvironmentPhase.Night) ? 1.0f : 0.0f;
            VolumePhaseSettings target = GetSettingsForPhase(phase, isHarvestMoon);
            ApplySettings(in target);
            if (_chromaticAberration != null) _chromaticAberration.intensity.value = 0f;
        }

        /// <summary>
        /// Zero-GC continuous state update driven by LightingAndAtmosphereDirector across Dawn/Dusk perceptual stops.
        /// Preserves ACES tonemapping, WhiteBalance, LiftGammaGain, and SplitToning from the active phase preset.
        /// </summary>
        public void ApplyEvaluatedState(in EnvironmentLightingTheme.EvaluatedAtmosphereState state, EnvironmentPhase phase, bool isHarvestMoon)
        {
            if (_transitionCoroutine != null) { StopCoroutine(_transitionCoroutine); _transitionCoroutine = null; isTransitioning = false; }
            if (_runtimeProfile == null) { ValidatePresetsIntegrity(); CacheOverrides(); }

            _isHarvestMoonThemeActive = isHarvestMoon;
            currentActivePhase = phase;
            if (nightVolume != null) nightVolume.weight = (phase == EnvironmentPhase.Night) ? 1.0f : 0.0f;

            VolumePhaseSettings basePreset = GetSettingsForPhase(phase, isHarvestMoon);
            basePreset.tonemappingMode = TonemappingMode.ACES;
            basePreset.bloomThreshold = state.BloomThreshold;
            basePreset.bloomIntensity = state.BloomIntensity;
            basePreset.bloomScatter = state.BloomScatter;
            basePreset.postExposure = state.PostExposure;
            basePreset.contrast = state.Contrast;
            basePreset.saturation = state.Saturation;
            basePreset.colorFilter = state.ColorFilter;
            basePreset.vignetteIntensity = state.VignetteIntensity;
            basePreset.vignetteSmoothness = state.VignetteSmoothness;
            basePreset.vignetteColor = state.VignetteColor;
            basePreset.filmGrainIntensity = state.FilmGrainIntensity;
            ApplySettings(in basePreset);
        }

        /// <summary>
        /// Gets the preset configuration struct for the specified phase (active theme).
        /// </summary>
        public VolumePhaseSettings GetSettingsForPhase(EnvironmentPhase phase)
        {
            return GetSettingsForPhase(phase, _isHarvestMoonThemeActive);
        }

        public VolumePhaseSettings GetSettingsForPhase(EnvironmentPhase phase, bool isHarvestMoon)
        {
            if (isHarvestMoon)
            {
                switch (phase)
                {
                    case EnvironmentPhase.Dawn: return harvestMoonDawnSettings;
                    case EnvironmentPhase.Day: return harvestMoonDaySettings;
                    case EnvironmentPhase.Dusk: return harvestMoonDuskSettings;
                    case EnvironmentPhase.Night: return harvestMoonNightSettings;
                    default: return harvestMoonDaySettings;
                }
            }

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
