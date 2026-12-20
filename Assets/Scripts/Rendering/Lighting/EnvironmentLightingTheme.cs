using System;
using UnityEngine;

namespace FeaturesRendering.Lighting
{
    /// <summary>
    /// Defines 24-hour environmental time phases.
    /// </summary>
    public enum EnvironmentPhase
    {
        Dawn = 0,       // Dawn / Early Morning (05:00 - 07:00)
        Day = 1,        // Daytime (07:00 - 17:00)
        Dusk = 2,       // Dusk / Late Afternoon (17:00 - 19:30)
        Night = 3       // Night / Night Brawl (19:30 - 05:00)
    }

    public enum AmbienceThemeKind
    {
        MediterraneanToon = 0,
        GothicGrimdark = 1
    }

    /// <summary>
    /// ScriptableObject serving as a Dependency Injection (DI) data asset
    /// for lighting and atmospheric environment configuration in Unity 6 URP.
    /// Stores Kelvin temperature palette, Adaptive Probe Volumes (APV) intensity,
    /// atmospheric fog, and exposure compensation (EV).
    /// </summary>
    [CreateAssetMenu(fileName = "New_EnvironmentLightingTheme", menuName = "Farm-Beware/Rendering/Environment Lighting Theme")]
    public class EnvironmentLightingTheme : ScriptableObject
    {
        [Header("Theme Metadata")]
        [Tooltip("Nama identifikasi tema atmosfer ini.")]
        [SerializeField] private string themeName = "Daylight Clean";

        [Tooltip("Fase waktu yang diasosiasikan dengan tema ini.")]
        [SerializeField] private EnvironmentPhase associatedPhase = EnvironmentPhase.Day;

        [Header("1. Main Light & Kelvin Temperature")]
        [Tooltip("Suhu warna cahaya matahari/bulan dalam skala Kelvin (1500K hangat s/d 20000K dingin). Contoh: Siang 5500K-6500K, Senja 3000K-3500K, Bulan 7500K-9000K.")]
        [Range(1500f, 20000f)]
        [SerializeField] private float colorTemperatureKelvin = 6500f;

        [Tooltip("Warna filter/tint cahaya directional utama.")]
        [SerializeField] private Color lightColorFilter = Color.white;

        [Tooltip("If true, bypasses Kelvin conversion and uses directLightColor verbatim for exact photometric presets.")]
        [SerializeField] private bool useDirectLightColor = false;

        [Tooltip("Direct directional light color when useDirectLightColor is enabled.")]
        [SerializeField] private Color directLightColor = Color.white;

        [Tooltip("Intensitas directional light utama (lux / multiplier).")]
        [Min(0f)]
        [SerializeField] private float mainLightIntensity = 1.0f;

        [Tooltip("Rotasi sudut pencahayaan utama (Pitch X, Yaw Y, Roll Z).")]
        [SerializeField] private Vector3 mainLightEulerAngles = new Vector3(50f, -30f, 0f);

        [Header("2. Ambient & APV (Adaptive Probe Volumes)")]
        [Tooltip("Warna ambient langit (Sky) untuk mode Trilight/Gradient.")]
        [SerializeField] private Color ambientSkyColor = new Color(0.70f, 0.74f, 0.80f);

        [Tooltip("Warna ambient cakrawala (Equator).")]
        [SerializeField] private Color ambientEquatorColor = new Color(0.55f, 0.52f, 0.48f);

        [Tooltip("Warna ambient tanah (Ground).")]
        [SerializeField] private Color ambientGroundColor = new Color(0.35f, 0.32f, 0.28f);

        [Tooltip("Pengali intensitas Adaptive Probe Volumes (APV) untuk indirect diffuse bounce.")]
        [Range(0f, 5f)]
        [SerializeField] private float apvIntensityMultiplier = 1.0f;

        [Tooltip("Pengali pantulan refleksi global (Reflection Probes / Sky Reflection).")]
        [Range(0f, 2f)]
        [SerializeField] private float reflectionIntensity = 1.0f;

        [Header("3. Atmospheric Fog")]
        [Tooltip("Apakah kabut atmosfer diaktifkan pada tema ini?")]
        [SerializeField] private bool fogEnabled = true;

        [Tooltip("Mode kalkulasi kabut Unity RenderSettings.")]
        [SerializeField] private FogMode fogMode = FogMode.Linear;

