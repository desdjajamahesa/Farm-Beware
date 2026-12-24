using System.Collections;
using FeaturesInteraction;
using UnityEngine;
using UnityEngine.InputSystem; // Keep this import
using FarmBeware.Core.Runtime;
using FarmBeware.Player.Core;
using FeaturesRendering.Lighting;

[RequireComponent(typeof(Rigidbody))]
public partial class PlayerControl : MonoBehaviour, IPlayerContext
{
    [Header("Movement Settings")]
    public float walkSpeed = 5f;
    public float runSpeed = 8f;
    public float turnSpeed = 18f;

    public float GetArmorMoveSpeedMultiplier()
    {
        var armorState = ResolveArmorUpgradeState();
        return armorState != null ? (1f + armorState.GetAggregatedArmorStats().BonusMoveSpeed) : 1f;
    }

    public float EffectiveWalkSpeed => walkSpeed * GetArmorMoveSpeedMultiplier();
    public float EffectiveRunSpeed => runSpeed * GetArmorMoveSpeedMultiplier();

    [Header("Pengaturan Aksi")]
    public float jumpForce = 5f;
    [Tooltip("Durasi penguncian pergerakan saat menanam benih (detik).")]
    public float plantDuration = 2.90f;
    [Tooltip("Durasi penguncian pergerakan saat menyiram tanaman (detik).")]
    public float waterDuration = 3.95f;
    private bool isPlanting = false;
    private Coroutine farmActionRoutine = null;

    public enum PlayerActionState
    {
        Locomotion,
        ChargingAttack,
        LightAttack,
        HeavyAttack,
        DashAttack,
        SkillLeap,
        RangedRecovery,
        Dodging,
        FarmingAction,
        InputLocked
    }

    [Tooltip("Durasi karakter diam di tempat saat mengayunkan serangan pedang (detik).")]
    public float attackLockDuration = 1.1f;
    private bool isAttacking = false;
    private bool isSkillLeaping = false;
    private bool isLightAttacking = false;
    private bool isInAttackRecovery = false;
    private bool hasBufferedAttack = false;
    private bool hasBufferedHeavyAttack = false;
    private float bufferedAttackTime = 0f;
    private Coroutine attackCoroutine = null;
    private Coroutine dodgeCoroutine = null;
    private PlayerActionState _currentCombatSubState = PlayerActionState.Locomotion;
    private float idleFidgetTimer = 0f;
    public bool IsAttacking => isAttacking;
    public bool IsSkillLeaping => isSkillLeaping;
    public bool IsPlanting => isPlanting;
    public bool IsInAttackRecovery => isInAttackRecovery;

    public PlayerActionState CurrentActionState
    {
        get
        {
            if (isInputLocked) return PlayerActionState.InputLocked;
            if (isDodging) return PlayerActionState.Dodging;
            if (isPlanting) return PlayerActionState.FarmingAction;
            if (isSkillLeaping) return PlayerActionState.SkillLeap;
            if (isAttacking) return isLightAttacking ? PlayerActionState.LightAttack : (_currentCombatSubState != PlayerActionState.Locomotion ? _currentCombatSubState : PlayerActionState.HeavyAttack);
            return PlayerActionState.Locomotion;
        }
    }

    [Header("Attack Movement Settings")]
    [Tooltip("Movement speed multiplier while swinging (e.g. 0.4 = 40% of walkSpeed).")]
    [Range(0.1f, 1.0f)]
    public float attackMoveSpeedMultiplier = 0.4f;

    [Tooltip("Character rotation speed during non-active attack startup/recovery.")]
    [Range(5f, 30f)]
    public float attackTurnSpeed = 14f;

    [Header("Special Skill Momentum (Leap)")]
    [Tooltip("Forward impulse speed during leap strike.")]
    public float leapForwardImpulse = 6.5f;

    [Tooltip("Upward impulse speed during leap strike.")]
    public float leapUpwardImpulse = 2.5f;

    [Header("Dodge & Deflect Settings")]
    [Tooltip("Dash velocity during dodge roll.")]
    public float dodgeSpeed = 6.5f;
    [Tooltip("Total physical duration of dodge roll (seconds).")]
    public float dodgeDuration = 0.62f;
    /// <summary>Single Source of Truth i-frame duration pulled directly from DefenseEvaluator.</summary>
    public float DodgeIFrameDuration => FeaturesCombat.Core.PureLogic.DefenseEvaluator.DEFAULT_DODGE_IFRAME_DURATION;
    [Tooltip("Precision parry active window (seconds).")]
    public float parryWindow = 0.35f;
    [Tooltip("Stamina cost per dodge roll.")]
    public float dodgeStaminaCost = 15f;
    [Tooltip("Stamina cost per precision parry.")]
    public float parryStaminaCost = 10f;
    private bool isDodging = false;
    private Vector3 dodgeRollDirection = Vector3.forward;
    private float dodgeElapsed = 0f;
    public bool IsDodging => isDodging;
    public float DodgeProgress => PlayerLocomotionMath.ComputeDodgeProgress(isDodging, dodgeElapsed, dodgeDuration);

