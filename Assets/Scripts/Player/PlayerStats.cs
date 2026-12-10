using System;
using UnityEngine;
using FarmBeware.Core.Runtime;
using FarmBeware.Player.Core;
using FeaturesRendering.Lighting;

public class PlayerStats : MonoBehaviour, FeaturesCombat.IDamageable, IPlayerDamageNotifier, IPlayerVitalsAction, IPlayerVitalsSnapshot
{
    public event Action<int, int> OnHealthChanged;
    public event Action<int> OnDamageTaken;
    public event Action<int> OnHealed;
    public event Action OnPlayerDied;
    public event Action<float, float> OnStaminaChanged;
    public event Action<float, float> OnHungerChanged;
    public event Action<float, float> OnThirstChanged;

    [Header("Health")]
    public int maxHealth = 100;
    public int currentHealth;

    [Header("Stamina")]
    public float maxStamina = 120f;
    public float currentStamina;
    public float staminaRegenRate = 20f;
    public float staminaDrainRate = 20f;
    public float staminaRegenDelay = 1.2f;

    [Header("Hunger")]
    public float maxHunger = 100f;
    public float currentHunger;
    [Tooltip("Pengurangan lapar per detik (0.15f = ~11.1 menit per 100 hunger, terkalibrasi dengan linimasa siang 720s V0.4).")]
    public float hungerDrainRate = 0.15f;

    [Header("Thirst")]
    public float maxThirst = 100f;
    public float currentThirst;
    [Tooltip("Pengurangan haus per detik (0.18f = ~9.25 menit per 100 thirst, terkalibrasi dengan linimasa siang 720s V0.4).")]
    public float thirstDrainRate = 0.18f;

    [Header("Starvation & Dehydration Damage")]
    public bool takeDamageWhenEmpty = true;
    public int emptyPenaltyDamage = 5;
    public float damageInterval = 3f;
    private float nextDamageTime;

    [Header("Debug & Cheats")]
    public bool isGodMode = false;

    private float lastStaminaUseTime;
    private int baseMaxHealth;
    private float baseMaxStamina;
    private float baseStaminaRegenRate;
    private float _lastBuffHealthModPercent = 0f;
    private int _appliedArmorBonusHealth = 0;

    public int BaseMaxHealth => baseMaxHealth > 0 ? baseMaxHealth : maxHealth;
    public bool IsExhausted => currentStamina <= 0.1f;
    public bool IsStarving => currentHunger <= 0.01f;
    public bool IsDehydrated => currentThirst <= 0.01f;
    public bool IsGodMode => isGodMode;
    public int Health => currentHealth;
    public float Stamina => currentStamina;
    public float Hunger => currentHunger;
    public float Thirst => currentThirst;

    public FeaturesCombat.Core.PureLogic.DefenseEvaluator DefenseEvaluator { get; } = new FeaturesCombat.Core.PureLogic.DefenseEvaluator();

    [Header("Visual Feedback Saat Terkena Hit")]
    [Tooltip("Warna kedipan merah saat karakter pemain terkena hit monster.")]
    [SerializeField] private Color hurtFlashColor = new Color(1f, 0.22f, 0.22f, 1f);
    [Tooltip("Durasi kedipan merah tubuh pemain (detik).")]
    [SerializeField] private float hurtFlashDuration = 0.12f;

    private static readonly int HitFlashAmountPropertyId = Shader.PropertyToID("_HitFlashAmount");
    private static readonly int HitFlashColorPropertyId = Shader.PropertyToID("_HitFlashColor");
    private static readonly int BaseColorPropertyId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorPropertyId = Shader.PropertyToID("_Color");
    private static readonly Collider[] _parryShockwaveBuffer = new Collider[16];

    private Renderer[] playerRenderers;
    private MaterialPropertyBlock hurtPropBlock;
    private Coroutine hurtFlashCoroutine;
    private Animator playerAnimator;
    private readonly PlayerVitalsModel _vitalsModel = new PlayerVitalsModel();