        [Tooltip("Warna kabut atmosfer.")]
        [SerializeField] private Color fogColor = new Color(0.65f, 0.72f, 0.80f);

        [Tooltip("Jarak awal kabut (Linear Fog). Diatur di luar jangkauan langsung kamera isometrik agar gameplay tetap kontras.")]
        [Min(0f)]
        [SerializeField] private float fogStartDistance = 35f;

        [Tooltip("Jarak akhir kabut (Linear Fog).")]
        [Min(0f)]
        [SerializeField] private float fogEndDistance = 120f;

        [Tooltip("Kerapatan kabut jika menggunakan mode Exponential atau ExponentialSquared.")]
        [Range(0f, 0.1f)]
        [SerializeField] private float fogDensity = 0.01f;

        [Header("4. Post-Processing & Exposure (EV)")]
        [Tooltip("Kompensasi eksposur dalam EV (Exposure Value). Contoh: Siang 0.0 s/d +0.5, Malam -1.0 s/d -2.0.")]
        [Range(-5f, 5f)]
        [SerializeField] private float exposureCompensationEV = 0.0f;

        [Tooltip("Kontras warna pasca-proses.")]
        [Range(-100f, 100f)]
        [SerializeField] private float contrast = 10f;

        [Tooltip("Warna filter color grading global.")]
        [SerializeField] private Color colorFilter = Color.white;

        [Tooltip("Intensitas bloom lembut perimeter.")]
        [Range(0f, 5f)]
        [SerializeField] private float bloomIntensity = 0.25f;

        [Tooltip("Minimum luminance threshold before bloom activates.")]
        [Min(0f)]
        [SerializeField] private float bloomThreshold = 0.90f;

        [Tooltip("Bloom spread/diffusion scatter factor (0 - 1).")]
        [Range(0f, 1f)]
        [SerializeField] private float bloomScatter = 0.65f;

        [Tooltip("Global color saturation offset (-100 to 100).")]
        [Range(-100f, 100f)]
        [SerializeField] private float saturation = 12f;

        [Tooltip("Perimeter vignette intensity (0 - 1).")]
        [Range(0f, 1f)]
        [SerializeField] private float vignetteIntensity = 0.0f;

        [Tooltip("Perimeter vignette smoothness (0.01 - 1).")]
        [Range(0.01f, 1f)]
        [SerializeField] private float vignetteSmoothness = 0.35f;

        [Tooltip("Perimeter vignette tint color.")]
        [SerializeField] private Color vignetteColor = Color.black;

        [Tooltip("Film grain intensity (0 disables grain cleanly on Mediterranean Toon days).")]
        [Range(0f, 1f)]
        [SerializeField] private float filmGrainIntensity = 0.0f;

        [Header("5. Practical Lights Modulation")]
        [Tooltip("Tint applied to outdoor practical lights (lamps, lanterns, campfire).")]
        [SerializeField] private Color practicalLightTint = new Color(1.0f, 0.820f, 0.400f, 1.0f);

        [Tooltip("Relative intensity multiplier for outdoor practical lights.")]
        [Min(0f)]
        [SerializeField] private float practicalLightMultiplier = 0.10f;

        [Header("6. Camera Clear & Background")]
        [Tooltip("Warna background kamera / solid color fallback.")]
        [SerializeField] private Color cameraBackgroundColor = new Color(0.12f, 0.15f, 0.20f);

        #region Public Properties (Encapsulation)

        public string ThemeName => themeName;
        public EnvironmentPhase AssociatedPhase => associatedPhase;
        public float ColorTemperatureKelvin => colorTemperatureKelvin;
        public Color LightColorFilter => lightColorFilter;
        public bool UseDirectLightColor => useDirectLightColor;
        public Color DirectLightColor => directLightColor;
        public float MainLightIntensity => mainLightIntensity;
        public Vector3 MainLightEulerAngles => mainLightEulerAngles;
        public Color AmbientSkyColor => ambientSkyColor;
        public Color AmbientEquatorColor => ambientEquatorColor;
        public Color AmbientGroundColor => ambientGroundColor;
        public float ApvIntensityMultiplier => apvIntensityMultiplier;
        public float ReflectionIntensity => reflectionIntensity;
        public bool FogEnabled => fogEnabled;
        public FogMode FogMode => fogMode;
        public Color FogColor => fogColor;
        public float FogStartDistance => fogStartDistance;
        public float FogEndDistance => fogEndDistance;
        public float FogDensity => fogDensity;
        public float ExposureCompensationEV => exposureCompensationEV;
        public float Contrast => contrast;
        public float Saturation => saturation;
        public Color ColorFilter => colorFilter;
        public float BloomIntensity => bloomIntensity;
        public float BloomThreshold => bloomThreshold;
        public float BloomScatter => bloomScatter;
        public float VignetteIntensity => vignetteIntensity;
        public float VignetteSmoothness => vignetteSmoothness;
        public Color VignetteColor => vignetteColor;
        public float FilmGrainIntensity => filmGrainIntensity;
        public Color PracticalLightTint => practicalLightTint;
        public float PracticalLightMultiplier => practicalLightMultiplier;
        public Color CameraBackgroundColor => cameraBackgroundColor;

