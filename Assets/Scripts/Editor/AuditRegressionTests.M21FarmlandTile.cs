using System.IO;
using System.Text.RegularExpressions;
using FeaturesFarming;
using FeaturesFarming.Core;
using NUnit.Framework;
using UnityEngine;

namespace FarmBeware.EditorTests
{
    [TestFixture]
    public class AuditRegressionTests_M21FarmlandTile
    {
        private static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        [Test]
        public void M21_CropGrowthMath_GrowthProgressOvernightAndSeedDrops()
        {
            Assert.AreEqual(30f, CropGrowthMath.ResolveSafeDuration(0f), 0.001f);
            Assert.AreEqual(30f, CropGrowthMath.ResolveSafeDuration(-5f), 0.001f);
            Assert.AreEqual(120f, CropGrowthMath.ResolveSafeDuration(120f), 0.001f);

            Assert.AreEqual(0f, CropGrowthMath.CalculateDayGrowthDelta(0f, 1f, false), 0.001f);
            Assert.AreEqual(2f, CropGrowthMath.CalculateDayGrowthDelta(2f, 1f, false), 0.001f);
            Assert.AreEqual(2.5f, CropGrowthMath.CalculateDayGrowthDelta(2f, 1f, true), 0.001f);
            Assert.AreEqual(20f, CropGrowthMath.CalculateDayGrowthDelta(2f, 8f, true), 0.001f);

            Assert.AreEqual(0, CropGrowthMath.EvaluateVisualStage(0.49f));
            Assert.AreEqual(1, CropGrowthMath.EvaluateVisualStage(0.50f));
            Assert.AreEqual(2, CropGrowthMath.EvaluateVisualStage(1.00f));

            Assert.AreEqual(1f, CropGrowthMath.ResolveDaysRequired("seed_sweet_potato"), 0.001f);
            Assert.AreEqual(2f, CropGrowthMath.ResolveDaysRequired("seed_taro"), 0.001f);
            Assert.AreEqual(3f, CropGrowthMath.ResolveDaysRequired("seed_corn"), 0.001f);
            Assert.AreEqual(1f, CropGrowthMath.ResolveDaysRequired(null), 0.001f);

            Assert.AreEqual(0f, CropGrowthMath.CalculateOvernightGrowthCredit(240f, 240f, "seed_taro"), 0.001f);
            Assert.AreEqual(0f, CropGrowthMath.CalculateOvernightGrowthCredit(240f, 240f, "seed_corn"), 0.001f);

            // Perfect timing window calculation & reconstruction
            Assert.AreEqual(-1f, CropGrowthMath.CalculateRemainingPerfectTiming(TileState.PlantedWatered, true, 10f, 12f), 0.001f);
            Assert.AreEqual(7f, CropGrowthMath.CalculateRemainingPerfectTiming(TileState.ReadyToHarvest, true, 10f, 13f), 0.001f);
            Assert.AreEqual(-1f, CropGrowthMath.CalculateRemainingPerfectTiming(TileState.ReadyToHarvest, true, 10f, 20f), 0.001f);

            float ts = CropGrowthMath.CalculateMaturedTimestampFromRemaining(TileState.ReadyToHarvest, 4f, 50f, out bool hasMatured);
            Assert.IsTrue(hasMatured);
            Assert.AreEqual(44f, ts, 0.001f);

            // Seed drop boundaries
            Assert.AreEqual(0, CropGrowthMath.CalculateSeedDropCount(null, null, 0.5f));
            Assert.AreEqual(1, CropGrowthMath.CalculateSeedDropCount("seed_sweet_potato", "Sweet Potato Seed", 0.59f));
            Assert.AreEqual(4, CropGrowthMath.CalculateSeedDropCount("seed_sweet_potato", "Sweet Potato Seed", 0.95f));
            Assert.AreEqual(1, CropGrowthMath.CalculateSeedDropCount("seed_taro", "Taro Seed", 0.69f));
            Assert.AreEqual(3, CropGrowthMath.CalculateSeedDropCount("seed_corn", "Corn Seed", 0.91f));

            // Family key & tool identifiers
            Assert.AreEqual("sweet_potato", CropGrowthMath.ResolveCropFamilyKey("seed_sweet_potato", null, null, null));
            Assert.AreEqual("taro", CropGrowthMath.ResolveCropFamilyKey(null, "Talas", null, null));
            Assert.AreEqual("corn", CropGrowthMath.ResolveCropFamilyKey(null, null, "crop_corn", "Jagung"));
            Assert.IsTrue(CropGrowthMath.IsHoeItem(false, "tool_hoe", "Hoe"));
            Assert.IsTrue(CropGrowthMath.IsPlantWatererItem("tool_plant_waterer", "Watering Can", "Can"));
            Assert.AreEqual("Taro (2m 05s)", CropGrowthMath.FormatGrowthRemainingLabel("Taro", 125f));
            Assert.AreEqual("Taro (45s)", CropGrowthMath.FormatGrowthRemainingLabel("Taro", 45f));
        }

