using System.Collections;
using FarmBeware.Core.Runtime;
using UnityEngine;

namespace FeaturesTime.Atmosphere
{
    /// <summary>
    /// Dynamically controls lighting visual transitions (Directional Light, Ambient Light, Linear Fog,
    /// and Camera Background) between Day and Night phases.
    /// Calibrated for an Orthographic camera (~50m distance to ground) so linear fog
    /// does not obscure the gameplay area; fog only appears around the screen perimeter.
    /// </summary>
    public class DayNightLightingController : MonoBehaviour
    {
        [Header("Target References")]
        [Tooltip("Directional light utama (Matahari / Bulan). Jika kosong, otomatis mencari di scene.")]
        [SerializeField] private Light mainDirectionalLight;

        [Header("Transition Settings")]
        [Tooltip("Durasi transisi interpolasi halus (lerp) dalam detik.")]
        [SerializeField] private float transitionDuration = 2.0f;

        [Header("Day Preset (Siang Hari - Hangat & Damai)")]
        [SerializeField] private Color dayLightColor = new Color(1.0f, 0.95f, 0.88f);
        [SerializeField] private float dayLightIntensity = 1.0f;
        [SerializeField] private Vector3 dayLightRotation = new Vector3(50f, -30f, 0f);
        [SerializeField] private Color dayAmbientSky = new Color(0.70f, 0.74f, 0.80f);
        [SerializeField] private Color dayAmbientEquator = new Color(0.55f, 0.52f, 0.48f);
        [SerializeField] private Color dayAmbientGround = new Color(0.35f, 0.32f, 0.28f);
        [SerializeField] private bool dayFogEnabled = true;
        [SerializeField] private Color dayFogColor = new Color(0.65f, 0.72f, 0.80f);
        [SerializeField] private float dayFogStart = 35f;
        [SerializeField] private float dayFogEnd = 120f;
        [SerializeField] private Color dayCameraBackground = new Color(0.12f, 0.15f, 0.20f);

        [Header("Night Preset (Malam Hari - Atmospheric Moonlight & Rim)")]
        [SerializeField] private Color nightLightColor = new Color(0.58f, 0.76f, 1.0f);    // Colder Crisp Moonlight
        [SerializeField] private float nightLightIntensity = 1.3f;                          // Moonlight 1.3f (Matches Night_LightingTheme)
        [SerializeField] private Vector3 nightLightRotation = new Vector3(55f, 35f, 0f);   // Pitch 55, Yaw 35
        [SerializeField] private Color nightAmbientSky = new Color(0.36f, 0.40f, 0.55f);    // Atmospheric Moonlight Sky Trilight
        [SerializeField] private Color nightAmbientEquator = new Color(0.26f, 0.30f, 0.42f); // Midtone Equator Fill
        [SerializeField] private Color nightAmbientGround = new Color(0.22f, 0.24f, 0.28f); // Stylized Ground Floor (Prevents Black Crush)
        [SerializeField] private bool nightFogEnabled = true;
        [SerializeField] private Color nightFogColor = new Color(0.18f, 0.24f, 0.34f);     // Atmospheric night fog
        [SerializeField] private float nightFogStart = 52f;  // Fog outside gameplay area
        [SerializeField] private float nightFogEnd = 115f;   // Perimeter gradient
        [SerializeField] private Color nightCameraBackground = new Color(0.14f, 0.18f, 0.26f); // Clear night background

        [Header("Camera Projection Settings")]
        [Tooltip("Jika true, mengontrol orthographic size kamera utama saat transisi fase.")]
        [SerializeField] private bool controlCameraOrthoSize = false;
        [Tooltip("Orthographic size kamera utama saat siang hari.")]
        [SerializeField] private float dayCameraOrthoSize = 6.0f;
        [Tooltip("Orthographic size kamera utama saat malam hari.")]
        [SerializeField] private float nightCameraOrthoSize = 6.0f;

        public bool ControlCameraOrthoSize { get => controlCameraOrthoSize; set => controlCameraOrthoSize = value; }
        public float NightLightIntensity { get => nightLightIntensity; set => nightLightIntensity = value; }
        public float DayCameraOrthoSize { get => dayCameraOrthoSize; set => dayCameraOrthoSize = value; }
        public float NightCameraOrthoSize { get => nightCameraOrthoSize; set => nightCameraOrthoSize = value; }

        private Camera mainCamera;
        private Coroutine transitionCoroutine;
        private bool _isCutsceneAtmosphereOverridden;

