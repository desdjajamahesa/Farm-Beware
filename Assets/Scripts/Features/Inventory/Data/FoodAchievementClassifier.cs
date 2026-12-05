using System;
using FarmBeware.Core.Runtime;

/// <summary>
/// Pure helper classifying FoodItemData into Recovery / Stamina / Battle achievement categories
/// and scanning carried inventory food counts with zero heap allocations.
/// </summary>
public static class FoodAchievementClassifier
{
    private const string BottleOfWaterId = "food_bottle_water";

    public static AchievementFoodType Classify(FoodItemData food)
    {
        if (food == null) return AchievementFoodType.None;
        if (string.Equals(food.itemId, BottleOfWaterId, StringComparison.OrdinalIgnoreCase))
            return AchievementFoodType.None;

        if (food.foodTier == FoodTier.Large)
            return AchievementFoodType.Battle;

        bool hasRecoveryBuff = false;
        if (food.buffEffects != null)
        {
            for (int i = 0; i < food.buffEffects.Count; i++)
            {
                var buff = food.buffEffects[i];
                if (buff == null) continue;

                if (buff.buffType == BuffType.AttackDamagePercent ||
                    buff.buffType == BuffType.AttackSpeedPercent)
                {
                    return AchievementFoodType.Battle;
                }

                if (buff.buffType == BuffType.HealthRegenTick ||
                    buff.buffType == BuffType.HealthRegenPercent ||
                    buff.buffType == BuffType.MaxHealthPercent)
                {
                    hasRecoveryBuff = true;
                }
            }
        }

        if (food.healAmount > 0 || hasRecoveryBuff)
            return AchievementFoodType.Recovery;

        return AchievementFoodType.Stamina;
    }

    public static bool IsBattleFood(FoodItemData food) => Classify(food) == AchievementFoodType.Battle;

    public static void CountCarriedFoods(InventoryComponent inventory, out int distinctFoodTypes, out int totalFoodCount)
    {
        distinctFoodTypes = 0;
        totalFoodCount = 0;
        if (inventory == null || inventory.slots == null) return;

        int typeMask = 0;
        for (int i = 0; i < inventory.slots.Count; i++)
        {
            var slot = inventory.slots[i];
            if (slot == null || slot.IsEmpty || slot.item == null) continue;
            if (!(slot.item is FoodItemData food)) continue;

            AchievementFoodType foodType = Classify(food);
            if (foodType == AchievementFoodType.None) continue;

            totalFoodCount += slot.quantity > 0 ? slot.quantity : 1;
            int bit = 1 << ((int)foodType - 1);
            if ((typeMask & bit) == 0)
            {
                typeMask |= bit;
                distinctFoodTypes++;
            }
        }
    }
}