    private CachedServiceRef<ICutsceneService> _cutsceneRef;
    private CachedServiceRef<ITimeService> _timeServiceRef;
    private CachedServiceRef<FeaturesTime.IDayNightClockReader> _dayNightClockRef;
    private CachedServiceRef<INarrativeFactBoard> _narrativeFactsRef;
    private CachedServiceRef<IFloatingTextService> _floatingTextRef;
    private CachedServiceRef<FeaturesCombat.Adapters.TraumaCameraShake> _traumaShakeRef;
    private CachedServiceRef<FeaturesCombat.Adapters.HitstopCoordinator> _hitstopRef;
    private CachedServiceRef<FeaturesCamera.IsometricCameraController> _cameraCtrlRef;

    private FeaturesWorkbench.PlayerArmorUpgradeState _cachedArmorState;
    private FeaturesWorkbench.PlayerWeaponUpgradeState _cachedWeaponState;
    private PlayerBuffManager _cachedBuffManager;
    private PlayerEquipment _cachedEquipment;
    private PlayerControl _cachedPlayerControl;

    private bool isStatsRestored = false;
    private bool isDeadHandled = false;
    private float _lastDodgeTime = -999f;
    private float _lastDamageTakenTime = -999f;
    private float _lastHeavyAttackTime = -999f;
    private float _lastRootCounterTriggerTime = -999f;
    private bool _isWellRestedActive = false;
    private bool _isRootCounterArmed = false;
    private float lastNotifiedHunger = -999f;
    private float lastNotifiedThirst = -999f;

    public const float RootCounterShockwaveICD = 6.0f;
    public const float WellRestedStaminaRegenBonus = PlayerVitalsModel.WellRestedStaminaRegenBonus;

    public bool IsWellRestedActive => _isWellRestedActive;
    public bool IsRootCounterArmed => _isRootCounterArmed;
    public int MaxHealth => maxHealth;
    public float MaxStamina => maxStamina;

    private void Awake()
    {
        baseMaxHealth = maxHealth;
        baseMaxStamina = maxStamina;
        baseStaminaRegenRate = staminaRegenRate;
        _vitalsModel.InitializeBases(maxHealth, maxStamina, staminaRegenRate, maxHunger, maxThirst);

        playerRenderers = GetComponentsInChildren<Renderer>(true);
        hurtPropBlock = new MaterialPropertyBlock();
        playerAnimator = GetComponentInChildren<Animator>();

        ServiceLocator.Register<IPlayerDamageNotifier>(this);
        if (GetComponent<PlayerRespawnController>() == null) gameObject.AddComponent<PlayerRespawnController>();
    }

    private void OnDestroy()
    {
        UnsubscribeUpgradeEvents();
        ClearCachedServices();
        ServiceLocator.Unregister<IPlayerDamageNotifier>();
    }

    private void OnEnable()
    {
        var armorState = ResolveArmorUpgradeState();
        if (armorState != null)
        {
            armorState.OnEquipmentChanged -= HandleArmorStateChanged;
            armorState.OnEquipmentChanged += HandleArmorStateChanged;
            armorState.OnArmorUpgraded -= HandleArmorUpgradedChanged;
            armorState.OnArmorUpgraded += HandleArmorUpgradedChanged;
        }
        var weaponState = ResolveWeaponUpgradeState();
        if (weaponState != null)
        {
            weaponState.OnUpgradesChanged -= HandleWeaponUpgradedChanged;
            weaponState.OnUpgradesChanged += HandleWeaponUpgradedChanged;
        }
    }

    private void OnDisable()
    {
        UnsubscribeUpgradeEvents();
        ClearCachedServices();
    }

    private void UnsubscribeUpgradeEvents()
    {
        if (_cachedArmorState != null)
        {
            _cachedArmorState.OnEquipmentChanged -= HandleArmorStateChanged;
            _cachedArmorState.OnArmorUpgraded -= HandleArmorUpgradedChanged;
        }
        if (_cachedWeaponState != null) _cachedWeaponState.OnUpgradesChanged -= HandleWeaponUpgradedChanged;
    }

