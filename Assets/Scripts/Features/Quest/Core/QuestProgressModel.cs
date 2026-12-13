using System;
using System.Collections.Generic;

namespace FarmBeware.Logic.Quests
{
    public enum QuestStage
    {
        // Side Quest 1: First Steps (Planting Quest)
        GatheringSupplies = 0,
        PlantingCrop = 1,
        WateringCrop = 2,
        Completed = 3,

        // Side Quest 2: Home Cooking (Cooking Quest)
        EnterKitchen = 4,
        RetrieveIngredients = 5,
        CookStew = 6,
        ConsumeDish = 7,
        CookingQuestCompleted = 8
    }

    /// <summary>
    /// Pure C# POCO model representing onboarding side quests:
    /// 1. First Steps: Gathering tools, tilling soil, planting & watering sweet potatoes.
    /// 2. Home Cooking: Entering kitchen, taking Taro & Coconut from refrigerator, cooking Taro Coconut Stew, and eating/drinking.
    /// Manages requirement evaluation with zero Unity lifecycle dependencies and zero heap allocations during evaluation.
    /// </summary>
    public class QuestProgressModel
    {
        public const string QuestIdFirstSteps = "sidequest_first_steps";
        public const string QuestTitleFirstSteps = "First Steps";

        public const string QuestIdHomeCooking = "sidequest_home_cooking";
        public const string QuestTitleHomeCooking = "Home Cooking";

        public const string QuestId = QuestIdFirstSteps;
        public const string QuestTitle = QuestTitleFirstSteps;

        public const string ItemIdHoe = "tool_hoe";
        public const string ItemIdPlantWaterer = "tool_plant_waterer";
        public const string ItemIdWaterBottle = "food_bottle_water";
        public const string ItemIdSweetPotatoSeed = "seed_sweet_potato";

        public const string ItemIdTaro = "crop_taro";
        public const string ItemIdCoconut = "mat_coconut";
        public const string ItemIdTaroCoconutStew = "food_taro_coconut_stew";

        public QuestStage CurrentStage { get; private set; } = QuestStage.GatheringSupplies;

        // Quest 1: First Steps State
        public bool HasHoe { get; private set; }
        public bool HasPlantWaterer { get; private set; }
        public bool HasWaterBottle { get; private set; }
        public bool HasSweetPotatoSeed { get; private set; }

        public bool HasPlantedCrop { get; private set; }
        public bool HasWateredCrop { get; private set; }

        public int PlantedCount { get; private set; } = 0;
        public int WateredCount { get; private set; } = 0;

        public bool IsAllSuppliesGathered => HasHoe && HasPlantWaterer && HasWaterBottle && HasSweetPotatoSeed;
        public bool IsCompleted => CurrentStage == QuestStage.Completed || CurrentStage == QuestStage.CookingQuestCompleted;

        // Quest 2: Home Cooking State
        public bool HasEnteredKitchen { get; private set; }
        public bool HasTaro { get; private set; }
        public bool HasCoconut { get; private set; }
        public bool HasCookedStew { get; private set; }
        public bool HasConsumedStew { get; private set; }

        public bool IsAllCookingIngredientsGathered => HasTaro && HasCoconut;
        public bool IsCookingQuest => CurrentStage >= QuestStage.EnterKitchen;

        public event Action OnStateChanged;

        /// <summary>
        /// Advances stages monotonically forward across out-of-order milestone completion.
        /// </summary>
        private void CascadeStages()
        {
            if (CurrentStage == QuestStage.GatheringSupplies && IsAllSuppliesGathered)
            {
                CurrentStage = QuestStage.PlantingCrop;
            }

            if (CurrentStage == QuestStage.PlantingCrop && (HasPlantedCrop || PlantedCount > 0))
            {
                HasPlantedCrop = true;
                CurrentStage = QuestStage.WateringCrop;
            }

            if (CurrentStage == QuestStage.WateringCrop && ((PlantedCount > 0 && WateredCount >= PlantedCount) || HasWateredCrop))
            {
                HasWateredCrop = true;
                CurrentStage = QuestStage.Completed;
            }

            if (CurrentStage == QuestStage.EnterKitchen && (HasEnteredKitchen || HasCookedStew || HasConsumedStew))
            {
                HasEnteredKitchen = true;
                CurrentStage = QuestStage.RetrieveIngredients;
            }

            if (CurrentStage == QuestStage.RetrieveIngredients && (IsAllCookingIngredientsGathered || HasCookedStew || HasConsumedStew))
            {
                if (HasCookedStew || HasConsumedStew)
                {
                    HasTaro = true;
                    HasCoconut = true;
                }
                CurrentStage = QuestStage.CookStew;
            }

            if (CurrentStage == QuestStage.CookStew && (HasCookedStew || HasConsumedStew))
            {
                HasCookedStew = true;
                CurrentStage = QuestStage.ConsumeDish;
            }

            if (CurrentStage == QuestStage.ConsumeDish && HasConsumedStew)
            {
                CurrentStage = QuestStage.CookingQuestCompleted;
            }
        }

