using System;

namespace FeaturesWorkbench.Core
{
    public enum SpecializationPath
    {
        None = 0,
        SweetPotato = 1,
        Taro = 2,
        Corn = 3
    }

    public readonly struct SpecializationNodeInfo
    {
        public readonly int Level;
        public readonly string Title;
        public readonly string Description;
        public readonly string EffectSummary;
        public readonly int GoldCost;
        public readonly string RequiredMaterialId;
        public readonly int RequiredMaterialCount;
        public readonly int RequiredBossKills;
        public readonly bool IsUltimate;

        public SpecializationNodeInfo(
            int level,
            string title,
            string description,
            string effectSummary,
            int goldCost,
            string requiredMaterialId,
            int requiredMaterialCount,
            int requiredBossKills,
            bool isUltimate)
        {
            Level = level;
            Title = title;
            Description = description;
            EffectSummary = effectSummary;
            GoldCost = goldCost;
            RequiredMaterialId = requiredMaterialId;
            RequiredMaterialCount = requiredMaterialCount;
            RequiredBossKills = requiredBossKills;
            IsUltimate = isUltimate;
        }
    }

    public readonly struct SetBonusState
    {
        public readonly int EquippedPieceCount;
        public readonly float AttackSpeedBonus;
        public readonly float DodgeDamageBonus;
        public readonly bool HasShadowDashReset;

        public SetBonusState(int count, float atkSpd, float dodgeDmg, bool shadowDashReset)
        {
            EquippedPieceCount = count;
            AttackSpeedBonus = atkSpd;
            DodgeDamageBonus = dodgeDmg;
            HasShadowDashReset = shadowDashReset;
        }
    }

    public readonly struct TaroSetBonusState
    {
        public readonly int EquippedPieceCount;
        public readonly float PoiseDamageBonus;
        public readonly float KnockbackResistanceBonus;
        public readonly float HeavyDamageBonus;
        public readonly bool HasHeavyStartupSuperArmor;
        public readonly bool HasRootCounterShockwave;

        public TaroSetBonusState(
            int equippedPieceCount,
            float poiseDamageBonus,
            float knockbackResistanceBonus,
            float heavyDamageBonus,
            bool hasHeavyStartupSuperArmor,
            bool hasRootCounterShockwave)
        {
            EquippedPieceCount = equippedPieceCount;
            PoiseDamageBonus = poiseDamageBonus;
            KnockbackResistanceBonus = knockbackResistanceBonus;
            HeavyDamageBonus = heavyDamageBonus;
            HasHeavyStartupSuperArmor = hasHeavyStartupSuperArmor;
            HasRootCounterShockwave = hasRootCounterShockwave;
        }
    }

    public readonly struct CornSetBonusState
    {
        public readonly int EquippedPieceCount;
        public readonly float ProjectileSpeedBonus;
        public readonly float RangedRangeBonus;
        public readonly float CritDamageBonus;
        public readonly int HeavyVolleyExtraPierce;
        public readonly bool HasGoldenRicochet;

        public CornSetBonusState(
            int equippedPieceCount,
            float projectileSpeedBonus,
            float rangedRangeBonus,
            float critDamageBonus,
            int heavyVolleyExtraPierce,
            bool hasGoldenRicochet)
        {
            EquippedPieceCount = equippedPieceCount;
            ProjectileSpeedBonus = projectileSpeedBonus;
            RangedRangeBonus = rangedRangeBonus;
            CritDamageBonus = critDamageBonus;
            HeavyVolleyExtraPierce = heavyVolleyExtraPierce;
            HasGoldenRicochet = hasGoldenRicochet;
        }
    }

