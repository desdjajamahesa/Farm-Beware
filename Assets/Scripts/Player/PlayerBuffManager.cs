using System;
using System.Collections.Generic;
using UnityEngine;
using FarmBeware.Core.Runtime;
using FeaturesTime;

public class PlayerBuffManager : MonoBehaviour, IBuffStateService, IFoodBuffApplier
{
    [Serializable]
    public class ActiveBuff
    {
        public BuffEffectData data;
        public float remainingDuration;
        public float tickIntervalTimer;

        public ActiveBuff(BuffEffectData buff)
        {
            data = buff;
            remainingDuration = buff.duration;
            tickIntervalTimer = 1f; // Default 1 second per tick for periodic effects
        }
    }

    public event Action OnBuffsChanged;

    [Header("Runtime Buffs")]
    [SerializeField] private List<ActiveBuff> activeBuffs = new List<ActiveBuff>();
    [SerializeField] private GastronomyBuffType activeGastronomyBuff = GastronomyBuffType.None;
    [SerializeField] private float activeGastronomyRemaining = 0f;

    public GastronomyBuffType ActiveGastronomyBuff => activeGastronomyRemaining > 0f ? activeGastronomyBuff : GastronomyBuffType.None;
    public int ActiveGastronomyBuffId => (int)ActiveGastronomyBuff;
    public float ActiveGastronomyBuffRemaining => activeGastronomyRemaining > 0f ? activeGastronomyRemaining : 0f;

    public void SetActiveGastronomyBuff(GastronomyBuffType buffType, float durationSeconds)
    {
        activeGastronomyBuff = buffType;
        activeGastronomyRemaining = buffType != GastronomyBuffType.None ? Mathf.Max(0f, durationSeconds) : 0f;
        OnBuffsChanged?.Invoke();
    }

    public void RestoreGastronomyBuff(int buffTypeId, float fallbackDuration = -1f)
    {
        if (buffTypeId == 0)
        {
            SetActiveGastronomyBuff(GastronomyBuffType.None, 0f);
            return;
        }

        float resolvedDuration = fallbackDuration;
        if (resolvedDuration <= 0f)
        {
            float maxRem = 0f;
            for (int i = 0; i < activeBuffs.Count; i++)
            {
                if (activeBuffs[i] != null && activeBuffs[i].remainingDuration > maxRem)
                {
                    maxRem = activeBuffs[i].remainingDuration;
                }
            }
            resolvedDuration = maxRem > 0f ? maxRem : 120f;
        }
        GastronomyBuffType parsed = Enum.IsDefined(typeof(GastronomyBuffType), buffTypeId)
            ? (GastronomyBuffType)buffTypeId
            : GastronomyBuffType.None;
        SetActiveGastronomyBuff(parsed, resolvedDuration);
    }

    private PlayerStats playerStats;
    private int _foodHealCumulativeThisMeal;
    public PlayerStats PlayerStatsRef => playerStats != null ? playerStats : (playerStats = GetComponent<PlayerStats>());

    public IReadOnlyList<ActiveBuff> ActiveBuffs => activeBuffs;

    private void Awake()
    {
        if (playerStats == null)
            playerStats = GetComponent<PlayerStats>();
        ServiceLocator.Register<IBuffStateService>(this);
    }

    private void Start()
    {
        SubscribeTimeEvents();
    }

    private void OnEnable()
    {
        SubscribeTimeEvents();
    }

    private void OnDisable()
    {
        UnsubscribeTimeEvents();
    }

    private void SubscribeTimeEvents()
    {
        if (TimeManager.Instance != null)
        {
            TimeManager.Instance.OnDayChanged -= HandleDayChanged;
            TimeManager.Instance.OnDayChanged += HandleDayChanged;
        }
        if (DayNightTimeManager.Instance != null)
        {
            DayNightTimeManager.Instance.OnDayChanged -= HandleDayChanged;
            DayNightTimeManager.Instance.OnDayChanged += HandleDayChanged;
        }
        var timeService = ServiceLocator.Resolve<ITimeService>();
        if (timeService != null)
        {
            timeService.OnDayChanged -= HandleDayChanged;
            timeService.OnDayChanged += HandleDayChanged;
        }
    }