        /// <summary>
        /// Transitions from First Steps to Home Cooking side quest.
        /// </summary>
        public bool AdvanceToCookingQuest()
        {
            if (CurrentStage == QuestStage.Completed)
            {
                CurrentStage = QuestStage.EnterKitchen;
                CascadeStages();
                OnStateChanged?.Invoke();
                return true;
            }
            return false;
        }

        /// <summary>
        /// Called when the player steps inside the kitchen area.
        /// </summary>
        public bool OnEnteredKitchen()
        {
            if (CurrentStage == QuestStage.CookingQuestCompleted) return false;

            bool prevEntered = HasEnteredKitchen;
            QuestStage prevStage = CurrentStage;

            HasEnteredKitchen = true;
            CascadeStages();

            if (!prevEntered || prevStage != CurrentStage)
            {
                OnStateChanged?.Invoke();
                return true;
            }
            return false;
        }

        /// <summary>
        /// Called when the player cooks or collects Taro Coconut Stew Bowl.
        /// </summary>
        public bool OnStewCooked()
        {
            if (CurrentStage == QuestStage.CookingQuestCompleted) return false;

            bool prevCooked = HasCookedStew;
            bool prevTaro = HasTaro;
            bool prevCoconut = HasCoconut;
            QuestStage prevStage = CurrentStage;

            HasCookedStew = true;
            if (CurrentStage >= QuestStage.RetrieveIngredients)
            {
                HasEnteredKitchen = true;
                HasTaro = true;
                HasCoconut = true;
            }
            CascadeStages();

            if (!prevCooked || !prevTaro || !prevCoconut || prevStage != CurrentStage)
            {
                OnStateChanged?.Invoke();
                return true;
            }
            return false;
        }

        /// <summary>
        /// Called when the player double-clicks the dish to eat and drink.
        /// </summary>
        public bool OnDishConsumed(string itemId)
        {
            if (CurrentStage == QuestStage.CookingQuestCompleted || !IsStewMatch(itemId)) return false;

            bool prevConsumed = HasConsumedStew;
            bool prevCooked = HasCookedStew;
            QuestStage prevStage = CurrentStage;

            HasCookedStew = true;
            HasConsumedStew = true;
            if (CurrentStage >= QuestStage.RetrieveIngredients)
            {
                HasEnteredKitchen = true;
                HasTaro = true;
                HasCoconut = true;
            }
            CascadeStages();

            if (!prevConsumed || !prevCooked || prevStage != CurrentStage)
            {
                OnStateChanged?.Invoke();
                return true;
            }
            return false;
        }

        private void ClassifyInventoryItem(
            string id,
            ref bool foundHoe,
            ref bool foundWaterer,
            ref bool foundBottle,
            ref bool foundSeed,
            ref bool foundTaro,
            ref bool foundCoconut,
            ref bool foundStew)
        {
            if (IsHoeMatch(id))
            {
                foundHoe = true;
            }
            else if (IsPlantWatererMatch(id))
            {
                foundWaterer = true;
            }
            else if (IsWaterBottleMatch(id))
            {
                foundBottle = true;
            }
            else if (IsSweetPotatoSeedMatch(id))
            {
                foundSeed = true;
            }
            else if (IsTaroMatch(id))
            {
                foundTaro = true;
            }
            else if (IsCoconutMatch(id))
            {
                foundCoconut = true;
            }
            else if (IsStewMatch(id))
            {
                foundStew = true;
            }
        }