    /// <summary>
    /// Immutable value-type snapshot of aggregated armor gear bonuses, plating mitigation,
    /// set bonuses across all 3 combat sets, and effective defensive totals (Zero-GC).
    /// </summary>
    public readonly struct ArmorStatSnapshot
    {
        public readonly int EquippedArmorPieceCount;
        public readonly int BonusHealth;
        public readonly int BonusDefense;
        public readonly float GearDefenseMitigationRatio;
        public readonly float PlatingMitigationRatio;
        public readonly float TotalMitigationRatio;
        public readonly float BonusMoveSpeed;
        public readonly float GearAttackSpeed;
        public readonly float SetAttackSpeed;
        public readonly float TotalAttackSpeed;
        public readonly float BonusCriticalChance;
        public readonly float BonusCritDamage;
        public readonly float BonusPoiseDamage;
        public readonly float BonusHeavyDamage;
        public readonly float BonusKnockbackResistance;
        public readonly float BonusHealingReceived;
        public readonly float BonusDodgeStaminaReduction;
        public readonly SetBonusState SetBonus;
        public readonly TaroSetBonusState TaroSetBonus;
        public readonly CornSetBonusState CornSetBonus;

        public ArmorStatSnapshot(
            int equippedArmorPieceCount,
            int bonusHealth,
            int bonusDefense,
            float gearDefenseMitigationRatio,
            float platingMitigationRatio,
            float totalMitigationRatio,
            float bonusMoveSpeed,
            float gearAttackSpeed,
            float setAttackSpeed,
            float totalAttackSpeed,
            float bonusCriticalChance,
            SetBonusState setBonus)
            : this(
                equippedArmorPieceCount,
                bonusHealth,
                bonusDefense,
                gearDefenseMitigationRatio,
                platingMitigationRatio,
                totalMitigationRatio,
                bonusMoveSpeed,
                gearAttackSpeed,
                setAttackSpeed,
                totalAttackSpeed,
                bonusCriticalChance,
                0f,
                0f,
                0f,
                0f,
                0f,
                0f,
                setBonus,
                default,
                default)
        {
        }

        public ArmorStatSnapshot(
            int equippedArmorPieceCount,
            int bonusHealth,
            int bonusDefense,
            float gearDefenseMitigationRatio,
            float platingMitigationRatio,
            float totalMitigationRatio,
            float bonusMoveSpeed,
            float gearAttackSpeed,
            float setAttackSpeed,
            float totalAttackSpeed,
            float bonusCriticalChance,
            float bonusCritDamage,
            float bonusPoiseDamage,
            float bonusHeavyDamage,
            float bonusKnockbackResistance,
            float bonusHealingReceived,
            float bonusDodgeStaminaReduction,
            SetBonusState setBonus,
            TaroSetBonusState taroSetBonus,
            CornSetBonusState cornSetBonus)
        {
            EquippedArmorPieceCount = equippedArmorPieceCount;
            BonusHealth = bonusHealth;
            BonusDefense = bonusDefense;
            GearDefenseMitigationRatio = gearDefenseMitigationRatio;
            PlatingMitigationRatio = platingMitigationRatio;
            TotalMitigationRatio = totalMitigationRatio;
            BonusMoveSpeed = bonusMoveSpeed;
            GearAttackSpeed = gearAttackSpeed;
            SetAttackSpeed = setAttackSpeed;
            TotalAttackSpeed = totalAttackSpeed;
            BonusCriticalChance = bonusCriticalChance;
            BonusCritDamage = bonusCritDamage;
            BonusPoiseDamage = bonusPoiseDamage;
            BonusHeavyDamage = bonusHeavyDamage;
            BonusKnockbackResistance = bonusKnockbackResistance;
            BonusHealingReceived = bonusHealingReceived;
            BonusDodgeStaminaReduction = bonusDodgeStaminaReduction;
            SetBonus = setBonus;
            TaroSetBonus = taroSetBonus;
            CornSetBonus = cornSetBonus;
        }
    }

