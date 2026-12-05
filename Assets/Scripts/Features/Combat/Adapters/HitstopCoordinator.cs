using System;
using UnityEngine;
using UnityEngine.AI;

namespace FeaturesCombat.Adapters
{
    /// <summary>
    /// Centralized Zero-GC Hitstop Coordinator.
    /// Manages non-allocating hit freeze frames across player and monster entities
    /// using a fixed-size ring/slot registry and coordinating Animator speed with NavMeshAgent stops.
    /// </summary>
    public class HitstopCoordinator : MonoBehaviour
    {
        private static HitstopCoordinator _instance;
        private static bool _isQuitting = false;
        public static bool HasInstance => _instance != null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _instance = null;
            _isQuitting = false;
        }

        public static HitstopCoordinator Instance
        {
            get
            {
                if (!Application.isPlaying) _isQuitting = false;
                if (_isQuitting) return null;

                if (_instance == null)
                {
                    _instance = FindFirstObjectByType<HitstopCoordinator>();
                    if (_instance == null && !_isQuitting)
                    {
                        var go = new GameObject("HitstopCoordinator");
                        _instance = go.AddComponent<HitstopCoordinator>();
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

        private struct HitstopEntry
        {
            public int InstanceId;
            public Animator TargetAnimator;
            public NavMeshAgent TargetAgent;
            public Rigidbody TargetRigidbody;
            public float RemainingTime;
            public float OriginalAnimatorSpeed;
            public float OriginalLinearDamping;
            public bool OriginalAgentStoppedState;
            public Vector3 PendingKnockbackImpulse;
            public bool HasPendingKnockback;
            public bool InUse;
        }

        private const int MAX_CONCURRENT_HITSTOPS = 64;
        private readonly HitstopEntry[] _registry = new HitstopEntry[MAX_CONCURRENT_HITSTOPS];
        private int _activeCount = 0;

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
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

        /// <summary>
        /// Registers dual hitstop: momentarily freezes the attacker's weapon swing (0.045s)
        /// and the victim (0.08s) to produce high-impact, crunchy combat game feel.
        /// </summary>
        public void RegisterDualHitstop(GameObject attacker, GameObject victim, float attackerDuration = 0.045f, float victimDuration = 0.08f)
        {
            if (attacker != null)
            {
                RegisterHitstop(attacker, attackerDuration, 0.0f);
            }
            if (victim != null)
            {
                RegisterHitstop(victim, victimDuration, 0.0f);
            }
        }

        /// <summary>
        /// Registers or refreshes a hitstop freeze for the target entity without allocating heap memory.
        /// </summary>
        public void RegisterHitstop(GameObject target, float durationSec, float freezeSpeedScale = 0.0f)
        {
            if (target == null || durationSec <= 0.001f) return;

            int targetId = target.GetInstanceID();

            // 1. Check if entity is already registered in active slots (prevents origSpeed overwrite race condition)
            for (int i = 0; i < MAX_CONCURRENT_HITSTOPS; i++)
            {
                if (_registry[i].InUse && _registry[i].InstanceId == targetId)
                {
                    // Extend duration to the maximum remaining without overwriting original speed
                    if (durationSec > _registry[i].RemainingTime)
                    {
                        _registry[i].RemainingTime = durationSec;
                    }
                    return;
                }
            }

            // 2. Allocate into an available slot
            for (int i = 0; i < MAX_CONCURRENT_HITSTOPS; i++)
            {
                if (!_registry[i].InUse)
                {
                    var anim = target.GetComponentInChildren<Animator>();
                    var agent = target.GetComponent<NavMeshAgent>();
                    var rb = target.GetComponent<Rigidbody>();

                    float origSpeed = (anim != null && anim.speed > 0.01f) ? anim.speed : 1.0f;
                    float origDamping = (rb != null) ? rb.linearDamping : 0f;
                    bool origAgentStopped = (agent != null && agent.isOnNavMesh) ? agent.isStopped : false;

                    if (anim != null)
                    {
                        anim.speed = freezeSpeedScale;
                    }

                    if (agent != null && agent.isOnNavMesh)
                    {
                        agent.isStopped = true;
                        agent.updatePosition = false;
                    }

                    if (rb != null)
                    {
                        rb.linearDamping = 12f; // Increased friction to arrest sliding during hit freeze
                    }

                    _registry[i] = new HitstopEntry
                    {
                        InstanceId = targetId,
                        TargetAnimator = anim,
                        TargetAgent = agent,
                        TargetRigidbody = rb,
                        RemainingTime = durationSec,
                        OriginalAnimatorSpeed = origSpeed,
                        OriginalLinearDamping = origDamping,
                        OriginalAgentStoppedState = origAgentStopped,
                        InUse = true
                    };

                    _activeCount++;
                    break;
                }
            }
        }

        /// <summary>
        /// Returns true while the target entity is currently frozen in hitstop. Zero-GC.
        /// </summary>
        public bool IsEntityInHitstop(GameObject target)
        {
            if (target == null || _activeCount == 0) return false;
            int targetId = target.GetInstanceID();
            for (int i = 0; i < MAX_CONCURRENT_HITSTOPS; i++)
            {
                if (_registry[i].InUse && _registry[i].InstanceId == targetId)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Queues knockback impulse to fire immediately after hitstop ends (avoiding linearDamping = 12f absorption),
        /// or applies immediately if the target is not currently frozen. Returns true if deferred. Zero-GC.
        /// </summary>
        public bool QueueKnockbackOrApply(GameObject target, Vector3 impulse)
        {
            if (target == null || impulse.sqrMagnitude <= 0.0001f) return false;
            int targetId = target.GetInstanceID();

            if (_activeCount > 0)
            {
                for (int i = 0; i < MAX_CONCURRENT_HITSTOPS; i++)
                {
                    if (_registry[i].InUse && _registry[i].InstanceId == targetId)
                    {
                        _registry[i].PendingKnockbackImpulse += impulse;
                        _registry[i].HasPendingKnockback = true;
                        return true;
                    }
                }
            }

            var rb = target.GetComponent<Rigidbody>() ?? target.GetComponentInParent<Rigidbody>();
            if (rb != null && !rb.isKinematic)
            {
                rb.AddForce(impulse, ForceMode.Impulse);
            }
            return false;
        }

        private void Update()
        {
            if (Time.timeScale <= 0f || FarmBeware.Core.Runtime.UIModalHelper.HasActivePauseLock) return;
            if (_activeCount == 0) return;

            float dt = Time.unscaledDeltaTime;

            for (int i = 0; i < MAX_CONCURRENT_HITSTOPS; i++)
            {
                if (!_registry[i].InUse) continue;

                _registry[i].RemainingTime -= dt;

                if (_registry[i].RemainingTime <= 0f)
                {
                    RestoreSlot(i);
                }
            }
        }

        private void RestoreSlot(int index, bool restoreComponents = true, bool applyPendingKnockback = true)
        {
            ref HitstopEntry entry = ref _registry[index];

            if (restoreComponents)
            {
                // Restore Animator only if active
                if (entry.TargetAnimator != null && entry.TargetAnimator.gameObject.activeInHierarchy)
                {
                    entry.TargetAnimator.speed = entry.OriginalAnimatorSpeed > 0.01f ? entry.OriginalAnimatorSpeed : 1.0f;
                }

                // Restore Rigidbody damping and release any deferred knockback impulse
                if (entry.TargetRigidbody != null)
                {
                    entry.TargetRigidbody.linearDamping = entry.OriginalLinearDamping;
                    if (applyPendingKnockback && entry.HasPendingKnockback && !entry.TargetRigidbody.isKinematic)
                    {
                        entry.TargetRigidbody.AddForce(entry.PendingKnockbackImpulse, ForceMode.Impulse);
                    }
                }

                // Safe Warp & Restore NavMeshAgent
                if (entry.TargetAgent != null && entry.TargetAgent.isOnNavMesh)
                {
                    Vector3 currentPos = entry.TargetAgent.transform.position;
                    if (NavMesh.SamplePosition(currentPos, out NavMeshHit hit, 0.85f, NavMesh.AllAreas))
                    {
                        entry.TargetAgent.Warp(hit.position);
                    }
                    entry.TargetAgent.updatePosition = true;
                    entry.TargetAgent.isStopped = entry.OriginalAgentStoppedState;
                }
            }

            // Zero out slot references to prevent dangling pointers in object pool
            entry.InUse = false;
            entry.InstanceId = 0;
            entry.TargetAnimator = null;
            entry.TargetAgent = null;
            entry.TargetRigidbody = null;
            entry.RemainingTime = 0f;
            entry.PendingKnockbackImpulse = Vector3.zero;
            entry.HasPendingKnockback = false;

            _activeCount--;
            if (_activeCount < 0) _activeCount = 0;
        }

        /// <summary>
        /// Explicitly unregisters an entity if it dies or is returned to an object pool.
        /// If restoreState is true, original component values are applied; otherwise references are silently wiped.
        /// Zero-GC allocation guaranteed.
        /// </summary>
        public void Unregister(GameObject target, bool restoreState = false, bool applyPendingKnockback = true)
        {
            if (target == null || _activeCount == 0) return;
            int targetId = target.GetInstanceID();

            for (int i = 0; i < MAX_CONCURRENT_HITSTOPS; i++)
            {
                if (_registry[i].InUse && _registry[i].InstanceId == targetId)
                {
                    RestoreSlot(i, restoreState, applyPendingKnockback);
                    break;
                }
            }
        }
    }
}
