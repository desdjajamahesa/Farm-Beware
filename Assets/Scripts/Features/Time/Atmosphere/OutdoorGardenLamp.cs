using UnityEngine;

namespace FeaturesTime.Atmosphere
{
    /// <summary>
    /// Outdoor garden lamp component (Garden Lamp - Dual Source Architecture).
    /// Controls Point Light (surrounding radiosity) + Spot Downlight (bright ground projection),
    /// as well as glass bulb cover and incandescent filament with MaterialPropertyBlock support (Zero-GC)
    /// and organic flickering effect.
    /// </summary>
    [SelectionBase]
    [DisallowMultipleComponent]
    public class OutdoorGardenLamp : MonoBehaviour
    {
        [Header("Light References")]
        [Tooltip("Komponen Point Light untuk pencahayaan ambient sekeliling (karakter, monster, tiang).")]
        [SerializeField] private Light lampLight;

        [Tooltip("Komponen Spot Downlight untuk proyeksi cahaya kuat terfokus ke permukaan tanah.")]
        [SerializeField] private Light downLight;

        [Tooltip("Renderer mesh bohlam lentera luar.")]
        [SerializeField] private Renderer bulbRenderer;

        [Tooltip("Renderer inti filamen pijar di dalam bohlam.")]
        [SerializeField] private Renderer filamentRenderer;

        [Header("Lighting Calibration")]
        [Tooltip("Intensitas Point Light saat malam hari (lux).")]
        [SerializeField] [Min(0f)] private float nightPointIntensity = 7.5f;

        [Tooltip("Intensitas Spot Downlight saat malam hari (lux). Proyeksi tanah terang.")]
        [SerializeField] [Min(0f)] private float nightDownIntensity = 14.0f;

        [Tooltip("Intensitas cahaya saat siang hari (0 lux / mati).")]
        [SerializeField] [Min(0f)] private float dayIntensity = 0.0f;

        [Tooltip("Jangkauan Point Light sekeliling.")]
        [SerializeField] [Range(2f, 30f)] private float pointRange = 15.0f;

        [Tooltip("Jangkauan Spot Downlight ke tanah.")]
        [SerializeField] [Range(2f, 20f)] private float downRange = 9.0f;

        [Tooltip("Warna cahaya lampu taman (default: putih bersih / neutral white).")]
        [SerializeField] private Color lightColor = Color.white;

        [Header("Bulb Visuals (Day & Night)")]
        [Tooltip("Warna pendaran HDR bohlam saat malam hari (putih bersih / neutral white glow).")]
        [SerializeField] [ColorUsage(true, true)] private Color nightBulbColor = new Color(1.2f, 1.2f, 1.2f, 1.0f);

        [Tooltip("Warna kaca bohlam saat siang hari (frosted milky glass).")]
        [SerializeField] private Color dayBulbColor = new Color(0.96f, 0.93f, 0.85f, 1.0f);

        [Tooltip("Warna inti filamen pijar saat malam hari (putih pijar HDR).")]
        [SerializeField] [ColorUsage(true, true)] private Color nightFilamentColor = new Color(2.0f, 2.0f, 2.0f, 1.0f);

        [Tooltip("Warna inti filamen saat siang hari (kawat tungsten gelap).")]
        [SerializeField] private Color dayFilamentColor = new Color(0.35f, 0.28f, 0.18f, 1.0f);

        [Header("Micro Ambiance / Flicker")]
        [Tooltip("Aktifkan animasi kedip halus/organik saat malam hari.")]
        [SerializeField] private bool enableFlicker = true;

        [Tooltip("Amplitudo fluktuasi kedip (misal: 0.04 = fluktuasi 4%).")]
        [SerializeField] [Range(0.01f, 0.2f)] private float flickerAmount = 0.04f;

        [Tooltip("Kecepatan kedip Perlin noise.")]
        [SerializeField] [Range(0.5f, 10f)] private float flickerSpeed = 3.5f;

        [Tooltip("Enable soft shadow casting on the spot downlight (disabled by default to fit URP's 1024x1024 additional shadow atlas).")]
        [SerializeField] private bool castShadows = false;

        private MaterialPropertyBlock propBlock;
        private static readonly int BaseColorID = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorID = Shader.PropertyToID("_EmissionColor");
        private float seed;
        private bool _baseCached;
        private Color _baseLightColor;
        private Color _baseNightBulbColor;
        private Color _baseNightFilamentColor;
        private float _activeMultiplier = 1.0f;
        private Color _activeTint = Color.white;
        private bool _hasThemeOverride;

        public Light LampLight => lampLight;
        public Light DownLight => downLight;
        public Renderer BulbRenderer => bulbRenderer;
        public Renderer FilamentRenderer => filamentRenderer;
        public bool EnableFlicker => enableFlicker;
        public float FlickerAmount => flickerAmount;
        public float FlickerSpeed => flickerSpeed;
        public float NightPointIntensity { get => nightPointIntensity; set => nightPointIntensity = value; }
        public float NightDownIntensity { get => nightDownIntensity; set => nightDownIntensity = value; }
        public Color NightBulbColor { get => nightBulbColor; set => nightBulbColor = value; }
        public Color NightFilamentColor { get => nightFilamentColor; set => nightFilamentColor = value; }

        private void Awake()
        {
            if (propBlock == null) propBlock = new MaterialPropertyBlock();
            seed = (transform.position.x * 12.9898f + transform.position.z * 78.233f) % 1000f;
            CacheBaseValues();
            ApplyLightSettings();
        }

