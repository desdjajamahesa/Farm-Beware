using System;
using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using FarmBeware.Core.Runtime;
using FeaturesCombat.Core.PureLogic;

namespace FeaturesCombat
{
    /// <summary>
    /// Base controller for all enemy types in Farm-Beware.
    /// Thin MonoBehaviour adapter coordinating physics intents, NavMesh pathing, animator/telegraphs,
    /// pooling, and IDamageable contract over EnemyHealthAndPoiseController + EnemyArchetypeCatalog.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(Collider))]
    public partial class EnemyBase : MonoBehaviour, IDamageable
    {
        public enum EnemyActionState
        {
            Locomotion,
            ExecutingSkill,
            RetreatingAndHealing,
            Burrowed,
            RootGuarded,
            Dead
        }

        public static event Action<EnemyBase> OnAnyEnemyDied;

        private const float MeleeEngageEdgeMargin = 0.20f;
        private const float MeleeTelegraphMargin = 0.55f;
        private const float MeleePointBlankMargin = 0.25f;

        private static PhysicsMaterial _sharedFrictionlessMaterial;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void ResetStaticState()
        {
            OnAnyEnemyDied = null;
            _sharedFrictionlessMaterial = null;
        }
        public event Action<int, int> OnHealthChanged;
        public event Action OnActionInterrupted;

        [Header("Enemy Identity")]
        public EnemyType enemyType = EnemyType.TuberMaw;
        [SerializeField] private FeaturesCombat.Data.EnemyData enemyData;
        public FeaturesCombat.Data.EnemyData EnemyData => enemyData;
        public string displayName = "Tuber Maw";
        public bool isBoss = false;
        public bool isSummonedMinion = false;

        public void SetEnemyData(FeaturesCombat.Data.EnemyData data)
        {
            enemyData = data;
            if (enemyData != null)
            {
                enemyType = enemyData.enemyType;
                InitializeStatsByType();
                InitializePoise();
            }
        }

        [Header("Stats")]
        public int maxHealth = 100;
        public int currentHealth;
        public int armor = 20;
        public float moveSpeed = 3f;
        public int contactDamage = 15;
        public float attackRate = 0.4f;
        public float attackRange = 1.5f;
        public float aggroRange = 6f;
        [Range(0f, 1f)] public float knockbackResistance = 0.2f;

        [Header("Drop Loot Table")]
        public ItemData dropMaterial;
        public int minDropCount = 1;
        public int maxDropCount = 3;
        [Range(0f, 1f)] public float dropChance = 0.5f;
        public int minGold = 200;
        public int maxGold = 500;
        [Range(0f, 1f)] public float goldChance = 0.5f;

        [Header("V0.4 Modifiers")]
        public bool IsEliteSurge { get; private set; }
        public int BossCoreDropCount { get; private set; } = 1;
        public int CurrentPhase => _combatController.CurrentPhase;

        public void SetBossCoreDropCount(int count)
        {
            BossCoreDropCount = Mathf.Max(1, count);
            _combatController.SyncTimersAndFlags(skillCooldownTimer, lastAttackTime, lastRetreatHealTime, IsEliteSurge, BossCoreDropCount, _dayDamageScale);
        }

        /// <summary>
        /// Promotes a non-boss enemy into an Elite Surge variant (1.8x Max HP, 2x Loot/Gold, MPB magenta tint).
        /// Never touches renderer.material (MaterialPropertyBlock only).
        /// </summary>
        public void ApplyEliteSurgeModifier()
        {
            SyncControllerFromFields();
            if (!_combatController.TryApplyEliteSurge(isBoss)) return;
            SyncFieldsFromController();
            OnHealthChanged?.Invoke(currentHealth, maxHealth);
            SetRendererColor(new Color(0.95f, 0.35f, 1.0f));
        }

        public bool IsDead => currentHealth <= 0;
        public bool IsPerformingSkill { get => isPerformingSkill; set => isPerformingSkill = value; }
        public bool IsBurrowed => isBurrowed;
        public bool IsRetreatingAndHealing => isRetreatingAndHealing;

        public EnemyActionState CurrentActionState
        {
            get
            {
                if (IsDead) return EnemyActionState.Dead;
                if (isBurrowed) return EnemyActionState.Burrowed;
                if (isRootGuarded) return EnemyActionState.RootGuarded;
                if (isRetreatingAndHealing) return EnemyActionState.RetreatingAndHealing;
                if (isPerformingSkill) return EnemyActionState.ExecutingSkill;
                return EnemyActionState.Locomotion;
            }
        }

        public Transform PlayerTarget => playerTarget;
        public bool IsUnstaggerable { get; set; } = false;
        public bool IsRootGuarded => isRootGuarded;
        public bool IsTrackingLocked { get; private set; }
        public Vector3 LockedStrikeDirection { get; private set; } = Vector3.forward;
        public float CurrentWindupProgress { get; private set; }
        public bool IsInRecoveryPunishWindow { get; private set; }

        private bool _wasStaggerTinted = false;
        private bool _pendingSpecEffectDamage = false;
        private bool _killedBySpecEffect = false;
        protected float _dayDamageScale = 1.0f;
        public float DayDamageScale => _dayDamageScale;
        private Transform playerTarget;

        public void MarkNextHitAsSpecEffect() => _pendingSpecEffectDamage = true;

        private Rigidbody rb;
        private Collider _cachedCollider;
        private Renderer meshRenderer;
        private Color originalColor;
        private MaterialPropertyBlock mpb;

        private enum EnemyPhysicsIntentMode
        {
            None,
            MoveHorizontal,
            StopHorizontal,
            StopAll
        }

        private EnemyPhysicsIntentMode _physicsIntentMode = EnemyPhysicsIntentMode.None;
        private Vector3 _desiredHorizontalVelocity = Vector3.zero;
        private float _desiredMoveAcceleration = 16f;
        private bool _applyHorizontalVelocityInstant = false;
        private Vector3 _pendingImpulse = Vector3.zero;
        private bool _hasPendingImpulse = false;
        private float _knockbackLocomotionSuppressTimer = 0f;

        private readonly EnemyHealthAndPoiseController _combatController = new EnemyHealthAndPoiseController();

        private CachedServiceRef<ICutsceneService> _cutsceneRef;
        private CachedServiceRef<IPlayerLocomotionService> _playerLocomotionRef;
        private CachedServiceRef<ITimeService> _timeServiceRef;
        private CachedServiceRef<IFloatingTextService> _floatingTextRef;
        private CachedServiceRef<IDailyEconomyService> _dailyEconomyRef;
        private CachedServiceRef<NightBrawlManager> _nightBrawlRef;
        private CachedServiceRef<FeaturesCombat.Adapters.HitstopCoordinator> _hitstopRef;
        private CachedServiceRef<FeaturesCombat.Adapters.CombatHitVfxEngine> _hitVfxRef;
        private CachedServiceRef<EnemyObjectPool> _poolRef;
        private CachedServiceRef<FeaturesCombat.UI.EnemyHealthBarManager> _enemyHpBarRef;
        private CachedServiceRef<FeaturesCombat.UI.BossHealthBarManager> _bossHpBarRef;
        private CachedServiceRef<ItemDatabase> _itemDbRef;

        private Transform _cachedPlayerTargetTransform;
        private Collider _cachedPlayerCollider;
        private IDamageable _cachedPlayerDamageable;
        private ColossusAirborneAbility _cachedAirborneAbility;

        public void RequestStopMovement(bool preserveVerticalVelocity = false)
        {
            _desiredHorizontalVelocity = Vector3.zero;
            _applyHorizontalVelocityInstant = false;
            _physicsIntentMode = preserveVerticalVelocity ? EnemyPhysicsIntentMode.StopHorizontal : EnemyPhysicsIntentMode.StopAll;
        }