        /// <summary>
        /// Option A Harvest Moon ambience selector: active throughout Days 25, 50, 75, 100, etc.
        /// Matches EnemyDayScalingEvaluator.IsHarvestMoonDay(day).
        /// </summary>
        public static bool IsHarvestMoonThemeActive(int day) => day >= 25 && day % 25 == 0;

        #endregion

        #region Kelvin to RGB Utility

        /// <summary>
        /// Converts Kelvin color temperature (1000K - 40000K) to a calibrated RGB Color.
        /// Uses Tanner Helland's algorithm optimized for real-time graphics.
        /// </summary>
        public static Color ConvertKelvinToRGB(float kelvin)
        {
            float temp = Mathf.Clamp(kelvin, 1000f, 40000f) / 100f;
            float red, green, blue;

            // Compute Red
            if (temp <= 66f)
            {
                red = 255f;
            }
            else
            {
                red = temp - 60f;
                red = 329.698727446f * Mathf.Pow(red, -0.1332047592f);
                red = Mathf.Clamp(red, 0f, 255f);
            }

            // Compute Green
            if (temp <= 66f)
            {
                green = temp;
                green = 99.4708025861f * Mathf.Log(green) - 161.1195681661f;
                green = Mathf.Clamp(green, 0f, 255f);
            }
            else
            {
                green = temp - 60f;
                green = 288.1221695283f * Mathf.Pow(green, -0.0755148492f);
                green = Mathf.Clamp(green, 0f, 255f);
            }

            // Compute Blue
            if (temp >= 66f)
            {
                blue = 255f;
            }
            else if (temp <= 19f)
            {
                blue = 0f;
            }
            else
            {
                blue = temp - 10f;
                blue = 138.5177312231f * Mathf.Log(blue) - 305.0447927307f;
                blue = Mathf.Clamp(blue, 0f, 255f);
            }

            return new Color(red / 255f, green / 255f, blue / 255f);
        }

        /// <summary>
        /// Computes the final directional light color by multiplying the Kelvin temperature color and Color Filter.
        /// </summary>
        public Color GetEvaluatedLightColor()
        {
            if (useDirectLightColor)
                return directLightColor;

            Color kelvinRgb = ConvertKelvinToRGB(colorTemperatureKelvin);
            return kelvinRgb * lightColorFilter;
        }

