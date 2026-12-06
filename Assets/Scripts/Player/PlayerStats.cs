using System;
using UnityEngine;
using FarmBeware.Core.Runtime;

public class PlayerStats : MonoBehaviour, FeaturesCombat.IDamageable, IPlayerDamageNotifier, IPlayerVitalsAction
{
    // Health, Stamina, Hunger & Thirst events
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

    private Renderer[] playerRenderers;
    private MaterialPropertyBlock hurtPropBlock;
    private Coroutine hurtFlashCoroutine;
    private Animator playerAnimator;

    void Awake()
    {
        baseMaxHealth = maxHealth;
        baseMaxStamina = maxStamina;
        baseStaminaRegenRate = staminaRegenRate;

        playerRenderers = GetComponentsInChildren<Renderer>(true);
        hurtPropBlock = new MaterialPropertyBlock();
        playerAnimator = GetComponentInChildren<Animator>();

        ServiceLocator.Register<IPlayerDamageNotifier>(this);

        if (GetComponent<PlayerRespawnController>() == null)
        {
            gameObject.AddComponent<PlayerRespawnController>();
        }
    }

    private void OnDestroy()
    {
        ServiceLocator.Unregister<IPlayerDamageNotifier>();
    }

    private bool isStatsRestored = false;
    private bool isDeadHandled = false;

    private float _lastDodgeTime = -999f;
    private float _lastDamageTakenTime = -999f;
    private float _lastHeavyAttackTime = -999f;
    private float _lastRootCounterTriggerTime = -999f;
    private bool _isWellRestedActive = false;
    private bool _isRootCounterArmed = false;

    public const float RootCounterShockwaveICD = 6.0f;
    public const float WellRestedStaminaRegenBonus = 0.10f;

    public bool IsWellRestedActive => _isWellRestedActive;
    public bool IsRootCounterArmed => _isRootCounterArmed;

    public int MaxHealth => maxHealth;
    public float MaxStamina => maxStamina;
    private FeaturesWorkbench.PlayerArmorUpgradeState ResolveArmorUpgradeState()
    {
        FeaturesWorkbench.PlayerArmorUpgradeState local = GetComponent<FeaturesWorkbench.PlayerArmorUpgradeState>();
        if (local != null) return local;
        return FeaturesWorkbench.PlayerArmorUpgradeState.Instance;
    }

    private FeaturesWorkbench.PlayerWeaponUpgradeState ResolveWeaponUpgradeState()
    {
        FeaturesWorkbench.PlayerWeaponUpgradeState local = GetComponent<FeaturesWorkbench.PlayerWeaponUpgradeState>();
        if (local != null) return local;
        return FeaturesWorkbench.PlayerWeaponUpgradeState.Instance;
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
        var buffMgr = GetComponent<PlayerBuffManager>();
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
        var armorState = ResolveArmorUpgradeState();
        if (armorState != null)
        {
            armorState.OnEquipmentChanged -= HandleArmorStateChanged;
            armorState.OnArmorUpgraded -= HandleArmorUpgradedChanged;
        }
        var weaponState = ResolveWeaponUpgradeState();
        if (weaponState != null)
        {
            weaponState.OnUpgradesChanged -= HandleWeaponUpgradedChanged;
        }
    }

    private void HandleArmorStateChanged(EquipmentSlotType slot, ItemData item) => RefreshArmorDerivedStats();
    private void HandleArmorUpgradedChanged() => RefreshArmorDerivedStats();
    private void HandleWeaponUpgradedChanged() => RefreshArmorDerivedStats();