    // Attack micro-lunge kinematics state driven deterministically in FixedUpdate
    private Vector3 _lungeDirection = Vector3.forward;
    private float _lungeSpeed = 0f;
    private float _lungeTimer = 0f;
    private float _lungeDuration = 0f;
    public float ActiveLungeSpeed => (_lungeTimer > 0f) ? _lungeSpeed : 0f;

    /// <summary>
    /// Applies a short directional micro-lunge synced with attack active frames (Zero-GC, resolved in FixedUpdate).
    /// </summary>
    public void ApplyAttackMicroLunge(Vector3 direction, float speed, float duration)
    {
        if (speed <= 0.01f || duration <= 0.005f) return;
        direction.y = 0f;
        _lungeDirection = direction.sqrMagnitude > 0.001f ? direction.normalized : transform.forward;
        _lungeSpeed = speed;
        _lungeDuration = duration;
        _lungeTimer = duration;
    }

    [Header("Pengaturan Tangga (Step-Up)")]
    [Tooltip("Tinggi maksimum anak tangga yang bisa dinaiki otomatis (meter).")]
    [Range(0.05f, 0.6f)]
    public float stepUpHeight = 0.35f;
    [Tooltip("Kecepatan smooth naik anak tangga.")]
    [Range(5f, 30f)]
    public float stepUpSpeed = 15f;

    private CapsuleCollider playerCollider;
    private Rigidbody rb;
    private Animator animator;
    private Vector3 inputVector;
    private PlayerInputActions inputActions;
    private PlayerInteractor interactor;
    private InventoryComponent playerInventory;
    private PlayerStats playerStats;
    private PlayerEquipment playerEquipment;
    private PlayerBuffManager buffManager;

    [Header("Physics Movement")]
    [SerializeField] private float acceleration = 42f;
    [SerializeField] private float deceleration = 40f;
    [SerializeField] private float airControl = 14f;

    // Internal state
    private bool isGrounded;
    private bool isRunning;
    private bool isJumping;
    private float groundBufferTimer;
    private const float GroundBufferDuration = 0.12f;
    private float groundedGraceTimer = 0f;
    private float jumpLockoutTimer = 0f;
    private const float JumpLockoutDuration = 0.15f;
    private readonly RaycastHit[] _groundCastHits = new RaycastHit[8];
    private bool isGroundedRecently => isGrounded || groundedGraceTimer > 0f;

    // Wall slide helpers
    private Vector3 contactWallNormal = Vector3.zero;
    private bool isTouchingWall = false;
    private float lastWallContactTime = -10f;
    private float sprintDuration = 0f;

    private CachedServiceRef<IModalStackService> _modalStackRef;
    private CachedServiceRef<ITimeService> _timeServiceRef;
    private CachedServiceRef<FeaturesTime.IDayNightClockReader> _dayNightClockRef;
    private CachedServiceRef<IFloatingTextService> _floatingTextRef;
    private CachedServiceRef<InventoryManagerUI> _inventoryUiRef;
    private CachedServiceRef<TrophySystemManager> _trophyRef;
    private CachedServiceRef<FeaturesCombat.NightBrawlManager> _nightBrawlRef;

    private FeaturesWorkbench.PlayerArmorUpgradeState _cachedArmorState;
    private FeaturesWorkbench.PlayerWeaponUpgradeState _cachedWeaponState;
    private FeaturesFarming.PlantWaterer _cachedPlantWaterer;
    private int _wallSlideMask;

    private static readonly int AnimDriving = Animator.StringToHash("Driving");
    private static readonly int AnimGrounded = Animator.StringToHash("Grounded");
    private static readonly int AnimVel = Animator.StringToHash("Vel");
    private static readonly int AnimIdle = Animator.StringToHash("Idle");
    private static readonly int AnimSprinting = Animator.StringToHash("Sprinting");
    private static readonly int AnimIsAttacking = Animator.StringToHash("IsAttacking");
    private static readonly int AnimInAttackRecovery = Animator.StringToHash("InAttackRecovery");
    private static readonly int AnimHasWeapon = Animator.StringToHash("HasWeapon");
    private static readonly int AnimLookAround = Animator.StringToHash("LookAround");

