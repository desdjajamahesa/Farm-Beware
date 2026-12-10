using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using FarmBeware.Core.Runtime;
using FeaturesEconomy;
using FeaturesEconomy.Core;
using NUnit.Framework;
using UnityEngine;

namespace FarmBeware.EditorTests
{
    [TestFixture]
    public class AuditRegressionTests_M23MerchantShopUI
    {
        private static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        [Test]
        public void M23_CatalogPresenter_TabFilteringAndMetadataClassification()
        {
            var created = new List<ItemData>();
            try
            {
                SeedItemData seed = ScriptableObject.CreateInstance<SeedItemData>();
                seed.itemId = "seed_sweet_potato";
                seed.itemName = "Sweet Potato Seed";
                seed.category = ItemCategory.Seed;
                seed.buyPrice = 20;
                seed.sellPrice = 5;
                created.Add(seed);

                EquipmentItemData lockedArmor = ScriptableObject.CreateInstance<EquipmentItemData>();
                lockedArmor.itemId = "equip_taro_chest";
                lockedArmor.itemName = "Taro Brigandine";
                lockedArmor.slotType = EquipmentSlotType.Chest;
                lockedArmor.unlockDay = 41;
                lockedArmor.buyPrice = 500;
                lockedArmor.bonusHealth = 40;
                lockedArmor.bonusDefense = 8;
                created.Add(lockedArmor);

                ToolItemData cleaver = ScriptableObject.CreateInstance<ToolItemData>();
                cleaver.itemId = "tool_weapon_root_cleaver";
                cleaver.itemName = "Root Cleaver";
                cleaver.buyPrice = 250;
                cleaver.sellPrice = 100;
                created.Add(cleaver);

                FoodItemData waterBottle = ScriptableObject.CreateInstance<FoodItemData>();
                waterBottle.itemId = "food_bottle_water";
                waterBottle.itemName = "Bottle of Water";
                waterBottle.category = ItemCategory.Material;
                waterBottle.foodCategory = ItemData.FoodCategory.None;
                waterBottle.buyPrice = 30;
                created.Add(waterBottle);

                FoodItemData finishedDish = ScriptableObject.CreateInstance<FoodItemData>();
                finishedDish.itemId = "food_dish_stew";
                finishedDish.itemName = "Heartroot Stew";
                finishedDish.foodCategory = ItemData.FoodCategory.Dish;
                finishedDish.buyPrice = 120;
                created.Add(finishedDish);

                ItemData dirtyCrop = ScriptableObject.CreateInstance<ItemData>();
                dirtyCrop.itemId = "crop_taro_dirty";
                dirtyCrop.itemName = "Dirty Taro";
                dirtyCrop.category = ItemCategory.Crop;
                dirtyCrop.isDirty = true;
                dirtyCrop.buyPrice = 10;
                dirtyCrop.sellPrice = 25;
                created.Add(dirtyCrop);

                Assert.IsTrue(MerchantCatalogPresenter.IsShopCatalogEligible(seed));
                Assert.IsTrue(MerchantCatalogPresenter.IsShopCatalogEligible(lockedArmor));
                Assert.IsTrue(MerchantCatalogPresenter.IsShopCatalogEligible(cleaver));
                Assert.IsTrue(MerchantCatalogPresenter.IsShopCatalogEligible(waterBottle));
                Assert.IsFalse(MerchantCatalogPresenter.IsShopCatalogEligible(finishedDish), "Dishes must never enter merchant stock.");
                Assert.IsFalse(MerchantCatalogPresenter.IsShopCatalogEligible(dirtyCrop), "Dirty crops must not be sold in merchant buy stock.");

                Assert.IsTrue(MerchantCatalogPresenter.IsCampaignBossDay(40));
                Assert.IsTrue(MerchantCatalogPresenter.IsCampaignBossDay(100));
                Assert.IsFalse(MerchantCatalogPresenter.IsCampaignBossDay(41));

                var results = new List<ItemData>();
                MerchantCatalogPresenter.FilterCatalog(created, MerchantShopUI.ShopCategoryFilter.All, currentDay: 10, results);
                Assert.IsTrue(results.Contains(seed));
                Assert.IsTrue(results.Contains(cleaver));
                Assert.IsTrue(results.Contains(waterBottle));
                Assert.IsFalse(results.Contains(lockedArmor), "Day 41 equipment must be filtered out on Day 10.");

                MerchantCatalogPresenter.FilterCatalog(created, MerchantShopUI.ShopCategoryFilter.WeaponsAndArmor, currentDay: 45, results);
                CollectionAssert.AreEquivalent(new ItemData[] { lockedArmor, cleaver }, results);

                MerchantCatalogPresenter.FilterCatalog(created, MerchantShopUI.ShopCategoryFilter.Seeds, currentDay: 45, results);
                CollectionAssert.AreEquivalent(new ItemData[] { seed }, results);

                MerchantCatalogPresenter.FilterCatalog(created, MerchantShopUI.ShopCategoryFilter.Supplies, currentDay: 45, results);
                CollectionAssert.Contains(results, waterBottle);
                Assert.IsFalse(results.Contains(seed));
                Assert.IsFalse(results.Contains(cleaver));

                Assert.IsTrue(MerchantCatalogPresenter.ShowsLandDeedForFilter(MerchantShopUI.ShopCategoryFilter.All));
                Assert.IsTrue(MerchantCatalogPresenter.ShowsLandDeedForFilter(MerchantShopUI.ShopCategoryFilter.Supplies));
                Assert.IsFalse(MerchantCatalogPresenter.ShowsLandDeedForFilter(MerchantShopUI.ShopCategoryFilter.Seeds));
                Assert.IsFalse(MerchantCatalogPresenter.ShowsLandDeedForFilter(MerchantShopUI.ShopCategoryFilter.WeaponsAndArmor));
            }
            finally
            {
                for (int i = 0; i < created.Count; i++)
                {
                    if (created[i] != null) Object.DestroyImmediate(created[i]);
                }
            }
        }

