using System;
using FarmBeware.Core.Runtime;
using FeaturesCombat.Core.PureLogic;
using FeaturesCombat.Melee;
using UnityEngine;

namespace FarmBeware.Player.Core
{
    public readonly struct EquipmentSlotBonus
    {
        public readonly int BonusHealth;
        public readonly int BonusDefense;
        public readonly float BonusMoveSpeed;
        public readonly float BonusAttackSpeed;
        public readonly float BonusCriticalChance;
        public readonly float BonusCritDamage;
        public readonly float BonusPoiseDamage;
        public readonly float BonusHeavyDamage;

        public EquipmentSlotBonus(
            int bonusHealth,
            int bonusDefense,
            float bonusMoveSpeed,
            float bonusAttackSpeed,
            float bonusCriticalChance,
            float bonusCritDamage,
            float bonusPoiseDamage,
            float bonusHeavyDamage)
        {
            BonusHealth = bonusHealth;
            BonusDefense = bonusDefense;
            BonusMoveSpeed = bonusMoveSpeed;
            BonusAttackSpeed = bonusAttackSpeed;
            BonusCriticalChance = bonusCriticalChance;
            BonusCritDamage = bonusCritDamage;
            BonusPoiseDamage = bonusPoiseDamage;
            BonusHeavyDamage = bonusHeavyDamage;
        }
    }

    public readonly struct EquippedWeaponDescriptor
    {
        public readonly ItemData Item;
        public readonly bool IsWeapon;
        public readonly bool IsRangedWeapon;
        public readonly int BaseDamage;
        public readonly float KnockbackForce;
        public readonly float ProjectileSpeed;
        public readonly Color ProjectileColor;

        public EquippedWeaponDescriptor(
            ItemData item,
            bool isWeapon,
            bool isRangedWeapon,
            int baseDamage,
            float knockbackForce,
            float projectileSpeed,
            Color projectileColor)
        {
            Item = item;
            IsWeapon = isWeapon;
            IsRangedWeapon = isRangedWeapon;
            BaseDamage = baseDamage;
            KnockbackForce = knockbackForce;
            ProjectileSpeed = projectileSpeed;
            ProjectileColor = projectileColor;
        }
    }

    public readonly struct MeleeAttackDamageInput
    {
        public readonly int WeaponBaseDamage;
        public readonly float WeaponBaseKnockback;
        public readonly float BuffDamageMultiplier;
        public readonly float ComboDamageMultiplier;
        public readonly float StatDamageMultiplier;
        public readonly float FinisherDamageMultiplier;
        public readonly float SpecHeavyDamageMultiplier;
        public readonly float ArmorHeavyDamageBonus;
        public readonly float ComboKnockbackMultiplier;
        public readonly float StatKnockbackMultiplier;
        public readonly float SpecHeavyKnockbackMultiplier;
        public readonly bool IsRiposte;
        public readonly bool ApplyFinisherMultiplier;
        public readonly bool ApplyHeavySpecMultipliers;
        public readonly bool TriggeredRootCounter;
        public readonly bool HasTaroHeavyShockwave;
        public readonly float TaroShockwaveDamageRatio;
        public readonly float TaroShockwaveRadius;
        public readonly float BonusCritDamage;
        public readonly float CritChance;
        public readonly float CritRoll;

        public MeleeAttackDamageInput(
            int weaponBaseDamage,
            float weaponBaseKnockback,
            float buffDamageMultiplier,
            float comboDamageMultiplier,
            float statDamageMultiplier,
            float finisherDamageMultiplier,
            float specHeavyDamageMultiplier,
            float armorHeavyDamageBonus,
            float comboKnockbackMultiplier,
            float statKnockbackMultiplier,
            float specHeavyKnockbackMultiplier,
            bool isRiposte,
            bool applyFinisherMultiplier,
            bool applyHeavySpecMultipliers,
            bool triggeredRootCounter,
            bool hasTaroHeavyShockwave,
            float taroShockwaveDamageRatio,
            float taroShockwaveRadius,
            float bonusCritDamage,
            float critChance,
            float critRoll)
        {
            WeaponBaseDamage = weaponBaseDamage;
            WeaponBaseKnockback = weaponBaseKnockback;
            BuffDamageMultiplier = buffDamageMultiplier;
            ComboDamageMultiplier = comboDamageMultiplier;
            StatDamageMultiplier = statDamageMultiplier;
            FinisherDamageMultiplier = finisherDamageMultiplier;
            SpecHeavyDamageMultiplier = specHeavyDamageMultiplier;
            ArmorHeavyDamageBonus = armorHeavyDamageBonus;
            ComboKnockbackMultiplier = comboKnockbackMultiplier;
            StatKnockbackMultiplier = statKnockbackMultiplier;
            SpecHeavyKnockbackMultiplier = specHeavyKnockbackMultiplier;
            IsRiposte = isRiposte;
            ApplyFinisherMultiplier = applyFinisherMultiplier;
            ApplyHeavySpecMultipliers = applyHeavySpecMultipliers;
            TriggeredRootCounter = triggeredRootCounter;
            HasTaroHeavyShockwave = hasTaroHeavyShockwave;
            TaroShockwaveDamageRatio = taroShockwaveDamageRatio;
            TaroShockwaveRadius = taroShockwaveRadius;
            BonusCritDamage = bonusCritDamage;
            CritChance = critChance;
            CritRoll = critRoll;
        }
    }