        /// <summary>
        /// Zero-GC value-type atmosphere snapshot evaluated between perceptual Dawn/Day/Dusk/Night stops.
        /// </summary>
        public readonly struct EvaluatedAtmosphereState
        {
            public readonly Color LightColor;
            public readonly float LightIntensity;
            public readonly Vector3 LightEulerAngles;
            public readonly Color AmbientSky;
            public readonly Color AmbientEquator;
            public readonly Color AmbientGround;
            public readonly bool FogEnabled;
            public readonly FogMode FogMode;
            public readonly Color FogColor;
            public readonly float FogDensity;
            public readonly float FogStart;
            public readonly float FogEnd;
            public readonly float PostExposure;
            public readonly float Contrast;
            public readonly float Saturation;
            public readonly Color ColorFilter;
            public readonly float BloomThreshold;
            public readonly float BloomIntensity;
            public readonly float BloomScatter;
            public readonly float VignetteIntensity;
            public readonly float VignetteSmoothness;
            public readonly Color VignetteColor;
            public readonly float FilmGrainIntensity;
            public readonly Color PracticalTint;
            public readonly float PracticalMultiplier;
            public readonly Color CameraBackground;

            public EvaluatedAtmosphereState(
                Color lightColor,
                float lightIntensity,
                Vector3 lightEulerAngles,
                Color ambientSky,
                Color ambientEquator,
                Color ambientGround,
                bool fogEnabled,
                FogMode fogMode,
                Color fogColor,
                float fogDensity,
                float fogStart,
                float fogEnd,
                float postExposure,
                float contrast,
                float saturation,
                Color colorFilter,
                float bloomThreshold,
                float bloomIntensity,
                float bloomScatter,
                float vignetteIntensity,
                float vignetteSmoothness,
                Color vignetteColor,
                float filmGrainIntensity,
                Color practicalTint,
                float practicalMultiplier,
                Color cameraBackground)
            {
                LightColor = lightColor;
                LightIntensity = lightIntensity;
                LightEulerAngles = lightEulerAngles;
                AmbientSky = ambientSky;
                AmbientEquator = ambientEquator;
                AmbientGround = ambientGround;
                FogEnabled = fogEnabled;
                FogMode = fogMode;
                FogColor = fogColor;
                FogDensity = fogDensity;
                FogStart = fogStart;
                FogEnd = fogEnd;
                PostExposure = postExposure;
                Contrast = contrast;
                Saturation = saturation;
                ColorFilter = colorFilter;
                BloomThreshold = bloomThreshold;
                BloomIntensity = bloomIntensity;
                BloomScatter = bloomScatter;
                VignetteIntensity = vignetteIntensity;
                VignetteSmoothness = vignetteSmoothness;
                VignetteColor = vignetteColor;
                FilmGrainIntensity = filmGrainIntensity;
                PracticalTint = practicalTint;
                PracticalMultiplier = practicalMultiplier;
                CameraBackground = cameraBackground;
            }

            public static EvaluatedAtmosphereState FromTheme(EnvironmentLightingTheme t)
            {
                return new EvaluatedAtmosphereState(
                    t.GetEvaluatedLightColor(),
                    t.mainLightIntensity,
                    t.mainLightEulerAngles,
                    t.ambientSkyColor,
                    t.ambientEquatorColor,
                    t.ambientGroundColor,
                    t.fogEnabled,
                    t.fogMode,
                    t.fogColor,
                    t.fogDensity,
                    t.fogStartDistance,
                    t.fogEndDistance,
                    t.exposureCompensationEV,
                    t.contrast,
                    t.saturation,
                    t.colorFilter,
                    t.bloomThreshold,
                    t.bloomIntensity,
                    t.bloomScatter,
                    t.vignetteIntensity,
                    t.vignetteSmoothness,
                    t.vignetteColor,
                    t.filmGrainIntensity,
                    t.practicalLightTint,
                    t.practicalLightMultiplier,
                    t.cameraBackgroundColor);
            }

            public static EvaluatedAtmosphereState LerpState(in EvaluatedAtmosphereState a, in EvaluatedAtmosphereState b, float t)
            {
                float f = Mathf.Clamp01(t);
                float e = Mathf.SmoothStep(0f, 1f, f);
                return new EvaluatedAtmosphereState(
                    Color.Lerp(a.LightColor, b.LightColor, e),
                    Mathf.Lerp(a.LightIntensity, b.LightIntensity, e),
                    new Vector3(
                        Mathf.LerpAngle(a.LightEulerAngles.x, b.LightEulerAngles.x, e),
                        Mathf.LerpAngle(a.LightEulerAngles.y, b.LightEulerAngles.y, e),
                        Mathf.LerpAngle(a.LightEulerAngles.z, b.LightEulerAngles.z, e)),
                    Color.Lerp(a.AmbientSky, b.AmbientSky, e),
                    Color.Lerp(a.AmbientEquator, b.AmbientEquator, e),
                    Color.Lerp(a.AmbientGround, b.AmbientGround, e),
                    e < 0.5f ? a.FogEnabled : b.FogEnabled,
                    e < 0.5f ? a.FogMode : b.FogMode,
                    Color.Lerp(a.FogColor, b.FogColor, e),
                    Mathf.Lerp(a.FogDensity, b.FogDensity, e),
                    Mathf.Lerp(a.FogStart, b.FogStart, e),
                    Mathf.Lerp(a.FogEnd, b.FogEnd, e),
                    Mathf.Lerp(a.PostExposure, b.PostExposure, e),
                    Mathf.Lerp(a.Contrast, b.Contrast, e),
                    Mathf.Lerp(a.Saturation, b.Saturation, e),
                    Color.Lerp(a.ColorFilter, b.ColorFilter, e),
                    Mathf.Lerp(a.BloomThreshold, b.BloomThreshold, e),
                    Mathf.Lerp(a.BloomIntensity, b.BloomIntensity, e),
                    Mathf.Lerp(a.BloomScatter, b.BloomScatter, e),
                    Mathf.Lerp(a.VignetteIntensity, b.VignetteIntensity, e),
                    Mathf.Lerp(a.VignetteSmoothness, b.VignetteSmoothness, e),
                    Color.Lerp(a.VignetteColor, b.VignetteColor, e),
                    Mathf.Lerp(a.FilmGrainIntensity, b.FilmGrainIntensity, e),
                    Color.Lerp(a.PracticalTint, b.PracticalTint, e),
                    Mathf.Lerp(a.PracticalMultiplier, b.PracticalMultiplier, e),
                    Color.Lerp(a.CameraBackground, b.CameraBackground, e));
            }
        }

