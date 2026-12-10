using System;
using System.Collections.Generic;
using FarmBeware.Core.Runtime;
using FeaturesWorkbench.Core;
using UnityEngine;

namespace FarmBeware.Player.Core
{
    public readonly struct IncomingDamagePipelineInput
    {
        public readonly int RawAmount;
        public readonly bool TaroPathUnlocked;
        public readonly int TaroNodeLevel;
        public readonly SpecializationPath ActiveSpecialization;
        public readonly int SpecializationNodeLevel;
        public readonly bool IsRecentDodge;
        public readonly bool IsRecentDamageTaken;
        public readonly bool IsRecentHeavyAttack;
        public readonly float CombatModsMitigationRatio;
        public readonly float ArmorTotalMitigationRatio;

        public IncomingDamagePipelineInput(
            int rawAmount,
            bool taroPathUnlocked,
            int taroNodeLevel,
            SpecializationPath activeSpecialization,
            int specializationNodeLevel,
            bool isRecentDodge,
            bool isRecentDamageTaken,
            bool isRecentHeavyAttack,
            float combatModsMitigationRatio,
            float armorTotalMitigationRatio)
        {
            RawAmount = rawAmount;
            TaroPathUnlocked = taroPathUnlocked;
            TaroNodeLevel = taroNodeLevel;
            ActiveSpecialization = activeSpecialization;
            SpecializationNodeLevel = specializationNodeLevel;
            IsRecentDodge = isRecentDodge;
            IsRecentDamageTaken = isRecentDamageTaken;
            IsRecentHeavyAttack = isRecentHeavyAttack;
            CombatModsMitigationRatio = combatModsMitigationRatio;
            ArmorTotalMitigationRatio = armorTotalMitigationRatio;
        }
    }

    public readonly struct HealthMutationResult
    {
        public readonly int AppliedAmount;
        public readonly int NewHealth;
        public readonly int MaxHealth;
        public readonly bool TriggeredDeath;
        public readonly bool BecameLowHealth;
        public readonly bool IsHealthChanged;

        public HealthMutationResult(
            int appliedAmount,
            int newHealth,
            int maxHealth,
            bool triggeredDeath,
            bool becameLowHealth,
            bool isHealthChanged)
        {
            AppliedAmount = appliedAmount;
            NewHealth = newHealth;
            MaxHealth = maxHealth;
            TriggeredDeath = triggeredDeath;
            BecameLowHealth = becameLowHealth;
            IsHealthChanged = isHealthChanged;
        }
    }

    public readonly struct DecayTickResult
    {
        public readonly float NewHunger;
        public readonly float NewThirst;
        public readonly bool ShouldNotifyHunger;
        public readonly bool ShouldNotifyThirst;
        public readonly bool ShouldApplyEmptyPenalty;

        public DecayTickResult(
            float newHunger,
            float newThirst,
            bool shouldNotifyHunger,
            bool shouldNotifyThirst,
            bool shouldApplyEmptyPenalty)
        {
            NewHunger = newHunger;
            NewThirst = newThirst;
            ShouldNotifyHunger = shouldNotifyHunger;
            ShouldNotifyThirst = shouldNotifyThirst;
            ShouldApplyEmptyPenalty = shouldApplyEmptyPenalty;
        }
    }

    public struct RuntimeBuffEntry
    {
        public BuffSnapshotData Snapshot;
        public float TickTimer;

        public RuntimeBuffEntry(BuffSnapshotData snapshot, float tickTimer = 1f)
        {
            Snapshot = snapshot;
            TickTimer = tickTimer;
        }
    }

    /// <summary>
    /// Pure C# Zero-GC domain model for player vitals (HP, stamina, hunger/thirst decay, armor DR/EHP,
    /// damage mitigation pipeline, and runtime buff ticking/snapshot lifecycle).
    /// </summary>
    public sealed class PlayerVitalsModel
    {
        public const float WellRestedStaminaRegenBonus = 0.10f;
        public const float MaxDamageReductionRatio = EquipmentUpgradeEvaluator.MaxCombinedMitigationRatio;

