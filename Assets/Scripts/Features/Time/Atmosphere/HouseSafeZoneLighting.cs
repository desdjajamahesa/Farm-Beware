using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using FeaturesRendering.Lighting;

namespace FeaturesTime.Atmosphere
{
    /// <summary>
    /// Manages interior house lighting as a Safe Zone (Industry-Standard Dual-Source).
    /// Supports Key Downlight (Spot) + Ambient Radiosity Fill (Point) hierarchy,
    /// Kelvin color temperature calibration, emissive material synchronization, and smooth day/night transitions.
    /// </summary>
    [DisallowMultipleComponent]
    public class HouseSafeZoneLighting : PhaseLightingControllerBase
    {
        [System.Serializable]
        public class RoomLightingGroup
        {
            public string roomName = "Room";

            [Header("Light References")]
            [Tooltip("Key Downlight (Spot Light menghadap ke bawah dari plafon dengan Soft Shadows).")]
            public Light downlight;

            [Tooltip("Ambient Fill Light (Point Light lembut di tengah ruangan untuk radiosity).")]
            public Light fillLight;

            [Tooltip("Renderer kap lampu / fixture fisik untuk pendaran HDR Emissive.")]
            public Renderer fixtureRenderer;

            [Header("Color & Temperature")]
            [Tooltip("Suhu Kelvin warna lampu (misal: 6500K putih netral, atau 2500K amber hangat).")]
            [Range(1000f, 15000f)]
            public float colorTemperatureKelvin = 6500f;

            [Tooltip("Warna filter pengali (default: putih).")]
            public Color lightColorFilter = Color.white;

            [Header("Night Preset (Safe Zone Aktif - Kalibrasi Fisis Lembut)")]
            [Tooltip("Intensitas Key Downlight saat malam (rentang 3.5 - 5.5 lux).")]
            [Min(0f)] public float nightDownlightIntensity = 4.5f;

            [Tooltip("Intensitas Ambient Fill saat malam (rentang 0.8 - 1.5 lux).")]
            [Min(0f)] public float nightFillIntensity = 1.0f;

            [Header("Day Preset")]
            [Min(0f)] public float dayDownlightIntensity = 0.0f;
            [Min(0f)] public float dayFillIntensity = 0.0f;

            [Header("Micro-Ambiance")]
            [Tooltip("Aktifkan animasi kedip mikro organik (misal untuk lentera teras / bohlam gudang).")]
            public bool enableMicroFlicker = false;

            [Range(0.01f, 0.25f)] public float flickerAmount = 0.06f;
            [Range(0.5f, 15f)] public float flickerSpeed = 4.0f;

            [System.NonSerialized] public float currentDownlightBaseIntensity;
            [System.NonSerialized] public float currentFillBaseIntensity;

            public Color GetEvaluatedColor()
            {
                Color kelvinColor = EnvironmentLightingTheme.ConvertKelvinToRGB(colorTemperatureKelvin);
                return kelvinColor * lightColorFilter;
            }
        }

        [System.Serializable]
        public class LightEntry
        {
            public Light targetLight;
            public float nightIntensity = 4.0f;
            public float dayIntensity = 0.0f;
            public Color lightColor = Color.white;
        }

        [Header("Room Groups (Dual-Source Architecture)")]
        [SerializeField] private List<RoomLightingGroup> rooms = new List<RoomLightingGroup>();

        [Header("Legacy Managed Lights (Optional / Backward Compatible)")]
        [SerializeField] private List<LightEntry> lights = new List<LightEntry>();

        private MaterialPropertyBlock propBlock;
        private float[] _startDownlights;
        private float[] _startFills;
        private float[] _legacyStarts;
        private static readonly int EmissionColorID = Shader.PropertyToID("_EmissionColor");

        public List<RoomLightingGroup> Rooms => rooms;

        private void Awake()
        {
            propBlock = new MaterialPropertyBlock();
        }

