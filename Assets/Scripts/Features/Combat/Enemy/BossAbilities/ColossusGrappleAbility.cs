using System.Collections;
using UnityEngine;
using FarmBeware.Core.Runtime;

namespace FeaturesCombat
{
    /// <summary>
    /// Modular Grapple Slam ability for Taro Colossus (Task 2.2).
    /// Checks proximity to the player (radius <= 2.2m).
    /// Temporarily locks player movement (SetControlLock), deals slam damage,
    /// applies stun (ApplyStun), and guarantees a safety unlock so player controls never remain stuck.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(EnemyBase))]
    public class ColossusGrappleAbility : MonoBehaviour
    {
        [Header("Grapple Slam Settings")]
        [SerializeField] private float cooldown = 24f;
        [SerializeField] private float grabRange = 2.2f;
        [SerializeField] private int grappleDamage = 35;
        [SerializeField] private float stunDuration = 1.2f;
        [SerializeField] private float holdDuration = 0.7f;

        private EnemyBase bossEnemy;
        private float lastGrappleTime = 0f;
        private bool isGrappling = false;
        private IPlayerContext lockedPlayerContext;
        private Transform _cachedPlayerTarget;
        private IDamageable _cachedPlayerDamageable;

        public bool IsGrappling => isGrappling;

        private void Awake()
        {
            EnsureSubscribed();
        }

        private void OnEnable()
        {
            EnsureSubscribed();
        }

        public void EnsureSubscribed()
        {
            if (bossEnemy == null) bossEnemy = GetComponent<EnemyBase>();
            if (bossEnemy != null)
            {
                bossEnemy.OnActionInterrupted -= HandleBossActionInterrupted;
                bossEnemy.OnActionInterrupted += HandleBossActionInterrupted;
            }
        }

        private void Start()
        {
            lastGrappleTime = Time.time - cooldown + 8f; // Initial delay
        }

        private void Update()
        {
            if (bossEnemy == null || bossEnemy.IsDead || isGrappling) return;
            if (bossEnemy.IsPerformingSkill) return;
            if (Time.time - lastGrappleTime < cooldown) return;
            if (bossEnemy.PlayerTarget == null) return;

            var playerDmg = ResolvePlayerDamageable(bossEnemy.PlayerTarget);
            if (playerDmg != null && playerDmg.IsDead) return;

            // Check if player is within close grapple radius
            float dist = Vector3.Distance(transform.position, bossEnemy.PlayerTarget.position);
            if (dist <= grabRange && !NightBrawlManager.IsInsideHouse(bossEnemy.PlayerTarget.position))
            {
                StartCoroutine(RoutineGrappleSlam());
            }
        }

        /// <summary>
        /// Forces any active grapple sequence to abort immediately and releases the player lock.
        /// </summary>
        public void ForceReleaseGrapple()
        {
            if (!isGrappling && lockedPlayerContext == null) return;

            StopAllCoroutines();
            ReleaseGrappleLock();
            if (bossEnemy != null)
            {
                bossEnemy.IsPerformingSkill = false;
            }
            isGrappling = false;
            lastGrappleTime = Time.time;
        }

        private void HandleBossActionInterrupted()
        {
            if (!isGrappling) return;
            ForceReleaseGrapple();
        }

        private void ReleaseGrappleLock()
        {
            if (lockedPlayerContext != null)
            {
                lockedPlayerContext.RemoveInputLock("ColossusGrapple");
                lockedPlayerContext = null;
            }
            else if (bossEnemy != null && bossEnemy.PlayerTarget != null)
            {
                var playerCtrl = bossEnemy.PlayerTarget.GetComponent<IPlayerContext>();
                playerCtrl?.RemoveInputLock("ColossusGrapple");
            }
        }

