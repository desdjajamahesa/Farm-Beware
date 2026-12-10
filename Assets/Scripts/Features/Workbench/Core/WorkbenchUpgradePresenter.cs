using System;
using System.Collections.Generic;
using FarmBeware.Core.Runtime;

namespace FeaturesWorkbench.Core
{
    public readonly struct DoctrineDisplayDescriptor
    {
        public readonly string DisplayName;
        public readonly string ShortName;
        public readonly string AccentHex;

        public DoctrineDisplayDescriptor(string displayName, string shortName, string accentHex)
        {
            DisplayName = displayName;
            ShortName = shortName;
            AccentHex = accentHex;
        }
    }

    public readonly struct LogisticsSlotDescriptor
    {
        public readonly string Title;
        public readonly int MaxLevel;

        public LogisticsSlotDescriptor(string title, int maxLevel)
        {
            Title = title;
            MaxLevel = maxLevel;
        }
    }

    public readonly struct SetBlueprintDefinition
    {
        public readonly string ItemId;
        public readonly string SlotLabel;
        public readonly string DisplayName;
        public readonly string StatDesc;
        public readonly int GoldCost;
        public readonly string MatId;
        public readonly int MatCount;
        public readonly EquipmentSlotType SlotType;

        public SetBlueprintDefinition(
            string itemId,
            string slotLabel,
            string displayName,
            string statDesc,
            int goldCost,
            string matId,
            int matCount,
            EquipmentSlotType slotType)
        {
            ItemId = itemId;
            SlotLabel = slotLabel;
            DisplayName = displayName;
            StatDesc = statDesc;
            GoldCost = goldCost;
            MatId = matId;
            MatCount = matCount;
            SlotType = slotType;
        }
    }

    public readonly struct WeaponPreviewSnapshot
    {
        public readonly int CurrentLevel;
        public readonly int NextLevel;
        public readonly int MaxLevel;
        public readonly bool IsMaxLevel;
        public readonly int CurrentDamage;
        public readonly int NextDamage;
        public readonly float CurrentBonusPct;
        public readonly float NextBonusPct;
        public readonly float CurrentKnockback;
        public readonly float NextKnockback;

        public WeaponPreviewSnapshot(
            int currentLevel,
            int nextLevel,
            int maxLevel,
            bool isMaxLevel,
            int currentDamage,
            int nextDamage,
            float currentBonusPct,
            float nextBonusPct,
            float currentKnockback,
            float nextKnockback)
        {
            CurrentLevel = currentLevel;
            NextLevel = nextLevel;
            MaxLevel = maxLevel;
            IsMaxLevel = isMaxLevel;
            CurrentDamage = currentDamage;
            NextDamage = nextDamage;
            CurrentBonusPct = currentBonusPct;
            NextBonusPct = nextBonusPct;
            CurrentKnockback = currentKnockback;
            NextKnockback = nextKnockback;
        }
    }

    public readonly struct ArmorPreviewSnapshot
    {
        public readonly int CurrentLevel;
        public readonly int NextLevel;
        public readonly int MaxLevel;
        public readonly bool IsMaxLevel;
        public readonly bool HasEquippedGear;
        public readonly int EquippedPieceCount;
        public readonly int BonusHealth;
        public readonly int BonusDefense;
        public readonly float CurrentPlatingPct;
        public readonly float NextPlatingPct;
        public readonly float CurrentTotalDrPct;
        public readonly float NextTotalDrPct;
        public readonly int EffectiveHp;

        public ArmorPreviewSnapshot(
            int currentLevel,
            int nextLevel,
            int maxLevel,
            bool isMaxLevel,
            bool hasEquippedGear,
            int equippedPieceCount,
            int bonusHealth,
            int bonusDefense,
            float currentPlatingPct,
            float nextPlatingPct,
            float currentTotalDrPct,
            float nextTotalDrPct,
            int effectiveHp)
        {
            CurrentLevel = currentLevel;
            NextLevel = nextLevel;
            MaxLevel = maxLevel;
            IsMaxLevel = isMaxLevel;
            HasEquippedGear = hasEquippedGear;
            EquippedPieceCount = equippedPieceCount;
            BonusHealth = bonusHealth;
            BonusDefense = bonusDefense;
            CurrentPlatingPct = currentPlatingPct;
            NextPlatingPct = nextPlatingPct;
            CurrentTotalDrPct = currentTotalDrPct;
            NextTotalDrPct = nextTotalDrPct;
            EffectiveHp = effectiveHp;
        }
    }