        public int BaseMaxHealth { get; private set; }
        public int MaxHealth { get; private set; }
        public int CurrentHealth { get; private set; }

        public float BaseMaxStamina { get; private set; }
        public float MaxStamina { get; private set; }
        public float CurrentStamina { get; private set; }
        public float BaseStaminaRegenRate { get; private set; }
        public float StaminaRegenRate { get; private set; }

        public float MaxHunger { get; private set; }
        public float CurrentHunger { get; private set; }
        public float MaxThirst { get; private set; }
        public float CurrentThirst { get; private set; }

        public float LastStaminaUseTime { get; private set; }
        public float NextEmptyDamageTime { get; private set; }
        public bool IsDeadHandled { get; private set; }

        private float _lastNotifiedHunger = -999f;
        private float _lastNotifiedThirst = -999f;
        private float _lastBuffHealthModPercent;
        private int _appliedArmorBonusHealth;
        private bool _isWellRestedActive;

        private readonly List<RuntimeBuffEntry> _activeBuffs = new List<RuntimeBuffEntry>(8);

        public IReadOnlyList<RuntimeBuffEntry> ActiveBuffs => _activeBuffs;
        public int ActiveBuffCount => _activeBuffs.Count;

        public bool IsExhausted => CurrentStamina <= 0.1f;
        public bool IsStarving => CurrentHunger <= 0.01f;
        public bool IsDehydrated => CurrentThirst <= 0.01f;
        public bool IsLowHealth => CurrentHealth > 0 && CurrentHealth <= (MaxHealth * 0.25f);

        public PlayerVitalsModel(
            int maxHealth = 100,
            float maxStamina = 120f,
            float staminaRegenRate = 20f,
            float maxHunger = 100f,
            float maxThirst = 100f)
        {
            InitializeBases(maxHealth, maxStamina, staminaRegenRate, maxHunger, maxThirst);
            CurrentHealth = MaxHealth;
            CurrentStamina = MaxStamina;
            CurrentHunger = MaxHunger;
            CurrentThirst = MaxThirst;
        }

        public void InitializeBases(
            int maxHealth,
            float maxStamina,
            float staminaRegenRate,
            float maxHunger,
            float maxThirst)
        {
            BaseMaxHealth = Math.Max(1, maxHealth);
            MaxHealth = BaseMaxHealth;
            BaseMaxStamina = MathF.Max(1f, maxStamina);
            MaxStamina = BaseMaxStamina;
            BaseStaminaRegenRate = MathF.Max(0f, staminaRegenRate);
            StaminaRegenRate = BaseStaminaRegenRate;
            MaxHunger = MathF.Max(1f, maxHunger);
            MaxThirst = MathF.Max(1f, maxThirst);
        }

        /// <summary>
        /// Synchronizes public MonoBehaviour fields (including externally mutated test fields) into the pure model.
        /// </summary>
        public void SyncFromAdapterState(
            int maxHealth,
            int currentHealth,
            float maxStamina,
            float currentStamina,
            float staminaRegenRate,
            float maxHunger,
            float currentHunger,
            float maxThirst,
            float currentThirst,
            float lastStaminaUseTime,
            float nextEmptyDamageTime,
            bool isDeadHandled,
            float lastNotifiedHunger,
            float lastNotifiedThirst,
            int appliedArmorBonusHealth,
            float lastBuffHealthModPercent,
            bool isWellRestedActive)
        {
            if (BaseMaxHealth <= 0) BaseMaxHealth = Math.Max(1, maxHealth);
            if (BaseMaxStamina <= 0f) BaseMaxStamina = MathF.Max(1f, maxStamina);
            if (BaseStaminaRegenRate <= 0f) BaseStaminaRegenRate = MathF.Max(0f, staminaRegenRate);

            MaxHealth = Math.Max(1, maxHealth);
            CurrentHealth = Math.Clamp(currentHealth, 0, MaxHealth);
            MaxStamina = MathF.Max(1f, maxStamina);
            CurrentStamina = Math.Clamp(currentStamina, 0f, MaxStamina);
            StaminaRegenRate = MathF.Max(0f, staminaRegenRate);
            MaxHunger = MathF.Max(1f, maxHunger);
            CurrentHunger = Math.Clamp(currentHunger, 0f, MaxHunger);
            MaxThirst = MathF.Max(1f, maxThirst);
            CurrentThirst = Math.Clamp(currentThirst, 0f, MaxThirst);
            LastStaminaUseTime = lastStaminaUseTime;
            NextEmptyDamageTime = nextEmptyDamageTime;
            IsDeadHandled = isDeadHandled;
            _lastNotifiedHunger = lastNotifiedHunger;
            _lastNotifiedThirst = lastNotifiedThirst;
            _appliedArmorBonusHealth = appliedArmorBonusHealth;
            _lastBuffHealthModPercent = lastBuffHealthModPercent;
            _isWellRestedActive = isWellRestedActive;
        }

