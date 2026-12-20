using System;
using UnityEngine;

namespace FeaturesCombat.Core.PureLogic
{
    public readonly struct EnemyDamageResult
    {
        public readonly int EffectiveDamage;
        public readonly int NewHealth;
        public readonly int MaxHealth;
        public readonly bool Killed;
        public readonly StaggerTier StaggerTier;
        public readonly bool PoiseBroken;
        public readonly bool ShouldInterruptSkill;
        public readonly bool ShouldEvictToken;
        public readonly bool PhaseChanged;
        public readonly int NewPhase;

        public EnemyDamageResult(
            int effectiveDamage,
            int newHealth,
            int maxHealth,
            bool killed,
            StaggerTier staggerTier,
            bool poiseBroken,
            bool shouldInterruptSkill,
            bool shouldEvictToken,
            bool phaseChanged,
            int newPhase)
        {
            EffectiveDamage = effectiveDamage;
            NewHealth = newHealth;
            MaxHealth = maxHealth;
            Killed = killed;
            StaggerTier = staggerTier;
            PoiseBroken = poiseBroken;
            ShouldInterruptSkill = shouldInterruptSkill;
            ShouldEvictToken = shouldEvictToken;
            PhaseChanged = phaseChanged;
            NewPhase = newPhase;
        }
    }

    public readonly struct EnemyDayScaleResult
    {
        public readonly int ScaledMaxHealth;
        public readonly int ScaledArmor;
        public readonly int ScaledContactDamage;
        public readonly int ScaledMinGold;
        public readonly int ScaledMaxGold;
        public readonly float DamageMultiplier;

        public EnemyDayScaleResult(
            int scaledMaxHealth,
            int scaledArmor,
            int scaledContactDamage,
            int scaledMinGold,
            int scaledMaxGold,
            float damageMultiplier)
        {
            ScaledMaxHealth = scaledMaxHealth;
            ScaledArmor = scaledArmor;
            ScaledContactDamage = scaledContactDamage;
            ScaledMinGold = scaledMinGold;
            ScaledMaxGold = scaledMaxGold;
            DamageMultiplier = damageMultiplier;
        }
    }

    /// <summary>
    /// Pure C# Zero-GC combat core managing enemy health, armor mitigation, poise/stagger,
    /// boss phase transitions, cooldown timers, day scaling, and pool-safe resets.
    /// </summary>
    public sealed class EnemyHealthAndPoiseController
    {
        public PoiseTracker Poise { get; } = new PoiseTracker();

        public int MaxHealth { get; private set; } = 100;
        public int CurrentHealth { get; private set; } = 100;
        public int Armor { get; private set; } = 20;
        public int OriginalArmor { get; private set; } = 20;
        public bool IsDead => CurrentHealth <= 0;

        public bool IsEliteSurge { get; private set; }
        public int BossCoreDropCount { get; private set; } = 1;
        public int CurrentPhase { get; private set; } = 1;

        public float SkillCooldownTimer { get; private set; }
        public float LastAttackTime { get; private set; }
        public float LastRetreatHealTime { get; private set; } = -99f;
        public float DayDamageScale { get; private set; } = 1.0f;

        private bool _hasCapturedBaseStats;
        private EnemyType _baseCapturedType = EnemyType.TuberMaw;
        private int _baseMaxHealth = 100;
        private int _baseArmor = 20;
        private int _baseContactDamage = 15;
        private int _baseMinGold = 200;
        private int _baseMaxGold = 500;

        public bool HasCapturedBaseFor(EnemyType enemyType) =>
            _hasCapturedBaseStats && _baseCapturedType == enemyType;

        public void CaptureBaseStats(
            EnemyType enemyType,
            int maxHealth,
            int armor,
            int contactDamage,
            int minGold,
            int maxGold)
        {
            _baseCapturedType = enemyType;
            _baseMaxHealth = Math.Max(1, maxHealth);
            _baseArmor = Math.Max(0, armor);
            _baseContactDamage = Math.Max(1, contactDamage);
            _baseMinGold = Math.Max(0, minGold);
            _baseMaxGold = Math.Max(_baseMinGold, maxGold);
            DayDamageScale = 1.0f;
            _hasCapturedBaseStats = true;
        }