        [Test]
        public void M23_PricingFormatter_BuySellDirtyDiscountAndFormatting()
        {
            EquipmentItemData eq = null;
            try
            {
                Assert.AreEqual(50, ShopPricingFormatter.ApplyDirtyDiscount(100, isDirty: true));
                Assert.AreEqual(1, ShopPricingFormatter.ApplyDirtyDiscount(1, isDirty: true), "Dirty 50% discount must clamp to at least 1 G.");
                Assert.AreEqual(80, ShopPricingFormatter.ApplyDirtyDiscount(80, isDirty: false));
                Assert.AreEqual(0, ShopPricingFormatter.ApplyDirtyDiscount(0, isDirty: true));

                Assert.AreEqual(250, ShopPricingFormatter.CalculateTotalCost(50, 5));
                Assert.AreEqual(0, ShopPricingFormatter.CalculateTotalCost(50, 0));
                Assert.AreEqual(0, ShopPricingFormatter.CalculateTotalCost(-10, 3));

                Assert.IsTrue(ShopPricingFormatter.CanAfford(250, 50, 5));
                Assert.IsFalse(ShopPricingFormatter.CanAfford(249, 50, 5));
                Assert.IsFalse(ShopPricingFormatter.CanAfford(500, 0, 1));

                Assert.AreEqual(42, ShopPricingFormatter.ResolveSellUnitPrice(42, 30, isDirty: true));
                Assert.AreEqual(25, ShopPricingFormatter.ResolveSellUnitPrice(0, 50, isDirty: true, applyDirtyDiscountOnFallback: true));
                Assert.AreEqual(ShopPricingFormatter.DefaultFallbackSellPrice, ShopPricingFormatter.ResolveSellUnitPrice(0, 0, isDirty: false));

                eq = ScriptableObject.CreateInstance<EquipmentItemData>();
                eq.itemId = "equip_sp_boots";
                eq.itemName = "Tuber Boots";
                eq.slotType = EquipmentSlotType.Boots;
                eq.buyPrice = 300;
                eq.bonusMoveSpeed = 0.15f;
                eq.bonusCriticalChance = 0.05f;

                ShopItemDescriptor descriptor = MerchantCatalogPresenter.Describe(eq);
                string rowText = ShopPricingFormatter.FormatBuyRowInfo(in descriptor, ownedCount: 2, isEquipped: true);
                StringAssert.Contains("[BOOTS]", rowText);
                StringAssert.Contains("[EQUIPPED]", rowText);
                StringAssert.Contains("(x2 in bag)", rowText);
                StringAssert.Contains("SPD +15%", rowText);
                StringAssert.Contains("CRIT +5%", rowText);

                Assert.AreEqual("Buy 1", ShopPricingFormatter.FormatBuy1Label(true));
                Assert.AreEqual("No Gold", ShopPricingFormatter.FormatBuy1Label(false));
                Assert.AreEqual("Buy 5 (250G)", ShopPricingFormatter.FormatBuy5Label(false, 250));
                Assert.AreEqual("MAX PLOTS", ShopPricingFormatter.FormatLandDeedButtonLabel(true, true, 1000));
            }
            finally
            {
                if (eq != null) Object.DestroyImmediate(eq);
            }
        }