        /// <summary>
        /// Creates built-in calibrated fallback states matching the URP Mediterranean Toon and Harvest Moon Blood Moon presets.
        /// </summary>
        public static EvaluatedAtmosphereState CreateFallbackState(EnvironmentPhase phase, bool isHarvestMoon)
        {
            if (isHarvestMoon)
            {
                switch (phase)
                {
                    case EnvironmentPhase.Dawn:
                        return new EvaluatedAtmosphereState(
                            new Color(0.722f, 0.596f, 0.580f, 1f), 0.82f, new Vector3(24f, -58f, 0f),
                            new Color(0.478f, 0.388f, 0.408f, 1f), new Color(0.431f, 0.314f, 0.322f, 1f), new Color(0.180f, 0.133f, 0.137f, 1f),
                            true, FogMode.ExponentialSquared, new Color(0.420f, 0.333f, 0.345f, 1f), 0.0108f, 35f, 115f,
                            -0.04f, 8f, -28f, new Color(0.97f, 0.94f, 0.94f, 1f),
                            0.80f, 0.48f, 0.68f, 0.20f, 0.38f, new Color(0.08f, 0.02f, 0.03f, 1f), 0.055f,
                            new Color(1.0f, 0.447f, 0.161f, 1f), 0.70f, new Color(0.22f, 0.17f, 0.18f, 1f));
                    case EnvironmentPhase.Dusk:
                        return new EvaluatedAtmosphereState(
                            new Color(0.788f, 0.314f, 0.290f, 1f), 0.80f, new Vector3(22f, 62f, 0f),
                            new Color(0.431f, 0.157f, 0.196f, 1f), new Color(0.369f, 0.141f, 0.157f, 1f), new Color(0.161f, 0.086f, 0.094f, 1f),
                            true, FogMode.ExponentialSquared, new Color(0.329f, 0.125f, 0.149f, 1f), 0.0110f, 35f, 115f,
                            0.00f, 12f, -20f, new Color(1.0f, 0.90f, 0.89f, 1f),
                            0.75f, 0.65f, 0.70f, 0.25f, 0.40f, new Color(0.10f, 0.01f, 0.02f, 1f), 0.058f,
                            new Color(1.0f, 0.490f, 0.141f, 1f), 1.05f, new Color(0.18f, 0.07f, 0.08f, 1f));
                    case EnvironmentPhase.Night:
                        return new EvaluatedAtmosphereState(
                            new Color(1.0f, 0.239f, 0.329f, 1f), 0.78f, new Vector3(55f, 35f, 0f),
                            new Color(0.420f, 0.086f, 0.149f, 1f), new Color(0.235f, 0.063f, 0.098f, 1f), new Color(0.098f, 0.043f, 0.055f, 1f),
                            true, FogMode.ExponentialSquared, new Color(0.161f, 0.043f, 0.071f, 1f), 0.0085f, 45f, 110f,
                            0.08f, 18f, 2f, new Color(1.0f, 0.90f, 0.91f, 1f),
                            0.72f, 0.82f, 0.70f, 0.32f, 0.42f, new Color(0.10f, 0.01f, 0.02f, 1f), 0.06f,
                            new Color(1.0f, 0.533f, 0.149f, 1f), 1.35f, new Color(0.11f, 0.03f, 0.05f, 1f));
                    case EnvironmentPhase.Day:
                    default:
                        return new EvaluatedAtmosphereState(
                            new Color(0.851f, 0.863f, 0.831f, 1f), 1.18f, new Vector3(50f, -30f, 0f),
                            new Color(0.729f, 0.761f, 0.741f, 1f), new Color(0.533f, 0.557f, 0.541f, 1f), new Color(0.322f, 0.306f, 0.290f, 1f),
                            true, FogMode.ExponentialSquared, new Color(0.518f, 0.541f, 0.525f, 1f), 0.0098f, 35f, 115f,
                            0.08f, 5f, -35f, new Color(0.96f, 0.97f, 0.96f, 1f),
                            0.85f, 0.35f, 0.65f, 0.15f, 0.38f, new Color(0.05f, 0.05f, 0.05f, 1f), 0.05f,
                            new Color(1.0f, 0.416f, 0.169f, 1f), 0.35f, new Color(0.42f, 0.44f, 0.43f, 1f));
                }
            }

            switch (phase)
            {
                case EnvironmentPhase.Dawn:
                    return new EvaluatedAtmosphereState(
                        new Color(1.0f, 0.800f, 0.561f, 1f), 1.12f, new Vector3(24f, -60f, 0f),
                        new Color(0.557f, 0.773f, 1.0f, 1f), new Color(0.941f, 0.725f, 0.549f, 1f), new Color(0.620f, 0.498f, 0.396f, 1f),
                        true, FogMode.ExponentialSquared, new Color(0.851f, 0.749f, 0.659f, 1f), 0.0055f, 35f, 120f,
                        0.05f, 4f, 14f, Color.white,
                        0.85f, 0.35f, 0.65f, 0.04f, 0.35f, new Color(0.06f, 0.04f, 0.03f, 1f), 0.00f,
                        new Color(1.0f, 0.820f, 0.400f, 1f), 0.45f, new Color(0.65f, 0.72f, 0.82f, 1f));
                case EnvironmentPhase.Dusk:
                    return new EvaluatedAtmosphereState(
                        new Color(1.0f, 0.620f, 0.341f, 1f), 1.25f, new Vector3(20f, 60f, 0f),
                        new Color(0.490f, 0.560f, 0.820f, 1f), new Color(0.920f, 0.590f, 0.410f, 1f), new Color(0.510f, 0.360f, 0.320f, 1f),
                        true, FogMode.ExponentialSquared, new Color(0.612f, 0.431f, 0.447f, 1f), 0.0058f, 40f, 115f,
                        0.14f, 6f, 16f, new Color(1.0f, 0.95f, 0.90f, 1f),
                        0.85f, 0.42f, 0.65f, 0.06f, 0.36f, new Color(0.05f, 0.03f, 0.06f, 1f), 0.00f,
                        new Color(1.0f, 0.745f, 0.333f, 1f), 0.75f, new Color(0.32f, 0.26f, 0.36f, 1f));
                case EnvironmentPhase.Night:
                    return new EvaluatedAtmosphereState(
                        new Color(0.502f, 0.749f, 1.0f, 1f), 0.82f, new Vector3(55f, 35f, 0f),
                        new Color(0.220f, 0.440f, 0.800f, 1f), new Color(0.180f, 0.310f, 0.565f, 1f), new Color(0.145f, 0.215f, 0.360f, 1f),
                        true, FogMode.ExponentialSquared, new Color(0.110f, 0.225f, 0.460f, 1f), 0.0068f, 52f, 115f,
                        0.08f, 6f, 10f, new Color(0.92f, 0.96f, 1.0f, 1f),
                        0.82f, 0.52f, 0.66f, 0.10f, 0.40f, new Color(0.02f, 0.05f, 0.14f, 1f), 0.00f,
                        new Color(1.0f, 0.722f, 0.302f, 1f), 1.00f, new Color(0.110f, 0.225f, 0.460f, 1f));
                case EnvironmentPhase.Day:
                default:
                    return new EvaluatedAtmosphereState(
                        new Color(1.0f, 0.984f, 0.902f, 1f), 1.60f, new Vector3(50f, -30f, 0f),
                        new Color(0.510f, 0.851f, 1.0f, 1f), new Color(0.749f, 0.886f, 0.933f, 1f), new Color(0.890f, 0.722f, 0.533f, 1f),
                        true, FogMode.ExponentialSquared, new Color(0.620f, 0.878f, 1.0f, 1f), 0.0040f, 35f, 120f,
                        0.11f, 2f, 12f, Color.white,
                        0.90f, 0.25f, 0.62f, 0.00f, 0.35f, Color.black, 0.00f,
                        new Color(1.0f, 0.820f, 0.400f, 1f), 0.10f, new Color(0.510f, 0.851f, 1.0f, 1f));
            }
        }

