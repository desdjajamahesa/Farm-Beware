using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using FeaturesCombat.Core.PureLogic;

namespace FeaturesCombat.Projectiles
{
    /// <summary>
    /// Projectile entity component (magic, bullets, arrows, energy attacks, Corn Cob Repeater) integrated
    /// with CombatProjectilePool for zero-GC memory allocation.
    /// Equipped with a short-radius dynamic Point Light for Deferred+ rendering.
    ///
    /// CRITICAL RULE (GPU PERFORMANCE GUARD):
    /// Shadow Caster on this projectile's Point Light MUST BE ABSOLUTELY DISABLED (shadows = None).
    /// Under Deferred+ architecture (clustered shading), hundreds of unshadowed glowing projectiles
    /// can render simultaneously at minimal ALU cost. If shadows are enabled,
    /// the GPU would be forced to render hundreds of shadow map passes per frame, stalling the rasterizer.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Collider))]
    public class CombatProjectile : MonoBehaviour
    {
        private static readonly Collider[] SharedExplosionBuffer = new Collider[24];

        [Header("Projectile Flight Dynamics")]
        [Tooltip("Kecepatan terbang proyektil (unit per detik).")]
        [SerializeField] private float speed = 14f;

        [Tooltip("Durasi hidup maksimum sebelum didaur ulang otomatis.")]
        [SerializeField] private float lifetime = 4.0f;

        [Tooltip("Besar damage yang diberikan saat mengenai IDamageable.")]
        [SerializeField] private int damage = 25;

        [Header("Deferred+ Point Light Configuration")]
        [Tooltip("Komponen Point Light yang melekat pada proyektil.")]
        [SerializeField] private Light projectileLight;

        [Tooltip("Radius jangkauan pencahayaan proyektil (meter).")]
        [Range(1.0f, 10.0f)]
        [SerializeField] private float lightRadius = 3.5f;

        [Tooltip("Intensitas cahaya proyektil (lux / multiplier).")]
        [Range(0.5f, 5.0f)]
        [SerializeField] private float lightIntensity = 1.8f;

        [Tooltip("Warna pendaran cahaya proyektil.")]
        [SerializeField] private Color lightColor = new Color(1f, 0.75f, 0.2f); // Amber glow

        [Header("Visual Components (Cached)")]
        [SerializeField] private MeshRenderer projectileRenderer;
        [SerializeField] private TrailRenderer projectileTrail;

        private Vector3 moveDirection = Vector3.forward;
        private float spawnTime = 0f;
        private GameObject shooterOwner;
        private CombatProjectilePool poolRef;
        private bool isDespawning = false;

        // Player ranged weapon modifiers (Piercing, Knockback, Kernel Explosion)
        private int _initialPierces = 0;
        private int _remainingPierces = 0;
        private float _knockbackForce = 0f;
        private bool _explodeOnHit = false;
        private float _explosionRadius = 0f;
        private bool _isCritShot = false;
        private float _baseLifetime = 4.0f;
        private float _activeLifetime = 4.0f;
        private readonly HashSet<IDamageable> _hitTargetsThisFlight = new HashSet<IDamageable>();

        public int RemainingPierces => _remainingPierces;
        public int Damage => damage;
        public float Speed => speed;

        private static MaterialPropertyBlock s_propBlock;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private Gradient _cachedGradient;
        private GradientColorKey[] _cachedColorKeys;
        private GradientAlphaKey[] _cachedAlphaKeys;

        private void Awake()
        {
            if (projectileRenderer == null)
            {
                projectileRenderer = GetComponent<MeshRenderer>();
            }

            if (projectileTrail == null)
            {
                projectileTrail = GetComponent<TrailRenderer>();
            }

            _baseLifetime = lifetime;
            _activeLifetime = lifetime;
            EnsurePointLightConfiguration();
            InitializeGradientCache();
        }

        private void InitializeGradientCache()
        {
            if (_cachedGradient == null)
            {
                _cachedGradient = new Gradient();
                _cachedColorKeys = new GradientColorKey[2];
                _cachedAlphaKeys = new GradientAlphaKey[]
                {
                    new GradientAlphaKey(0.85f, 0f),
                    new GradientAlphaKey(0.0f, 1f)
                };
            }
        }

