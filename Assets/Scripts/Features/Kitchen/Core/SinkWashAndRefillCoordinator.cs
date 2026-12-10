using System;
using FarmBeware.Core.Runtime;

namespace FeaturesKitchen.Core
{
    /// <summary>
    /// Immutable snapshot mirroring all sink washing and bottle refill fields in GameSaveData.
    /// </summary>
    public readonly struct SinkStateSnapshot
    {
        public readonly string InputItemId;
        public readonly int InputQuantity;
        public readonly string OutputItemId;
        public readonly int OutputQuantity;
        public readonly bool IsWashing;
        public readonly float WashProgress;
        public readonly bool HasBottle;
        public readonly bool IsRefillingBottle;
        public readonly bool BottleReady;
        public readonly float BottleProgress;
        public readonly int BottleRefillsUsedToday;

        public SinkStateSnapshot(
            string inputItemId,
            int inputQuantity,
            string outputItemId,
            int outputQuantity,
            bool isWashing,
            float washProgress,
            bool hasBottle,
            bool isRefillingBottle,
            bool bottleReady,
            float bottleProgress,
            int bottleRefillsUsedToday)
        {
            InputItemId = inputItemId;
            InputQuantity = inputQuantity;
            OutputItemId = outputItemId;
            OutputQuantity = outputQuantity;
            IsWashing = isWashing;
            WashProgress = washProgress;
            HasBottle = hasBottle;
            IsRefillingBottle = isRefillingBottle;
            BottleReady = bottleReady;
            BottleProgress = bottleProgress;
            BottleRefillsUsedToday = bottleRefillsUsedToday;
        }
    }

    /// <summary>
    /// Pure C# coordinator managing sink item escrow, dirty-to-clean batch washing,
    /// daily bottle refill quota via <see cref="RefillStationStateMachine"/>, and atomic rollbacks.
    /// </summary>
    public sealed class SinkWashAndRefillCoordinator
    {
        private RefillStationStateMachine _bottleRefillFsm;

        public string InputItemId { get; private set; }
        public int InputQuantity { get; private set; }
        public string OutputItemId { get; private set; }
        public int OutputQuantity { get; private set; }

        public bool IsWashing { get; private set; }
        public float WashProgress { get; private set; }
        public float WashDurationPerItem { get; private set; } = 10f;
        public int WashBatchSize { get; private set; } = 1;

        public bool HasBottleInSink => _bottleRefillFsm.HasItem;
        public bool IsRefillingBottle => _bottleRefillFsm.IsRefilling;
        public bool IsBottleReadyToCollect => _bottleRefillFsm.IsReadyToCollect;
        public float BottleRefillProgress => _bottleRefillFsm.Progress01;
        public float BottleRefillDuration { get; private set; } = 30f;
        public int BottleRefillsUsedToday { get; private set; }
        public int MaxBottleRefillsPerDay { get; private set; } = 2;
        public int RemainingBottleRefillsToday => Math.Max(0, MaxBottleRefillsPerDay - BottleRefillsUsedToday);

        public void ConfigureStation(float washDurationPerItem, int washBatchSize, float bottleRefillDuration, int maxBottleRefillsPerDay)
        {
            WashDurationPerItem = washDurationPerItem > 0.01f ? washDurationPerItem : 10f;
            WashBatchSize = washBatchSize > 0 ? washBatchSize : 1;
            BottleRefillDuration = bottleRefillDuration > 0.01f ? bottleRefillDuration : 30f;
            MaxBottleRefillsPerDay = maxBottleRefillsPerDay > 0 ? maxBottleRefillsPerDay : 1;
        }

        public bool TryDepositDirtyInput(
            string dirtyItemId,
            bool isDirty,
            int availableQty,
            int maxStack,
            out int acceptedQty,
            out SinkTransferOutcome outcome)
        {
            bool inputEmpty = string.IsNullOrEmpty(InputItemId) || InputQuantity <= 0;
            bool sameItem = !inputEmpty && string.Equals(InputItemId, dirtyItemId, StringComparison.Ordinal);

            outcome = SinkWashTransactionHelper.EvaluateTransferToInput(
                dirtyItemId,
                isDirty,
                availableQty,
                inputEmpty,
                sameItem,
                InputQuantity,
                maxStack,
                out acceptedQty,
                out _);

            if (acceptedQty <= 0)
            {
                return false;
            }

            if (inputEmpty)
            {
                InputItemId = dirtyItemId;
                InputQuantity = acceptedQty;
            }
            else
            {
                InputQuantity += acceptedQty;
            }

            return true;
        }