        public bool IsCutsceneAtmosphereOverridden => _isCutsceneAtmosphereOverridden;

        public void SetCutsceneAtmosphereOverride(bool active)
        {
            _isCutsceneAtmosphereOverridden = active;
            if (active && transitionCoroutine != null)
            {
                StopCoroutine(transitionCoroutine);
                transitionCoroutine = null;
            }
        }

        private void Awake()
        {
            if (mainDirectionalLight == null)
            {
                foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                {
                    if (l.type == LightType.Directional)
                    {
                        mainDirectionalLight = l;
                        break;
                    }
                }
            }

            mainCamera = CameraCacheUtility.Main;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.fogMode = FogMode.Linear;
        }

        private void Start()
        {
            if (_isCutsceneAtmosphereOverridden) return;

            // If centralized director is managing lighting, yield control entirely
            if (LightingAndAtmosphereDirector.Instance != null)
            {
                return;
            }

            if (TimeManager.Instance != null)
            {
                ApplyPresetInstant(TimeManager.Instance.currentPhase);
            }
            else
            {
                ApplyPresetInstant(TimeManager.DayPhase.Day);
            }
        }

        private void OnEnable()
        {
            // If centralized director is managing lighting, yield control entirely
            if (LightingAndAtmosphereDirector.Instance != null)
            {
                return;
            }

            if (TimeManager.Instance != null)
            {
                TimeManager.Instance.OnPhaseChanged += HandlePhaseChanged;
            }
        }

        private void OnDisable()
        {
            if (TimeManager.Instance != null)
            {
                TimeManager.Instance.OnPhaseChanged -= HandlePhaseChanged;
            }
        }

        private void HandlePhaseChanged(TimeManager.DayPhase newPhase)
        {
            if (_isCutsceneAtmosphereOverridden) return;

            // If centralized director is managing lighting, yield control to prevent race conditions
            if (LightingAndAtmosphereDirector.Instance != null)
            {
                return;
            }

            if (transitionCoroutine != null)
            {
                StopCoroutine(transitionCoroutine);
            }
            transitionCoroutine = StartCoroutine(TransitionRoutine(newPhase));
        }

        private IEnumerator TransitionRoutine(TimeManager.DayPhase targetPhase)
        {
            bool isNight = (targetPhase == TimeManager.DayPhase.Night);

            Color targetLightColor = isNight ? nightLightColor : dayLightColor;
            float targetLightIntensity = isNight ? nightLightIntensity : dayLightIntensity;
            Quaternion targetRotation = Quaternion.Euler(isNight ? nightLightRotation : dayLightRotation);

            Color targetAmbSky = isNight ? nightAmbientSky : dayAmbientSky;
            Color targetAmbEquator = isNight ? nightAmbientEquator : dayAmbientEquator;
            Color targetAmbGround = isNight ? nightAmbientGround : dayAmbientGround;

            bool targetFogEnabled = isNight ? nightFogEnabled : dayFogEnabled;
            Color targetFogColor = isNight ? nightFogColor : dayFogColor;
            float targetFogStart = isNight ? nightFogStart : dayFogStart;
            float targetFogEnd = isNight ? nightFogEnd : dayFogEnd;

            Color targetCamBg = isNight ? nightCameraBackground : dayCameraBackground;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;

            Color startLightColor = mainDirectionalLight != null ? mainDirectionalLight.color : targetLightColor;
            float startLightIntensity = mainDirectionalLight != null ? mainDirectionalLight.intensity : targetLightIntensity;
            Quaternion startRotation = mainDirectionalLight != null ? mainDirectionalLight.transform.rotation : targetRotation;

            Color startAmbSky = RenderSettings.ambientSkyColor;
            Color startAmbEquator = RenderSettings.ambientEquatorColor;
            Color startAmbGround = RenderSettings.ambientGroundColor;

            Color startFogColor = RenderSettings.fogColor;
            float startFogStart = RenderSettings.fogStartDistance;
            float startFogEnd = RenderSettings.fogEndDistance;

            if (mainCamera == null) mainCamera = CameraCacheUtility.Main;
            Color startCamBg = mainCamera != null ? mainCamera.backgroundColor : targetCamBg;
            float targetCamOrtho = isNight ? nightCameraOrthoSize : dayCameraOrthoSize;
            float startCamOrtho = mainCamera != null ? mainCamera.orthographicSize : targetCamOrtho;

            float elapsed = 0f;
            while (elapsed < transitionDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / transitionDuration));

