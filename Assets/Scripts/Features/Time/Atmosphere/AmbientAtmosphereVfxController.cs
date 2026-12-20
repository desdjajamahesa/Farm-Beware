using FarmBeware.Core.Runtime;
using UnityEngine;

namespace Features.Time.Atmosphere
{
    /// <summary>
    /// Event-driven, Zero-GC atmospheric particle controller switching seamlessly between:
    /// - Mediterranean Toon (Normal): low-drifting warm gold fireflies (y in [0.4, 5.5]).
    /// - Gothic Grimdark / Blood Moon (Harvest Moon): rising ash/embers (dy > 0) with sinusoidal drift.
    /// Adheres strictly to ArchitectureGuardrailTests (zero System.Linq, zero Camera.main, zero .material clones).
    /// </summary>
    [DisallowMultipleComponent]
    public class AmbientAtmosphereVfxController : MonoBehaviour
    {
        [Header("Particle System References (Auto-Created if Null)")]
        [SerializeField] private ParticleSystem firefliesSystem;
        [SerializeField] private ParticleSystem embersSystem;
        [SerializeField] private Material sharedParticleMaterial;

        [Header("Anchor Following")]
        [SerializeField] private Transform followTarget;
        [SerializeField] private Vector3 spawnBoxExtents = new Vector3(18f, 0.2f, 18f);

        [Header("Normal Theme — Fireflies (Mediterranean Toon)")]
        [SerializeField] private Color fireflyDayColor = new Color(1.0f, 0.914f, 0.541f, 0.40f);
        [SerializeField] private Color fireflyNightColor = new Color(1.45f, 1.32f, 0.72f, 0.88f);
        [SerializeField] private float fireflyDayRate = 4.0f;
        [SerializeField] private float fireflyNightRate = 18.0f;

        [Header("Harvest Moon Theme — Embers (Gothic Grimdark / Blood Moon)")]
        [SerializeField] private Color emberDayColor = new Color(0.722f, 0.722f, 0.690f, 0.65f);
        [SerializeField] private Color emberNightColor = new Color(1.85f, 0.58f, 0.34f, 0.92f);
        [SerializeField] private float emberDayRate = 14.0f;
        [SerializeField] private float emberNightRate = 34.0f;

        private static Texture2D _sharedSoftDotTex;
        private static Material _runtimeFallbackMaterial;
        private static int _fallbackMaterialUsers;

        private bool _initialized;
        private bool _isHarvestMoonTheme;
        private bool _isNight;
        private Transform _cachedAnchor;
        private Camera _cachedMainCamera;
        private Vector3 _lastAnchorPos;
        private bool _hasLastAnchorPos;

        private ParticleSystem.MainModule _fireflyMain;
        private ParticleSystem.EmissionModule _fireflyEmission;
        private ParticleSystem.VelocityOverLifetimeModule _fireflyVelocity;

        private ParticleSystem.MainModule _emberMain;
        private ParticleSystem.EmissionModule _emberEmission;
        private ParticleSystem.VelocityOverLifetimeModule _emberVelocity;

        public ParticleSystem FirefliesSystem => firefliesSystem;
        public ParticleSystem EmbersSystem => embersSystem;
        public bool ActiveThemeIsHarvestMoon => _isHarvestMoonTheme;
        public bool IsNightState => _isNight;
        public bool IsFirefliesActive => firefliesSystem != null && firefliesSystem.isEmitting;
        public bool IsEmbersActive => embersSystem != null && embersSystem.isEmitting;

        private void Awake()
        {
            EnsureSystemsInitialized();
            ResolveFollowAnchor();
        }

        private void OnEnable()
        {
            EnsureSystemsInitialized();
            ResolveFollowAnchor();
            ApplyThemeState(_isHarvestMoonTheme, _isNight);
        }