        private void CacheBaseValues()
        {
            if (_baseCached) return;
            _baseLightColor = lightColor;
            _baseNightBulbColor = nightBulbColor;
            _baseNightFilamentColor = nightFilamentColor;
            _activeTint = lightColor;
            _baseCached = true;
        }

        private void OnValidate()
        {
            ApplyLightSettings();
        }

        public void ApplyLightSettings()
        {
            if (lampLight != null)
            {
                lampLight.type = LightType.Point;
                lampLight.range = pointRange;
                lampLight.color = lightColor;
                lampLight.shadows = LightShadows.None;
            }

            if (downLight != null)
            {
                downLight.type = LightType.Spot;
                downLight.range = downRange;
                downLight.spotAngle = 135f;
                downLight.innerSpotAngle = 80f;
                downLight.color = lightColor;
                downLight.shadows = castShadows ? LightShadows.Soft : LightShadows.None;
                downLight.shadowStrength = 0.6f;
                downLight.shadowBias = 0.05f;
                downLight.shadowNormalBias = 0.35f;
                downLight.shadowNearPlane = 0.2f;
            }
        }

        /// <summary>
        /// Applies theme tint and relative multiplier (e.g., 0.10x Normal Day, 1.00x Normal Night, 0.35x Overcast Day, 1.35x Blood Moon Night).
        /// Preserves castShadows = false by default so URP's 1024x1024 additional shadow atlas never overflows.
        /// </summary>
        public void ApplyThemeModulation(Color tint, float relativeMultiplier, float flickerFactor = 1.0f)
        {
            CacheBaseValues();
            _hasThemeOverride = true;
            _activeTint = tint;
            _activeMultiplier = Mathf.Max(0f, relativeMultiplier);
            SetNormalizedNight(_activeMultiplier, flickerFactor);
        }

        /// <summary>
        /// Sets lighting intensity based on Day-Night interpolation (0.0 = Pure Day, 1.0+ = Night / Blood Moon boost).
        /// </summary>
        public void SetNormalizedNight(float t, float flickerFactor = 1.0f)
        {
            CacheBaseValues();
            float clampedLerp = Mathf.Max(0f, t);
            Color effectiveLightCol = _hasThemeOverride ? _activeTint : _baseLightColor;
            Color effectiveBulbCol = _hasThemeOverride
                ? new Color(_activeTint.r * 1.35f, _activeTint.g * 1.35f, _activeTint.b * 1.35f, 1.0f)
                : _baseNightBulbColor;
            Color effectiveFilCol = _hasThemeOverride
                ? new Color(_activeTint.r * 2.1f, _activeTint.g * 2.1f, _activeTint.b * 2.1f, 1.0f)
                : _baseNightFilamentColor;

            if (lampLight != null)
            {
                lampLight.color = effectiveLightCol;
                float targetPoint = Mathf.LerpUnclamped(dayIntensity, nightPointIntensity, clampedLerp);
                float finalPoint = Mathf.Max(0f, targetPoint * flickerFactor);
                lampLight.intensity = finalPoint;
                lampLight.enabled = finalPoint > 0.001f;
            }

            if (downLight != null)
            {
                downLight.color = effectiveLightCol;
                float targetDown = Mathf.LerpUnclamped(dayIntensity, nightDownIntensity, clampedLerp);
                float finalDown = Mathf.Max(0f, targetDown * flickerFactor);
                downLight.intensity = finalDown;
                downLight.enabled = finalDown > 0.001f;
            }

            if (propBlock == null) propBlock = new MaterialPropertyBlock();

            float visT = Mathf.Clamp01(clampedLerp);
            // Configure outer bulb visuals
            if (bulbRenderer != null)
            {
                bulbRenderer.GetPropertyBlock(propBlock);
                Color targetBulb = Color.Lerp(dayBulbColor, effectiveBulbCol * flickerFactor, visT);
                propBlock.SetColor(BaseColorID, targetBulb);
                Color targetBulbEmission = Color.Lerp(Color.black, effectiveBulbCol * (flickerFactor * clampedLerp), Mathf.Clamp01(clampedLerp > 0.001f ? 1f : 0f));
                propBlock.SetColor(EmissionColorID, targetBulbEmission);
                bulbRenderer.SetPropertyBlock(propBlock);
            }

            // Configure inner incandescent filament visuals
            if (filamentRenderer != null)
            {
                filamentRenderer.GetPropertyBlock(propBlock);
                Color targetFil = Color.Lerp(dayFilamentColor, effectiveFilCol * flickerFactor, visT);
                propBlock.SetColor(BaseColorID, targetFil);
                Color targetFilEmission = Color.Lerp(Color.black, effectiveFilCol * (flickerFactor * clampedLerp), Mathf.Clamp01(clampedLerp > 0.001f ? 1f : 0f));
                propBlock.SetColor(EmissionColorID, targetFilEmission);
                filamentRenderer.SetPropertyBlock(propBlock);
            }
        }

        /// <summary>
        /// Evaluates Perlin noise flicker factor at a given time.
        /// </summary>
        public float EvaluateFlicker(float time)
        {
            if (!enableFlicker) return 1.0f;
            float noise = Mathf.PerlinNoise(time * flickerSpeed + seed, 0f);
            return 1.0f + (noise - 0.5f) * 2.0f * flickerAmount;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1.0f, 0.58f, 0.18f, 0.25f);
            Vector3 lightPos = lampLight != null ? lampLight.transform.position : transform.position + Vector3.up * 2.2f;
            Gizmos.DrawWireSphere(lightPos, pointRange);
        }
    }
}