        private bool FinalizeInventoryEvaluation(
            bool foundHoe,
            bool foundWaterer,
            bool foundBottle,
            bool foundSeed,
            bool foundTaro,
            bool foundCoconut,
            bool foundStew)
        {
            bool hadHoe = HasHoe;
            bool hadWaterer = HasPlantWaterer;
            bool hadBottle = HasWaterBottle;
            bool hadSeed = HasSweetPotatoSeed;
            bool hadTaro = HasTaro;
            bool hadCoconut = HasCoconut;
            bool hadCookedStew = HasCookedStew;
            QuestStage previousStage = CurrentStage;

            // Preserve monotonic milestones from already-planted/watered crops or previously cooked/consumed dishes.
            HasHoe = foundHoe || HasPlantedCrop || PlantedCount > 0 || CurrentStage >= QuestStage.PlantingCrop;
            HasPlantWaterer = foundWaterer || HasWateredCrop || WateredCount > 0 || CurrentStage >= QuestStage.PlantingCrop;
            HasWaterBottle = foundBottle || CurrentStage >= QuestStage.PlantingCrop;
            HasSweetPotatoSeed = foundSeed || HasPlantedCrop || PlantedCount > 0 || CurrentStage >= QuestStage.PlantingCrop;

            HasCookedStew = hadCookedStew || foundStew || HasConsumedStew || CurrentStage >= QuestStage.ConsumeDish;
            HasTaro = foundTaro || HasCookedStew || HasConsumedStew || CurrentStage >= QuestStage.CookStew;
            HasCoconut = foundCoconut || HasCookedStew || HasConsumedStew || CurrentStage >= QuestStage.CookStew;

            CascadeStages();

            bool changed = (hadHoe != HasHoe) || (hadWaterer != HasPlantWaterer) ||
                           (hadBottle != HasWaterBottle) || (hadSeed != HasSweetPotatoSeed) ||
                           (hadTaro != HasTaro) || (hadCoconut != HasCoconut) ||
                           (hadCookedStew != HasCookedStew) ||
                           (previousStage != CurrentStage);

            if (changed)
            {
                OnStateChanged?.Invoke();
            }

            return changed;
        }

        /// <summary>
        /// Evaluates the player's current item collection against quest requirements using zero-allocation indexing.
        /// </summary>
        public bool EvaluateInventory(IReadOnlyList<string> itemIds)
        {
            if (CurrentStage == QuestStage.CookingQuestCompleted) return false;

            bool foundHoe = false;
            bool foundWaterer = false;
            bool foundBottle = false;
            bool foundSeed = false;
            bool foundTaro = false;
            bool foundCoconut = false;
            bool foundStew = false;

            if (itemIds != null)
            {
                int count = itemIds.Count;
                for (int i = 0; i < count; i++)
                {
                    string rawId = itemIds[i];
                    if (string.IsNullOrEmpty(rawId)) continue;
                    ClassifyInventoryItem(
                        rawId.Trim(),
                        ref foundHoe,
                        ref foundWaterer,
                        ref foundBottle,
                        ref foundSeed,
                        ref foundTaro,
                        ref foundCoconut,
                        ref foundStew);
                }
            }

            return FinalizeInventoryEvaluation(
                foundHoe,
                foundWaterer,
                foundBottle,
                foundSeed,
                foundTaro,
                foundCoconut,
                foundStew);
        }

        /// <summary>
        /// Evaluates the player's current item collection against the required starter tools with zero boxing.
        /// </summary>
        public bool EvaluateInventory(List<string> itemIds)
        {
            return EvaluateInventory((IReadOnlyList<string>)itemIds);
        }

