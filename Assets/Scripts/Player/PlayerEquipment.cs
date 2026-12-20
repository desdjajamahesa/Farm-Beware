using System.Collections;
using FarmBeware.Core.Runtime;
using FarmBeware.Player.Core;
using FeaturesCombat.Core.PureLogic;
using FeaturesCombat.Melee;
using UnityEngine;

/// <summary>
/// Thin Unity adapter for the player's held weapon/equipment visuals, attack execution, and hitboxes.
/// Delegates loadout slot validation, weapon descriptors, combat state lookup, and melee math to FarmBeware.Player.Core.
/// </summary>
public partial class PlayerEquipment : MonoBehaviour, IGoldenRicochetHandler, IEquipmentUseCallbacks
{
    [SerializeField] private Transform handSocket;
    [Header("Pengaturan Animasi Equip & Attack")]
    [Tooltip("Nama Trigger parameter di Animator Controller untuk serangan pedang (misal: \"Attack\", \"Slash\").")]
    [SerializeField] private string attackTriggerName = "Attack";
    [Tooltip("Jumlah konsumsi stamina saat melakukan serangan.")]
    [SerializeField] private float attackStaminaCost = 15f;
    [Tooltip("Jika dicentang, animasi serang tetap berjalan meskipun pemain sedang tidak memegang senjata (tangan kosong).")]
    [SerializeField] private bool allowBareHandsAttack = true;
    [Header("Pengaturan Animasi Serangan")]
    [Tooltip("Kecepatan pemutaran animasi serangan di Animator (1 = normal baseline). Nilai 1.0 memberikan ritme serangan yang terbaca, natural, dan terkalibrasi.")]
    [Range(0.5f, 3.5f)]
    [SerializeField] private float attackAnimationSpeed = 1.0f;
    public float AttackAnimationSpeed => attackAnimationSpeed;

    [Header("Pengaturan Kombo Serangan (Mixamo)")]
    [Tooltip("Waktu maksimal (detik) antar klik untuk melanjutkan ke pukulan kombo berikutnya sebelum reset.")]
    [SerializeField] private float comboResetWindow = 1.8f;
    public float ComboResetWindow
    {
        get => comboResetWindow;
        set { comboResetWindow = value; if (combatStateMachine != null) combatStateMachine.ComboResetWindow = value; }
    }
    [Tooltip("Pengali damage untuk masing-masing pukulan kombo: Hit 1, Hit 2, Hit 3 (Finisher).")]
    [SerializeField] private float[] comboDamageMultipliers = new float[] { 1.0f, 1.2f, 1.5f };
    [Tooltip("Biaya stamina per pukulan kombo: Hit 1, Hit 2, Hit 3.")]
    [SerializeField] private float[] comboStaminaCosts = new float[] { 10f, 10f, 15f };

    [Header("Swing & Trail Timing Configuration")]
    [SerializeField] private float combo1SwingDelay = 0.12f;
    [SerializeField] private float combo1SwingDuration = 0.16f;
    [SerializeField] private float combo2SwingDelay = 0.20f;
    [SerializeField] private float combo2SwingDuration = 0.22f;
    [SerializeField] private float combo3SwingDelay = 0.18f;
    [SerializeField] private float combo3SwingDuration = 0.48f;
    [SerializeField] private float combo4SwingDelay = 0.20f;
    [SerializeField] private float combo4SwingDuration = 0.45f;
    [SerializeField] private float heavySwingDelay = 0.25f;
    [SerializeField] private float heavySwingDuration = 0.70f;
    [SerializeField] private float[] heavyStepSwingDelays = new float[] { 0.28f, 0.12f, 0.38f, 0.40f };
    [SerializeField] private float[] heavyStepSwingDurations = new float[] { 0.28f, 0.24f, 0.26f, 0.28f };

    [Header("Pengaturan Jurus Spesial (Leap Strike)")]
    [SerializeField] private string skillTriggerName = "SkillAttack";
    [SerializeField] private float skillStaminaCost = 25f;
    [SerializeField] private float skillDamageMultiplier = 2.0f;
    [SerializeField] private float skillHitRange = 2.5f;
    [SerializeField] private float skillKnockback = 8.0f;

    [Header("Pengaturan Audio Serangan Senjata")]
    [SerializeField] private AudioSource weaponAudioSource;
    [SerializeField] private AudioClip swingLightClip;
    [SerializeField] private AudioClip swingMediumClip;
    [SerializeField] private AudioClip swingHeavyClip;
    [SerializeField] private AudioClip swingDashClip;
    [SerializeField] private AudioClip swingSkillClip;
    [SerializeField] private AudioClip swingPunchClip;
    [Range(0f, 1f)]
    [SerializeField] private float swingAudioVolume = 0.85f;

    [Header("Combat Occlusion / Line-of-Sight")]
    [SerializeField] private LayerMask obstacleLayerMask;
    [SerializeField] private LayerMask enemyLayerMask;

    [Header("Pengaturan Hit Range & Indikator Lingkaran")]
    [Range(0.5f, 5.0f)]
    [SerializeField] private float attackHitRange = 1.8f;
    [SerializeField] private RangeIndicatorVisibility rangeIndicatorMode = RangeIndicatorVisibility.WhenHoldingWeapon;
    [SerializeField] private Color rangeIndicatorColor = new Color(0.2f, 0.8f, 1f, 0.45f);
    [SerializeField] private Color attackPulseColor = new Color(1f, 0.4f, 0.15f, 0.9f);
    [Range(0.01f, 0.2f)]
    [SerializeField] private float indicatorLineWidth = 0.05f;
    [SerializeField] private float groundYOffset = 0.04f;
    [SerializeField] private bool showGizmos = true;

    public enum RangeIndicatorVisibility { WhenHoldingWeapon, Always, OnlyDuringAttack, Disabled }

    private int currentComboIndex;
    private int currentHeavyComboIndex;
    private float lastAttackTime = -999f;
    private bool isExecutingSkill;
    private bool _awaitingAnimatorEntry;
    private float _lastAnimatorTriggerTime = -999f;
    private const float AnimatorEntryTimeoutSec = 0.30f;

    private readonly MeleeCombatStateMachine combatStateMachine = new MeleeCombatStateMachine();
    private readonly EquipmentUseDispatcher _useDispatcher = new EquipmentUseDispatcher();
    private readonly Collider[] _hitBuffer = new Collider[64];
    private readonly FeaturesCombat.IDamageable[] _damagedTargetsBuffer = new FeaturesCombat.IDamageable[64];
    private static readonly Collider[] _shockwaveBuffer = new Collider[16];
    private int _damagedTargetsCount;

    private GameObject currentWeaponModel;
    private FeaturesCombat.Adapters.WeaponTrailController currentWeaponTrail;
    private FeaturesCombat.Adapters.WeaponTrailController bareHandsTrail;
    private InventoryComponent inventory;
    private Animator animator;
    private PlayerStats playerStats;
    private PlayerBuffManager buffManager;
    private Coroutine currentSwingCoroutine;

    private GameObject rangeIndicatorObj;
    private LineRenderer rangeLineRenderer;
    private Material indicatorMaterial;
    private Coroutine pulseCoroutine;
    private bool isCurrentlyPulsing;
    private bool _isCurrentSwingHeavy;
    private bool _lastAttackWasCrit;
    private float _lastGoldenRicochetTime = -999f;