        [Test]
        public void M21_FarmlandTileStateModel_FullLifecycleTransitionsAndGating()
        {
            var model = new FarmlandTileStateModel();
            Assert.AreEqual(TileState.Untilled, model.CurrentState);

            // Gating checks: locked, Day 0, and Night block interaction
            var lockedInput = new TileInteractionInput(true, 1, false, true, true, true, 50f);
            Assert.IsFalse(model.EvaluateCanInteract(in lockedInput));
            Assert.AreEqual(TileDenyReason.Locked, model.EvaluateInteraction(in lockedInput).DenyReason);

            var day0Input = new TileInteractionInput(false, 0, false, true, true, true, 50f);
            Assert.IsFalse(model.EvaluateCanInteract(in day0Input));
            Assert.AreEqual(TileDenyReason.DayZero, model.EvaluateInteraction(in day0Input).DenyReason);

            var nightInput = new TileInteractionInput(false, 1, true, true, true, true, 50f);
            Assert.IsFalse(model.EvaluateCanInteract(in nightInput));
            Assert.AreEqual(TileDenyReason.Night, model.EvaluateInteraction(in nightInput).DenyReason);

            // Untilled without Hoe cannot till
            var noHoeInput = new TileInteractionInput(false, 1, false, false, false, false, 0f);
            Assert.IsFalse(model.EvaluateCanInteract(in noHoeInput));
            Assert.AreEqual(TileDenyReason.MissingHoe, model.EvaluateInteraction(in noHoeInput).DenyReason);

            // Till: Untilled -> Tilled
            var hoeInput = new TileInteractionInput(false, 1, false, true, false, false, 0f);
            Assert.IsTrue(model.EvaluateCanInteract(in hoeInput));
            Assert.AreEqual(FarmlandActionKind.Till, model.EvaluateInteraction(in hoeInput).Action);
            Assert.IsTrue(model.Till(10f));
            Assert.AreEqual(TileState.Tilled, model.CurrentState);
            Assert.IsFalse(model.TryWither(10f), "Untilled/Tilled soil must not wither.");

            // Plant: Tilled -> PlantedDry
            var seedInput = new TileInteractionInput(false, 1, false, false, true, false, 0f);
            Assert.IsTrue(model.EvaluateCanInteract(in seedInput));
            Assert.AreEqual(FarmlandActionKind.Plant, model.EvaluateInteraction(in seedInput).Action);
            model.Plant(60f, 11f);
            Assert.AreEqual(TileState.PlantedDry, model.CurrentState);
            Assert.AreEqual(60f, model.GrowthDuration, 0.001f);

            // Water gating: < 10L cannot water
            var lowWaterInput = new TileInteractionInput(false, 1, false, false, false, true, 9.9f);
            Assert.IsFalse(model.EvaluateCanInteract(in lowWaterInput));
            var waterInput = new TileInteractionInput(false, 1, false, false, false, true, 25f);
            Assert.IsTrue(model.EvaluateCanInteract(in waterInput));
            Assert.AreEqual(FarmlandActionKind.Water, model.EvaluateInteraction(in waterInput).Action);
            model.Water(50f, 12f);
            Assert.AreEqual(TileState.PlantedWatered, model.CurrentState);
            Assert.AreEqual(50f, model.GrowthDuration, 0.001f);

            // Growing state rejects CanInteract
            Assert.IsFalse(model.EvaluateCanInteract(in waterInput));
            Assert.AreEqual(FarmlandActionKind.GrowingInfo, model.EvaluateInteraction(in waterInput).Action);

            // Tick to completion -> ReadyToHarvest -> CompleteHarvest -> Tilled
            TileTickResult mid = model.TickGrowth(25f, 1f, false, false, 0f, 37f);
            Assert.IsTrue(mid.Progressed);
            Assert.IsTrue(mid.VisualStageChanged);
            Assert.IsFalse(mid.TransitionedToReady);
            Assert.AreEqual(1, mid.VisualStage);

            TileTickResult done = model.TickGrowth(25f, 1f, false, false, 0f, 62f);
            Assert.IsTrue(done.TransitionedToReady);
            Assert.AreEqual(TileState.ReadyToHarvest, model.CurrentState);
            Assert.AreEqual(10f, model.GetRemainingPerfectTimingSeconds(62f), 0.001f);

            model.CompleteHarvest(65f);
            Assert.AreEqual(TileState.Tilled, model.CurrentState);
            Assert.AreEqual(0f, model.CurrentTimer, 0.001f);

            // Wither & Restore/Reset checks
            model.Plant(60f, 70f);
            Assert.IsTrue(model.TryWither(71f));
            Assert.AreEqual(TileState.Untilled, model.CurrentState);

            model.Restore(TileState.PlantedWatered, 1.5f, 99f, 40f, 30f);
            Assert.AreEqual(1f, model.GrowthProgress, 0.001f);
            Assert.AreEqual(40f, model.CurrentTimer, 0.001f);

            model.Reset(80f);
            Assert.AreEqual(TileState.Untilled, model.CurrentState);
            Assert.AreEqual(30f, model.GrowthDuration, 0.001f);
        }