    private void ClearCachedServices()
    {
        _cutsceneRef.Clear();
        _timeServiceRef.Clear();
        _dayNightClockRef.Clear();
        _narrativeFactsRef.Clear();
        _floatingTextRef.Clear();
        _traumaShakeRef.Clear();
        _hitstopRef.Clear();
        _cameraCtrlRef.Clear();
        _cachedArmorState = null;
        _cachedWeaponState = null;
        _cachedBuffManager = null;
        _cachedEquipment = null;
        _cachedPlayerControl = null;
    }

    private void SyncModelFromFields()
    {
        _vitalsModel.SyncFromAdapterState(
            maxHealth, currentHealth, maxStamina, currentStamina, staminaRegenRate,
            maxHunger, currentHunger, maxThirst, currentThirst, lastStaminaUseTime,
            nextDamageTime, isDeadHandled, lastNotifiedHunger, lastNotifiedThirst,
            _appliedArmorBonusHealth, _lastBuffHealthModPercent, _isWellRestedActive);
    }

    private void SyncFieldsFromModel()
    {
        maxHealth = _vitalsModel.MaxHealth;
        currentHealth = _vitalsModel.CurrentHealth;
        maxStamina = _vitalsModel.MaxStamina;
        currentStamina = _vitalsModel.CurrentStamina;
        staminaRegenRate = _vitalsModel.StaminaRegenRate;
        maxHunger = _vitalsModel.MaxHunger;
        currentHunger = _vitalsModel.CurrentHunger;
        maxThirst = _vitalsModel.MaxThirst;
        currentThirst = _vitalsModel.CurrentThirst;
        lastStaminaUseTime = _vitalsModel.LastStaminaUseTime;
        nextDamageTime = _vitalsModel.NextEmptyDamageTime;
        isDeadHandled = _vitalsModel.IsDeadHandled;
        lastNotifiedHunger = _vitalsModel.GetLastNotifiedHunger();
        lastNotifiedThirst = _vitalsModel.GetLastNotifiedThirst();
        _appliedArmorBonusHealth = _vitalsModel.GetAppliedArmorBonusHealth();
        _lastBuffHealthModPercent = _vitalsModel.GetLastBuffHealthModPercent();
    }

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

    private PlayerBuffManager ResolveBuffManager() => _cachedBuffManager != null ? _cachedBuffManager : (_cachedBuffManager = GetComponent<PlayerBuffManager>());
    private PlayerEquipment ResolveEquipment() => _cachedEquipment != null ? _cachedEquipment : (_cachedEquipment = GetComponent<PlayerEquipment>());
    private PlayerControl ResolvePlayerControl() => _cachedPlayerControl != null ? _cachedPlayerControl : (_cachedPlayerControl = GetComponent<PlayerControl>());

    private void SpawnFloatingText(Vector3 position, string message, Color color)
    {
        IFloatingTextService textService = _floatingTextRef.ResolveOrFallback(() => PlayerUI.FloatingCombatTextManager.Instance);
        if (textService != null) textService.SpawnText(position, message, color);
    }

    private void TriggerCameraFeedback(float trauma, float isoDuration, float isoMagnitude)
    {
        FeaturesCombat.Adapters.TraumaCameraShake shake = _traumaShakeRef.ResolveOrFallback(
            () => FeaturesCombat.Adapters.TraumaCameraShake.HasInstance ? FeaturesCombat.Adapters.TraumaCameraShake.Instance : null);
        if (shake != null) shake.AddTrauma(trauma);

        if (isoDuration > 0f && isoMagnitude > 0f)
        {
            FeaturesCamera.IsometricCameraController camCtrl = _cameraCtrlRef.ResolveOrFallback(() => FeaturesCamera.IsometricCameraController.Instance);
            if (camCtrl != null) camCtrl.TriggerShake(isoDuration, isoMagnitude);
        }
    }

    private void RegisterParryHitstop(float duration)
    {
        FeaturesCombat.Adapters.HitstopCoordinator hitstop = _hitstopRef.ResolveOrFallback(
            () => FeaturesCombat.Adapters.HitstopCoordinator.HasInstance ? FeaturesCombat.Adapters.HitstopCoordinator.Instance : null);
        if (hitstop != null) hitstop.RegisterHitstop(gameObject, duration);
    }