    private void UnsubscribeTimeEvents()
    {
        if (TimeManager.Instance != null)
        {
            TimeManager.Instance.OnDayChanged -= HandleDayChanged;
        }
        if (DayNightTimeManager.Instance != null)
        {
            DayNightTimeManager.Instance.OnDayChanged -= HandleDayChanged;
        }
        var timeService = ServiceLocator.Resolve<ITimeService>();
        if (timeService != null)
        {
            timeService.OnDayChanged -= HandleDayChanged;
        }
    }

    private void HandleDayChanged(int newDay)
    {
        ClearAllBuffs();
    }

    /// <summary>
    /// Immediately clears all active buffs on sleep or day change,
    /// resets player stat modifiers to base values, and clears the buff HUD.
    /// </summary>
    public void ClearAllBuffs()
    {
        bool hadAny = (activeBuffs != null && activeBuffs.Count > 0) || activeGastronomyBuff != GastronomyBuffType.None;
        if (!hadAny) return;

        activeBuffs?.Clear();
        activeGastronomyBuff = GastronomyBuffType.None;
        activeGastronomyRemaining = 0f;
        _foodHealCumulativeThisMeal = 0;
        ApplyBuffModifiersToPlayer();
        OnBuffsChanged?.Invoke();
        Debug.Log("[PlayerBuffManager] ☀️ All food buffs have been cleared upon sleeping. Player wakes up fresh!");
    }

    /// <summary>
    /// Exports active buffs into decoupled snapshot structs for persistence.
    /// </summary>
    public void ExportBuffSnapshots(List<BuffSnapshotData> output)
    {
        if (output == null) return;
        output.Clear();
        if (activeBuffs == null) return;

        for (int i = 0; i < activeBuffs.Count; i++)
        {
            var ab = activeBuffs[i];
            if (ab == null || ab.data == null || ab.remainingDuration <= 0f) continue;

            output.Add(new BuffSnapshotData(
                ab.data.buffName ?? "",
                (int)ab.data.buffType,
                ab.data.value,
                ab.data.duration,
                ab.remainingDuration,
                ab.data.description ?? ""
            ));
        }
    }

    /// <summary>
    /// Replaces active runtime buffs strictly with decoupled snapshots restored from save data.
    /// Clears any residual buffs from prior sessions or other save slots first.
    /// </summary>
    public void RestoreFromBuffSnapshots(IReadOnlyList<BuffSnapshotData> snapshots)
    {
        if (activeBuffs == null)
            activeBuffs = new List<ActiveBuff>();
        else
            activeBuffs.Clear();
        activeGastronomyBuff = GastronomyBuffType.None;
        activeGastronomyRemaining = 0f;
        _foodHealCumulativeThisMeal = 0;

        if (snapshots != null)
        {
            for (int i = 0; i < snapshots.Count; i++)
            {
                var sb = snapshots[i];
                if (sb.RemainingDuration <= 0f) continue;

                var buffData = new BuffEffectData(
                    (BuffType)sb.BuffType,
                    sb.Value,
                    sb.Duration > 0f ? sb.Duration : sb.RemainingDuration,
                    sb.BuffName ?? "",
                    sb.Description ?? ""
                );

                activeBuffs.Add(new ActiveBuff(buffData)
                {
                    remainingDuration = sb.RemainingDuration
                });
            }
        }

        ApplyBuffModifiersToPlayer();
        OnBuffsChanged?.Invoke();
    }

    /// <summary>
    /// Replaces active runtime buffs strictly with the state restored from a loaded save slot.
    /// Clears any residual buffs from prior sessions or other save slots first.
    /// </summary>
    public void RestoreActiveBuffs(List<FeaturesSaveSystem.SavedActiveBuff> savedBuffs)
    {
        if (savedBuffs == null || savedBuffs.Count == 0)
        {
            RestoreFromBuffSnapshots(null);
            return;
        }

        var snapshots = new List<BuffSnapshotData>(savedBuffs.Count);
        for (int i = 0; i < savedBuffs.Count; i++)
        {
            var sb = savedBuffs[i];
            if (sb == null || sb.remainingDuration <= 0f) continue;

            snapshots.Add(new BuffSnapshotData(
                sb.buffName ?? "",
                sb.buffType,
                sb.value,
                sb.duration,
                sb.remainingDuration,
                sb.description ?? ""
            ));
        }

        RestoreFromBuffSnapshots(snapshots);
    }

