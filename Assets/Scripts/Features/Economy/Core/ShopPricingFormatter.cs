using System;
using System.Text;

namespace FeaturesEconomy.Core
{
    /// <summary>
    /// Stateless, zero-GC-friendly pricing and rich-text formatting helpers for the Merchant Shop.
    /// </summary>
    public static class ShopPricingFormatter
    {
        public const float DirtySellMultiplier = 0.5f;
        public const int DefaultFallbackSellPrice = 50;

        /// <summary>
        /// Applies the 50% dirty-crop penalty, clamping valid positive prices to at least 1 G.
        /// </summary>
        public static int ApplyDirtyDiscount(int baseUnitPrice, bool isDirty)
        {
            if (baseUnitPrice <= 0)
            {
                return 0;
            }

            if (!isDirty)
            {
                return baseUnitPrice;
            }

            int discounted = (int)Math.Round(baseUnitPrice * (double)DirtySellMultiplier, MidpointRounding.ToEven);
            return discounted > 1 ? discounted : 1;
        }

        /// <summary>
        /// Resolves the final unit sell price, using the market rate when available or a safe fallback otherwise.
        /// </summary>
        public static int ResolveSellUnitPrice(
            int marketUnitPrice,
            int itemSellPrice,
            bool isDirty,
            bool applyDirtyDiscountOnFallback = false)
        {
            if (marketUnitPrice > 0)
            {
                return marketUnitPrice;
            }

            int rawFallback = itemSellPrice > 0 ? itemSellPrice : DefaultFallbackSellPrice;
            return applyDirtyDiscountOnFallback ? ApplyDirtyDiscount(rawFallback, isDirty) : rawFallback;
        }

        /// <summary>
        /// Calculates total transaction gold for a positive unit price and quantity, clamped safely to int.MaxValue.
        /// </summary>
        public static int CalculateTotalCost(int unitPrice, int quantity)
        {
            if (unitPrice <= 0 || quantity <= 0)
            {
                return 0;
            }

            long total = (long)unitPrice * quantity;
            return total > int.MaxValue ? int.MaxValue : (int)total;
        }

        /// <summary>
        /// Returns true when the player has enough gold for the requested positive quantity.
        /// </summary>
        public static bool CanAfford(int playerGold, int unitPrice, int quantity)
        {
            if (unitPrice <= 0 || quantity <= 0)
            {
                return false;
            }

            return playerGold >= CalculateTotalCost(unitPrice, quantity);
        }

        public static string FormatGoldBalance(int gold)
        {
            return $"Gold: <color=#FFD700>{gold:N0} G</color>";
        }

        public static string FormatBuy1Label(bool canAfford)
        {
            return canAfford ? "Buy 1" : "No Gold";
        }

        public static string FormatBuy5Label(bool canAfford, int cost5)
        {
            return canAfford ? "Buy 5" : $"Buy 5 ({cost5}G)";
        }

        public static string FormatSellAllLabel(int totalGain)
        {
            return $"Sell All (+{totalGain:N0}G)";
        }

        public static string FormatLandDeedButtonLabel(bool isMax, bool canAfford, int cost)
        {
            if (isMax)
            {
                return "MAX PLOTS";
            }

            return canAfford ? "Purchase Deed" : $"Need {cost:N0}G";
        }

        public static string FormatSellRowInfo(string itemName, int ownedCount, int unitPrice)
        {
            string safeName = string.IsNullOrEmpty(itemName) ? "Item" : itemName;
            return $"<b>{safeName}</b>  <color=#00E5FF>(x{ownedCount} in bag)</color>\n<color=#98FB98>+{unitPrice:N0} G (Market Rate)</color>";
        }

        public static string FormatBuyRowInfo(in ShopItemDescriptor descriptor, int ownedCount, bool isEquipped)
        {
            string itemName = string.IsNullOrEmpty(descriptor.ItemName) ? "Item" : descriptor.ItemName;
            string equippedBadge = isEquipped ? " <color=#38C773>[EQUIPPED]</color>" : string.Empty;
            string inBagColor = ownedCount > 0 ? "#00E5FF" : "#8B949E";
            string inBagBadge = $"  <color={inBagColor}>(x{ownedCount} in bag)</color>";

            if (descriptor.IsEquipment)
            {
                string stats = FormatEquipmentStats(in descriptor);
                string slotLabel = descriptor.EquipmentSlot.ToString().ToUpperInvariant();
                return $"<b>{itemName}</b> <color=#F5AE2E>[{slotLabel}]</color>{equippedBadge}{inBagBadge}\n<color=#FFD700>{descriptor.BuyPrice:N0} G</color>  <size=11><color=#A0AAB8>{stats}</color></size>";
            }

            if (string.Equals(descriptor.ItemId, "tool_weapon_root_cleaver", StringComparison.Ordinal))
            {
                return $"<b>{itemName}</b> <color=#4FC3F7>[MELEE WEAPON]</color>{equippedBadge}{inBagBadge}\n<color=#FFD700>{descriptor.BuyPrice:N0} G</color>  <size=11><color=#A0AAB8>25 Base Dmg | 3-Hit Combo | Night Auto-Wield</color></size>";
            }

            if (string.Equals(descriptor.ItemId, "tool_weapon_corn_repeater", StringComparison.Ordinal))
            {
                return $"<b>{itemName}</b> <color=#FFD54F>[RANGED WEAPON]</color>{equippedBadge}{inBagBadge}\n<color=#FFD700>{descriptor.BuyPrice:N0} G</color>  <size=11><color=#A0AAB8>22 Base Dmg | Cursor-Aimed 3D Slingshot</color></size>";
            }

            string desc = descriptor.Description ?? string.Empty;
            return $"<b>{itemName}</b>{equippedBadge}{inBagBadge}\n<color=#FFD700>{descriptor.BuyPrice:N0} G</color>  <size=12><color=#8B949E>{desc}</color></size>";
        }

        private static string FormatEquipmentStats(in ShopItemDescriptor descriptor)
        {
            var sb = new StringBuilder(64);
            if (descriptor.BonusHealth > 0)
            {
                sb.Append("HP +").Append(descriptor.BonusHealth).Append(' ');
            }

            if (descriptor.BonusDefense > 0)
            {
                sb.Append("DEF +").Append(descriptor.BonusDefense).Append(' ');
            }

            if (descriptor.BonusMoveSpeed > 0f)
            {
                sb.Append("SPD +").Append((descriptor.BonusMoveSpeed * 100f).ToString("F0")).Append("% ");
            }

            if (descriptor.BonusAttackSpeed > 0f)
            {
                sb.Append("ATK SPD +").Append((descriptor.BonusAttackSpeed * 100f).ToString("F0")).Append("% ");
            }

            if (descriptor.BonusCriticalChance > 0f)
            {
                sb.Append("CRIT +").Append((descriptor.BonusCriticalChance * 100f).ToString("F0")).Append("% ");
            }

            return sb.ToString().TrimEnd();
        }
    }
}
