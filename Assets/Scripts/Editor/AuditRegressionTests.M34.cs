using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using FarmBeware.Core.Runtime;
using FeaturesFarming;
using FeaturesKitchen;
using FeaturesSaveSystem;
using FeaturesSaveSystem.Contributors;
using FeaturesSaveSystem.Core;
using NUnit.Framework;
using UnityEngine;

namespace FarmBeware.EditorTests
{
    [TestFixture]
    public class AuditRegressionTests_M34SaveSystem
    {
        private static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        private sealed class FakeOrderedContributor : ISaveStateContributor
        {
            private readonly List<string> _captureLog;
            private readonly List<string> _hydrateLog;
            private readonly Action _onHydrate;

            public string ContributorId { get; }
            public int CaptureOrder { get; }
            public int HydrationOrder { get; }
            public bool CachesCleared { get; private set; }

            public FakeOrderedContributor(
                string id,
                int captureOrder,
                int hydrationOrder,
                List<string> captureLog,
                List<string> hydrateLog,
                Action onHydrate = null)
            {
                ContributorId = id;
                CaptureOrder = captureOrder;
                HydrationOrder = hydrationOrder;
                _captureLog = captureLog;
                _hydrateLog = hydrateLog;
                _onHydrate = onHydrate;
            }

            public void Capture(GameSaveData data, SaveContributorContext context) => _captureLog?.Add(ContributorId);

            public void Hydrate(GameSaveData data, SaveContributorContext context)
            {
                _hydrateLog?.Add(ContributorId);
                _onHydrate?.Invoke();
            }

            public void ClearCaches() => CachesCleared = true;
        }

        [Test]
        public void M34_SaveStateOrchestrator_DeterministicCaptureAndHydrationOrder_RegardlessOfRegistrationOrder()
        {
            var captureLog = new List<string>(4);
            var hydrateLog = new List<string>(4);
            var orchestrator = new SaveStateOrchestrator();
            var context = new SaveContributorContext();

            // Register deliberately out of order, with distinct CaptureOrder vs HydrationOrder
            Assert.IsTrue(orchestrator.Register(new FakeOrderedContributor("LateCapture_EarlyHydrate", 300, 10, captureLog, hydrateLog)));
            Assert.IsTrue(orchestrator.Register(new FakeOrderedContributor("EarlyCapture_LateHydrate", 10, 300, captureLog, hydrateLog)));
            Assert.IsTrue(orchestrator.Register(new FakeOrderedContributor("Mid_TieA", 100, 100, captureLog, hydrateLog)));
            Assert.IsTrue(orchestrator.Register(new FakeOrderedContributor("Mid_TieB", 100, 100, captureLog, hydrateLog)));
            Assert.IsFalse(orchestrator.Register(new FakeOrderedContributor("Mid_TieA", 1, 1, captureLog, hydrateLog)),
                "Duplicate ContributorId registration must be rejected.");
            Assert.AreEqual(4, orchestrator.ContributorCount);

            var data = new GameSaveData();
            orchestrator.CaptureAll(data, context);
            CollectionAssert.AreEqual(
                new[] { "EarlyCapture_LateHydrate", "Mid_TieA", "Mid_TieB", "LateCapture_EarlyHydrate" },
                captureLog);

            orchestrator.HydrateAll(data, context);
            CollectionAssert.AreEqual(
                new[] { "LateCapture_EarlyHydrate", "Mid_TieA", "Mid_TieB", "EarlyCapture_LateHydrate" },
                hydrateLog);

            orchestrator.ClearAllCaches(context);

            // Verify real default contributor HydrationOrder invariants (Player/Economy/Kitchen -> Time -> Combat/Farming -> Progression)
            var prodOrder = new SaveStateOrchestrator();
            prodOrder.Register(new ProgressionSaveContributor());
            prodOrder.Register(new CombatAndFarmingSaveContributor());
            prodOrder.Register(new KitchenAndWaterSaveContributor());
            prodOrder.Register(new TimeAndAtmosphereSaveContributor());
            prodOrder.Register(new EconomyAndContainersSaveContributor());
            prodOrder.Register(new PlayerAndEquipmentSaveContributor());

            var snapshot = new List<string>(6);
            prodOrder.GetHydrationOrderSnapshot(snapshot);
            CollectionAssert.AreEqual(
                new[]
                {
                    "PlayerAndEquipment",
                    "EconomyAndContainers",
                    "KitchenAndWater",
                    "TimeAndAtmosphere",
                    "CombatAndFarming",
                    "Progression"
                },
                snapshot);
        }