    // Global input lock: when true, player cannot move, open inventory, jump, dash, or attack.
    // Centrally queries ModalStackManager so that any open modal window halts player input automatically.
    private bool _isInputLocked = false;
    private readonly PlayerInputLockModel _inputLockModel = new PlayerInputLockModel();
    public bool isInputLocked
    {
        get => _inputLockModel.IsEffectivelyLocked(ResolveHasActiveModal()) || _isInputLocked;
        set => SetControlLock(value);
    }

    #region IPlayerContext Implementation
    public Transform Transform => this != null ? transform : null;
    bool IPlayerInputLockService.IsInputLocked { get => isInputLocked; set => SetControlLock(value); }
    void IPlayerInputLockService.AddInputLock(string source) => AddInputLock(source);
    void IPlayerInputLockService.RemoveInputLock(string source) => RemoveInputLock(source);
    void IPlayerInputLockService.ClearAllInputLocks() => ClearAllInputLocks();
    bool IPlayerInputLockService.HasInputLock(string source) => HasInputLock(source);
    bool IPlayerInputLockService.HasLockOtherThan(string excludedSource) => HasLockOtherThan(excludedSource);
    public bool IsGodMode => playerStats != null && playerStats.isGodMode;
    public void PlayAnimation(string triggerName)
    {
        if (animator != null && !string.IsNullOrEmpty(triggerName))
            animator.SetTrigger(triggerName);
    }

    internal static bool HasAnimatorParameter(Animator anim, string paramName, AnimatorControllerParameterType type) =>
        RuntimeUnityHelpers.HasAnimatorParameter(anim, paramName);
    public T GetPlayerComponent<T>() where T : class => GetComponent<T>();
    #endregion

    void Awake()
    {
        ServiceLocator.Register<IPlayerContext>(this);
        rb = GetComponent<Rigidbody>();
        animator = GetComponentInChildren<Animator>();
        playerCollider = GetComponent<CapsuleCollider>();

        // Apply frictionless material for smooth movement and wall sliding
        if (playerCollider != null)
        {
            PhysicsMaterial frictionless = new PhysicsMaterial("PlayerFrictionless")
            {
                dynamicFriction = 0f,
                staticFriction = 0f,
                frictionCombine = PhysicsMaterialCombine.Minimum,
                bounciness = 0f,
                bounceCombine = PhysicsMaterialCombine.Minimum
            };
            playerCollider.material = frictionless;
        }

        if (rb != null)
        {
            rb.constraints = RigidbodyConstraints.FreezeRotation;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
        }

        transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);

        if (inputActions == null)
            inputActions = new PlayerInputActions();

        interactor = GetComponent<PlayerInteractor>();  
        playerInventory = GetComponent<InventoryComponent>();  
        if (playerInventory != null)
            playerInventory.HasHotbar = true;
        playerStats = GetComponent<PlayerStats>();
        buffManager = GetComponent<PlayerBuffManager>();
        RuntimeUnityHelpers.EnsureComponent<FeaturesEconomy.PlayerWallet>(gameObject);
        _cachedPlantWaterer = RuntimeUnityHelpers.EnsureComponent<FeaturesFarming.PlantWaterer>(gameObject);
        RuntimeUnityHelpers.EnsureComponent<FeaturesKitchen.PlayerWaterBottle>(gameObject);
        playerEquipment = RuntimeUnityHelpers.EnsureComponent<PlayerEquipment>(gameObject);