    void Start()
    {
        RefreshArmorDerivedStats(adjustCurrentHealth: false);

        if (!isStatsRestored)
        {
            currentHealth = maxHealth;
            currentStamina = maxStamina;
            currentHunger = maxHunger;
            currentThirst = maxThirst;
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

    /// <summary>
    /// Recomputes maxHealth from baseMaxHealth + food buff modifier + equipped armor bonusHealth.
    /// </summary>
    public void RefreshArmorDerivedStats(bool adjustCurrentHealth = true)
    {
        if (baseMaxHealth <= 0) baseMaxHealth = maxHealth > 0 ? maxHealth : 100;

        var armorState = ResolveArmorUpgradeState();
        int armorBonusHp = armorState != null ? armorState.GetAggregatedArmorStats().BonusHealth : 0;
        int prevBonusHp = _appliedArmorBonusHealth;
        _appliedArmorBonusHealth = armorBonusHp;

        var weaponState = ResolveWeaponUpgradeState();
        float specHpRatio = weaponState != null
            ? FeaturesWorkbench.Core.EquipmentUpgradeEvaluator.EvaluateSpecializationCombatModifiers(
                weaponState.activeSpecialization,
                weaponState.specializationNodeLevel).MaxHealthBonusRatio
            : 0f;

        int newMaxHealth = FeaturesWorkbench.Core.EquipmentUpgradeEvaluator.CalculateNormalizedMaxHealth(
            baseMaxHealth,
            armorBonusHp,
            _lastBuffHealthModPercent + specHpRatio);
        if (newMaxHealth != maxHealth || armorBonusHp != prevBonusHp)
        {
            int hpDelta = armorBonusHp - prevBonusHp;
            maxHealth = newMaxHealth;
            if (adjustCurrentHealth && hpDelta > 0 && currentHealth > 0)
            {
                currentHealth = Mathf.Clamp(currentHealth + hpDelta, 0, maxHealth);
            }
            else
            {
                currentHealth = Mathf.Clamp(currentHealth, 0, maxHealth);
            }
            EmitHealthChanged();
        }
    }

    public void ApplyBuffModifiers(float healthModPercent, float staminaModPercent, float staminaRegenModPercent)
    {
        if (baseMaxHealth <= 0) baseMaxHealth = maxHealth > 0 ? maxHealth : 100;
        if (baseMaxStamina <= 0f) baseMaxStamina = maxStamina > 0f ? maxStamina : 120f;
        if (baseStaminaRegenRate <= 0f) baseStaminaRegenRate = staminaRegenRate > 0f ? staminaRegenRate : 20f;

        _lastBuffHealthModPercent = healthModPercent;
        var armorState = ResolveArmorUpgradeState();
        int armorBonusHp = armorState != null ? armorState.GetAggregatedArmorStats().BonusHealth : 0;
        _appliedArmorBonusHealth = armorBonusHp;

        var weaponState = ResolveWeaponUpgradeState();
        float specHpRatio = weaponState != null
            ? FeaturesWorkbench.Core.EquipmentUpgradeEvaluator.EvaluateSpecializationCombatModifiers(
                weaponState.activeSpecialization,
                weaponState.specializationNodeLevel).MaxHealthBonusRatio
            : 0f;

        int newMaxHealth = FeaturesWorkbench.Core.EquipmentUpgradeEvaluator.CalculateNormalizedMaxHealth(
            baseMaxHealth,
            armorBonusHp,
            healthModPercent + specHpRatio);
        float newMaxStamina = Mathf.Max(1f, baseMaxStamina * (1f + staminaModPercent));
        float wellRestedBonus = _isWellRestedActive ? WellRestedStaminaRegenBonus : 0f;
        staminaRegenRate = baseStaminaRegenRate * (1f + staminaModPercent * 0f + staminaRegenModPercent + wellRestedBonus);

        if (newMaxHealth != maxHealth)
        {
            maxHealth = newMaxHealth;
            currentHealth = Mathf.Clamp(currentHealth, 0, maxHealth);
            EmitHealthChanged();
        }

        if (Mathf.Abs(newMaxStamina - maxStamina) > 0.01f)
        {
            maxStamina = newMaxStamina;
            currentStamina = Mathf.Clamp(currentStamina, 0, maxStamina);
            OnStaminaChanged?.Invoke(currentStamina, maxStamina);
        }
    }

    void Update()
    {
        DefenseEvaluator.Tick(Time.deltaTime);

        // Auto-regenerate stamina after delay (only when not critically hungry/thirsty)
        if (Time.time >= lastStaminaUseTime + staminaRegenDelay && currentStamina < maxStamina)
        {
            RegenStamina(staminaRegenRate * Time.deltaTime);
        }

        // Drain Hunger & Thirst over time
        DrainHungerAndThirst(Time.deltaTime);

        // Apply penalty damage when hunger or thirst is depleted
        HandleEmptyPenalty();

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // Shortcut: Toggle God Mode (G)
        if (Time.timeScale > 0f && UnityEngine.InputSystem.Keyboard.current != null)
        {
            if (UnityEngine.InputSystem.Keyboard.current.gKey.wasPressedThisFrame)
            {
                ToggleGodMode();
            }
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
            EmitHealthChanged();
            OnStaminaChanged?.Invoke(currentStamina, maxStamina);
            OnHungerChanged?.Invoke(currentHunger, maxHunger);
            OnThirstChanged?.Invoke(currentThirst, maxThirst);
        }

        string msg = isGodMode ? "GOD MODE: ON (Invincible + 1-Hit Kill)" : "GOD MODE: OFF";
        Color col = isGodMode ? new Color(1f, 0.85f, 0.15f) : new Color(0.7f, 0.7f, 0.7f);

        if (PlayerUI.FloatingCombatTextManager.Instance != null)
        {
            PlayerUI.FloatingCombatTextManager.Instance.SpawnText(
                transform.position + Vector3.up * 2f,
                msg,
                col);
        }
        Debug.Log($"[PlayerStats] {msg}");
    }

    private float lastNotifiedHunger = -999f;
    private float lastNotifiedThirst = -999f;

    private void DrainHungerAndThirst(float deltaTime)
    {
        if (ServiceLocator.TryResolve<ICutsceneService>(out var cutscene) &&
            cutscene != null &&
            (cutscene.IsCutscenePlaying || cutscene.IsBossFocusActive))
        {
            return;
        }

        var timeService = ServiceLocator.Resolve<ITimeService>();
        if (timeService != null && timeService.CurrentDay == 0) return;
        if (FeaturesTime.DayNightTimeManager.Instance != null && FeaturesTime.DayNightTimeManager.Instance.CurrentDay == 0) return;

        if (isGodMode)
        {
            currentHunger = maxHunger;
            currentThirst = maxThirst;
            return;
        }
        if (currentHunger > 0)
        {
            currentHunger = Mathf.Clamp(currentHunger - hungerDrainRate * deltaTime, 0, maxHunger);
            if (Mathf.Abs(currentHunger - lastNotifiedHunger) >= 0.2f || currentHunger <= 0)
            {
                lastNotifiedHunger = currentHunger;
                OnHungerChanged?.Invoke(currentHunger, maxHunger);
            }
        }

        if (currentThirst > 0)
        {
            currentThirst = Mathf.Clamp(currentThirst - thirstDrainRate * deltaTime, 0, maxThirst);
            if (Mathf.Abs(currentThirst - lastNotifiedThirst) >= 0.2f || currentThirst <= 0)
            {
                lastNotifiedThirst = currentThirst;
                OnThirstChanged?.Invoke(currentThirst, maxThirst);
            }
        }
    }

    private void HandleEmptyPenalty()
    {
        if (ServiceLocator.TryResolve<ICutsceneService>(out var cutscene) &&
            cutscene != null &&
            (cutscene.IsCutscenePlaying || cutscene.IsBossFocusActive))
        {
            return;
        }

        var timeService = ServiceLocator.Resolve<ITimeService>();
        if (timeService != null && timeService.CurrentDay == 0) return;
        if (FeaturesTime.DayNightTimeManager.Instance != null && FeaturesTime.DayNightTimeManager.Instance.CurrentDay == 0) return;

        if (takeDamageWhenEmpty && (IsStarving || IsDehydrated))
        {
            if (Time.time >= nextDamageTime)
            {
                ApplyIncomingDamage(emptyPenaltyDamage, isCombatHit: false);
                nextDamageTime = Time.time + damageInterval;
            }
        }
    }

    // --- HEALTH METHODS ---
    public void Heal(int amount)
    {
        if (amount <= 0) return;
        int prev = currentHealth;
        currentHealth = Mathf.Clamp(currentHealth + amount, 0, maxHealth);
        if (currentHealth > 0) isDeadHandled = false;
        int actualHealed = currentHealth - prev;
        EmitHealthChanged();
        if (actualHealed > 0)
            OnHealed?.Invoke(actualHealed);

        var facts = ServiceLocator.Resolve<INarrativeFactBoard>();
        if (facts != null)
        {
            bool isLowHealth = currentHealth > 0 && currentHealth <= (maxHealth * 0.25f);
            facts.SetFact(NarrativeFactKey.PlayerLowHealthTriggered, isLowHealth ? 1 : 0);
        }
    }

    private static readonly Collider[] _parryShockwaveBuffer = new Collider[16];

    public FeaturesCombat.Core.PureLogic.CombatStatModifiers GetCombatStatModifiers()
    {
        var buffMgr = GetComponent<PlayerBuffManager>();
        GastronomyBuffType gastroBuff = buffMgr != null ? buffMgr.ActiveGastronomyBuff : GastronomyBuffType.None;
        bool hasAgility = gastroBuff == GastronomyBuffType.AgilitySurge;
        bool hasIronRoot = gastroBuff == GastronomyBuffType.IronRootStance;
        bool hasBerserker = gastroBuff == GastronomyBuffType.BerserkerHarvest;
        bool hasReflective = gastroBuff == GastronomyBuffType.ReflectiveShell;

        var weaponUpgrade = ResolveWeaponUpgradeState();
        bool sweetPotato = weaponUpgrade != null && weaponUpgrade.sweetPotatoPathUnlocked;
        bool taro = weaponUpgrade != null && weaponUpgrade.taroPathUnlocked;

        bool isDodgeEmpowered = DefenseEvaluator != null && DefenseEvaluator.IsDodgeEmpowermentActive;
        float setDodgeBonus = 0f;
        var armorUpgrade = ResolveArmorUpgradeState();
        if (armorUpgrade != null)
        {
            setDodgeBonus = armorUpgrade.GetCurrentSetBonus("Sweet Potato").DodgeDamageBonus;
        }

        return FeaturesCombat.Core.PureLogic.CombatStatModifiers.Evaluate(
            hasAgility, hasIronRoot, hasBerserker, hasReflective, sweetPotato, taro, isDodgeEmpowered, setDodgeBonus);
    }

    private void EmitParryShockwave(int blockedDamage)
    {
        int hitCount = Physics.OverlapSphereNonAlloc(transform.position + Vector3.up * 0.8f, 2.8f, _parryShockwaveBuffer, FarmBeware.Core.Runtime.NonAllocPhysics.GetEnemyLayerMask(), QueryTriggerInteraction.Collide);
        int reflectDmg = Mathf.Max(8, Mathf.RoundToInt(blockedDamage * 0.35f));

        for (int i = 0; i < hitCount; i++)
        {
            var col = _parryShockwaveBuffer[i];
            if (col == null || col.gameObject == gameObject || col.transform.IsChildOf(transform)) continue;

            var enemy = col.GetComponent<FeaturesCombat.EnemyBase>();
            if (enemy == null)
            {
                enemy = col.GetComponentInParent<FeaturesCombat.EnemyBase>();
            }
            if (enemy != null && !enemy.IsDead)
            {
                Vector3 pushDir = (enemy.transform.position - transform.position).normalized;
                if (pushDir.sqrMagnitude < 0.01f) pushDir = transform.forward;
                enemy.TakeDamage(reflectDmg, col.ClosestPoint(transform.position), pushDir * 1.8f);
            }
        }
    }

    public void TakeDamage(int amount)
    {
        ApplyIncomingDamage(amount, isCombatHit: true);
    }

    private void ApplyIncomingDamage(int amount, bool isCombatHit)
    {
        if (isGodMode || amount <= 0 || currentHealth <= 0 || isDeadHandled) return;

        var mods = GetCombatStatModifiers();
        var armorUpgrade = ResolveArmorUpgradeState();
        var weaponUpgrade = ResolveWeaponUpgradeState();
        var equip = GetComponent<PlayerEquipment>();
        bool taroHeavySuperArmor = armorUpgrade != null &&
                                   armorUpgrade.GetAggregatedArmorStats().TaroSetBonus.HasHeavyStartupSuperArmor &&
                                   equip != null &&
                                   equip.IsInHeavyStartup;
        bool effectiveSuperArmor = mods.HasPassiveSuperArmor || taroHeavySuperArmor;

        // Stage 1: Defense Evaluator (Parry & Dodge Roll i-Frames -> 0 DMG)
        if (DefenseEvaluator != null && DefenseEvaluator.EvaluateIncomingDamage(amount, false, out bool parried, out bool dodged))
        {
            if (parried)
            {
                ArmRootCounterIfEligible();
                EmitParryShockwave(amount);
                if (PlayerUI.FloatingCombatTextManager.Instance != null)
                {
                    PlayerUI.FloatingCombatTextManager.Instance.SpawnText(
                        transform.position + Vector3.up * 2f,
                        "PARRY! RIPOSTE READY!",
                        new Color(1f, 0.85f, 0.1f));
                }
                if (FeaturesCombat.Adapters.TraumaCameraShake.HasInstance && FeaturesCombat.Adapters.TraumaCameraShake.Instance != null)
                {
                    FeaturesCombat.Adapters.TraumaCameraShake.Instance.AddTrauma(0.38f);
                }
                if (FeaturesCombat.Adapters.HitstopCoordinator.HasInstance && FeaturesCombat.Adapters.HitstopCoordinator.Instance != null)
                {
                    FeaturesCombat.Adapters.HitstopCoordinator.Instance.RegisterHitstop(gameObject, 0.10f);
                }
                return;
            }

            if (dodged)
            {
                _lastDodgeTime = Time.time;
                AchievementTelemetryHooks.ReportPlayerDodgedAttack();
                if (PlayerUI.FloatingCombatTextManager.Instance != null)
                {
                    PlayerUI.FloatingCombatTextManager.Instance.SpawnText(
                        transform.position + Vector3.up * 1.8f,
                        "DODGE! (+15% DMG)",
                        new Color(0.4f, 0.9f, 1f));
                }
                return;
            }
        }

        // Stage 2 (Pre-DR): Taro Path Flat Armor (floor 35% Raw DMG), then Additive Combat Modifiers
        if (weaponUpgrade != null && weaponUpgrade.taroPathUnlocked)
        {
            int taroFlatArmor = FeaturesWorkbench.Core.EquipmentUpgradeEvaluator.EvaluateTaroPreDrFlatArmor(weaponUpgrade.specializationNodeLevel);
            amount = FeaturesWorkbench.Core.EquipmentUpgradeEvaluator.CalculatePreDrDamage(amount, taroFlatArmor);
        }

        float specDamageReduction = 0f;
        float modMitigation = mods.DamageMitigationRatio;
        if (weaponUpgrade != null)
        {
            var specMods = FeaturesWorkbench.Core.EquipmentUpgradeEvaluator.EvaluateSpecializationCombatModifiers(
                weaponUpgrade.activeSpecialization,
                weaponUpgrade.specializationNodeLevel,
                isRecentDodge: (Time.time - _lastDodgeTime) <= 3.0f,
                isRecentDamageTaken: (Time.time - _lastDamageTakenTime) <= 3.0f,
                isRecentHeavyAttack: (Time.time - _lastHeavyAttackTime) <= 3.0f);
            specDamageReduction = specMods.DamageReductionBonus;

            // CombatStatModifiers.Evaluate adds a legacy +0.10f when taroPathUnlocked is true;
            // strip it so EvaluateSpecializationCombatModifiers is the single source of truth for Taro DR (avoiding 0.10 + 0.10 double-counting).
            if (weaponUpgrade.taroPathUnlocked)
            {
                modMitigation = Mathf.Max(0f, modMitigation - 0.10f);
            }
        }

        float totalModMitigation = Mathf.Clamp(modMitigation + specDamageReduction, 0f, 0.75f);
        if (totalModMitigation > 0f)
        {
            amount = Mathf.Max(1, Mathf.RoundToInt(amount * (1f - totalModMitigation)));
        }

        // Stage 3: Combined Gear Defense + Workbench Armor Plating mitigation ratio (hard cap 75%)
        if (armorUpgrade != null)
        {
            var armorSnap = armorUpgrade.GetAggregatedArmorStats();
            if (armorSnap.TotalMitigationRatio > 0f)
            {
                amount = FeaturesWorkbench.Core.EquipmentUpgradeEvaluator.CalculateMitigatedDamage(amount, armorSnap.TotalMitigationRatio);
            }
        }

        // Stage 4: Final Clamp & Taro 5-pc Root Counter Shockwave trigger when absorbing hit with Super Armor
        amount = Mathf.Max(1, amount);
        if (effectiveSuperArmor)
        {
            ArmRootCounterIfEligible();
        }

        _lastDamageTakenTime = Time.time;

        currentHealth = Mathf.Clamp(currentHealth - amount, 0, maxHealth);
        EmitHealthChanged();
        OnDamageTaken?.Invoke(amount);
        AchievementTelemetryHooks.ReportPlayerDamaged(amount, currentHealth, maxHealth, isCombatHit);

        var facts = ServiceLocator.Resolve<INarrativeFactBoard>();
        if (facts != null)
        {
            bool isLowHealth = currentHealth > 0 && currentHealth <= (maxHealth * 0.25f);
            facts.SetFact(NarrativeFactKey.PlayerLowHealthTriggered, isLowHealth ? 1 : 0);
        }

        if (playerAnimator == null)
        {
            playerAnimator = GetComponentInChildren<Animator>();
        }

        if (currentHealth <= 0 && !isDeadHandled)
        {
            isDeadHandled = true;
            if (PlayerControl.HasAnimatorParameter(playerAnimator, "IsDead", AnimatorControllerParameterType.Bool))
            {
                playerAnimator.updateMode = AnimatorUpdateMode.UnscaledTime;
                playerAnimator.SetBool("IsDead", true);
            }
            OnPlayerDied?.Invoke();
            var timeSvc = ServiceLocator.Resolve<ITimeService>();
            bool isDuringNight = (timeSvc != null && timeSvc.IsNight) ||
                                 (TimeManager.Instance != null && TimeManager.Instance.currentPhase == TimeManager.DayPhase.Night) ||
                                 (FeaturesTime.DayNightTimeManager.Instance != null && FeaturesTime.DayNightTimeManager.Instance.IsNight);
            AchievementTelemetryHooks.ReportPlayerDied(isDuringNight);
        }

        // 1. Red flash on player body to indicate incoming hit
        TriggerHurtFlash();

        // 2. Camera trauma shake on player damage
        if (FeaturesCombat.Adapters.TraumaCameraShake.HasInstance && FeaturesCombat.Adapters.TraumaCameraShake.Instance != null)
        {
            FeaturesCombat.Adapters.TraumaCameraShake.Instance.AddTrauma(0.20f);
        }
        if (FeaturesCamera.IsometricCameraController.Instance != null)
        {
            FeaturesCamera.IsometricCameraController.Instance.TriggerShake(0.14f, 0.20f);
        }

        // 3. Hit reaction on all non-lethal monster hits (> 0 DMG) unless Super Armor or actively attacking
        var pc = GetComponent<PlayerControl>();
        bool isAttacking = pc != null && pc.IsAttacking;
        if (FeaturesCombat.Core.PureLogic.DefenseEvaluator.ShouldTriggerHitReaction(
                amount, currentHealth, effectiveSuperArmor, isAttacking, isCombatHit) &&
            PlayerControl.HasAnimatorParameter(playerAnimator, "HitReact", AnimatorControllerParameterType.Trigger))
        {
            playerAnimator.ResetTrigger("HitReact");
            playerAnimator.SetTrigger("HitReact");
        }
    }

    private void TriggerHurtFlash()
    {
        if (playerRenderers == null || playerRenderers.Length == 0)
        {
            playerRenderers = GetComponentsInChildren<Renderer>(true);
        }

        if (playerRenderers == null || playerRenderers.Length == 0) return;

        if (hurtFlashCoroutine != null)
            StopCoroutine(hurtFlashCoroutine);

        if (isActiveAndEnabled)
            hurtFlashCoroutine = StartCoroutine(RoutineHurtFlash());
    }

    private System.Collections.IEnumerator RoutineHurtFlash()
    {
        if (hurtPropBlock == null) hurtPropBlock = new MaterialPropertyBlock();

        hurtPropBlock.SetFloat(HitFlashAmountPropertyId, 1.0f);
        hurtPropBlock.SetColor(HitFlashColorPropertyId, hurtFlashColor);
        hurtPropBlock.SetColor(BaseColorPropertyId, hurtFlashColor);
        hurtPropBlock.SetColor(ColorPropertyId, hurtFlashColor);

        foreach (var r in playerRenderers)
        {
            if (r != null && !(r is ParticleSystemRenderer) && !(r is LineRenderer))
            {
                r.SetPropertyBlock(hurtPropBlock);
            }
        }

        yield return new WaitForSeconds(hurtFlashDuration);

        foreach (var r in playerRenderers)
        {
            if (r != null && !(r is ParticleSystemRenderer) && !(r is LineRenderer))
            {
                r.SetPropertyBlock(null);
            }
        }

        hurtFlashCoroutine = null;
    }

    public void TakeDamage(int damage, Vector3 hitPoint, Vector3 hitDirection)
    {
        TakeDamage(damage);
    }

    public bool IsDead => currentHealth <= 0;

    // --- STAMINA METHODS ---
    public bool UseStamina(float amount)
    {
        if (isGodMode)
        {
            currentStamina = maxStamina;
            OnStaminaChanged?.Invoke(currentStamina, maxStamina);
            return true;
        }

        if (currentStamina > 0)
        {
            currentStamina = Mathf.Clamp(currentStamina - amount, 0, maxStamina);
            lastStaminaUseTime = Time.time;
            OnStaminaChanged?.Invoke(currentStamina, maxStamina);
            return currentStamina > 0;
        }
        return false; // Stamina depleted
    }

    public void RegenStamina(float amount)
    {
        currentStamina = Mathf.Clamp(currentStamina + amount, 0, maxStamina);
        OnStaminaChanged?.Invoke(currentStamina, maxStamina);
    }

    // --- HUNGER & THIRST METHODS ---
    public void Eat(float amount)
    {
        currentHunger = Mathf.Clamp(currentHunger + amount, 0, maxHunger);
        OnHungerChanged?.Invoke(currentHunger, maxHunger);
    }

    public void Drink(float amount)
    {
        currentThirst = Mathf.Clamp(currentThirst + amount, 0, maxThirst);
        OnThirstChanged?.Invoke(currentThirst, maxThirst);
    }

    /// <summary>
    /// Restores all player vital stats at once (used by Save/Load system).
    /// </summary>
    public void RestoreStats(int hp, float stamina, float hunger, float thirst)
    {
        isStatsRestored = true;
        RefreshArmorDerivedStats(adjustCurrentHealth: false);
        currentHealth = Mathf.Clamp(hp, 1, maxHealth);
        if (currentHealth > 0) isDeadHandled = false;
        currentStamina = Mathf.Clamp(stamina, 0f, maxStamina);
        currentHunger = Mathf.Clamp(hunger, 0f, maxHunger);
        currentThirst = Mathf.Clamp(thirst, 0f, maxThirst);
        lastNotifiedHunger = currentHunger;
        lastNotifiedThirst = currentThirst;

        EmitHealthChanged();
        OnStaminaChanged?.Invoke(currentStamina, maxStamina);
        OnHungerChanged?.Invoke(currentHunger, maxHunger);
        OnThirstChanged?.Invoke(currentThirst, maxThirst);
    }
}