        [Test]
        public void M34_SaveStateOrchestrator_LegacyEmptyNullPayloads_SafeFallbackAndIsolation()
        {
            var orchestrator = new SaveStateOrchestrator();
            orchestrator.Register(new PlayerAndEquipmentSaveContributor());
            orchestrator.Register(new EconomyAndContainersSaveContributor());
            orchestrator.Register(new KitchenAndWaterSaveContributor());
            orchestrator.Register(new TimeAndAtmosphereSaveContributor());
            orchestrator.Register(new CombatAndFarmingSaveContributor());
            orchestrator.Register(new ProgressionSaveContributor());

            var context = new SaveContributorContext();
            context.BeginPass();

            var emptyLegacyData = new GameSaveData
            {
                currentDay = 0,
                containerInventories = null,
                farmlandTiles = null,
                activeEnemies = null,
                activeBuffs = null,
                stoveBurnerSlots = null,
                equippedSlots = null,
                questPayload = null,
                achievementPayload = null
            };

            Assert.DoesNotThrow(() => orchestrator.CaptureAll(emptyLegacyData, context));
            Assert.DoesNotThrow(() => orchestrator.HydrateAll(emptyLegacyData, context));
            Assert.DoesNotThrow(() => orchestrator.HydrateAll(null, context));

            // M1.1 / RC09 legacy storage container rule parity
            Assert.IsTrue(LegacySaveMigrationRules.ShouldPreserveDefaultStorageContainers(emptyLegacyData.containerInventories));
            Assert.IsTrue(LegacySaveMigrationRules.ShouldPreserveDefaultStorageContainers(
                new List<SavedContainerInventory> { new SavedContainerInventory { containerId = "Refrigerator" } }));
            Assert.IsFalse(LegacySaveMigrationRules.ShouldPreserveDefaultStorageContainers(
                new List<SavedContainerInventory> { new SavedContainerInventory { containerId = "Storage:Props/StorageChest" } }));

            orchestrator.ClearAllCaches(context);
        }

        [Test]
        public void M34_GameSaveData_JsonUtilityRoundTrip_PreservesProtectedDtoContracts()
        {
            var original = new GameSaveData
            {
                saveVersion = 1,
                gold = 450,
                currentDay = 12,
                currentPhase = 1,
                currentHour = 19.5f,
                kitchenSinkLevel = 2,
                kitchenStoveLevel = 3,
                waterBottleLevel = 2,
                waterBottleAmount = 75f,
                plantWatererLevel = 2,
                plantWatererAmount = 50f,
                weaponLevel = 4,
                armorLevel = 3,
                selectedHotbarIndex = 2,
                hasCompletedDay100Ending = false,
                metadata = new SaveMetadata
                {
                    saveId = "slot_1",
                    displayName = "Day 12 Night",
                    dayNumber = 12,
                    phaseName = "Night",
                    gold = 450
                }
            };
            original.inventorySlots.Add(new SavedInventorySlot { slotIndex = 0, itemId = "sweet_potato", quantity = 5 });
            original.containerInventories.Add(new SavedContainerInventory
            {
                containerId = "Storage:House/StorageChest",
                slots = new List<SavedInventorySlot>
                {
                    new SavedInventorySlot { slotIndex = 1, itemId = "taro_seed", quantity = 3 }
                }
            });
            original.farmlandTiles.Add(new SavedFarmlandTile
            {
                tileName = "Plot_01",
                tileState = 2,
                seedItemId = "corn_seed",
                growthProgress = 0.5f,
                remainingPerfectTimingSeconds = 4.2f
            });
            original.activeBuffs.Add(new SavedActiveBuff
            {
                buffName = "Baked Sweet Potato",
                buffType = 1,
                value = 15f,
                duration = 120f,
                remainingDuration = 95f
            });

            string json = JsonUtility.ToJson(original);
            GameSaveData decoded = JsonUtility.FromJson<GameSaveData>(json);

            Assert.IsNotNull(decoded);
            Assert.AreEqual(450, decoded.gold);
            Assert.AreEqual(12, decoded.currentDay);
            Assert.AreEqual(19.5f, decoded.currentHour, 0.001f);
            Assert.AreEqual(3, decoded.kitchenStoveLevel);
            Assert.AreEqual("slot_1", decoded.metadata.saveId);
            Assert.AreEqual(1, decoded.inventorySlots.Count);
            Assert.AreEqual("sweet_potato", decoded.inventorySlots[0].itemId);
            Assert.AreEqual(1, decoded.containerInventories.Count);
            Assert.AreEqual("Storage:House/StorageChest", decoded.containerInventories[0].containerId);
            Assert.AreEqual(1, decoded.farmlandTiles.Count);
            Assert.AreEqual(4.2f, decoded.farmlandTiles[0].remainingPerfectTimingSeconds, 0.001f);
            Assert.AreEqual(1, decoded.activeBuffs.Count);
            Assert.AreEqual("Baked Sweet Potato", decoded.activeBuffs[0].buffName);
        }