        public static bool IsHurtFlashEligibleRenderer(Renderer renderer)
        {
            return renderer != null && !(renderer is ParticleSystemRenderer) && !(renderer is LineRenderer);
        }

        public static float ClampDamageReduction(float ratio)
        {
            return Math.Clamp(ratio, 0f, MaxDamageReductionRatio);
        }

        public static float CalculateEffectiveHP(int totalMaxHp, float combinedMitigationRatio)
        {
            return EquipmentUpgradeEvaluator.CalculateEffectiveHP(totalMaxHp, combinedMitigationRatio);
        }

        /// <summary>
        /// Evaluates Stage 2 (Pre-DR Taro flat armor + additive combat/spec mitigation)
        /// and Stage 3 (combined gear defense + workbench armor plating DR), preserving minimum 1 DMG.
        /// </summary>
        public static int EvaluateMitigatedIncomingDamage(in IncomingDamagePipelineInput input)
        {
            if (input.RawAmount <= 0) return 0;

            int amount = input.RawAmount;

            if (input.TaroPathUnlocked)
            {
                int taroFlatArmor = EquipmentUpgradeEvaluator.EvaluateTaroPreDrFlatArmor(input.TaroNodeLevel);
                amount = EquipmentUpgradeEvaluator.CalculatePreDrDamage(amount, taroFlatArmor);
            }

            float specDamageReduction = 0f;
            float modMitigation = input.CombatModsMitigationRatio;
            if (input.SpecializationNodeLevel > 0 || input.ActiveSpecialization != SpecializationPath.None)
            {
                SpecializationCombatModifiers specMods = EquipmentUpgradeEvaluator.EvaluateSpecializationCombatModifiers(
                    input.ActiveSpecialization,
                    input.SpecializationNodeLevel,
                    isRecentDodge: input.IsRecentDodge,
                    isRecentDamageTaken: input.IsRecentDamageTaken,
                    isRecentHeavyAttack: input.IsRecentHeavyAttack);
                specDamageReduction = specMods.DamageReductionBonus;
            }

            if (input.TaroPathUnlocked)
            {
                modMitigation = MathF.Max(0f, modMitigation - 0.10f);
            }

            float totalModMitigation = ClampDamageReduction(modMitigation + specDamageReduction);
            if (totalModMitigation > 0f)
            {
                amount = Math.Max(1, (int)MathF.Round(amount * (1f - totalModMitigation)));
            }

            if (input.ArmorTotalMitigationRatio > 0f)
            {
                amount = EquipmentUpgradeEvaluator.CalculateMitigatedDamage(amount, input.ArmorTotalMitigationRatio);
            }

            return Math.Max(1, amount);
        }

        public HealthMutationResult ApplyMitigatedDamage(int mitigatedDamage, bool isGodMode)
        {
            if (isGodMode || mitigatedDamage <= 0 || CurrentHealth <= 0 || IsDeadHandled)
            {
                return new HealthMutationResult(0, CurrentHealth, MaxHealth, false, IsLowHealth, false);
            }

            int previous = CurrentHealth;
            CurrentHealth = Math.Clamp(CurrentHealth - mitigatedDamage, 0, MaxHealth);
            bool triggeredDeath = CurrentHealth <= 0 && !IsDeadHandled;
            if (triggeredDeath)
            {
                IsDeadHandled = true;
            }

            return new HealthMutationResult(
                mitigatedDamage,
                CurrentHealth,
                MaxHealth,
                triggeredDeath,
                IsLowHealth,
                CurrentHealth != previous);
        }