    public enum UpgradeValidationStatus
    {
        Valid,
        MaxLevelReached,
        MissingPrerequisiteItem,
        InsufficientGold,
        InsufficientMaterials,
        InsufficientBossKills,
        InvalidInput
    }

    public readonly struct UpgradeValidationResult
    {
        public readonly UpgradeValidationStatus Status;
        public readonly int GoldCost;
        public readonly int GoldDeficit;
        public readonly int RequiredMaterialCount;
        public readonly int OwnedMaterialCount;
        public readonly int RequiredBossKills;
        public readonly int OwnedBossKills;

        public bool IsValid => Status == UpgradeValidationStatus.Valid;

        public UpgradeValidationResult(
            UpgradeValidationStatus status,
            int goldCost,
            int goldDeficit,
            int requiredMaterialCount,
            int ownedMaterialCount,
            int requiredBossKills,
            int ownedBossKills)
        {
            Status = status;
            GoldCost = goldCost;
            GoldDeficit = goldDeficit;
            RequiredMaterialCount = requiredMaterialCount;
            OwnedMaterialCount = ownedMaterialCount;
            RequiredBossKills = requiredBossKills;
            OwnedBossKills = ownedBossKills;
        }
    }

    /// <summary>
    /// Pure C# presenter governing Workbench stat delta calculations, blueprint definitions,
    /// material counting, auto-equip descriptor resolution, and atomic upgrade/craft validation.
    /// </summary>
    public static class WorkbenchUpgradePresenter
    {
        public static readonly EquipmentSlotType[] AllEquipmentSlots =
        {
            EquipmentSlotType.Helmet,
            EquipmentSlotType.Chest,
            EquipmentSlotType.Gloves,
            EquipmentSlotType.Pants,
            EquipmentSlotType.Boots,
            EquipmentSlotType.Necklace,
            EquipmentSlotType.Cape,
            EquipmentSlotType.Belt,
            EquipmentSlotType.Ring1,
            EquipmentSlotType.Ring2,
            EquipmentSlotType.MainWeapon,
            EquipmentSlotType.OffhandShield
        };

        private static readonly DoctrineDisplayDescriptor[] DoctrineDescriptors =
        {
            // None (0)
            new DoctrineDisplayDescriptor("UNSELECTED", "Uncommitted", "#8A94A6"),
            // SweetPotato (1)
            new DoctrineDisplayDescriptor("THE WAY OF SWEET POTATO", "Sweet Potato", "#B388FF"),
            // Taro (2)
            new DoctrineDisplayDescriptor("HARDEN MIND OF TARO", "Taro", "#4FC3F7"),
            // Corn (3)
            new DoctrineDisplayDescriptor("DEADLY ACCURACY OF CORN", "Corn", "#FFD54F")
        };