        [Test]
        public void M34_SaveSystem_AggregateSolidDipLinqAndDtoGuards()
        {
            string saveRoot = Path.Combine(ProjectRoot, "Assets/Scripts/Features/SaveSystem");
            string stateCapturePath = Path.Combine(saveRoot, "SaveSystemManager.StateCapture.cs");
            Assert.IsTrue(File.Exists(stateCapturePath));

            string stateCaptureSrc = File.ReadAllText(stateCapturePath);
            int stateCaptureLoc = File.ReadAllLines(stateCapturePath).Length;
            int stateCaptureInstances = Regex.Matches(stateCaptureSrc, @"\.Instance\b").Count;

            Assert.Less(stateCaptureLoc, 350, $"SaveSystemManager.StateCapture.cs must be slimmed < 350 LOC; got {stateCaptureLoc}.");
            Assert.LessOrEqual(stateCaptureInstances, 20, $"SaveSystemManager.StateCapture.cs .Instance must be <= 20; got {stateCaptureInstances}.");

            string[] allSaveFiles = Directory.GetFiles(saveRoot, "*.cs", SearchOption.AllDirectories);
            int totalSaveInstances = 0;
            int coreAndContributorInstances = 0;

            foreach (string path in allSaveFiles)
            {
                string src = File.ReadAllText(path);
                string rel = path.Substring(saveRoot.Length).Replace('\\', '/');
                int instCount = Regex.Matches(src, @"\.Instance\b").Count;
                totalSaveInstances += instCount;

                if (rel.StartsWith("/Core/", StringComparison.OrdinalIgnoreCase) ||
                    rel.StartsWith("/Contributors/", StringComparison.OrdinalIgnoreCase))
                {
                    coreAndContributorInstances += instCount;
                }

                Assert.IsFalse(src.Contains("using System.Linq;"), $"{rel} must not use System.Linq.");
                Assert.AreEqual(0, Regex.Matches(src, @"\bCamera\.main\b").Count, $"{rel} must not call Camera.main.");
                Assert.IsFalse(Regex.IsMatch(src, @"GameObject\.Find\w*\([^)]*\)\s*\?\?"),
                    $"{rel} must not use ?? on GameObject (UNT0007).");
            }

            Assert.AreEqual(0, coreAndContributorInstances,
                "SaveSystem/Core and SaveSystem/Contributors must have 0 .Instance calls.");
            Assert.LessOrEqual(totalSaveInstances, 60,
                $"Aggregate .Instance across SaveSystem/ must be <= 60 (was 158); got {totalSaveInstances}.");

            // Protected reflection & static contracts used by RC07 / RC09 / GameplayAndHUDTests
            Type saveMgrType = typeof(SaveSystemManager);
            Assert.IsNotNull(saveMgrType.GetMethod("CaptureCurrentGameState", BindingFlags.Instance | BindingFlags.NonPublic));
            Assert.IsNotNull(saveMgrType.GetMethod("ApplyLoadedGameState", BindingFlags.Instance | BindingFlags.NonPublic));
            Assert.IsNotNull(saveMgrType.GetMethod(
                "RestoreV04HomesteadLevelsAndWater",
                BindingFlags.Public | BindingFlags.Static,
                null,
                new[] { typeof(GameSaveData), typeof(KitchenSinkInteractable), typeof(KitchenStove), typeof(PlayerWaterBottle), typeof(PlantWaterer) },
                null));

            // Protected DTO fields on GameSaveData
            Type dtoType = typeof(GameSaveData);
            string[] criticalDtoFields =
            {
                "saveVersion", "metadata", "gold", "currentDay", "currentPhase", "currentHour",
                "inventorySlots", "containerInventories", "farmlandTiles", "activeEnemies",
                "activeBuffs", "stoveBurnerSlots", "equippedSlots", "questPayload", "achievementPayload"
            };
            foreach (string fieldName in criticalDtoFields)
            {
                Assert.IsNotNull(dtoType.GetField(fieldName, BindingFlags.Public | BindingFlags.Instance),
                    $"Protected JsonUtility DTO field GameSaveData.{fieldName} must remain intact.");
            }
        }
    }
}