    private bool ShouldPauseSurvivalTick()
    {
        if (_cutsceneRef.TryResolve(out ICutsceneService cutscene) && (cutscene.IsCutscenePlaying || cutscene.IsBossFocusActive)) return true;
        if (_timeServiceRef.TryResolve(out ITimeService timeService) && timeService.CurrentDay == 0) return true;
        return _dayNightClockRef.TryResolve(out FeaturesTime.IDayNightClockReader clockReader) && clockReader.CurrentDay == 0;
    }

    private bool ResolveIsNight()
    {
        if (_timeServiceRef.TryResolve(out ITimeService timeService)) return timeService.IsNight;
        return _dayNightClockRef.TryResolve(out FeaturesTime.IDayNightClockReader clockReader) && clockReader.CurrentPhase == EnvironmentPhase.Night;
    }

    private void SyncNarrativeLowHealthFact(bool isLowHealth)
    {
        if (_narrativeFactsRef.TryResolve(out INarrativeFactBoard facts))
        {
            facts.SetFact(NarrativeFactKey.PlayerLowHealthTriggered, isLowHealth ? 1 : 0);
        }
    }

    public float BonusHealingReceived
    {
        get
        {
            var armorState = ResolveArmorUpgradeState();
            return armorState != null ? armorState.GetAggregatedArmorStats().BonusHealingReceived : 0f;
        }
    }

    public void RestoreStamina(float amount) => RegenStamina(amount);

    public void SetWellRestedActive(bool active)
    {
        if (_isWellRestedActive == active) return;
        _isWellRestedActive = active;
        PlayerBuffManager buffMgr = ResolveBuffManager();
        if (buffMgr != null)
        {
            ApplyBuffModifiers(
                buffMgr.GetTotalModifier(BuffType.MaxHealthPercent),
                buffMgr.GetTotalModifier(BuffType.MaxStaminaPercent),
                buffMgr.GetTotalModifier(BuffType.StaminaRegenPercent));
        }
        else
        {
            ApplyBuffModifiers(_lastBuffHealthModPercent, 0f, 0f);
        }
    }

    public void ArmRootCounterIfEligible()
    {
        var armorState = ResolveArmorUpgradeState();
        if (armorState == null || !armorState.GetAggregatedArmorStats().TaroSetBonus.HasRootCounterShockwave) return;
        if (Time.time - _lastRootCounterTriggerTime < RootCounterShockwaveICD) return;
        _isRootCounterArmed = true;
    }

    public bool TryConsumeRootCounter()
    {
        if (!_isRootCounterArmed) return false;
        _isRootCounterArmed = false;
        _lastRootCounterTriggerTime = Time.time;
        return true;
    }

    public void NotifyDodgeExecuted() => _lastDodgeTime = Time.time;
    public void NotifyHeavyAttackExecuted() => _lastHeavyAttackTime = Time.time;
    public bool IsRecentDodge => (Time.time - _lastDodgeTime) <= 3.0f;

    private void HandleArmorStateChanged(EquipmentSlotType slot, ItemData item) => RefreshArmorDerivedStats();
    private void HandleArmorUpgradedChanged() => RefreshArmorDerivedStats();
    private void HandleWeaponUpgradedChanged() => RefreshArmorDerivedStats();

    private void Start()
    {
        RefreshArmorDerivedStats(adjustCurrentHealth: false);
        if (!isStatsRestored)
        {
            currentHealth = maxHealth;
            currentStamina = maxStamina;
            currentHunger = maxHunger;
            currentThirst = maxThirst;
            SyncModelFromFields();
        }
        EmitHealthChanged();
        OnStaminaChanged?.Invoke(currentStamina, maxStamina);
        OnHungerChanged?.Invoke(currentHunger, maxHunger);
        OnThirstChanged?.Invoke(currentThirst, maxThirst);
    }

    private void EmitHealthChanged()
    {
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
        AchievementTelemetryHooks.ReportPlayerHealthSnapshot(currentHealth, maxHealth);
    }