        public void ConfigureRuntimeStats(int maxHealth, int currentHealth, int armor, int originalArmor)
        {
            MaxHealth = Math.Max(1, maxHealth);
            CurrentHealth = Math.Clamp(currentHealth, 0, MaxHealth);
            Armor = Math.Max(0, armor);
            OriginalArmor = Math.Max(0, originalArmor);
        }

        public void SyncTimersAndFlags(
            float skillCooldownTimer,
            float lastAttackTime,
            float lastRetreatHealTime,
            bool isEliteSurge,
            int bossCoreDropCount,
            float dayDamageScale)
        {
            SkillCooldownTimer = skillCooldownTimer;
            LastAttackTime = lastAttackTime;
            LastRetreatHealTime = lastRetreatHealTime;
            IsEliteSurge = isEliteSurge;
            BossCoreDropCount = Math.Max(1, bossCoreDropCount);
            DayDamageScale = dayDamageScale;
        }

        public void InitializePoise(float maxPoise, float regenRate, float regenDelay, bool hasInnateSuperArmor)
        {
            Poise.Initialize(maxPoise, regenRate, regenDelay, hasInnateSuperArmor);
        }

        public static int CalculateArmorMitigatedDamage(int rawDamage, int armor)
        {
            if (rawDamage <= 0) return 0;
            int armorReduction = (int)MathF.Round(Math.Max(0, armor) * 0.25f);
            return Math.Max(1, rawDamage - armorReduction);
        }

        public EnemyDamageResult ApplyDamage(
            int rawDamage,
            float explicitPoiseDamage,
            float explicitImpulse,
            float hitDirectionMagnitude,
            bool isUnstaggerable,
            bool isPerformingSkill,
            bool isBurrowed,
            bool evictTokenOnStagger,
            bool isBoss)
        {
            if (IsDead || rawDamage <= 0)
            {
                return new EnemyDamageResult(0, CurrentHealth, MaxHealth, IsDead, StaggerTier.None, false, false, false, false, CurrentPhase);
            }

            if (rawDamage >= 9999)
            {
                CurrentHealth = 0;
                return new EnemyDamageResult(rawDamage, 0, MaxHealth, true, StaggerTier.None, false, isPerformingSkill, true, false, CurrentPhase);
            }

            int effectiveDmg = CalculateArmorMitigatedDamage(rawDamage, Armor);
            CurrentHealth = Math.Max(0, CurrentHealth - effectiveDmg);

            int previousPhase = CurrentPhase;
            if (isBoss && CurrentHealth > 0 && CurrentHealth <= (MaxHealth * 0.5f) && CurrentPhase < 2)
            {
                CurrentPhase = 2;
            }
            bool phaseChanged = CurrentPhase != previousPhase;

            float poiseDmg = explicitPoiseDamage >= 0f ? explicitPoiseDamage : MathF.Max(10f, rawDamage * 0.75f);
            float derivedImpulse = effectiveDmg >= 45 ? 2.1f : (effectiveDmg >= 30 ? 1.4f : 1.0f);
            float impulse = explicitImpulse >= 0f
                ? MathF.Max(explicitImpulse, derivedImpulse)
                : MathF.Max(hitDirectionMagnitude, derivedImpulse);

            StaggerTier staggerTier = Poise.ApplyPoiseDamage(poiseDmg, impulse, out bool poiseBroken);
            bool staggerTriggered = (poiseBroken || staggerTier != StaggerTier.None) && !isUnstaggerable;
            bool shouldEvictToken = staggerTriggered && evictTokenOnStagger;
            bool shouldInterruptSkill = staggerTriggered && staggerTier >= StaggerTier.HeavyStagger && isPerformingSkill && !isBurrowed;

            return new EnemyDamageResult(
                effectiveDmg,
                CurrentHealth,
                MaxHealth,
                CurrentHealth <= 0,
                staggerTier,
                poiseBroken,
                shouldInterruptSkill,
                shouldEvictToken,
                phaseChanged,
                CurrentPhase);
        }