                if (mainDirectionalLight != null)
                {
                    mainDirectionalLight.color = Color.Lerp(startLightColor, targetLightColor, t);
                    mainDirectionalLight.intensity = Mathf.Lerp(startLightIntensity, targetLightIntensity, t);
                    mainDirectionalLight.transform.rotation = Quaternion.Slerp(startRotation, targetRotation, t);
                }

                RenderSettings.ambientSkyColor = Color.Lerp(startAmbSky, targetAmbSky, t);
                RenderSettings.ambientEquatorColor = Color.Lerp(startAmbEquator, targetAmbEquator, t);
                RenderSettings.ambientGroundColor = Color.Lerp(startAmbGround, targetAmbGround, t);

                RenderSettings.fogColor = Color.Lerp(startFogColor, targetFogColor, t);
                RenderSettings.fogStartDistance = Mathf.Lerp(startFogStart, targetFogStart, t);
                RenderSettings.fogEndDistance = Mathf.Lerp(startFogEnd, targetFogEnd, t);

                if (mainCamera != null)
                {
                    mainCamera.backgroundColor = Color.Lerp(startCamBg, targetCamBg, t);
                    if (controlCameraOrthoSize && mainCamera.orthographic)
                    {
                        mainCamera.orthographicSize = Mathf.Lerp(startCamOrtho, targetCamOrtho, t);
                    }
                }

                yield return null;
            }

            if (mainDirectionalLight != null)
            {
                mainDirectionalLight.color = targetLightColor;
                mainDirectionalLight.intensity = targetLightIntensity;
                mainDirectionalLight.transform.rotation = targetRotation;
            }

            RenderSettings.ambientSkyColor = targetAmbSky;
            RenderSettings.ambientEquatorColor = targetAmbEquator;
            RenderSettings.ambientGroundColor = targetAmbGround;

            RenderSettings.fog = targetFogEnabled;
            RenderSettings.fogColor = targetFogColor;
            RenderSettings.fogStartDistance = targetFogStart;
            RenderSettings.fogEndDistance = targetFogEnd;

            if (mainCamera != null)
            {
                mainCamera.backgroundColor = targetCamBg;
                if (controlCameraOrthoSize && mainCamera.orthographic)
                {
                    mainCamera.orthographicSize = targetCamOrtho;
                }
            }

            transitionCoroutine = null;
        }

        public void ApplyPresetInstant(TimeManager.DayPhase phase)
        {
            if (_isCutsceneAtmosphereOverridden) return;

            // Safe Proxy: Delegate to Centralized Director if available
            if (LightingAndAtmosphereDirector.Instance != null)
            {
                LightingAndAtmosphereDirector.Instance.ApplyPresetInstant(phase);
                return;
            }

            // Standalone internal fallback if Director is not present in scene
            ExecuteInternalPresetInstant(phase);
        }

        private void ExecuteInternalPresetInstant(TimeManager.DayPhase phase)
        {
            bool isNight = (phase == TimeManager.DayPhase.Night);

            if (mainDirectionalLight != null)
            {
                mainDirectionalLight.color = isNight ? nightLightColor : dayLightColor;
                mainDirectionalLight.intensity = isNight ? nightLightIntensity : dayLightIntensity;
                mainDirectionalLight.transform.rotation = Quaternion.Euler(isNight ? nightLightRotation : dayLightRotation);
            }

            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.ambientSkyColor = isNight ? nightAmbientSky : dayAmbientSky;
            RenderSettings.ambientEquatorColor = isNight ? nightAmbientEquator : dayAmbientEquator;
            RenderSettings.ambientGroundColor = isNight ? nightAmbientGround : dayAmbientGround;

            RenderSettings.fog = isNight ? nightFogEnabled : dayFogEnabled;
            RenderSettings.fogColor = isNight ? nightFogColor : dayFogColor;
            RenderSettings.fogStartDistance = isNight ? nightFogStart : dayFogStart;
            RenderSettings.fogEndDistance = isNight ? nightFogEnd : dayFogEnd;

            if (mainCamera == null) mainCamera = CameraCacheUtility.Main;
            if (mainCamera != null)
            {
                mainCamera.backgroundColor = isNight ? nightCameraBackground : dayCameraBackground;
                if (controlCameraOrthoSize && mainCamera.orthographic)
                {
                    mainCamera.orthographicSize = isNight ? nightCameraOrthoSize : dayCameraOrthoSize;
                }
            }
        }
    }
}
