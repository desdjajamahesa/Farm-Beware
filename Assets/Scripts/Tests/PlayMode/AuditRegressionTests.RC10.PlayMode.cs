using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using FarmBeware.Core.Runtime;
using FeaturesCombat;
using FeaturesEconomy;
using FeaturesFarming;
using FeaturesKitchen;
using FeaturesWorkbench;
using FeaturesWorkbench.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace FarmBeware.PlayModeTests
{
    [TestFixture]
    public class AuditRegressionTests_RC10_PlayMode
    {
        private readonly List<GameObject> _trackedObjects = new List<GameObject>();
        private readonly List<ScriptableObject> _trackedAssets = new List<ScriptableObject>();
        private readonly List<string> _unexpectedErrorLogs = new List<string>();
        private readonly List<string> _capturedInfoLogs = new List<string>();
        private bool _capturingLogs;

        [SetUp]
        public void SetUp()
        {
            _unexpectedErrorLogs.Clear();
            _capturedInfoLogs.Clear();
            _capturingLogs = true;
            Application.logMessageReceived += HandleLogMessage;

            CanvasHelper.ClearCache();
            CleanupSceneArtifacts();
            ServiceLocator.Reset();
        }

        [TearDown]
        public void TearDown()
        {
            if (_capturingLogs)
            {
                Application.logMessageReceived -= HandleLogMessage;
                _capturingLogs = false;
            }

            UIModalHelper.ClearAllPauseLocks();

            for (int i = _trackedObjects.Count - 1; i >= 0; i--)
            {
                if (_trackedObjects[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(_trackedObjects[i]);
                }
            }
            _trackedObjects.Clear();

            for (int i = _trackedAssets.Count - 1; i >= 0; i--)
            {
                if (_trackedAssets[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(_trackedAssets[i]);
                }
            }
            _trackedAssets.Clear();

            CleanupSceneArtifacts();
            ServiceLocator.Reset();
            CanvasHelper.ClearCache();
        }

        private void HandleLogMessage(string condition, string stackTrace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Assert || type == LogType.Exception)
            {
                _unexpectedErrorLogs.Add($"[{type}] {condition}");
            }
            else if (type == LogType.Log)
            {
                _capturedInfoLogs.Add(condition);
            }
        }

        private GameObject Track(GameObject go)
        {
            if (go != null) _trackedObjects.Add(go);
            return go;
        }

        private T TrackAsset<T>(T asset) where T : ScriptableObject
        {
            if (asset != null) _trackedAssets.Add(asset);
            return asset;
        }

        private ItemData CreateTestItem(string id, string displayName, int maxStack, ItemCategory category = ItemCategory.Material, int buyPrice = 0)
        {
            var item = TrackAsset(ScriptableObject.CreateInstance<ItemData>());
            item.itemId = id;
            item.itemName = displayName;
            item.maxStack = maxStack;
            item.category = category;
            item.buyPrice = buyPrice;
            item.sellPrice = Mathf.Max(1, buyPrice / 2);
            item.canSell = true;
            return item;
        }

        private static void CleanupSceneArtifacts()
        {
            DestroyAllOfType<WorldItemPickup>();
            DestroyAllOfType<FarmlandTile>();
            DestroyAllOfType<KitchenStove>();
            DestroyAllOfType<KitchenStation>();
            DestroyAllOfType<MerchantShopUI>();
            DestroyAllOfType<PlayerWeaponUpgradeState>();
            DestroyAllOfType<PlayerArmorUpgradeState>();
            DestroyAllOfType<PlayerWallet>();
            DestroyAllOfType<InventoryComponent>();
            DestroyAllOfType<ModalStackManager>();

            Canvas[] canvases = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < canvases.Length; i++)
            {
                if (canvases[i] != null && canvases[i].gameObject.name == "UI_Canvas")
                {
                    UnityEngine.Object.DestroyImmediate(canvases[i].gameObject);
                }
            }
        }

        private static void DestroyAllOfType<T>() where T : Component
        {
            T[] found = UnityEngine.Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < found.Length; i++)
            {
                if (found[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(found[i].gameObject);
                }
            }
        }

        [UnityTest]
        public IEnumerator RC10_InventoryComponent_ExposesExplicitCapacityAndRemainderContract()
        {
            MethodInfo canAddFullyMi = typeof(InventoryComponent).GetMethod(
                "CanAddItemFully",
                BindingFlags.Instance | BindingFlags.Public,
                null,
                new[] { typeof(ItemData), typeof(int) },
                null);
            MethodInfo addRemainderMi = typeof(InventoryComponent).GetMethod(
                "AddItemReturningRemainder",
                BindingFlags.Instance | BindingFlags.Public,
                null,
                new[] { typeof(ItemData), typeof(int) },
                null);

            Assert.IsNotNull(canAddFullyMi, "InventoryComponent must expose public CanAddItemFully(ItemData, int).");
            Assert.IsNotNull(addRemainderMi, "InventoryComponent must expose public AddItemReturningRemainder(ItemData, int).");

            var invGo = Track(new GameObject("Inventory_Contract_Test"));
            var inv = invGo.AddComponent<InventoryComponent>();
            inv.HasHotbar = false;
            inv.ResetInventory(2);
            yield return null;

            ItemData filler = CreateTestItem("test_filler_contract", "Filler", 1);
            ItemData crop = CreateTestItem("test_crop_contract", "Test Crop", 5, ItemCategory.Crop);

            inv.ReplaceItemAt(0, filler, 1);
            inv.ReplaceItemAt(1, crop, 3); // 2 remaining space

            Assert.IsTrue((bool)canAddFullyMi.Invoke(inv, new object[] { crop, 2 }), "CanAddItemFully must return true when exact capacity fits.");
            Assert.IsFalse((bool)canAddFullyMi.Invoke(inv, new object[] { crop, 3 }), "CanAddItemFully must return false when only partial space exists.");

            int remainderAfterPartial = (int)addRemainderMi.Invoke(inv, new object[] { crop, 4 });
            Assert.AreEqual(2, remainderAfterPartial, "AddItemReturningRemainder(4) with 2 free spaces must return remainder 2.");
            Assert.AreEqual(5, inv.CountItem(crop));

            int remainderWhenFull = (int)addRemainderMi.Invoke(inv, new object[] { crop, 3 });
            Assert.AreEqual(3, remainderWhenFull, "AddItemReturningRemainder(3) when full must return remainder 3.");
            Assert.AreEqual(5, inv.CountItem(crop));

            Assert.IsEmpty(_unexpectedErrorLogs, string.Join("\n", _unexpectedErrorLogs));
        }

        [UnityTest]
        public IEnumerator RC10_FarmlandTile_PartialSpaceHarvest_NoCropOrSeedDuplication()
        {
            ItemData crop = CreateTestItem("crop_test_pumpkin", "Test Crop", 5, ItemCategory.Crop);
            var seed = TrackAsset(ScriptableObject.CreateInstance<SeedItemData>());
            seed.itemId = "seed_test_pumpkin";
            seed.itemName = "Corn Seed";
            seed.maxStack = 5;
            seed.category = ItemCategory.Seed;
            seed.cropYield = crop;
            seed.minYield = 3;
            seed.maxYield = 3;

            ItemData filler = CreateTestItem("filler_harvest", "Filler", 1);

            var invGo = Track(new GameObject("Harvest_Inventory_Test"));
            var inv = invGo.AddComponent<InventoryComponent>();
            inv.HasHotbar = true;
            inv.ResetInventory(16);

            // Slots 0..13 full with fillers; slot 14 has 1 seed space left; slot 15 has 1 crop space left.
            for (int i = 0; i < 14; i++)
            {
                inv.ReplaceItemAt(i, filler, 1);
            }
            inv.ReplaceItemAt(14, seed, 4);
            inv.ReplaceItemAt(15, crop, 4);

            var tileGo = Track(new GameObject("FarmlandTile_Test"));
            var tile = tileGo.AddComponent<FarmlandTile>();
            yield return null;

            tile.RestoreCropState(TileState.ReadyToHarvest, seed, 1f, 30f, 30f);
            FieldInfo dirtyField = typeof(FarmlandTile).GetField("yieldDirtyVariant", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(dirtyField, "FarmlandTile.yieldDirtyVariant field not found.");
            dirtyField.SetValue(tile, false);

            int reportedYield = -1;
            Action<FarmlandTile, ItemData, int> onHarvested = (t, item, count) =>
            {
                if (t == tile) reportedYield = count;
            };
            FarmlandTile.OnAnyCropHarvested += onHarvested;

            try
            {
                MethodInfo harvestMethod = typeof(FarmlandTile).GetMethod("HarvestCrop", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.IsNotNull(harvestMethod, "FarmlandTile.HarvestCrop method not found.");
                harvestMethod.Invoke(tile, new object[] { inv, null });

                yield return new WaitForSeconds(0.75f);
            }
            finally
            {
                FarmlandTile.OnAnyCropHarvested -= onHarvested;
            }

            Assert.GreaterOrEqual(reportedYield, 3, "Harvest event must report rolled yieldCount >= 3.");

            int cropInBagAdded = inv.CountItem(crop) - 4;
            int seedInBagAdded = inv.CountItem(seed) - 4;

            int cropWorldDropped = 0;
            int seedWorldDropped = 0;
            WorldItemPickup[] pickups = UnityEngine.Object.FindObjectsByType<WorldItemPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < pickups.Length; i++)
            {
                if (pickups[i] == null) continue;
                if (pickups[i].item == crop) cropWorldDropped += pickups[i].quantity;
                else if (pickups[i].item == seed) seedWorldDropped += pickups[i].quantity;
            }

            Assert.AreEqual(1, cropInBagAdded, "Only 1 crop should fit into remaining slot space.");
            Assert.AreEqual(reportedYield - 1, cropWorldDropped, "World drop must spawn ONLY the crop remainder, never the full yieldCount.");
            Assert.AreEqual(reportedYield, cropInBagAdded + cropWorldDropped, "Total harvested crops (bag + world) must equal exact yieldCount.");

            int loggedSeedBonus = -1;
            for (int i = _capturedInfoLogs.Count - 1; i >= 0; i--)
            {
                var match = Regex.Match(_capturedInfoLogs[i], @"(\d+)x seeds");
                if (match.Success)
                {
                    loggedSeedBonus = int.Parse(match.Groups[1].Value);
                    break;
                }
            }
            Assert.Greater(loggedSeedBonus, 0, "Expected seed bonus count log from FarmlandTile harvest.");
            Assert.AreEqual(loggedSeedBonus, seedInBagAdded + seedWorldDropped, "Total harvested seeds (bag + world) must equal exact seedBonusCount.");

            Assert.IsEmpty(_unexpectedErrorLogs, string.Join("\n", _unexpectedErrorLogs));
        }

        [UnityTest]
        public IEnumerator RC10_KitchenStove_MultiIngredientCancelOverflow_PreservesAllIngredientsWithoutTransmutation()
        {
            ItemData taro = CreateTestItem("crop_taro_clean", "Clean Taro", 10, ItemCategory.Crop);
            ItemData coconut = CreateTestItem("mat_coconut", "Coconut", 10, ItemCategory.Material);
            ItemData dish = CreateTestItem("food_test_steamed_taro", "Steamed Taro", 10, ItemCategory.Food);
            ItemData filler = CreateTestItem("filler_stove", "Filler", 1);

            var recipe = TrackAsset(ScriptableObject.CreateInstance<KitchenRecipe>());
            recipe.recipeName = "Multi-Ingredient Test Dish";
            recipe.ingredients = new List<RecipeIngredient>
            {
                new RecipeIngredient { item = taro, quantity = 2 },
                new RecipeIngredient { item = coconut, quantity = 1 }
            };
            recipe.output = dish;
            recipe.outputCount = 1;
            recipe.processTime = 10f;
            recipe.waterRequired = 0f;

            var stoveGo = Track(new GameObject("KitchenStove_Test"));
            var stove = stoveGo.AddComponent<KitchenStove>();
            stove.SetRecipes(new[] { recipe });

            var invGo = Track(new GameObject("Stove_Inventory_Test"));
            var inv = invGo.AddComponent<InventoryComponent>();
            inv.HasHotbar = false;
            inv.ResetInventory(4);
            inv.ReplaceItemAt(0, taro, 2);
            inv.ReplaceItemAt(1, coconut, 1);
            inv.ReplaceItemAt(2, filler, 1);
            inv.ReplaceItemAt(3, filler, 1);

            yield return null;

            bool started = stove.StartCookingSlot(recipe, inv, 0);
            Assert.IsTrue(started, "KitchenStove must start multi-ingredient cooking.");
            Assert.AreEqual(0, inv.CountItem(taro));
            Assert.AreEqual(0, inv.CountItem(coconut));

            // Fill all 4 slots so rollback encounters zero free inventory capacity.
            inv.ReplaceItemAt(0, filler, 1);
            inv.ReplaceItemAt(1, filler, 1);

            stove.CancelSlotCooking(0, refundIngredients: true);
            Assert.IsTrue(stove.HasPendingOutput, "KitchenStove must hold overflow ingredients when bag is full.");

            // Free 2 slots and reclaim pending overflow items.
            inv.ReplaceItemAt(0, null, 0);
            inv.ReplaceItemAt(1, null, 0);

            bool claimed = stove.TryClaimPendingOutput(inv);
            Assert.IsTrue(claimed, "TryClaimPendingOutput must return overflow ingredients once space is available.");
            Assert.AreEqual(2, inv.CountItem(taro), "All 2x Clean Taro must be returned intact without being overwritten by Coconut.");
            Assert.AreEqual(1, inv.CountItem(coconut), "All 1x Coconut must be returned intact without quantity inflation.");
            Assert.IsFalse(stove.HasPendingOutput, "All pending overflow entries should be drained once reclaimed.");

            Assert.IsEmpty(_unexpectedErrorLogs, string.Join("\n", _unexpectedErrorLogs));
        }

        [UnityTest]
        public IEnumerator RC10_KitchenStation_PartialSpaceOutput_NoDuplication()
        {
            ItemData rawItem = CreateTestItem("crop_raw_station", "Raw Crop", 5, ItemCategory.Crop);
            ItemData cleanItem = CreateTestItem("crop_clean_station", "Clean Crop", 5, ItemCategory.Crop);
            ItemData filler = CreateTestItem("filler_station", "Filler", 1);

            var recipe = TrackAsset(ScriptableObject.CreateInstance<KitchenRecipe>());
            recipe.recipeName = "Wash Crop";
            recipe.input = rawItem;
            recipe.output = cleanItem;
            recipe.outputCount = 1;
            recipe.processTime = 0.05f;

            var targetGo = Track(new GameObject("Station_ResultTarget_Test"));
            var resultTarget = targetGo.AddComponent<InventoryComponent>();
            resultTarget.HasHotbar = false;
            resultTarget.ResetInventory(2);
            resultTarget.ReplaceItemAt(0, filler, 1);
            resultTarget.ReplaceItemAt(1, cleanItem, 4); // 1 remaining space

            var stationGo = Track(new GameObject("TestKitchenStation"));
            var stationInv = stationGo.AddComponent<InventoryComponent>();
            stationInv.HasHotbar = false;
            stationInv.ResetInventory(2);

            stationGo.SetActive(false);
            var station = stationGo.AddComponent<TestKitchenStation>();
            station.Configure(stationInv, resultTarget, recipe);
            stationGo.SetActive(true);
            yield return null;

            stationInv.AddItemAmount(rawItem, 3);
            yield return new WaitForSeconds(0.15f);

            int addedToTarget = resultTarget.CountItem(cleanItem) - 4;
            int leftoverInStation = stationInv.CountItem(cleanItem);

            Assert.AreEqual(1, addedToTarget, "Only 1 unit fits in resultTarget.");
            Assert.AreEqual(2, leftoverInStation, "Station must retain only the remainder (2), not full batch (3).");
            Assert.AreEqual(3, addedToTarget + leftoverInStation, "Total processed output across target and station must equal input count (3).");

            Assert.IsEmpty(_unexpectedErrorLogs, string.Join("\n", _unexpectedErrorLogs));
        }

        [UnityTest]
        public IEnumerator RC10_PlayerWeaponUpgradeState_CornNode1FullBag_DoesNotLoseSlingshot()
        {
            ItemDatabase db = ItemDatabase.Instance ?? Resources.Load<ItemDatabase>("Database/ItemDatabase");
            Assert.IsNotNull(db, "Database/ItemDatabase asset must load in Resources.");

            ItemData slingshot = db.GetItem("tool_weapon_corn_repeater");
            ItemData cleaver = db.GetItem("tool_weapon_root_cleaver");
            Assert.IsNotNull(slingshot, "ItemDatabase must contain 'tool_weapon_corn_repeater'.");
            Assert.IsNotNull(cleaver, "ItemDatabase must contain 'tool_weapon_root_cleaver'.");

            SpecializationNodeInfo cornNode1 = EquipmentUpgradeEvaluator.GetNodeInfo(SpecializationPath.Corn, 1);
            ItemData reqMat = !string.IsNullOrEmpty(cornNode1.RequiredMaterialId)
                ? db.GetItem(cornNode1.RequiredMaterialId)
                : null;

            var walletGo = Track(new GameObject("Upgrade_Wallet_Test"));
            var wallet = walletGo.AddComponent<PlayerWallet>();
            wallet.SetGold(Mathf.Max(20000, cornNode1.GoldCost + 1000));

            var playerGo = Track(new GameObject("Upgrade_Player_Test"));
            var inv = playerGo.AddComponent<InventoryComponent>();
            inv.HasHotbar = true;
            inv.ResetInventory(16);

            ItemData filler = CreateTestItem("filler_weapon_upgrade", "Filler", 1);
            inv.ReplaceItemAt(0, cleaver, 1);

            if (reqMat != null && cornNode1.RequiredMaterialCount > 0)
            {
                // Leave 2 extra materials after deduction so slot 1 remains occupied after Spend.
                inv.ReplaceItemAt(1, reqMat, cornNode1.RequiredMaterialCount + 2);
                for (int i = 2; i < 16; i++)
                {
                    inv.ReplaceItemAt(i, filler, 1);
                }
            }
            else
            {
                for (int i = 1; i < 16; i++)
                {
                    inv.ReplaceItemAt(i, filler, 1);
                }
            }

            var weaponState = playerGo.AddComponent<PlayerWeaponUpgradeState>();
            yield return null;

            bool unlocked = weaponState.SelectSpecialization(SpecializationPath.Corn, inv);
            Assert.IsTrue(unlocked, "SelectSpecialization(Corn) should succeed when gold and materials are sufficient.");

            int inBag = inv.CountItem(slingshot);
            int onGround = 0;
            WorldItemPickup[] pickups = UnityEngine.Object.FindObjectsByType<WorldItemPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < pickups.Length; i++)
            {
                if (pickups[i] != null && pickups[i].item == slingshot)
                {
                    onGround += pickups[i].quantity;
                }
            }

            Assert.AreEqual(1, inBag + onGround, "Homestead Slingshot must not be lost when backpack is completely full at Corn Node 1 unlock.");

            Assert.IsEmpty(_unexpectedErrorLogs, string.Join("\n", _unexpectedErrorLogs));
        }

        [UnityTest]
        public IEnumerator RC10_MerchantShopUI_PartialSpaceBuyAndRefund_NoFreeItemsOrAchievementInflation()
        {
            var walletGo = Track(new GameObject("Shop_Wallet_Test"));
            var wallet = walletGo.AddComponent<PlayerWallet>();
            wallet.SetGold(1000);

            var invGo = Track(new GameObject("Shop_Inventory_Test"));
            invGo.tag = "Player";
            var inv = invGo.AddComponent<InventoryComponent>();
            inv.HasHotbar = true;
            inv.ResetInventory(16);

            var shopGo = Track(new GameObject("Shop_UI_Test"));
            var shopUI = shopGo.AddComponent<MerchantShopUI>();
            FieldInfo invField = typeof(MerchantShopUI).GetField("playerInventory", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(invField, "MerchantShopUI.playerInventory field not found.");
            invField.SetValue(shopUI, inv);

            MethodInfo buyMethod = typeof(MerchantShopUI).GetMethod("TryBuyItem", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(buyMethod, "MerchantShopUI.TryBuyItem method not found.");

            ItemData buyItem = CreateTestItem("seed_shop_audit", "Shop Audit Seed", 5, ItemCategory.Seed, buyPrice: 100);
            ItemData filler = CreateTestItem("filler_shop_audit", "Filler", 1);

            yield return null;

            int reportedGoldEarned = 0;
            Action<int> onGoldEarned = g => reportedGoldEarned += g;
            AchievementTelemetryHooks.OnGoldEarned += onGoldEarned;

            try
            {
                // Sub-case A: Partial space (only 2 left out of 5 requested) must reject upfront.
                for (int i = 0; i < 15; i++)
                {
                    inv.ReplaceItemAt(i, filler, 1);
                }
                inv.ReplaceItemAt(15, buyItem, 3);

                buyMethod.Invoke(shopUI, new object[] { buyItem, 5 });
                Assert.AreEqual(1000, wallet.CurrentGold, "Partial-space buy must not deduct gold.");
                Assert.AreEqual(3, inv.CountItem(buyItem), "Partial-space buy must not grant extra items.");
                Assert.AreEqual(0, reportedGoldEarned, "Partial-space rejection must not inflate OnGoldEarned.");

                // Sub-case B: Rollback refund path (simulate space becoming partial mid-transaction during SpendGold).
                inv.ReplaceItemAt(15, null, 0); // 5 space free so pre-flight passes
                bool injectedMidTx = false;
                Action<int> onGoldChangedDuringBuy = _ =>
                {
                    if (!injectedMidTx)
                    {
                        injectedMidTx = true;
                        inv.ReplaceItemAt(15, buyItem, 3); // leave only 2 space when AddItem runs
                    }
                };
                wallet.OnGoldChanged += onGoldChangedDuringBuy;
                try
                {
                    buyMethod.Invoke(shopUI, new object[] { buyItem, 5 });
                }
                finally
                {
                    wallet.OnGoldChanged -= onGoldChangedDuringBuy;
                }

                Assert.IsTrue(injectedMidTx, "Test setup must reach SpendGold rollback path.");
                Assert.AreEqual(1000, wallet.CurrentGold, "Failed atomic buy rollback must restore exact gold.");
                Assert.AreEqual(3, inv.CountItem(buyItem), "Failed atomic buy rollback must leave zero free purchased items.");
                Assert.AreEqual(0, reportedGoldEarned, "Rollback gold refund must NEVER trigger AchievementTelemetryHooks.OnGoldEarned.");
            }
            finally
            {
                AchievementTelemetryHooks.OnGoldEarned -= onGoldEarned;
            }

            Assert.IsEmpty(_unexpectedErrorLogs, string.Join("\n", _unexpectedErrorLogs));
        }

        private sealed class TestKitchenStation : KitchenStation
        {
            private KitchenRecipe _recipe;

            public void Configure(InventoryComponent stationInv, InventoryComponent targetInv, KitchenRecipe recipe)
            {
                stationInventory = stationInv;
                resultTarget = targetInv;
                _recipe = recipe;
            }

            protected override KitchenRecipe FindRecipeFor(ItemData item, int slotIndex)
            {
                if (_recipe != null && _recipe.input == item)
                {
                    return _recipe;
                }
                return null;
            }
        }
    }
}