        _cachedArmorState = GetComponent<FeaturesWorkbench.PlayerArmorUpgradeState>();
        _cachedWeaponState = GetComponent<FeaturesWorkbench.PlayerWeaponUpgradeState>();
        _wallSlideMask = (1 << LayerMask.NameToLayer("Wall")) | (1 << LayerMask.NameToLayer("Default"));
    }

    private void ClearCachedServices()
    {
        _modalStackRef.Clear();
        _timeServiceRef.Clear();
        _dayNightClockRef.Clear();
        _floatingTextRef.Clear();
        _inventoryUiRef.Clear();
        _trophyRef.Clear();
        _nightBrawlRef.Clear();
        _cachedArmorState = null;
        _cachedWeaponState = null;
        _cachedPlantWaterer = null;
    }

    private bool ResolveHasActiveModal()
    {
        IModalStackService stack = _modalStackRef.ResolveOrFallback(
            () => ModalStackManager.HasInstance ? ModalStackManager.Instance : null);
        return stack != null && stack.HasActiveModal;
    }

    private InventoryManagerUI ResolveInventoryUI() =>
        _inventoryUiRef.ResolveOrFallback(() => InventoryManagerUI.Instance);

    private TrophySystemManager ResolveTrophyManager() =>
        _trophyRef.ResolveOrFallback(() => TrophySystemManager.Instance);

    private FeaturesCombat.NightBrawlManager ResolveNightBrawlManager() =>
        _nightBrawlRef.ResolveOrFallback(() => FeaturesCombat.NightBrawlManager.Instance);

    private FeaturesWorkbench.PlayerArmorUpgradeState ResolveArmorUpgradeState()
    {
        if (_cachedArmorState != null) return _cachedArmorState;
        _cachedArmorState = GetComponent<FeaturesWorkbench.PlayerArmorUpgradeState>();
        return _cachedArmorState != null ? _cachedArmorState : FeaturesWorkbench.PlayerArmorUpgradeState.Instance;
    }

    private FeaturesWorkbench.PlayerWeaponUpgradeState ResolveWeaponUpgradeState()
    {
        if (_cachedWeaponState != null) return _cachedWeaponState;
        _cachedWeaponState = GetComponent<FeaturesWorkbench.PlayerWeaponUpgradeState>();
        return _cachedWeaponState != null ? _cachedWeaponState : FeaturesWorkbench.PlayerWeaponUpgradeState.Instance;
    }

    private FeaturesFarming.PlantWaterer ResolvePlantWaterer()
    {
        if (_cachedPlantWaterer != null) return _cachedPlantWaterer;
        _cachedPlantWaterer = GetComponent<FeaturesFarming.PlantWaterer>();
        return _cachedPlantWaterer != null ? _cachedPlantWaterer : FeaturesFarming.PlantWaterer.Instance;
    }

    private bool ResolveIsNight()
    {
        if (_timeServiceRef.TryResolve(out ITimeService timeService)) return timeService.IsNight;
        return _dayNightClockRef.TryResolve(out FeaturesTime.IDayNightClockReader clockReader) &&
               clockReader.CurrentPhase == EnvironmentPhase.Night;
    }

    private void SpawnFloatingText(Vector3 position, string message, Color color)
    {
        IFloatingTextService textService = _floatingTextRef.ResolveOrFallback(() => PlayerUI.FloatingCombatTextManager.Instance);
        if (textService != null) textService.SpawnText(position, message, color);
    }

    void OnEnable()
    {
        // Guard: ensure inputActions exists even if OnEnable runs before Awake.
        if (inputActions == null)
            inputActions = new PlayerInputActions();

        inputActions.Player.Enable();

        // Register input action callbacks
        inputActions.Player.Jump.performed += OnJumpPerformed;
        inputActions.Player.Interact.performed += OnInteractPressed;
        FeaturesTime.DayNightTimeManager.OnAnyAutoSleepTriggered -= CancelDodgeAndCombatForTransition;
        FeaturesTime.DayNightTimeManager.OnAnyAutoSleepTriggered += CancelDodgeAndCombatForTransition;
    }

    void OnDisable()
    {
        if (inputActions != null)
        {
            inputActions.Player.Jump.performed -= OnJumpPerformed;
            inputActions.Player.Interact.performed -= OnInteractPressed;
            inputActions.Player.Disable();
        }
        FeaturesTime.DayNightTimeManager.OnAnyAutoSleepTriggered -= CancelDodgeAndCombatForTransition;

        CancelStun();
        ResetActiveActionState(refreshGroundAndAnimator: false);
        isTouchingWall = false;
        contactWallNormal = Vector3.zero;
        ClearCachedServices();
    }

    private void OnDestroy()
    {
        ClearCachedServices();
        ServiceLocator.Unregister<IPlayerContext>();
    }

    private void OnJumpPerformed(UnityEngine.InputSystem.InputAction.CallbackContext ctx) => ExecuteJump();

    void Update()
    {
        // Input lock: halt inventory, hotbar, movement, and animator while locked.
        if (isInputLocked)
        {
            if (isAttacking || isSkillLeaping || hasBufferedAttack)
            {
                CancelActiveCombatAction();
            }

            // Allow Tab / I to close the inventory UI while it is open
            InventoryManagerUI invUi = ResolveInventoryUI();
            if (invUi != null && invUi.IsAnyInventoryUIRelatedOpen())
            {
                Keyboard kb = Keyboard.current;
                if (kb != null && (kb.tabKey.wasPressedThisFrame || kb.iKey.wasPressedThisFrame))
                {
                    if (Time.frameCount != FarmBeware.Core.Runtime.UIModalHelper.LastFrameUIPanelClosed)
                    {
                        invUi.CloseAllUI();
                    }
                }
            }

            // Ensure velocity halt is enforced cleanly inside FixedUpdate while locked
            CheckGrounded();
            inputVector = Vector3.zero;
            isRunning = false;
            if (animator != null && !animator.GetBool(AnimDriving))
            {
                animator.SetBool(AnimGrounded, isGrounded);
                animator.SetFloat(AnimVel, 0f, 0.05f, Time.deltaTime);
                animator.SetBool(AnimIdle, true);
                animator.SetBool(AnimSprinting, false);
            }
            return;
        }

        // Hold position while planting or watering (blocks movement/sprint/jump/interact)
        // EXCEPT when movement input (WASD) is pressed to immediately cancel the animation.
        if (isPlanting)
        {
            Vector2 moveVal = (inputActions != null)
                ? inputActions.Player.Move.ReadValue<Vector2>()
                : Vector2.zero;

            if (moveVal.sqrMagnitude > 0.04f)
            {
                CancelFarmAction();
            }
            else
            {
                inputVector = Vector3.zero;
                isRunning = false;
                if (animator != null && !animator.GetBool(AnimDriving))
                {
                    animator.SetFloat(AnimVel, 0f, 0.1f, Time.deltaTime);
                    animator.SetBool(AnimIdle, true);
                    animator.SetBool(AnimSprinting, false);
                }
                return;
            }
        }

        // 1. Check grounded state
        CheckGrounded();
        if (isGrounded)
        {
            groundedGraceTimer = 0.1f;
        }
        else if (groundedGraceTimer > 0f)
        {
            groundedGraceTimer -= Time.deltaTime;
        }

        // 2. Read movement input (deadzone check prevents micro-drift from normalizing random angles)
        Vector2 moveInput = inputActions.Player.Move.ReadValue<Vector2>();
        inputVector = PlayerLocomotionMath.NormalizeMoveInput(moveInput);

        // 3. Defensive actions (Dodge Roll & Parry) - usable while moving, idle, or canceling attacks
        HandleDefensiveInput();

        // 4. Attack input (supports combo buffering, early cancel, and branching heavy finishers mid-swing)
        HandleAttackInput();

        // Block non-combat actions while executing an attack
        if (!isAttacking)
        {
            HandleInventoryInput();
            HandleHotbarInput();

            if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
            {
                TriggerInteract();
            }
        }

        // 3. Check Shift key for sprinting
        bool isMoving = inputVector.magnitude >= 0.1f;
        bool wantsToRun = Keyboard.current != null && (Keyboard.current.leftShiftKey.isPressed || Keyboard.current.rightShiftKey.isPressed);

        // Sprint only when moving, holding Shift, having stamina, and grounded (grace buffer prevents slope stutter)
        bool hasStamina = playerStats == null || (!playerStats.IsExhausted && playerStats.currentStamina > 0.5f);
        isRunning = PlayerLocomotionMath.CanSprint(isMoving, wantsToRun, isAttacking, hasStamina, isGroundedRecently);

        // 4. Drain stamina ONLY while sprinting and physically moving
        if (isRunning)
        {
            sprintDuration += Time.deltaTime;
            float horizontalVelSqr = rb != null ? Vector3.ProjectOnPlane(rb.linearVelocity, Vector3.up).sqrMagnitude : 0f;

            // ~0.15s sprint grace period keeps initial takeoff from standstill responsive;
            // after 0.15s, require physical movement so stamina does not drain when blocked by walls/colliders.
            if (PlayerLocomotionMath.ShouldDrainSprintStamina(isRunning, sprintDuration, horizontalVelSqr) && playerStats != null)
            {
                playerStats.UseStamina(playerStats.staminaDrainRate * Time.deltaTime);
            }
        }
        else
        {
            sprintDuration = 0f;
        }

        // 5. Synchronize Animator parameters naturally
        if (animator != null)
        {
            animator.SetBool(AnimIsAttacking, isAttacking);
            if (isAttacking)
            {
                animator.SetBool(AnimSprinting, false);
                animator.SetBool(AnimGrounded, true); // Keep Grounded true while attacking so AirBorn does not interrupt the swing
                animator.SetFloat(AnimVel, isMoving ? 0.3f : 0f);
            }
            else
            {
                isInAttackRecovery = false;
                if (HasAnimatorParameter(animator, "InAttackRecovery", AnimatorControllerParameterType.Bool))
                    animator.SetBool(AnimInAttackRecovery, false);

                // Use actual horizontal speed so footsteps stay synchronized without sliding
                Vector3 horizVel = rb != null ? new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z) : Vector3.zero;
                float currentSpeed = horizVel.magnitude;
                float targetSpeed = PlayerLocomotionMath.ComputeAnimatorNormalizedSpeed(
                    isMoving, isRunning, currentSpeed, walkSpeed, runSpeed);

                // Use 0.12f dampTime for smooth speed and footstep transitions
                animator.SetFloat(AnimVel, targetSpeed, 0.12f, Time.deltaTime);
                animator.SetBool(AnimGrounded, isGrounded || isDodging);
                // Idle active when there is no movement input and body velocity has slowed down
                bool isIdleNow = !isMoving && currentSpeed < 0.25f;
                animator.SetBool(AnimIdle, isIdleNow);

                // Sync weapon-held state (optional, only if parameter exists in Animator Controller)
                bool hasWeapon = (playerEquipment != null && playerEquipment.IsHoldingWeapon);
                if (HasAnimatorParameter(animator, "HasWeapon", AnimatorControllerParameterType.Bool))
                {
                    animator.SetBool(AnimHasWeapon, hasWeapon);
                }

                // Idle fidget: ONLY when holding a weapon and idle for > 9 seconds
                if (isIdleNow && hasWeapon && HasAnimatorParameter(animator, "LookAround", AnimatorControllerParameterType.Trigger))
                {
                    idleFidgetTimer += Time.deltaTime;
                    if (idleFidgetTimer > 9.0f)
                    {
                        idleFidgetTimer = 0f;
                        if (isGrounded && !isAttacking)
                        {
                            animator.SetTrigger(AnimLookAround);
                        }
                    }
                }
                else
                {
                    idleFidgetTimer = 0f;
                }
                animator.SetBool(AnimSprinting, isRunning && currentSpeed > walkSpeed * 0.8f);
            }
        }
    }

    private bool _stepUpActiveLastTick;

    // Step-Up: smoothly lift the character over low vertical risers without snapping on walkable ramps
    private void HandleStepUp(Vector3 moveDir)
    {
        if (moveDir.sqrMagnitude < 0.001f || playerCollider == null || rb == null || rb.isKinematic) return;
        if (!isGrounded) return;

        float radius = playerCollider.radius;
        float checkDist = radius + 0.2f;
        Vector3 basePos = rb.position;

        // 1. Check for a low vertical obstacle ahead near feet (ignore walkable slopes)
        Vector3 lowOrigin = basePos + Vector3.up * 0.05f;
        int stepMask = FarmBeware.Core.Runtime.NonAllocPhysics.GetGameplayRaycastMask();
        if (!Physics.Raycast(lowOrigin, moveDir, out RaycastHit lowHit, checkDist,
            stepMask, QueryTriggerInteraction.Ignore))
            return;

        if (lowHit.collider == playerCollider
            || lowHit.collider.transform.IsChildOf(transform)
            || (lowHit.rigidbody != null && !lowHit.rigidbody.isKinematic)
            || lowHit.normal.y >= 0.55f)
            return;

        // Ensure obstacle is low enough (not a tall wall)
        float obstacleTopY = lowHit.collider.bounds.max.y;
        float stepDelta = obstacleTopY - basePos.y;
        if (stepDelta <= 0.01f || stepDelta > stepUpHeight) return;

        // 2. Check headroom strictly above the step surface
        Vector3 aboveStepOrigin = basePos + Vector3.up * (stepDelta + radius * 0.9f + 0.05f) + moveDir * checkDist;
        if (Physics.CheckSphere(aboveStepOrigin, radius * 0.9f,
            stepMask, QueryTriggerInteraction.Ignore))
            return;

        // 3. Drive step-up via gravity-compensated velocity instead of mixing MovePosition with linearVelocity
        float dt = Time.fixedDeltaTime;
        float liftDist = Mathf.MoveTowards(basePos.y, basePos.y + stepDelta, stepUpSpeed * dt) - basePos.y;
        if (liftDist <= 0.001f) return;

        float stepVelY = (liftDist / dt) + (-Physics.gravity.y * dt);
        rb.linearVelocity = new Vector3(rb.linearVelocity.x, Mathf.Max(rb.linearVelocity.y, stepVelY), rb.linearVelocity.z);
        _stepUpActiveLastTick = true;
    }

    void FixedUpdate()
    {
        if (rb == null || rb.isKinematic) return;

        bool wasSteppingUp = _stepUpActiveLastTick;
        _stepUpActiveLastTick = false;

        // Input lock: halt movement physics when locked or planting seeds
        if (isInputLocked || isPlanting)
        {
            float vy = (wasSteppingUp && !isJumping && rb.linearVelocity.y > 0f) ? 0f : rb.linearVelocity.y;
            rb.linearVelocity = new Vector3(0f, vy, 0f);
            return;
        }

        // During dodge roll, drive obstacle check, wall slide, velocity, and step-up in FixedUpdate
        if (isDodging)
        {
            float speedScale = PlayerLocomotionMath.ComputeDodgeVelocityScale(dodgeElapsed, dodgeDuration);
            if (!EvaluateDodgeObstacleSlide(speedScale))
            {
                float vyStop = (wasSteppingUp && !isJumping && rb.linearVelocity.y > 0f) ? 0f : rb.linearVelocity.y;
                rb.linearVelocity = new Vector3(0f, vyStop, 0f);
                EndDodge();
                return;
            }

            rb.linearVelocity = new Vector3(dodgeRollDirection.x * dodgeSpeed * speedScale, rb.linearVelocity.y, dodgeRollDirection.z * dodgeSpeed * speedScale);
            HandleStepUp(dodgeRollDirection);

            if (wasSteppingUp && !_stepUpActiveLastTick && !isJumping && rb.linearVelocity.y > 0f)
            {
                rb.linearVelocity = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);
            }

            dodgeElapsed += Time.fixedDeltaTime;
            if (dodgeElapsed >= dodgeDuration)
            {
                EndDodge();
            }
            return;
        }

        // Auto-expire stale wall contact (guarantees zero-leak if colliders despawn or pooling occurs)
        if (isTouchingWall && (Time.fixedTime - lastWallContactTime > Time.fixedDeltaTime * 1.5f))
        {
            isTouchingWall = false;
            contactWallNormal = Vector3.zero;
        }

        // During skill leap, let physics momentum carry the character forward
        if (isSkillLeaping)
        {
            return;
        }

        // During attack micro-lunge, drive smooth tapering forward momentum
        if (_lungeTimer > 0f && rb != null)
        {
            _lungeTimer = Mathf.Max(0f, _lungeTimer - Time.fixedDeltaTime);
            float speedScale = PlayerLocomotionMath.ComputeLungeVelocityScale(_lungeTimer, _lungeDuration);
            Vector3 lungeVel = _lungeDirection * (_lungeSpeed * speedScale);
            rb.linearVelocity = new Vector3(lungeVel.x, rb.linearVelocity.y, lungeVel.z);
            rb.angularVelocity = Vector3.zero;
            return;
        }

        // Preserve vertical velocity component (gravity/jump)
        Vector3 currentHorizontalVel = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);
        Vector3 targetHorizontalVel = Vector3.zero;

        if (inputVector.magnitude >= 0.1f)
        {
            Vector3 moveDirection = GetCameraRelativeDirection(inputVector);
            float speedMultiplier = buffManager != null ? buffManager.GetSpeedMultiplier() : 1f;
            speedMultiplier *= GetArmorMoveSpeedMultiplier();
            var weaponUpgrade = ResolveWeaponUpgradeState();
            if (weaponUpgrade != null)
            {
                var specMods = FeaturesWorkbench.Core.EquipmentUpgradeEvaluator.EvaluateSpecializationCombatModifiers(
                    weaponUpgrade.activeSpecialization,
                    weaponUpgrade.specializationNodeLevel);
                if (specMods.MoveSpeedBonus > 0f)
                {
                    speedMultiplier *= (1f + specMods.MoveSpeedBonus); // Sweet Potato Lv.2+: +10% Movement Speed
                }
            }

            float maxSpeed = PlayerLocomotionMath.ComputeEffectiveMoveSpeed(
                walkSpeed, runSpeed, isRunning, isAttacking, attackMoveSpeedMultiplier, speedMultiplier);
            Vector3 desiredMove = moveDirection;

            // 1. Wall sliding via active physics contact
            if (isTouchingWall)
            {
                desiredMove = PlayerLocomotionMath.ProjectWallSlideDirection(desiredMove, contactWallNormal, zeroOnPerpendicular: false);
            }

            // 2. Predictive wall sliding via forward CapsuleCast (prevents snagging before static wall contact)
            if (playerCollider != null)
            {
                float halfHeight = Mathf.Max(playerCollider.height * 0.5f - playerCollider.radius, 0f);
                Vector3 p1 = transform.position + playerCollider.center + Vector3.up * halfHeight;
                Vector3 p2 = transform.position + playerCollider.center - Vector3.up * Mathf.Max(halfHeight - 0.1f, 0f);
                float radius = playerCollider.radius;
                float castDist = maxSpeed * Time.fixedDeltaTime + 0.15f;
                if (_wallSlideMask == 0)
                {
                    _wallSlideMask = (1 << LayerMask.NameToLayer("Wall")) | (1 << LayerMask.NameToLayer("Default"));
                }

                // Pass 1: Detect and deflect movement along the first wall
                if (Physics.CapsuleCast(p1, p2, radius * 0.90f, desiredMove, out RaycastHit hit, castDist, _wallSlideMask, QueryTriggerInteraction.Ignore))
                {
                    if (hit.collider != playerCollider && !hit.transform.IsChildOf(transform) && (hit.rigidbody == null || hit.rigidbody.isKinematic) && hit.distance > 0.01f)
                    {
                        float wallAngle = Vector3.Angle(hit.normal, Vector3.up);
                        if (wallAngle > 50f && wallAngle < 130f)
                        {
                            desiredMove = PlayerLocomotionMath.ProjectWallSlideDirection(desiredMove, hit.normal, zeroOnPerpendicular: false);

                            // Pass 2: Check for a second wall when wedged in a corner
                            if (Physics.CapsuleCast(p1, p2, radius * 0.90f, desiredMove, out RaycastHit hitCorner, castDist * 0.5f, _wallSlideMask, QueryTriggerInteraction.Ignore))
                            {
                                if (hitCorner.collider != playerCollider && !hitCorner.transform.IsChildOf(transform) && (hitCorner.rigidbody == null || hitCorner.rigidbody.isKinematic) && hitCorner.distance > 0.01f)
                                {
                                    float cornerAngle = Vector3.Angle(hitCorner.normal, Vector3.up);
                                    if (cornerAngle > 50f && cornerAngle < 130f)
                                    {
                                        desiredMove = PlayerLocomotionMath.ProjectWallSlideDirection(desiredMove, hitCorner.normal, zeroOnPerpendicular: true);
                                    }
                                }
                            }
                        }
                    }
                }
            }

            // Dampen speed on sharp turns (>90 degrees) for grounded rotational inertia
            float turnSpeedFactor = PlayerLocomotionMath.ComputeTurnSpeedDampening(transform.forward, desiredMove);

            targetHorizontalVel = desiredMove * (maxSpeed * turnSpeedFactor);

            // Step-Up: automatically climb low steps without invisible walls
            HandleStepUp(desiredMove);

            // Rotate character toward movement or wall-slide direction (restrict turning during active swing frames for commitment)
            if (desiredMove.sqrMagnitude > 0.001f)
            {
                Vector3 lookEuler = Quaternion.LookRotation(desiredMove).eulerAngles;
                Quaternion targetRotation = Quaternion.Euler(0f, lookEuler.y, 0f);
                bool inActiveSwing = isAttacking && playerEquipment != null && playerEquipment.IsInActiveSwingWindow;
                float activeTurnSpeed = inActiveSwing ? 3f : (isAttacking ? attackTurnSpeed : turnSpeed);
                rb.MoveRotation(Quaternion.Slerp(rb.rotation, targetRotation, activeTurnSpeed * Time.fixedDeltaTime));
            }
        }

        // Apply smooth inertial acceleration / deceleration
        float accelRate;
        if (isGrounded)
        {
            accelRate = (targetHorizontalVel.sqrMagnitude > 0.001f) ? acceleration : deceleration;
        }
        else
        {
            accelRate = airControl;
        }

        Vector3 newHorizontalVel = Vector3.MoveTowards(currentHorizontalVel, targetHorizontalVel, accelRate * Time.fixedDeltaTime);
        float finalVelY = (wasSteppingUp && !_stepUpActiveLastTick && !isJumping && rb.linearVelocity.y > 0f) ? 0f : rb.linearVelocity.y;
        rb.linearVelocity = new Vector3(newHorizontalVel.x, finalVelY, newHorizontalVel.z);

        // Dampen residual angular velocity
        rb.angularVelocity = Vector3.zero;
    }

    void OnCollisionEnter(Collision collision)
    {
        ProcessWallCollision(collision);
    }

    void OnCollisionStay(Collision collision)
    {
        ProcessWallCollision(collision);
    }

    private void ProcessWallCollision(Collision collision)
    {
        // Ignore dynamic objects (enemies, projectiles, loot) - wall sliding applies only to static walls/environment geometry
        if (collision.collider == null || collision.collider.isTrigger) return;
        if (collision.rigidbody != null && !collision.rigidbody.isKinematic) return;
        if (collision.gameObject.TryGetComponent<FeaturesCombat.EnemyBase>(out _)) return;

        Vector3 combinedNormal = Vector3.zero;
        int count = 0;

        for (int i = 0; i < collision.contactCount; i++)
        {
            Vector3 normal = collision.GetContact(i).normal;
            float angle = Vector3.Angle(normal, Vector3.up);
            if (angle > 50f && angle < 130f)
            {
                normal.y = 0f;
                combinedNormal += normal.normalized;
                count++;
            }
        }

        if (count > 0)
        {
            contactWallNormal = (combinedNormal / count).normalized;
            isTouchingWall = true;
            lastWallContactTime = Time.fixedTime;
        }
    }

    void OnCollisionExit(Collision collision)
    {
        isTouchingWall = false;
        contactWallNormal = Vector3.zero;
    }

}