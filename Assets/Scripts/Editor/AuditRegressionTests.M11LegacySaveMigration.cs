using System.Collections.Generic;
using FeaturesSaveSystem;
using NUnit.Framework;
using UnityEngine;

namespace FarmBeware.EditorTests
{
    [TestFixture]
    public class AuditRegressionTests_M11LegacySaveMigration
    {
        [Test]
        public void M11_LegacySaveWithoutStorageEntries_PreservesDefaultStorage()
        {
            Assert.IsTrue(
                LegacySaveMigrationRules.ShouldPreserveDefaultStorageContainers(null),
                "Null containerInventories must preserve default StorageChest contents.");

            Assert.IsTrue(
                LegacySaveMigrationRules.ShouldPreserveDefaultStorageContainers(new List<SavedContainerInventory>()),
                "Empty containerInventories list (JsonUtility default for omitted JSON array) must preserve default StorageChest contents.");

            var nonStorageOnly = new List<SavedContainerInventory>
            {
                new SavedContainerInventory { containerId = "Refrigerator", slots = new List<SavedInventorySlot>() },
                new SavedContainerInventory { containerId = "KitchenSink", slots = new List<SavedInventorySlot>() },
            };
            Assert.IsTrue(
                LegacySaveMigrationRules.ShouldPreserveDefaultStorageContainers(nonStorageOnly),
                "Legacy save with only Refrigerator/KitchenSink entries must preserve default StorageChest contents.");

            const string legacyV022Json = @"{
                ""saveVersion"": 1,
                ""currentDay"": 2,
                ""gold"": 450
            }";
            GameSaveData parsedLegacy = JsonUtility.FromJson<GameSaveData>(legacyV022Json);
            Assert.IsNotNull(parsedLegacy);
            Assert.IsTrue(
                LegacySaveMigrationRules.ShouldPreserveDefaultStorageContainers(parsedLegacy.containerInventories),
                "Deserialized legacy v0.2.2 JSON omitting containerInventories must preserve default StorageChest contents.");
        }

        [Test]
        public void M11_CurrentSaveWithExplicitEmptyStorageEntry_ClearsDefaultStorage()
        {
            var explicitEmptyStorage = new List<SavedContainerInventory>
            {
                new SavedContainerInventory
                {
                    containerId = "Storage:StorageChest",
                    slots = new List<SavedInventorySlot>()
                }
            };

            Assert.IsFalse(
                LegacySaveMigrationRules.ShouldPreserveDefaultStorageContainers(explicitEmptyStorage),
                "Explicit Storage:* entry with 0 items means player emptied the chest and must not preserve defaults.");

            var legacyChestKeyEmpty = new List<SavedContainerInventory>
            {
                new SavedContainerInventory
                {
                    containerId = "StorageChest",
                    slots = new List<SavedInventorySlot>()
                }
            };

            Assert.IsFalse(
                LegacySaveMigrationRules.ShouldPreserveDefaultStorageContainers(legacyChestKeyEmpty),
                "Explicit StorageChest entry with 0 items must not preserve defaults.");
        }

        [Test]
        public void M11_CurrentSaveWithPopulatedStorageEntry_HydratesStorage()
        {
            var populatedStorage = new List<SavedContainerInventory>
            {
                new SavedContainerInventory
                {
                    containerId = "Storage:StorageChest",
                    slots = new List<SavedInventorySlot>
                    {
                        new SavedInventorySlot { slotIndex = 0, itemId = "seed_sweet_potato", quantity = 5 }
                    }
                }
            };

            Assert.IsFalse(
                LegacySaveMigrationRules.ShouldPreserveDefaultStorageContainers(populatedStorage),
                "Populated Storage:* entry must replace defaults with saved items.");
        }
    }
}