    private float ResolveSpecHealthBonusRatio(FeaturesWorkbench.PlayerWeaponUpgradeState weaponState)
    {
        if (weaponState == null) return 0f;
        return FeaturesWorkbench.Core.EquipmentUpgradeEvaluator.EvaluateSpecializationCombatModifiers(
            weaponState.activeSpecialization,
            weaponState.specializationNodeLevel).MaxHealthBonusRatio;
    }

    /// <summary>
    /// Recomputes maxHealth from baseMaxHealth + food buff modifier + equipped armor bonusHealth.
    /// </summary>
    public void RefreshArmorDerivedStats(bool adjustCurrentHealth = true)
    {
        if (baseMaxHealth <= 0) baseMaxHealth = maxHealth > 0 ? maxHealth : 100;
        SyncModelFromFields();
        var armorState = ResolveArmorUpgradeState();
        int armorBonusHp = armorState != null ? armorState.GetAggregatedArmorStats().BonusHealth : 0;
        _vitalsModel.RecalculateArmorDerivedHealth(armorBonusHp, ResolveSpecHealthBonusRatio(ResolveWeaponUpgradeState()), adjustCurrentHealth, out _, out bool healthChanged);
        SyncFieldsFromModel();
        if (healthChanged) EmitHealthChanged();
    }

    public void ApplyBuffModifiers(float healthModPercent, float staminaModPercent, float staminaRegenModPercent)
    {
        if (baseMaxHealth <= 0) baseMaxHealth = maxHealth > 0 ? maxHealth : 100;
        if (baseMaxStamina <= 0f) baseMaxStamina = maxStamina > 0f ? maxStamina : 120f;
        if (baseStaminaRegenRate <= 0f) baseStaminaRegenRate = staminaRegenRate > 0f ? staminaRegenRate : 20f;
        SyncModelFromFields();

        var armorState = ResolveArmorUpgradeState();
        int armorBonusHp = armorState != null ? armorState.GetAggregatedArmorStats().BonusHealth : 0;
        _vitalsModel.ApplyBuffModifiers(
            armorBonusHp, ResolveSpecHealthBonusRatio(ResolveWeaponUpgradeState()),
            healthModPercent, staminaModPercent, staminaRegenModPercent, _isWellRestedActive,
            out bool healthChanged, out bool staminaChanged);
        SyncFieldsFromModel();

        if (healthChanged) EmitHealthChanged();
        if (staminaChanged) OnStaminaChanged?.Invoke(currentStamina, maxStamina);
    }

    private void Update()
    {
        DefenseEvaluator.Tick(Time.deltaTime);

        SyncModelFromFields();
        if (_vitalsModel.TickStaminaRegen(Time.deltaTime, Time.time, staminaRegenDelay, out float regenStamina))
        {
            currentStamina = regenStamina;
            OnStaminaChanged?.Invoke(currentStamina, maxStamina);
        }

        DrainHungerAndThirst(Time.deltaTime);
        HandleEmptyPenalty();

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (Time.timeScale > 0f && UnityEngine.InputSystem.Keyboard.current != null &&
            UnityEngine.InputSystem.Keyboard.current.gKey.wasPressedThisFrame)
        {
            ToggleGodMode();
        }
#endif
    }

    public void ToggleGodMode()
    {
        isGodMode = !isGodMode;
        if (isGodMode)
        {
            currentHealth = maxHealth;
            currentStamina = maxStamina;
            currentHunger = maxHunger;
            currentThirst = maxThirst;
            SyncModelFromFields();
            EmitHealthChanged();
            OnStaminaChanged?.Invoke(currentStamina, maxStamina);
            OnHungerChanged?.Invoke(currentHunger, maxHunger);
            OnThirstChanged?.Invoke(currentThirst, maxThirst);
        }

        string msg = isGodMode ? "GOD MODE: ON (Invincible + 1-Hit Kill)" : "GOD MODE: OFF";
        Color col = isGodMode ? new Color(1f, 0.85f, 0.15f) : new Color(0.7f, 0.7f, 0.7f);
        SpawnFloatingText(transform.position + Vector3.up * 2f, msg, col);
        Debug.Log($"[PlayerStats] {msg}");
    }