        public void RequestHorizontalVelocity(Vector3 targetHorizontalVelocity, float acceleration, bool instant = false)
        {
            _desiredHorizontalVelocity = new Vector3(targetHorizontalVelocity.x, 0f, targetHorizontalVelocity.z);
            _desiredMoveAcceleration = acceleration;
            _applyHorizontalVelocityInstant = instant;
            _physicsIntentMode = EnemyPhysicsIntentMode.MoveHorizontal;
        }

        public void RequestImpulse(Vector3 impulse, float suppressLocomotionDuration = 0.15f)
        {
            if (impulse.sqrMagnitude <= 0.0001f) return;
            _pendingImpulse += impulse;
            _hasPendingImpulse = true;
            _knockbackLocomotionSuppressTimer = Mathf.Max(_knockbackLocomotionSuppressTimer, suppressLocomotionDuration);
        }

        private void ClearPhysicsIntents()
        {
            _physicsIntentMode = EnemyPhysicsIntentMode.None;
            _desiredHorizontalVelocity = Vector3.zero;
            _desiredMoveAcceleration = 16f;
            _applyHorizontalVelocityInstant = false;
            _pendingImpulse = Vector3.zero;
            _hasPendingImpulse = false;
            _knockbackLocomotionSuppressTimer = 0f;
        }

        private void SetLinearVelocity(Vector3 velocity)
        {
            if (rb != null && !rb.isKinematic) rb.linearVelocity = velocity;
        }

        private void SetAngularVelocity(Vector3 velocity)
        {
            if (rb != null && !rb.isKinematic) rb.angularVelocity = velocity;
        }

        private float GetLinearVelocityY() => (rb != null && !rb.isKinematic) ? rb.linearVelocity.y : 0f;

        private float _nextPlayerSearchTime = 0f;
        private float _nextHouseEjectTime = 0f;
        private bool _pendingHouseEject = false;
        private Vector3 _pendingHouseEjectPos;
        private const float PlayerSearchCooldownSeconds = 0.5f;
        private const float HouseEjectCooldownSeconds = 0.25f;

        private bool _isFallbackAirborne;
        private bool _rbWasKinematicBeforeAirborne;
        private Vector3 _fallbackAirborneGroundPos;
        private Vector3 _burrowStartScale;
        private bool _hasBurrowStartScale;
        private static readonly WaitForSeconds KernelShotIntervalWait = new WaitForSeconds(0.14f);

        private bool IsLocomotionSuppressed()
        {
            FeaturesCombat.Adapters.HitstopCoordinator hitstop = ResolveHitstop(requireActiveInstance: true);
            return _knockbackLocomotionSuppressTimer > 0f ||
                (airborneHazard != null && airborneHazard.IsHazardActive) ||
                (hitstop != null && hitstop.IsEntityInHitstop(gameObject));
        }

        private void ResetStuckDetector()
        {
            lastUnstuckPosition = transform.position;
            _unstuckSampleTimer = 0f;
            stuckDuration = 0f;
            unstuckEvasionVector = Vector3.zero;
        }

        private void CleanupBurrowState(bool restoreGroundOffset)
        {
            if (!isBurrowed) return;
            Collider myCol = ResolveMyCollider();
            float prevMinY = myCol != null ? myCol.bounds.min.y : transform.position.y;
            transform.localScale = _hasBurrowStartScale ? _burrowStartScale : EnemyArchetypeCatalog.GetDefaultScale(enemyType);
            Physics.SyncTransforms();
            if (restoreGroundOffset && myCol != null)
            {
                float liftY = prevMinY - myCol.bounds.min.y;
                if (liftY > 0.001f)
                {
                    transform.position += Vector3.up * liftY;
                    if (rb != null) rb.position = transform.position;
                    Physics.SyncTransforms();
                }
            }
            _hasBurrowStartScale = false;
            isBurrowed = false;
        }

        private void CleanupRootGuardState()
        {
            if (!isRootGuarded) return;
            armor = originalArmor;
            isRootGuarded = false;
            SyncControllerFromFields();
        }

        private void CleanupFallbackAirborneState(bool restorePosition, bool restoreKinematic)
        {
            if (!_isFallbackAirborne) return;
            _isFallbackAirborne = false;
            if (restorePosition)
            {
                transform.position = _fallbackAirborneGroundPos;
                if (rb != null) rb.position = _fallbackAirborneGroundPos;
                Physics.SyncTransforms();
            }
            if (restoreKinematic && rb != null && !IsDead)
            {
                rb.isKinematic = _rbWasKinematicBeforeAirborne;
                if (!rb.isKinematic)
                {
                    SetLinearVelocity(Vector3.zero);
                    SetAngularVelocity(Vector3.zero);
                }
            }
        }

        private void CleanupInterruptedSkillState(bool restorePosition, bool restoreKinematic)
        {
            CleanupBurrowState(restoreGroundOffset: restorePosition);
            CleanupRootGuardState();
            CleanupFallbackAirborneState(restorePosition, restoreKinematic);
        }

        private void FixedUpdate()
        {
            if (rb == null || rb.isKinematic)
            {
                _pendingImpulse = Vector3.zero;
                _hasPendingImpulse = false;
                _pendingHouseEject = false;
                return;
            }

            if (_pendingHouseEject)
            {
                _pendingHouseEject = false;
                rb.MovePosition(_pendingHouseEjectPos);
                SetLinearVelocity(Vector3.zero);
                SetAngularVelocity(Vector3.zero);
            }

            if (_knockbackLocomotionSuppressTimer > 0f)
            {
                _knockbackLocomotionSuppressTimer = Mathf.Max(0f, _knockbackLocomotionSuppressTimer - Time.fixedDeltaTime);
            }

            if (_hasPendingImpulse)
            {
                rb.AddForce(_pendingImpulse, ForceMode.Impulse);
                _pendingImpulse = Vector3.zero;
                _hasPendingImpulse = false;
            }

            if (IsDead)
            {
                ClearPhysicsIntents();
                return;
            }

            bool suppressLocomotion = IsLocomotionSuppressed();

            if (_physicsIntentMode == EnemyPhysicsIntentMode.StopAll)
            {
                SetLinearVelocity(Vector3.zero);
                SetAngularVelocity(Vector3.zero);
                _physicsIntentMode = EnemyPhysicsIntentMode.None;
            }
            else if (_physicsIntentMode == EnemyPhysicsIntentMode.StopHorizontal)
            {
                SetLinearVelocity(new Vector3(0f, GetLinearVelocityY(), 0f));
                _physicsIntentMode = EnemyPhysicsIntentMode.None;
            }
            else if (_physicsIntentMode == EnemyPhysicsIntentMode.MoveHorizontal)
            {
                if (!suppressLocomotion)
                {
                    Vector3 nextHoriz;
                    if (_applyHorizontalVelocityInstant || _desiredMoveAcceleration <= 0f)
                    {
                        nextHoriz = _desiredHorizontalVelocity;
                    }
                    else
                    {
                        Vector3 currentHoriz = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);
                        nextHoriz = Vector3.MoveTowards(currentHoriz, _desiredHorizontalVelocity, _desiredMoveAcceleration * Time.fixedDeltaTime);
                    }
                    SetLinearVelocity(new Vector3(nextHoriz.x, GetLinearVelocityY(), nextHoriz.z));
                }
                _physicsIntentMode = EnemyPhysicsIntentMode.None;
            }
        }

        private float lastAttackTime = 0f;
        private float skillCooldownTimer = 0f;
        private bool isPerformingSkill = false;
        private bool isBurrowed = false;
        private bool isRootGuarded = false;
        private int originalArmor;

        public PoiseTracker PoiseTracker => _combatController.Poise;
        private FeaturesCombat.Adapters.HitFeedbackRenderer hitFeedback;
        private FeaturesCombat.Core.Physics.AirborneHazardEntity airborneHazard;