        public static readonly SetBlueprintDefinition[] SweetPotatoSetBlueprints =
        {
            new SetBlueprintDefinition("item_burrow_hood", "HELMET", "Burrow Hood", "Sweet Potato Set (1/5) — Lightweight nocturnal scout hood.", 3000, "mat_mutated_root", 5, EquipmentSlotType.Helmet),
            new SetBlueprintDefinition("item_swift_root_armor", "ARMOR", "Swift Root Armor", "Sweet Potato Set (2/5) — Fibrous root-weave cuirass.", 6000, "mat_mutated_root", 10, EquipmentSlotType.Chest),
            new SetBlueprintDefinition("item_fang_grips", "GLOVES", "Fang Grips", "Sweet Potato Set (3/5) — Reinforced tuber-fang gauntlets.", 4000, "mat_mutated_root", 6, EquipmentSlotType.Gloves),
            new SetBlueprintDefinition("item_underground_striders", "BOOTS", "Underground Striders", "Sweet Potato Set (4/5) — High-traction burrower greaves.", 4000, "mat_mutated_root", 6, EquipmentSlotType.Boots),
            new SetBlueprintDefinition("item_sweet_potato_heart", "ACCESSORY", "Sweet Potato Heart", "Sweet Potato Set (5/5) — Mutagenic core talisman.", 8000, "mat_mutated_root", 8, EquipmentSlotType.Necklace)
        };

        public static readonly LogisticsSlotDescriptor[] LogisticsSlots =
        {
            new LogisticsSlotDescriptor("KITCHEN SINK (Batch Wash)", EquipmentUpgradeEvaluator.MaxKitchenSinkLevel),
            new LogisticsSlotDescriptor("KITCHEN STOVE (Speed & Burners)", EquipmentUpgradeEvaluator.MaxKitchenStoveLevel),
            new LogisticsSlotDescriptor("BOTTLE OF WATER (Hydration)", EquipmentUpgradeEvaluator.MaxWaterBottleLevel),
            new LogisticsSlotDescriptor("PLANT WATERER (Irrigation)", EquipmentUpgradeEvaluator.MaxPlantWatererLevel),
            new LogisticsSlotDescriptor("FARMING HOE (Growth & Drops)", EquipmentUpgradeEvaluator.MaxHoeLevel)
        };

        public static int GetLogisticsUpgradeCost(int idx, int level)
        {
            if (idx == 0) return EquipmentUpgradeEvaluator.GetKitchenSinkUpgradeCost(level);
            if (idx == 1) return EquipmentUpgradeEvaluator.GetKitchenStoveUpgradeCost(level);
            if (idx == 2) return EquipmentUpgradeEvaluator.GetWaterBottleUpgradeCost(level);
            if (idx == 3) return EquipmentUpgradeEvaluator.GetPlantWatererUpgradeCost(level);
            if (idx == 4) return EquipmentUpgradeEvaluator.GetHoeUpgradeCost(level);
            return 0;
        }

        public static DoctrineDisplayDescriptor GetDoctrineDescriptor(SpecializationPath path)
        {
            int idx = (int)path;
            if (idx < 0 || idx >= DoctrineDescriptors.Length)
            {
                return DoctrineDescriptors[0];
            }

            return DoctrineDescriptors[idx];
        }

        public static string GetPathDisplayName(SpecializationPath path)
        {
            return GetDoctrineDescriptor(path).DisplayName;
        }

        public static WeaponPreviewSnapshot ComputeWeaponPreview(
            int currentLevel,
            int currentDamage,
            float currentKnockback,
            bool cornPathUnlocked,
            bool taroPathUnlocked)
        {
            int maxLv = EquipmentUpgradeEvaluator.MaxWeaponLevel;
            int clampedCur = Math.Clamp(currentLevel, 1, maxLv);
            bool isMax = clampedCur >= maxLv;
            int nextLv = Math.Min(maxLv, clampedCur + 1);

            float curBonusPct = EquipmentUpgradeEvaluator.GetWeaponDamageBonusPercent(clampedCur);
            float nextBonusPct = EquipmentUpgradeEvaluator.GetWeaponDamageBonusPercent(nextLv);
            int nextDmg = EquipmentUpgradeEvaluator.CalculateWeaponDamage(25, nextLv);
            if (cornPathUnlocked)
            {
                nextDmg = (int)MathF.Round(nextDmg * 1.25f);
            }

            float nextKb = 7f + ((nextLv - 1) * 0.75f);
            if (taroPathUnlocked)
            {
                nextKb *= 1.5f;
            }

            return new WeaponPreviewSnapshot(
                clampedCur,
                nextLv,
                maxLv,
                isMax,
                currentDamage,
                nextDmg,
                curBonusPct,
                nextBonusPct,
                currentKnockback,
                nextKb);
        }