        /// <summary>
        /// Evaluates a smooth perceptual 4-stop cycle (Night -> Dawn -> Day -> Dusk -> Night) with zero gray midpoints and zero GC.
        /// Dawn stop peaks around 06:15 (active 05:00-07:30); Dusk stop peaks around 17:00 (active 15:30-18:00).
        /// </summary>
        public static EvaluatedAtmosphereState EvaluatePerceptualCycle(
            float hour,
            bool isNightPhase,
            bool isHarvestMoon,
            EnvironmentLightingTheme dawnTheme,
            EnvironmentLightingTheme dayTheme,
            EnvironmentLightingTheme duskTheme,
            EnvironmentLightingTheme nightTheme)
        {
            EvaluatedAtmosphereState dawn = dawnTheme != null ? EvaluatedAtmosphereState.FromTheme(dawnTheme) : CreateFallbackState(EnvironmentPhase.Dawn, isHarvestMoon);
            EvaluatedAtmosphereState day = dayTheme != null ? EvaluatedAtmosphereState.FromTheme(dayTheme) : CreateFallbackState(EnvironmentPhase.Day, isHarvestMoon);
            EvaluatedAtmosphereState dusk = duskTheme != null ? EvaluatedAtmosphereState.FromTheme(duskTheme) : CreateFallbackState(EnvironmentPhase.Dusk, isHarvestMoon);
            EvaluatedAtmosphereState night = nightTheme != null ? EvaluatedAtmosphereState.FromTheme(nightTheme) : CreateFallbackState(EnvironmentPhase.Night, isHarvestMoon);

            if (isNightPhase)
                return night;

            float h = Mathf.Repeat(hour, 24f);
            if (h < 5.0f || h >= 18.0f)
                return night;
            if (h < 6.25f)
                return EvaluatedAtmosphereState.LerpState(night, dawn, (h - 5.0f) / 1.25f);
            if (h < 7.5f)
                return EvaluatedAtmosphereState.LerpState(dawn, day, (h - 6.25f) / 1.25f);
            if (h <= 15.5f)
                return day;
            if (h < 17.0f)
                return EvaluatedAtmosphereState.LerpState(day, dusk, (h - 15.5f) / 1.5f);
            return EvaluatedAtmosphereState.LerpState(dusk, night, (h - 17.0f) / 1.0f);
        }

