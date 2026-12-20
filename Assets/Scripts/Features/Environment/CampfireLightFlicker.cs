using UnityEngine;
using FeaturesTime;
using FeaturesTime.Atmosphere;
using FeaturesRendering.Lighting;

namespace FeaturesEnvironment
{
    /// <summary>
    /// Controls the campfire: lights up organically at night and turns off during the day.
    /// Drives Point Light flicker (Perlin Noise), ember emission (EmbersCore),
    /// and flame (FX_Campfire_Flames) and spark (FX_Campfire_Sparks) particle systems.
    /// </summary>
    [RequireComponent(typeof(Light))]
    public class CampfireLightFlicker : MonoBehaviour
    {
        [Header("Light Settings")]
        [SerializeField] private float baseIntensity = 6.0f;
        [SerializeField] private float flickerRange = 1.5f;
        [SerializeField] private float flickerSpeed = 6.0f;

        [Header("Particle References (Auto-resolved if null)")]
        [SerializeField] private ParticleSystem flameParticles;
        [SerializeField] private ParticleSystem sparkParticles;

        [Header("Embers Visuals")]
        [SerializeField] private Renderer embersRenderer;
        [ColorUsage(true, true)]
        [SerializeField] private Color nightEmbersColor = new Color(2.0f, 0.6f, 0.1f, 1.0f);
        [SerializeField] private Color dayEmbersColor = Color.black;

        private Light fireLight;
        private Vector3 basePosition;
        private float noiseOffset;
        private bool isNightActive = true;
        private bool isSubscribed = false;
        private bool _hasThemeOverride;
        private float _activeBaseIntensity;
        private bool _activeAllowFlicker;
        private MaterialPropertyBlock propBlock;
        private static readonly int EmissionColorID = Shader.PropertyToID("_EmissionColor");

        private void Awake()
        {
            fireLight = GetComponent<Light>();
            basePosition = transform.localPosition;
            noiseOffset = Random.Range(0f, 100f);
            if (propBlock == null) propBlock = new MaterialPropertyBlock();

            ResolveReferences();
        }

        private void ResolveReferences()
        {
            if (fireLight == null) fireLight = GetComponent<Light>();
            if (propBlock == null) propBlock = new MaterialPropertyBlock();

            Transform parent = transform.parent;
            if (parent != null)
            {
                if (flameParticles == null)
                {
                    var t = parent.Find("FX_Campfire_Flames");
                    if (t != null) flameParticles = t.GetComponent<ParticleSystem>();
                }
                if (sparkParticles == null)
                {
                    var t = parent.Find("FX_Campfire_Sparks");
                    if (t != null) sparkParticles = t.GetComponent<ParticleSystem>();
                }
                if (embersRenderer == null)
                {
                    var t = parent.Find("EmbersCore");
                    if (t != null) embersRenderer = t.GetComponent<Renderer>();
                }
            }
        }

        private void Start()
        {
            EnsureSubscriptions();

            bool isNight = false;
            if (DayNightTimeManager.Instance != null)
            {
                isNight = DayNightTimeManager.Instance.CurrentPhase == EnvironmentPhase.Night;
            }
            else if (TimeManager.Instance != null)
            {
                isNight = TimeManager.Instance.currentPhase == TimeManager.DayPhase.Night;
            }

            SetCampfireState(isNight, instant: true);
        }

        private void OnEnable()
        {
            EnsureSubscriptions();
            Features.Time.Atmosphere.LightingAndAtmosphereDirector.OnOutdoorPracticalThemeChanged -= HandlePracticalThemeChanged;
            Features.Time.Atmosphere.LightingAndAtmosphereDirector.OnOutdoorPracticalThemeChanged += HandlePracticalThemeChanged;
        }

        private void EnsureSubscriptions()
        {
            bool subscribedAny = false;
            if (TimeManager.Instance != null)
            {
                TimeManager.Instance.OnPhaseChanged -= HandleTimeManagerPhaseChanged;
                TimeManager.Instance.OnPhaseChanged += HandleTimeManagerPhaseChanged;
                subscribedAny = true;
            }

            if (DayNightTimeManager.Instance != null)
            {
                DayNightTimeManager.Instance.OnTimePhaseChanged -= HandleDayNightPhaseChanged;
                DayNightTimeManager.Instance.OnTimePhaseChanged += HandleDayNightPhaseChanged;
                subscribedAny = true;
            }

            if (subscribedAny)
            {
                isSubscribed = true;
            }
        }

        private void OnDisable()
        {
            if (TimeManager.Instance != null)
            {
                TimeManager.Instance.OnPhaseChanged -= HandleTimeManagerPhaseChanged;
            }

            if (DayNightTimeManager.Instance != null)
            {
                DayNightTimeManager.Instance.OnTimePhaseChanged -= HandleDayNightPhaseChanged;
            }
            Features.Time.Atmosphere.LightingAndAtmosphereDirector.OnOutdoorPracticalThemeChanged -= HandlePracticalThemeChanged;
            isSubscribed = false;
        }

