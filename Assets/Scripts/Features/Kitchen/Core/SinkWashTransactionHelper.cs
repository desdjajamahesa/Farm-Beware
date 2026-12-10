using System;

namespace FeaturesKitchen.Core
{
    public enum SinkTransferOutcome : byte
    {
        Invalid = 0,
        RedirectToWaterRefill = 1,
        NotDirty = 2,
        DifferentItemInInput = 3,
        InputFull = 4,
        InventoryFull = 5,
        Transferred = 6,
        PartiallyTransferred = 7,
        NothingToMove = 8
    }

    public enum SinkRefillVisualTone : byte
    {
        Idle = 0,
        ReadyToCollect = 1,
        Refilling = 2,
        QuotaExhausted = 3
    }

    public readonly struct SinkProgressViewState
    {
        public readonly float FillAmount;
        public readonly string PercentText;
        public readonly string TimeText;
        public readonly string StatusText;

        public SinkProgressViewState(float fillAmount, string percentText, string timeText, string statusText)
        {
            FillAmount = fillAmount;
            PercentText = percentText;
            TimeText = timeText;
            StatusText = statusText;
        }
    }

    public readonly struct SinkRefillButtonViewState
    {
        public readonly string ButtonText;
        public readonly string StatusText;
        public readonly bool HasStatusOverride;
        public readonly bool Interactable;
        public readonly SinkRefillVisualTone Tone;

        public SinkRefillButtonViewState(
            string buttonText,
            string statusText,
            bool hasStatusOverride,
            bool interactable,
            SinkRefillVisualTone tone)
        {
            ButtonText = buttonText;
            StatusText = statusText;
            HasStatusOverride = hasStatusOverride;
            Interactable = interactable;
            Tone = tone;
        }
    }

    /// <summary>
    /// Stateless, Zero-GC pure C# helper for Kitchen Sink slot validation,
    /// stack merging/swapping, and UI status formatting.
    /// </summary>
    public static class SinkWashTransactionHelper
    {
        public const string WaterBottleItemId = "food_bottle_water";