        protected override void OnTransitionPrepare(bool isNight)
        {
            if (_startDownlights == null || _startDownlights.Length != rooms.Count)
            {
                _startDownlights = new float[rooms.Count];
                _startFills = new float[rooms.Count];
            }
            if (_legacyStarts == null || _legacyStarts.Length != lights.Count)
                _legacyStarts = new float[lights.Count];

            for (int i = 0; i < rooms.Count; i++)
            {
                var r = rooms[i];
                Color col = r.GetEvaluatedColor();
                if (r.downlight != null)
                {
                    _startDownlights[i] = r.downlight.intensity;
                    r.downlight.color = col;
                    if (!r.downlight.gameObject.activeSelf) r.downlight.gameObject.SetActive(true);
                }
                if (r.fillLight != null)
                {
                    _startFills[i] = r.fillLight.intensity;
                    r.fillLight.color = col;
                    if (!r.fillLight.gameObject.activeSelf) r.fillLight.gameObject.SetActive(true);
                }
                UpdateFixtureEmission(r, isNight ? 1.0f : 0.0f);
            }

            for (int i = 0; i < lights.Count; i++)
            {
                Light l = lights[i].targetLight;
                if (l == null) continue;
                _legacyStarts[i] = l.intensity;
                l.color = lights[i].lightColor;
                if (!l.gameObject.activeSelf) l.gameObject.SetActive(true);
            }
        }

        protected override void OnTransitionStep(bool isNight, float t)
        {
            float emission = Mathf.Lerp(isNight ? 0f : 1f, isNight ? 1f : 0f, t);
            for (int i = 0; i < rooms.Count; i++)
            {
                var r = rooms[i];
                if (r.downlight != null)
                {
                    r.downlight.intensity = Mathf.Lerp(_startDownlights[i], isNight ? r.nightDownlightIntensity : r.dayDownlightIntensity, t);
                    r.currentDownlightBaseIntensity = r.downlight.intensity;
                }
                if (r.fillLight != null)
                {
                    r.fillLight.intensity = Mathf.Lerp(_startFills[i], isNight ? r.nightFillIntensity : r.dayFillIntensity, t);
                    r.currentFillBaseIntensity = r.fillLight.intensity;
                }
                UpdateFixtureEmission(r, emission);
            }

            for (int i = 0; i < lights.Count; i++)
            {
                if (lights[i].targetLight != null)
                    lights[i].targetLight.intensity = Mathf.Lerp(_legacyStarts[i], isNight ? lights[i].nightIntensity : lights[i].dayIntensity, t);
            }
        }

        protected override void OnTransitionFinalize(bool isNight)
        {
            for (int i = 0; i < rooms.Count; i++)
            {
                var r = rooms[i];
                Color col = r.GetEvaluatedColor();
                float targetDown = isNight ? r.nightDownlightIntensity : r.dayDownlightIntensity;
                float targetFill = isNight ? r.nightFillIntensity : r.dayFillIntensity;
                if (r.downlight != null)
                {
                    r.downlight.color = col;
                    r.downlight.intensity = targetDown;
                    r.downlight.enabled = targetDown > 0.001f;
                    r.currentDownlightBaseIntensity = targetDown;
                }
                if (r.fillLight != null)
                {
                    r.fillLight.color = col;
                    r.fillLight.intensity = targetFill;
                    r.fillLight.enabled = targetFill > 0.001f;
                    r.currentFillBaseIntensity = targetFill;
                }
                UpdateFixtureEmission(r, isNight ? 1.0f : 0.0f);
            }

            for (int i = 0; i < lights.Count; i++)
            {
                Light l = lights[i].targetLight;
                if (l == null) continue;
                float targetVal = isNight ? lights[i].nightIntensity : lights[i].dayIntensity;
                l.color = lights[i].lightColor;
                l.intensity = targetVal;
                l.enabled = targetVal > 0.001f;
            }
        }

        protected override bool ShouldRunFlicker(bool isNight) => isNight && HasAnyFlickerRooms();

        private void UpdateFixtureEmission(RoomLightingGroup r, float normalizedIntensity)
        {
            if (r.fixtureRenderer == null) return;

            if (propBlock == null) propBlock = new MaterialPropertyBlock();
            r.fixtureRenderer.GetPropertyBlock(propBlock);

            Color evaluatedColor = r.GetEvaluatedColor();
            // HDR exposure calibrated for cozy ambient without blinding bloom
            Color hdrEmission = evaluatedColor * (normalizedIntensity * 1.2f);
            propBlock.SetColor(EmissionColorID, hdrEmission);
            r.fixtureRenderer.SetPropertyBlock(propBlock);
        }

