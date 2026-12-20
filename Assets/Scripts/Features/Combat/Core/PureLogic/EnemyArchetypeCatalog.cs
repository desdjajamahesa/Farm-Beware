using System;
using UnityEngine;

namespace FeaturesCombat.Core.PureLogic
{
    public readonly struct EnemyArchetypeSpec
    {
        public readonly EnemyType Type;
        public readonly string DisplayName;
        public readonly int MaxHealth;
        public readonly int Armor;
        public readonly float MoveSpeed;
        public readonly int ContactDamage;
        public readonly float AttackRate;
        public readonly float AttackRange;
        public readonly float AggroRange;
        public readonly float KnockbackResistance;
        public readonly bool IsBoss;
        public readonly string DropMaterialId;
        public readonly int MinDropCount;
        public readonly int MaxDropCount;
        public readonly float DropChance;
        public readonly int MinGold;
        public readonly int MaxGold;
        public readonly float GoldChance;
        public readonly float SkillCooldown;
        public readonly float SkillMinRange;
        public readonly float SkillMaxRange;
        public readonly bool IsRanged;
        public readonly bool IsDefensiveSkill;
        public readonly bool NeedsLaserSight;
        public readonly Vector3 DefaultScale;
        public readonly bool CanRetreatAndHeal;

        public EnemyArchetypeSpec(
            EnemyType type,
            string displayName,
            int maxHealth,
            int armor,
            float moveSpeed,
            int contactDamage,
            float attackRate,
            float attackRange,
            float aggroRange,
            float knockbackResistance,
            bool isBoss,
            string dropMaterialId,
            int minDropCount,
            int maxDropCount,
            float dropChance,
            int minGold,
            int maxGold,
            float goldChance,
            float skillCooldown,
            float skillMinRange,
            float skillMaxRange,
            bool isRanged,
            bool isDefensiveSkill,
            bool needsLaserSight,
            Vector3 defaultScale,
            bool canRetreatAndHeal = false)
        {
            Type = type;
            DisplayName = displayName;
            MaxHealth = maxHealth;
            Armor = armor;
            MoveSpeed = moveSpeed;
            ContactDamage = contactDamage;
            AttackRate = attackRate;
            AttackRange = attackRange;
            AggroRange = aggroRange;
            KnockbackResistance = knockbackResistance;
            IsBoss = isBoss;
            DropMaterialId = dropMaterialId;
            MinDropCount = minDropCount;
            MaxDropCount = maxDropCount;
            DropChance = dropChance;
            MinGold = minGold;
            MaxGold = maxGold;
            GoldChance = goldChance;
            SkillCooldown = skillCooldown;
            SkillMinRange = skillMinRange;
            SkillMaxRange = skillMaxRange;
            IsRanged = isRanged;
            IsDefensiveSkill = isDefensiveSkill;
            NeedsLaserSight = needsLaserSight;
            DefaultScale = defaultScale;
            CanRetreatAndHeal = canRetreatAndHeal;
        }
    }