        public HealthMutationResult Heal(int amount)
        {
            if (amount <= 0)
            {
                return new HealthMutationResult(0, CurrentHealth, MaxHealth, false, IsLowHealth, false);
            }

            int previous = CurrentHealth;
            CurrentHealth = Math.Clamp(CurrentHealth + amount, 0, MaxHealth);
            if (CurrentHealth > 0)
            {
                IsDeadHandled = false;
            }

            int actualHealed = CurrentHealth - previous;
            return new HealthMutationResult(actualHealed, CurrentHealth, MaxHealth, false, IsLowHealth, actualHealed > 0);
        }

        public void RecalculateArmorDerivedHealth(
            int armorBonusHp,
            float specHpRatio,
            bool adjustCurrentHealth,
            out int armorBonusDelta,
            out bool healthChanged)
        {
            if (BaseMaxHealth <= 0) BaseMaxHealth = Math.Max(1, MaxHealth);

            armorBonusDelta = armorBonusHp - _appliedArmorBonusHealth;
            _appliedArmorBonusHealth = armorBonusHp;

            int newMaxHealth = EquipmentUpgradeEvaluator.CalculateNormalizedMaxHealth(
                BaseMaxHealth,
                armorBonusHp,
                _lastBuffHealthModPercent + specHpRatio);

            healthChanged = newMaxHealth != MaxHealth || armorBonusDelta != 0;
            if (healthChanged)
            {
                MaxHealth = newMaxHealth;
                if (adjustCurrentHealth && armorBonusDelta > 0 && CurrentHealth > 0)
                {
                    CurrentHealth = Math.Clamp(CurrentHealth + armorBonusDelta, 0, MaxHealth);
                }
                else
                {
                    CurrentHealth = Math.Clamp(CurrentHealth, 0, MaxHealth);
                }
            }
        }

        public void ApplyBuffModifiers(
            int armorBonusHp,
            float specHpRatio,
            float healthModPercent,
            float staminaModPercent,
            float staminaRegenModPercent,
            bool isWellRestedActive,
            out bool healthChanged,
            out bool staminaChanged)
        {
            if (BaseMaxHealth <= 0) BaseMaxHealth = Math.Max(1, MaxHealth);
            if (BaseMaxStamina <= 0f) BaseMaxStamina = MathF.Max(1f, MaxStamina);
            if (BaseStaminaRegenRate <= 0f) BaseStaminaRegenRate = MathF.Max(0f, StaminaRegenRate);

            _lastBuffHealthModPercent = healthModPercent;
            _appliedArmorBonusHealth = armorBonusHp;
            _isWellRestedActive = isWellRestedActive;

            int newMaxHealth = EquipmentUpgradeEvaluator.CalculateNormalizedMaxHealth(
                BaseMaxHealth,
                armorBonusHp,
                healthModPercent + specHpRatio);
            float newMaxStamina = MathF.Max(1f, BaseMaxStamina * (1f + staminaModPercent));
            float wellRestedBonus = _isWellRestedActive ? WellRestedStaminaRegenBonus : 0f;
            StaminaRegenRate = BaseStaminaRegenRate * (1f + staminaRegenModPercent + wellRestedBonus);

            healthChanged = newMaxHealth != MaxHealth;
            if (healthChanged)
            {
                MaxHealth = newMaxHealth;
                CurrentHealth = Math.Clamp(CurrentHealth, 0, MaxHealth);
            }

            staminaChanged = MathF.Abs(newMaxStamina - MaxStamina) > 0.01f;
            if (staminaChanged)
            {
                MaxStamina = newMaxStamina;
                CurrentStamina = Math.Clamp(CurrentStamina, 0f, MaxStamina);
            }
        }