        private IEnumerator RoutineGrappleSlam()
        {
            EnsureSubscribed();
            isGrappling = true;
            bossEnemy.IsPerformingSkill = true;

            var playerCtrl = bossEnemy.PlayerTarget != null ? bossEnemy.PlayerTarget.GetComponent<IPlayerContext>() : null;

            // 1. Grapple telegraph wind-up (0.4s)
            if (FloatingCombatTextManager.Instance != null)
            {
                FloatingCombatTextManager.Instance.SpawnText(
                    transform.position + Vector3.up * 2.2f,
                    "GRAPPLE REACH!",
                    new Color(1f, 0.4f, 0.1f));
            }

            // Briefly halt boss momentum
            if (bossEnemy != null)
            {
                bossEnemy.RequestStopMovement(preserveVerticalVelocity: false);
            }

            yield return new WaitForSeconds(0.4f);

            // 2. Verify boss is still alive and target remains alive within range
            if (bossEnemy != null && !bossEnemy.IsDead && bossEnemy.PlayerTarget != null && !NightBrawlManager.IsInsideHouse(bossEnemy.PlayerTarget.position))
            {
                var preCheckDmg = playerCtrl != null ? playerCtrl.GetPlayerComponent<IDamageable>() : null;
                preCheckDmg ??= bossEnemy.PlayerTarget.GetComponent<IDamageable>();
                bool playerAliveBeforeGrab = (preCheckDmg == null || !preCheckDmg.IsDead) && (playerCtrl == null || playerCtrl.Health > 0);

                float currentDist = Vector3.Distance(transform.position, bossEnemy.PlayerTarget.position);
                if (playerAliveBeforeGrab && currentDist <= grabRange + 0.6f && playerCtrl != null)
                {
                    // Grapple succeeded: apply named lock to player controls
                    lockedPlayerContext = playerCtrl;
                    playerCtrl.AddInputLock("ColossusGrapple");

                    if (FloatingCombatTextManager.Instance != null)
                    {
                        FloatingCombatTextManager.Instance.SpawnText(
                            playerCtrl.Transform.position + Vector3.up * 1.8f,
                            "GRAPPLED!",
                            new Color(1f, 0.1f, 0.1f));
                    }

                    // Hold player (hold phase)
                    yield return new WaitForSeconds(holdDuration);

                    if (bossEnemy != null && !bossEnemy.IsDead && bossEnemy.PlayerTarget != null)
                    {
                        var playerDmg = playerCtrl.GetPlayerComponent<IDamageable>() ?? bossEnemy.PlayerTarget.GetComponent<IDamageable>();
                        bool playerAliveAtSlam = (playerDmg == null || !playerDmg.IsDead) && playerCtrl.Health > 0;
                        if (playerAliveAtSlam)
                        {
                            // Slam phase
                            int scaledGrappleDmg = Mathf.Max(1, Mathf.RoundToInt(grappleDamage * bossEnemy.DayDamageScale));
                            playerDmg?.TakeDamage(scaledGrappleDmg, playerCtrl.Transform.position, Vector3.down);

                            // Only apply stun and knockback if the slam did NOT kill the player
                            bool playerDiedFromSlam = (playerDmg != null && playerDmg.IsDead) || playerCtrl.Health <= 0;
                            if (!playerDiedFromSlam)
                            {
                                playerCtrl.ApplyStun(stunDuration);
                                playerCtrl.ApplyKnockback(-transform.forward + Vector3.up * 0.2f, 7.5f);
                            }
                        }
                    }

                    // Release control lock (safety unlock)
                    ReleaseGrappleLock();
                }
                else
                {
                    // Player successfully dodged / leaped away
                    if (FloatingCombatTextManager.Instance != null)
                    {
                        FloatingCombatTextManager.Instance.SpawnText(
                            transform.position + Vector3.up * 1.8f,
                            "Grapple Evaded!",
                            new Color(0.6f, 0.9f, 0.6f));
                    }
                }
            }

            yield return new WaitForSeconds(0.4f);

            // Additional safety guarantee in case of unexpected interruption
            ReleaseGrappleLock();

            if (bossEnemy != null)
            {
                bossEnemy.IsPerformingSkill = false;
            }
            isGrappling = false;
            lastGrappleTime = Time.time;
        }

        private IDamageable ResolvePlayerDamageable(Transform target)
        {
            if (target == null)
            {
                _cachedPlayerTarget = null;
                _cachedPlayerDamageable = null;
                return null;
            }

            bool isCachedValid = target == _cachedPlayerTarget
                && _cachedPlayerDamageable != null
                && (!(_cachedPlayerDamageable is Object unityObj) || unityObj != null);
            if (!isCachedValid)
            {
                _cachedPlayerTarget = target;
                target.TryGetComponent(out _cachedPlayerDamageable);
            }

            return _cachedPlayerDamageable;
        }

        private void OnDisable()
        {
            _cachedPlayerTarget = null;
            _cachedPlayerDamageable = null;
            if (bossEnemy != null)
            {
                bossEnemy.OnActionInterrupted -= HandleBossActionInterrupted;
            }

            if (isGrappling)
            {
                ReleaseGrappleLock();
                if (bossEnemy != null)
                {
                    bossEnemy.IsPerformingSkill = false;
                }
                isGrappling = false;
            }
        }
    }
}