        private bool HasAnyFlickerRooms()
        {
            for (int i = 0; i < rooms.Count; i++)
            {
                if (rooms[i].enableMicroFlicker) return true;
            }
            return false;
        }

        protected override IEnumerator FlickerRoutine()
        {
            while (true)
            {
                float time = Time.time;
                for (int i = 0; i < rooms.Count; i++)
                {
                    var r = rooms[i];
                    if (!r.enableMicroFlicker || r.downlight == null || !r.downlight.enabled) continue;

                    // Organic Perlin noise for subtle variation
                    float noise = Mathf.PerlinNoise(time * r.flickerSpeed + (i * 17.13f), 0f);
                    float factor = 1.0f + (noise - 0.5f) * 2.0f * r.flickerAmount;
                    r.downlight.intensity = r.currentDownlightBaseIntensity * factor;
                }
                yield return null;
            }
        }

        public void ApplyThemeState(bool isHarvestMoon, bool isNight)
        {
            StopActiveCoroutines();
            float mult = isNight ? (isHarvestMoon ? 1.25f : 1.08f) : 0.0f;
            Color warmOverride = isHarvestMoon
                ? new Color(1.0f, 0.78f, 0.52f, 1.0f)
                : new Color(1.0f, 0.86f, 0.68f, 1.0f);

            for (int i = 0; i < rooms.Count; i++)
            {
                var r = rooms[i];
                Color col = r.GetEvaluatedColor() * warmOverride;
                float targetDown = isNight ? (r.nightDownlightIntensity * mult) : r.dayDownlightIntensity;
                float targetFill = isNight ? (r.nightFillIntensity * mult) : r.dayFillIntensity;
                if (r.downlight != null)
                {
                    r.downlight.color = col;
                    r.downlight.intensity = targetDown;
                    r.downlight.enabled = targetDown > 0.001f;
                    r.currentDownlightBaseIntensity = targetDown;
                }
                if (r.fillLight != null)
                {
                    r.fillLight.color = col;
                    r.fillLight.intensity = targetFill;
                    r.fillLight.enabled = targetFill > 0.001f;
                    r.currentFillBaseIntensity = targetFill;
                }
                UpdateFixtureEmission(r, isNight ? mult : 0.0f);
            }

            if (ShouldRunFlicker(isNight))
                flickerCoroutine = StartCoroutine(FlickerRoutine());
        }

        public void RegisterLight(Light l, float nightIntensity = 4.0f, float dayIntensity = 0.0f)
        {
            if (l == null) return;
            lights.Add(new LightEntry
            {
                targetLight = l,
                nightIntensity = nightIntensity,
                dayIntensity = dayIntensity,
                lightColor = Color.white
            });
        }

        [ContextMenu("Enforce Physical Calibration (Range 22m, Spot 135, Layers)")]
        public void EnforcePhysicalCalibration()
        {
            for (int i = 0; i < rooms.Count; i++)
            {
                var r = rooms[i];
                if (r.downlight != null)
                {
                    r.downlight.type = LightType.Spot;
                    r.downlight.range = 22.0f;
                    r.downlight.spotAngle = 135f;
                    r.downlight.innerSpotAngle = 85f;
                    r.downlight.shadows = LightShadows.Soft;
                    r.downlight.shadowStrength = 0.7f;
                    r.downlight.shadowNormalBias = 0.35f;
                    r.downlight.shadowBias = 0.05f;
                    r.downlight.shadowNearPlane = 0.1f;
                    r.downlight.renderingLayerMask = 1 | 2; // Layer 1 (Default/Floor/Furniture) | Layer 2 (Interior)
                }

                if (r.fillLight != null)
                {
                    r.fillLight.type = LightType.Point;
                    r.fillLight.range = 20.0f;
                    r.fillLight.shadows = LightShadows.None;
                    r.fillLight.renderingLayerMask = 1 | 2; // Layer 1 (Default/Floor/Furniture) | Layer 2 (Interior)
                }
            }
            Debug.Log("[HouseSafeZoneLighting] Physical calibration enforced across all rooms.");
        }
    }
}