        public bool TryUseStamina(float amount, float currentTime, bool isGodMode, out float newStamina, out bool changed)
        {
            if (isGodMode)
            {
                CurrentStamina = MaxStamina;
                newStamina = CurrentStamina;
                changed = true;
                return true;
            }

            if (CurrentStamina > 0f)
            {
                float safeAmount = MathF.Max(0f, amount);
                CurrentStamina = Math.Clamp(CurrentStamina - safeAmount, 0f, MaxStamina);
                LastStaminaUseTime = currentTime;
                newStamina = CurrentStamina;
                changed = true;
                return CurrentStamina > 0f;
            }

            newStamina = CurrentStamina;
            changed = false;
            return false;
        }

        public bool TryRegenStamina(float amount, out float newStamina)
        {
            if (amount <= 0f)
            {
                newStamina = CurrentStamina;
                return false;
            }

            float prev = CurrentStamina;
            CurrentStamina = Math.Clamp(CurrentStamina + amount, 0f, MaxStamina);
            newStamina = CurrentStamina;
            return true;
        }

        public bool TickStaminaRegen(float deltaTime, float currentTime, float regenDelay, out float newStamina)
        {
            if (deltaTime > 0f && currentTime >= LastStaminaUseTime + regenDelay && CurrentStamina < MaxStamina)
            {
                return TryRegenStamina(StaminaRegenRate * deltaTime, out newStamina);
            }

            newStamina = CurrentStamina;
            return false;
        }

        public DecayTickResult TickSurvivalDecay(
            float deltaTime,
            float hungerDrainRate,
            float thirstDrainRate,
            bool isGodMode)
        {
            if (isGodMode)
            {
                CurrentHunger = MaxHunger;
                CurrentThirst = MaxThirst;
                return new DecayTickResult(CurrentHunger, CurrentThirst, false, false, false);
            }

            bool notifyHunger = false;
            if (deltaTime > 0f && CurrentHunger > 0f)
            {
                CurrentHunger = Math.Clamp(CurrentHunger - hungerDrainRate * deltaTime, 0f, MaxHunger);
                if (MathF.Abs(CurrentHunger - _lastNotifiedHunger) >= 0.2f || CurrentHunger <= 0f)
                {
                    _lastNotifiedHunger = CurrentHunger;
                    notifyHunger = true;
                }
            }

            bool notifyThirst = false;
            if (deltaTime > 0f && CurrentThirst > 0f)
            {
                CurrentThirst = Math.Clamp(CurrentThirst - thirstDrainRate * deltaTime, 0f, MaxThirst);
                if (MathF.Abs(CurrentThirst - _lastNotifiedThirst) >= 0.2f || CurrentThirst <= 0f)
                {
                    _lastNotifiedThirst = CurrentThirst;
                    notifyThirst = true;
                }
            }

            return new DecayTickResult(CurrentHunger, CurrentThirst, notifyHunger, notifyThirst, IsStarving || IsDehydrated);
        }

        public bool TryConsumeEmptyPenaltyInterval(bool takeDamageWhenEmpty, float currentTime, float damageInterval)
        {
            if (!takeDamageWhenEmpty || (!IsStarving && !IsDehydrated))
            {
                return false;
            }

            if (currentTime < NextEmptyDamageTime)
            {
                return false;
            }

            NextEmptyDamageTime = currentTime + damageInterval;
            return true;
        }

        public float Eat(float amount)
        {
            CurrentHunger = Math.Clamp(CurrentHunger + MathF.Max(0f, amount), 0f, MaxHunger);
            return CurrentHunger;
        }

        public float Drink(float amount)
        {
            CurrentThirst = Math.Clamp(CurrentThirst + MathF.Max(0f, amount), 0f, MaxThirst);
            return CurrentThirst;
        }

        public void RestoreVitals(int hp, float stamina, float hunger, float thirst)
        {
            CurrentHealth = Math.Clamp(hp, 1, MaxHealth);
            if (CurrentHealth > 0)
            {
                IsDeadHandled = false;
            }

            CurrentStamina = Math.Clamp(stamina, 0f, MaxStamina);
            CurrentHunger = Math.Clamp(hunger, 0f, MaxHunger);
            CurrentThirst = Math.Clamp(thirst, 0f, MaxThirst);
            _lastNotifiedHunger = CurrentHunger;
            _lastNotifiedThirst = CurrentThirst;
        }