    // Cached lazy DIP services & scene refs (cleared in OnDisable/OnDestroy)
    private CachedServiceRef<ITimeService> _timeService;
    private CachedServiceRef<FeaturesTime.IDayNightClockReader> _clockReader;
    private CachedServiceRef<TimeManager> _legacyTimeManager;
    private CachedServiceRef<FeaturesWorkbench.PlayerArmorUpgradeState> _armorStateRef;
    private CachedServiceRef<FeaturesWorkbench.PlayerWeaponUpgradeState> _weaponStateRef;
    private CachedServiceRef<PlayerStanceManager> _stanceManagerRef;
    private CachedServiceRef<PlayerUI.FloatingCombatTextManager> _combatTextRef;
    private CachedServiceRef<FeaturesCombat.Adapters.HitstopCoordinator> _hitstopRef;
    private CachedServiceRef<FeaturesCombat.Adapters.CombatHitVfxEngine> _hitVfxRef;
    private CachedServiceRef<FeaturesTime.Atmosphere.DayNightVolumeController> _volumeControllerRef;

    public const float EndPoseHoldNormalizedTime = 0.94f;
    public const float GoldenRicochetICD = 1.5f;

    public bool IsAwaitingAnimatorEntry => _awaitingAnimatorEntry;
    public bool LastAttackFailedDueToStamina { get; private set; }
    public MeleeCombatStateMachine CombatStateMachine => combatStateMachine;
    public int CurrentComboIndex => currentComboIndex;
    public int CurrentHeavyComboIndex => currentHeavyComboIndex;
    public bool IsExecutingSkill => isExecutingSkill;
    public bool IsHoldingWeapon => currentWeaponModel != null;
    public CombatPhase CurrentSwingPhase { get; private set; } = CombatPhase.Idle;
    public bool IsInActiveSwingWindow => CurrentSwingPhase == CombatPhase.Active;
    public bool IsInHeavyStartup => _isCurrentSwingHeavy && CurrentSwingPhase == CombatPhase.Startup;
    public float CurrentSwingElapsedSec { get; private set; }
    public CombatActionID CurrentCombatActionID => EquipmentLoadoutModel.MapCombatStateToActionId(
        combatStateMachine != null ? combatStateMachine.CurrentState : MeleeCombatState.Idle, isExecutingSkill);
    public float AttackDamageMultiplier => buffManager != null ? buffManager.GetAttackDamageMultiplier() : 1f;
    public float AttackSpeedMultiplier => buffManager != null ? buffManager.GetAttackSpeedMultiplier() : 1f;
    public float AttackHitRange => attackHitRange;
    public bool IsRangedWeaponEquipped => EquipmentLoadoutModel.DescribeWeapon(CurrentEquippedItem).IsRangedWeapon;

    public LayerMask EnemyLayerMask
    {
        get { if (enemyLayerMask.value == 0) enemyLayerMask = NonAllocPhysics.GetEnemyLayerMask(); return enemyLayerMask; }
        set => enemyLayerMask = value;
    }

    public LayerMask ObstacleLayerMask
    {
        get { if (obstacleLayerMask.value == 0) obstacleLayerMask = NonAllocPhysics.GetDefaultObstacleLayerMask(); return obstacleLayerMask; }
        set => obstacleLayerMask = value;
    }

    public void SetObstacleLayerMask(LayerMask mask) => ObstacleLayerMask = mask;
    public void NotifyAnimatorEnteredCurrentAttack() => _awaitingAnimatorEntry = false;
    public float GetChainReadyNormalizedTime() => CurrentCombatActionID == CombatActionID.Idle ? 0f : EndPoseHoldNormalizedTime;

    public void ResolveHeavyStepTiming(int heavyStepIndex, out float delay, out float duration)
    {
        delay = (heavyStepSwingDelays != null && heavyStepSwingDelays.Length > 0)
            ? heavyStepSwingDelays[Mathf.Clamp(heavyStepIndex, 0, heavyStepSwingDelays.Length - 1)]
            : heavySwingDelay;
        duration = (heavyStepSwingDurations != null && heavyStepSwingDurations.Length > 0)
            ? heavyStepSwingDurations[Mathf.Clamp(heavyStepIndex, 0, heavyStepSwingDurations.Length - 1)]
            : heavySwingDuration;
    }

    private void OnDestroy() => ClearCachedServices();

    private void ClearCachedServices()
    {
        _timeService.Clear(); _clockReader.Clear(); _legacyTimeManager.Clear();
        _armorStateRef.Clear(); _weaponStateRef.Clear(); _stanceManagerRef.Clear();
        _combatTextRef.Clear(); _hitstopRef.Clear(); _hitVfxRef.Clear(); _volumeControllerRef.Clear(); _itemCatalogRef.Clear();
    }

    private FeaturesWorkbench.PlayerArmorUpgradeState ResolveArmorUpgradeState() =>
        _armorStateRef.ResolveOrFallback(() =>
        {
            FeaturesWorkbench.PlayerArmorUpgradeState local = GetComponent<FeaturesWorkbench.PlayerArmorUpgradeState>();
            return local != null ? local : FeaturesWorkbench.PlayerArmorUpgradeState.Instance;
        });

    private FeaturesWorkbench.PlayerWeaponUpgradeState ResolveWeaponUpgradeState() =>
        _weaponStateRef.ResolveOrFallback(() =>
        {
            FeaturesWorkbench.PlayerWeaponUpgradeState inst = FeaturesWorkbench.PlayerWeaponUpgradeState.Instance;
            return inst != null ? inst : GetComponent<FeaturesWorkbench.PlayerWeaponUpgradeState>();
        });

    private PlayerStanceManager ResolveStanceManager() =>
        _stanceManagerRef.ResolveOrFallback(() =>
        {
            PlayerStanceManager local = GetComponent<PlayerStanceManager>();
            return local != null ? local : PlayerStanceManager.Instance;
        });

    private PlayerUI.FloatingCombatTextManager ResolveCombatText() =>
        _combatTextRef.ResolveOrFallback(() => PlayerUI.FloatingCombatTextManager.Instance);

    private bool ResolveIsInHitstop()
    {
        FeaturesCombat.Adapters.HitstopCoordinator c = _hitstopRef.ResolveOrFallback(() => FeaturesCombat.Adapters.HitstopCoordinator.Instance);
        return c != null && c.IsEntityInHitstop(gameObject);
    }

    private bool ResolveIsNight()
    {
        ITimeService ts = _timeService.Resolve();
        if (ts != null && ts.IsNight) return true;
        FeaturesTime.IDayNightClockReader cr = _clockReader.Resolve();
        if (cr != null && cr.CurrentPhase == FeaturesRendering.Lighting.EnvironmentPhase.Night) return true;
        TimeManager legacy = _legacyTimeManager.ResolveOrFallback(() => TimeManager.Instance);
        return legacy != null && legacy.currentPhase == TimeManager.DayPhase.Night;
    }

    private static T FindOnColliderOrParent<T>(Collider col) where T : class =>
        col == null ? null : (col.TryGetComponent<T>(out T direct) ? direct : col.GetComponentInParent<T>());

    private bool HasTargetBeenHit(FeaturesCombat.IDamageable target)
    {
        for (int i = 0; i < _damagedTargetsCount; i++) if (_damagedTargetsBuffer[i] == target) return true;
        return false;
    }

    private void RecordTargetHit(FeaturesCombat.IDamageable target)
    {
        if (_damagedTargetsCount < _damagedTargetsBuffer.Length) _damagedTargetsBuffer[_damagedTargetsCount++] = target;
    }

    public float GetArmorAttackSpeedMultiplier()
    {
        FeaturesWorkbench.PlayerArmorUpgradeState armorState = ResolveArmorUpgradeState();
        return armorState != null ? (1f + armorState.GetAggregatedArmorStats().TotalAttackSpeed) : 1f;
    }

    public float GetArmorCriticalChance()
    {
        FeaturesWorkbench.PlayerArmorUpgradeState armorState = ResolveArmorUpgradeState();
        return armorState != null ? armorState.GetAggregatedArmorStats().BonusCriticalChance : 0f;
    }