    public readonly struct SpecializationCombatModifiers
    {
        public readonly float AttackSpeedBonus;
        public readonly float MoveSpeedBonus;
        public readonly float DashAttackMultiplier;
        public readonly float HeavyAttackMultiplier;
        public readonly float HeavyKnockbackMultiplier;
        public readonly float DamageReductionBonus;
        public readonly float MaxHealthBonusRatio;
        public readonly bool HasHeavyShockwave;
        public readonly float ShockwaveDamageRatio;
        public readonly float ShockwaveRadius;

        public SpecializationCombatModifiers(
            float attackSpeedBonus,
            float moveSpeedBonus,
            float dashAttackMultiplier,
            float heavyAttackMultiplier,
            float heavyKnockbackMultiplier,
            float damageReductionBonus,
            float maxHealthBonusRatio,
            bool hasHeavyShockwave,
            float shockwaveDamageRatio,
            float shockwaveRadius)
        {
            AttackSpeedBonus = attackSpeedBonus;
            MoveSpeedBonus = moveSpeedBonus;
            DashAttackMultiplier = dashAttackMultiplier;
            HeavyAttackMultiplier = heavyAttackMultiplier;
            HeavyKnockbackMultiplier = heavyKnockbackMultiplier;
            DamageReductionBonus = damageReductionBonus;
            MaxHealthBonusRatio = maxHealthBonusRatio;
            HasHeavyShockwave = hasHeavyShockwave;
            ShockwaveDamageRatio = shockwaveDamageRatio;
            ShockwaveRadius = shockwaveRadius;
        }

        public static SpecializationCombatModifiers Default => new SpecializationCombatModifiers(
            attackSpeedBonus: 0f,
            moveSpeedBonus: 0f,
            dashAttackMultiplier: 1f,
            heavyAttackMultiplier: 1f,
            heavyKnockbackMultiplier: 1f,
            damageReductionBonus: 0f,
            maxHealthBonusRatio: 0f,
            hasHeavyShockwave: false,
            shockwaveDamageRatio: 0f,
            shockwaveRadius: 0f);
    }

    /// <summary>
    /// Pure C# POCO class governing equipment upgrade formulas, specialization progression trees,
    /// costs, and set bonus calculations with zero heap allocation in loops (Zero-GC).
    /// </summary>
    public static class EquipmentUpgradeEvaluator
    {
        public const int MaxWeaponLevel = 10;
        public const int MaxArmorLevel = 10;
        public const int MaxSpecializationNodeLevel = 6; // 1 to 5 + 6 (Ultimate)
        public const float ShadowDashResetICD = 5.0f; // 5.0s internal cooldown on Shadow Dash reset on kill
        public const float DefenseMitigationScale = 40f;
        public const float MaxCombinedMitigationRatio = 0.75f;