        [Test]
        public void M23_TransactionValidation_BuyAffordabilityCapacityUnlockAndBounds()
        {
            EquipmentItemData eq = null;
            SeedItemData seed = null;
            try
            {
                eq = ScriptableObject.CreateInstance<EquipmentItemData>();
                eq.itemId = "equip_corn_helm";
                eq.itemName = "Corn Crown";
                eq.unlockDay = 71;
                eq.buyPrice = 800;

                BuyValidationResult locked = MerchantCatalogPresenter.ValidateBuy(eq, requestedQuantity: 1, currentDay: 40, playerGold: 5000, canAddFully: true);
                Assert.AreEqual(BuyValidationStatus.LockedUntilDay, locked.Status);
                Assert.AreEqual(71, locked.UnlockDay);

                BuyValidationResult noGold = MerchantCatalogPresenter.ValidateBuy(eq, requestedQuantity: 1, currentDay: 71, playerGold: 799, canAddFully: true);
                Assert.AreEqual(BuyValidationStatus.InsufficientFunds, noGold.Status);
                Assert.AreEqual(800, noGold.TotalCost);

                BuyValidationResult fullBag = MerchantCatalogPresenter.ValidateBuy(eq, requestedQuantity: 1, currentDay: 71, playerGold: 1000, canAddFully: false);
                Assert.AreEqual(BuyValidationStatus.BackpackFull, fullBag.Status);

                seed = ScriptableObject.CreateInstance<SeedItemData>();
                seed.itemId = "seed_taro";
                seed.itemName = "Taro Seed";
                seed.buyPrice = 35;

                BuyValidationResult badZero = MerchantCatalogPresenter.ValidateBuy(seed, requestedQuantity: 0, currentDay: 1, playerGold: 500, canAddFully: true);
                BuyValidationResult badNeg = MerchantCatalogPresenter.ValidateBuy(seed, requestedQuantity: -3, currentDay: 1, playerGold: 500, canAddFully: true);
                Assert.AreEqual(BuyValidationStatus.InvalidInput, badZero.Status);
                Assert.AreEqual(BuyValidationStatus.InvalidInput, badNeg.Status);

                BuyValidationResult ok = MerchantCatalogPresenter.ValidateBuy(seed, requestedQuantity: 5, currentDay: 1, playerGold: 175, canAddFully: true);
                Assert.IsTrue(ok.IsValid);
                Assert.AreEqual(175, ok.TotalCost);
                Assert.AreEqual(5, ok.Quantity);
            }
            finally
            {
                if (eq != null) Object.DestroyImmediate(eq);
                if (seed != null) Object.DestroyImmediate(seed);
            }
        }