        public static ArmorPreviewSnapshot ComputeArmorPreview(int currentLevel, in ArmorStatSnapshot snap, float damageMitigationRatio)
        {
            int maxLv = EquipmentUpgradeEvaluator.MaxArmorLevel;
            int clampedCur = Math.Clamp(currentLevel, 1, maxLv);
            bool isMax = clampedCur >= maxLv;
            int nextLv = Math.Min(maxLv, clampedCur + 1);

            bool hasGear = snap.EquippedArmorPieceCount > 0;
            float curMitPct = damageMitigationRatio * 100f;
            float nextMitPct = EquipmentUpgradeEvaluator.GetArmorMitigationRatio(nextLv) * 100f;
            float curTotalDrPct = EquipmentUpgradeEvaluator.EvaluateCombinedMitigationRatio(snap.BonusDefense, clampedCur, hasGear) * 100f;
            float nextTotalDrPct = EquipmentUpgradeEvaluator.EvaluateCombinedMitigationRatio(snap.BonusDefense, nextLv, hasGear) * 100f;
            int ehp = (int)MathF.Round(EquipmentUpgradeEvaluator.CalculateEffectiveHP(100 + snap.BonusHealth, snap.TotalMitigationRatio));

            return new ArmorPreviewSnapshot(
                clampedCur,
                nextLv,
                maxLv,
                isMax,
                hasGear,
                snap.EquippedArmorPieceCount,
                snap.BonusHealth,
                snap.BonusDefense,
                curMitPct,
                nextMitPct,
                curTotalDrPct,
                nextTotalDrPct,
                ehp);
        }

        public static UpgradeValidationResult ValidateWeaponBaseUpgrade(int currentLevel, bool hasWeapon, int nextCost, int currentGold)
        {
            if (currentLevel >= EquipmentUpgradeEvaluator.MaxWeaponLevel)
            {
                return new UpgradeValidationResult(UpgradeValidationStatus.MaxLevelReached, 0, 0, 0, 0, 0, 0);
            }

            if (!hasWeapon)
            {
                return new UpgradeValidationResult(UpgradeValidationStatus.MissingPrerequisiteItem, nextCost, 0, 0, 0, 0, 0);
            }

            if (nextCost <= 0)
            {
                return new UpgradeValidationResult(UpgradeValidationStatus.InvalidInput, nextCost, 0, 0, 0, 0, 0);
            }

            if (currentGold < nextCost)
            {
                return new UpgradeValidationResult(UpgradeValidationStatus.InsufficientGold, nextCost, nextCost - currentGold, 0, 0, 0, 0);
            }

            return new UpgradeValidationResult(UpgradeValidationStatus.Valid, nextCost, 0, 0, 0, 0, 0);
        }

        public static UpgradeValidationResult ValidateArmorBaseUpgrade(int currentLevel, bool hasArmor, int nextCost, int currentGold)
        {
            if (currentLevel >= EquipmentUpgradeEvaluator.MaxArmorLevel)
            {
                return new UpgradeValidationResult(UpgradeValidationStatus.MaxLevelReached, 0, 0, 0, 0, 0, 0);
            }

            if (!hasArmor)
            {
                return new UpgradeValidationResult(UpgradeValidationStatus.MissingPrerequisiteItem, nextCost, 0, 0, 0, 0, 0);
            }

            if (nextCost <= 0)
            {
                return new UpgradeValidationResult(UpgradeValidationStatus.InvalidInput, nextCost, 0, 0, 0, 0, 0);
            }

            if (currentGold < nextCost)
            {
                return new UpgradeValidationResult(UpgradeValidationStatus.InsufficientGold, nextCost, nextCost - currentGold, 0, 0, 0, 0);
            }

            return new UpgradeValidationResult(UpgradeValidationStatus.Valid, nextCost, 0, 0, 0, 0, 0);
        }