    public readonly struct MeleeAttackDamageResult
    {
        public readonly int FinalDamage;
        public readonly float FinalKnockback;
        public readonly bool IsCrit;
        public readonly int TaroShockwaveDamage;
        public readonly float TaroShockwaveRadius;
        public readonly int RootCounterShockwaveDamage;

        public MeleeAttackDamageResult(
            int finalDamage,
            float finalKnockback,
            bool isCrit,
            int taroShockwaveDamage,
            float taroShockwaveRadius,
            int rootCounterShockwaveDamage)
        {
            FinalDamage = finalDamage;
            FinalKnockback = finalKnockback;
            IsCrit = isCrit;
            TaroShockwaveDamage = taroShockwaveDamage;
            TaroShockwaveRadius = taroShockwaveRadius;
            RootCounterShockwaveDamage = rootCounterShockwaveDamage;
        }
    }

    /// <summary>
    /// Pure C# equipment loadout state, slot compatibility/swap rules, bonus aggregation,
    /// combat state mapping tables, and melee outcome formulas (Zero-GC).
    /// </summary>
    public sealed class EquipmentLoadoutModel
    {
        public const int SlotCount = 12;

        private readonly ItemData[] _slots = new ItemData[SlotCount];

        public static readonly string[] AttackAnimatorStateNames =
        {
            "attack",
            "Attack_Combo1",
            "Attack_Combo2",
            "Attack_Combo3",
            "Attack_Combo4",
            "Attack_Heavy",
            "Heavy_Attack1",
            "Heavy_Attack2",
            "Heavy_Attack3",
            "Heavy_Attack4",
            "Attack_Skill"
        };

        private static readonly CombatActionID[] CombatStateActionMap =
        {
            CombatActionID.Idle,           // Idle (0)
            CombatActionID.Light1,         // Light1 (1)
            CombatActionID.Light2,         // Light2 (2)
            CombatActionID.Light3,         // Light3_Finisher (3)
            CombatActionID.ChargedThrust,  // HeavyCharging (4)
            CombatActionID.ChargedThrust,  // HeavyRelease (5)
            CombatActionID.DashSweep,      // DashAttack (6)
            CombatActionID.HeavyFinisher1, // HeavyFinisher1 (7)
            CombatActionID.HeavyFinisher2, // HeavyFinisher2 (8)
            CombatActionID.FrontKick,      // FrontKick (9)
            CombatActionID.Light4,         // Light4_Finisher (10)
            CombatActionID.HeavyChain2,    // HeavyChain2 (11)
            CombatActionID.HeavyChain3,    // HeavyChain3 (12)
            CombatActionID.HeavyChain4     // HeavyChain4 (13)
        };