    /// <summary>
    /// Stateless O(1) lookup table for all 6 EnemyType defaults, skill eligibility, cooldowns,
    /// attack range clamping, and pooled scales (Zero-GC, replaces switch chains).
    /// </summary>
    public static class EnemyArchetypeCatalog
    {
        private static readonly EnemyArchetypeSpec[] Specs =
        {
            // 0: TuberMaw
            new EnemyArchetypeSpec(
                EnemyType.TuberMaw, "Tuber Maw",
                maxHealth: 100, armor: 20, moveSpeed: 3f, contactDamage: 15, attackRate: 0.4f, attackRange: 1.5f, aggroRange: 6f,
                knockbackResistance: 0.20f, isBoss: false, dropMaterialId: "mat_mutated_root",
                minDropCount: 1, maxDropCount: 3, dropChance: 0.5f, minGold: 120, maxGold: 260, goldChance: 0.5f,
                skillCooldown: 5f, skillMinRange: 2.5f, skillMaxRange: 10.0f,
                isRanged: false, isDefensiveSkill: false, needsLaserSight: false,
                defaultScale: new Vector3(0.9f, 0.9f, 0.9f),
                canRetreatAndHeal: true),

            // 1: CyclopsTuberMaw
            new EnemyArchetypeSpec(
                EnemyType.CyclopsTuberMaw, "Cyclops Tuber Maw",
                maxHealth: 600, armor: 40, moveSpeed: 3f, contactDamage: 30, attackRate: 0.4f, attackRange: 1.5f, aggroRange: 10f,
                knockbackResistance: 0.35f, isBoss: true, dropMaterialId: "mat_cyclops_eye",
                minDropCount: 1, maxDropCount: 2, dropChance: 1.0f, minGold: 700, maxGold: 1000, goldChance: 1.0f,
                skillCooldown: 15f, skillMinRange: 0f, skillMaxRange: 14.0f,
                isRanged: false, isDefensiveSkill: false, needsLaserSight: true,
                defaultScale: new Vector3(2.2f, 2.4f, 2.2f),
                canRetreatAndHeal: false),

            // 2: TaroBrute
            new EnemyArchetypeSpec(
                EnemyType.TaroBrute, "Taro Brute",
                maxHealth: 150, armor: 15, moveSpeed: 1.0f, contactDamage: 25, attackRate: 0.5f, attackRange: 2.5f, aggroRange: 5f,
                knockbackResistance: 0.80f, isBoss: false, dropMaterialId: "mat_hardened_root",
                minDropCount: 1, maxDropCount: 3, dropChance: 0.5f, minGold: 120, maxGold: 260, goldChance: 0.5f,
                skillCooldown: 30f, skillMinRange: 0f, skillMaxRange: 5.0f,
                isRanged: false, isDefensiveSkill: true, needsLaserSight: false,
                defaultScale: new Vector3(1.2f, 1.5f, 1.2f),
                canRetreatAndHeal: false),

            // 3: TaroColossus
            new EnemyArchetypeSpec(
                EnemyType.TaroColossus, "Taro Colossus",
                maxHealth: 900, armor: 55, moveSpeed: 2f, contactDamage: 45, attackRate: 0.5f, attackRange: 2.0f, aggroRange: 8f,
                knockbackResistance: 1.0f, isBoss: true, dropMaterialId: "mat_colossus_core",
                minDropCount: 1, maxDropCount: 1, dropChance: 1.0f, minGold: 700, maxGold: 1000, goldChance: 1.0f,
                skillCooldown: 18f, skillMinRange: 0f, skillMaxRange: 7.0f,
                isRanged: false, isDefensiveSkill: false, needsLaserSight: false,
                defaultScale: new Vector3(2.6f, 3.2f, 2.6f),
                canRetreatAndHeal: false),

            // 4: CornMusketeer
            new EnemyArchetypeSpec(
                EnemyType.CornMusketeer, "Corn Musketeer",
                maxHealth: 85, armor: 0, moveSpeed: 3.0f, contactDamage: 15, attackRate: 0.8f, attackRange: 10f, aggroRange: 16f,
                knockbackResistance: 0.15f, isBoss: false, dropMaterialId: "mat_kernel_shrapnel",
                minDropCount: 1, maxDropCount: 3, dropChance: 0.5f, minGold: 120, maxGold: 260, goldChance: 0.5f,
                skillCooldown: 10f, skillMinRange: 2.5f, skillMaxRange: 11.5f,
                isRanged: true, isDefensiveSkill: false, needsLaserSight: true,
                defaultScale: new Vector3(0.7f, 1.4f, 0.7f),
                canRetreatAndHeal: false),

            // 5: TheRanger
            new EnemyArchetypeSpec(
                EnemyType.TheRanger, "The Ranger",
                maxHealth: 750, armor: 30, moveSpeed: 0f, contactDamage: 60, attackRate: 0.5f, attackRange: 10f, aggroRange: 15f,
                knockbackResistance: 1.0f, isBoss: true, dropMaterialId: "mat_cob_core",
                minDropCount: 1, maxDropCount: 2, dropChance: 1.0f, minGold: 700, maxGold: 1000, goldChance: 1.0f,
                skillCooldown: 14f, skillMinRange: 0f, skillMaxRange: 16.0f,
                isRanged: true, isDefensiveSkill: false, needsLaserSight: true,
                defaultScale: new Vector3(1.8f, 3.5f, 1.8f),
                canRetreatAndHeal: false)
        };

        public static EnemyArchetypeSpec GetSpec(EnemyType enemyType)
        {
            int idx = (int)enemyType;
            return (uint)idx < (uint)Specs.Length ? Specs[idx] : Specs[0];
        }

        public static float SanitizeAttackRange(EnemyType enemyType, float rawRange)
        {
            switch (enemyType)
            {
                case EnemyType.TheRanger: return MathF.Max(10f, rawRange);
                case EnemyType.CyclopsTuberMaw: return MathF.Min(1.5f, rawRange);
                case EnemyType.TaroBrute: return MathF.Min(2.5f, rawRange);
                case EnemyType.TaroColossus: return MathF.Min(2.0f, rawRange);
                case EnemyType.TuberMaw: return MathF.Min(1.5f, rawRange);
                default: return rawRange;
            }
        }

        public static float GetSkillCooldown(EnemyType enemyType)
        {
            int idx = (int)enemyType;
            return (uint)idx < (uint)Specs.Length ? Specs[idx].SkillCooldown : 10f;
        }

        public static bool CanExecuteSkillAtDistance(EnemyType enemyType, float distToPlayer)
        {
            int idx = (int)enemyType;
            if ((uint)idx >= (uint)Specs.Length)
            {
                return distToPlayer <= 10.0f;
            }

            EnemyArchetypeSpec spec = Specs[idx];
            return distToPlayer >= spec.SkillMinRange && distToPlayer <= spec.SkillMaxRange;
        }

        public static Vector3 GetDefaultScale(EnemyType enemyType)
        {
            int idx = (int)enemyType;
            return (uint)idx < (uint)Specs.Length ? Specs[idx].DefaultScale : Vector3.one;
        }

        public static bool IsRangedArchetype(EnemyType enemyType)
        {
            int idx = (int)enemyType;
            return (uint)idx < (uint)Specs.Length && Specs[idx].IsRanged;
        }

        public static bool IsDefensiveSkillArchetype(EnemyType enemyType)
        {
            int idx = (int)enemyType;
            return (uint)idx < (uint)Specs.Length && Specs[idx].IsDefensiveSkill;
        }

        public static bool NeedsLaserSight(EnemyType enemyType)
        {
            int idx = (int)enemyType;
            return (uint)idx < (uint)Specs.Length && Specs[idx].NeedsLaserSight;
        }
    }
}
