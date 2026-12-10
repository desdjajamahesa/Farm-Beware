using System;
using System.Collections.Generic;
using FarmBeware.Core.Runtime;

namespace FeaturesEconomy.Core
{
    /// <summary>
    /// Normalized read-only projection of an ItemData instance so shop UI and catalog logic
    /// do not scatter concrete subtype checks across MonoBehaviour methods.
    /// </summary>
    public readonly struct ShopItemDescriptor
    {
        public readonly ItemData Item;
        public readonly string ItemId;
        public readonly string ItemName;
        public readonly string Description;
        public readonly ItemCategory Category;
        public readonly ItemData.ItemType ItemType;
        public readonly int BuyPrice;
        public readonly int SellPrice;
        public readonly int MaxStack;
        public readonly bool CanSell;
        public readonly bool IsDirty;
        public readonly bool IsDish;
        public readonly bool IsEquipment;
        public readonly bool IsTool;
        public readonly int UnlockDay;
        public readonly EquipmentSlotType EquipmentSlot;
        public readonly int BonusHealth;
        public readonly int BonusDefense;
        public readonly float BonusMoveSpeed;
        public readonly float BonusAttackSpeed;
        public readonly float BonusCriticalChance;
        public readonly bool IsWeaponOrArmor;
        public readonly bool HasEquippedSlot;
        public readonly EquipmentSlotType EffectiveEquipmentSlot;

        public ShopItemDescriptor(
            ItemData item,
            string itemId,
            string itemName,
            string description,
            ItemCategory category,
            ItemData.ItemType itemType,
            int buyPrice,
            int sellPrice,
            int maxStack,
            bool canSell,
            bool isDirty,
            bool isDish,
            bool isEquipment,
            bool isTool,
            int unlockDay,
            EquipmentSlotType equipmentSlot,
            int bonusHealth,
            int bonusDefense,
            float bonusMoveSpeed,
            float bonusAttackSpeed,
            float bonusCriticalChance,
            bool isWeaponOrArmor,
            bool hasEquippedSlot,
            EquipmentSlotType effectiveEquipmentSlot)
        {
            Item = item;
            ItemId = itemId;
            ItemName = itemName;
            Description = description;
            Category = category;
            ItemType = itemType;
            BuyPrice = buyPrice;
            SellPrice = sellPrice;
            MaxStack = maxStack;
            CanSell = canSell;
            IsDirty = isDirty;
            IsDish = isDish;
            IsEquipment = isEquipment;
            IsTool = isTool;
            UnlockDay = unlockDay;
            EquipmentSlot = equipmentSlot;
            BonusHealth = bonusHealth;
            BonusDefense = bonusDefense;
            BonusMoveSpeed = bonusMoveSpeed;
            BonusAttackSpeed = bonusAttackSpeed;
            BonusCriticalChance = bonusCriticalChance;
            IsWeaponOrArmor = isWeaponOrArmor;
            HasEquippedSlot = hasEquippedSlot;
            EffectiveEquipmentSlot = effectiveEquipmentSlot;
        }
    }

    public enum BuyValidationStatus
    {
        Valid,
        InvalidInput,
        LockedUntilDay,
        InsufficientFunds,
        BackpackFull
    }

    public readonly struct BuyValidationResult
    {
        public readonly BuyValidationStatus Status;
        public readonly int Quantity;
        public readonly int TotalCost;
        public readonly int UnlockDay;

        public bool IsValid => Status == BuyValidationStatus.Valid;

        public BuyValidationResult(BuyValidationStatus status, int quantity, int totalCost, int unlockDay)
        {
            Status = status;
            Quantity = quantity;
            TotalCost = totalCost;
            UnlockDay = unlockDay;
        }
    }

    public enum SellValidationStatus
    {
        Valid,
        InvalidInput,
        UnsellableKeyItem,
        NothingOwned
    }

