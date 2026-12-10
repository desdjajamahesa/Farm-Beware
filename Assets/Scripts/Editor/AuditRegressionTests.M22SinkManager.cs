using System.IO;
using System.Text.RegularExpressions;
using FeaturesKitchen.Core;
using NUnit.Framework;
using UnityEngine;

namespace FarmBeware.EditorTests
{
    [TestFixture]
    public class AuditRegressionTests_M22SinkManager
    {
        private static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        [Test]
        public void M22_Coordinator_WashDirtyToClean_AndDailyBottleRefillQuota()
        {
            var coordinator = new SinkWashAndRefillCoordinator();
            coordinator.ConfigureStation(washDurationPerItem: 10f, washBatchSize: 2, bottleRefillDuration: 30f, maxBottleRefillsPerDay: 2);

            Assert.IsTrue(coordinator.TryDepositDirtyInput("crop_sweet_potato_dirty", true, 5, 20, out int accepted, out SinkTransferOutcome outcome));
            Assert.AreEqual(5, accepted);
            Assert.AreEqual(SinkTransferOutcome.Transferred, outcome);
            Assert.IsTrue(coordinator.TryStartWashing("crop_sweet_potato", 20));

            // Half tick: still washing, 0 washed
            Assert.IsFalse(coordinator.TickWashing(5f, "crop_sweet_potato", 20, out int washedMid));
            Assert.AreEqual(0, washedMid);

            // Complete 1st batch (2 items)
            Assert.IsTrue(coordinator.TickWashing(5f, "crop_sweet_potato", 20, out int washedBatch1));
            Assert.AreEqual(2, washedBatch1);
            Assert.AreEqual(3, coordinator.InputQuantity);
            Assert.AreEqual(2, coordinator.OutputQuantity);
            Assert.IsTrue(coordinator.IsWashing, "Washing must continue while input remains and output has space.");

            // Collect 2 clean items -> exact item conservation (3 + 2 = 5)
            Assert.IsTrue(coordinator.TryCollectOutput(10, "crop_sweet_potato", 20, out string cleanId, out int collectedQty));
            Assert.AreEqual("crop_sweet_potato", cleanId);
            Assert.AreEqual(2, collectedQty);
            Assert.AreEqual(0, coordinator.OutputQuantity);

            // Bottle refill quota (max 2/day)
            for (int r = 1; r <= 2; r++)
            {
                Assert.IsTrue(coordinator.TryStartBottleRefill(hasBottleInInventory: true, currentWater: 0f, maxWater: 100f));
                Assert.IsTrue(coordinator.TickBottleRefill(30f));
                Assert.IsTrue(coordinator.IsBottleReadyToCollect);
                Assert.IsTrue(coordinator.TryCollectRefilledBottle(out bool collected));
                Assert.IsTrue(collected);
                Assert.AreEqual(r, coordinator.BottleRefillsUsedToday);
            }

            Assert.AreEqual(0, coordinator.RemainingBottleRefillsToday);
            Assert.IsFalse(coordinator.TryStartBottleRefill(hasBottleInInventory: true, currentWater: 0f, maxWater: 100f),
                "3rd refill on same day must be blocked.");

            coordinator.ResetDailyQuota();
            Assert.AreEqual(2, coordinator.RemainingBottleRefillsToday);
            Assert.IsTrue(coordinator.TryStartBottleRefill(hasBottleInInventory: true, currentWater: 50f, maxWater: 100f));
        }

        [Test]
        public void M22_Coordinator_CancelRollback_ZeroDuplicationAndZeroLoss()
        {
            var coordinator = new SinkWashAndRefillCoordinator();
            coordinator.ConfigureStation(10f, 1, 30f, 2);

            Assert.IsTrue(coordinator.TryDepositDirtyInput("crop_taro_dirty", true, 4, 20, out _, out _));
            Assert.IsTrue(coordinator.TryStartWashing("crop_taro", 20));
            coordinator.TickWashing(4f, "crop_taro", 20, out _);

            // Full player bag (capacity 0) must keep all 4 dirty items in escrow and stop washing
            Assert.IsFalse(coordinator.CancelAndRollbackInput(0, out string retId0, out int retQty0));
            Assert.IsNull(retId0);
            Assert.AreEqual(0, retQty0);
            Assert.IsFalse(coordinator.IsWashing);
            Assert.AreEqual(4, coordinator.InputQuantity);

            // Partial capacity (2) returns 2 and keeps 2 safely in escrow (0 loss, 0 duplication)
            Assert.IsTrue(coordinator.CancelAndRollbackInput(2, out string retId2, out int retQty2));
            Assert.AreEqual("crop_taro_dirty", retId2);
            Assert.AreEqual(2, retQty2);
            Assert.AreEqual(2, coordinator.InputQuantity);

            // Bottle refill cancel rolls back bottle without consuming daily quota
            Assert.IsTrue(coordinator.TryStartBottleRefill(true, 25f, 100f));
            coordinator.TickBottleRefill(12f);
            Assert.IsTrue(coordinator.CancelBottleRefill(out bool bottleReturned));
            Assert.IsTrue(bottleReturned);
            Assert.IsFalse(coordinator.HasBottleInSink);
            Assert.AreEqual(0, coordinator.BottleRefillsUsedToday, "Cancelled bottle refill must not consume daily quota.");
        }