        public bool TryStartWashing(string expectedCleanItemId, int cleanMaxStack)
        {
            if (string.IsNullOrEmpty(InputItemId) || InputQuantity <= 0 || string.IsNullOrEmpty(expectedCleanItemId))
            {
                StopWashing();
                return false;
            }

            int safeMax = cleanMaxStack > 0 ? cleanMaxStack : 1;
            if (!string.IsNullOrEmpty(OutputItemId) && OutputQuantity > 0)
            {
                bool sameOutput = string.Equals(OutputItemId, expectedCleanItemId, StringComparison.Ordinal);
                if (!sameOutput || OutputQuantity >= safeMax)
                {
                    StopWashing();
                    return false;
                }
            }

            if (!IsWashing)
            {
                IsWashing = true;
                WashProgress = 0f;
            }
            return true;
        }

        public void StopWashing()
        {
            IsWashing = false;
            WashProgress = 0f;
        }

        /// <summary>
        /// Advances washing progress and converts up to <see cref="WashBatchSize"/> dirty items to clean output.
        /// Guarantees strict item conservation without duplication or loss when output capacity is reached.
        /// </summary>
        public bool TickWashing(float deltaTime, string cleanVariantId, int cleanMaxStack, out int washedCount)
        {
            washedCount = 0;
            if (!IsWashing || deltaTime <= 0f) return false;

            if (string.IsNullOrEmpty(InputItemId) || InputQuantity <= 0 || string.IsNullOrEmpty(cleanVariantId))
            {
                StopWashing();
                return false;
            }

            int safeMax = cleanMaxStack > 0 ? cleanMaxStack : 1;
            int outputSpace = GetOutputSpace(cleanVariantId, safeMax);
            if (outputSpace <= 0)
            {
                StopWashing();
                return false;
            }

            WashProgress += deltaTime / WashDurationPerItem;
            if (WashProgress < 1f)
            {
                return false;
            }

            int batch = Math.Min(WashBatchSize, Math.Min(InputQuantity, outputSpace));
            if (batch <= 0)
            {
                StopWashing();
                return false;
            }

            InputQuantity -= batch;
            if (InputQuantity <= 0)
            {
                InputItemId = null;
                InputQuantity = 0;
            }

            if (string.IsNullOrEmpty(OutputItemId) || OutputQuantity <= 0)
            {
                OutputItemId = cleanVariantId;
                OutputQuantity = batch;
            }
            else
            {
                OutputQuantity += batch;
            }

            washedCount = batch;
            WashProgress = 0f;

            // Continue if more input remains and output still has room; otherwise halt cleanly
            if (InputQuantity <= 0 || GetOutputSpace(cleanVariantId, safeMax) <= 0)
            {
                IsWashing = false;
            }

            return true;
        }

        /// <summary>
        /// Cancels active washing and rolls back input escrow items into player bag capacity.
        /// Any unreturned remainder remains safely inside input escrow so nothing is lost.
        /// </summary>
        public bool CancelAndRollbackInput(int playerBagCapacity, out string returnedItemId, out int returnedQty)
        {
            StopWashing();
            returnedItemId = null;
            returnedQty = 0;

            if (string.IsNullOrEmpty(InputItemId) || InputQuantity <= 0 || playerBagCapacity <= 0)
            {
                return false;
            }

            returnedItemId = InputItemId;
            returnedQty = Math.Min(InputQuantity, playerBagCapacity);
            InputQuantity -= returnedQty;
            if (InputQuantity <= 0)
            {
                InputItemId = null;
                InputQuantity = 0;
            }

            return returnedQty > 0;
        }

