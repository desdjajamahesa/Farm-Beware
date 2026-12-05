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
    [Tooltip("Pengurangan lapar per detik (0.20f = ~8.3 menit per 100 hunger, terkalibrasi dengan linimasa 18 menit).")]
    public float hungerDrainRate = 0.20f;

    [Header("Thirst")]
    public float maxThirst = 100f;
    public float currentThirst;
    [Tooltip("Pengurangan haus per detik (0.25f = ~6.6 menit per 100 thirst, terkalibrasi dengan kapasitas botol 4 sips).")]
    public float thirstDrainRate = 0.25f;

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

    private void OnEnable()
    {
        var armorState = GetComponent<FeaturesWorkbench.PlayerArmorUpgradeState>() ?? FeaturesWorkbench.PlayerArmorUpgradeState.Instance;
        if (armorState != null)
        {
            armorState.OnEquipmentChanged -= HandleArmorStateChanged;
            armorState.OnEquipmentChanged += HandleArmorStateChanged;
            armorState.OnArmorUpgraded -= HandleArmorUpgradedChanged;
            armorState.OnArmorUpgraded += HandleArmorUpgradedChanged;
        }
    }

    private void OnDisable()
    {
        var armorState = GetComponent<FeaturesWorkbench.PlayerArmorUpgradeState>() ?? FeaturesWorkbench.PlayerArmorUpgradeState.Instance;
        if (armorState != null)
        {
            armorState.OnEquipmentChanged -= HandleArmorStateChanged;
            armorState.OnArmorUpgraded -= HandleArmorUpgradedChanged;
        }
    }

    private void HandleArmorStateChanged(EquipmentSlotType slot, ItemData item) => RefreshArmorDerivedStats();
    private void HandleArmorUpgradedChanged() => RefreshArmorDerivedStats();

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

        var armorState = GetComponent<FeaturesWorkbench.PlayerArmorUpgradeState>() ?? FeaturesWorkbench.PlayerArmorUpgradeState.Instance;
        int armorBonusHp = armorState != null ? armorState.GetAggregatedArmorStats().BonusHealth : 0;
        int prevBonusHp = _appliedArmorBonusHealth;
        _appliedArmorBonusHealth = armorBonusHp;

        int newMaxHealth = Mathf.Max(1, Mathf.RoundToInt(baseMaxHealth * (1f + _lastBuffHealthModPercent)) + armorBonusHp);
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
        var armorState = GetComponent<FeaturesWorkbench.PlayerArmorUpgradeState>() ?? FeaturesWorkbench.PlayerArmorUpgradeState.Instance;
        int armorBonusHp = armorState != null ? armorState.GetAggregatedArmorStats().BonusHealth : 0;
        _appliedArmorBonusHealth = armorBonusHp;

        int newMaxHealth = Mathf.Max(1, Mathf.RoundToInt(baseMaxHealth * (1f + healthModPercent)) + armorBonusHp);
        float newMaxStamina = Mathf.Max(1f, baseMaxStamina * (1f + staminaModPercent));
        staminaRegenRate = baseStaminaRegenRate * (1f + staminaRegenModPercent);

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

        // Shortcut: Toggle God Mode (G)
        if (Time.timeScale > 0f && UnityEngine.InputSystem.Keyboard.current != null)
        {
            if (UnityEngine.InputSystem.Keyboard.current.gKey.wasPressedThisFrame)
            {
                ToggleGodMode();
            }
        }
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

        string msg = isGodMode ? "🛡️ GOD MODE: ON (Invincible + 1-Hit Kill)" : "🛡️ GOD MODE: OFF";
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
        bool hasAgility = buffMgr != null && (buffMgr.HasBuffKeyword("Agility") || buffMgr.HasBuffKeyword("Surge"));
        bool hasIronRoot = buffMgr != null && (buffMgr.HasBuffKeyword("Iron Root") || buffMgr.HasBuffKeyword("Stance"));
        bool hasBerserker = buffMgr != null && (buffMgr.HasBuffKeyword("Berserker") || buffMgr.HasBuffKeyword("Smite"));
        bool hasReflective = buffMgr != null && (buffMgr.HasBuffKeyword("Reflective") || buffMgr.HasBuffKeyword("Shell") || buffMgr.HasBuffKeyword("Deflect"));

        var weaponUpgrade = GetComponent<FeaturesWorkbench.PlayerWeaponUpgradeState>() ?? FeaturesWorkbench.PlayerWeaponUpgradeState.Instance;
        bool sweetPotato = weaponUpgrade != null && weaponUpgrade.sweetPotatoPathUnlocked;
        bool taro = weaponUpgrade != null && weaponUpgrade.taroPathUnlocked;

        bool isDodgeEmpowered = DefenseEvaluator != null && DefenseEvaluator.IsDodgeEmpowermentActive;
        float setDodgeBonus = 0f;
        var armorUpgrade = GetComponent<FeaturesWorkbench.PlayerArmorUpgradeState>() ?? FeaturesWorkbench.PlayerArmorUpgradeState.Instance;
        if (armorUpgrade != null)
        {
            setDodgeBonus = armorUpgrade.GetCurrentSetBonus("Sweet Potato").DodgeDamageBonus;
        }

        return FeaturesCombat.Core.PureLogic.CombatStatModifiers.Evaluate(
            hasAgility, hasIronRoot, hasBerserker, hasReflective, sweetPotato, taro, isDodgeEmpowered, setDodgeBonus);
    }

    private void EmitParryShockwave(int blockedDamage)
    {
        int hitCount = Physics.OverlapSphereNonAlloc(transform.position + Vector3.up * 0.8f, 2.8f, _parryShockwaveBuffer, ~0, QueryTriggerInteraction.Collide);
        int reflectDmg = Mathf.Max(8, Mathf.RoundToInt(blockedDamage * 0.35f));

        for (int i = 0; i < hitCount; i++)
        {
            var col = _parryShockwaveBuffer[i];
            if (col == null || col.gameObject == gameObject || col.transform.IsChildOf(transform)) continue;

            var enemy = col.GetComponent<FeaturesCombat.EnemyBase>() ?? col.GetComponentInParent<FeaturesCombat.EnemyBase>();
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

        // 0. Defense Evaluator: Check precision parry and dodge roll i-frames
        if (DefenseEvaluator != null && DefenseEvaluator.EvaluateIncomingDamage(amount, false, out bool parried, out bool dodged))
        {
            if (parried)
            {
                EmitParryShockwave(amount);
                if (PlayerUI.FloatingCombatTextManager.Instance != null)
                {
                    PlayerUI.FloatingCombatTextManager.Instance.SpawnText(
                        transform.position + Vector3.up * 2f,
                        "⚡ PARRY! RIPOSTE READY!",
                        new Color(1f, 0.85f, 0.1f));
                }
                FeaturesCombat.Adapters.TraumaCameraShake.Instance?.AddTrauma(0.38f);
                FeaturesCombat.Adapters.HitstopCoordinator.Instance?.RegisterHitstop(gameObject, 0.10f);
                return;
            }

            if (dodged)
            {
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

        // Apply Stat Modifier damage mitigation ratio (e.g. Iron Root Stance 25%, Taro Path 10%)
        if (mods.DamageMitigationRatio > 0f)
        {
            amount = Mathf.Max(1, Mathf.RoundToInt(amount * (1f - mods.DamageMitigationRatio)));
        }

        // Apply combined Gear Defense + Workbench Armor Plating mitigation ratio (requires equipped armor)
        var armorUpgrade = GetComponent<FeaturesWorkbench.PlayerArmorUpgradeState>() ?? FeaturesWorkbench.PlayerArmorUpgradeState.Instance;
        if (armorUpgrade != null)
        {
            var armorSnap = armorUpgrade.GetAggregatedArmorStats();
            if (armorSnap.TotalMitigationRatio > 0f)
            {
                amount = FeaturesWorkbench.Core.EquipmentUpgradeEvaluator.CalculateMitigatedDamage(amount, armorSnap.TotalMitigationRatio);
            }
        }

        var weaponUpgrade = FeaturesWorkbench.PlayerWeaponUpgradeState.Instance;
        if (weaponUpgrade != null && weaponUpgrade.taroPathUnlocked)
        {
            // Taro Path: +15 Armor (flat damage reduction, minimum 1 damage on hit)
            amount = Mathf.Max(1, amount - 15);
        }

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
        FeaturesCombat.Adapters.TraumaCameraShake.Instance?.AddTrauma(0.20f);
        if (FeaturesCamera.IsometricCameraController.Instance != null)
        {
            FeaturesCamera.IsometricCameraController.Instance.TriggerShake(0.14f, 0.20f);
        }

        // 3. Hit reaction on all non-lethal monster hits (> 0 DMG) unless Super Armor or actively attacking
        var pc = GetComponent<PlayerControl>();
        bool isAttacking = pc != null && pc.IsAttacking;
        if (FeaturesCombat.Core.PureLogic.DefenseEvaluator.ShouldTriggerHitReaction(
                amount, currentHealth, mods.HasPassiveSuperArmor, isAttacking, isCombatHit) &&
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