    private float ResolveAttackSpeedMultiplier(FeaturesWorkbench.PlayerWeaponUpgradeState upgradeState)
    {
        float atkSpd = buffManager != null ? buffManager.GetAttackSpeedMultiplier() : 1f;
        if (upgradeState != null)
        {
            var mods = FeaturesWorkbench.Core.EquipmentUpgradeEvaluator.EvaluateSpecializationCombatModifiers(
                upgradeState.activeSpecialization, upgradeState.specializationNodeLevel,
                isConsecutiveHit: currentComboIndex >= 2, isRecentDodge: playerStats != null && playerStats.IsRecentDodge);
            if (mods.AttackSpeedBonus > 0f) atkSpd *= (1f + mods.AttackSpeedBonus);
        }
        return atkSpd * GetArmorAttackSpeedMultiplier() * attackAnimationSpeed;
    }

    void IGoldenRicochetHandler.TryTriggerGoldenRicochet(Vector3 center, object excludeTarget) =>
        TryTriggerGoldenRicochet(center, excludeTarget as FeaturesCombat.IDamageable);

    public void TryTriggerGoldenRicochet(Vector3 center, FeaturesCombat.IDamageable excludeTarget = null)
    {
        FeaturesWorkbench.PlayerArmorUpgradeState armorState = ResolveArmorUpgradeState();
        if (armorState == null || !armorState.GetAggregatedArmorStats().CornSetBonus.HasGoldenRicochet) return;
        if (Time.time - _lastGoldenRicochetTime < GoldenRicochetICD) return;

        _lastGoldenRicochetTime = Time.time;
        if (playerStats == null) playerStats = GetComponent<PlayerStats>();
        if (playerStats != null) playerStats.RegenStamina(8f);

        int count = Physics.OverlapSphereNonAlloc(center, 3.5f, _shockwaveBuffer, EnemyLayerMask, QueryTriggerInteraction.Collide);
        FeaturesCombat.EnemyBase nearestEnemy = null;
        float bestDistSqr = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            Collider col = _shockwaveBuffer[i];
            if (col == null || col.gameObject == gameObject || col.transform.IsChildOf(transform)) continue;
            FeaturesCombat.EnemyBase enemy = FindOnColliderOrParent<FeaturesCombat.EnemyBase>(col);
            if (enemy == null || enemy.IsDead || ReferenceEquals(enemy, excludeTarget)) continue;

            float dSqr = (enemy.transform.position - center).sqrMagnitude;
            if (dSqr < bestDistSqr) { bestDistSqr = dSqr; nearestEnemy = enemy; }
        }