        /// <summary>
        /// Immutable pure-value result produced by <see cref="EvaluateSolarTrajectory"/>.
        /// </summary>
        public readonly struct SolarEvaluationResult
        {
            public readonly float Azimuth;
            public readonly float Elevation;
            public readonly float Kelvin;
            public readonly float Intensity;
            public readonly Color LightColor;

            public SolarEvaluationResult(float azimuth, float elevation, float kelvin, float intensity, Color lightColor)
            {
                Azimuth = azimuth;
                Elevation = elevation;
                Kelvin = kelvin;
                Intensity = intensity;
                LightColor = lightColor;
            }
        }

        /// <summary>
        /// Evaluates directional sun azimuth, sinusoidal elevation, afternoon Kelvin warmth curve, intensity, and RGB color.
        /// Pure Zero-GC helper shared by runtime atmosphere directors and sun lighting observers.
        /// </summary>
        public static SolarEvaluationResult EvaluateSolarTrajectory(
            float hour,
            float sunriseHour,
            float sunsetHour,
            float sunriseAzimuth,
            float sunsetAzimuth,
            float minElevation,
            float maxElevation,
            float afternoonStartHour,
            float noonKelvin,
            float duskKelvin,
            float kelvinFalloffExponent,
            float minDayIntensity,
            float maxDayIntensity)
        {
            float dayDuration = Mathf.Max(0.0001f, sunsetHour - sunriseHour);
            float normalizedDay = Mathf.Clamp01((hour - sunriseHour) / dayDuration);

            float azimuth = Mathf.Lerp(sunriseAzimuth, sunsetAzimuth, normalizedDay);
            float elevationFactor = Mathf.Sin(normalizedDay * Mathf.PI);
            float elevation = Mathf.Lerp(minElevation, maxElevation, elevationFactor);

            float kelvin;
            if (hour < afternoonStartHour)
            {
                kelvin = noonKelvin;
            }
            else
            {
                float afternoonDuration = Mathf.Max(0.0001f, sunsetHour - afternoonStartHour);
                float normalizedAfternoon = Mathf.Clamp01((hour - afternoonStartHour) / afternoonDuration);
                float expFactor = Mathf.Pow(normalizedAfternoon, kelvinFalloffExponent);
                kelvin = Mathf.Lerp(noonKelvin, duskKelvin, expFactor);
            }

            float intensity = Mathf.Lerp(minDayIntensity, maxDayIntensity, elevationFactor);
            Color lightColor = ConvertKelvinToRGB(kelvin);
            return new SolarEvaluationResult(azimuth, elevation, kelvin, intensity, lightColor);
        }