        /// <summary>
        /// Evaluates the player's current item collection against the required starter tools.
        /// </summary>
        public bool EvaluateInventory(IEnumerable<string> itemIds)
        {
            if (itemIds is IReadOnlyList<string> readOnlyList)
            {
                return EvaluateInventory(readOnlyList);
            }

            if (CurrentStage == QuestStage.CookingQuestCompleted) return false;

            bool foundHoe = false;
            bool foundWaterer = false;
            bool foundBottle = false;
            bool foundSeed = false;
            bool foundTaro = false;
            bool foundCoconut = false;
            bool foundStew = false;

            if (itemIds is IList<string> list)
            {
                int count = list.Count;
                for (int i = 0; i < count; i++)
                {
                    string rawId = list[i];
                    if (string.IsNullOrEmpty(rawId)) continue;
                    ClassifyInventoryItem(
                        rawId.Trim(),
                        ref foundHoe,
                        ref foundWaterer,
                        ref foundBottle,
                        ref foundSeed,
                        ref foundTaro,
                        ref foundCoconut,
                        ref foundStew);
                }
            }
            else if (itemIds != null)
            {
                foreach (var rawId in itemIds)
                {
                    if (string.IsNullOrEmpty(rawId)) continue;
                    ClassifyInventoryItem(
                        rawId.Trim(),
                        ref foundHoe,
                        ref foundWaterer,
                        ref foundBottle,
                        ref foundSeed,
                        ref foundTaro,
                        ref foundCoconut,
                        ref foundStew);
                }
            }

            return FinalizeInventoryEvaluation(
                foundHoe,
                foundWaterer,
                foundBottle,
                foundSeed,
                foundTaro,
                foundCoconut,
                foundStew);
        }

        /// <summary>
        /// Called when a crop has been sown.
        /// </summary>
        public bool OnCropPlanted(string seedItemId)
        {
            if (CurrentStage >= QuestStage.Completed) return false;

            if (IsSweetPotatoSeedMatch(seedItemId))
            {
                PlantedCount++;
                HasPlantedCrop = true;
                HasSweetPotatoSeed = true;
                HasHoe = true;
                CascadeStages();
                OnStateChanged?.Invoke();
                return true;
            }

            return false;
        }

        /// <summary>
        /// Called when a farmland crop has been watered.
        /// </summary>
        public bool OnCropWatered(string seedItemId = null)
        {
            if (CurrentStage >= QuestStage.Completed) return false;

            if (string.IsNullOrEmpty(seedItemId) || IsSweetPotatoSeedMatch(seedItemId))
            {
                WateredCount++;
                HasPlantWaterer = true;
                if (PlantedCount > 0 && WateredCount >= PlantedCount)
                {
                    HasWateredCrop = true;
                }
                CascadeStages();
                OnStateChanged?.Invoke();
                return true;
            }

            return false;
        }

        /// <summary>
        /// Synchronizes the crop counts directly from active FarmlandTiles in the scene.
        /// Only completes when all planted crops are watered.
        /// </summary>
        public bool SyncCropCounts(int totalPlanted, int watered)
        {
            if (CurrentStage >= QuestStage.Completed)
                return false;

            int newPlanted = totalPlanted > PlantedCount ? totalPlanted : PlantedCount;
            int newWatered = watered > WateredCount ? watered : WateredCount;
            if (newWatered > newPlanted) newWatered = newPlanted;

            bool prevHasSeed = HasSweetPotatoSeed;
            bool prevHasHoe = HasHoe;
            bool prevHasWaterer = HasPlantWaterer;
            bool prevHasPlanted = HasPlantedCrop;
            bool prevHasWatered = HasWateredCrop;
            QuestStage prevStage = CurrentStage;

            bool changed = (newPlanted != PlantedCount) || (newWatered != WateredCount);
            PlantedCount = newPlanted;
            WateredCount = newWatered;

            if (PlantedCount > 0)
            {
                HasPlantedCrop = true;
                HasSweetPotatoSeed = true;
                HasHoe = true;
                if (WateredCount > 0)
                {
                    HasPlantWaterer = true;
                }
                if (WateredCount >= PlantedCount)
                {
                    HasWateredCrop = true;
                }
            }

            CascadeStages();

            if (!changed)
            {
                changed = (prevHasSeed != HasSweetPotatoSeed) ||
                          (prevHasHoe != HasHoe) ||
                          (prevHasWaterer != HasPlantWaterer) ||
                          (prevHasPlanted != HasPlantedCrop) ||
                          (prevHasWatered != HasWateredCrop) ||
                          (prevStage != CurrentStage);
            }

            if (changed)
            {
                OnStateChanged?.Invoke();
            }

            return changed;
        }

