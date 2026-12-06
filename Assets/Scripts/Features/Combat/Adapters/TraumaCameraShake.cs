using UnityEngine;
using FeaturesCamera;

namespace FeaturesCombat.Adapters
{
    /// <summary>
    /// Trauma-based camera shake adapter.
    /// Computes non-linear trauma decay and Perlin noise offsets, delegating the final
    /// translation and rotation offsets to CameraManager.Instance without mutating camera transforms directly.
    /// Strictly clamps isometric roll on the Z-axis.
    /// </summary>
    public class TraumaCameraShake : MonoBehaviour
    {
        private static TraumaCameraShake _instance;
        private static bool _isQuitting = false;
        public static bool HasInstance => _instance != null && (!_isQuitting || !Application.isPlaying);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _instance = null;
            _isQuitting = false;
        }

        public static TraumaCameraShake Instance
        {
            get
            {
                if (!Application.isPlaying) _isQuitting = false;
                if (_isQuitting) return null;

                if (_instance == null)
                {
                    _instance = FindFirstObjectByType<TraumaCameraShake>();
                    if (_instance == null && !_isQuitting)
                    {
                        var go = new GameObject("TraumaCameraShake");
                        _instance = go.AddComponent<TraumaCameraShake>();
                        if (Application.isPlaying)
                        {
                            DontDestroyOnLoad(go);
                        }
                    }
                }
                return _instance;
            }
            private set => _instance = value;
        }

        [Header("Trauma Decay Configuration")]
        [Tooltip("Rate of trauma reduction per second.")]
        [SerializeField] private float traumaDecayRate = 1.6f;

        [Header("Amplitude Clamps (Isometric Tuned)")]
        [Tooltip("Maximum planar position displacement in world units.")]
        [SerializeField] private float maxTranslationOffset = 0.45f;

        [Tooltip("Maximum pitch/yaw angular displacement in degrees.")]
        [SerializeField] private float maxPitchYawOffset = 2.0f;

        [Tooltip("Maximum roll angular displacement around the Z-axis in degrees.")]
        [SerializeField] private float maxRollOffset = 0.8f;

        private float _trauma = 0f;
        private float _perlinTime = 0f;

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
        }

        /// <summary>
        /// Adds stress trauma (0.0 to 1.0) to the camera shake system.
        /// </summary>
        public void AddTrauma(float amount)
        {
            _trauma = Mathf.Clamp01(_trauma + amount);
        }

        public void ResetTrauma()
        {
            _trauma = 0f;
            if (CameraManager.Instance != null)
            {
                CameraManager.Instance.SetShakeOffset(Vector3.zero, Quaternion.identity);
            }
        }

        private void LateUpdate()
        {
            if (_trauma <= 0.001f)
            {
                _trauma = 0f;
                if (CameraManager.Instance != null && CameraManager.Instance.CurrentShakeOffset != Vector3.zero)
                {
                    CameraManager.Instance.SetShakeOffset(Vector3.zero, Quaternion.identity);
                }
                return;
            }

            _trauma = Mathf.Max(0f, _trauma - traumaDecayRate * Time.unscaledDeltaTime);
            float shakeIntensity = _trauma * _trauma; // Quadratic curve for organic feel

            _perlinTime += Time.unscaledDeltaTime * 25f;

            float offsetX = (Mathf.PerlinNoise(_perlinTime, 0f) * 2f - 1f) * maxTranslationOffset * shakeIntensity;
            float offsetY = (Mathf.PerlinNoise(0f, _perlinTime) * 2f - 1f) * maxTranslationOffset * shakeIntensity;

            float rotPitch = (Mathf.PerlinNoise(_perlinTime + 10f, 0f) * 2f - 1f) * maxPitchYawOffset * shakeIntensity;
            float rotYaw = (Mathf.PerlinNoise(0f, _perlinTime + 10f) * 2f - 1f) * maxPitchYawOffset * shakeIntensity;
            float rotRoll = (Mathf.PerlinNoise(_perlinTime + 20f, _perlinTime + 20f) * 2f - 1f) * maxRollOffset * shakeIntensity;

            Vector3 translation = new Vector3(offsetX, offsetY, 0f);
            Quaternion rotation = Quaternion.Euler(rotPitch, rotYaw, rotRoll);

            if (CameraManager.Instance != null)
            {
                CameraManager.Instance.SetShakeOffset(translation, rotation);
            }
        }

        private void OnDisable()
        {
            if (CameraManager.Instance != null)
            {
                CameraManager.Instance.SetShakeOffset(Vector3.zero, Quaternion.identity);
            }
        }

        private void OnApplicationQuit()
        {
            _isQuitting = true;
        }

        private void OnDestroy()
        {
            if (_instance == this)
            {
                _instance = null;
            }
        }
    }
}