        [Test]
        public void M23_TransactionValidation_SellClampingUnsellableAndZeroStock()
        {
            ItemData crop = null;
            ItemData bossCore = null;
            ToolItemData hoe = null;
            try
            {
                crop = ScriptableObject.CreateInstance<ItemData>();
                crop.itemId = "crop_sweet_potato";
                crop.itemName = "Sweet Potato";
                crop.category = ItemCategory.Crop;
                crop.canSell = true;
                crop.sellPrice = 40;

                bossCore = ScriptableObject.CreateInstance<ItemData>();
                bossCore.itemId = "mat_tuber_core";
                bossCore.itemName = "Tuber Core";
                bossCore.category = ItemCategory.Material;
                bossCore.canSell = false;
                bossCore.sellPrice = 0;

                hoe = ScriptableObject.CreateInstance<ToolItemData>();
                hoe.itemId = "tool_hoe";
                hoe.itemName = "Farm Hoe";
                hoe.canSell = true;
                hoe.sellPrice = 50;

                Assert.IsFalse(MerchantCatalogPresenter.IsUnsellableKeyItem(crop));
                Assert.IsTrue(MerchantCatalogPresenter.IsUnsellableKeyItem(bossCore));
                Assert.IsTrue(MerchantCatalogPresenter.IsUnsellableKeyItem(hoe));

                SellValidationResult blockedKey = MerchantCatalogPresenter.ValidateSell(bossCore, requestedQuantity: 1, ownedQuantity: 3, unitPrice: 100);
                Assert.AreEqual(SellValidationStatus.UnsellableKeyItem, blockedKey.Status);

                SellValidationResult noStock = MerchantCatalogPresenter.ValidateSell(crop, requestedQuantity: 5, ownedQuantity: 0, unitPrice: 40);
                Assert.AreEqual(SellValidationStatus.NothingOwned, noStock.Status);

                SellValidationResult clamped = MerchantCatalogPresenter.ValidateSell(crop, requestedQuantity: 20, ownedQuantity: 7, unitPrice: 55);
                Assert.IsTrue(clamped.IsValid);
                Assert.AreEqual(7, clamped.ClampedQuantity);
                Assert.AreEqual(55, clamped.UnitPrice);
                Assert.AreEqual(385, clamped.TotalEarnedGold);
            }
            finally
            {
                if (crop != null) Object.DestroyImmediate(crop);
                if (bossCore != null) Object.DestroyImmediate(bossCore);
                if (hoe != null) Object.DestroyImmediate(hoe);
            }
        }

        [Test]
        public void M23_MerchantShopUI_StaticSolidMetricsGuard()
        {
            string shopPath = Path.Combine(ProjectRoot, "Assets/Scripts/Features/Economy/MerchantShopUI.cs");
            string layoutPath = Path.Combine(ProjectRoot, "Assets/Scripts/Features/Economy/MerchantShopUI.Layout.cs");
            Assert.IsTrue(File.Exists(shopPath), "MerchantShopUI.cs not found.");
            Assert.IsTrue(File.Exists(layoutPath), "MerchantShopUI.Layout.cs not found.");

            string shopSrc = File.ReadAllText(shopPath);
            string layoutSrc = File.ReadAllText(layoutPath);
            int shopLoc = File.ReadAllLines(shopPath).Length;

            Assert.LessOrEqual(shopLoc, 890, $"MerchantShopUI.cs must reduce LOC by >=35% (<=890); actual={shopLoc}.");
            Assert.IsFalse(Regex.IsMatch(shopSrc, @"\busing\s+System\.Linq\s*;"), "MerchantShopUI.cs must not import System.Linq.");
            Assert.IsFalse(Regex.IsMatch(layoutSrc, @"\busing\s+System\.Linq\s*;"), "MerchantShopUI.Layout.cs must not import System.Linq.");

            int switchCount = Regex.Matches(shopSrc, @"\bswitch\b").Count + Regex.Matches(layoutSrc, @"\bswitch\b").Count;
            Assert.AreEqual(0, switchCount, "MerchantShopUI partial files must contain 0 switch statements/expressions.");

            int concreteItemChecks =
                Regex.Matches(shopSrc, @"\bis\s+[A-Z]\w*Data\b").Count +
                Regex.Matches(layoutSrc, @"\bis\s+[A-Z]\w*Data\b").Count;
            Assert.LessOrEqual(concreteItemChecks, 2, $"Scattered concrete ItemData checks must be <=2; actual={concreteItemChecks}.");

            int instanceCount = Regex.Matches(shopSrc, @"\.Instance\b").Count;
            Assert.LessOrEqual(instanceCount, 4, $"MerchantShopUI.cs .Instance refs must stay <=4 (down from 27); actual={instanceCount}.");
        }
    }
}