        public float GetLastNotifiedHunger() => _lastNotifiedHunger;
        public float GetLastNotifiedThirst() => _lastNotifiedThirst;
        public float GetLastBuffHealthModPercent() => _lastBuffHealthModPercent;
        public int GetAppliedArmorBonusHealth() => _appliedArmorBonusHealth;

        /// <summary>
        /// Applies or refreshes a buff entry in the Zero-GC internal list without allocating per tick.
        /// </summary>
        public void ApplyOrRefreshBuff(in BuffSnapshotData buff, bool replaceSameType = true)
        {
            if (buff.RemainingDuration <= 0f) return;

            if (replaceSameType)
            {
                for (int i = 0; i < _activeBuffs.Count; i++)
                {
                    if (_activeBuffs[i].Snapshot.BuffType == buff.BuffType)
                    {
                        _activeBuffs[i] = new RuntimeBuffEntry(buff, 1f);
                        return;
                    }
                }
            }

            _activeBuffs.Add(new RuntimeBuffEntry(buff, 1f));
        }

        /// <summary>
        /// Advances all active buff durations in reverse order (Zero-GC) and accumulates periodic healing ticks.
        /// </summary>
        public void TickActiveBuffs(float deltaSeconds, float timeMultiplier, out int periodicHealAmount, out bool anyExpired)
        {
            periodicHealAmount = 0;
            anyExpired = false;
            if (deltaSeconds <= 0f || _activeBuffs.Count == 0) return;

            float dt = deltaSeconds * MathF.Max(0f, timeMultiplier);
            for (int i = _activeBuffs.Count - 1; i >= 0; i--)
            {
                RuntimeBuffEntry entry = _activeBuffs[i];
                float remaining = entry.Snapshot.RemainingDuration - dt;
                float tickTimer = entry.TickTimer;

                if (entry.Snapshot.BuffType == (int)BuffType.HealthRegenTick)
                {
                    tickTimer -= dt;
                    while (tickTimer <= 0f)
                    {
                        tickTimer += 1f;
                        int healPerTick = (int)MathF.Round(entry.Snapshot.Value);
                        if (healPerTick > 0)
                        {
                            periodicHealAmount += healPerTick;
                        }
                    }
                }

                if (remaining <= 0f)
                {
                    _activeBuffs.RemoveAt(i);
                    anyExpired = true;
                }
                else
                {
                    BuffSnapshotData updated = new BuffSnapshotData(
                        entry.Snapshot.BuffName,
                        entry.Snapshot.BuffType,
                        entry.Snapshot.Value,
                        entry.Snapshot.Duration,
                        remaining,
                        entry.Snapshot.Description);
                    _activeBuffs[i] = new RuntimeBuffEntry(updated, tickTimer);
                }
            }
        }

        public float GetTotalBuffModifier(BuffType type)
        {
            int targetId = (int)type;
            float sum = 0f;
            for (int i = 0; i < _activeBuffs.Count; i++)
            {
                if (_activeBuffs[i].Snapshot.BuffType == targetId)
                {
                    sum += _activeBuffs[i].Snapshot.Value;
                }
            }

            return sum;
        }

        public void ClearAllBuffs()
        {
            _activeBuffs.Clear();
        }

        public void ExportBuffSnapshots(List<BuffSnapshotData> output)
        {
            if (output == null) return;
            output.Clear();

            for (int i = 0; i < _activeBuffs.Count; i++)
            {
                BuffSnapshotData snap = _activeBuffs[i].Snapshot;
                if (snap.RemainingDuration <= 0f) continue;
                output.Add(snap);
            }
        }

        public void RestoreBuffSnapshots(IReadOnlyList<BuffSnapshotData> snapshots)
        {
            _activeBuffs.Clear();
            if (snapshots == null) return;

            for (int i = 0; i < snapshots.Count; i++)
            {
                BuffSnapshotData snap = snapshots[i];
                if (snap.RemainingDuration <= 0f) continue;
                _activeBuffs.Add(new RuntimeBuffEntry(snap, 1f));
            }
        }
    }
}