        /// <summary>
        /// Evaluates per-level active combat modifiers for Sweet Potato and Taro specialization nodes (Lv.1–6).
        /// </summary>
        public static SpecializationCombatModifiers EvaluateSpecializationCombatModifiers(
            SpecializationPath path,
            int nodeLevel,
            bool isConsecutiveHit = false,
            bool isRecentDodge = false,
            bool isRecentDamageTaken = false,
            bool isRecentHeavyAttack = false)
        {
            if (nodeLevel <= 0 || path == SpecializationPath.None)
            {
                return SpecializationCombatModifiers.Default;
            }

            float atkSpd = 0f;
            float moveSpd = 0f;
            float dashMult = 1f;
            float heavyMult = 1f;
            float heavyKb = 1f;
            float dmgRed = 0f;
            float maxHpRatio = 0f;
            bool shockwave = false;
            float shockwaveRatio = 0f;
            float shockwaveRad = 0f;

            if (path == SpecializationPath.SweetPotato)
            {
                // Lv.1 Quick Roots: +10% Attack Speed
                if (nodeLevel >= 1) atkSpd += 0.10f;
                // Lv.2 Swift Movement: +10% Movement Speed
                if (nodeLevel >= 2) moveSpd += 0.10f;
                // Lv.3 Dash Strike: Dash attacks deal 125% weapon damage (upgraded to 150% at Ultimate)
                if (nodeLevel >= 3) dashMult = 1.25f;
                // Lv.4 Root Frenzy: Consecutive attacks increase attack speed (+15%)
                if (nodeLevel >= 4 && isConsecutiveHit) atkSpd += 0.15f;
                // Lv.5 Burrow Instinct: Successful dodges grant temporary damage reduction (+20%)
                if (nodeLevel >= 5 && isRecentDodge) dmgRed += 0.20f;
                // Lv.6 Ultimate (Underground Predator): 150% dash dmg + 3s +20% Atk Spd after dodge
                if (nodeLevel >= 6)
                {
                    dashMult = 1.50f;
                    if (isRecentDodge) atkSpd += 0.20f;
                }
            }
            else if (path == SpecializationPath.Taro)
            {
                // Lv.1 Heavy Roots: +10% Heavy Attack Damage
                if (nodeLevel >= 1) heavyMult = 1.10f;
                // Lv.2 Thick Skin: +10% Defense (damage reduction)
                if (nodeLevel >= 2) dmgRed += 0.10f;
                // Lv.3 Ground Breaker: Heavy attacks push enemies backward (1.5x knockback)
                if (nodeLevel >= 3) heavyKb = 1.50f;
                // Lv.4 Iron Taro: +15% Max HP
                if (nodeLevel >= 4) maxHpRatio += 0.15f;
                // Lv.5 Unbreakable Root: Taking damage briefly reduces incoming damage (+15%)
                if (nodeLevel >= 5 && isRecentDamageTaken) dmgRed += 0.15f;
                // Lv.6 Ultimate (Ancient Guardian): 150% heavy dmg + shockwave + 20% less dmg for 3s after heavy
                if (nodeLevel >= 6)
                {
                    heavyMult = 1.50f;
                    shockwave = true;
                    shockwaveRatio = 0.35f;
                    shockwaveRad = 3.5f;
                    if (isRecentHeavyAttack) dmgRed += 0.20f;
                }
            }

            return new SpecializationCombatModifiers(
                atkSpd,
                moveSpd,
                dashMult,
                heavyMult,
                heavyKb,
                Math.Clamp(dmgRed, 0f, 0.75f),
                maxHpRatio,
                shockwave,
                shockwaveRatio,
                shockwaveRad);
        }

        public static bool CanTriggerShadowDashReset(float lastTriggerTime, float currentTime, float icd = ShadowDashResetICD)
        {
            return (currentTime - lastTriggerTime) >= icd;
        }

        // Material IDs matching ItemDatabase / Monster drops
        public const string MatCyclopsEye = "mat_cyclops_eye";
        public const string MatColossusCore = "mat_colossus_core";
        public const string MatCobCore = "mat_cob_core";
        public const string MatMutatedRoot = "mat_mutated_root";
        public const string MatHardenedRoot = "mat_hardened_root";
        public const string MatKernelShrapnel = "mat_kernel_shrapnel";

        // Weapon Damage Progression Bonus: Base(0%), +15%, +30%, +45%, +60%, +75%, +90%, +105%, +120%, +150%
        private static readonly float[] WeaponDamageMultipliers =
        {
            1.00f, 1.15f, 1.30f, 1.45f, 1.60f, 1.75f, 1.90f, 2.05f, 2.20f, 2.50f
        };

        // Weapon Upgrade Gold Costs (Lv 1->2 up to Lv 9->10)
        private static readonly int[] WeaponUpgradeCosts =
        {
            300, 600, 1200, 2200, 4000, 7000, 11000, 16000, 22000
        };

        // V0.4 Armor Mitigation Progression: Lv 1(0%), Lv 2(2%), Lv 3(4%), Lv 4(6%), Lv 5(9%), Lv 6(12%), Lv 7(16%), Lv 8(21%), Lv 9(26%), Lv 10(32%)
        private static readonly float[] ArmorMitigationRatios =
        {
            0.00f, 0.02f, 0.04f, 0.06f, 0.09f, 0.12f, 0.16f, 0.21f, 0.26f, 0.32f
        };