        /// <summary>
        /// Transfers clean items from output escrow into player bag capacity and resumes washing if input remains.
        /// </summary>
        public bool TryCollectOutput(
            int playerBagCapacity,
            string resumeCleanVariantId,
            int cleanMaxStack,
            out string collectedItemId,
            out int collectedQty)
        {
            collectedItemId = null;
            collectedQty = 0;

            if (string.IsNullOrEmpty(OutputItemId) || OutputQuantity <= 0 || playerBagCapacity <= 0)
            {
                return false;
            }

            collectedItemId = OutputItemId;
            collectedQty = Math.Min(OutputQuantity, playerBagCapacity);
            OutputQuantity -= collectedQty;
            if (OutputQuantity <= 0)
            {
                OutputItemId = null;
                OutputQuantity = 0;
            }

            if (!string.IsNullOrEmpty(InputItemId) && InputQuantity > 0 && !string.IsNullOrEmpty(resumeCleanVariantId))
            {
                TryStartWashing(resumeCleanVariantId, cleanMaxStack);
            }

            return collectedQty > 0;
        }

        public bool TryStartBottleRefill(bool hasBottleInInventory, float currentWater, float maxWater)
        {
            if (_bottleRefillFsm.HasItem) return false;
            if (!hasBottleInInventory || RemainingBottleRefillsToday <= 0) return false;
            if (currentWater >= maxWater) return false;

            return _bottleRefillFsm.PlaceItem();
        }

        public bool TickBottleRefill(float deltaTime)
        {
            if (deltaTime <= 0f) return false;
            if (_bottleRefillFsm.Tick(deltaTime, BottleRefillDuration))
            {
                BottleRefillsUsedToday++;
                return true;
            }
            return false;
        }

        public bool CancelBottleRefill(out bool bottleReturned)
        {
            if (!_bottleRefillFsm.IsRefilling)
            {
                bottleReturned = false;
                return false;
            }

            _bottleRefillFsm.ResetToEmpty();
            bottleReturned = true;
            return true;
        }

        public bool TryCollectRefilledBottle(out bool collected)
        {
            if (!_bottleRefillFsm.IsReadyToCollect)
            {
                collected = false;
                return false;
            }

            _bottleRefillFsm.ResetToEmpty();
            collected = true;
            return true;
        }

        public void ResetDailyQuota()
        {
            BottleRefillsUsedToday = 0;
        }

        public SinkStateSnapshot ExportSnapshot()
        {
            return new SinkStateSnapshot(
                InputItemId,
                InputQuantity,
                OutputItemId,
                OutputQuantity,
                IsWashing,
                WashProgress,
                HasBottleInSink,
                IsRefillingBottle,
                IsBottleReadyToCollect,
                BottleRefillProgress,
                BottleRefillsUsedToday);
        }

        public void ImportSnapshot(in SinkStateSnapshot snapshot)
        {
            InputItemId = snapshot.InputQuantity > 0 ? snapshot.InputItemId : null;
            InputQuantity = Math.Max(0, snapshot.InputQuantity);
            OutputItemId = snapshot.OutputQuantity > 0 ? snapshot.OutputItemId : null;
            OutputQuantity = Math.Max(0, snapshot.OutputQuantity);

            IsWashing = snapshot.IsWashing && InputQuantity > 0;
            WashProgress = IsWashing
                ? (snapshot.WashProgress < 0f ? 0f : (snapshot.WashProgress > 1f ? 1f : snapshot.WashProgress))
                : 0f;

            _bottleRefillFsm.Restore(snapshot.HasBottle, snapshot.BottleReady, snapshot.BottleProgress);
            BottleRefillsUsedToday = Math.Max(0, snapshot.BottleRefillsUsedToday);
        }

        private int GetOutputSpace(string expectedCleanItemId, int cleanMaxStack)
        {
            if (string.IsNullOrEmpty(OutputItemId) || OutputQuantity <= 0)
            {
                return cleanMaxStack;
            }
            if (!string.Equals(OutputItemId, expectedCleanItemId, StringComparison.Ordinal))
            {
                return 0;
            }
            return Math.Max(0, cleanMaxStack - OutputQuantity);
        }
    }
}