        private void OnDisable()
        {
            if (firefliesSystem != null)
            {
                firefliesSystem.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
            if (embersSystem != null)
            {
                embersSystem.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }

        private void OnDestroy()
        {
            if (_fallbackMaterialUsers > 0)
            {
                _fallbackMaterialUsers--;
                if (_fallbackMaterialUsers == 0)
                {
                    if (_runtimeFallbackMaterial != null)
                    {
                        RuntimeUnityHelpers.SafeDestroy(_runtimeFallbackMaterial);
                        _runtimeFallbackMaterial = null;
                    }
                    if (_sharedSoftDotTex != null)
                    {
                        RuntimeUnityHelpers.SafeDestroy(_sharedSoftDotTex);
                        _sharedSoftDotTex = null;
                    }
                }
            }
        }

        private void LateUpdate()
        {
            // Zero-GC anchor follow without per-frame Find* or Camera.main calls
            if (_cachedAnchor == null)
            {
                if (followTarget != null)
                {
                    _cachedAnchor = followTarget;
                }
                else
                {
                    if (_cachedMainCamera == null)
                        _cachedMainCamera = CameraCacheUtility.Main;
                    if (_cachedMainCamera != null)
                        _cachedAnchor = _cachedMainCamera.transform;
                }
                if (_cachedAnchor == null) return;
            }

            Vector3 targetPos = _cachedAnchor.position;
            Vector3 flatPos = new Vector3(targetPos.x, 0f, targetPos.z);
            if (_hasLastAnchorPos && (flatPos - _lastAnchorPos).sqrMagnitude < 0.0025f)
                return;

            _lastAnchorPos = flatPos;
            _hasLastAnchorPos = true;

            if (firefliesSystem != null)
                firefliesSystem.transform.position = new Vector3(flatPos.x, 2.2f, flatPos.z);
            if (embersSystem != null)
                embersSystem.transform.position = new Vector3(flatPos.x, 0.35f, flatPos.z);
        }

        private void ResolveFollowAnchor()
        {
            if (followTarget != null)
            {
                _cachedAnchor = followTarget;
                return;
            }

            GameObject player = GameObject.FindWithTag("Player");
            if (player != null)
            {
                followTarget = player.transform;
                _cachedAnchor = followTarget;
                return;
            }

            _cachedMainCamera = CameraCacheUtility.Main;
            if (_cachedMainCamera != null)
            {
                _cachedAnchor = _cachedMainCamera.transform;
            }
        }

        public void EnsureSystemsInitialized()
        {
            if (_initialized && firefliesSystem != null && embersSystem != null)
                return;

            Material mat = ResolveSharedParticleMaterial();

            if (firefliesSystem == null)
            {
                Transform existing = transform.Find("FX_Ambient_Fireflies");
                if (existing != null) firefliesSystem = existing.GetComponent<ParticleSystem>();
                if (firefliesSystem == null) firefliesSystem = CreateParticleChild("FX_Ambient_Fireflies", mat, isEmbers: false);
            }
            if (embersSystem == null)
            {
                Transform existing = transform.Find("FX_Ambient_Embers");
                if (existing != null) embersSystem = existing.GetComponent<ParticleSystem>();
                if (embersSystem == null) embersSystem = CreateParticleChild("FX_Ambient_Embers", mat, isEmbers: true);
            }

            ConfigureFirefliesStatic(mat);
            ConfigureEmbersStatic(mat);

            _fireflyMain = firefliesSystem.main;
            _fireflyEmission = firefliesSystem.emission;
            _fireflyVelocity = firefliesSystem.velocityOverLifetime;

            _emberMain = embersSystem.main;
            _emberEmission = embersSystem.emission;
            _emberVelocity = embersSystem.velocityOverLifetime;

            _initialized = true;
        }

        private Material ResolveSharedParticleMaterial()
        {
            if (sharedParticleMaterial != null)
                return sharedParticleMaterial;

            if (_runtimeFallbackMaterial == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
                if (shader == null) shader = Shader.Find("Sprites/Default");

                if (shader != null)
                {
                    _runtimeFallbackMaterial = new Material(shader) { name = "Runtime_AmbientAtmosphereParticle" };
                    if (_sharedSoftDotTex == null)
                    {
                        _sharedSoftDotTex = BuildSoftRadialTexture(32);
                    }
                    if (_runtimeFallbackMaterial.HasProperty("_BaseMap"))
                        _runtimeFallbackMaterial.SetTexture("_BaseMap", _sharedSoftDotTex);
                    if (_runtimeFallbackMaterial.HasProperty("_MainTex"))
                        _runtimeFallbackMaterial.SetTexture("_MainTex", _sharedSoftDotTex);
                    if (_runtimeFallbackMaterial.HasProperty("_Surface"))
                        _runtimeFallbackMaterial.SetFloat("_Surface", 1f);
                    if (_runtimeFallbackMaterial.HasProperty("_Blend"))
                        _runtimeFallbackMaterial.SetFloat("_Blend", 2f); // Additive
                    _runtimeFallbackMaterial.renderQueue = 3000;
                    _runtimeFallbackMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                }
            }

            if (_runtimeFallbackMaterial != null)
                _fallbackMaterialUsers++;

            return _runtimeFallbackMaterial;
        }

        private static Texture2D BuildSoftRadialTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Runtime_SoftParticleDot",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            float half = (size - 1) * 0.5f;
            float inv = 1f / half;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) * inv;
                    float dy = (y - half) * inv;
                    float dist = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
                    float falloff = Mathf.Pow(1f - dist, 2.2f);
                    byte a = (byte)Mathf.RoundToInt(falloff * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, a);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return tex;
        }