        // V0.4 Smooth Progressive Armor Upgrade Gold Costs (Total: 128,300 G)
        private static readonly int[] ArmorUpgradeCosts =
        {
            400, 900, 1800, 3200, 6000, 12000, 22000, 34000, 48000
        };

        public const float TaroPreDrMinimumRawRatio = 0.35f;

        // V0.4 Kitchen Sink Lv 1->4, Kitchen Stove Lv 1->3, Water Bottle Lv 1->4, Plant Waterer Lv 1->3
        public const int MaxKitchenSinkLevel = FarmBeware.Core.Runtime.HomesteadLogisticsEvaluator.MaxKitchenSinkLevel;
        public const int MaxKitchenStoveLevel = FarmBeware.Core.Runtime.HomesteadLogisticsEvaluator.MaxKitchenStoveLevel;
        public const int MaxWaterBottleLevel = FarmBeware.Core.Runtime.HomesteadLogisticsEvaluator.MaxWaterBottleLevel;
        public const int MaxPlantWatererLevel = FarmBeware.Core.Runtime.HomesteadLogisticsEvaluator.MaxPlantWatererLevel;
        public const int MaxHoeLevel = FarmBeware.Core.Runtime.HomesteadLogisticsEvaluator.MaxHoeLevel;

        public static int CalculateWeaponDamage(int baseDamage, int level)
        {
            int clampedLevel = Math.Clamp(level, 1, MaxWeaponLevel);
            float multiplier = WeaponDamageMultipliers[clampedLevel - 1];
            return (int)MathF.Round(baseDamage * multiplier);
        }

        public static float GetWeaponDamageBonusPercent(int level)
        {
            int clampedLevel = Math.Clamp(level, 1, MaxWeaponLevel);
            return (WeaponDamageMultipliers[clampedLevel - 1] - 1.0f) * 100f;
        }

        public static int GetWeaponUpgradeCost(int currentLevel)
        {
            if (currentLevel < 1 || currentLevel >= MaxWeaponLevel) return 0;
            return WeaponUpgradeCosts[currentLevel - 1];
        }

        public static float GetArmorMitigationRatio(int level)
        {
            int clampedLevel = Math.Clamp(level, 1, MaxArmorLevel);
            return ArmorMitigationRatios[clampedLevel - 1];
        }

        /// <summary>
        /// Converts flat gear defense points into damage reduction ratio using diminishing returns: D / (D + 40).
        /// </summary>
        public static float EvaluateDefenseMitigationRatio(int defensePoints)
        {
            if (defensePoints <= 0) return 0f;
            return defensePoints / (defensePoints + DefenseMitigationScale);
        }

        /// <summary>
        /// Combines multiplicative gear defense mitigation and workbench plating mitigation.
        /// Requires at least one equipped armor piece for plating mitigation to take effect.
        /// </summary>
        public static float EvaluateCombinedMitigationRatio(int defensePoints, int armorLevel, bool hasEquippedArmor)
        {
            float gearMit = EvaluateDefenseMitigationRatio(defensePoints);
            float platingMit = hasEquippedArmor ? GetArmorMitigationRatio(armorLevel) : 0f;
            float combined = 1f - (1f - gearMit) * (1f - platingMit);
            return Math.Clamp(combined, 0f, MaxCombinedMitigationRatio);
        }

        /// <summary>
        /// Applies combined armor mitigation to incoming damage, preserving a minimum of 1 damage when incomingDamage > 0.
        /// </summary>
        public static int CalculateMitigatedDamage(int incomingDamage, float combinedMitigationRatio)
        {
            if (incomingDamage <= 0) return 0;
            float clamped = Math.Clamp(combinedMitigationRatio, 0f, MaxCombinedMitigationRatio);
            return Math.Max(1, (int)MathF.Round(incomingDamage * (1f - clamped)));
        }