        private void HandlePracticalThemeChanged(Color tint, float multiplier, bool isLit)
        {
            ApplyThemeState(tint, multiplier, isLit);
        }

        private void HandleTimeManagerPhaseChanged(TimeManager.DayPhase newPhase)
        {
            if (Features.Time.Atmosphere.LightingAndAtmosphereDirector.Instance != null) return;
            SetCampfireState(newPhase == TimeManager.DayPhase.Night, instant: false);
        }

        private void HandleDayNightPhaseChanged(EnvironmentPhase envPhase)
        {
            if (Features.Time.Atmosphere.LightingAndAtmosphereDirector.Instance != null) return;
            SetCampfireState(envPhase == EnvironmentPhase.Night, instant: false);
        }

        public void SetCampfireState(bool isNight, bool instant = false)
        {
            isNightActive = isNight;
            ResolveReferences();

            if (fireLight != null)
            {
                fireLight.enabled = isNight;
                if (!isNight)
                {
                    fireLight.intensity = 0f;
                    transform.localPosition = basePosition;
                }
            }

            if (flameParticles != null)
            {
                if (isNight)
                {
                    if (!flameParticles.isPlaying) flameParticles.Play();
                }
                else
                {
                    flameParticles.Stop(true, instant ? ParticleSystemStopBehavior.StopEmittingAndClear : ParticleSystemStopBehavior.StopEmitting);
                }
            }

            if (sparkParticles != null)
            {
                if (isNight)
                {
                    if (!sparkParticles.isPlaying) sparkParticles.Play();
                }
                else
                {
                    sparkParticles.Stop(true, instant ? ParticleSystemStopBehavior.StopEmittingAndClear : ParticleSystemStopBehavior.StopEmitting);
                }
            }

            if (embersRenderer != null)
            {
                if (propBlock == null) propBlock = new MaterialPropertyBlock();
                embersRenderer.GetPropertyBlock(propBlock);
                Color emissiveColor = isNight ? nightEmbersColor : dayEmbersColor;
                propBlock.SetColor(EmissionColorID, emissiveColor);
                embersRenderer.SetPropertyBlock(propBlock);
            }
        }

        public void ApplyThemeState(Color tint, float relativeMultiplier, bool isLit)
        {
            ResolveReferences();
            _hasThemeOverride = true;
            _activeAllowFlicker = isLit && relativeMultiplier > 0.05f;
            _activeBaseIntensity = Mathf.Max(0f, baseIntensity * relativeMultiplier);
            isNightActive = _activeAllowFlicker;

            if (fireLight != null)
            {
                fireLight.color = tint;
                fireLight.enabled = _activeAllowFlicker;
                fireLight.intensity = _activeAllowFlicker ? _activeBaseIntensity : 0f;
                if (!_activeAllowFlicker) transform.localPosition = basePosition;
            }

            if (flameParticles != null)
            {
                if (_activeAllowFlicker) { if (!flameParticles.isPlaying) flameParticles.Play(); }
                else flameParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }

            if (sparkParticles != null)
            {
                if (_activeAllowFlicker) { if (!sparkParticles.isPlaying) sparkParticles.Play(); }
                else sparkParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }

            if (embersRenderer != null)
            {
                if (propBlock == null) propBlock = new MaterialPropertyBlock();
                embersRenderer.GetPropertyBlock(propBlock);
                Color emissiveColor = _activeAllowFlicker ? (nightEmbersColor * Mathf.Max(0.35f, relativeMultiplier)) : dayEmbersColor;
                propBlock.SetColor(EmissionColorID, emissiveColor);
                embersRenderer.SetPropertyBlock(propBlock);
            }
        }

        private void Update()
        {
            if (!isSubscribed)
            {
                EnsureSubscriptions();
            }

            if (fireLight == null || !isNightActive) return;

            float noise = Mathf.PerlinNoise(Time.time * flickerSpeed, noiseOffset);
            float effectiveBase = _hasThemeOverride ? _activeBaseIntensity : baseIntensity;
            fireLight.intensity = Mathf.Max(0f, effectiveBase + (noise - 0.5f) * flickerRange);

            // Micro offset for flame position
            float posX = (Mathf.PerlinNoise(Time.time * 4f, noiseOffset + 10f) - 0.5f) * 0.08f;
            float posZ = (Mathf.PerlinNoise(Time.time * 4f, noiseOffset + 20f) - 0.5f) * 0.08f;
            transform.localPosition = basePosition + new Vector3(posX, 0f, posZ);
        }
    }
}