        public int HealToTarget(int targetHealth)
        {
            if (IsDead) return 0;
            int clampedTarget = Math.Min(MaxHealth, targetHealth);
            if (clampedTarget <= CurrentHealth) return 0;
            int healed = clampedTarget - CurrentHealth;
            CurrentHealth = clampedTarget;
            return healed;
        }

        public bool TryApplyEliteSurge(bool isBoss)
        {
            if (isBoss || IsEliteSurge) return false;
            IsEliteSurge = true;
            MaxHealth = Math.Max(1, (int)MathF.Round(MaxHealth * 1.8f));
            CurrentHealth = MaxHealth;
            return true;
        }

        public EnemyDayScaleResult ApplyDayScaling(float healthMult, float armorMult, float damageMult, float goldMult)
        {
            int scaledHp = Math.Max(1, (int)MathF.Round(_baseMaxHealth * healthMult));
            int scaledArmor = Math.Max(0, (int)MathF.Round(_baseArmor * armorMult));
            int scaledContact = Math.Max(1, (int)MathF.Round(_baseContactDamage * damageMult));
            int scaledMinG = Math.Max(0, (int)MathF.Round(_baseMinGold * goldMult));
            int scaledMaxG = Math.Max(scaledMinG, (int)MathF.Round(_baseMaxGold * goldMult));

            MaxHealth = scaledHp;
            CurrentHealth = scaledHp;
            Armor = scaledArmor;
            OriginalArmor = scaledArmor;
            DayDamageScale = damageMult;

            return new EnemyDayScaleResult(scaledHp, scaledArmor, scaledContact, scaledMinG, scaledMaxG, damageMult);
        }

        public void TickTimers(float deltaTime)
        {
            if (deltaTime <= 0f) return;
            Poise.Tick(deltaTime);
            SkillCooldownTimer += deltaTime;
        }

        public bool IsSkillReady(float requiredCooldown) => SkillCooldownTimer >= requiredCooldown;

        public void ConsumeSkillCooldown() => SkillCooldownTimer = 0f;

        public void ClampSkillCooldownAfterAttack(float requiredCooldown, float margin = 1.2f)
        {
            float maxRemaining = MathF.Max(0f, requiredCooldown - margin);
            if (SkillCooldownTimer > maxRemaining)
            {
                SkillCooldownTimer = maxRemaining;
            }
        }

        public void StampAttackTime(float time) => LastAttackTime = time;
        public void StampRetreatHealTime(float time) => LastRetreatHealTime = time;

        public bool CanTriggerLowHealthRetreat(
            EnemyType enemyType,
            bool isRetreatingAndHealing,
            float currentTime,
            float retreatHealCooldown)
        {
            if (!EnemyArchetypeCatalog.GetSpec(enemyType).CanRetreatAndHeal || IsDead || isRetreatingAndHealing)
            {
                return false;
            }

            int threshold = (int)MathF.Round(MaxHealth * 0.25f);
            return CurrentHealth <= threshold && currentTime >= LastRetreatHealTime + retreatHealCooldown;
        }

        public EnemyDayScaleResult ResetForPool(
            EnemyType currentType,
            float maxPoise,
            float poiseRegenRate,
            float poiseRegenDelay,
            bool hasInnateSuperArmor)
        {
            IsEliteSurge = false;
            BossCoreDropCount = 1;
            CurrentPhase = 1;
            SkillCooldownTimer = 0f;
            LastAttackTime = 0f;
            LastRetreatHealTime = -99f;
            DayDamageScale = 1.0f;

            Poise.Initialize(maxPoise, poiseRegenRate, poiseRegenDelay, hasInnateSuperArmor);

            if (HasCapturedBaseFor(currentType))
            {
                MaxHealth = _baseMaxHealth;
                CurrentHealth = MaxHealth;
                Armor = _baseArmor;
                OriginalArmor = _baseArmor;
                return new EnemyDayScaleResult(_baseMaxHealth, _baseArmor, _baseContactDamage, _baseMinGold, _baseMaxGold, 1.0f);
            }

            Armor = OriginalArmor;
            CurrentHealth = MaxHealth;
            return new EnemyDayScaleResult(MaxHealth, Armor, _baseContactDamage, _baseMinGold, _baseMaxGold, 1.0f);
        }
    }
}