        /// <summary>
        /// Restores complete quest progress state from persistent save data without reflection.
        /// </summary>
        public void RestoreState(QuestStage stage, int plantedCount, int wateredCount, bool hasPlantedCrop, bool hasWateredCrop)
        {
            RestoreState(
                stage,
                plantedCount,
                wateredCount,
                hasPlantedCrop,
                hasWateredCrop,
                hasEnteredKitchen: stage >= QuestStage.RetrieveIngredients,
                hasCookedStew: stage >= QuestStage.ConsumeDish,
                hasConsumedStew: stage >= QuestStage.CookingQuestCompleted);
        }

        /// <summary>
        /// Restores complete quest progress and Home Cooking milestone flags from persistent save data.
        /// </summary>
        public void RestoreState(
            QuestStage stage,
            int plantedCount,
            int wateredCount,
            bool hasPlantedCrop,
            bool hasWateredCrop,
            bool hasEnteredKitchen,
            bool hasCookedStew,
            bool hasConsumedStew)
        {
            CurrentStage = stage;
            PlantedCount = plantedCount;
            WateredCount = wateredCount;
            HasPlantedCrop = hasPlantedCrop || plantedCount > 0 || stage >= QuestStage.WateringCrop;
            HasWateredCrop = hasWateredCrop || stage >= QuestStage.Completed;

            HasHoe = stage >= QuestStage.PlantingCrop || HasPlantedCrop;
            HasPlantWaterer = stage >= QuestStage.PlantingCrop || WateredCount > 0 || HasWateredCrop;
            HasWaterBottle = stage >= QuestStage.PlantingCrop;
            HasSweetPotatoSeed = stage >= QuestStage.PlantingCrop || HasPlantedCrop;

            HasEnteredKitchen = hasEnteredKitchen || stage >= QuestStage.RetrieveIngredients;
            HasCookedStew = hasCookedStew || hasConsumedStew || stage >= QuestStage.ConsumeDish;
            HasTaro = stage >= QuestStage.CookStew || HasCookedStew;
            HasCoconut = stage >= QuestStage.CookStew || HasCookedStew;
            HasConsumedStew = hasConsumedStew || stage >= QuestStage.CookingQuestCompleted;

            OnStateChanged?.Invoke();
        }

        /// <summary>
        /// Convenience overload restoring state directly from save flags.
        /// </summary>
        public void RestoreState(QuestStage stage, int plantedCount, int wateredCount, bool isCompleted)
        {
            RestoreState(stage, plantedCount, wateredCount, plantedCount > 0, isCompleted);
        }

        /// <summary>
        /// Resets all onboarding side quest progress back to Day 1 initial defaults for a fresh session.
        /// </summary>
        public void Reset()
        {
            CurrentStage = QuestStage.GatheringSupplies;
            HasHoe = false;
            HasPlantWaterer = false;
            HasWaterBottle = false;
            HasSweetPotatoSeed = false;
            HasPlantedCrop = false;
            HasWateredCrop = false;
            PlantedCount = 0;
            WateredCount = 0;
            HasEnteredKitchen = false;
            HasTaro = false;
            HasCoconut = false;
            HasCookedStew = false;
            HasConsumedStew = false;

            OnStateChanged?.Invoke();
        }