        private void OnEnable()
        {
            isDespawning = false;
            spawnTime = Time.time;
            EnsurePointLightConfiguration();
        }

        private void Update()
        {
            if (isDespawning) return;

            float stepDist = speed * Time.deltaTime;
            Vector3 step = moveDirection * stepDist;

            // Continuous sphere cast sweep so projectiles never tunnel through targets
            if (Physics.SphereCast(transform.position, 0.25f, moveDirection, out RaycastHit hit, stepDist, FarmBeware.Core.Runtime.NonAllocPhysics.GetGameplayRaycastMask(), QueryTriggerInteraction.Ignore))
            {
                if (IsValidTarget(hit.collider))
                {
                    ApplyHit(hit.collider, hit.point);
                    if (isDespawning) return;
                }
            }

            transform.position += step;

            // Timeout lifetime
            if (Time.time - spawnTime >= _activeLifetime)
            {
                Despawn();
            }
        }

        /// <summary>
        /// Initializes the projectile when fired from the pool or manually.
        /// Zero heap allocation: uses MaterialPropertyBlock and cached gradients.
        /// </summary>
        public void Launch(GameObject shooter, Vector3 direction, Color color, int damageAmount = 25, float projSpeed = 14f, CombatProjectilePool pool = null)
        {
            shooterOwner = shooter;
            moveDirection = direction.sqrMagnitude > 0.001f ? direction.normalized : Vector3.forward;
            transform.forward = moveDirection;
            damage = damageAmount;
            speed = projSpeed;
            lightColor = color;
            spawnTime = Time.time;
            poolRef = pool;
            isDespawning = false;

            _initialPierces = 0;
            _remainingPierces = 0;
            _knockbackForce = 0f;
            _explodeOnHit = false;
            _explosionRadius = 0f;
            _isCritShot = false;
            _activeLifetime = _baseLifetime > 0.01f ? _baseLifetime : lifetime;
            _hitTargetsThisFlight.Clear();

            EnsurePointLightConfiguration();

            // Zero-GC Material Property Block configuration
            if (projectileRenderer != null)
            {
                if (s_propBlock == null) s_propBlock = new MaterialPropertyBlock();
                projectileRenderer.GetPropertyBlock(s_propBlock);
                Color hdrColor = color * 1.5f;
                s_propBlock.SetColor(BaseColorId, hdrColor);
                s_propBlock.SetColor(ColorId, hdrColor);
                projectileRenderer.SetPropertyBlock(s_propBlock);
            }

            // Zero-GC Trail configuration
            if (projectileTrail != null)
            {
                projectileTrail.Clear();
                InitializeGradientCache();
                _cachedColorKeys[0] = new GradientColorKey(color, 0f);
                _cachedColorKeys[1] = new GradientColorKey(color, 1f);
                _cachedGradient.SetKeys(_cachedColorKeys, _cachedAlphaKeys);
                projectileTrail.colorGradient = _cachedGradient;
            }
        }

        /// <summary>
        /// Configures advanced player ranged weapon modifiers (Piercing Shot, Knockback, Kernel Explosion).
        /// </summary>
        public void ConfigureRangedModifiers(int pierceCount, float knockbackForce, bool explodeOnHit, float explosionRadius, bool isCritShot = false, float rangeMultiplier = 1.0f)
        {
            _initialPierces = Mathf.Max(0, pierceCount);
            _remainingPierces = _initialPierces;
            _knockbackForce = Mathf.Max(0f, knockbackForce);
            _explodeOnHit = explodeOnHit;
            _explosionRadius = Mathf.Max(0f, explosionRadius);
            _isCritShot = isCritShot;
            float baseLife = _baseLifetime > 0.01f ? _baseLifetime : lifetime;
            _activeLifetime = baseLife * Mathf.Max(0.5f, rangeMultiplier);
        }

        /// <summary>
        /// Factory helper for spawning projectile entities.
        /// Uses CombatProjectilePool to guarantee 0-byte runtime GC allocation.
        /// </summary>
        public static CombatProjectile Spawn(GameObject shooter, Vector3 position, Vector3 direction, int damageAmount, float projSpeed, Color projectileColor)
        {
            var pool = CombatProjectilePool.EnsureInstanceExists();
            return pool.Spawn(shooter, position, direction, damageAmount, projSpeed, projectileColor);
        }