        /// <summary>
        /// Computes Effective HP (EHP = totalMaxHp / (1 - DR)), clamped at MaxCombinedMitigationRatio.
        /// </summary>
        public static float CalculateEffectiveHP(int totalMaxHp, float combinedMitigationRatio)
        {
            if (totalMaxHp <= 0) return 0f;
            float clamped = Math.Clamp(combinedMitigationRatio, 0f, MaxCombinedMitigationRatio);
            return totalMaxHp / MathF.Max(1f - MaxCombinedMitigationRatio, 1f - clamped);
        }

        /// <summary>
        /// Evaluates Pre-DR flat armor mitigation for the Taro Specialization Path: 2 + (taroNodeLevel * 2), range 4..14.
        /// </summary>
        public static int EvaluateTaroPreDrFlatArmor(int taroNodeLevel)
        {
            if (taroNodeLevel <= 0) return 0;
            int clamped = Math.Clamp(taroNodeLevel, 1, MaxSpecializationNodeLevel);
            return 2 + (clamped * 2);
        }

        /// <summary>
        /// Applies Taro Path flat armor in Stage 2 (Pre-DR) with a 35% Raw DMG floor so early/mid-game never drops to 1 DMG invincibility.
        /// </summary>
        public static int CalculatePreDrDamage(int rawDamage, int flatArmor)
        {
            if (rawDamage <= 0) return 0;
            if (flatArmor <= 0) return rawDamage;
            float floored = MathF.Max(rawDamage * TaroPreDrMinimumRawRatio, rawDamage - flatArmor);
            return Math.Max(1, (int)MathF.Round(floored));
        }

        /// <summary>
        /// Normalized Max HP formula (V0.4): round((baseMaxHp + armorBonusHp) * (1 + maxHpPercentBonus)).
        /// </summary>
        public static int CalculateNormalizedMaxHealth(int baseMaxHp, int armorBonusHp, float maxHpPercentBonus)
        {
            int combinedBase = Math.Max(1, baseMaxHp + armorBonusHp);
            return Math.Max(1, (int)MathF.Round(combinedBase * (1f + maxHpPercentBonus)));
        }

        public static int GetArmorUpgradeCost(int currentLevel)
        {
            if (currentLevel < 1 || currentLevel >= MaxArmorLevel) return 0;
            return ArmorUpgradeCosts[currentLevel - 1];
        }

        public static int GetLandExpansionCost(int currentUnlockedPlots) =>
            FarmBeware.Core.Runtime.HomesteadLogisticsEvaluator.GetLandExpansionCost(currentUnlockedPlots);

        public static int GetKitchenSinkUpgradeCost(int currentLevel) =>
            FarmBeware.Core.Runtime.HomesteadLogisticsEvaluator.GetKitchenSinkUpgradeCost(currentLevel);

        public static int GetKitchenSinkBatchSize(int level) =>
            FarmBeware.Core.Runtime.HomesteadLogisticsEvaluator.GetKitchenSinkBatchSize(level);

        public static float GetKitchenSinkWashDuration(int level) =>
            FarmBeware.Core.Runtime.HomesteadLogisticsEvaluator.GetKitchenSinkWashDuration(level);

        public static int GetKitchenStoveUpgradeCost(int currentLevel) =>
            FarmBeware.Core.Runtime.HomesteadLogisticsEvaluator.GetKitchenStoveUpgradeCost(currentLevel);

        public static float GetKitchenStoveDurationMultiplier(int level) =>
            FarmBeware.Core.Runtime.HomesteadLogisticsEvaluator.GetKitchenStoveDurationMultiplier(level);

        public static int GetKitchenStoveBurnerCount(int level) =>
            FarmBeware.Core.Runtime.HomesteadLogisticsEvaluator.GetKitchenStoveBurnerCount(level);

        public static int GetWaterBottleUpgradeCost(int currentLevel) =>
            FarmBeware.Core.Runtime.HomesteadLogisticsEvaluator.GetWaterBottleUpgradeCost(currentLevel);

