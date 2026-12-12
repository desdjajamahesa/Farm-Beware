using System.Collections.Generic;
using UnityEngine;
using FarmBeware.Core.Runtime;

namespace FeaturesCombat
{
    /// <summary>
    /// Weapon collision detection component (hitbox).
    /// Attached to weapon blades (DummySword, Combat Hoe, etc.) to detect IDamageable targets,
    /// deal calculated damage, apply knockback, and spawn floating combat text.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class WeaponHitbox : MonoBehaviour
    {
        [Header("Hitbox References")]
        [SerializeField] private Collider hitboxCollider;

        [Header("Audio / Hit FX (Optional)")]
        [SerializeField] private AudioClip hitSound;

        [Header("Sweep Detection Settings")]
        [SerializeField] private float sweepForwardOffset = 1.0f;
        [SerializeField] private float sweepRadius = 1.6f;
        [SerializeField] private float minForwardDot = 0.2f; // Minimum dot product to ensure frontal arc (rejects behind player)

        [Header("Occlusion / Line-of-Sight")]
        [Tooltip("LayerMask for solid obstacles blocking attacks.")]
        [SerializeField] private LayerMask obstacleLayerMask;

        public LayerMask ObstacleLayerMask
        {
            get
            {
                if (obstacleLayerMask.value == 0)
                {
                    obstacleLayerMask = NonAllocPhysics.GetDefaultObstacleLayerMask();
                }
                return obstacleLayerMask;
            }
            set => obstacleLayerMask = value;
        }

        public void SetObstacleLayerMask(LayerMask mask) => ObstacleLayerMask = mask;

        public int EnemyLayerMask => FarmBeware.Core.Runtime.NonAllocPhysics.GetEnemyLayerMask();

        private static readonly Collider[] _sharedSweepBuffer = new Collider[32];
        private GameObject attacker;
        private int currentDamage;
        private float currentKnockback;
        private float currentPoiseDamage = -1f;
        private float currentStaggerImpulse = -1f;
        private Vector3 attackDirection;
        private readonly HashSet<IDamageable> hitTargets = new HashSet<IDamageable>();
        private bool isActive = false;
        public bool IsActive => isActive;

        private void Awake()
        {
            if (hitboxCollider == null)
                hitboxCollider = GetComponent<Collider>();

            if (hitboxCollider != null)
            {
                hitboxCollider.isTrigger = true;
                hitboxCollider.enabled = false;
            }

            // Ensure a Kinematic Rigidbody is present so PhysX routes OnTriggerEnter directly to this GameObject
            Rigidbody rb = GetComponent<Rigidbody>();
            if (rb == null)
            {
                rb = gameObject.AddComponent<Rigidbody>();
                rb.isKinematic = true;
                rb.useGravity = false;
            }
            else
            {
                rb.isKinematic = true;
                rb.useGravity = false;
            }
        }

        private void Update()
        {
            if (isActive)
            {
                PerformSweepCheck();
            }
        }

        /// <summary>
        /// Sets hit detection reach radius to stay synchronized with PlayerEquipment settings.
        /// </summary>
        public void ConfigureHitRange(float hitRange)
        {
            sweepRadius = hitRange * 0.65f;
            sweepForwardOffset = hitRange * 0.5f;
        }

        /// <summary>
        /// Activates the hitbox during the active swing window.
        /// </summary>
        public void Activate(GameObject attackerOwner, int damage, float knockback, Vector3 direction, float poiseDamage = -1f, float staggerImpulse = -1f)
        {
            attacker = attackerOwner;
            currentDamage = damage;
            currentKnockback = knockback;
            currentPoiseDamage = poiseDamage;
            currentStaggerImpulse = staggerImpulse;
            attackDirection = direction.normalized;
            hitTargets.Clear();
            isActive = true;

            if (hitboxCollider != null)
            {
                hitboxCollider.enabled = true;
            }

            // Perform proactive sweep immediately when swing begins
            PerformSweepCheck();
        }

        /// <summary>
        /// Deactivates the hitbox after the swing completes.
        /// </summary>
        public void Deactivate()
        {
            isActive = false;
            hitTargets.Clear();

            if (hitboxCollider != null)
            {
                hitboxCollider.enabled = false;
            }
        }

        /// <summary>
        /// Performs a forward OverlapSphere sweep in front of the attacker to guarantee hit registration
        /// regardless of animation bone rotation or thin physical colliders.
        /// Validates facing cone angle so enemies behind the attacker are not hit.
        /// </summary>
        public void PerformSweepCheck()
        {
            if (!isActive) return;

            Vector3 origin = (attacker != null) ? attacker.transform.position + Vector3.up * 0.8f : transform.position;
            Vector3 forwardDir = (attacker != null) ? attacker.transform.forward : (attackDirection != Vector3.zero ? attackDirection : transform.forward);
            Vector3 sweepCenter = origin + forwardDir * sweepForwardOffset;

            // Explicit LayerMask: non-alloc sweep query using preallocated buffer
            int hitCount = Physics.OverlapSphereNonAlloc(sweepCenter, sweepRadius, _sharedSweepBuffer, EnemyLayerMask, QueryTriggerInteraction.Collide);

            for (int i = 0; i < hitCount; i++)
            {
                var col = _sharedSweepBuffer[i];
                if (col == null) continue;

                // Ignore the attacker itself
                if (attacker != null && (col.gameObject == attacker || col.transform.IsChildOf(attacker.transform)))
                    continue;

                // Cone Check: Ensure target lies in front of the attacker (frontal facing arc)
                Vector3 toTarget = col.transform.position - origin;
                toTarget.y = 0f;
                if (toTarget.sqrMagnitude > 0.04f)
                {
                    Vector3 normDir = toTarget.normalized;
                    float dot = Vector3.Dot(forwardDir, normDir);
                    if (dot < minForwardDot)
                    {
                        // Target is behind or outside the frontal attack cone
                        continue;
                    }
                }

                if (!col.TryGetComponent<IDamageable>(out var target))
                {
                    target = col.GetComponentInParent<IDamageable>();
                }
                if (target == null || target.IsDead) continue;

                if (hitTargets.Contains(target)) continue;

                Vector3 targetPoint;
                try { targetPoint = col.ClosestPoint(origin); }
                catch { targetPoint = col.bounds.center; }

                if (NonAllocPhysics.IsLineOfSightBlocked(origin, targetPoint, col, attacker, ObstacleLayerMask.value))
                {
                    continue; // Blocked by wall/obstacle
                }

                Vector3 hitPoint = col.ClosestPoint(sweepCenter);
                ProcessHit(target, col.gameObject, hitPoint);
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!isActive || other == null) return;

            // Ignore the attacker itself
            if (attacker != null && (other.gameObject == attacker || other.transform.IsChildOf(attacker.transform)))
                return;

            // Validate facing arc on physical trigger as well
            Vector3 origin = (attacker != null) ? attacker.transform.position : transform.position;
            Vector3 forwardDir = (attacker != null) ? attacker.transform.forward : attackDirection;
            Vector3 toTarget = other.transform.position - origin;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude > 0.04f)
            {
                if (Vector3.Dot(forwardDir, toTarget.normalized) < minForwardDot)
                    return;
            }

            if (!other.TryGetComponent<IDamageable>(out var target))
            {
                target = other.GetComponentInParent<IDamageable>();
            }
            if (target == null || target.IsDead || hitTargets.Contains(target))
                return;

            Vector3 targetPoint;
            try { targetPoint = other.ClosestPoint(origin); }
            catch { targetPoint = other.bounds.center; }

            if (NonAllocPhysics.IsLineOfSightBlocked(origin, targetPoint, other, attacker, ObstacleLayerMask.value))
            {
                return; // Blocked by wall/obstacle
            }

            Vector3 hitPoint = other.ClosestPoint(transform.position);
            ProcessHit(target, other.gameObject, hitPoint);
        }