        if (nearestEnemy != null)
        {
            FeaturesWorkbench.PlayerWeaponUpgradeState upgradeState = ResolveWeaponUpgradeState();
            EquippedWeaponDescriptor wepDesc = EquipmentLoadoutModel.DescribeWeapon(CurrentEquippedItem);
            int baseDmg = upgradeState != null ? upgradeState.baseDamage : (wepDesc.IsWeapon ? wepDesc.BaseDamage : 22);
            int ricochetDmg = Mathf.Max(1, Mathf.RoundToInt(baseDmg * 0.35f));
            Vector3 dir = (nearestEnemy.transform.position - center).normalized;
            if (dir.sqrMagnitude < 0.01f) dir = transform.forward;
            nearestEnemy.MarkNextHitAsSpecEffect();
            nearestEnemy.TakeDamage(ricochetDmg, nearestEnemy.transform.position + Vector3.up * 0.6f, dir * 1.5f);

            PlayerUI.FloatingCombatTextManager fct = ResolveCombatText();
            if (fct != null) fct.SpawnEnemyDamage(nearestEnemy.transform.position + Vector3.up * 1.1f, ricochetDmg, isCrit: true, isSkill: true);
        }
    }

    public ItemData CurrentEquippedItem
    {
        get
        {
            PlayerStanceManager stance = ResolveStanceManager();
            bool isCombatActive = ResolveIsNight() || (stance != null && stance.IsInCombatStance);

            FeaturesWorkbench.PlayerArmorUpgradeState armorState = ResolveArmorUpgradeState();
            ItemData mainWep = armorState != null ? armorState.GetEquippedItem(EquipmentSlotType.MainWeapon) : null;
            bool isMainValid = mainWep != null && FeaturesWorkbench.PlayerWeaponUpgradeState.IsValidCombatWeapon(mainWep);
            ItemData stanceWep = isCombatActive && stance != null ? stance.GetActiveCombatWeapon() : null;

            ItemData hotbarItem = null;
            if (inventory == null) inventory = GetComponent<InventoryComponent>();
            if (inventory != null && inventory.selectedHotbarIndex >= 0 && inventory.selectedHotbarIndex < inventory.slots.Count)
            {
                InventorySlot slot = inventory.slots[inventory.selectedHotbarIndex];
                if (slot != null && !slot.IsEmpty) hotbarItem = slot.item;
            }

            return EquipmentLoadoutModel.ResolveActiveEquippedItem(isCombatActive, mainWep, isMainValid, stanceWep, hotbarItem);
        }
    }

    /// <summary>
    /// Resolves horizontal aim toward cursor and rotates character to face cursor target.
    /// </summary>
    public Vector3 ResolveCursorAimDirection(out Vector3 targetWorldPoint)
    {
        Vector3 fallbackForward = transform.forward.sqrMagnitude > 0.001f ? transform.forward.normalized : Vector3.forward;
        targetWorldPoint = transform.position + fallbackForward * 6f;

        Camera cam = CameraCacheUtility.Main;
        if (cam == null) return fallbackForward;

        Vector2 screenPos = Vector2.zero;
        bool hasScreenPos = false;
        if (UnityEngine.InputSystem.Mouse.current != null)
        {
            screenPos = UnityEngine.InputSystem.Mouse.current.position.ReadValue();
            hasScreenPos = true;
        }
#if ENABLE_LEGACY_INPUT_MANAGER
        else { screenPos = Input.mousePosition; hasScreenPos = true; }
#endif
        if (!hasScreenPos) return fallbackForward;

        Ray ray = cam.ScreenPointToRay(screenPos);
        Plane aimPlane = new Plane(Vector3.up, new Vector3(0f, transform.position.y + 0.55f, 0f));
        Vector3 hitPoint = targetWorldPoint;
        bool foundHit = false;

        if (Physics.Raycast(ray, out RaycastHit hitInfo, 250f, ~0, QueryTriggerInteraction.Ignore) &&
            hitInfo.transform != transform && !hitInfo.transform.IsChildOf(transform) &&
            hitInfo.collider.GetComponentInParent<FeaturesCombat.EnemyBase>() != null)
        {
            hitPoint = hitInfo.collider.bounds.center;
            foundHit = true;
        }
        if (!foundHit && aimPlane.Raycast(ray, out float enterDist) && enterDist > 0f)
        {
            hitPoint = ray.GetPoint(enterDist);
            foundHit = true;
        }
        if (!foundHit || !EquipmentLoadoutModel.ComputeFlatDirection(transform.position, hitPoint, out Vector3 aimDir)) return fallbackForward;

        targetWorldPoint = hitPoint;
        transform.rotation = Quaternion.LookRotation(aimDir, Vector3.up);
        return aimDir;
    }

    public bool IsAttackState(AnimatorStateInfo state)
    {
        string[] names = EquipmentLoadoutModel.AttackAnimatorStateNames;
        for (int i = 0; i < names.Length; i++) if (state.IsName(names[i])) return true;
        return false;
    }

    public bool IsAnimatorInExpectedCombatState(AnimatorStateInfo state)
    {
        if (combatStateMachine == null) return true;
        string[] expected = EquipmentLoadoutModel.GetExpectedAnimatorStateNames(combatStateMachine.CurrentState);
        if (expected == null) return true;
        for (int i = 0; i < expected.Length; i++) if (state.IsName(expected[i])) return true;
        return false;
    }

    private bool ResolveCombatStateProgress(out float normTime)
    {
        normTime = 1.0f;
        if (animator == null || animator.runtimeAnimatorController == null) return true;
        AnimatorStateInfo curr = animator.GetCurrentAnimatorStateInfo(0);
        bool inTrans = animator.IsInTransition(0);

        if (combatStateMachine.CurrentState != MeleeCombatState.Idle)
        {
            if (inTrans)
            {
                AnimatorStateInfo next = animator.GetNextAnimatorStateInfo(0);
                if (IsAnimatorInExpectedCombatState(next)) { _awaitingAnimatorEntry = false; return false; }
                if (IsAnimatorInExpectedCombatState(curr))
                {
                    _awaitingAnimatorEntry = false;
                    if (!IsAttackState(next)) { normTime = Mathf.Max(curr.normalizedTime, 1.0f); return true; }
                    normTime = curr.normalizedTime;
                    return normTime >= GetChainReadyNormalizedTime();
                }
                if (IsAttackState(curr) || IsAttackState(next)) return false;
            }
            else
            {
                if (IsAnimatorInExpectedCombatState(curr))
                {
                    _awaitingAnimatorEntry = false;
                    normTime = curr.normalizedTime;
                    return normTime >= GetChainReadyNormalizedTime();
                }
                if (IsAttackState(curr)) return false;
            }

            if (_awaitingAnimatorEntry)
            {
                if ((Time.time - _lastAnimatorTriggerTime) < AnimatorEntryTimeoutSec) return false;
                _awaitingAnimatorEntry = false;
                combatStateMachine.ResetToIdle();
            }
            return true;
        }

        _awaitingAnimatorEntry = false;
        if (IsAttackState(curr) && !inTrans) normTime = curr.normalizedTime;
        return true;
    }

    private bool EnsureAnimatorReadyForAttack()
    {
        LastAttackFailedDueToStamina = false;
        if (animator == null) animator = GetComponentInChildren<Animator>();
        return !isExecutingSkill;
    }

    private bool HasSufficientStamina(float staminaCost)
    {
        if (playerStats == null) playerStats = GetComponent<PlayerStats>();
        if (playerStats != null && (playerStats.currentStamina < staminaCost || playerStats.IsExhausted))
        {
            LastAttackFailedDueToStamina = true;
            return false;
        }
        return true;
    }

    private void MarkAnimatorAttackTriggered()
    {
        _awaitingAnimatorEntry = (animator != null && animator.runtimeAnimatorController != null);
        _lastAnimatorTriggerTime = Time.time;
    }

    private void PrepareAnimatorForChainIfInAttack()
    {
        if (animator == null || animator.runtimeAnimatorController == null) return;
        AnimatorStateInfo curr = animator.GetCurrentAnimatorStateInfo(0);
        if (IsAttackState(curr) && PlayerControl.HasAnimatorParameter(animator, "InAttackRecovery", AnimatorControllerParameterType.Bool))
        {
            animator.SetBool("InAttackRecovery", true);
        }
    }

    private bool CanAllowBareHandsForItem(ItemData item) =>
        allowBareHandsAttack && !EquipmentLoadoutModel.IsFarmingTool(item);

    public bool TryPerformAttack()
    {
        if (!EnsureAnimatorReadyForAttack() || !ResolveCombatStateProgress(out float normTime)) return false;
        ItemData item = CurrentEquippedItem;
        bool allowBareHands = CanAllowBareHandsForItem(item);
        EquippedWeaponDescriptor weapon = EquipmentLoadoutModel.DescribeWeapon(item);
        if (!_useDispatcher.CanHandle(in weapon, EquipmentAttackKind.Light, allowBareHands))
        {
            Debug.Log(item == null ? "[PlayerEquipment] Cannot attack: empty hands." : $"[PlayerEquipment] Item '{item.itemName}' is not a weapon; attack denied.");
            return false;
        }

        if (playerStats == null) playerStats = GetComponent<PlayerStats>();
        bool hasRiposte = playerStats != null && playerStats.DefenseEvaluator != null && playerStats.DefenseEvaluator.IsRiposteWindowActive;
        int predictedStep = 0;
        if (combatStateMachine != null && (Time.time - combatStateMachine.LastAttackTime) <= combatStateMachine.ComboResetWindow)
        {
            if (combatStateMachine.CurrentState == MeleeCombatState.Light1) predictedStep = 1;
            else if (combatStateMachine.CurrentState == MeleeCombatState.Light2) predictedStep = 2;
        }

        float expectedCost = hasRiposte ? 0f : ((comboStaminaCosts != null && predictedStep < comboStaminaCosts.Length) ? comboStaminaCosts[predictedStep] : attackStaminaCost);
        if (!hasRiposte && !HasSufficientStamina(expectedCost)) { Debug.Log("[PlayerEquipment] Insufficient stamina to attack!"); return false; }
        if (!combatStateMachine.TryTriggerLight(Time.time, normTime, out _, out int comboStep)) return false;

        currentComboIndex = comboStep;
        bool isRiposte = playerStats != null && playerStats.DefenseEvaluator != null && playerStats.DefenseEvaluator.TryConsumeRiposte();
        float staminaCost = isRiposte ? 0f : ((comboStaminaCosts != null && currentComboIndex < comboStaminaCosts.Length) ? comboStaminaCosts[currentComboIndex] : attackStaminaCost);
        bool is360 = (currentComboIndex >= 2) || isRiposte;
        var ctx = new EquipmentUseContext(in weapon, EquipmentAttackKind.Light, staminaCost, isRiposte, allowBareHands, currentComboIndex, currentHeavyComboIndex, is360, is360 ? attackHitRange * 1.15f : attackHitRange, is360);
        return _useDispatcher.TryDispatch(in ctx, this);
    }

    public bool TryPerformBranchingHeavyFinisher()
    {
        if (!EnsureAnimatorReadyForAttack() || !ResolveCombatStateProgress(out float normTime)) return false;
        ItemData item = CurrentEquippedItem;
        bool allowBareHands = CanAllowBareHandsForItem(item);
        EquippedWeaponDescriptor weapon = EquipmentLoadoutModel.DescribeWeapon(item);
        if (!_useDispatcher.CanHandle(in weapon, EquipmentAttackKind.HeavyFinisher, allowBareHands)) return false;

        float staminaCost = attackStaminaCost * 1.4f;
        if (!HasSufficientStamina(staminaCost)) return false;
        if (!combatStateMachine.TryTriggerHeavyFinisher(Time.time, normTime, out _)) return false;

        currentComboIndex = 3;
        currentHeavyComboIndex = combatStateMachine.HeavyComboIndex;
        var ctx = new EquipmentUseContext(in weapon, EquipmentAttackKind.HeavyFinisher, staminaCost, false, allowBareHands, currentComboIndex, currentHeavyComboIndex, true, attackHitRange * 1.25f, true);
        return _useDispatcher.TryDispatch(in ctx, this);
    }

    public bool TryPerformHeavyAttack(float chargeRatio = 1.0f)
    {
        if (!EnsureAnimatorReadyForAttack()) return false;
        ItemData item = CurrentEquippedItem;
        bool allowBareHands = CanAllowBareHandsForItem(item);
        EquippedWeaponDescriptor weapon = EquipmentLoadoutModel.DescribeWeapon(item);
        if (!_useDispatcher.CanHandle(in weapon, EquipmentAttackKind.Heavy, allowBareHands)) return false;

        float staminaCost = attackStaminaCost * 1.6f;
        if (!HasSufficientStamina(staminaCost)) { Debug.Log("[PlayerEquipment] Stamina not enough for heavy strike!"); combatStateMachine.ResetToIdle(); return false; }

        combatStateMachine.ReleaseHeavy(Time.time, out _);
        currentComboIndex = 3;
        currentHeavyComboIndex = combatStateMachine.HeavyComboIndex;
        var ctx = new EquipmentUseContext(in weapon, EquipmentAttackKind.Heavy, staminaCost, false, allowBareHands, currentComboIndex, currentHeavyComboIndex, true, attackHitRange * 1.3f, false);
        return _useDispatcher.TryDispatch(in ctx, this);
    }

    public bool TryPerformHeavyChainAttack()
    {
        if (!EnsureAnimatorReadyForAttack() || !ResolveCombatStateProgress(out float normTime)) return false;
        ItemData item = CurrentEquippedItem;
        bool allowBareHands = CanAllowBareHandsForItem(item);
        EquippedWeaponDescriptor weapon = EquipmentLoadoutModel.DescribeWeapon(item);
        if (!_useDispatcher.CanHandle(in weapon, EquipmentAttackKind.HeavyChain, allowBareHands)) return false;

        float staminaCost = attackStaminaCost * 1.4f;
        if (!HasSufficientStamina(staminaCost) || !combatStateMachine.TryTriggerHeavyChain(Time.time, normTime, out _, out int heavyStep)) return false;

        currentComboIndex = 3;
        currentHeavyComboIndex = heavyStep;
        var ctx = new EquipmentUseContext(in weapon, EquipmentAttackKind.HeavyChain, staminaCost, false, allowBareHands, currentComboIndex, currentHeavyComboIndex, true, attackHitRange * 1.3f, currentHeavyComboIndex >= 3);
        return _useDispatcher.TryDispatch(in ctx, this);
    }

    public bool TryPerformDashAttack()
    {
        if (!EnsureAnimatorReadyForAttack()) return false;
        ItemData item = CurrentEquippedItem;
        bool allowBareHands = CanAllowBareHandsForItem(item);
        EquippedWeaponDescriptor weapon = EquipmentLoadoutModel.DescribeWeapon(item);
        if (!_useDispatcher.CanHandle(in weapon, EquipmentAttackKind.Dash, allowBareHands)) return false;

        float staminaCost = attackStaminaCost * 1.2f;
        if (!HasSufficientStamina(staminaCost))
        {
            Debug.Log("[PlayerEquipment] Stamina not enough for dash attack!");
            if (combatStateMachine != null && combatStateMachine.CurrentState == MeleeCombatState.Idle) combatStateMachine.ResetToIdle();
            return false;
        }

        if (!combatStateMachine.TryTriggerDashAttack(Time.time)) return false;

        var ctx = new EquipmentUseContext(in weapon, EquipmentAttackKind.Dash, staminaCost, false, allowBareHands, 1, currentHeavyComboIndex, false, attackHitRange * 1.25f, false);
        return _useDispatcher.TryDispatch(in ctx, this);
    }

    public bool TryPerformSkillAttack()
    {
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (isExecutingSkill) return false;
        if (animator != null && IsAttackState(animator.GetCurrentAnimatorStateInfo(0)) && animator.GetCurrentAnimatorStateInfo(0).normalizedTime < 0.40f) return false;
        ItemData item = CurrentEquippedItem;
        bool allowBareHands = CanAllowBareHandsForItem(item);
        EquippedWeaponDescriptor weapon = EquipmentLoadoutModel.DescribeWeapon(item);
        if (!_useDispatcher.CanHandle(in weapon, EquipmentAttackKind.Skill, allowBareHands))
        {
            Debug.Log(item == null ? "[PlayerEquipment] Cannot execute skill: empty hands." : $"[PlayerEquipment] Item '{item.itemName}' is not a weapon; skill strike denied.");
            return false;
        }

        if (!HasSufficientStamina(skillStaminaCost)) { Debug.Log("[PlayerEquipment] Insufficient stamina for skill strike!"); return false; }

        var ctx = new EquipmentUseContext(in weapon, EquipmentAttackKind.Skill, skillStaminaCost, false, allowBareHands, 0, currentHeavyComboIndex, true, skillHitRange, true);
        return _useDispatcher.TryDispatch(in ctx, this);
    }

    void IEquipmentUseCallbacks.ConsumeAttackStamina(float amount)
    {
        if (amount > 0f && playerStats != null) playerStats.UseStamina(amount);
    }

    bool IEquipmentUseCallbacks.ExecuteRangedUse(in EquipmentUseContext context)
    {
        if (context.Kind == EquipmentAttackKind.Dash) currentComboIndex = 1;
        else if (context.Kind == EquipmentAttackKind.Skill) currentComboIndex = 0;

        bool isHeavyVolley = context.Kind == EquipmentAttackKind.Heavy || context.Kind == EquipmentAttackKind.HeavyFinisher || context.Kind == EquipmentAttackKind.HeavyChain;
        if (context.Kind != EquipmentAttackKind.Light && context.Kind != EquipmentAttackKind.HeavyFinisher) lastAttackTime = Time.time;
        ExecuteRangedWeaponVolley(context.Weapon, isHeavyVolley, context.Kind == EquipmentAttackKind.Skill, context.IsRiposte);
        return true;
    }

    bool IEquipmentUseCallbacks.ExecuteMeleeUse(in EquipmentUseContext context)
    {
        if (context.Kind == EquipmentAttackKind.Light && (animator == null || string.IsNullOrEmpty(attackTriggerName))) return false;
        FeaturesWorkbench.PlayerWeaponUpgradeState upgradeState = ResolveWeaponUpgradeState();
        float atkSpd = ResolveAttackSpeedMultiplier(upgradeState);

        if (animator != null)
        {
            animator.speed = atkSpd;
            if (context.Kind != EquipmentAttackKind.Dash) PrepareAnimatorForChainIfInAttack();
            animator.ResetTrigger(attackTriggerName);
            animator.ResetTrigger("HeavyAttack");
            animator.SetInteger("ComboIndex", context.ComboIndex);
            if (context.Kind == EquipmentAttackKind.Light || context.Kind == EquipmentAttackKind.Dash) animator.SetTrigger(attackTriggerName);
            else { animator.SetInteger("HeavyComboIndex", context.HeavyComboIndex); animator.SetTrigger("HeavyAttack"); }
            MarkAnimatorAttackTriggered();
        }

        lastAttackTime = Time.time;
        ((IEquipmentUseCallbacks)this).ConsumeAttackStamina(context.StaminaCost);

        bool isHeavyKind = context.Kind != EquipmentAttackKind.Light;
        int baseDmg = context.Weapon.IsWeapon ? (upgradeState != null ? upgradeState.baseDamage : context.Weapon.BaseDamage) : 8;
        float baseKb = context.Weapon.IsWeapon ? (upgradeState != null ? upgradeState.baseKnockback : context.Weapon.KnockbackForce) : (isHeavyKind ? 4.0f : 3.5f);
        FeaturesWorkbench.Core.SpecializationCombatModifiers specMods = (isHeavyKind && upgradeState != null)
            ? FeaturesWorkbench.Core.EquipmentUpgradeEvaluator.EvaluateSpecializationCombatModifiers(upgradeState.activeSpecialization, upgradeState.specializationNodeLevel)
            : FeaturesWorkbench.Core.SpecializationCombatModifiers.Default;
        FeaturesWorkbench.PlayerArmorUpgradeState armorState = ResolveArmorUpgradeState();
        FeaturesWorkbench.Core.ArmorStatSnapshot armorSnap = armorState != null ? armorState.GetAggregatedArmorStats() : default;
        bool useStatMods = context.Kind != EquipmentAttackKind.Heavy && context.Kind != EquipmentAttackKind.Dash;
        CombatStatModifiers statMods = (useStatMods && playerStats != null) ? playerStats.GetCombatStatModifiers() : CombatStatModifiers.Default;

        var input = new MeleeAttackDamageInput(
            baseDmg, baseKb, buffManager != null ? buffManager.GetAttackDamageMultiplier() : 1f,
            combatStateMachine.GetCurrentDamageMultiplier(), statMods.DamageMultiplier, statMods.FinisherDamageMultiplier,
            specMods.HeavyAttackMultiplier, armorSnap.BonusHeavyDamage, combatStateMachine.GetCurrentKnockbackMultiplier(),
            statMods.KnockbackMultiplier, specMods.HeavyKnockbackMultiplier, context.IsRiposte,
            (context.Kind == EquipmentAttackKind.Light && currentComboIndex >= 2) || context.Kind == EquipmentAttackKind.HeavyFinisher,
            isHeavyKind, isHeavyKind && playerStats != null && playerStats.TryConsumeRootCounter(),
            isHeavyKind && specMods.HasHeavyShockwave, specMods.ShockwaveDamageRatio, specMods.ShockwaveRadius,
            armorSnap.BonusCritDamage, armorSnap.BonusCriticalChance, Random.value);

        MeleeAttackDamageResult outcome = EquipmentLoadoutModel.ComputeMeleeAttackOutcome(in input);
        _lastAttackWasCrit = outcome.IsCrit;

        if (context.IsRiposte)
        {
            PlayerUI.FloatingCombatTextManager fct = ResolveCombatText();
            if (fct != null) fct.SpawnText(transform.position + Vector3.up * 2.1f, "RIPOSTE CLEAVE!", new Color(1f, 0.9f, 0.2f));
        }

        if (isHeavyKind)
        {
            if (playerStats != null) playerStats.NotifyHeavyAttackExecuted();
            if (outcome.TaroShockwaveDamage > 0) EmitTaroHeavyShockwave(outcome.TaroShockwaveDamage, outcome.TaroShockwaveRadius);
            if (outcome.RootCounterShockwaveDamage > 0) EmitTaroHeavyShockwave(outcome.RootCounterShockwaveDamage, 2.5f);
        }

        StopActiveSwingCoroutine();
        bool swingIsHeavy = context.IsRiposte || context.Kind == EquipmentAttackKind.Heavy ||
                            context.Kind == EquipmentAttackKind.HeavyFinisher || context.Kind == EquipmentAttackKind.HeavyChain;
        currentSwingCoroutine = StartCoroutine(RoutineSwingHitbox(
            outcome.FinalDamage, outcome.FinalKnockback, atkSpd, context.Is360, context.RangeOverride,
            context.IsFinisher, swingIsHeavy, context.Kind == EquipmentAttackKind.Dash, context.IsRiposte));
        return true;
    }

    bool IEquipmentUseCallbacks.ExecuteSkillUse(in EquipmentUseContext context)
    {
        if (animator == null || string.IsNullOrEmpty(skillTriggerName)) return false;
        FeaturesWorkbench.PlayerWeaponUpgradeState upgradeState = ResolveWeaponUpgradeState();
        float atkSpd = ResolveAttackSpeedMultiplier(upgradeState);

        animator.speed = atkSpd;
        if (PlayerControl.HasAnimatorParameter(animator, skillTriggerName, AnimatorControllerParameterType.Trigger)) animator.SetTrigger(skillTriggerName);
        lastAttackTime = Time.time;
        currentComboIndex = 0;
        ((IEquipmentUseCallbacks)this).ConsumeAttackStamina(context.StaminaCost);

        int baseDmg = context.Weapon.IsWeapon ? (upgradeState != null ? upgradeState.baseDamage : context.Weapon.BaseDamage) : 8;
        FeaturesWorkbench.PlayerArmorUpgradeState armorState = ResolveArmorUpgradeState();
        FeaturesWorkbench.Core.ArmorStatSnapshot armorSnap = armorState != null ? armorState.GetAggregatedArmorStats() : default;
        var input = new MeleeAttackDamageInput(
            baseDmg, skillKnockback, buffManager != null ? buffManager.GetAttackDamageMultiplier() : 1f,
            skillDamageMultiplier, 1f, 1f, 1f, 0f, 1f, 1f, 1f, false, false, false, false, false, 0f, 0f,
            armorSnap.BonusCritDamage, armorSnap.BonusCriticalChance, Random.value);

        MeleeAttackDamageResult outcome = EquipmentLoadoutModel.ComputeMeleeAttackOutcome(in input);
        _lastAttackWasCrit = outcome.IsCrit;

        StopActiveSwingCoroutine();
        currentSwingCoroutine = StartCoroutine(RoutineSkillHitbox(outcome.FinalDamage, skillKnockback, atkSpd, skillHitRange));
        return true;
    }

    private void StopActiveSwingCoroutine()
    {
        if (currentSwingCoroutine != null) { StopCoroutine(currentSwingCoroutine); currentSwingCoroutine = null; }
    }

    public void ExecuteRangedWeaponVolley(ToolItemData rangedTool, bool isHeavyVolley, bool isSkillBarrage, bool isRiposte = false)
    {
        if (rangedTool == null) return;
        ExecuteRangedWeaponVolley(EquipmentLoadoutModel.DescribeWeapon(rangedTool), isHeavyVolley, isSkillBarrage, isRiposte);
    }

    private void ExecuteRangedWeaponVolley(in EquippedWeaponDescriptor rangedDesc, bool isHeavyVolley, bool isSkillBarrage, bool isRiposte)
    {
        if (!rangedDesc.IsWeapon || !rangedDesc.IsRangedWeapon) return;
        StopActiveSwingCoroutine();
        if (bareHandsTrail != null) bareHandsTrail.EndTrail();
        if (currentWeaponTrail != null) currentWeaponTrail.EndTrail();
        if (currentWeaponModel != null)
        {
            FeaturesCombat.WeaponHitbox accidentalHitbox = currentWeaponModel.GetComponentInChildren<FeaturesCombat.WeaponHitbox>();
            if (accidentalHitbox != null) accidentalHitbox.Deactivate();
        }
        if (animator != null)
        {
            if (!string.IsNullOrEmpty(attackTriggerName)) animator.ResetTrigger(attackTriggerName);
            animator.ResetTrigger("HeavyAttack");
            if (!string.IsNullOrEmpty(skillTriggerName) && PlayerControl.HasAnimatorParameter(animator, skillTriggerName, AnimatorControllerParameterType.Trigger))
            {
                animator.ResetTrigger(skillTriggerName);
            }
            animator.SetBool("IsAttacking", false);
        }

        lastAttackTime = Time.time;
        FeaturesWorkbench.PlayerWeaponUpgradeState upgradeState = ResolveWeaponUpgradeState();
        CombatStatModifiers statMods = playerStats != null ? playerStats.GetCombatStatModifiers() : CombatStatModifiers.Default;
        float playerDmgMult = (buffManager != null ? buffManager.GetAttackDamageMultiplier() : 1f) * statMods.DamageMultiplier * (isRiposte ? 2.5f : 1.0f);
        FeaturesWorkbench.PlayerArmorUpgradeState armorState = ResolveArmorUpgradeState();
        FeaturesWorkbench.Core.ArmorStatSnapshot armorSnap = armorState != null ? armorState.GetAggregatedArmorStats() : default;

        RangedShotProfile profile = RangedWeaponEvaluator.EvaluateShot(
            rangedDesc.BaseDamage, rangedDesc.ProjectileSpeed, rangedDesc.KnockbackForce,
            upgradeState != null ? upgradeState.weaponLevel : 1,
            upgradeState != null && upgradeState.activeSpecialization == FeaturesWorkbench.Core.SpecializationPath.Corn,
            upgradeState != null ? upgradeState.specializationNodeLevel : 0,
            currentComboIndex, isHeavyVolley, isSkillBarrage, playerDmgMult,
            armorSnap.CornSetBonus.ProjectileSpeedBonus, armorSnap.CornSetBonus.HeavyVolleyExtraPierce);

        Vector3 baseForward = ResolveCursorAimDirection(out _);
        Vector3 muzzlePos = transform.position + Vector3.up * 1.0f + baseForward * 0.72f;
        float rangeMult = 1f + armorSnap.CornSetBonus.RangedRangeBonus;
        float critDmgMult = 1.5f + armorSnap.BonusCritDamage;
        int count = Mathf.Max(1, profile.ProjectileCount);
        for (int i = 0; i < count; i++)
        {
            Vector3 shotDir = Quaternion.Euler(0f, EquipmentLoadoutModel.ComputeSpreadAngleOffset(i, count, profile.SpreadAngleDeg), 0f) * baseForward;
            bool isCrit = isRiposte || (Random.value <= Mathf.Clamp01(profile.CritChance + armorSnap.BonusCriticalChance));
            int projDmg = isCrit ? Mathf.RoundToInt(profile.DamagePerProjectile * critDmgMult) : profile.DamagePerProjectile;
            FeaturesCombat.Projectiles.CombatProjectile proj = FeaturesCombat.Projectiles.CombatProjectile.Spawn(
                gameObject, muzzlePos, shotDir, projDmg, profile.ProjectileSpeed, rangedDesc.ProjectileColor);
            if (proj != null)
            {
                proj.ConfigureRangedModifiers(profile.MaxPierceCount, profile.KnockbackForce, profile.HasCritExplosion, profile.ExplosionRadius, isCrit, rangeMult);
            }
        }

        if (currentWeaponModel != null && gameObject.activeInHierarchy) StartCoroutine(RoutineSlingshotRecoil());
        PlayAttackSwingSound(false, isHeavyVolley, isHeavyVolley, isSkillBarrage);
        TriggerRangeIndicatorPulse(0.20f);
    }

    public void EndActiveSwingTrailAndHitbox()
    {
        StopActiveSwingCoroutine();
        isExecutingSkill = false;
        _awaitingAnimatorEntry = false;
        CurrentSwingPhase = CombatPhase.Idle;
        CurrentSwingElapsedSec = 0f;
        if (bareHandsTrail != null) bareHandsTrail.EndTrail();
        if (currentWeaponTrail != null) currentWeaponTrail.EndTrail();
        if (currentWeaponModel != null)
        {
            FeaturesCombat.WeaponHitbox hitbox = currentWeaponModel.GetComponentInChildren<FeaturesCombat.WeaponHitbox>();
            if (hitbox != null) hitbox.Deactivate();
        }
        if (animator != null) animator.speed = 1f;
    }

    public void CancelActiveAttackSwing()
    {
        EndActiveSwingTrailAndHitbox();
        if (combatStateMachine != null) combatStateMachine.InterruptCombatSequence();
    }

    private IEnumerator RoutineWaitAttackRecovery(float maxBaseWait, float speedMultiplier, bool trackHitstop)
    {
        float maxWait = EquipmentLoadoutModel.ResolveStepWait(speedMultiplier, maxBaseWait);
        float elapsed = 0f;
        while (elapsed < maxWait && animator != null)
        {
            if (!trackHitstop || !ResolveIsInHitstop())
            {
                float dt = Time.deltaTime;
                elapsed += dt;
                if (trackHitstop) CurrentSwingElapsedSec += dt;
            }
            if (!IsAttackState(animator.GetCurrentAnimatorStateInfo(0)) && !IsAttackState(animator.GetNextAnimatorStateInfo(0))) break;
            yield return null;
        }
        if (animator != null) animator.speed = 1f;
    }

    private IEnumerator RoutineSwingHitbox(int damage, float knockback, float speedMultiplier, bool is360 = false, float rangeOverride = -1f, bool isFinisher = false, bool isHeavy = false, bool isDash = false, bool isRiposte = false)
    {
        ResolveHeavyStepTiming(currentHeavyComboIndex, out float baseHeavyDelay, out float baseHeavyDur);
        EquipmentLoadoutModel.ResolveSwingTiming(
            isDash, isHeavy, is360 || isFinisher, currentComboIndex, speedMultiplier / Mathf.Max(0.1f, attackAnimationSpeed),
            baseHeavyDelay, baseHeavyDur, combo1SwingDelay, combo1SwingDuration, combo2SwingDelay, combo2SwingDuration,
            combo3SwingDelay, combo3SwingDuration, combo4SwingDelay, combo4SwingDuration, out float delay, out float duration);

        _isCurrentSwingHeavy = isHeavy;
        CurrentSwingPhase = CombatPhase.Startup;
        CurrentSwingElapsedSec = 0f;
        TriggerRangeIndicatorPulse(delay + duration + 0.1f);

        if (animator != null && animator.runtimeAnimatorController != null && !isDash && combatStateMachine.CurrentState != MeleeCombatState.Idle)
        {
            for (float syncWait = 0f; syncWait < 0.45f; syncWait += Time.deltaTime)
            {
                if (IsAnimatorInExpectedCombatState(animator.GetCurrentAnimatorStateInfo(0)) || IsAnimatorInExpectedCombatState(animator.GetNextAnimatorStateInfo(0))) break;
                yield return null;
            }
        }

        for (float startup = 0f; startup < delay;)
        {
            if (!ResolveIsInHitstop()) { float dt = Time.deltaTime; startup += dt; CurrentSwingElapsedSec += dt; }
            yield return null;
        }

        CurrentSwingPhase = CombatPhase.Active;
        _damagedTargetsCount = 0;

        float activeRange = rangeOverride > 0f ? rangeOverride : attackHitRange;
        FeaturesCombat.WeaponHitbox hitbox = EnsureCurrentWeaponHitbox();
        FeaturesCombat.Adapters.WeaponTrailController activeTrail = GetActiveTrail();
        if (activeTrail != null) activeTrail.BeginTrail(currentComboIndex, isFinisher || is360, isHeavy);
        PlayAttackSwingSound(is360, isFinisher, isHeavy, isDash);

        PlayerMoveFrameData moveData = CombatFrameDataSheet.GetMove(CurrentCombatActionID);
        float poiseDmg = (moveData.PoiseDamage > 0f ? moveData.PoiseDamage : 18f) * (isRiposte ? 2.0f : 1.0f);
        float staggerImpulse = moveData.KnockbackForce > 0f ? (moveData.KnockbackForce * 0.45f) : 1.0f;
        bool useColliderHitbox = (hitbox != null && !is360 && !isHeavy && !isDash && !isRiposte);
        if (useColliderHitbox) { hitbox.ConfigureHitRange(activeRange); hitbox.Activate(gameObject, damage, knockback, transform.forward, poiseDmg, staggerImpulse); }

        float activeElapsed = 0f;
        do
        {
            if (!useColliderHitbox) PerformDirectMeleeSweep(damage, knockback, is360, activeRange, isFinisher, isHeavy, isDash, isRiposte, resetHitList: false);
            yield return null;
            if (!ResolveIsInHitstop()) { float dt = Time.deltaTime; activeElapsed += dt; CurrentSwingElapsedSec += dt; }
        }
        while (activeElapsed < duration);

        CurrentSwingPhase = CombatPhase.Recovery;
        if (activeTrail != null) activeTrail.EndTrail();
        if (hitbox != null) hitbox.Deactivate();

        yield return RoutineWaitAttackRecovery(0.85f, speedMultiplier, trackHitstop: true);
        CurrentSwingPhase = CombatPhase.Idle;
        CurrentSwingElapsedSec = 0f;
        currentSwingCoroutine = null;
    }

    private FeaturesCombat.WeaponHitbox EnsureCurrentWeaponHitbox()
    {
        if (currentWeaponModel == null) return null;
        FeaturesCombat.WeaponHitbox hitbox = currentWeaponModel.GetComponentInChildren<FeaturesCombat.WeaponHitbox>();
        if (hitbox == null)
        {
            Collider col = currentWeaponModel.GetComponent<Collider>();
            if (col == null) col = currentWeaponModel.AddComponent<BoxCollider>();
            col.isTrigger = true;
            hitbox = currentWeaponModel.AddComponent<FeaturesCombat.WeaponHitbox>();
        }
        return hitbox;
    }

    private IEnumerator RoutineSkillHitbox(int damage, float knockback, float speedMultiplier, float range)
    {
        isExecutingSkill = true;
        float speedRatio = speedMultiplier / Mathf.Max(0.1f, attackAnimationSpeed);
        float launchDelay = 0.25f / speedRatio;
        float impactDelay = 1.14f / speedRatio;
        float postImpactLinger = 0.20f / speedRatio;

        TriggerRangeIndicatorPulse(impactDelay + 0.35f);
        yield return new WaitForSeconds(launchDelay);
        PlaySwingAudio(swingSkillClip != null ? swingSkillClip : swingHeavyClip);
        FeaturesCombat.Adapters.WeaponTrailController activeSkillTrail = GetActiveTrail();
        if (activeSkillTrail != null) activeSkillTrail.BeginTrail(2, isFinisher: true, isHeavy: true);

        yield return new WaitForSeconds(Mathf.Max(0.05f, impactDelay - launchDelay));
        PerformDirectMeleeSweep(damage, knockback, is360: true, rangeOverride: range, isHeavy: true);
        yield return new WaitForSeconds(postImpactLinger);
        if (activeSkillTrail != null) activeSkillTrail.EndTrail();

        yield return RoutineWaitAttackRecovery(0.6f, speedMultiplier, trackHitstop: false);
        isExecutingSkill = false;
        _awaitingAnimatorEntry = false;
        CurrentSwingPhase = CombatPhase.Idle;
        CurrentSwingElapsedSec = 0f;
        currentSwingCoroutine = null;
    }

    /// <summary>
    /// Direct melee sweep query (Zero-GC non-alloc, supporting frontal cone or 360 spins).
    /// </summary>
    public void PerformDirectMeleeSweep(int damage, float knockback, bool is360 = false, float rangeOverride = -1f, bool isFinisher = false, bool isHeavy = false, bool isDash = false, bool isRiposte = false, bool resetHitList = true)
    {
        float activeRange = rangeOverride > 0f ? rangeOverride : attackHitRange;
        Vector3 origin = transform.position + Vector3.up * 0.8f;
        Vector3 forwardDir = transform.forward;
        Vector3 sweepCenter = is360 ? origin : origin + forwardDir * (activeRange * 0.5f);
        float sweepRadius = is360 ? activeRange : (activeRange * 0.65f);

        if (resetHitList) _damagedTargetsCount = 0;
        int hitCount = Physics.OverlapSphereNonAlloc(sweepCenter, sweepRadius, _hitBuffer, EnemyLayerMask, QueryTriggerInteraction.Collide);

        bool landedHit = false;
        PlayerMoveFrameData moveData = CombatFrameDataSheet.GetMove(CurrentCombatActionID);
        CombatStatModifiers statMods = playerStats != null ? playerStats.GetCombatStatModifiers() : CombatStatModifiers.Default;
        FeaturesWorkbench.PlayerArmorUpgradeState armorState = ResolveArmorUpgradeState();
        FeaturesWorkbench.Core.ArmorStatSnapshot armorSnap = armorState != null ? armorState.GetAggregatedArmorStats() : default;
        float poiseDmg = (isExecutingSkill ? 65f : (moveData.PoiseDamage > 0f ? moveData.PoiseDamage : 20f)) * (isRiposte ? 2.0f : 1.0f) * (1f + armorSnap.BonusPoiseDamage);
        float calibratedKb = isExecutingSkill ? knockback : (moveData.KnockbackForce > 0f ? moveData.KnockbackForce * statMods.KnockbackMultiplier * (isRiposte ? 1.8f : 1.0f) : knockback);
        float staggerImpulse = isExecutingSkill ? 2.4f : (moveData.KnockbackForce > 0f ? moveData.KnockbackForce * 0.45f : 1.2f);
        FeaturesCombat.Adapters.CombatHitVfxEngine hitVfx = _hitVfxRef.ResolveOrFallback(() => FeaturesCombat.Adapters.CombatHitVfxEngine.Instance);
        PlayerUI.FloatingCombatTextManager fct = ResolveCombatText();

        for (int i = 0; i < hitCount; i++)
        {
            Collider c = _hitBuffer[i];
            if (c == null || c.gameObject == gameObject || c.transform.IsChildOf(transform)) continue;
            if (!is360 && !EquipmentLoadoutModel.IsWithinFrontalCone(origin, forwardDir, c.transform.position)) continue;

            FeaturesCombat.IDamageable target = FindOnColliderOrParent<FeaturesCombat.IDamageable>(c);
            if (target == null || target.IsDead || HasTargetBeenHit(target)) continue;

            Vector3 targetPoint;
            try { targetPoint = c.ClosestPoint(origin); } catch { targetPoint = c.bounds.center; }
            if (NonAllocPhysics.IsLineOfSightBlocked(origin, targetPoint, c, gameObject, ObstacleLayerMask.value)) continue;

            RecordTargetHit(target);
            landedHit = true;

            Vector3 hitPoint = c.ClosestPoint(sweepCenter);
            Vector3 hitDir = is360 ? (c.transform.position - origin).normalized : forwardDir;
            if (hitDir.sqrMagnitude < 0.01f) hitDir = forwardDir;
            int effectiveDamage = (playerStats != null && playerStats.isGodMode) ? 99999 : damage;

            TriggerSweepHitVisuals(hitVfx, fct, hitPoint, hitDir, c.gameObject, effectiveDamage, isRiposte, isHeavy, isFinisher, is360, isDash, moveData.ImpactTier);

            if (target is FeaturesCombat.EnemyBase enemyTarget)
            {
                FeaturesWorkbench.PlayerWeaponUpgradeState specState = ResolveWeaponUpgradeState();
                if (specState != null && specState.activeSpecialization != FeaturesWorkbench.Core.SpecializationPath.None &&
                    specState.specializationNodeLevel > 0 && (isExecutingSkill || isDash || (isHeavy && specState.taroPathUnlocked)))
                {
                    enemyTarget.MarkNextHitAsSpecEffect();
                }
                enemyTarget.TakeDamage(effectiveDamage, hitPoint, hitDir, poiseDmg, calibratedKb, staggerImpulse);
                if (_lastAttackWasCrit) TryTriggerGoldenRicochet(hitPoint, enemyTarget);
            }
            else
            {
                target.TakeDamage(effectiveDamage, hitPoint, hitDir);
                Rigidbody targetRb = c.GetComponent<Rigidbody>();
                if (targetRb == null) targetRb = c.GetComponentInParent<Rigidbody>();
                if (targetRb != null && !targetRb.isKinematic) targetRb.AddForce((hitDir + Vector3.up * 0.35f).normalized * knockback, ForceMode.Impulse);
            }
        }

        TriggerSweepPostProcessJuice(landedHit, isHeavy, isFinisher, isDash);
    }

    private void EmitTaroHeavyShockwave(int shockwaveDamage, float radius)
    {
        if (shockwaveDamage <= 0 || radius <= 0f) return;
        Vector3 origin = transform.position + Vector3.up * 0.6f;
        int hitCount = Physics.OverlapSphereNonAlloc(origin, radius, _shockwaveBuffer, EnemyLayerMask, QueryTriggerInteraction.Collide);
        for (int i = 0; i < hitCount; i++)
        {
            Collider c = _shockwaveBuffer[i];
            if (c == null || c.gameObject == gameObject || c.transform.IsChildOf(transform)) continue;
            FeaturesCombat.EnemyBase enemy = FindOnColliderOrParent<FeaturesCombat.EnemyBase>(c);
            if (enemy != null && !enemy.IsDead)
            {
                Vector3 dir = (enemy.transform.position - transform.position).normalized;
                if (dir.sqrMagnitude < 0.01f) dir = transform.forward;
                enemy.MarkNextHitAsSpecEffect();
                enemy.TakeDamage(shockwaveDamage, c.ClosestPoint(origin), dir * 2.5f);
            }
        }
    }
}