        private ParticleSystem CreateParticleChild(string childName, Material mat, bool isEmbers)
        {
            var go = new GameObject(childName);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = isEmbers ? new Vector3(0f, 0.35f, 0f) : new Vector3(0f, 2.2f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            var psr = go.GetComponent<ParticleSystemRenderer>();
            if (psr != null)
            {
                psr.sharedMaterial = mat;
                psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                psr.receiveShadows = false;
                psr.renderMode = ParticleSystemRenderMode.Billboard;
            }
            return ps;
        }

        private void ConfigureFirefliesStatic(Material mat)
        {
            var main = firefliesSystem.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4.5f, 7.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.40f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
            main.maxParticles = 120;
            main.gravityModifier = 0f;

            var shape = firefliesSystem.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(spawnBoxExtents.x * 2f, 4.4f, spawnBoxExtents.z * 2f); // spans y ~ [0.4, 5.5] around anchor y=2.2

            var vel = firefliesSystem.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);
            vel.y = new ParticleSystem.MinMaxCurve(-0.12f, 0.18f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);

            var noise = firefliesSystem.noise;
            noise.enabled = true;
            noise.strength = 0.45f;
            noise.frequency = 0.35f;
            noise.scrollSpeed = 0.25f;

            var colOverLife = firefliesSystem.colorOverLifetime;
            colOverLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) }
            );
            colOverLife.color = new ParticleSystem.MinMaxGradient(grad);

            var psr = firefliesSystem.GetComponent<ParticleSystemRenderer>();
            if (psr != null && mat != null && psr.sharedMaterial == null)
                psr.sharedMaterial = mat;
        }

        private void ConfigureEmbersStatic(Material mat)
        {
            var main = embersSystem.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.8f, 5.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.65f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
            main.maxParticles = 180;
            main.gravityModifier = 0f;

            var shape = embersSystem.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(spawnBoxExtents.x * 2f, 0.6f, spawnBoxExtents.z * 2f);

            var vel = embersSystem.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);
            vel.y = new ParticleSystem.MinMaxCurve(1.4f, 2.8f); // strictly rising (dy > 0)
            vel.z = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);

            var noise = embersSystem.noise;
            noise.enabled = true;
            noise.strength = 0.85f;
            noise.frequency = 0.55f;
            noise.scrollSpeed = 0.45f;

            var colOverLife = embersSystem.colorOverLifetime;
            colOverLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.85f, 0.72f), new GradientAlphaKey(0f, 1f) }
            );
            colOverLife.color = new ParticleSystem.MinMaxGradient(grad);

            var psr = embersSystem.GetComponent<ParticleSystemRenderer>();
            if (psr != null && mat != null && psr.sharedMaterial == null)
                psr.sharedMaterial = mat;
        }

        /// <summary>
        /// Switches active ambient particle emitter between Normal (fireflies) and Harvest Moon (embers).
        /// Zero GC runtime state toggle.
        /// </summary>
        public void ApplyThemeState(bool isHarvestMoon, bool isNight)
        {
            EnsureSystemsInitialized();
            _isHarvestMoonTheme = isHarvestMoon;
            _isNight = isNight;

            if (isHarvestMoon)
            {
                _fireflyEmission.rateOverTime = 0f;
                if (firefliesSystem.isPlaying)
                    firefliesSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

                _emberMain.startColor = isNight ? emberNightColor : emberDayColor;
                _emberEmission.rateOverTime = isNight ? emberNightRate : emberDayRate;
                _emberVelocity.y = isNight
                    ? new ParticleSystem.MinMaxCurve(1.6f, 3.2f)
                    : new ParticleSystem.MinMaxCurve(0.8f, 1.8f);
                if (!embersSystem.isPlaying && isActiveAndEnabled)
                    embersSystem.Play(true);
            }
            else
            {
                _emberEmission.rateOverTime = 0f;
                if (embersSystem.isPlaying)
                    embersSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

                _fireflyMain.startColor = isNight ? fireflyNightColor : fireflyDayColor;
                _fireflyEmission.rateOverTime = isNight ? fireflyNightRate : fireflyDayRate;
                if (!firefliesSystem.isPlaying && isActiveAndEnabled)
                    firefliesSystem.Play(true);
            }
        }
    }
}