        private void ProcessHit(IDamageable target, GameObject targetObj, Vector3 hitPoint)
        {
            if (!hitTargets.Add(target)) return;

            int effectiveDamage = currentDamage;
            if (attacker != null)
            {
                if (!attacker.TryGetComponent<IPlayerContext>(out var pc))
                {
                    pc = attacker.GetComponentInParent<IPlayerContext>();
                }
                if (pc != null && pc.IsGodMode)
                {
                    effectiveDamage = 99999;
                }
            }

            if (target is EnemyBase enemyTarget && currentPoiseDamage >= 0f)
            {
                // Single-source poise and knockback ownership inside EnemyBase (avoids double AddForce)
                enemyTarget.TakeDamage(effectiveDamage, hitPoint, attackDirection, currentPoiseDamage, currentKnockback, currentStaggerImpulse);
            }
            else
            {
                target.TakeDamage(effectiveDamage, hitPoint, attackDirection);

                // Apply knockback to non-EnemyBase IDamageable Rigidbody if present
                if (!targetObj.TryGetComponent<Rigidbody>(out var targetRb))
                {
                    targetRb = targetObj.GetComponentInParent<Rigidbody>();
                }
                if (targetRb != null && !targetRb.isKinematic)
                {
                    Vector3 knockbackDir = (attackDirection + Vector3.up * 0.25f).normalized;
                    targetRb.AddForce(knockbackDir * currentKnockback, ForceMode.Impulse);
                }
            }

            // Spawn floating combat text for player-to-monster hit (bright gold, no minus sign)
            if (FloatingCombatTextManager.Instance != null)
            {
                FloatingCombatTextManager.Instance.SpawnEnemyDamage(
                    hitPoint + Vector3.up * 0.8f,
                    effectiveDamage,
                    isCrit: false,
                    isSkill: false);
            }

            // Visceral Combat Hit Feedback: procedural blade audio, hit sparks, hit flash, dual hitstop, and camera shake
            if (FeaturesCombat.Adapters.CombatHitVfxEngine.Instance != null)
            {
                FeaturesCombat.Adapters.CombatHitVfxEngine.Instance.TriggerHit(
                    hitPoint,
                    attackDirection,
                    targetObj,
                    attacker,
                    isCrit: (effectiveDamage >= 9999)
                );
            }
            else
            {
                // Fallback direct calls if engine is inactive
                if (FeaturesCombat.Adapters.HitstopCoordinator.Instance != null)
                {
                    FeaturesCombat.Adapters.HitstopCoordinator.Instance.RegisterDualHitstop(attacker, targetObj, 0.045f, 0.08f);
                }
                if (FeaturesCombat.Adapters.TraumaCameraShake.Instance != null)
                {
                    FeaturesCombat.Adapters.TraumaCameraShake.Instance.AddTrauma(0.22f);
                }
            }

            // Optional explicit custom hitSound override if assigned in inspector
            if (hitSound != null)
            {
                AudioSource.PlayClipAtPoint(hitSound, hitPoint, 0.9f);
            }
        }
    }
}