    public readonly struct SellValidationResult
    {
        public readonly SellValidationStatus Status;
        public readonly int ClampedQuantity;
        public readonly int UnitPrice;
        public readonly int TotalEarnedGold;

        public bool IsValid => Status == SellValidationStatus.Valid;

        public SellValidationResult(SellValidationStatus status, int clampedQuantity, int unitPrice, int totalEarnedGold)
        {
            Status = status;
            ClampedQuantity = clampedQuantity;
            UnitPrice = unitPrice;
            TotalEarnedGold = totalEarnedGold;
        }
    }

    /// <summary>
    /// Pure C# catalog, category filter, item classification, and buy/sell validation rules for MerchantShopUI.
    /// </summary>
    public static class MerchantCatalogPresenter
    {
        private static readonly HashSet<int> CampaignBossDays = new HashSet<int>
        {
            40, 45, 50, 55, 60, 70, 75, 78, 80, 82, 85, 86, 90, 92, 95, 96, 100
        };

        private static readonly HashSet<string> UnsellableKeyItemIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "tool_hoe",
            "tool_plant_waterer",
            "tool_weapon_root_cleaver",
            "tool_weapon_corn_repeater",
            "food_bottle_water",
            "dummysword"
        };

        private static readonly HashSet<string> SpecialWeaponItemIds = new HashSet<string>(StringComparer.Ordinal)
        {
            "tool_weapon_root_cleaver",
            "tool_weapon_corn_repeater"
        };

        private static readonly Func<ShopItemDescriptor, bool>[] FilterPredicates =
        {
            // ShopCategoryFilter.All (0)
            static (ShopItemDescriptor d) => true,
            // ShopCategoryFilter.WeaponsAndArmor (1)
            static (ShopItemDescriptor d) => d.IsWeaponOrArmor,
            // ShopCategoryFilter.Seeds (2)
            static (ShopItemDescriptor d) => d.Category == ItemCategory.Seed,
            // ShopCategoryFilter.Supplies (3)
            static (ShopItemDescriptor d) => !d.IsWeaponOrArmor && d.Category != ItemCategory.Seed
        };

        /// <summary>
        /// Centralizes concrete ItemData subclass inspection into a single normalized descriptor.
        /// </summary>
        public static ShopItemDescriptor Describe(ItemData item)
        {
            if (item == null)
            {
                return default;
            }

            string id = item.itemId ?? string.Empty;
            bool isDish = item is FoodItemData food && food.foodCategory == ItemData.FoodCategory.Dish;
            bool isTool = item is ToolItemData;

            bool isEquipment = false;
            int unlockDay = 1;
            EquipmentSlotType eqSlot = EquipmentSlotType.Chest;
            int bonusHp = 0;
            int bonusDef = 0;
            float bonusSpd = 0f;
            float bonusAtkSpd = 0f;
            float bonusCrit = 0f;

            if (item is EquipmentItemData eq)
            {
                isEquipment = true;
                unlockDay = eq.unlockDay < 1 ? 1 : eq.unlockDay;
                eqSlot = eq.slotType;
                bonusHp = eq.bonusHealth;
                bonusDef = eq.bonusDefense;
                bonusSpd = eq.bonusMoveSpeed;
                bonusAtkSpd = eq.bonusAttackSpeed;
                bonusCrit = eq.bonusCriticalChance;
            }

            bool isWeapon = item.category == ItemCategory.Weapon || SpecialWeaponItemIds.Contains(id);
            bool isWeaponOrArmor = isEquipment || isWeapon;
            EquipmentSlotType effectiveSlot = isEquipment ? eqSlot : EquipmentSlotType.MainWeapon;

            return new ShopItemDescriptor(
                item: item,
                itemId: id,
                itemName: item.itemName ?? string.Empty,
                description: item.description ?? string.Empty,
                category: item.category,
                itemType: item.type,
                buyPrice: item.buyPrice,
                sellPrice: item.sellPrice,
                maxStack: item.maxStack,
                canSell: item.canSell,
                isDirty: item.isDirty,
                isDish: isDish,
                isEquipment: isEquipment,
                isTool: isTool,
                unlockDay: unlockDay,
                equipmentSlot: eqSlot,
                bonusHealth: bonusHp,
                bonusDefense: bonusDef,
                bonusMoveSpeed: bonusSpd,
                bonusAttackSpeed: bonusAtkSpd,
                bonusCriticalChance: bonusCrit,
                isWeaponOrArmor: isWeaponOrArmor,
                hasEquippedSlot: isWeaponOrArmor,
                effectiveEquipmentSlot: effectiveSlot);
        }