        /// <summary>
        /// Configures and validates Point Light properties:
        /// Type = Point, short radius, and SHADOWS ABSOLUTELY NONE.
        /// </summary>
        public void EnsurePointLightConfiguration()
        {
            if (projectileLight == null)
            {
                projectileLight = GetComponentInChildren<Light>();
                if (projectileLight == null)
                {
                    var lightGo = new GameObject("Projectile_PointLight");
                    lightGo.transform.SetParent(transform, false);
                    projectileLight = lightGo.AddComponent<Light>();
                }
            }

            projectileLight.type = LightType.Point;
            projectileLight.range = lightRadius;
            projectileLight.intensity = lightIntensity;
            projectileLight.color = lightColor;

            // CRITICAL DEFERRED+ RULE:
            // Shadows MUST be None to prevent GPU shadow map pass overhead!
            projectileLight.shadows = LightShadows.None;

            var additionalData = projectileLight.GetComponent<UniversalAdditionalLightData>();
            if (additionalData != null)
            {
                additionalData.shadowRenderingLayers = 0;
            }
        }

        private bool IsValidTarget(Collider other)
        {
            if (other == null || other.isTrigger) return false;

            if (shooterOwner != null)
            {
                if (other.gameObject == shooterOwner || other.transform.IsChildOf(shooterOwner.transform))
                    return false;

                // Prevent friendly fire between monsters
                if (shooterOwner.GetComponent<EnemyBase>() != null && (other.GetComponent<EnemyBase>() != null || other.GetComponentInParent<EnemyBase>() != null))
                    return false;
            }

            if (!other.TryGetComponent<IDamageable>(out var damageable))
            {
                damageable = other.GetComponentInParent<IDamageable>();
            }
            if (damageable != null)
            {
                if (_hitTargetsThisFlight.Contains(damageable))
                {
                    return false;
                }

                if (shooterOwner != null &&
                    FarmBeware.Core.Runtime.NonAllocPhysics.IsInsideHouseBounds(shooterOwner.transform.position) !=
                    FarmBeware.Core.Runtime.NonAllocPhysics.IsInsideHouseBounds(other.bounds.center))
                {
                    return false;
                }
            }

            return true;
        }