    [Header("Fast-Forward Time Integration")]
    [Tooltip("Pengali waktu kustom untuk keperluan testing/override (nilai <= 0 mengabaikan override).")]
    [SerializeField] private float timeMultiplierOverride = -1f;

    public float TimeMultiplierOverride
    {
        get => timeMultiplierOverride;
        set => timeMultiplierOverride = value;
    }

    /// <summary>
    /// Returns the active time speed multiplier (e.g., x8 Fast-Forward mode via Shortcut 0).
    /// </summary>
    public float GetActiveTimeMultiplier()
    {
        if (timeMultiplierOverride > 0f)
            return timeMultiplierOverride;

        if (FeaturesTime.DayNightTimeManager.Instance != null)
        {
            return FeaturesTime.DayNightTimeManager.Instance.FastForwardMultiplier;
        }

        var dnt = FindFirstObjectByType<FeaturesTime.DayNightTimeManager>();
        if (dnt != null)
        {
            return dnt.FastForwardMultiplier;
        }

        return 1.0f;
    }

    private void Update()
    {
        TickBuffs(Time.deltaTime);
    }

    /// <summary>
    /// Updates active buff durations using the given deltaTime (supports x8 fast-forward and unit tests).
    /// </summary>
    public void TickBuffs(float deltaSeconds)
    {
        bool changed = false;
        float dt = deltaSeconds * GetActiveTimeMultiplier();

        if (activeGastronomyBuff != GastronomyBuffType.None)
        {
            activeGastronomyRemaining -= dt;
            if (activeGastronomyRemaining <= 0f)
            {
                activeGastronomyBuff = GastronomyBuffType.None;
                activeGastronomyRemaining = 0f;
                changed = true;
            }
        }

        if (activeBuffs.Count == 0)
        {
            if (changed) OnBuffsChanged?.Invoke();
            return;
        }

        for (int i = activeBuffs.Count - 1; i >= 0; i--)
        {
            var buff = activeBuffs[i];
            buff.remainingDuration -= dt;

            // Handle periodic tick (HealthRegenTick)
            if (buff.data != null && buff.data.buffType == BuffType.HealthRegenTick)
            {
                buff.tickIntervalTimer -= dt;
                while (buff.tickIntervalTimer <= 0f)
                {
                    buff.tickIntervalTimer += 1f;
                    var ps = PlayerStatsRef;
                    if (ps != null)
                    {
                        int beforeHp = ps.currentHealth;
                        int healPerTick = Mathf.RoundToInt(buff.data.value);
                        ps.Heal(healPerTick);
                        int gainedHp = Mathf.Max(0, ps.currentHealth - beforeHp);
                        if (gainedHp > 0)
                        {
                            _foodHealCumulativeThisMeal += gainedHp;
                            AchievementTelemetryHooks.ReportFoodRestoredHealth(_foodHealCumulativeThisMeal, ps.maxHealth);
                        }
                    }
                }
            }

            // Check expiration
            if (buff.remainingDuration <= 0f)
            {
                activeBuffs.RemoveAt(i);
                changed = true;
            }
        }

        if (changed)
        {
            ApplyBuffModifiersToPlayer();
            OnBuffsChanged?.Invoke();
        }
    }

    public void ApplyBuff(BuffEffectData newBuff)
    {
        if (newBuff == null) return;

        ApplyBuffInternal(newBuff);
        ApplyBuffModifiersToPlayer();
        OnBuffsChanged?.Invoke();
    }