        public static float GetWaterBottleMaxLiters(int level) =>
            FarmBeware.Core.Runtime.HomesteadLogisticsEvaluator.GetWaterBottleMaxLiters(level);

        public static int GetWaterBottleDailyRefills(int level) =>
            FarmBeware.Core.Runtime.HomesteadLogisticsEvaluator.GetWaterBottleDailyRefills(level);

        public static int GetPlantWatererUpgradeCost(int currentLevel) =>
            FarmBeware.Core.Runtime.HomesteadLogisticsEvaluator.GetPlantWatererUpgradeCost(currentLevel);

        public static float GetPlantWatererMaxLiters(int level) =>
            FarmBeware.Core.Runtime.HomesteadLogisticsEvaluator.GetPlantWatererMaxLiters(level);

        public static int GetPlantWatererDailyRefills(int level) =>
            FarmBeware.Core.Runtime.HomesteadLogisticsEvaluator.GetPlantWatererDailyRefills(level);

        public static int GetHoeUpgradeCost(int currentLevel) =>
            FarmBeware.Core.Runtime.HomesteadLogisticsEvaluator.GetHoeUpgradeCost(currentLevel);

        public static SpecializationNodeInfo GetNodeInfo(SpecializationPath path, int nodeLevel)
        {
            int level = Math.Clamp(nodeLevel, 1, MaxSpecializationNodeLevel);
            return path switch
            {
                SpecializationPath.SweetPotato => GetSweetPotatoNode(level),
                SpecializationPath.Taro => GetTaroNode(level),
                SpecializationPath.Corn => GetCornNode(level),
                _ => new SpecializationNodeInfo(0, "None", "", "", 0, null, 0, 0, false)
            };
        }

        private static SpecializationNodeInfo GetSweetPotatoNode(int level) => level switch
        {
            1 => new SpecializationNodeInfo(1, "Lv.1 – Quick Roots", "Faster weapon attacks", "+10% Attack Speed", 10000, MatMutatedRoot, 2, 0, false),
            2 => new SpecializationNodeInfo(2, "Lv.2 – Swift Movement", "Move faster during combat", "+10% Movement Speed", 20000, MatCyclopsEye, 1, 0, false),
            3 => new SpecializationNodeInfo(3, "Lv.3 – Dash Strike", "Deal damage when dashing through enemies", "Dash Attack Damage", 40000, null, 0, 0, false),
            4 => new SpecializationNodeInfo(4, "Lv.4 – Root Frenzy", "Consecutive attacks increase attack speed", "+15% Attack Speed", 45000, MatCyclopsEye, 2, 0, false),
            5 => new SpecializationNodeInfo(5, "Lv.5 – Burrow Instinct", "Successful dodges grant temporary damage reduction", "Evasion Damage Reduction", 60000, null, 0, 0, false),
            6 => new SpecializationNodeInfo(6, "Ultimate: Underground Predator", "Dash attacks deal 150% dmg; dodges grant +20% Atk Spd for 3s", "150% Dash Dmg + Dodge Boost", 100000, MatCyclopsEye, 3, 5, true),
            _ => default
        };

        private static SpecializationNodeInfo GetTaroNode(int level) => level switch
        {
            1 => new SpecializationNodeInfo(1, "Lv.1 – Heavy Roots", "Increase heavy attack damage", "+10% Heavy Attack Damage", 10000, MatHardenedRoot, 2, 0, false),
            2 => new SpecializationNodeInfo(2, "Lv.2 – Thick Skin", "Reduce incoming damage", "+10% Defense", 20000, MatColossusCore, 1, 0, false),
            3 => new SpecializationNodeInfo(3, "Lv.3 – Ground Breaker", "Heavy attacks push enemies backward", "Heavy Knockback", 40000, null, 0, 0, false),
            4 => new SpecializationNodeInfo(4, "Lv.4 – Iron Taro", "Increase maximum health", "+15% Max HP", 45000, MatColossusCore, 2, 0, false),
            5 => new SpecializationNodeInfo(5, "Lv.5 – Unbreakable Root", "Taking damage briefly reduces incoming damage", "Adaptive Damage Resistance", 60000, null, 0, 0, false),
            6 => new SpecializationNodeInfo(6, "Ultimate: Ancient Guardian", "Heavy attacks deal 150% dmg + shockwave; 20% less dmg for 3s", "150% Heavy Dmg + Shockwave + Armor", 100000, MatColossusCore, 3, 5, true),
            _ => default
        };