        /// <summary>
        /// Formats the current quest objectives into display text for the HUD.
        /// </summary>
        public string GetFormattedObjectiveDetails()
        {
            switch (CurrentStage)
            {
                case QuestStage.GatheringSupplies:
                    string hoeMark = HasHoe ? "<color=#80FF80>[OK]</color>" : "<color=#FFA0A0>[  ]</color>";
                    string watererMark = HasPlantWaterer ? "<color=#80FF80>[OK]</color>" : "<color=#FFA0A0>[  ]</color>";
                    string bottleMark = HasWaterBottle ? "<color=#80FF80>[OK]</color>" : "<color=#FFA0A0>[  ]</color>";
                    string seedMark = HasSweetPotatoSeed ? "<color=#80FF80>[OK]</color>" : "<color=#FFA0A0>[  ]</color>";

                    return $"Take farming tools from Storage Chest:\n" +
                           $"{hoeMark} Hoe <color=#6E655A>|</color> {watererMark} Waterer\n" +
                           $"{bottleMark} Bottle <color=#6E655A>|</color> {seedMark} Sweet Potato Seed";

                case QuestStage.PlantingCrop:
                    return "Till soil with Hoe & plant seeds:\n" +
                           "<color=#FFA0A0>[  ]</color> Plant Sweet Potato Seed (0 planted)\n" +
                           "<color=#FFA0A0>[  ]</color> Water planted crops (0/0)";

                case QuestStage.WateringCrop:
                    string plantedCropStr = PlantedCount == 1 ? "1 Sweet Potato" : $"{PlantedCount} Sweet Potatoes";
                    return $"Till soil, plant & water all crops:\n" +
                           $"<color=#80FF80>[OK]</color> Planted: {plantedCropStr}\n" +
                           $"<color=#FFA0A0>[  ]</color> Watered: {WateredCount}/{PlantedCount} crops";

                case QuestStage.Completed:
                    string finalCountStr = PlantedCount <= 1 ? "Sweet Potato" : $"{PlantedCount} Sweet Potatoes";
                    return $"<color=#FFD700>All objectives completed!</color>\n" +
                           $"<color=#80FF80>[OK]</color> Planted & Watered {finalCountStr}!";

                case QuestStage.EnterKitchen:
                    return "Enter the Kitchen to prepare a meal:\n" +
                           "<color=#FFA0A0>[  ]</color> Go inside the Kitchen\n" +
                           "<color=#888888>Head inside the farmhouse kitchen</color>";

                case QuestStage.RetrieveIngredients:
                    string taroMark = HasTaro ? "<color=#80FF80>[OK]</color>" : "<color=#FFA0A0>[  ]</color>";
                    string coconutMark = HasCoconut ? "<color=#80FF80>[OK]</color>" : "<color=#FFA0A0>[  ]</color>";
                    return "Take ingredients from Refrigerator:\n" +
                           $"{taroMark} Taro  {coconutMark} Coconut\n" +
                           "<color=#888888>Retrieve both from the kitchen fridge</color>";

                case QuestStage.CookStew:
                    return "Cook at the Kitchen Stove:\n" +
                           "<color=#FFA0A0>[  ]</color> Make Taro Coconut Stew Bowl\n" +
                           "<color=#888888>Interact with stove & cook the recipe</color>";

                case QuestStage.ConsumeDish:
                    return "Enjoy your hearty cooked meal:\n" +
                           "<color=#FFA0A0>[  ]</color> Double-click stew to eat & drink!\n" +
                           "<color=#FFCC00>Tip: Double-click in inventory to eat & drink</color>";

                case QuestStage.CookingQuestCompleted:
                    return "<color=#FFD700>All objectives completed!</color>\n" +
                           "<color=#80FF80>[OK]</color> Cooked & enjoyed Taro Coconut Stew Bowl!";

                default:
                    return string.Empty;
            }
        }

        private static bool IsHoeMatch(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            return string.Equals(id, ItemIdHoe, StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(id, "Tool_Hoe", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(id, "Hoe", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsPlantWatererMatch(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            return string.Equals(id, ItemIdPlantWaterer, StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(id, "Tool_PlantWaterer", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(id, "Plant Waterer", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsWaterBottleMatch(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            return string.Equals(id, ItemIdWaterBottle, StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(id, "Food_BottleOfWater", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(id, "food_bottleofwater", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(id, "Bottle of Water", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(id, "Water Bottle", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsSweetPotatoSeedMatch(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            return string.Equals(id, ItemIdSweetPotatoSeed, StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(id, "Seed_SweetPotato", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(id, "seed_sweetpotato", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(id, "Sweet Potato Seed", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsTaroMatch(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            return string.Equals(id, ItemIdTaro, StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(id, "Crop_Taro", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(id, "Taro", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsCoconutMatch(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            return string.Equals(id, ItemIdCoconut, StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(id, "Mat_Coconut", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(id, "Coconut", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsStewMatch(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            return string.Equals(id, ItemIdTaroCoconutStew, StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(id, "Food_TaroCoconutStew", StringComparison.OrdinalIgnoreCase) ||
                   id.IndexOf("TaroCoconutStew", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   id.IndexOf("Taro Coconut Stew", StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
