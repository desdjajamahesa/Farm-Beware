using System.Collections;
using UnityEngine;
using FeaturesCombat.Projectiles;
using FarmBeware.Core.Runtime;

namespace FeaturesCombat
{
    /// <summary>
    /// Modular Airborne Slam ability for Taro Colossus (Task 2.2).
    /// Taro Colossus leaps into the air, spawns a Tracking Shadow Decal
    /// that follows the player for several seconds, can be interrupted by 4 stagger hits,
    /// and launches 3 Rock Projectiles plus an AoE shockwave upon landing.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(EnemyBase))]
    public class ColossusAirborneAbility : MonoBehaviour
    {
        [Header("Airborne Slam Settings")]
        [SerializeField] private float cooldown = 20f;
        [SerializeField] private float trackDuration = 3.5f;
        [SerializeField] private float airborneHeight = 9.0f;
        [SerializeField] private int aoeDamage = 40;
        [SerializeField] private float aoeRadius = 4.5f;
        [SerializeField] private int rockProjectileDamage = 20;
        [SerializeField] private int hitsToInterrupt = 4;

        private EnemyBase bossEnemy;
        private Rigidbody _rb;
        private Collider _col;
        private Coroutine _slamCoroutine;
        private Material _trackingDecalMaterial;
        private bool _rbWasKinematicBeforeSlam;
        private Vector3 _airborneStartGroundPos;
        private float _colliderBottomOffset;
        private float lastSlamTime = 0f;
        private bool isExecuting = false;
        private int hitsDuringFlight = 0;
        private bool wasInterrupted = false;

        private GameObject trackingDecal;

        private void Awake()
        {
            bossEnemy = GetComponent<EnemyBase>();
            _rb = GetComponent<Rigidbody>();
            _col = GetComponent<Collider>();
        }

        private void OnEnable()
        {
            if (bossEnemy != null)
            {
                bossEnemy.OnActionInterrupted -= HandleBossActionInterrupted;
                bossEnemy.OnActionInterrupted += HandleBossActionInterrupted;
            }
        }

        private void Start()
        {
            lastSlamTime = Time.time - cooldown + 6f; // Initial delay at encounter start
        }

        private void Update()
        {
            if (bossEnemy == null || bossEnemy.IsDead || isExecuting) return;
            if (bossEnemy.IsPerformingSkill) return;
            if (Time.time - lastSlamTime < cooldown) return;
            if (bossEnemy.PlayerTarget == null) return;

            _slamCoroutine = StartCoroutine(RoutineAirborneSlam());
        }

        private void HandleBossActionInterrupted()
        {
            if (!isExecuting) return;
            CancelActiveSlam(restorePosition: true, restoreKinematic: bossEnemy != null && !bossEnemy.IsDead);
        }

