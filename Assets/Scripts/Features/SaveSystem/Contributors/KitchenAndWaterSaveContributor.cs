using FeaturesFarming;
using FeaturesKitchen;
using FeaturesSaveSystem.Core;

namespace FeaturesSaveSystem.Contributors
{
    /// <summary>
    /// Captures and hydrates V0.4 homestead water gear (bottle, plant waterer, well)
    /// along with kitchen sink washing/refill state and stove burner slots.
    /// Runs after container cleanup (HydrationOrder 300 > 200) so sink slots stay accurate.
    /// </summary>
    public sealed class KitchenAndWaterSaveContributor : ISaveStateContributor
    {
        public string ContributorId => "KitchenAndWater";
        public int CaptureOrder => 300;
        public int HydrationOrder => 300;

        public void Capture(GameSaveData data, SaveContributorContext context)
        {
            if (data == null || context == null)
            {
                return;
            }

            PlayerWaterBottle bottle = context.ResolveWaterBottle();
            if (bottle != null)
            {
                data.waterBottleLevel = bottle.BottleLevel;
                data.waterBottleAmount = bottle.CurrentWater;
            }

            PlantWaterer waterer = context.ResolvePlantWaterer();
            if (waterer != null)
            {
                data.plantWatererLevel = waterer.WatererLevel;
                data.plantWatererAmount = waterer.CurrentWater;
            }

            WaterWellInteractable well = context.ResolveWaterWell();
            if (well != null)
            {
                data.wellHasWaterer = well.HasWatererInWell;
                data.wellWatererReady = well.IsWatererReadyToCollect;
                data.wellWatererProgress = well.RefillWaterProgress;
                data.wellWatererStartAmount = well.WatererStartAmount;
                data.wellRefillsUsedToday = well.RefillsUsedToday;
            }

            KitchenSinkInteractable sink = context.ResolveKitchenSink();
            if (sink != null)
            {
                data.kitchenSinkLevel = sink.SinkLevel;
                InventorySlot inSlot = sink.InputSlot;
                if (inSlot != null && !inSlot.IsEmpty && inSlot.item != null)
                {
                    data.sinkInputItemId = !string.IsNullOrEmpty(inSlot.item.itemId) ? inSlot.item.itemId : inSlot.item.name;
                    data.sinkInputQuantity = inSlot.quantity;
                }

                InventorySlot outSlot = sink.OutputSlot;
                if (outSlot != null && !outSlot.IsEmpty && outSlot.item != null)
                {
                    data.sinkOutputItemId = !string.IsNullOrEmpty(outSlot.item.itemId) ? outSlot.item.itemId : outSlot.item.name;
                    data.sinkOutputQuantity = outSlot.quantity;
                }

                data.sinkIsWashing = sink.IsWashing;
                data.sinkWashProgress = sink.WashProgress;
                data.sinkHasBottle = sink.HasBottleInSink;
                data.sinkIsRefillingBottle = sink.IsRefillingWater;
                data.sinkBottleReady = sink.IsBottleReadyToCollect;
                data.sinkBottleProgress = sink.RefillWaterProgress;
                data.sinkBottleRefillsUsedToday = sink.BottleRefillsUsedToday;
            }

            KitchenStove stove = context.ResolveKitchenStove();
            if (stove != null)
            {
                data.kitchenStoveLevel = stove.StoveLevel;
                if (stove.CookingSlots != null)
                {
                    for (int i = 0; i < stove.CookingSlots.Length; i++)
                    {
                        CookingSlot slot = stove.CookingSlots[i];
                        if (slot == null || (!slot.IsCooking && !slot.HasOutput))
                        {
                            continue;
                        }

                        string recName = slot.activeRecipe != null
                            ? (!string.IsNullOrEmpty(slot.activeRecipe.recipeName) ? slot.activeRecipe.recipeName : slot.activeRecipe.name)
                            : "";
                        ItemData outItem = slot.HasOutput
                            ? slot.outputSlot.item
                            : (slot.activeRecipe != null ? slot.activeRecipe.output : null);
                        string outId = outItem != null
                            ? (!string.IsNullOrEmpty(outItem.itemId) ? outItem.itemId : outItem.name)
                            : "";
                        int outQty = slot.HasOutput
                            ? slot.outputSlot.quantity
                            : (slot.activeRecipe != null ? slot.activeRecipe.outputCount : 1);

                        data.stoveBurnerSlots.Add(new SavedStoveBurnerSlot
                        {
                            slotIndex = slot.slotIndex,
                            state = (int)slot.state,
                            recipeName = recName,
                            remainingTime = slot.remainingTime,
                            totalDuration = slot.totalDuration,
                            outputItemId = outId,
                            outputQuantity = outQty
                        });
                    }
                }
            }
        }

        public void Hydrate(GameSaveData data, SaveContributorContext context)
        {
            if (data == null || context == null)
            {
                return;
            }

            KitchenSinkInteractable sink = context.ResolveKitchenSink();
            KitchenStove stove = context.ResolveKitchenStove();
            PlayerWaterBottle bottle = context.ResolveWaterBottle();
            PlantWaterer waterer = context.ResolvePlantWaterer();

            SaveSystemManager.RestoreV04HomesteadLevelsAndWater(data, sink, stove, bottle, waterer);

            WaterWellInteractable well = context.ResolveWaterWell();
            if (well != null)
            {
                well.RestoreWellState(
                    data.wellHasWaterer,
                    data.wellWatererReady,
                    data.wellWatererProgress,
                    data.wellWatererStartAmount,
                    data.wellRefillsUsedToday);
            }

            if (sink != null)
            {
                sink.RestoreSinkState(
                    context.ResolveItem(data.sinkInputItemId),
                    data.sinkInputQuantity,
                    context.ResolveItem(data.sinkOutputItemId),
                    data.sinkOutputQuantity,
                    data.sinkIsWashing,
                    data.sinkWashProgress,
                    data.sinkHasBottle,
                    data.sinkBottleReady,
                    data.sinkBottleProgress,
                    data.sinkBottleRefillsUsedToday);
            }

            if (stove != null)
            {
                stove.RestoreStoveState(data.stoveBurnerSlots, context.ResolveItem);
            }
        }

        public void ClearCaches()
        {
        }
    }
}