    private void DrainHungerAndThirst(float deltaTime)
    {
        if (ShouldPauseSurvivalTick()) return;
        SyncModelFromFields();
        DecayTickResult tick = _vitalsModel.TickSurvivalDecay(deltaTime, hungerDrainRate, thirstDrainRate, isGodMode);
        SyncFieldsFromModel();
        if (tick.ShouldNotifyHunger) OnHungerChanged?.Invoke(currentHunger, maxHunger);
        if (tick.ShouldNotifyThirst) OnThirstChanged?.Invoke(currentThirst, maxThirst);
    }

    private void HandleEmptyPenalty()
    {
        if (ShouldPauseSurvivalTick()) return;
        SyncModelFromFields();
        if (_vitalsModel.TryConsumeEmptyPenaltyInterval(takeDamageWhenEmpty, Time.time, damageInterval))
        {
            nextDamageTime = _vitalsModel.NextEmptyDamageTime;
            ApplyIncomingDamage(emptyPenaltyDamage, isCombatHit: false);
        }
    }

    public void Heal(int amount)
    {
        SyncModelFromFields();
        HealthMutationResult result = _vitalsModel.Heal(amount);
        if (amount <= 0) return;
        SyncFieldsFromModel();
        EmitHealthChanged();
        if (result.AppliedAmount > 0) OnHealed?.Invoke(result.AppliedAmount);
        SyncNarrativeLowHealthFact(result.BecameLowHealth);
    }

    public FeaturesCombat.Core.PureLogic.CombatStatModifiers GetCombatStatModifiers()
    {
        PlayerBuffManager buffMgr = ResolveBuffManager();
        GastronomyBuffType gastroBuff = buffMgr != null ? buffMgr.ActiveGastronomyBuff : GastronomyBuffType.None;
        var weaponUpgrade = ResolveWeaponUpgradeState();
        var armorUpgrade = ResolveArmorUpgradeState();
        float setDodgeBonus = armorUpgrade != null ? armorUpgrade.GetCurrentSetBonus("Sweet Potato").DodgeDamageBonus : 0f;

        return FeaturesCombat.Core.PureLogic.CombatStatModifiers.Evaluate(
            gastroBuff == GastronomyBuffType.AgilitySurge,
            gastroBuff == GastronomyBuffType.IronRootStance,
            gastroBuff == GastronomyBuffType.BerserkerHarvest,
            gastroBuff == GastronomyBuffType.ReflectiveShell,
            weaponUpgrade != null && weaponUpgrade.sweetPotatoPathUnlocked,
            weaponUpgrade != null && weaponUpgrade.taroPathUnlocked,
            DefenseEvaluator != null && DefenseEvaluator.IsDodgeEmpowermentActive,
            setDodgeBonus);
    }

    private void EmitParryShockwave(int blockedDamage)
    {
        int hitCount = Physics.OverlapSphereNonAlloc(transform.position + Vector3.up * 0.8f, 2.8f, _parryShockwaveBuffer, NonAllocPhysics.GetEnemyLayerMask(), QueryTriggerInteraction.Collide);
        int reflectDmg = Mathf.Max(8, Mathf.RoundToInt(blockedDamage * 0.35f));
        for (int i = 0; i < hitCount; i++)
        {
            Collider col = _parryShockwaveBuffer[i];
            if (col == null || col.gameObject == gameObject || col.transform.IsChildOf(transform)) continue;
            var enemy = col.GetComponent<FeaturesCombat.EnemyBase>();
            if (enemy == null) enemy = col.GetComponentInParent<FeaturesCombat.EnemyBase>();
            if (enemy != null && !enemy.IsDead)
            {
                Vector3 pushDir = (enemy.transform.position - transform.position).normalized;
                if (pushDir.sqrMagnitude < 0.01f) pushDir = transform.forward;
                enemy.TakeDamage(reflectDmg, col.ClosestPoint(transform.position), pushDir * 1.8f);
            }
        }
    }