        private static SpecializationNodeInfo GetCornNode(int level) => level switch
        {
            1 => new SpecializationNodeInfo(1, "Lv.1 – Golden Kernel", "Increase ranged and projectile damage", "+10% Projectile Damage", 10000, MatKernelShrapnel, 2, 0, false),
            2 => new SpecializationNodeInfo(2, "Lv.2 – Sharp Kernel", "Improve critical hit probability", "+5% Critical Chance", 20000, MatCobCore, 1, 0, false),
            3 => new SpecializationNodeInfo(3, "Lv.3 – Piercing Shot", "Projectiles pass through one additional enemy", "Piercing Projectiles", 40000, null, 0, 0, false),
            4 => new SpecializationNodeInfo(4, "Lv.4 – Rapid Harvest", "Faster projectile travel velocity", "+15% Projectile Speed", 45000, MatCobCore, 2, 0, false),
            5 => new SpecializationNodeInfo(5, "Lv.5 – Kernel Explosion", "Critical hits create small splash damage explosion", "Critical Area Explosion", 60000, null, 0, 0, false),
            6 => new SpecializationNodeInfo(6, "Ultimate: Golden Storm", "Projectiles deal 150% dmg; crit triggers 50% explosion; pierces 3 enemies", "150% Projectile Dmg + Piercing 3", 100000, MatCobCore, 3, 5, true),
            _ => default
        };

        public static SetBonusState EvaluateSweetPotatoSetBonus(int equippedPieces)
        {
            float atkSpd = 0f;
            float dodgeDmg = 0f;
            bool shadowDash = false;

            if (equippedPieces >= 2)
            {
                atkSpd += 0.10f; // 2 pieces: +10% Attack Speed
            }

            if (equippedPieces >= 4)
            {
                dodgeDmg += 0.15f; // 4 pieces: +15% damage for 3s after dodge
            }

            if (equippedPieces >= 5) // In GDD, 5 or 6 pieces triggers set capstone
            {
                shadowDash = true;
            }

            return new SetBonusState(equippedPieces, atkSpd, dodgeDmg, shadowDash);
        }

        public static TaroSetBonusState EvaluateTaroSetBonus(int equippedPieces)
        {
            float poiseBonus = equippedPieces >= 2 ? 0.15f : 0f;
            float kbResBonus = equippedPieces >= 2 ? 0.15f : 0f;
            float heavyBonus = equippedPieces >= 4 ? 0.12f : 0f;
            bool heavySuperArmor = equippedPieces >= 4;
            bool rootShockwave = equippedPieces >= 5;

            return new TaroSetBonusState(
                equippedPieces,
                poiseBonus,
                kbResBonus,
                heavyBonus,
                heavySuperArmor,
                rootShockwave);
        }

        public static CornSetBonusState EvaluateCornSetBonus(int equippedPieces)
        {
            float projSpd = equippedPieces >= 2 ? 0.12f : 0f;
            float range = equippedPieces >= 2 ? 0.10f : 0f;
            float critDmg = equippedPieces >= 4 ? 0.20f : 0f;
            int extraPierce = equippedPieces >= 4 ? 1 : 0;
            bool goldenRicochet = equippedPieces >= 5;

            return new CornSetBonusState(
                equippedPieces,
                projSpd,
                range,
                critDmg,
                extraPierce,
                goldenRicochet);
        }
    }
}