        #endregion

        #region Factory & Interpolation (Clean Pure Methods)

        /// <summary>
        /// Creates a new runtime instance by linearly interpolating between two EnvironmentLightingTheme assets.
        /// Side-effect-free pure method ready for smooth Phase 2 transitions.
        /// </summary>
        public static EnvironmentLightingTheme Lerp(EnvironmentLightingTheme from, EnvironmentLightingTheme to, float t)
        {
            if (from == null && to == null) return null;
            if (from == null) return to;
            if (to == null) return from;

            float factor = Mathf.Clamp01(t);
            var result = CreateInstance<EnvironmentLightingTheme>();

            result.themeName = $"{from.themeName} -> {to.themeName} ({factor:P0})";
            result.associatedPhase = factor < 0.5f ? from.associatedPhase : to.associatedPhase;

            result.colorTemperatureKelvin = Mathf.Lerp(from.colorTemperatureKelvin, to.colorTemperatureKelvin, factor);
            result.lightColorFilter = Color.Lerp(from.lightColorFilter, to.lightColorFilter, factor);
            result.mainLightIntensity = Mathf.Lerp(from.mainLightIntensity, to.mainLightIntensity, factor);
            result.mainLightEulerAngles = new Vector3(
                Mathf.LerpAngle(from.mainLightEulerAngles.x, to.mainLightEulerAngles.x, factor),
                Mathf.LerpAngle(from.mainLightEulerAngles.y, to.mainLightEulerAngles.y, factor),
                Mathf.LerpAngle(from.mainLightEulerAngles.z, to.mainLightEulerAngles.z, factor)
            );

            result.ambientSkyColor = Color.Lerp(from.ambientSkyColor, to.ambientSkyColor, factor);
            result.ambientEquatorColor = Color.Lerp(from.ambientEquatorColor, to.ambientEquatorColor, factor);
            result.ambientGroundColor = Color.Lerp(from.ambientGroundColor, to.ambientGroundColor, factor);

            result.apvIntensityMultiplier = Mathf.Lerp(from.apvIntensityMultiplier, to.apvIntensityMultiplier, factor);
            result.reflectionIntensity = Mathf.Lerp(from.reflectionIntensity, to.reflectionIntensity, factor);

            result.fogEnabled = factor < 0.5f ? from.fogEnabled : to.fogEnabled;
            result.fogMode = factor < 0.5f ? from.fogMode : to.fogMode;
            result.fogColor = Color.Lerp(from.fogColor, to.fogColor, factor);
            result.fogStartDistance = Mathf.Lerp(from.fogStartDistance, to.fogStartDistance, factor);
            result.fogEndDistance = Mathf.Lerp(from.fogEndDistance, to.fogEndDistance, factor);
            result.fogDensity = Mathf.Lerp(from.fogDensity, to.fogDensity, factor);

            result.exposureCompensationEV = Mathf.Lerp(from.exposureCompensationEV, to.exposureCompensationEV, factor);
            result.contrast = Mathf.Lerp(from.contrast, to.contrast, factor);
            result.colorFilter = Color.Lerp(from.colorFilter, to.colorFilter, factor);
            result.bloomIntensity = Mathf.Lerp(from.bloomIntensity, to.bloomIntensity, factor);
            result.cameraBackgroundColor = Color.Lerp(from.cameraBackgroundColor, to.cameraBackgroundColor, factor);

            return result;
        }

        #endregion

        #region Editor Validation

        private void OnValidate()
        {
            if (fogStartDistance > fogEndDistance)
            {
                fogEndDistance = fogStartDistance + 1.0f;
            }
        }

        #endregion
    }
}