        public static UpgradeValidationResult ValidateSpecializationNode(
            SpecializationPath path,
            int targetNodeLevel,
            bool hasWeapon,
            int currentGold,
            int ownedMaterialCount,
            int totalBossesDefeated)
        {
            if (path == SpecializationPath.None || targetNodeLevel < 1)
            {
                return new UpgradeValidationResult(UpgradeValidationStatus.InvalidInput, 0, 0, 0, 0, 0, 0);
            }

            if (targetNodeLevel > EquipmentUpgradeEvaluator.MaxSpecializationNodeLevel)
            {
                return new UpgradeValidationResult(UpgradeValidationStatus.MaxLevelReached, 0, 0, 0, 0, 0, 0);
            }

            if (!hasWeapon)
            {
                return new UpgradeValidationResult(UpgradeValidationStatus.MissingPrerequisiteItem, 0, 0, 0, 0, 0, 0);
            }

            SpecializationNodeInfo node = EquipmentUpgradeEvaluator.GetNodeInfo(path, targetNodeLevel);
            if (node.RequiredMaterialCount > 0 && ownedMaterialCount < node.RequiredMaterialCount)
            {
                return new UpgradeValidationResult(
                    UpgradeValidationStatus.InsufficientMaterials,
                    node.GoldCost,
                    Math.Max(0, node.GoldCost - currentGold),
                    node.RequiredMaterialCount,
                    ownedMaterialCount,
                    node.RequiredBossKills,
                    totalBossesDefeated);
            }

            if (currentGold < node.GoldCost)
            {
                return new UpgradeValidationResult(
                    UpgradeValidationStatus.InsufficientGold,
                    node.GoldCost,
                    node.GoldCost - currentGold,
                    node.RequiredMaterialCount,
                    ownedMaterialCount,
                    node.RequiredBossKills,
                    totalBossesDefeated);
            }

            if (node.IsUltimate && totalBossesDefeated < node.RequiredBossKills)
            {
                return new UpgradeValidationResult(
                    UpgradeValidationStatus.InsufficientBossKills,
                    node.GoldCost,
                    0,
                    node.RequiredMaterialCount,
                    ownedMaterialCount,
                    node.RequiredBossKills,
                    totalBossesDefeated);
            }

            return new UpgradeValidationResult(
                UpgradeValidationStatus.Valid,
                node.GoldCost,
                0,
                node.RequiredMaterialCount,
                ownedMaterialCount,
                node.RequiredBossKills,
                totalBossesDefeated);
        }

        public static UpgradeValidationResult ValidateCraft(
            int goldCost,
            int currentGold,
            int requiredMaterialCount,
            int ownedMaterialCount,
            bool hasValidDependencies)
        {
            if (!hasValidDependencies || goldCost < 0 || requiredMaterialCount < 0)
            {
                return new UpgradeValidationResult(UpgradeValidationStatus.InvalidInput, goldCost, 0, requiredMaterialCount, ownedMaterialCount, 0, 0);
            }

            if (currentGold < goldCost)
            {
                return new UpgradeValidationResult(UpgradeValidationStatus.InsufficientGold, goldCost, goldCost - currentGold, requiredMaterialCount, ownedMaterialCount, 0, 0);
            }

            if (ownedMaterialCount < requiredMaterialCount)
            {
                return new UpgradeValidationResult(UpgradeValidationStatus.InsufficientMaterials, goldCost, 0, requiredMaterialCount, ownedMaterialCount, 0, 0);
            }

            return new UpgradeValidationResult(UpgradeValidationStatus.Valid, goldCost, 0, requiredMaterialCount, ownedMaterialCount, 0, 0);
        }