    /// <summary>
    /// Applies a consumed FoodItemData dish using V0.4 rules:
    /// - Instant Recovery dishes never clear or overwrite active Battle/Gastronomy buffs.
    /// - Non-instant dishes replace prior active food buffs and set explicit GastronomyBuffType.
    /// </summary>
    public void ApplyFoodBuffs(FoodItemData food)
    {
        if (food == null || food.isInstantRecovery) return;

        bool hasGastronomy = food.gastronomyBuff != GastronomyBuffType.None;
        bool hasBuffEffects = food.buffEffects != null && food.buffEffects.Count > 0;
        if (!hasGastronomy && !hasBuffEffects) return;

        activeBuffs.Clear();
        activeGastronomyBuff = food.gastronomyBuff;
        activeGastronomyRemaining = 0f;
        _foodHealCumulativeThisMeal = 0;

        if (hasBuffEffects)
        {
            foreach (var buff in food.buffEffects)
            {
                if (buff != null)
                {
                    ApplyBuffInternal(buff);
                    if (buff.duration > activeGastronomyRemaining)
                    {
                        activeGastronomyRemaining = buff.duration;
                    }
                }
            }
        }

        if (hasGastronomy && activeGastronomyRemaining <= 0f)
        {
            activeGastronomyRemaining = 120f;
        }

        ApplyBuffModifiersToPlayer();
        OnBuffsChanged?.Invoke();
    }

    /// <summary>
    /// Applies a consumed dish's buff bundle using the non-stacking food rule:
    /// all currently active food buffs are replaced by the newly consumed dish's effects.
    /// </summary>
    public void ApplyBuffs(IEnumerable<BuffEffectData> buffs)
    {
        if (buffs == null) return;

        bool hasValidBuff = false;
        foreach (var buff in buffs)
        {
            if (buff != null)
            {
                hasValidBuff = true;
                break;
            }
        }
        if (!hasValidBuff) return;

        activeBuffs.Clear();
        activeGastronomyBuff = GastronomyBuffType.None;
        activeGastronomyRemaining = 0f;
        _foodHealCumulativeThisMeal = 0;

        foreach (var buff in buffs)
        {
            if (buff != null)
            {
                ApplyBuffInternal(buff);
            }
        }

        ApplyBuffModifiersToPlayer();
        OnBuffsChanged?.Invoke();
    }

    private void ApplyBuffInternal(BuffEffectData newBuff)
    {
        if (newBuff == null) return;

        // Non-stacking per BuffType: replace any existing entry of the same stat type
        // without mutating the source ScriptableObject's BuffEffectData instance.
        for (int i = 0; i < activeBuffs.Count; i++)
        {
            var existing = activeBuffs[i];
            if (existing != null && existing.data != null && existing.data.buffType == newBuff.buffType)
            {
                activeBuffs[i] = new ActiveBuff(newBuff);
                return;
            }
        }

        activeBuffs.Add(new ActiveBuff(newBuff));
    }

    public bool HasBuff(string name)
    {
        if (string.IsNullOrEmpty(name)) return false;
        for (int i = 0; i < activeBuffs.Count; i++)
        {
            if (activeBuffs[i].data != null && 
                string.Equals(activeBuffs[i].data.buffName, name, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    public bool HasBuffKeyword(string keyword)
    {
        if (string.IsNullOrEmpty(keyword)) return false;
        for (int i = 0; i < activeBuffs.Count; i++)
        {
            if (activeBuffs[i].data != null && 
                !string.IsNullOrEmpty(activeBuffs[i].data.buffName) &&
                activeBuffs[i].data.buffName.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }
        }
        return false;
    }

    public float GetTotalModifier(BuffType type)
    {
        float total = 0f;
        for (int i = 0; i < activeBuffs.Count; i++)
        {
            if (activeBuffs[i].data.buffType == type)
            {
                total += activeBuffs[i].data.value;
            }
        }
        return total;
    }

    public float GetSpeedMultiplier()
    {
        return 1f + GetTotalModifier(BuffType.MoveSpeedPercent);
    }

    public float GetAttackDamageMultiplier()
    {
        return 1f + GetTotalModifier(BuffType.AttackDamagePercent);
    }

    public float GetAttackSpeedMultiplier()
    {
        return 1f + GetTotalModifier(BuffType.AttackSpeedPercent);
    }

    private void ApplyBuffModifiersToPlayer()
    {
        var ps = PlayerStatsRef;
        if (ps != null)
        {
            ps.ApplyBuffModifiers(
                GetTotalModifier(BuffType.MaxHealthPercent),
                GetTotalModifier(BuffType.MaxStaminaPercent),
                GetTotalModifier(BuffType.StaminaRegenPercent)
            );
        }
    }
}