        private static readonly string[][] ExpectedAnimatorStateMap =
        {
            null,                                        // Idle (0)
            new[] { "Attack_Combo1" },                   // Light1 (1)
            new[] { "Attack_Combo2" },                   // Light2 (2)
            new[] { "Attack_Combo3" },                   // Light3_Finisher (3)
            null,                                        // HeavyCharging (4)
            new[] { "Heavy_Attack1", "Attack_Heavy" },   // HeavyRelease (5)
            new[] { "Attack_Combo2" },                   // DashAttack (6)
            new[] { "Heavy_Attack2", "Attack_Heavy" },   // HeavyFinisher1 (7)
            new[] { "Heavy_Attack3", "Attack_Heavy" },   // HeavyFinisher2 (8)
            null,                                        // FrontKick (9)
            new[] { "Attack_Combo4" },                   // Light4_Finisher (10)
            new[] { "Heavy_Attack2", "Attack_Heavy" },   // HeavyChain2 (11)
            new[] { "Heavy_Attack3", "Attack_Heavy" },   // HeavyChain3 (12)
            new[] { "Heavy_Attack4", "Attack_Heavy" }    // HeavyChain4 (13)
        };

        /// <summary>
        /// Returns true when the given item is a non-combat farming tool (Hoe or Plant Waterer).
        /// </summary>
        public static bool IsFarmingTool(ItemData item)
        {
            if (item is not ToolItemData tool) return false;
            if (tool.isHoe || tool.isWateringCan) return true;
            if (string.Equals(tool.itemId, "tool_plant_waterer", StringComparison.OrdinalIgnoreCase)) return true;
            if (!string.IsNullOrEmpty(tool.itemName) && tool.itemName.IndexOf("water", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        /// <summary>
        /// Normalizes concrete ToolItemData inspection into a value-type weapon descriptor.
        /// Farming tools (Hoe, Plant Waterer) are always treated as non-weapons.
        /// </summary>
        public static EquippedWeaponDescriptor DescribeWeapon(ItemData item)
        {
            if (item is ToolItemData tool && !IsFarmingTool(tool))
            {
                return new EquippedWeaponDescriptor(
                    item,
                    tool.isWeapon,
                    tool.isWeapon && tool.isRangedWeapon,
                    tool.baseDamage,
                    tool.knockbackForce,
                    tool.projectileSpeed,
                    tool.projectileColor);
            }

            return default;
        }

        public static bool CanEquipInSlot(ItemData item, EquipmentSlotType slot)
        {
            if (item == null) return false;
            int slotIdx = (int)slot;
            if ((uint)slotIdx >= SlotCount) return false;

            if (item is EquipmentItemData eq)
            {
                if (eq.slotType == slot) return true;
                bool isRingItem = eq.slotType == EquipmentSlotType.Ring1 || eq.slotType == EquipmentSlotType.Ring2;
                bool isRingSlot = slot == EquipmentSlotType.Ring1 || slot == EquipmentSlotType.Ring2;
                return isRingItem && isRingSlot;
            }

            if (item is ToolItemData tool && tool.isWeapon)
            {
                return slot == EquipmentSlotType.MainWeapon;
            }

            if (item.category == ItemCategory.Weapon)
            {
                return slot == EquipmentSlotType.MainWeapon;
            }

            return false;
        }

        public ItemData GetEquipped(EquipmentSlotType slot)
        {
            int idx = (int)slot;
            return (uint)idx < SlotCount ? _slots[idx] : null;
        }

        public bool TryEquip(EquipmentSlotType slot, ItemData item, out ItemData previousItem)
        {
            previousItem = null;
            if (!CanEquipInSlot(item, slot))
            {
                return false;
            }

            int idx = (int)slot;
            previousItem = _slots[idx];
            _slots[idx] = item;
            return true;
        }

        public bool TryUnequip(EquipmentSlotType slot, out ItemData removedItem)
        {
            int idx = (int)slot;
            if ((uint)idx >= SlotCount || _slots[idx] == null)
            {
                removedItem = null;
                return false;
            }

            removedItem = _slots[idx];
            _slots[idx] = null;
            return true;
        }

        public bool TrySwap(EquipmentSlotType slotA, EquipmentSlotType slotB)
        {
            int idxA = (int)slotA;
            int idxB = (int)slotB;
            if ((uint)idxA >= SlotCount || (uint)idxB >= SlotCount || idxA == idxB)
            {
                return false;
            }

            ItemData itemA = _slots[idxA];
            ItemData itemB = _slots[idxB];
            if (itemA == null && itemB == null)
            {
                return false;
            }

            if (itemA != null && !CanEquipInSlot(itemA, slotB)) return false;
            if (itemB != null && !CanEquipInSlot(itemB, slotA)) return false;

            _slots[idxA] = itemB;
            _slots[idxB] = itemA;
            return true;
        }

        public void ClearAll()
        {
            for (int i = 0; i < _slots.Length; i++)
            {
                _slots[i] = null;
            }
        }

        public EquipmentSlotBonus ComputeAggregatedBonuses()
        {
            int hp = 0;
            int def = 0;
            float moveSpd = 0f;
            float atkSpd = 0f;
            float critChance = 0f;
            float critDmg = 0f;
            float poiseDmg = 0f;
            float heavyDmg = 0f;

            for (int i = 0; i < _slots.Length; i++)
            {
                if (_slots[i] is EquipmentItemData eq)
                {
                    hp += eq.bonusHealth;
                    def += eq.bonusDefense;
                    moveSpd += eq.bonusMoveSpeed;
                    atkSpd += eq.bonusAttackSpeed;
                    critChance += eq.bonusCriticalChance;
                    critDmg += eq.bonusCritDamage;
                    poiseDmg += eq.bonusPoiseDamage;
                    heavyDmg += eq.bonusHeavyDamage;
                }
            }

            return new EquipmentSlotBonus(hp, def, moveSpd, atkSpd, critChance, critDmg, poiseDmg, heavyDmg);
        }

        public static ItemData ResolveActiveEquippedItem(
            bool isNightOrCombatStance,
            ItemData mainWeaponSlotItem,
            bool isMainWeaponValidCombat,
            ItemData stanceCombatWeapon,
            ItemData hotbarItem)
        {
            // Respect explicit hotbar selection of farming tools (Hoe / Plant Waterer) even at night
            // so the player cannot silently attack with a farming tool selected.
            if (hotbarItem != null && IsFarmingTool(hotbarItem))
            {
                return hotbarItem;
            }

            if (isNightOrCombatStance)
            {
                if (mainWeaponSlotItem != null && isMainWeaponValidCombat)
                {
                    return mainWeaponSlotItem;
                }

                if (stanceCombatWeapon != null)
                {
                    return stanceCombatWeapon;
                }
            }

            if (hotbarItem != null)
            {
                return hotbarItem;
            }

            EquippedWeaponDescriptor mainDesc = DescribeWeapon(mainWeaponSlotItem);
            if (mainDesc.IsWeapon && mainDesc.IsRangedWeapon)
            {
                return mainWeaponSlotItem;
            }

            return null;
        }

        public static CombatActionID MapCombatStateToActionId(MeleeCombatState state, bool isExecutingSkill)
        {
            if (isExecutingSkill)
            {
                return CombatActionID.ChargedThrust;
            }

            int idx = (int)state;
            return (uint)idx < (uint)CombatStateActionMap.Length
                ? CombatStateActionMap[idx]
                : CombatActionID.Idle;
        }

        public static string[] GetExpectedAnimatorStateNames(MeleeCombatState state)
        {
            int idx = (int)state;
            return (uint)idx < (uint)ExpectedAnimatorStateMap.Length
                ? ExpectedAnimatorStateMap[idx]
                : null;
        }

        public static void ResolveSwingTiming(
            bool isDash,
            bool isHeavy,
            bool isFinisherOr360,
            int comboIndex,
            float speedRatio,
            float heavyDelay,
            float heavyDuration,
            float combo1Delay,
            float combo1Duration,
            float combo2Delay,
            float combo2Duration,
            float combo3Delay,
            float combo3Duration,
            float combo4Delay,
            float combo4Duration,
            out float delay,
            out float duration)
        {
            float safeRatio = speedRatio > 0.0001f ? speedRatio : 0.0001f;
            if (isDash)
            {
                delay = 0.08f / safeRatio;
                duration = 0.18f / safeRatio;
                return;
            }

            if (isHeavy)
            {
                delay = heavyDelay / safeRatio;
                duration = heavyDuration / safeRatio;
                return;
            }

            if (comboIndex == 3)
            {
                delay = combo4Delay / safeRatio;
                duration = combo4Duration / safeRatio;
                return;
            }

            if (isFinisherOr360 || comboIndex == 2)
            {
                delay = combo3Delay / safeRatio;
                duration = combo3Duration / safeRatio;
                return;
            }

            if (comboIndex == 1)
            {
                delay = combo2Delay / safeRatio;
                duration = combo2Duration / safeRatio;
                return;
            }

            delay = combo1Delay / safeRatio;
            duration = combo1Duration / safeRatio;
        }

        public static AttackImpactTier ResolveImpactTier(
            bool isRiposte,
            bool isExecutingSkill,
            bool isHeavy,
            bool isFinisherOr360OrDash,
            AttackImpactTier moveDefaultTier)
        {
            if (isRiposte || isExecutingSkill)
            {
                return AttackImpactTier.ParryRiposte;
            }

            if (isHeavy)
            {
                return moveDefaultTier >= AttackImpactTier.HeavyCleave
                    ? moveDefaultTier
                    : AttackImpactTier.HeavyCleave;
            }

            if (isFinisherOr360OrDash)
            {
                return AttackImpactTier.ComboFinisher;
            }

            return AttackImpactTier.LightSlash;
        }

        public static MeleeAttackDamageResult ComputeMeleeAttackOutcome(in MeleeAttackDamageInput input)
        {
            float dmgMultiplier = input.BuffDamageMultiplier * input.ComboDamageMultiplier * input.StatDamageMultiplier;

            if (input.ApplyFinisherMultiplier)
            {
                dmgMultiplier *= input.FinisherDamageMultiplier;
            }

            if (input.ApplyHeavySpecMultipliers)
            {
                dmgMultiplier *= input.SpecHeavyDamageMultiplier * (1f + input.ArmorHeavyDamageBonus);
            }

            if (input.IsRiposte)
            {
                dmgMultiplier *= 2.5f;
            }

            if (input.TriggeredRootCounter)
            {
                dmgMultiplier *= 1.25f;
            }

            bool isCrit = false;
            if (input.IsRiposte)
            {
                if (input.BonusCritDamage > 0f)
                {
                    dmgMultiplier *= (1f + input.BonusCritDamage / 1.5f);
                }
                isCrit = true;
            }
            else if (input.CritChance > 0f && input.CritRoll < input.CritChance)
            {
                dmgMultiplier *= (1.5f + input.BonusCritDamage);
                isCrit = true;
            }

            int finalDamage = (int)MathF.Round(input.WeaponBaseDamage * dmgMultiplier);
            float kbMultiplier = input.ComboKnockbackMultiplier * input.StatKnockbackMultiplier *
                                 (input.ApplyHeavySpecMultipliers ? input.SpecHeavyKnockbackMultiplier : 1f) *
                                 (input.IsRiposte ? 2.0f : 1.0f);
            float finalKnockback = input.WeaponBaseKnockback * kbMultiplier;

            int taroShockwaveDmg = input.HasTaroHeavyShockwave
                ? Math.Max(1, (int)MathF.Round(input.WeaponBaseDamage * input.TaroShockwaveDamageRatio))
                : 0;
            int rootShockwaveDmg = input.TriggeredRootCounter
                ? Math.Max(1, (int)MathF.Round(input.WeaponBaseDamage * 0.35f))
                : 0;

            return new MeleeAttackDamageResult(
                finalDamage,
                finalKnockback,
                isCrit,
                taroShockwaveDmg,
                input.HasTaroHeavyShockwave ? input.TaroShockwaveRadius : 0f,
                rootShockwaveDmg);
        }

        public static bool ComputeFlatDirection(Vector3 from, Vector3 to, out Vector3 normalized)
        {
            Vector3 delta = to - from;
            delta.y = 0f;
            if (delta.sqrMagnitude < 0.005f)
            {
                normalized = Vector3.forward;
                return false;
            }
            normalized = delta.normalized;
            return true;
        }

        public static float ComputeSpreadAngleOffset(int shotIndex, int totalShots, float spreadAngleDeg)
        {
            if (totalShots <= 1 || spreadAngleDeg <= 0.01f) return 0f;
            return ((float)shotIndex / (totalShots - 1) - 0.5f) * spreadAngleDeg;
        }

        public static bool IsWithinFrontalCone(Vector3 origin, Vector3 forwardDir, Vector3 targetPos)
        {
            Vector3 toTarget = targetPos - origin;
            toTarget.y = 0f;
            return toTarget.sqrMagnitude <= 0.04f || Vector3.Dot(forwardDir, toTarget.normalized) >= 0.2f;
        }

        public static float ResolveStepWait(float speedMultiplier, float maxBaseWait)
        {
            float denom = speedMultiplier > 0.5f ? speedMultiplier : 0.5f;
            return maxBaseWait / denom;
        }
    }
}