    public void TakeDamage(int amount) => ApplyIncomingDamage(amount, isCombatHit: true);

    private void ApplyIncomingDamage(int amount, bool isCombatHit)
    {
        if (isGodMode || amount <= 0 || currentHealth <= 0 || isDeadHandled) return;

        var mods = GetCombatStatModifiers();
        var armorUpgrade = ResolveArmorUpgradeState();
        var weaponUpgrade = ResolveWeaponUpgradeState();
        PlayerEquipment equip = ResolveEquipment();
        bool taroHeavySuperArmor = armorUpgrade != null && armorUpgrade.GetAggregatedArmorStats().TaroSetBonus.HasHeavyStartupSuperArmor && equip != null && equip.IsInHeavyStartup;
        bool effectiveSuperArmor = mods.HasPassiveSuperArmor || taroHeavySuperArmor;

        if (DefenseEvaluator != null && DefenseEvaluator.EvaluateIncomingDamage(amount, false, out bool parried, out bool dodged))
        {
            if (parried)
            {
                ArmRootCounterIfEligible();
                EmitParryShockwave(amount);
                SpawnFloatingText(transform.position + Vector3.up * 2f, "PARRY! RIPOSTE READY!", new Color(1f, 0.85f, 0.1f));
                TriggerCameraFeedback(0.38f, 0f, 0f);
                RegisterParryHitstop(0.10f);
                return;
            }
            if (dodged)
            {
                _lastDodgeTime = Time.time;
                AchievementTelemetryHooks.ReportPlayerDodgedAttack();
                SpawnFloatingText(transform.position + Vector3.up * 1.8f, "DODGE! (+15% DMG)", new Color(0.4f, 0.9f, 1f));
                return;
            }
        }

        var pipelineInput = new IncomingDamagePipelineInput(
            amount,
            weaponUpgrade != null && weaponUpgrade.taroPathUnlocked,
            weaponUpgrade != null ? weaponUpgrade.specializationNodeLevel : 0,
            weaponUpgrade != null ? weaponUpgrade.activeSpecialization : FeaturesWorkbench.Core.SpecializationPath.None,
            weaponUpgrade != null ? weaponUpgrade.specializationNodeLevel : 0,
            (Time.time - _lastDodgeTime) <= 3.0f,
            (Time.time - _lastDamageTakenTime) <= 3.0f,
            (Time.time - _lastHeavyAttackTime) <= 3.0f,
            mods.DamageMitigationRatio,
            armorUpgrade != null ? armorUpgrade.GetAggregatedArmorStats().TotalMitigationRatio : 0f);

        int mitigatedAmount = PlayerVitalsModel.EvaluateMitigatedIncomingDamage(in pipelineInput);
        if (effectiveSuperArmor) ArmRootCounterIfEligible();

        _lastDamageTakenTime = Time.time;
        SyncModelFromFields();
        HealthMutationResult result = _vitalsModel.ApplyMitigatedDamage(mitigatedAmount, isGodMode);
        SyncFieldsFromModel();

        EmitHealthChanged();
        OnDamageTaken?.Invoke(result.AppliedAmount);
        AchievementTelemetryHooks.ReportPlayerDamaged(result.AppliedAmount, currentHealth, maxHealth, isCombatHit);
        SyncNarrativeLowHealthFact(result.BecameLowHealth);

        if (playerAnimator == null) playerAnimator = GetComponentInChildren<Animator>();
        if (result.TriggeredDeath)
        {
            if (PlayerControl.HasAnimatorParameter(playerAnimator, "IsDead", AnimatorControllerParameterType.Bool))
            {
                playerAnimator.updateMode = AnimatorUpdateMode.UnscaledTime;
                playerAnimator.SetBool("IsDead", true);
            }
            OnPlayerDied?.Invoke();
            AchievementTelemetryHooks.ReportPlayerDied(ResolveIsNight());
        }

        TriggerHurtFlash();
        TriggerCameraFeedback(0.20f, 0.14f, 0.20f);

        PlayerControl pc = ResolvePlayerControl();
        bool isAttacking = pc != null && pc.IsAttacking;
        if (FeaturesCombat.Core.PureLogic.DefenseEvaluator.ShouldTriggerHitReaction(result.AppliedAmount, currentHealth, effectiveSuperArmor, isAttacking, isCombatHit) &&
            PlayerControl.HasAnimatorParameter(playerAnimator, "HitReact", AnimatorControllerParameterType.Trigger))
        {
            playerAnimator.ResetTrigger("HitReact");
            playerAnimator.SetTrigger("HitReact");
        }
    }