        private void ApplyHit(Collider other, Vector3 hitPoint)
        {
            if (!other.TryGetComponent<IDamageable>(out var damageable))
            {
                damageable = other.GetComponentInParent<IDamageable>();
            }
            bool isPlayerShot = shooterOwner != null && shooterOwner.GetComponent<EnemyBase>() == null;

            if (damageable != null && !damageable.IsDead)
            {
                _hitTargetsThisFlight.Add(damageable);

                int effectiveDamage = damage;
                if (shooterOwner != null)
                {
                    if (!shooterOwner.TryGetComponent<FarmBeware.Core.Runtime.IPlayerContext>(out var pc))
                    {
                        pc = shooterOwner.GetComponentInParent<FarmBeware.Core.Runtime.IPlayerContext>();
                    }
                    if (pc != null && pc.IsGodMode)
                    {
                        effectiveDamage = 99999;
                    }
                }

                if (isPlayerShot && damageable is EnemyBase specTarget && (_remainingPierces < _initialPierces || (_explodeOnHit && _isCritShot)))
                {
                    specTarget.MarkNextHitAsSpecEffect();
                }

                damageable.TakeDamage(effectiveDamage, hitPoint, moveDirection);

                if (isPlayerShot)
                {
                    if (_knockbackForce > 0f)
                    {
                        if (!other.TryGetComponent<Rigidbody>(out var targetRb))
                        {
                            targetRb = other.GetComponentInParent<Rigidbody>();
                        }
                        if (targetRb != null && !targetRb.isKinematic)
                        {
                            targetRb.AddForce((moveDirection + Vector3.up * 0.25f).normalized * _knockbackForce, ForceMode.Impulse);
                        }
                    }

                    if (FloatingCombatTextManager.Instance != null)
                    {
                        FloatingCombatTextManager.Instance.SpawnEnemyDamage(
                            hitPoint + Vector3.up * 0.8f,
                            effectiveDamage,
                            isCrit: _isCritShot,
                            isSkill: _explodeOnHit);
                    }

                    if (FeaturesCombat.Adapters.CombatHitVfxEngine.Instance != null)
                    {
                        FeaturesCombat.Adapters.CombatHitVfxEngine.Instance.TriggerHit(
                            hitPoint,
                            moveDirection,
                            other.gameObject,
                            shooterOwner,
                            _isCritShot,
                            _isCritShot ? AttackImpactTier.ComboFinisher : AttackImpactTier.LightSlash);
                    }

                    // Kernel Explosion (Corn Lv.5 / Ultimate)
                    if (_explodeOnHit && _explosionRadius > 0.1f && _isCritShot)
                    {
                        TriggerKernelSplashExplosion(hitPoint, Mathf.Max(1, Mathf.RoundToInt(effectiveDamage * 0.50f)), damageable);
                    }

                    // Corn 5-pc Set Bonus: Golden Ricochet (+8 Stamina + 35% weapon DMG to nearest enemy r=3.5m, ICD 1.5s)
                    if (_isCritShot && shooterOwner != null &&
                        shooterOwner.TryGetComponent<FarmBeware.Core.Runtime.IGoldenRicochetHandler>(out var ricochetHandler))
                    {
                        ricochetHandler.TryTriggerGoldenRicochet(hitPoint, damageable);
                    }
                }

                // Piercing check: if hitting a valid IDamageable and pierces remain, continue flight!
                if (_remainingPierces > 0)
                {
                    _remainingPierces--;
                    return;
                }
            }

            Despawn();
        }

        private void TriggerKernelSplashExplosion(Vector3 center, int splashDamage, IDamageable primaryTarget)
        {
            int count = Physics.OverlapSphereNonAlloc(center, _explosionRadius, SharedExplosionBuffer, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < count; i++)
            {
                var col = SharedExplosionBuffer[i];
                if (col == null) continue;
                if (shooterOwner != null && (col.gameObject == shooterOwner || col.transform.IsChildOf(shooterOwner.transform)))
                    continue;

                if (!col.TryGetComponent<IDamageable>(out var target))
                {
                    target = col.GetComponentInParent<IDamageable>();
                }
                if (target == null || target.IsDead || target == primaryTarget) continue;

                Vector3 dir = (col.transform.position - center).normalized;
                if (dir.sqrMagnitude < 0.01f) dir = moveDirection;
                if (target is EnemyBase splashEnemy)
                {
                    splashEnemy.MarkNextHitAsSpecEffect();
                }
                target.TakeDamage(splashDamage, col.ClosestPoint(center), dir);

                if (FloatingCombatTextManager.Instance != null)
                {
                    FloatingCombatTextManager.Instance.SpawnEnemyDamage(
                        col.transform.position + Vector3.up * 0.9f,
                        splashDamage,
                        isCrit: false,
                        isSkill: true);
                }
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (IsValidTarget(other))
            {
                Vector3 hitPoint = other.ClosestPoint(transform.position);
                ApplyHit(other, hitPoint);
            }
        }

        public void Despawn()
        {
            if (isDespawning) return;
            isDespawning = true;

            if (projectileTrail != null)
            {
                projectileTrail.Clear();
            }

            if (poolRef != null)
            {
                poolRef.ReturnToPool(this);
            }
            else if (CombatProjectilePool.Instance != null)
            {
                CombatProjectilePool.Instance.ReturnToPool(this);
            }
            else
            {
                Destroy(gameObject);
            }
        }

        private void OnValidate()
        {
            if (projectileLight != null)
            {
                // Prevent Inspector from accidentally enabling shadows
                if (projectileLight.shadows != LightShadows.None)
                {
                    Debug.LogWarning("[CombatProjectile] Shadows pada proyektil dilarang diaktifkan. Dikembalikan ke LightShadows.None demi stabilitas Deferred+.");
                    projectileLight.shadows = LightShadows.None;
                }
            }
        }
    }
}