        private void ResolvePoiseParameters(out float maxP, out float regenR, out float regenD, out bool hasSA)
        {
            EnemyCombatProfile profile = EnemyCombatProfile.GetProfile(enemyType);
            maxP = enemyData != null ? enemyData.maxPoise : profile.MaxPoise;
            regenR = enemyData != null ? enemyData.poiseRegenRate : profile.PoiseRegenRate;
            regenD = enemyData != null ? enemyData.poiseRegenDelay : profile.PoiseRegenDelay;
            hasSA = enemyData != null ? enemyData.hasSuperArmor : profile.InnateSuperArmor;
        }

        public void InitializePoise()
        {
            ResolvePoiseParameters(out float maxP, out float regenR, out float regenD, out bool hasSA);
            _combatController.InitializePoise(maxP, regenR, regenD, hasSA);
        }

        [Header("Low HP Retreat & Heal Mechanic")]
        [Tooltip("Jarak aman mundur saat HP sekarat sebelum berhenti untuk memulihkan diri.")]
        [SerializeField] private float retreatSafeDistance = 7.0f;
        [Tooltip("Batas durasi maksimal mundur sebelum memaksakan heal (mencegah kabur tanpa henti).")]
        [SerializeField] private float maxRetreatDuration = 1.8f;
        [Tooltip("Cooldown antar eksekusi retreat & heal.")]
        [SerializeField] private float retreatHealCooldown = 15f;
        [Tooltip("Jumlah target current health yang dipulihkan saat heal (default: 50).")]
        [SerializeField] private int retreatHealTargetHealth = 50;
        private bool isRetreatingAndHealing = false;
        private float lastRetreatHealTime = -99f;

        [Header("NavMesh & Obstacle Avoidance")]
        [SerializeField] private float repathInterval = 0.25f;
        [SerializeField] private float cornerReachThreshold = 0.8f;
        [SerializeField] private float obstacleAvoidanceDistance = 1.35f;
        [SerializeField] private float whiskerAngle = 35f;

        private NavMeshPath navMeshPath;
        private readonly Vector3[] _pathCornersBuffer = new Vector3[16];
        private int _pathCornerCount = 0;
        private static readonly RaycastHit[] _beamHitsBuffer = new RaycastHit[16];
        private int currentPathIndex = 1;
        private float nextRepathTime = 0f;
        private bool hasValidNavPath = false;
        private Vector3 smoothedAvoidanceDir = Vector3.forward;
        private Vector3 lastUnstuckPosition;
        private float _unstuckSampleTimer = 0f;
        private float stuckDuration = 0f;
        private Vector3 unstuckEvasionVector = Vector3.zero;
        private const float StuckSampleInterval = 0.25f;

        [Header("Tactical AI & Pack Dynamics")]
        private MonsterTacticalEvaluator tacticalEvaluator;
        public MonsterTacticalEvaluator TacticalEvaluator => tacticalEvaluator;
        private MonsterTacticalState currentTacticalState = MonsterTacticalState.IdlePatrol;
        public MonsterTacticalState CurrentTacticalState => currentTacticalState;
        private float moraleSurgeTimer = 0f;
        private float moraleSurgeSpeedMult = 1.0f;
        private Vector3 spawnAnchorPosition;
        private float nextAmbientWanderTime = 0f;
        private Vector3 currentAmbientWanderTarget;

        [Header("Telegraph & Attack Visuals")]
        private CombatTelegraphDecal combatTelegraph;
        private LineRenderer laserSightLine;
        private static Material _sharedLaserSightMaterial;

        private void Awake()
        {
            rb = GetComponent<Rigidbody>();
            _cachedCollider = GetComponent<Collider>();
            _cachedAirborneAbility = GetComponent<ColossusAirborneAbility>();
            if (_cachedCollider != null && _cachedCollider.sharedMaterial == null)
            {
                if (_sharedFrictionlessMaterial == null)
                {
                    _sharedFrictionlessMaterial = new PhysicsMaterial("EnemyFrictionless")
                    {
                        dynamicFriction = 0f,
                        staticFriction = 0f,
                        frictionCombine = PhysicsMaterialCombine.Minimum,
                        bounciness = 0f,
                        bounceCombine = PhysicsMaterialCombine.Minimum
                    };
                }
                _cachedCollider.sharedMaterial = _sharedFrictionlessMaterial;
            }
            if (rb != null)
            {
                rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
            }

            meshRenderer = GetComponentInChildren<Renderer>();
            mpb = new MaterialPropertyBlock();
            if (meshRenderer != null && meshRenderer.sharedMaterial != null)
            {
                originalColor = meshRenderer.sharedMaterial.HasProperty("_BaseColor")
                    ? meshRenderer.sharedMaterial.GetColor("_BaseColor")
                    : meshRenderer.sharedMaterial.color;
            }

            originalArmor = armor;
            InitializeStatsByType();
            InitializePoise();
            currentHealth = maxHealth;
            SyncControllerFromFields();

            hitFeedback = GetComponent<FeaturesCombat.Adapters.HitFeedbackRenderer>();
            if (hitFeedback == null) hitFeedback = gameObject.AddComponent<FeaturesCombat.Adapters.HitFeedbackRenderer>();
            airborneHazard = GetComponent<FeaturesCombat.Core.Physics.AirborneHazardEntity>();
            if (airborneHazard == null) airborneHazard = gameObject.AddComponent<FeaturesCombat.Core.Physics.AirborneHazardEntity>();

            tacticalEvaluator = new MonsterTacticalEvaluator();
            spawnAnchorPosition = transform.position;
            currentAmbientWanderTarget = transform.position;
            navMeshPath = new NavMeshPath();
            nextRepathTime = 0f;
        }

        private void Start()
        {
            FindPlayerTarget();
            EnsureTelegraphElements();
        }

        private void OnEnable()
        {
            ClearPhysicsIntents();
            if (rb == null) rb = GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.position = transform.position;
                rb.rotation = transform.rotation;
                SetLinearVelocity(Vector3.zero);
                SetAngularVelocity(Vector3.zero);
            }
            Physics.SyncTransforms();