        [Test]
        public void M22_Coordinator_OutputFullAndSnapshotRoundTrip()
        {
            var coordinator = new SinkWashAndRefillCoordinator();
            coordinator.ConfigureStation(10f, 2, 30f, 2);

            coordinator.TryDepositDirtyInput("crop_corn_dirty", true, 3, 20, out int deposited, out _);
            Assert.AreEqual(3, deposited);
            Assert.IsTrue(coordinator.TryStartWashing("crop_corn", 2));
            Assert.IsTrue(coordinator.TickWashing(10f, "crop_corn", 2, out int batch1));
            Assert.AreEqual(2, batch1);
            Assert.IsFalse(coordinator.IsWashing, "Washing must pause when output slot reaches maxStack=2.");

            // Try starting while output full -> blocked
            Assert.IsFalse(coordinator.TryStartWashing("crop_corn", 2));

            // Snapshot export -> import round-trip preserving all 11 GameSaveData sink fields
            coordinator.TryStartBottleRefill(true, 25f, 100f);
            coordinator.TickBottleRefill(15f);
            SinkStateSnapshot snap = coordinator.ExportSnapshot();

            var restored = new SinkWashAndRefillCoordinator();
            restored.ConfigureStation(10f, 2, 30f, 2);
            restored.ImportSnapshot(in snap);

            Assert.AreEqual("crop_corn_dirty", restored.InputItemId);
            Assert.AreEqual(1, restored.InputQuantity);
            Assert.AreEqual("crop_corn", restored.OutputItemId);
            Assert.AreEqual(2, restored.OutputQuantity);
            Assert.IsTrue(restored.HasBottleInSink);
            Assert.IsTrue(restored.IsRefillingBottle);
            Assert.AreEqual(0.5f, restored.BottleRefillProgress, 0.001f);

            // Collect 1 output -> washing resumes automatically for remaining input
            Assert.IsTrue(restored.TryCollectOutput(1, "crop_corn", 2, out _, out int collected));
            Assert.AreEqual(1, collected);
            Assert.IsTrue(restored.IsWashing);
        }

        [Test]
        public void M22_SinkWashTransactionHelper_SwapMergeAndViewFormatting()
        {
            // Bottle redirect
            Assert.AreEqual(
                SinkTransferOutcome.RedirectToWaterRefill,
                SinkWashTransactionHelper.EvaluateTransferToInput(
                    "food_bottle_water", false, 1, true, false, 0, 1, out int bottleMove, out _));
            Assert.AreEqual(0, bottleMove);

            // Non-dirty rejection
            Assert.AreEqual(
                SinkTransferOutcome.NotDirty,
                SinkWashTransactionHelper.EvaluateTransferToInput(
                    "crop_taro", false, 3, true, false, 0, 20, out _, out string notDirtyMsg));
            Assert.AreEqual("This item is not dirty!", notDirtyMsg);

            // Partial cap to maxStack
            Assert.AreEqual(
                SinkTransferOutcome.PartiallyTransferred,
                SinkWashTransactionHelper.EvaluateTransferToInput(
                    "crop_taro_dirty", true, 10, false, true, 15, 20, out int moveAmt, out _));
            Assert.AreEqual(5, moveAmt);

            // Target slot deposit
            Assert.AreEqual(4, SinkWashTransactionHelper.CalculateTargetSlotDeposit(false, true, 16, 20, 8));
            Assert.AreEqual(0, SinkWashTransactionHelper.CalculateTargetSlotDeposit(false, false, 5, 20, 8));

            // Slot merge with remainder
            SinkWashTransactionHelper.ComputeSlotSwapOrMerge(false, false, true, 7, 15, 20, out int newA, out int newB, out bool swapped);
            Assert.AreEqual(2, newA);
            Assert.AreEqual(20, newB);
            Assert.IsFalse(swapped);

            // View state formatting
            SinkProgressViewState washingView = SinkWashTransactionHelper.EvaluateWashProgressView(true, 0.5f, 10f, true, false, false);
            Assert.AreEqual("50%", washingView.PercentText);
            Assert.AreEqual("5s", washingView.TimeText);

            SinkRefillButtonViewState quotaView = SinkWashTransactionHelper.EvaluateRefillButtonView(false, false, 30f, 0f, 50f, 100f, 0, 2);
            Assert.IsFalse(quotaView.Interactable);
            Assert.AreEqual(SinkRefillVisualTone.QuotaExhausted, quotaView.Tone);
        }

        [Test]
        public void M22_SinkManager_LocReductionAndHotPathStaticMetrics()
        {
            string sinkPath = Path.Combine(ProjectRoot, "Assets/Scripts/Features/Kitchen/SinkManager.cs");
            Assert.IsTrue(File.Exists(sinkPath), "SinkManager.cs must exist.");

            string[] lines = File.ReadAllLines(sinkPath);
            Assert.LessOrEqual(lines.Length, 800,
                $"SinkManager.cs LOC must drop >=35% from 1,231 (<=800 LOC), actual={lines.Length}.");

            string text = File.ReadAllText(sinkPath);
            Match updateMatch = Regex.Match(text, @"private\s+void\s+Update\s*\(\s*\)");
            Assert.IsTrue(updateMatch.Success, "SinkManager.Update() not found.");
            string updateBody = ExtractMethodBody(text, updateMatch.Index);

            Assert.IsFalse(Regex.IsMatch(updateBody, @"\bGetComponent(?:InChildren|InParent|s)?\s*[<\(]"),
                "SinkManager.Update() must not invoke GetComponent*.");
            Assert.IsFalse(Regex.IsMatch(updateBody, @"\bCamera\.main\b"),
                "SinkManager.Update() must not invoke Camera.main.");
        }

        private static string ExtractMethodBody(string source, int headerIndex)
        {
            int braceStart = source.IndexOf('{', headerIndex);
            if (braceStart < 0) return string.Empty;

            int depth = 0;
            for (int i = braceStart; i < source.Length; i++)
            {
                if (source[i] == '{') depth++;
                else if (source[i] == '}') depth--;
                if (depth == 0) return source.Substring(braceStart, i - braceStart + 1);
            }
            return source.Substring(braceStart);
        }
    }
}