        public static UpgradeValidationResult ValidateTieredGoldUpgrade(int currentLevel, int maxLevel, int cost, int currentGold)
        {
            if (currentLevel >= maxLevel)
            {
                return new UpgradeValidationResult(UpgradeValidationStatus.MaxLevelReached, 0, 0, 0, 0, 0, 0);
            }

            if (cost <= 0)
            {
                return new UpgradeValidationResult(UpgradeValidationStatus.InvalidInput, cost, 0, 0, 0, 0, 0);
            }

            if (currentGold < cost)
            {
                return new UpgradeValidationResult(UpgradeValidationStatus.InsufficientGold, cost, cost - currentGold, 0, 0, 0, 0);
            }

            return new UpgradeValidationResult(UpgradeValidationStatus.Valid, cost, 0, 0, 0, 0, 0);
        }

        public static UpgradeValidationResult ValidateOverdriveArm(bool isAlreadyArmed, int totalCatalysts, int requiredCatalysts)
        {
            if (isAlreadyArmed)
            {
                return new UpgradeValidationResult(UpgradeValidationStatus.MaxLevelReached, 0, 0, requiredCatalysts, totalCatalysts, 0, 0);
            }

            if (totalCatalysts < requiredCatalysts)
            {
                return new UpgradeValidationResult(UpgradeValidationStatus.InsufficientMaterials, 0, 0, requiredCatalysts, totalCatalysts, 0, 0);
            }

            return new UpgradeValidationResult(UpgradeValidationStatus.Valid, 0, 0, requiredCatalysts, totalCatalysts, 0, 0);
        }

        public static int CountMaterialInSlots(IReadOnlyList<InventorySlot> slots, string itemId)
        {
            if (slots == null || string.IsNullOrEmpty(itemId))
            {
                return 0;
            }

            int total = 0;
            for (int i = 0; i < slots.Count; i++)
            {
                InventorySlot slot = slots[i];
                if (slot != null && !slot.IsEmpty && slot.item != null &&
                    string.Equals(slot.item.itemId, itemId, StringComparison.OrdinalIgnoreCase))
                {
                    total += slot.quantity;
                }
            }

            return total;
        }

        public static int CountAllMonsterMaterialsInSlots(IReadOnlyList<InventorySlot> slots)
        {
            if (slots == null)
            {
                return 0;
            }

            int count = 0;
            for (int i = 0; i < slots.Count; i++)
            {
                InventorySlot slot = slots[i];
                if (slot == null || slot.IsEmpty || slot.item == null)
                {
                    continue;
                }

                if (slot.item.category == ItemCategory.Material ||
                    (slot.item.itemId != null && slot.item.itemId.StartsWith("mat_", StringComparison.OrdinalIgnoreCase)))
                {
                    count += slot.quantity;
                }
            }

            return count;
        }

        /// <summary>
        /// Centralizes EquipmentItemData / Weapon auto-equip slot resolution without scattering concrete type checks.
        /// </summary>
        public static bool TryResolveAutoEquipSlot(ItemData targetItem, out EquipmentSlotType slot)
        {
            if (targetItem is EquipmentItemData eqData)
            {
                slot = eqData.slotType;
                return true;
            }

            if (targetItem != null &&
                (targetItem.category == ItemCategory.Weapon ||
                 string.Equals(targetItem.itemId, "tool_weapon_root_cleaver", StringComparison.Ordinal) ||
                 string.Equals(targetItem.itemId, "tool_weapon_corn_repeater", StringComparison.Ordinal)))
            {
                slot = EquipmentSlotType.MainWeapon;
                return true;
            }

            slot = default;
            return false;
        }
    }
}