        public static bool IsCampaignBossDay(int day)
        {
            return CampaignBossDays.Contains(day);
        }

        public static bool IsEquipmentUnlockedOnDay(int unlockDay, int currentDay)
        {
            int normalizedDay = currentDay < 1 ? 1 : currentDay;
            int normalizedUnlock = unlockDay < 1 ? 1 : unlockDay;
            return normalizedDay >= normalizedUnlock;
        }

        public static bool IsSellableShopCustomStockItem(ItemData item)
        {
            if (item == null)
            {
                return false;
            }

            ShopItemDescriptor descriptor = Describe(item);
            return !descriptor.IsDish;
        }

        public static bool IsShopCatalogEligible(ItemData item)
        {
            if (item == null)
            {
                return false;
            }

            ShopItemDescriptor d = Describe(item);
            if (d.IsDirty || d.ItemId.Contains("dirty"))
            {
                return false;
            }

            if (d.BuyPrice <= 0)
            {
                return false;
            }

            if (string.Equals(d.ItemId, "dummysword", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (d.Category == ItemCategory.MonsterDrop || d.IsDish)
            {
                return false;
            }

            if (d.Category == ItemCategory.Seed ||
                d.Category == ItemCategory.Material ||
                string.Equals(d.ItemId, "food_bottle_water", StringComparison.Ordinal) ||
                d.Category == ItemCategory.Weapon ||
                d.Category == ItemCategory.Tool ||
                d.IsEquipment ||
                d.Category != ItemCategory.Crop)
            {
                return true;
            }

            return false;
        }

        public static bool CanPurchaseItem(ItemData item, int currentDay)
        {
            if (item == null)
            {
                return false;
            }

            ShopItemDescriptor d = Describe(item);
            if (d.BuyPrice <= 0)
            {
                return false;
            }

            if (d.IsEquipment && !IsEquipmentUnlockedOnDay(d.UnlockDay, currentDay))
            {
                return false;
            }

            return true;
        }

        public static bool IsUnsellableKeyItem(ItemData item)
        {
            if (item == null)
            {
                return true;
            }

            ShopItemDescriptor d = Describe(item);
            if (!d.CanSell || d.SellPrice <= 0 || d.IsTool)
            {
                return true;
            }

            if (d.Category == ItemCategory.Tool ||
                d.Category == ItemCategory.Weapon ||
                d.Category == ItemCategory.Trophy ||
                d.ItemType == ItemData.ItemType.Tool ||
                d.ItemType == ItemData.ItemType.Trophy)
            {
                return true;
            }

            return UnsellableKeyItemIds.Contains(d.ItemId);
        }

        public static bool MatchesFilter(ItemData item, MerchantShopUI.ShopCategoryFilter filter)
        {
            if (item == null)
            {
                return false;
            }

            ShopItemDescriptor d = Describe(item);
            int idx = (int)filter;
            if (idx < 0 || idx >= FilterPredicates.Length)
            {
                return true;
            }

            return FilterPredicates[idx](d);
        }

        public static bool ShowsLandDeedForFilter(MerchantShopUI.ShopCategoryFilter filter)
        {
            return filter == MerchantShopUI.ShopCategoryFilter.All ||
                   filter == MerchantShopUI.ShopCategoryFilter.Supplies;
        }

        public static void FilterCatalog(
            IReadOnlyList<ItemData> source,
            MerchantShopUI.ShopCategoryFilter filter,
            int currentDay,
            List<ItemData> results)
        {
            if (results == null)
            {
                return;
            }

            results.Clear();
            if (source == null)
            {
                return;
            }

            for (int i = 0; i < source.Count; i++)
            {
                ItemData item = source[i];
                if (!CanPurchaseItem(item, currentDay))
                {
                    continue;
                }

                if (!MatchesFilter(item, filter))
                {
                    continue;
                }

                results.Add(item);
            }
        }

        public static int CountOwnedInSlots(IReadOnlyList<InventorySlot> slots, ItemData item)
        {
            if (slots == null || item == null)
            {
                return 0;
            }

            int count = 0;
            for (int i = 0; i < slots.Count; i++)
            {
                InventorySlot slot = slots[i];
                if (slot != null && !slot.IsEmpty && ReferenceEquals(slot.item, item))
                {
                    count += slot.quantity;
                }
            }

            return count;
        }

        public static void AggregateSellableItems(
            IReadOnlyList<InventorySlot> slots,
            Dictionary<ItemData, int> destination)
        {
            if (destination == null)
            {
                return;
            }

            destination.Clear();
            if (slots == null)
            {
                return;
            }

            for (int i = 0; i < slots.Count; i++)
            {
                InventorySlot slot = slots[i];
                if (slot == null || slot.IsEmpty || slot.item == null)
                {
                    continue;
                }

                if (IsUnsellableKeyItem(slot.item))
                {
                    continue;
                }

                if (destination.TryGetValue(slot.item, out int existing))
                {
                    destination[slot.item] = existing + slot.quantity;
                }
                else
                {
                    destination[slot.item] = slot.quantity;
                }
            }
        }

        public static BuyValidationResult ValidateBuy(
            ItemData item,
            int requestedQuantity,
            int currentDay,
            int playerGold,
            bool canAddFully)
        {
            if (item == null || requestedQuantity <= 0 || item.buyPrice <= 0)
            {
                return new BuyValidationResult(BuyValidationStatus.InvalidInput, 0, 0, 1);
            }

            ShopItemDescriptor d = Describe(item);
            if (d.IsEquipment && !IsEquipmentUnlockedOnDay(d.UnlockDay, currentDay))
            {
                return new BuyValidationResult(BuyValidationStatus.LockedUntilDay, 0, 0, d.UnlockDay);
            }

            int totalCost = ShopPricingFormatter.CalculateTotalCost(d.BuyPrice, requestedQuantity);
            if (playerGold < totalCost)
            {
                return new BuyValidationResult(BuyValidationStatus.InsufficientFunds, requestedQuantity, totalCost, d.UnlockDay);
            }

            if (!canAddFully)
            {
                return new BuyValidationResult(BuyValidationStatus.BackpackFull, requestedQuantity, totalCost, d.UnlockDay);
            }

            return new BuyValidationResult(BuyValidationStatus.Valid, requestedQuantity, totalCost, d.UnlockDay);
        }

        public static SellValidationResult ValidateSell(
            ItemData item,
            int requestedQuantity,
            int ownedQuantity,
            int unitPrice)
        {
            if (item == null || requestedQuantity <= 0)
            {
                return new SellValidationResult(SellValidationStatus.InvalidInput, 0, 0, 0);
            }

            if (IsUnsellableKeyItem(item))
            {
                return new SellValidationResult(SellValidationStatus.UnsellableKeyItem, 0, 0, 0);
            }

            if (ownedQuantity <= 0)
            {
                return new SellValidationResult(SellValidationStatus.NothingOwned, 0, 0, 0);
            }

            int clampedQuantity = requestedQuantity < ownedQuantity ? requestedQuantity : ownedQuantity;
            int resolvedUnitPrice = ShopPricingFormatter.ResolveSellUnitPrice(
                unitPrice,
                item.sellPrice,
                item.isDirty);
            int totalEarned = ShopPricingFormatter.CalculateTotalCost(resolvedUnitPrice, clampedQuantity);

            return new SellValidationResult(
                SellValidationStatus.Valid,
                clampedQuantity,
                resolvedUnitPrice,
                totalEarned);
        }
    }
}