    private void TriggerHurtFlash()
    {
        if (playerRenderers == null || playerRenderers.Length == 0) playerRenderers = GetComponentsInChildren<Renderer>(true);
        if (playerRenderers == null || playerRenderers.Length == 0) return;
        if (hurtFlashCoroutine != null) StopCoroutine(hurtFlashCoroutine);
        if (isActiveAndEnabled) hurtFlashCoroutine = StartCoroutine(RoutineHurtFlash());
    }

    private void ApplyHurtFlashPropertyBlock(MaterialPropertyBlock block)
    {
        if (playerRenderers == null) return;
        for (int i = 0; i < playerRenderers.Length; i++)
        {
            Renderer r = playerRenderers[i];
            if (PlayerVitalsModel.IsHurtFlashEligibleRenderer(r)) r.SetPropertyBlock(block);
        }
    }

    private System.Collections.IEnumerator RoutineHurtFlash()
    {
        if (hurtPropBlock == null) hurtPropBlock = new MaterialPropertyBlock();
        hurtPropBlock.SetFloat(HitFlashAmountPropertyId, 1.0f);
        hurtPropBlock.SetColor(HitFlashColorPropertyId, hurtFlashColor);
        hurtPropBlock.SetColor(BaseColorPropertyId, hurtFlashColor);
        hurtPropBlock.SetColor(ColorPropertyId, hurtFlashColor);
        ApplyHurtFlashPropertyBlock(hurtPropBlock);
        yield return new WaitForSeconds(hurtFlashDuration);
        ApplyHurtFlashPropertyBlock(null);
        hurtFlashCoroutine = null;
    }

    public void TakeDamage(int damage, Vector3 hitPoint, Vector3 hitDirection) => TakeDamage(damage);
    public bool IsDead => currentHealth <= 0;

    public bool UseStamina(float amount)
    {
        SyncModelFromFields();
        bool result = _vitalsModel.TryUseStamina(amount, Time.time, isGodMode, out float newStamina, out bool changed);
        if (changed)
        {
            currentStamina = newStamina;
            lastStaminaUseTime = _vitalsModel.LastStaminaUseTime;
            OnStaminaChanged?.Invoke(currentStamina, maxStamina);
        }
        return result;
    }

    public void RegenStamina(float amount)
    {
        SyncModelFromFields();
        if (_vitalsModel.TryRegenStamina(amount, out float newStamina)) currentStamina = newStamina;
        OnStaminaChanged?.Invoke(currentStamina, maxStamina);
    }

    public void Eat(float amount)
    {
        SyncModelFromFields();
        currentHunger = _vitalsModel.Eat(amount);
        OnHungerChanged?.Invoke(currentHunger, maxHunger);
    }

    public void Drink(float amount)
    {
        SyncModelFromFields();
        currentThirst = _vitalsModel.Drink(amount);
        OnThirstChanged?.Invoke(currentThirst, maxThirst);
    }

    /// <summary>
    /// Restores all player vital stats at once (used by Save/Load system).
    /// </summary>
    public void RestoreStats(int hp, float stamina, float hunger, float thirst)
    {
        isStatsRestored = true;
        RefreshArmorDerivedStats(adjustCurrentHealth: false);
        SyncModelFromFields();
        _vitalsModel.RestoreVitals(hp, stamina, hunger, thirst);
        SyncFieldsFromModel();
        EmitHealthChanged();
        OnStaminaChanged?.Invoke(currentStamina, maxStamina);
        OnHungerChanged?.Invoke(currentHunger, maxHunger);
        OnThirstChanged?.Invoke(currentThirst, maxThirst);
    }
}