        private float SampleGroundY(Vector3 worldXZ, float fallbackY)
        {
            Vector3 origin = new Vector3(worldXZ.x, Mathf.Max(_airborneStartGroundPos.y + 3f, worldXZ.y + 2f), worldXZ.z);
            if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 12f, NonAllocPhysics.GetBoundaryLayerMask(), QueryTriggerInteraction.Ignore))
            {
                return hit.point.y;
            }
            if (UnityEngine.AI.NavMesh.SamplePosition(worldXZ, out UnityEngine.AI.NavMeshHit navHit, 4.0f, UnityEngine.AI.NavMesh.AllAreas))
            {
                return navHit.position.y;
            }
            return fallbackY;
        }

        private void CancelActiveSlam(bool restorePosition, bool restoreKinematic)
        {
            if (_slamCoroutine != null)
            {
                StopCoroutine(_slamCoroutine);
                _slamCoroutine = null;
            }

            if (bossEnemy != null)
            {
                bossEnemy.OnHealthChanged -= HandleHitDuringFlight;
            }

            if (trackingDecal != null)
            {
                trackingDecal.SetActive(false);
            }

            if (restorePosition)
            {
                transform.position = _airborneStartGroundPos;
                if (_rb != null) _rb.position = _airborneStartGroundPos;
                Physics.SyncTransforms();
            }

            if (restoreKinematic && _rb != null)
            {
                _rb.isKinematic = _rbWasKinematicBeforeSlam;
                if (!_rb.isKinematic)
                {
                    _rb.linearVelocity = Vector3.zero;
                    _rb.angularVelocity = Vector3.zero;
                }
            }

            if (bossEnemy != null)
            {
                bossEnemy.IsPerformingSkill = false;
                bossEnemy.IsUnstaggerable = false;
            }

            isExecuting = false;
            wasInterrupted = false;
            hitsDuringFlight = 0;
        }

        private IEnumerator RoutineAirborneSlam()
        {
            isExecuting = true;
            bossEnemy.IsPerformingSkill = true;
            hitsDuringFlight = 0;
            wasInterrupted = false;

            bossEnemy.OnHealthChanged -= HandleHitDuringFlight;
            bossEnemy.OnHealthChanged += HandleHitDuringFlight;

            _airborneStartGroundPos = transform.position;
            _colliderBottomOffset = _col != null ? Mathf.Max(0f, transform.position.y - _col.bounds.min.y) : 0f;
            _rbWasKinematicBeforeSlam = _rb != null && _rb.isKinematic;
            if (_rb != null)
            {
                if (!_rb.isKinematic)
                {
                    _rb.linearVelocity = Vector3.zero;
                    _rb.angularVelocity = Vector3.zero;
                }
                _rb.isKinematic = true;
            }

            if (FloatingCombatTextManager.Instance != null)
            {
                FloatingCombatTextManager.Instance.SpawnText(
                    transform.position + Vector3.up * 2.5f,
                    "Colossus Leap!",
                    new Color(0.9f, 0.5f, 0.1f));
            }

            // 1. Ascend into the air
            Vector3 startPos = transform.position;
            Vector3 elevatedPos = startPos + Vector3.up * airborneHeight;
            float ascendTime = 0.5f;
            float t = 0f;
            while (t < ascendTime)
            {
                t += Time.deltaTime;
                transform.position = Vector3.Lerp(startPos, elevatedPos, t / ascendTime);
                yield return null;
            }
            transform.position = elevatedPos;

            // 2. Create / show Tracking Shadow Decal on the ground
            EnsureTrackingDecal();
            if (trackingDecal != null)
            {
                trackingDecal.SetActive(true);
            }

            // 3. Tracking Phase (Shadow and Colossus follow the player from above)
            float trackTimer = 0f;
            float baseGroundY = SampleGroundY(startPos, startPos.y - _colliderBottomOffset);
            Vector3 targetGroundPos = new Vector3(startPos.x, baseGroundY, startPos.z);

            while (trackTimer < trackDuration)
            {
                trackTimer += Time.deltaTime;

                if (bossEnemy.PlayerTarget != null)
                {
                    Vector3 pPos = bossEnemy.PlayerTarget.position;
                    if (NightBrawlManager.IsInsideHouse(pPos))
                    {
                        pPos = NightBrawlManager.GetNearestOutdoorPosition(pPos, 2.5f);
                    }
                    float gY = SampleGroundY(pPos, baseGroundY);
                    targetGroundPos = new Vector3(pPos.x, gY, pPos.z);
                }

                // Position ground decal directly beneath Colossus
                if (trackingDecal != null)
                {
                    trackingDecal.transform.position = new Vector3(targetGroundPos.x, targetGroundPos.y + 0.05f, targetGroundPos.z);
                }

                // Move Colossus above target
                Vector3 newAirPos = targetGroundPos + Vector3.up * (airborneHeight + _colliderBottomOffset);
                transform.position = Vector3.MoveTowards(transform.position, newAirPos, 8f * Time.deltaTime);

                if (wasInterrupted)
                {
                    break;
                }

                yield return null;
            }

            // Hide ground decal
            if (trackingDecal != null)
            {
                trackingDecal.SetActive(false);
            }

            bossEnemy.OnHealthChanged -= HandleHitDuringFlight;

            // 4. Landing / Crash Slam
            Vector3 landPos = new Vector3(targetGroundPos.x, targetGroundPos.y + _colliderBottomOffset, targetGroundPos.z);
            if (wasInterrupted)
            {
                // Uncontrolled fall (interrupted)
                if (FloatingCombatTextManager.Instance != null)
                {
                    FloatingCombatTextManager.Instance.SpawnText(
                        transform.position + Vector3.up * 1.5f,
                        "Slam Interrupted!",
                        new Color(0.3f, 0.8f, 1f));
                }

                // Drop to the ground
                Vector3 crashPos = new Vector3(transform.position.x, SampleGroundY(transform.position, targetGroundPos.y) + _colliderBottomOffset, transform.position.z);
                transform.position = crashPos;
                if (_rb != null) _rb.position = crashPos;
                Physics.SyncTransforms();
                yield return new WaitForSeconds(1.0f); // Stun recovery
            }
            else
            {
                // Rapidly slam down to the ground
                float descendTime = 0.25f;
                Vector3 currentAir = transform.position;
                t = 0f;
                while (t < descendTime)
                {
                    t += Time.deltaTime;
                    transform.position = Vector3.Lerp(currentAir, landPos, t / descendTime);
                    yield return null;
                }
                transform.position = landPos;
                if (_rb != null) _rb.position = landPos;
                Physics.SyncTransforms();

                // AoE Slam Shockwave Damage & Knockback
                if (FloatingCombatTextManager.Instance != null)
                {
                    FloatingCombatTextManager.Instance.SpawnText(
                        transform.position + Vector3.up * 2f,
                        "EARTHQUAKE SLAM!",
                        new Color(1f, 0.2f, 0.2f));
                }

                if (bossEnemy.PlayerTarget != null && !NightBrawlManager.IsInsideHouse(bossEnemy.PlayerTarget.position))
                {
                    float dist = Vector3.Distance(transform.position, bossEnemy.PlayerTarget.position);
                    if (dist <= aoeRadius)
                    {
                        var playerDmg = bossEnemy.PlayerTarget.GetComponent<IDamageable>();
                        int scaledAoeDmg = Mathf.Max(1, Mathf.RoundToInt(aoeDamage * bossEnemy.DayDamageScale));
                        playerDmg?.TakeDamage(scaledAoeDmg, bossEnemy.PlayerTarget.position, (bossEnemy.PlayerTarget.position - transform.position).normalized);

                        var playerCtrl = bossEnemy.PlayerTarget.GetComponent<IPlayerContext>();
                        bool playerAlive = (playerDmg == null || !playerDmg.IsDead) && (playerCtrl == null || playerCtrl.Health > 0);
                        if (playerCtrl != null && playerAlive)
                        {
                            Vector3 kbDir = (bossEnemy.PlayerTarget.position - transform.position).normalized;
                            kbDir.y = 0.2f;
                            playerCtrl.ApplyKnockback(kbDir, 10f);
                        }
                    }
                }

                // 5. Fire 3 Rock Projectiles in a radial burst
                SpawnRockProjectiles();

                yield return new WaitForSeconds(0.6f);
            }

            if (_rb != null && (bossEnemy == null || !bossEnemy.IsDead))
            {
                _rb.isKinematic = _rbWasKinematicBeforeSlam;
            }
            if (bossEnemy != null)
            {
                bossEnemy.RequestStopMovement(preserveVerticalVelocity: false);
                bossEnemy.IsPerformingSkill = false;
            }

            isExecuting = false;
            _slamCoroutine = null;
            lastSlamTime = Time.time;
        }

        private void SpawnRockProjectiles()
        {
            Vector3 origin = transform.position + Vector3.up * 0.8f;
            float[] angles = { -35f, 0f, 35f };

            foreach (float angleOffset in angles)
            {
                Quaternion rot = Quaternion.Euler(0f, angleOffset, 0f);
                Vector3 dir = rot * transform.forward;
                dir.y = 0f;
                dir.Normalize();

                int scaledRockDmg = bossEnemy != null ? Mathf.Max(1, Mathf.RoundToInt(rockProjectileDamage * bossEnemy.DayDamageScale)) : rockProjectileDamage;
                CombatProjectile.Spawn(
                    gameObject,
                    origin,
                    dir,
                    scaledRockDmg,
                    12.5f,
                    new Color(0.75f, 0.45f, 0.20f) // Granite Earth Amber
                );
            }
        }

        private void HandleHitDuringFlight(int currentHp, int maxHp)
        {
            hitsDuringFlight++;
            if (hitsDuringFlight >= hitsToInterrupt)
            {
                wasInterrupted = true;
            }
        }

        private void EnsureTrackingDecal()
        {
            if (trackingDecal != null) return;

            trackingDecal = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            trackingDecal.name = "Decal_ColossusSlam_Tracking";
            trackingDecal.transform.localScale = new Vector3(aoeRadius * 2f, 0.02f, aoeRadius * 2f);

            var col = trackingDecal.GetComponent<Collider>();
            if (col != null) Destroy(col);

            var rend = trackingDecal.GetComponent<Renderer>();
            if (rend != null)
            {
                Shader s = ShaderFallbackResolver.ResolveUnlitShader();
                if (s != null)
                {
                    _trackingDecalMaterial = new Material(s);
                    _trackingDecalMaterial.color = new Color(0.9f, 0.1f, 0.1f, 0.4f);
                    rend.sharedMaterial = _trackingDecalMaterial;
                }
            }

            trackingDecal.SetActive(false);
        }

        private void OnDisable()
        {
            if (bossEnemy != null)
            {
                bossEnemy.OnActionInterrupted -= HandleBossActionInterrupted;
                bossEnemy.OnHealthChanged -= HandleHitDuringFlight;
            }

            if (isExecuting)
            {
                CancelActiveSlam(
                    restorePosition: bossEnemy != null && !bossEnemy.IsDead,
                    restoreKinematic: bossEnemy != null && !bossEnemy.IsDead);
            }
            if (trackingDecal != null)
            {
                trackingDecal.SetActive(false);
            }
        }

        private void OnDestroy()
        {
            if (bossEnemy != null)
            {
                bossEnemy.OnActionInterrupted -= HandleBossActionInterrupted;
                bossEnemy.OnHealthChanged -= HandleHitDuringFlight;
            }
            if (_trackingDecalMaterial != null)
            {
                RuntimeUnityHelpers.SafeDestroy(_trackingDecalMaterial);
                _trackingDecalMaterial = null;
            }
            if (trackingDecal != null)
            {
                Destroy(trackingDecal);
            }
        }
    }
}
