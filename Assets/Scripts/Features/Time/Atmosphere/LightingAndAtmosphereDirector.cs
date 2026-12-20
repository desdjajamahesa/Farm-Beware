using System;
using System.Collections;
using UnityEngine;
using FarmBeware.Core.Runtime;
using FeaturesRendering.Lighting;

namespace Features.Time.Atmosphere
{
    /// <summary>
    /// Centralized Facade & Orchestrator for all environment lighting, solar trajectory,
    /// ambient trilight, and atmospheric visual synchronization in Farm-Beware.
    ///
    /// Architectural Constraints:
    /// - Zero per-frame polling in Update() (Purely Event-Driven from ITimeService).
    /// - Thread-safe Unity lifecycle singleton with clean nullification on destroy.
    /// - Deferred ITimeService resolution in Start() to prevent ServiceLocator race conditions.
    /// - Discrete step-syncing with dirty-checking for RenderSettings (prevents per-tick state dirtying).
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-50)]
    public class LightingAndAtmosphereDirector : MonoBehaviour
    {
        public static LightingAndAtmosphereDirector Instance { get; private set; }
        public static event Action<bool> OnHarvestMoonThemeChanged;
        public static event Action<Color, float, bool> OnOutdoorPracticalThemeChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Instance = null;
            OnHarvestMoonThemeChanged = null;
            OnOutdoorPracticalThemeChanged = null;
        }

        #region Serialized Fields

        [Header("Target Light References")]
        [Tooltip("Main Directional Light representing Sun and Moon. If null, auto-resolved in scene.")]
        [SerializeField] private Light sunLight;

        [Header("Atmosphere Themes (ScriptableObjects)")]
        [Tooltip("Theme configuration for Dawn (05:00 - 07:00).")]
        [SerializeField] private EnvironmentLightingTheme dawnTheme;

        [Tooltip("Theme configuration for Day (07:00 - 17:00).")]
        [SerializeField] private EnvironmentLightingTheme dayTheme;

        [Tooltip("Theme configuration for Dusk (17:00 - 19:30).")]
        [SerializeField] private EnvironmentLightingTheme duskTheme;

        [Tooltip("Theme configuration for Night (19:30 - 05:00).")]
        [SerializeField] private EnvironmentLightingTheme nightTheme;

        [Header("Harvest Moon Themes (Gothic Grimdark / Blood Moon — Days 25, 50, 75, 100)")]
        [SerializeField] private EnvironmentLightingTheme harvestMoonDawnTheme;
        [SerializeField] private EnvironmentLightingTheme harvestMoonDayTheme;
        [SerializeField] private EnvironmentLightingTheme harvestMoonDuskTheme;
        [SerializeField] private EnvironmentLightingTheme harvestMoonNightTheme;

        [Header("Subordinate Controllers (Optional / Auto-Resolved)")]
        [SerializeField] private FeaturesTime.Atmosphere.DayNightVolumeController volumeController;
        [SerializeField] private FeaturesTime.Atmosphere.HouseSafeZoneLighting safeZoneLighting;
        [SerializeField] private FeaturesTime.Atmosphere.OutdoorLightingController outdoorLighting;
        [SerializeField] private FeaturesTime.Atmosphere.ShelterLanternController shelterLantern;
        [SerializeField] private AmbientAtmosphereVfxController ambientVfxController;
        [SerializeField] private FeaturesRendering.Vision.VisionSource visionSource;

        [Header("Vision Mask Night Coordination")]
        [SerializeField] private Color normalNightVisionTint = new Color(0.14f, 0.32f, 0.68f, 1.0f);
        [Range(0f, 1f)] [SerializeField] private float normalNightVisionDarkness = 0.46f;
        [Range(0f, 1f)] [SerializeField] private float normalNightVisionSaturation = 0.68f;
        [Range(0f, 1f)] [SerializeField] private float normalNightVisionCenterBoost = 0.14f;
        [SerializeField] private Color bloodMoonVisionTint = new Color(0.58f, 0.07f, 0.15f, 1.0f);
        [Range(0f, 1f)] [SerializeField] private float bloodMoonVisionDarkness = 0.42f;
        [Range(0f, 1f)] [SerializeField] private float bloodMoonVisionSaturation = 0.64f;
        [Range(0f, 1f)] [SerializeField] private float bloodMoonVisionCenterBoost = 0.18f;

        [Header("Solar Trajectory Calibration")]
        [Range(4f, 8f)]
        [SerializeField] private float sunriseHour = 6.0f;

        [Range(17f, 21f)]
        [SerializeField] private float sunsetHour = 18.0f;

        [Range(0f, 360f)]
        [SerializeField] private float sunriseAzimuth = 135f;

        [Range(0f, 360f)]
        [SerializeField] private float sunsetAzimuth = 225f;

        [Range(30f, 80f)]
        [SerializeField] private float maxElevation = 55f;

        [Range(2f, 20f)]
        [SerializeField] private float minElevation = 10f;

        [Header("Kelvin & Intensity Modulation")]
        [Range(4000f, 7500f)]
        [SerializeField] private float noonKelvin = 5000f;

        [Range(2000f, 4000f)]
        [SerializeField] private float duskKelvin = 3200f;

        [Range(12f, 16f)]
        [SerializeField] private float afternoonStartHour = 14.0f;

        [Range(1.0f, 4.0f)]
        [SerializeField] private float kelvinFalloffExponent = 2.2f;

        [Min(0f)]
        [SerializeField] private float maxDayIntensity = 1.60f;

        [Min(0f)]
        [SerializeField] private float minDayIntensity = 0.85f;

        [Header("Night Preset Parameters")]
        [Range(0.05f, 3.0f)]
        [SerializeField] private float nightIntensity = 0.80f;

        [SerializeField] private Color nightMoonlightColor = new Color(0.502f, 0.749f, 1.0f);
        [SerializeField] private Vector3 nightEulerAngles = new Vector3(55f, 35f, 0f);

        public float NightIntensity => nightIntensity;
        public float MaxDayIntensity => maxDayIntensity;

        [Header("Character Night Highlight & Shading Floor")]
        [Tooltip("Hour when dusk highlight starts ramping up from 0 to 1.")]
        [Range(14f, 18f)]
        [SerializeField] private float duskHighlightStartHour = 16.0f;

        [Tooltip("Hour when night highlight reaches full intensity 1.0.")]
        [Range(17f, 20f)]
        [SerializeField] private float duskHighlightFullHour = 18.0f;

        [Tooltip("Hour when dawn highlight starts ramping down from 1 to 0.")]
        [Range(4f, 6f)]
        [SerializeField] private float dawnHighlightStartHour = 5.0f;

        [Tooltip("Hour when dawn highlight reaches 0.0 (fully daytime baseline).")]
        [Range(5f, 7f)]
        [SerializeField] private float dawnHighlightEndHour = 6.0f;

        #endregion

        #region Private Fields & Cached State

        private ITimeService registeredTimeService;
        private bool isSubscribed = false;
        private DayPhase currentPhase = DayPhase.Day;

        // RenderSettings Dirty-Check Cache
        private Color cachedSkyColor = Color.clear;
        private Color cachedEquatorColor = Color.clear;
        private Color cachedGroundColor = Color.clear;
        private Color cachedFogColor = Color.clear;
        private FogMode cachedFogMode = (FogMode)(-1);
        private float cachedFogDensity = -1f;
        private float cachedFogStart = -1f;
        private float cachedFogEnd = -1f;

        // Dual-Theme State Cache
        private bool _isHarvestMoonThemeActive;
        private bool _hasPracticalApplied;
        private DayPhase _lastPracticalPhase = (DayPhase)(-1);
        private bool _lastPracticalHarvestMoon;
        private bool _lastHighlightHarvestMoon;

        public bool IsHarvestMoonThemeActive => _isHarvestMoonThemeActive;
        public AmbienceThemeKind ActiveThemeKind => _isHarvestMoonThemeActive
            ? AmbienceThemeKind.GothicGrimdark
            : AmbienceThemeKind.MediterraneanToon;
        public AmbientAtmosphereVfxController AmbientVfxController => ambientVfxController;

        // Night Highlight Weight Cache
        private float currentNightHighlightWeight = -1f;
        public float CurrentNightHighlightWeight => Mathf.Max(0f, currentNightHighlightWeight);

        private bool _isCutsceneAtmosphereOverridden;
        public bool IsCutsceneAtmosphereOverridden => _isCutsceneAtmosphereOverridden;

        public void SetCutsceneAtmosphereOverride(bool active)
        {
            _isCutsceneAtmosphereOverridden = active;
            if (!active)
            {
                InvalidateRenderSettingsCache();
            }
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
            Instance = this;

            ResolveComponents();
        }

        private void Start()
        {
            // Deferred resolution in Start() to prevent ServiceLocator race condition
            SubscribeTimeEvents();

            if (registeredTimeService != null)
            {
                if (registeredTimeService.UseContinuousTime)
                {
                    EvaluateSunParameters(registeredTimeService.CurrentHour);
                }
                else
                {
                    ApplyPresetInstant(registeredTimeService.CurrentPhase);
                }
            }
            else
            {
                ApplyPresetInstant(DayPhase.Day);
            }
        }

        private void OnEnable()
        {
            if (Instance == null) Instance = this;
            SubscribeTimeEvents();
        }

        private void OnDisable()
        {
            UnsubscribeTimeEvents();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            UnsubscribeTimeEvents();
        }

        #endregion

        #region Service Locator & Event Subscriptions

        private void ResolveComponents()
        {
            if (sunLight == null)
            {
                foreach (var light in FindObjectsByType<Light>(FindObjectsSortMode.None))
                {
                    if (light.type == LightType.Directional)
                    {
                        sunLight = light;
                        break;
                    }
                }
            }

            if (sunLight != null)
            {
                var sunObserver = sunLight.GetComponent<DaySunLightingObserver>();
                if (sunObserver != null)
                {
                    sunObserver.ForceYieldToDirector();
                }
            }

            if (volumeController == null)
                volumeController = FindFirstObjectByType<FeaturesTime.Atmosphere.DayNightVolumeController>();
            if (volumeController != null)
                volumeController.SetDirectorControl(true);

            if (safeZoneLighting == null)
                safeZoneLighting = FindFirstObjectByType<FeaturesTime.Atmosphere.HouseSafeZoneLighting>();

            if (outdoorLighting == null)
                outdoorLighting = FindFirstObjectByType<FeaturesTime.Atmosphere.OutdoorLightingController>();

            if (shelterLantern == null)
                shelterLantern = FindFirstObjectByType<FeaturesTime.Atmosphere.ShelterLanternController>();

            if (ambientVfxController == null)
                ambientVfxController = FindFirstObjectByType<AmbientAtmosphereVfxController>();

            if (visionSource == null)
                visionSource = FindFirstObjectByType<FeaturesRendering.Vision.VisionSource>();
        }

        private void SubscribeTimeEvents()
        {
            if (isSubscribed) return;

            HeroNightHighlightReceiver.OnReceiverRegistered += HandleReceiverRegistered;

            if (TimeEventSubscriptionHelper.BindPhaseChanged(ref registeredTimeService, HandlePhaseChanged) != null)
            {
                registeredTimeService.OnMinuteChanged -= HandleMinuteChanged;
                registeredTimeService.OnMinuteChanged += HandleMinuteChanged;
                registeredTimeService.OnDayChanged -= HandleDayChanged;
                registeredTimeService.OnDayChanged += HandleDayChanged;
                isSubscribed = true;
            }
        }

        private void UnsubscribeTimeEvents()
        {
            HeroNightHighlightReceiver.OnReceiverRegistered -= HandleReceiverRegistered;

            if (registeredTimeService != null && isSubscribed)
            {
                registeredTimeService.OnMinuteChanged -= HandleMinuteChanged;
                registeredTimeService.OnDayChanged -= HandleDayChanged;
            }
            TimeEventSubscriptionHelper.UnbindPhaseChanged(ref registeredTimeService, HandlePhaseChanged);
            isSubscribed = false;
        }

        private void HandleDayChanged(int day)
        {
            if (_isCutsceneAtmosphereOverridden) return;
            _hasPracticalApplied = false;
            ForceSyncCurrentAtmosphere();
        }

        #endregion

        #region Event Handlers

        private void HandleMinuteChanged(int minute)
        {
            if (_isCutsceneAtmosphereOverridden) return;
            if (registeredTimeService != null && registeredTimeService.UseContinuousTime)
            {
                EvaluateSunParameters(registeredTimeService.CurrentHour);
            }
        }

        private void HandlePhaseChanged(int day, DayPhase phase)
        {
            currentPhase = phase;
            if (_isCutsceneAtmosphereOverridden) return;

            if (phase == DayPhase.Night)
            {
                ApplyPresetInstant(DayPhase.Night);
                return;
            }

            if (registeredTimeService != null && registeredTimeService.UseContinuousTime)
            {
                EvaluateSunParameters(registeredTimeService.CurrentHour);
            }
            else
            {
                ApplyPresetInstant(phase);
            }
        }

        #endregion

        #region Solar Trajectory & Ambient Sync

        private int ResolveCurrentDay()
        {
            if (registeredTimeService != null) return registeredTimeService.CurrentDay;
            if (TimeManager.Instance != null) return TimeManager.Instance.currentDay;
            return 1;
        }

        private void ResolveThemeSet(bool isHarvestMoon, out EnvironmentLightingTheme dawn, out EnvironmentLightingTheme day, out EnvironmentLightingTheme dusk, out EnvironmentLightingTheme night)
        {
            if (isHarvestMoon)
            {
                dawn = harvestMoonDawnTheme;
                day = harvestMoonDayTheme;
                dusk = harvestMoonDuskTheme;
                night = harvestMoonNightTheme;
            }
            else
            {
                dawn = dawnTheme;
                day = dayTheme;
                dusk = duskTheme;
                night = nightTheme;
            }
        }

        private void SetActiveHarvestMoonThemeFlag(bool isHarvestMoon)
        {
            bool changed = _isHarvestMoonThemeActive != isHarvestMoon || !_hasPracticalApplied;
            _isHarvestMoonThemeActive = isHarvestMoon;
            if (changed)
            {
                OnHarvestMoonThemeChanged?.Invoke(isHarvestMoon);
            }
        }

        private void SyncVisionAndSubordinates(in EnvironmentLightingTheme.EvaluatedAtmosphereState state, DayPhase effectivePhase, bool isHarvestMoon, bool force)
        {
            bool isNight = effectivePhase == DayPhase.Night;
            if (!force && _hasPracticalApplied && _lastPracticalHarvestMoon == isHarvestMoon && _lastPracticalPhase == effectivePhase)
                return;

            _hasPracticalApplied = true;
            _lastPracticalHarvestMoon = isHarvestMoon;
            _lastPracticalPhase = effectivePhase;

            bool allowFlicker = isNight || (isHarvestMoon && state.PracticalMultiplier >= 0.30f);

            if (outdoorLighting != null)
                outdoorLighting.ApplyThemeState(state.PracticalTint, state.PracticalMultiplier, isNight && allowFlicker);
            if (shelterLantern != null)
                shelterLantern.ApplyThemeState(state.PracticalTint, state.PracticalMultiplier, isNight);
            if (safeZoneLighting != null)
                safeZoneLighting.ApplyThemeState(isHarvestMoon, isNight);

            OnOutdoorPracticalThemeChanged?.Invoke(state.PracticalTint, state.PracticalMultiplier, allowFlicker);

            if (ambientVfxController != null)
                ambientVfxController.ApplyThemeState(isHarvestMoon, isNight);

            if (visionSource != null)
            {
                if (isHarvestMoon)
                    visionSource.SetNightAtmosphereTint(bloodMoonVisionTint, bloodMoonVisionDarkness, bloodMoonVisionSaturation, bloodMoonVisionCenterBoost);
                else
                    visionSource.SetNightAtmosphereTint(normalNightVisionTint, normalNightVisionDarkness, normalNightVisionSaturation, normalNightVisionCenterBoost);
            }
        }

        /// <summary>
        /// Evaluates perceptual 4-stop dual-theme atmosphere, directional lighting, fog, post-processing,
        /// character night highlight, and subordinate practicals/VFX on discrete minute ticks (Zero-GC).
        /// </summary>
        public void EvaluateSunParameters(float hour)
        {
            if (_isCutsceneAtmosphereOverridden) return;

            if (sunLight == null || volumeController == null || ambientVfxController == null || visionSource == null)
            {
                ResolveComponents();
            }

            // Explicit check if system is in Night phase
            bool isNightPhase = (registeredTimeService != null)
                ? (registeredTimeService.IsNight || registeredTimeService.CurrentPhase == DayPhase.Night)
                : (currentPhase == DayPhase.Night);

            int activeDay = ResolveCurrentDay();
            bool isHarvestMoon = EnvironmentLightingTheme.IsHarvestMoonThemeActive(activeDay);
            SetActiveHarvestMoonThemeFlag(isHarvestMoon);

            DayPhase effectivePhase = isNightPhase
                ? DayPhase.Night
                : ((hour < 5.0f || hour >= 18.0f) ? DayPhase.Night
                : (hour < 7.5f ? DayPhase.Dawn
                : (hour > 15.5f ? DayPhase.Dusk : DayPhase.Day)));

            ResolveThemeSet(isHarvestMoon, out var tDawn, out var tDay, out var tDusk, out var tNight);
            var state = EnvironmentLightingTheme.EvaluatePerceptualCycle(
                hour, isNightPhase, isHarvestMoon, tDawn, tDay, tDusk, tNight);

            // Preserve subtle solar arc azimuth/elevation sweep during full daylight while keeping calibrated intensity & tint
            float lightPitch = state.LightEulerAngles.x;
            float lightYaw = state.LightEulerAngles.y;
            if (!isNightPhase && hour >= sunriseHour && hour < sunsetHour)
            {
                var solar = EnvironmentLightingTheme.EvaluateSolarTrajectory(
                    hour, sunriseHour, sunsetHour, sunriseAzimuth, sunsetAzimuth,
                    minElevation, maxElevation, afternoonStartHour,
                    noonKelvin, duskKelvin, kelvinFalloffExponent,
                    minDayIntensity, maxDayIntensity);
                lightPitch = solar.Elevation;
                lightYaw = solar.Azimuth;
            }

            ApplyLightParameters(lightPitch, lightYaw, state.LightColor, state.LightIntensity);
            SyncRenderSettingsState(in state);

            if (volumeController != null)
                volumeController.ApplyEvaluatedState(in state, (EnvironmentPhase)effectivePhase, isHarvestMoon);

            float highlightWeight = isNightPhase ? 1.0f : EvaluateNightHighlightWeight(hour);
            DispatchNightHighlightWeight(highlightWeight, isHarvestMoon);

            SyncVisionAndSubordinates(in state, effectivePhase, isHarvestMoon, force: false);
        }

        private void ApplyLightParameters(float pitch, float yaw, Color color, float intensity)
        {
            if (sunLight == null) return;

            sunLight.transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
            sunLight.color = color;
            sunLight.intensity = intensity;
        }

        private void SyncRenderSettingsState(in EnvironmentLightingTheme.EvaluatedAtmosphereState state)
        {
            ApplyAmbientAndFogDiscrete(
                state.AmbientSky,
                state.AmbientEquator,
                state.AmbientGround,
                state.FogEnabled,
                state.FogMode,
                state.FogColor,
                state.FogDensity,
                state.FogStart,
                state.FogEnd
            );
        }

        private void ApplyAmbientAndFogDiscrete(
            Color sky, Color equator, Color ground,
            bool fogEnabled, FogMode fogMode, Color fog, float fogDensity, float fogStart, float fogEnd)
        {
            if (RenderSettings.ambientMode != UnityEngine.Rendering.AmbientMode.Trilight)
            {
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            }

            if (cachedSkyColor != sky)
            {
                cachedSkyColor = sky;
                RenderSettings.ambientSkyColor = sky;
            }

            if (cachedEquatorColor != equator)
            {
                cachedEquatorColor = equator;
                RenderSettings.ambientEquatorColor = equator;
            }

            if (cachedGroundColor != ground)
            {
                cachedGroundColor = ground;
                RenderSettings.ambientGroundColor = ground;
            }

            if (RenderSettings.fog != fogEnabled)
            {
                RenderSettings.fog = fogEnabled;
            }

            if (cachedFogMode != fogMode || RenderSettings.fogMode != fogMode)
            {
                cachedFogMode = fogMode;
                RenderSettings.fogMode = fogMode;
            }

            if (cachedFogColor != fog)
            {
                cachedFogColor = fog;
                RenderSettings.fogColor = fog;
            }

            if (Mathf.Abs(cachedFogDensity - fogDensity) > 0.0001f)
            {
                cachedFogDensity = fogDensity;
                RenderSettings.fogDensity = fogDensity;
            }

            if (Mathf.Abs(cachedFogStart - fogStart) > 0.01f)
            {
                cachedFogStart = fogStart;
                RenderSettings.fogStartDistance = fogStart;
            }

            if (Mathf.Abs(cachedFogEnd - fogEnd) > 0.01f)
            {
                cachedFogEnd = fogEnd;
                RenderSettings.fogEndDistance = fogEnd;
            }
        }

        /// <summary>
        /// Clears cached RenderSettings values so the next sync re-applies external overrides (e.g., Storyline crimson sky).
        /// </summary>
        public void InvalidateRenderSettingsCache()
        {
            cachedSkyColor = Color.clear;
            cachedEquatorColor = Color.clear;
            cachedGroundColor = Color.clear;
            cachedFogColor = Color.clear;
            cachedFogMode = (FogMode)(-1);
            cachedFogDensity = -1f;
            cachedFogStart = -1f;
            cachedFogEnd = -1f;
            _hasPracticalApplied = false;
        }

        /// <summary>
        /// Forces immediate re-evaluation and application of RenderSettings and lights for the active time phase.
        /// </summary>
        public void ForceSyncCurrentAtmosphere()
        {
            InvalidateRenderSettingsCache();

            if (registeredTimeService == null)
            {
                registeredTimeService = ServiceLocator.Resolve<ITimeService>();
            }

            if (registeredTimeService != null)
            {
                bool isNight = registeredTimeService.IsNight || registeredTimeService.CurrentPhase == DayPhase.Night;
                currentPhase = registeredTimeService.CurrentPhase;
                if (isNight)
                {
                    ApplyPresetInstant(DayPhase.Night);
                }
                else if (registeredTimeService.UseContinuousTime)
                {
                    EvaluateSunParameters(registeredTimeService.CurrentHour);
                }
                else
                {
                    ApplyPresetInstant(currentPhase);
                }
                return;
            }

            if (TimeManager.Instance != null)
            {
                ApplyPresetInstant(TimeManager.Instance.currentPhase);
            }
            else
            {
                ApplyPresetInstant(currentPhase);
            }
        }

        /// <summary>
        /// Instantly applies lighting preset for the given Core DayPhase using the active Option A theme.
        /// Synchronizes sun, RenderSettings, volume, practical lights, vision mask, hero highlight, and ambient VFX.
        /// </summary>
        public void ApplyPresetInstant(DayPhase phase)
        {
            if (_isCutsceneAtmosphereOverridden) return;

            if (sunLight == null || outdoorLighting == null || shelterLantern == null || volumeController == null || safeZoneLighting == null || ambientVfxController == null || visionSource == null)
            {
                ResolveComponents();
            }

            currentPhase = phase;
            int activeDay = ResolveCurrentDay();
            bool isHarvestMoon = EnvironmentLightingTheme.IsHarvestMoonThemeActive(activeDay);
            SetActiveHarvestMoonThemeFlag(isHarvestMoon);

            ResolveThemeSet(isHarvestMoon, out var tDawn, out var tDay, out var tDusk, out var tNight);
            EnvironmentLightingTheme activeTheme = tDay;
            if (phase == DayPhase.Dawn) activeTheme = tDawn;
            else if (phase == DayPhase.Dusk) activeTheme = tDusk;
            else if (phase == DayPhase.Night) activeTheme = tNight;

            var state = activeTheme != null
                ? EnvironmentLightingTheme.EvaluatedAtmosphereState.FromTheme(activeTheme)
                : EnvironmentLightingTheme.CreateFallbackState((EnvironmentPhase)phase, isHarvestMoon);

            ApplyLightParameters(state.LightEulerAngles.x, state.LightEulerAngles.y, state.LightColor, state.LightIntensity);
            SyncRenderSettingsState(in state);

            if (volumeController != null)
                volumeController.ApplyPhaseSettingsInstant((EnvironmentPhase)phase, isHarvestMoon);

            float targetWeight = phase == DayPhase.Night ? 1.0f : (phase == DayPhase.Dusk ? 0.5f : 0.0f);
            DispatchNightHighlightWeight(targetWeight, isHarvestMoon);

            SyncVisionAndSubordinates(in state, phase, isHarvestMoon, force: true);
        }

        /// <summary>
        /// Overload accepting FeaturesTime.TimeManager.DayPhase for backward compatibility.
        /// </summary>
        public void ApplyPresetInstant(TimeManager.DayPhase phase)
        {
            if (_isCutsceneAtmosphereOverridden) return;

            if (registeredTimeService == null)
            {
                registeredTimeService = ServiceLocator.Resolve<ITimeService>();
            }

            if (registeredTimeService != null && registeredTimeService.UseContinuousTime && phase != TimeManager.DayPhase.Night)
            {
                ApplyPresetInstant(registeredTimeService.CurrentPhase);
                return;
            }

            ApplyPresetInstant(phase == TimeManager.DayPhase.Night ? DayPhase.Night : DayPhase.Day);
        }

        #endregion

        #region Character Night Highlight & Zero-GC Dispatch

        private void HandleReceiverRegistered(HeroNightHighlightReceiver receiver)
        {
            if (receiver != null && currentNightHighlightWeight >= 0f)
            {
                receiver.SetThemeProfile(_isHarvestMoonThemeActive);
                receiver.ApplyHighlightParameters(currentNightHighlightWeight);
            }
        }

        /// <summary>
        /// Explicit registration for dynamic character receivers.
        /// </summary>
        public void RegisterReceiver(HeroNightHighlightReceiver receiver)
        {
            if (receiver != null && currentNightHighlightWeight >= 0f)
            {
                receiver.SetThemeProfile(_isHarvestMoonThemeActive);
                receiver.ApplyHighlightParameters(currentNightHighlightWeight);
            }
        }

        /// <summary>
        /// Explicit unregistration for dynamic character receivers.
        /// </summary>
        public void UnregisterReceiver(HeroNightHighlightReceiver receiver)
        {
            // HeroNightHighlightReceiver uses static registry, no local storage required.
        }

        /// <summary>
        /// Evaluates smooth night highlight weight [0.0..1.0] based on astronomical hour.
        /// Guaranteed: 0.0 during full daylight (baseline preservation), 1.0 during night,
        /// and smooth Hermite curves during dusk and dawn transitions.
        /// </summary>
        public float EvaluateNightHighlightWeight(float hour)
        {
            if (currentPhase == DayPhase.Night || (registeredTimeService != null && registeredTimeService.IsNight))
            {
                return 1.0f;
            }

            hour = Mathf.Repeat(hour, 24f);

            // Daytime (06:00 to 16:00): Exactly 0.0 (Daytime Baseline preserved)
            if (hour >= dawnHighlightEndHour && hour <= duskHighlightStartHour)
            {
                return 0.0f;
            }

            // Dusk transition (16:00 to 18:00): 0.0 -> 1.0
            if (hour > duskHighlightStartHour && hour < duskHighlightFullHour)
            {
                float t = (hour - duskHighlightStartHour) / (duskHighlightFullHour - duskHighlightStartHour);
                return Mathf.SmoothStep(0.0f, 1.0f, t);
            }

            // Dawn transition (05:00 to 06:00): 1.0 -> 0.0
            if (hour >= dawnHighlightStartHour && hour < dawnHighlightEndHour)
            {
                float t = (hour - dawnHighlightStartHour) / (dawnHighlightEndHour - dawnHighlightStartHour);
                return Mathf.SmoothStep(1.0f, 0.0f, t);
            }

            // Full Night (18:00 to 05:00): Exactly 1.0
            return 1.0f;
        }

        /// <summary>
        /// Dispatches night highlight weight and theme profile to all registered character receivers with 0 Bytes GC.
        /// </summary>
        private void DispatchNightHighlightWeight(float weight, bool isHarvestMoon)
        {
            if (Mathf.Approximately(currentNightHighlightWeight, weight) && _lastHighlightHarvestMoon == isHarvestMoon)
            {
                return;
            }

            currentNightHighlightWeight = weight;
            _lastHighlightHarvestMoon = isHarvestMoon;

            var receivers = HeroNightHighlightReceiver.ActiveReceivers;
            if (receivers != null && receivers.Count > 0)
            {
                for (int i = 0; i < receivers.Count; i++)
                {
                    if (receivers[i] != null)
                    {
                        receivers[i].SetThemeProfile(isHarvestMoon);
                        receivers[i].ApplyHighlightParameters(weight);
                    }
                }
            }
            else
            {
                var found = UnityEngine.Object.FindObjectsByType<HeroNightHighlightReceiver>(FindObjectsSortMode.None);
                for (int i = 0; i < found.Length; i++)
                {
                    if (found[i] != null)
                    {
                        found[i].SetThemeProfile(isHarvestMoon);
                        found[i].ApplyHighlightParameters(weight);
                    }
                }
            }
        }

        #endregion
    }
}

namespace FeaturesTime.Atmosphere
{
    // Type forward alias to ensure existing codebase references resolve smoothly
    public class LightingAndAtmosphereDirector : Features.Time.Atmosphere.LightingAndAtmosphereDirector
    {
    }
}