            spawnAnchorPosition = transform.position;
            currentAmbientWanderTarget = transform.position;
            lastUnstuckPosition = transform.position;
            _unstuckSampleTimer = 0f;
            stuckDuration = 0f;
            unstuckEvasionVector = Vector3.zero;
            moraleSurgeTimer = 0f;
            moraleSurgeSpeedMult = 1.0f;
            OnAnyEnemyDied -= HandlePackMemberDied;
            OnAnyEnemyDied += HandlePackMemberDied;
        }

        private void OnDisable()
        {
            ClearPhysicsIntents();
            OnAnyEnemyDied -= HandlePackMemberDied;
            CleanupInterruptedSkillState(restorePosition: !IsDead, restoreKinematic: !IsDead);
            ResetStuckDetector();
            isPerformingSkill = false;
            IsTrackingLocked = false;
            CurrentWindupProgress = 0f;
            IsInRecoveryPunishWindow = false;
            _wasStaggerTinted = false;
            if (meshRenderer != null) SetRendererColor(originalColor);
            if (combatTelegraph != null) combatTelegraph.Hide();
            if (laserSightLine != null) laserSightLine.enabled = false;
            isRetreatingAndHealing = false;
            moraleSurgeTimer = 0f;
            moraleSurgeSpeedMult = 1.0f;

            FeaturesCombat.Adapters.HitstopCoordinator hitstop = ResolveHitstop(requireActiveInstance: true);
            if (hitstop != null) hitstop.Unregister(gameObject, false);

            ReleaseAllEntityTokens();

            if (airborneHazard != null) airborneHazard.DeactivateHazard();
            ClearCachedServices();
        }

        private void OnDestroy()
        {
            OnAnyEnemyDied -= HandlePackMemberDied;
            var enemyHpBar = ResolveEnemyHealthBarManager();
            if (enemyHpBar != null) enemyHpBar.HandleEnemyDied(this);
            if (isBoss)
            {
                var bossHpBar = ResolveBossHealthBarManager();
                if (bossHpBar != null) bossHpBar.HandleEnemyDied(this);
            }
            ClearCachedServices();
        }

        private void ClearCachedServices()
        {
            _cutsceneRef.Clear();
            _playerLocomotionRef.Clear();
            _timeServiceRef.Clear();
            _floatingTextRef.Clear();
            _dailyEconomyRef.Clear();
            _nightBrawlRef.Clear();
            _hitstopRef.Clear();
            _hitVfxRef.Clear();
            _poolRef.Clear();
            _enemyHpBarRef.Clear();
            _bossHpBarRef.Clear();
            _itemDbRef.Clear();
            _cachedPlayerTargetTransform = null;
            _cachedPlayerCollider = null;
            _cachedPlayerDamageable = null;
        }

        private void SyncControllerFromFields()
        {
            _combatController.ConfigureRuntimeStats(maxHealth, currentHealth, armor, originalArmor);
            _combatController.SyncTimersAndFlags(skillCooldownTimer, lastAttackTime, lastRetreatHealTime, IsEliteSurge, BossCoreDropCount, _dayDamageScale);
        }

        private void SyncFieldsFromController()
        {
            maxHealth = _combatController.MaxHealth;
            currentHealth = _combatController.CurrentHealth;
            armor = _combatController.Armor;
            originalArmor = _combatController.OriginalArmor;
            IsEliteSurge = _combatController.IsEliteSurge;
            BossCoreDropCount = _combatController.BossCoreDropCount;
            skillCooldownTimer = _combatController.SkillCooldownTimer;
            lastAttackTime = _combatController.LastAttackTime;
            lastRetreatHealTime = _combatController.LastRetreatHealTime;
            _dayDamageScale = _combatController.DayDamageScale;
        }

        private NightBrawlManager ResolveNightBrawlManager() =>
            _nightBrawlRef.ResolveOrFallback(() => NightBrawlManager.Instance);

        private AttackTokenDispatcher ResolveTokenDispatcher()
        {
            NightBrawlManager brawl = ResolveNightBrawlManager();
            return brawl != null ? brawl.TokenDispatcher : null;
        }

        private void ReleaseEntityToken(bool isRanged)
        {
            AttackTokenDispatcher dispatcher = ResolveTokenDispatcher();
            if (dispatcher != null) dispatcher.ReleaseToken(gameObject.GetInstanceID(), isRanged);
        }

        private void ReleaseAllEntityTokens()
        {
            AttackTokenDispatcher dispatcher = ResolveTokenDispatcher();
            if (dispatcher != null) dispatcher.ReleaseAllForEntity(gameObject.GetInstanceID());
        }

        private FeaturesCombat.Adapters.HitstopCoordinator ResolveHitstop(bool requireActiveInstance = false)
        {
            return _hitstopRef.ResolveOrFallback(() =>
            {
                if (requireActiveInstance && !FeaturesCombat.Adapters.HitstopCoordinator.HasInstance) return null;
                return FeaturesCombat.Adapters.HitstopCoordinator.Instance;
            });
        }

        private FeaturesCombat.Adapters.CombatHitVfxEngine ResolveHitVfx() =>
            _hitVfxRef.ResolveOrFallback(() => FeaturesCombat.Adapters.CombatHitVfxEngine.Instance);

        private EnemyObjectPool ResolveEnemyPool() =>
            _poolRef.ResolveOrFallback(() => EnemyObjectPool.Instance);

        private FeaturesCombat.UI.EnemyHealthBarManager ResolveEnemyHealthBarManager() =>
            _enemyHpBarRef.ResolveOrFallback(() => FeaturesCombat.UI.EnemyHealthBarManager.Instance);

        private FeaturesCombat.UI.BossHealthBarManager ResolveBossHealthBarManager() =>
            _bossHpBarRef.ResolveOrFallback(() => FeaturesCombat.UI.BossHealthBarManager.Instance);

        private ItemDatabase ResolveItemDatabase() =>
            _itemDbRef.ResolveOrFallback(() => ItemDatabase.Instance);

        private void SpawnFloatingText(Vector3 position, string message, Color color)
        {
            if (_floatingTextRef.TryResolve(out IFloatingTextService svc))
            {
                svc.SpawnText(position, message, color);
            }
        }

        private bool ResolveIsNightActive()
        {
            if (_timeServiceRef.TryResolve(out ITimeService timeService) && timeService.IsNight) return true;
            NightBrawlManager brawl = ResolveNightBrawlManager();
            return brawl != null && brawl.IsNightBrawlActive;
        }

        private Collider ResolveMyCollider()
        {
            if (_cachedCollider == null) _cachedCollider = GetComponent<Collider>();
            return _cachedCollider;
        }

        private Collider ResolvePlayerCollider()
        {
            if (playerTarget == null) return null;
            if (_cachedPlayerTargetTransform != playerTarget)
            {
                _cachedPlayerTargetTransform = playerTarget;
                _cachedPlayerCollider = null;
                _cachedPlayerDamageable = null;
            }
            if (_cachedPlayerCollider == null)
            {
                _cachedPlayerCollider = playerTarget.GetComponent<Collider>();
                if (_cachedPlayerCollider == null) _cachedPlayerCollider = playerTarget.GetComponentInChildren<Collider>();
            }
            return _cachedPlayerCollider;
        }

        private IDamageable ResolvePlayerDamageable()
        {
            if (playerTarget == null) return null;
            if (_cachedPlayerTargetTransform != playerTarget)
            {
                _cachedPlayerTargetTransform = playerTarget;
                _cachedPlayerCollider = null;
                _cachedPlayerDamageable = null;
            }
            if (_cachedPlayerDamageable == null)
            {
                _cachedPlayerDamageable = playerTarget.GetComponent<IDamageable>();
                if (_cachedPlayerDamageable == null) _cachedPlayerDamageable = playerTarget.GetComponentInParent<IDamageable>();
            }
            return _cachedPlayerDamageable;
        }

        private float ResolveMeleeTouchDistance()
        {
            if (playerTarget == null) return 0f;
            Collider myCol = ResolveMyCollider();
            Collider playerCol = ResolvePlayerCollider();
            if (myCol == null || playerCol == null) return 0f;

            Vector3 flatToPlayer = playerCol.bounds.center - myCol.bounds.center;
            flatToPlayer.y = 0f;
            Vector3 flatDir = flatToPlayer.sqrMagnitude > 0.0001f ? flatToPlayer.normalized : transform.forward;
            flatDir.y = 0f;
            if (flatDir.sqrMagnitude > 0.0001f) flatDir.Normalize();
            else flatDir = Vector3.forward;

            return GetHorizontalColliderExtent(myCol, flatDir) + GetHorizontalColliderExtent(playerCol, -flatDir);
        }

        private float ResolveMeleeEngageDistance()
        {
            float touchDist = ResolveMeleeTouchDistance();
            return touchDist > 0f ? touchDist + MeleeEngageEdgeMargin : attackRange;
        }

        private static float GetHorizontalColliderExtent(Collider col, Vector3 flatUnitDir)
        {
            if (col == null) return 0f;

            if (col is CapsuleCollider cap)
            {
                Vector3 s = cap.transform.lossyScale;
                return cap.radius * Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.z));
            }

            if (col is SphereCollider sph)
            {
                Vector3 s = sph.transform.lossyScale;
                return sph.radius * Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.z));
            }

            if (col is BoxCollider box)
            {
                Vector3 s = box.transform.lossyScale;
                float hx = box.size.x * 0.5f * Mathf.Abs(s.x);
                float hz = box.size.z * 0.5f * Mathf.Abs(s.z);
                if (flatUnitDir.sqrMagnitude > 0.0001f)
                {
                    Vector3 localDir = box.transform.InverseTransformDirection(flatUnitDir);
                    float ax = Mathf.Abs(localDir.x);
                    float az = Mathf.Abs(localDir.z);
                    float tx = ax > 0.0001f ? hx / ax : float.MaxValue;
                    float tz = az > 0.0001f ? hz / az : float.MaxValue;
                    float rayDist = Mathf.Min(tx, tz);
                    if (rayDist < float.MaxValue) return rayDist;
                }
                return Mathf.Max(hx, hz);
            }

            Vector3 ext = col.bounds.extents;
            return Mathf.Max(ext.x, ext.z);
        }

        private void EnsureTelegraphElements()
        {
            if (combatTelegraph == null)
            {
                var decalObj = new GameObject("CombatTelegraph");
                decalObj.transform.SetParent(transform, false);
                combatTelegraph = decalObj.AddComponent<CombatTelegraphDecal>();
                combatTelegraph.Initialize(Mathf.Max(1.2f, attackRange));
            }

            if (EnemyArchetypeCatalog.NeedsLaserSight(enemyType) && laserSightLine == null)
            {
                var laserObj = new GameObject("LaserSight");
                laserObj.transform.SetParent(transform, false);
                laserSightLine = laserObj.AddComponent<LineRenderer>();
                laserSightLine.useWorldSpace = true;
                laserSightLine.startWidth = 0.04f;
                laserSightLine.endWidth = 0.02f;
                laserSightLine.positionCount = 2;

                if (_sharedLaserSightMaterial == null)
                {
                    Shader shader = ShaderFallbackResolver.ResolveUnlitShader();
                    _sharedLaserSightMaterial = new Material(shader);
                    Color laserColor = new Color(1f, 0.85f, 0.1f, 0.85f);
                    _sharedLaserSightMaterial.color = laserColor;
                    if (_sharedLaserSightMaterial.HasProperty("_BaseColor")) _sharedLaserSightMaterial.SetColor("_BaseColor", laserColor);
                }
                laserSightLine.sharedMaterial = _sharedLaserSightMaterial;
                laserSightLine.enabled = false;
            }
        }

        private void FindPlayerTarget()
        {
            if (_playerLocomotionRef.TryResolve(out IPlayerLocomotionService playerLoc) && playerLoc.Transform != null)
            {
                playerTarget = playerLoc.Transform;
                _nextPlayerSearchTime = 0f;
                return;
            }

            if (Time.unscaledTime < _nextPlayerSearchTime)
            {
                return;
            }

            _nextPlayerSearchTime = Time.unscaledTime + PlayerSearchCooldownSeconds;
            GameObject p = GameObject.FindWithTag("Player");
            if (p == null) p = GameObject.Find("Player");
            if (p != null) playerTarget = p.transform;
        }

        public void InitializeStatsByType()
        {
            int enemyLayer = LayerMask.NameToLayer("Enemy");
            if (enemyLayer >= 0 && gameObject.layer == 0) gameObject.layer = enemyLayer;

            if (enemyData != null)
            {
                enemyType = enemyData.enemyType;
                displayName = enemyData.displayName;
                isBoss = enemyData.isBoss;
                maxHealth = enemyData.maxHealth;
                armor = enemyData.armor;
                moveSpeed = enemyData.moveSpeed;
                contactDamage = enemyData.contactDamage;
                attackRate = enemyData.attackRate;
                attackRange = EnemyArchetypeCatalog.SanitizeAttackRange(enemyType, enemyData.attackRange);
                aggroRange = enemyData.aggroRange;
                knockbackResistance = enemyData.knockbackResistance;
                minGold = enemyData.minGold;
                maxGold = enemyData.maxGold;
                goldChance = enemyData.goldChance;
            }
            else
            {
                EnemyArchetypeSpec spec = EnemyArchetypeCatalog.GetSpec(enemyType);
                displayName = spec.DisplayName;
                maxHealth = spec.MaxHealth;
                armor = spec.Armor;
                moveSpeed = spec.MoveSpeed;
                contactDamage = spec.ContactDamage;
                attackRate = spec.AttackRate;
                attackRange = spec.AttackRange;
                aggroRange = spec.AggroRange;
                knockbackResistance = spec.KnockbackResistance;
                isBoss = spec.IsBoss;
                ItemDatabase db = ResolveItemDatabase();
                dropMaterial = db != null ? db.GetItem(spec.DropMaterialId) : null;
                minDropCount = spec.MinDropCount;
                maxDropCount = spec.MaxDropCount;
                dropChance = spec.DropChance;
                minGold = spec.MinGold;
                maxGold = spec.MaxGold;
                goldChance = spec.GoldChance;
            }

            originalArmor = armor;
            currentHealth = maxHealth;
            _combatController.CaptureBaseStats(enemyType, maxHealth, armor, contactDamage, minGold, maxGold);
            SyncControllerFromFields();

            if (tacticalEvaluator != null)
            {
                tacticalEvaluator.OrbitMinRadius = Mathf.Max(1.4f, attackRange + 0.4f);
                tacticalEvaluator.OrbitMaxRadius = Mathf.Max(2.4f, attackRange + 1.4f);
            }
        }

        private void Update()
        {
            if (IsDead) return;

            if (_cutsceneRef.TryResolve(out ICutsceneService cutscene) &&
                (cutscene.IsCutscenePlaying || cutscene.IsBossFocusActive))
            {
                RequestStopMovement(preserveVerticalVelocity: false);
                ResetStuckDetector();
                return;
            }

            _combatController.TickTimers(Time.deltaTime);
            skillCooldownTimer = _combatController.SkillCooldownTimer;

            PoiseTracker poise = _combatController.Poise;
            if (poise.IsStaggered)
            {
                ResetStuckDetector();
                if (!_wasStaggerTinted && meshRenderer != null)
                {
                    SetRendererColor(new Color(1f, 0.78f, 0.22f));
                    _wasStaggerTinted = true;
                }
                return;
            }
            if (_wasStaggerTinted)
            {
                _wasStaggerTinted = false;
                ResetStuckDetector();
                if (!isPerformingSkill && !isRetreatingAndHealing && meshRenderer != null) SetRendererColor(originalColor);
            }

            if (isPerformingSkill)
            {
                ResetStuckDetector();
                return;
            }

            if (NightBrawlManager.IsInsideHouse(transform.position) && Time.unscaledTime >= _nextHouseEjectTime)
            {
                _nextHouseEjectTime = Time.unscaledTime + HouseEjectCooldownSeconds;
                Vector3 safeOutdoor = NightBrawlManager.GetNearestOutdoorPosition(transform.position, 1.5f);
                RequestStopMovement(preserveVerticalVelocity: false);
                if (rb != null && !rb.isKinematic)
                {
                    _pendingHouseEjectPos = safeOutdoor;
                    _pendingHouseEject = true;
                }
                else
                {
                    transform.position = safeOutdoor;
                    Physics.SyncTransforms();
                }
            }

            if (playerTarget == null)
            {
                ResetStuckDetector();
                FindPlayerTarget();
                return;
            }

            if (moraleSurgeTimer > 0f)
            {
                moraleSurgeTimer -= Time.deltaTime;
                if (moraleSurgeTimer <= 0f) moraleSurgeSpeedMult = 1.0f;
            }

            bool isPlayerInsideHouse = NightBrawlManager.IsInsideHouse(playerTarget.position);
            Vector3 effectiveTargetPos = isPlayerInsideHouse
                ? NightBrawlManager.GetNearestOutdoorPosition(playerTarget.position, 2.5f)
                : playerTarget.position;

            Vector3 diffPlayer = playerTarget.position - transform.position;
            diffPlayer.y = 0f;
            float distToPlayer = diffPlayer.magnitude;

            bool isAggroed = ResolveIsNightActive() || (distToPlayer <= aggroRange && !isPlayerInsideHouse);
            if (isAggroed)
            {
                SyncControllerFromFields();
                if (_combatController.CanTriggerLowHealthRetreat(enemyType, isRetreatingAndHealing, Time.time, retreatHealCooldown))
                {
                    currentTacticalState = MonsterTacticalState.RetreatHeal;
                    StartCoroutine(RoutineRetreatAndHeal());
                    return;
                }

                bool isDirectPathBlocked = !isPlayerInsideHouse && NavMesh.Raycast(transform.position, effectiveTargetPos, out _, NavMesh.AllAreas);
                if (!isDirectPathBlocked) LookAtTarget(effectiveTargetPos);

                if (EnemyArchetypeCatalog.CanExecuteSkillAtDistance(enemyType, distToPlayer) &&
                    _combatController.IsSkillReady(GetSkillCooldown()))
                {
                    currentTacticalState = MonsterTacticalState.TelegraphAttack;
                    TryExecuteSkill(distToPlayer);
                }
                else
                {
                    bool isRanged = EnemyArchetypeCatalog.IsRangedArchetype(enemyType);
                    float effectiveAttackRange = isRanged ? attackRange : ResolveMeleeEngageDistance();
                    AttackTokenDispatcher dispatcher = ResolveTokenDispatcher();
                    bool hasToken = dispatcher != null
                        ? dispatcher.HasToken(gameObject.GetInstanceID(), isRanged, Time.time)
                        : true;

                    bool isAttackReady = (Time.time - lastAttackTime >= (1f / Mathf.Max(0.1f, attackRate))) && !isPerformingSkill && !isPlayerInsideHouse;
                    float approachThreshold = Mathf.Max(2.4f, effectiveAttackRange + 1.4f);
                    if (!hasToken && isAttackReady && distToPlayer <= approachThreshold && dispatcher != null)
                    {
                        AttackTokenPriority priority = isBoss ? AttackTokenPriority.Boss : AttackTokenPriority.Minion;
                        hasToken = dispatcher.TryAcquireToken(gameObject.GetInstanceID(), isRanged, Time.time, 1.8f, priority, distToPlayer, isCommitted: false);
                    }

                    if (tacticalEvaluator == null) tacticalEvaluator = new MonsterTacticalEvaluator();

                    Vector3 tacticalDir = tacticalEvaluator.EvaluateMovement(
                        transform.position, effectiveTargetPos, distToPlayer, hasToken, isRanged,
                        gameObject.GetInstanceID(), effectiveAttackRange, isAttackReady, out currentTacticalState);

                    if (isDirectPathBlocked && currentTacticalState == MonsterTacticalState.FlankOrbit)
                    {
                        currentTacticalState = MonsterTacticalState.EngageDirect;
                    }

                    if (currentTacticalState == MonsterTacticalState.TangentialKite)
                    {
                        ChaseTarget(transform.position + tacticalDir * 4.2f, 1.15f * moraleSurgeSpeedMult);
                    }
                    else if (!isPlayerInsideHouse && !isDirectPathBlocked && distToPlayer <= effectiveAttackRange)
                    {
                        TryPerformAttack(distToPlayer);
                        if (currentTacticalState == MonsterTacticalState.FlankOrbit && moveSpeed > 0f && !isBurrowed)
                        {
                            ChaseTarget(transform.position + tacticalDir * 3.0f, tacticalEvaluator.DefaultOrbitSpeedFactor * moraleSurgeSpeedMult);
                        }
                    }
                    else if (currentTacticalState == MonsterTacticalState.FlankOrbit && moveSpeed > 0f && !isBurrowed)
                    {
                        ChaseTarget(transform.position + tacticalDir * 3.0f, tacticalEvaluator.DefaultOrbitSpeedFactor * moraleSurgeSpeedMult);
                    }
                    else if (moveSpeed > 0f && !isBurrowed)
                    {
                        ChaseTarget(effectiveTargetPos, moraleSurgeSpeedMult);
                    }
                }
            }
            else
            {
                currentTacticalState = MonsterTacticalState.IdlePatrol;
                if (moveSpeed > 0f)
                {
                    if (Time.time >= nextAmbientWanderTime)
                    {
                        nextAmbientWanderTime = Time.time + UnityEngine.Random.Range(4f, 7.5f);
                        if (spawnAnchorPosition == Vector3.zero) spawnAnchorPosition = transform.position;
                        currentAmbientWanderTarget = MonsterTacticalEvaluator.CalculateAmbientWanderTarget(
                            spawnAnchorPosition, 3.5f, UnityEngine.Random.Range(0f, 360f), UnityEngine.Random.Range(0.2f, 1f));
                    }

                    if ((currentAmbientWanderTarget - transform.position).magnitude > 0.6f) ChaseTarget(currentAmbientWanderTarget, 0.35f);
                    else RequestStopMovement(preserveVerticalVelocity: true);
                }
                else
                {
                    RequestStopMovement(preserveVerticalVelocity: true);
                }
            }
        }

        private void ChaseTarget(Vector3 targetPos, float speedMultiplier = 1.0f)
        {
            if (rb == null || rb.isKinematic) return;

            if (Time.time >= nextRepathTime)
            {
                nextRepathTime = Time.time + repathInterval;
                Vector3 sampleStart = NavMesh.SamplePosition(transform.position, out NavMeshHit hitStart, 2.0f, NavMesh.AllAreas) ? hitStart.position : transform.position;
                Vector3 sampleTarget = NavMesh.SamplePosition(targetPos, out NavMeshHit hitTarget, 3.0f, NavMesh.AllAreas) ? hitTarget.position : targetPos;
                hasValidNavPath = NavMesh.CalculatePath(sampleStart, sampleTarget, NavMesh.AllAreas, navMeshPath);
                _pathCornerCount = (hasValidNavPath && navMeshPath != null) ? navMeshPath.GetCornersNonAlloc(_pathCornersBuffer) : 0;
                currentPathIndex = 1;
            }

            Vector3 desiredDir;
            if (hasValidNavPath && navMeshPath != null && _pathCornerCount > 1 && navMeshPath.status != NavMeshPathStatus.PathInvalid)
            {
                while (currentPathIndex < _pathCornerCount - 1)
                {
                    Vector3 toCorner = _pathCornersBuffer[currentPathIndex] - transform.position;
                    toCorner.y = 0f;
                    if (toCorner.sqrMagnitude <= cornerReachThreshold * cornerReachThreshold) currentPathIndex++;
                    else break;
                }

                int targetIndex = Mathf.Min(currentPathIndex, _pathCornerCount - 1);
                desiredDir = _pathCornersBuffer[targetIndex] - transform.position;
                desiredDir.y = 0f;
                desiredDir = desiredDir.sqrMagnitude > 0.01f ? desiredDir.normalized : (targetPos - transform.position).normalized;
            }
            else
            {
                desiredDir = (targetPos - transform.position).normalized;
            }
            desiredDir.y = 0f;

            Vector3 finalMoveDir = ApplyObstacleAvoidance(desiredDir);
            EnemyCombatProfile profile = EnemyCombatProfile.GetProfile(enemyType);
            float effectiveSpeed = moveSpeed * speedMultiplier;
            if (IsLocomotionSuppressed())
            {
                ResetStuckDetector();
            }
            else
            {
                _unstuckSampleTimer += Time.deltaTime;
                if (_unstuckSampleTimer >= StuckSampleInterval)
                {
                    float windowSec = _unstuckSampleTimer;
                    _unstuckSampleTimer = 0f;
                    Vector3 deltaXZ = transform.position - lastUnstuckPosition;
                    deltaXZ.y = 0f;
                    float movedDist = deltaXZ.magnitude;
                    lastUnstuckPosition = transform.position;
                    float minExpectedMove = Mathf.Max(0.04f, effectiveSpeed * windowSec * 0.25f);

                    if (movedDist < minExpectedMove && effectiveSpeed > 0.5f)
                    {
                        stuckDuration += windowSec;
                    }
                    else
                    {
                        stuckDuration = Mathf.Max(0f, stuckDuration - windowSec * 2f);
                        if (stuckDuration <= 0f) unstuckEvasionVector = Vector3.zero;
                    }
                }

                if (stuckDuration > 0.35f && effectiveSpeed > 0.5f)
                {
                    if (unstuckEvasionVector == Vector3.zero)
                    {
                        Vector3 lateral = Vector3.Cross(Vector3.up, desiredDir);
                        unstuckEvasionVector = ((gameObject.GetInstanceID() % 2 == 0) ? lateral : -lateral).normalized;
                    }
                    finalMoveDir = (desiredDir * 0.2f + unstuckEvasionVector * 0.8f).normalized;

                    if (stuckDuration > 1.2f)
                    {
                        Vector3 candidatePos = transform.position + unstuckEvasionVector * 1.5f;
                        if (!NightBrawlManager.IsInsideHouse(candidatePos) &&
                            NavMesh.SamplePosition(candidatePos, out NavMeshHit unHit, 3.0f, NavMesh.AllAreas) &&
                            !NightBrawlManager.IsInsideHouse(unHit.position))
                        {
                            float bottomOffset = _cachedCollider != null ? Mathf.Max(0f, transform.position.y - _cachedCollider.bounds.min.y) : 0f;
                            Vector3 safeUnstuckPos = new Vector3(unHit.position.x, unHit.position.y + bottomOffset, unHit.position.z);
                            transform.position = safeUnstuckPos;
                            if (rb != null) rb.position = safeUnstuckPos;
                            Physics.SyncTransforms();
                            lastUnstuckPosition = safeUnstuckPos;
                        }
                        stuckDuration = 0f;
                        _unstuckSampleTimer = 0f;
                        unstuckEvasionVector = Vector3.zero;
                    }
                }
            }

            float accel = profile.MoveAcceleration > 0.1f ? profile.MoveAcceleration : 16f;
            RequestHorizontalVelocity(new Vector3(finalMoveDir.x * effectiveSpeed, 0f, finalMoveDir.z * effectiveSpeed), accel, instant: false);

            if (finalMoveDir.sqrMagnitude > 0.01f)
            {
                Quaternion targetRot = Quaternion.LookRotation(finalMoveDir);
                float maxStepDeg = (profile.TurnSpeedDegPerSec > 0f ? profile.TurnSpeedDegPerSec : 240f) * Time.deltaTime;
                transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, maxStepDeg);
            }
        }

        private Vector3 ApplyObstacleAvoidance(Vector3 forwardMoveDir)
        {
            if (forwardMoveDir.sqrMagnitude < 0.001f) return forwardMoveDir;

            Vector3 origin = transform.position + Vector3.up * 0.5f;
            float checkDist = obstacleAvoidanceDistance;
            int avoidanceMask = NonAllocPhysics.GetGameplayRaycastMask();
            bool blockedForward = false;

            if (Physics.SphereCast(origin, 0.35f, forwardMoveDir, out RaycastHit forwardHit, checkDist, avoidanceMask, QueryTriggerInteraction.Ignore))
            {
                if (playerTarget == null || (forwardHit.collider.gameObject != playerTarget.gameObject && !forwardHit.collider.transform.IsChildOf(playerTarget)))
                {
                    blockedForward = true;
                }
            }

            if (!blockedForward)
            {
                smoothedAvoidanceDir = forwardMoveDir;
                return forwardMoveDir;
            }

            Vector3 leftWhisker = Quaternion.Euler(0f, -whiskerAngle, 0f) * forwardMoveDir;
            Vector3 rightWhisker = Quaternion.Euler(0f, whiskerAngle, 0f) * forwardMoveDir;
            bool leftBlocked = Physics.Raycast(origin, leftWhisker, checkDist, avoidanceMask, QueryTriggerInteraction.Ignore);
            bool rightBlocked = Physics.Raycast(origin, rightWhisker, checkDist, avoidanceMask, QueryTriggerInteraction.Ignore);

            Vector3 steerDir = forwardMoveDir;
            if (!leftBlocked && rightBlocked) steerDir = leftWhisker;
            else if (leftBlocked && !rightBlocked) steerDir = rightWhisker;
            else if (!leftBlocked && !rightBlocked) steerDir = ((gameObject.GetInstanceID() & 1) == 0) ? leftWhisker : rightWhisker;
            else steerDir = Quaternion.Euler(0f, 70f, 0f) * forwardMoveDir;

            steerDir.y = 0f;
            steerDir.Normalize();
            smoothedAvoidanceDir = Vector3.Slerp(smoothedAvoidanceDir, steerDir, Time.deltaTime * 12f);
            return smoothedAvoidanceDir;
        }

        private void LookAtTarget(Vector3 targetPos)
        {
            Vector3 dir = (targetPos - transform.position).normalized;
            dir.y = 0f;
            if (dir != Vector3.zero)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), Time.deltaTime * 8f);
            }
        }

        public void TakeDamage(int damage, Vector3 hitPoint, Vector3 hitDirection) =>
            TakeDamageInternal(damage, hitPoint, hitDirection, -1f, -1f, -1f);

        public void TakeDamage(int damage, Vector3 hitPoint, Vector3 hitDirection, float explicitPoiseDamage, float explicitKnockbackForce, float explicitImpulse) =>
            TakeDamageInternal(damage, hitPoint, hitDirection, explicitPoiseDamage, explicitKnockbackForce, explicitImpulse);

        private void TakeDamageInternal(int damage, Vector3 hitPoint, Vector3 hitDirection, float explicitPoiseDamage, float explicitKnockbackForce, float explicitImpulse)
        {
            if (IsDead)
            {
                _pendingSpecEffectDamage = false;
                return;
            }

            bool isSpecHit = _pendingSpecEffectDamage;
            _pendingSpecEffectDamage = false;

            SyncControllerFromFields();
            EnemyCombatProfile profile = EnemyCombatProfile.GetProfile(enemyType);
            EnemyDamageResult dmgResult = _combatController.ApplyDamage(
                damage, explicitPoiseDamage, explicitImpulse, hitDirection.magnitude,
                IsUnstaggerable, isPerformingSkill, isBurrowed, profile.EvictTokenOnStagger, isBoss);
            SyncFieldsFromController();
            OnHealthChanged?.Invoke(currentHealth, maxHealth);

            if (damage >= 9999)
            {
                _killedBySpecEffect = isSpecHit;
                Die();
                return;
            }

            if (hitFeedback != null) hitFeedback.TriggerFlash();

            if ((dmgResult.PoiseBroken || dmgResult.StaggerTier != StaggerTier.None) && !IsUnstaggerable)
            {
                if (isBoss) AchievementTelemetryHooks.ReportBossStaggered(enemyType.ToString());
                if (dmgResult.ShouldEvictToken) ReleaseAllEntityTokens();
                if (dmgResult.ShouldInterruptSkill)
                {
                    StopAllCoroutines();
                    CleanupInterruptedSkillState(restorePosition: true, restoreKinematic: true);
                    ResetStuckDetector();
                    isPerformingSkill = false;
                    isRetreatingAndHealing = false;
                    IsTrackingLocked = false;
                    CurrentWindupProgress = 0f;
                    IsInRecoveryPunishWindow = false;
                    if (meshRenderer != null) SetRendererColor(originalColor);
                    if (combatTelegraph != null) combatTelegraph.Hide();
                    if (laserSightLine != null) laserSightLine.enabled = false;
                    OnActionInterrupted?.Invoke();
                }
            }

            Vector3 pushDir = hitDirection.sqrMagnitude > 0.001f ? hitDirection.normalized : -transform.forward;
            float kbRes = Mathf.Max(knockbackResistance, profile.KnockbackResistance * 0.5f);
            if (knockbackResistance >= 0.99f) kbRes = 1.0f;

            if (rb != null && !IsUnstaggerable && kbRes < 1f)
            {
                if (dmgResult.StaggerTier == StaggerTier.Knockdown)
                {
                    float launchMag = (explicitKnockbackForce > 0f ? Mathf.Clamp(explicitKnockbackForce * 1.8f, 6f, 12f) : 10f) * (1f - kbRes);
                    if (launchMag > 0.25f)
                    {
                        if (airborneHazard != null) airborneHazard.LaunchAsHazard(pushDir * launchMag + Vector3.up * 3.5f);
                        else RequestImpulse(pushDir * launchMag + Vector3.up * 3f);
                    }
                }
                else
                {
                    float baseKb = explicitKnockbackForce >= 0f
                        ? explicitKnockbackForce
                        : (dmgResult.StaggerTier == StaggerTier.HeavyStagger ? 6f :
                           (dmgResult.StaggerTier == StaggerTier.MicroStagger ? 2.5f : 0f));
                    float finalKb = baseKb * (1f - kbRes);
                    if (finalKb > 0.05f)
                    {
                        Vector3 kbImpulse = (pushDir + Vector3.up * 0.15f).normalized * finalKb;
                        FeaturesCombat.Adapters.HitstopCoordinator hitstop = ResolveHitstop();
                        if (hitstop != null)
                        {
                            hitstop.QueueKnockbackOrApply(gameObject, kbImpulse);
                            _knockbackLocomotionSuppressTimer = Mathf.Max(_knockbackLocomotionSuppressTimer, 0.15f);
                        }
                        else if (!rb.isKinematic)
                        {
                            RequestImpulse(kbImpulse);
                        }
                    }
                }
            }

            if (dmgResult.Killed)
            {
                _killedBySpecEffect = isSpecHit;
                Die();
            }
        }

        private void Die()
        {
            currentHealth = 0;
            SyncControllerFromFields();
            ClearPhysicsIntents();

            StopAllCoroutines();
            CleanupInterruptedSkillState(restorePosition: true, restoreKinematic: false);
            OnActionInterrupted?.Invoke();

            Collider col = ResolveMyCollider();
            if (col != null) col.enabled = false;

            if (rb != null)
            {
                SetLinearVelocity(Vector3.zero);
                SetAngularVelocity(Vector3.zero);
                rb.isKinematic = true;
            }

            if (combatTelegraph != null) combatTelegraph.Hide();
            if (laserSightLine != null) laserSightLine.enabled = false;

            FeaturesCombat.Adapters.CombatHitVfxEngine hitVfx = ResolveHitVfx();
            if (hitVfx != null) hitVfx.TriggerMonsterDefeated(transform.position, Vector3.up);

            FeaturesCombat.Adapters.HitstopCoordinator hitstop = ResolveHitstop(requireActiveInstance: true);
            if (hitstop != null) hitstop.Unregister(gameObject);

            if (airborneHazard != null) airborneHazard.DeactivateHazard();
            ReleaseAllEntityTokens();

            EnemyLootDropHandler.ProcessDeathDrops(this);

            OnAnyEnemyDied?.Invoke(this);
            AchievementTelemetryHooks.ReportEnemyDefeated(enemyType.ToString(), isBoss, _killedBySpecEffect);
            if (_dailyEconomyRef.TryResolve(out IDailyEconomyService econ)) econ.RecordMonsterSlain();

            if (Application.isPlaying)
            {
                if (ResolveEnemyPool() != null) StartCoroutine(RoutineReturnToPool(0.04f));
                else Destroy(gameObject, 0.04f);
            }
            else
            {
                DestroyImmediate(gameObject);
            }
        }

        private IEnumerator RoutineReturnToPool(float delay)
        {
            yield return new WaitForSeconds(delay);
            EnemyObjectPool pool = ResolveEnemyPool();
            if (pool != null)
            {
                pool.ReturnToPool(this);
            }
            else if (Application.isPlaying)
            {
                Destroy(gameObject);
            }
            else
            {
                DestroyImmediate(gameObject);
            }
        }

        /// <summary>
        /// Resets monster state to combat-ready when retrieved from the Object Pool.
        /// </summary>
        public void ResetEnemyState()
        {
            ResolvePoiseParameters(out float maxP, out float regenR, out float regenD, out bool hasSA);
            EnemyDayScaleResult resetStats = _combatController.ResetForPool(enemyType, maxP, regenR, regenD, hasSA);
            SyncFieldsFromController();
            contactDamage = resetStats.ScaledContactDamage;
            minGold = resetStats.ScaledMinGold;
            maxGold = resetStats.ScaledMaxGold;

            isPerformingSkill = false;
            IsUnstaggerable = false;
            isBurrowed = false;
            _hasBurrowStartScale = false;
            _isFallbackAirborne = false;
            isRootGuarded = false;
            isSummonedMinion = false;
            isRetreatingAndHealing = false;
            IsTrackingLocked = false;
            LockedStrikeDirection = transform.forward;
            CurrentWindupProgress = 0f;
            IsInRecoveryPunishWindow = false;
            _wasStaggerTinted = false;
            _pendingSpecEffectDamage = false;
            _killedBySpecEffect = false;
            currentPathIndex = 1;
            hasValidNavPath = false;
            nextRepathTime = 0f;
            smoothedAvoidanceDir = transform.forward;
            spawnAnchorPosition = transform.position;
            currentAmbientWanderTarget = transform.position;
            lastUnstuckPosition = transform.position;
            _unstuckSampleTimer = 0f;
            stuckDuration = 0f;
            unstuckEvasionVector = Vector3.zero;
            moraleSurgeTimer = 0f;
            moraleSurgeSpeedMult = 1.0f;
            currentTacticalState = MonsterTacticalState.IdlePatrol;
            if (navMeshPath != null) navMeshPath.ClearCorners();

            StopAllCoroutines();
            OnActionInterrupted?.Invoke();
            OnHealthChanged?.Invoke(currentHealth, maxHealth);

            Collider col = ResolveMyCollider();
            if (col != null) col.enabled = true;

            if (rb != null)
            {
                ClearPhysicsIntents();
                rb.isKinematic = false;
                rb.position = transform.position;
                rb.rotation = transform.rotation;
                SetLinearVelocity(Vector3.zero);
                SetAngularVelocity(Vector3.zero);
            }
            Physics.SyncTransforms();

            if (meshRenderer != null) SetRendererColor(originalColor);

            EnsureTelegraphElements();
            if (combatTelegraph != null) combatTelegraph.Hide();
            if (laserSightLine != null) laserSightLine.enabled = false;

            transform.localScale = EnemyArchetypeCatalog.GetDefaultScale(enemyType);
        }

        /// <summary>
        /// Applies non-compounding day-based combat stat scaling derived from unscaled base stats.
        /// Safe for pooled reuse across days.
        /// </summary>
        public void ApplyDayScaling(int day)
        {
            if (!_combatController.HasCapturedBaseFor(enemyType))
            {
                InitializeStatsByType();
            }

            var profile = Wave.EnemyDayScalingEvaluator.Evaluate(day);
            EnemyDayScaleResult scaled = _combatController.ApplyDayScaling(
                profile.HealthMultiplier, profile.ArmorMultiplier, profile.DamageMultiplier, profile.GoldMultiplier);
            SyncFieldsFromController();
            contactDamage = scaled.ScaledContactDamage;
            minGold = scaled.ScaledMinGold;
            maxGold = scaled.ScaledMaxGold;
            OnHealthChanged?.Invoke(currentHealth, maxHealth);
        }

        private void SetRendererColor(Color color)
        {
            if (meshRenderer == null || mpb == null) return;
            meshRenderer.GetPropertyBlock(mpb);
            mpb.SetColor("_BaseColor", color);
            mpb.SetColor("_Color", color);
            meshRenderer.SetPropertyBlock(mpb);
        }

        private void HandlePackMemberDied(EnemyBase fallen)
        {
            if (fallen == null || fallen == this || IsDead) return;
            if ((fallen.transform.position - transform.position).sqrMagnitude <= 64f) TriggerMoraleSurge(2.5f, 1.15f);
        }

        public void TriggerMoraleSurge(float duration = 2.5f, float speedMultiplier = 1.15f)
        {
            if (IsDead) return;
            moraleSurgeTimer = duration;
            moraleSurgeSpeedMult = Mathf.Max(moraleSurgeSpeedMult, speedMultiplier);
            nextRepathTime = 0f;

            if (!isBoss)
            {
                SpawnFloatingText(transform.position + Vector3.up * 1.5f, "Surge!", new Color(1f, 0.45f, 0.15f, 0.9f));
            }
        }
    }
}