        [Test]
        public void M21_FarmlandTileStateModel_AdvanceDayAndNightOverdrive()
        {
            // Normal night freezes growth when overdrive delta == 0
            var nightModel = new FarmlandTileStateModel();
            nightModel.Plant(100f, 0f);
            nightModel.Water(100f, 1f);
            nightModel.TickGrowth(10f, 1f, isNight: true, isHarvestMoonActive: false, nightOverdriveDelta: 0f, currentTime: 11f);
            Assert.AreEqual(0f, nightModel.CurrentTimer, 0.001f);
            Assert.IsFalse(nightModel.RipenedDuringOverdrive);

            // Bio-Catalyst overdrive advances timer at night and marks RipenedDuringOverdrive
            nightModel.TickGrowth(10f, 1f, isNight: true, isHarvestMoonActive: false, nightOverdriveDelta: 5f, currentTime: 21f);
            Assert.AreEqual(5f, nightModel.CurrentTimer, 0.001f);
            Assert.IsTrue(nightModel.RipenedDuringOverdrive);

            // Multi-day AdvanceDay: per MVP Version Guideline V0.1 (BUG 028), crops stay strictly frozen on sleep.
            var taroModel = new FarmlandTileStateModel();
            taroModel.Plant(200f, 0f);
            taroModel.Water(200f, 1f);
            TileAdvanceDayResult day1 = taroModel.AdvanceDay(200f, "seed_taro", 10f);
            Assert.IsTrue(day1.Progressed);
            Assert.IsTrue(day1.DriedOvernight);
            Assert.IsFalse(day1.TransitionedToReady);
            Assert.AreEqual(0f, taroModel.CurrentTimer, 0.001f);
            Assert.AreEqual(TileState.PlantedDry, taroModel.CurrentState);

            // Dry crop does not advance overnight
            TileAdvanceDayResult dryNight = taroModel.AdvanceDay(200f, "seed_taro", 20f);
            Assert.IsFalse(dryNight.Progressed);

            // Water again -> 2nd sleep still grants 0 overnight credit (stays frozen)
            taroModel.Water(200f, 21f);
            TileAdvanceDayResult day2 = taroModel.AdvanceDay(200f, "seed_taro", 30f);
            Assert.IsTrue(day2.Progressed);
            Assert.IsTrue(day2.DriedOvernight);
            Assert.IsFalse(day2.TransitionedToReady);
            Assert.AreEqual(0f, taroModel.CurrentTimer, 0.001f);
            Assert.AreEqual(TileState.PlantedDry, taroModel.CurrentState);
        }

        [Test]
        public void M21_FarmlandTile_DIPAndOCPStaticMetrics()
        {
            string tilePath = Path.Combine(ProjectRoot, "Assets/Scripts/Features/Farming/FarmlandTile.cs");
            Assert.IsTrue(File.Exists(tilePath), "FarmlandTile.cs must exist.");

            string text = File.ReadAllText(tilePath);
            int switchCount = Regex.Matches(text, @"\bswitch\s*\(").Count;
            int caseCount = Regex.Matches(text, @"\bcase\s+[^:]+:").Count;
            int instanceCount = Regex.Matches(text, @"\b[A-Z][A-Za-z0-9_]+\.Instance\b").Count;

            Assert.AreEqual(0, switchCount, "FarmlandTile.cs must have 0 switch statements after OCP descriptor refactor.");
            Assert.AreEqual(0, caseCount, "FarmlandTile.cs must have 0 switch case labels after OCP descriptor refactor.");
            Assert.LessOrEqual(instanceCount, 12,
                $"FarmlandTile.cs must reduce .Instance references by >=70% from 43 (<=12), found {instanceCount}.");
        }
    }
}