        public static bool IsWaterBottleId(string itemId)
        {
            return !string.IsNullOrEmpty(itemId) &&
                   string.Equals(itemId, WaterBottleItemId, StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsDirtyWashable(bool isDirty, int quantity)
        {
            return isDirty && quantity > 0;
        }

        /// <summary>
        /// Evaluates how many dirty items can be deposited into the sink input slot.
        /// </summary>
        public static SinkTransferOutcome EvaluateTransferToInput(
            string itemId,
            bool isDirty,
            int sourceQty,
            bool inputIsEmpty,
            bool isSameItem,
            int inputQty,
            int maxStack,
            out int moveAmount,
            out string statusMessage)
        {
            moveAmount = 0;
            statusMessage = null;

            if (string.IsNullOrEmpty(itemId) || sourceQty <= 0)
            {
                return SinkTransferOutcome.Invalid;
            }

            if (IsWaterBottleId(itemId))
            {
                return SinkTransferOutcome.RedirectToWaterRefill;
            }

            if (!isDirty)
            {
                statusMessage = "This item is not dirty!";
                return SinkTransferOutcome.NotDirty;
            }

            if (!inputIsEmpty && !isSameItem)
            {
                statusMessage = "Input slot contains a different item!";
                return SinkTransferOutcome.DifferentItemInInput;
            }

            int safeMaxStack = maxStack > 0 ? maxStack : 1;
            int capacity = safeMaxStack - (inputIsEmpty ? 0 : Math.Max(0, inputQty));
            if (capacity <= 0)
            {
                statusMessage = "Input slot is full";
                return SinkTransferOutcome.InputFull;
            }

            moveAmount = sourceQty > capacity ? capacity : sourceQty;
            return moveAmount < sourceQty
                ? SinkTransferOutcome.PartiallyTransferred
                : SinkTransferOutcome.Transferred;
        }

        /// <summary>
        /// Computes how many items from an incoming stack can be placed directly into a target inventory slot.
        /// </summary>
        public static int CalculateTargetSlotDeposit(
            bool targetIsEmpty,
            bool sameItem,
            int targetQty,
            int maxStack,
            int incomingQty)
        {
            if (incomingQty <= 0) return 0;
            int safeMax = maxStack > 0 ? maxStack : 1;

            if (targetIsEmpty)
            {
                return incomingQty <= safeMax ? incomingQty : safeMax;
            }

            if (!sameItem || targetQty >= safeMax)
            {
                return 0;
            }

            int space = safeMax - Math.Max(0, targetQty);
            return incomingQty <= space ? incomingQty : space;
        }

        /// <summary>
        /// Computes slot quantities/swap disposition when dragging one inventory slot onto another.
        /// </summary>
        public static void ComputeSlotSwapOrMerge(
            bool isEmptyA,
            bool isEmptyB,
            bool sameItem,
            int qtyA,
            int qtyB,
            int maxStackB,
            out int newQtyA,
            out int newQtyB,
            out bool swappedItems)
        {
            newQtyA = qtyA;
            newQtyB = qtyB;
            swappedItems = false;

            if (isEmptyA) return;

            if (isEmptyB)
            {
                newQtyA = 0;
                newQtyB = qtyA;
                swappedItems = true;
                return;
            }

            if (sameItem)
            {
                int safeMax = maxStackB > 0 ? maxStackB : 1;
                int space = safeMax - Math.Max(0, qtyB);
                if (space > 0)
                {
                    int toMove = qtyA < space ? qtyA : space;
                    newQtyB = qtyB + toMove;
                    newQtyA = qtyA - toMove;
                }
                return;
            }

            newQtyA = qtyB;
            newQtyB = qtyA;
            swappedItems = true;
        }

        /// <summary>
        /// Computes progress bar and status display strings for the washing station UI.
        /// </summary>
        public static SinkProgressViewState EvaluateWashProgressView(
            bool isWashing,
            float washProgress01,
            float durationPerItem,
            bool hasInput,
            bool hasOutput,
            bool isOutputFull)
        {
            if (isWashing)
            {
                float p01 = washProgress01 < 0f ? 0f : (washProgress01 > 1f ? 1f : washProgress01);
                int pct = (int)Math.Round(p01 * 100f);
                float safeDuration = durationPerItem > 0f ? durationPerItem : 0f;
                float remaining = safeDuration * (1f - p01);
                if (remaining < 0f) remaining = 0f;
                int ceilSec = (int)Math.Ceiling(remaining);

                return new SinkProgressViewState(
                    p01,
                    $"{pct}%",
                    $"{ceilSec}s",
                    $"Washing... ({remaining:F0}s)");
            }

            string status;
            if (hasInput)
            {
                status = isOutputFull ? "Output slot full" : "Waiting...";
            }
            else if (hasOutput)
            {
                status = "Done! Collect clean items";
            }
            else
            {
                status = "Place dirty items in the left slot";
            }

            return new SinkProgressViewState(0f, "0%", "—", status);
        }

        /// <summary>
        /// Computes button text, interactability, and status banner for the bottle refill control.
        /// </summary>
        public static SinkRefillButtonViewState EvaluateRefillButtonView(
            bool isReadyToCollect,
            bool isRefilling,
            float refillDuration,
            float refillProgress01,
            float currentWater,
            float maxWater,
            int remainingQuota,
            int maxQuota)
        {
            if (isReadyToCollect)
            {
                return new SinkRefillButtonViewState(
                    "Take Full Water Bottle [Collect]",
                    "Full Water Bottle is in the sink! Click button to take it.",
                    true,
                    true,
                    SinkRefillVisualTone.ReadyToCollect);
            }

            if (isRefilling)
            {
                float clampedP = refillProgress01 < 0f ? 0f : (refillProgress01 > 1f ? 1f : refillProgress01);
                float remaining = (float)Math.Ceiling(Math.Max(0f, refillDuration) * (1f - clampedP));
                return new SinkRefillButtonViewState(
                    $"Refilling in Sink... ({remaining:F0}s) [Cancel]",
                    $"Water bottle is in the sink refilling ({remaining:F0}s remaining)...",
                    true,
                    true,
                    SinkRefillVisualTone.Refilling);
            }

            int curCharges = (int)Math.Floor(currentWater);
            int maxCharges = (int)Math.Floor(maxWater);

            if (remainingQuota <= 0)
            {
                return new SinkRefillButtonViewState(
                    $"Daily Refill Limit Reached (0/{maxQuota})",
                    $"Daily water bottle refill quota used ({maxQuota}/{maxQuota}). Rest until tomorrow.",
                    true,
                    false,
                    SinkRefillVisualTone.QuotaExhausted);
            }

            if (currentWater >= maxWater)
            {
                return new SinkRefillButtonViewState(
                    $"Bottle Full ({curCharges}/{maxCharges} Charges | {remainingQuota}/{maxQuota} Left)",
                    null,
                    false,
                    true,
                    SinkRefillVisualTone.Idle);
            }

            return new SinkRefillButtonViewState(
                $"Place Bottle in Sink (30s) ({curCharges}/{maxCharges} | {remainingQuota}/{maxQuota} Left)",
                null,
                false,
                true,
                SinkRefillVisualTone.Idle);
        }
    }
}
