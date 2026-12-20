using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Playables;
using TMPro;
using FeaturesTime;
using FeaturesTime.UI;
using FeaturesKitchen;
using FeaturesCombat;
using FeaturesCombat.Adapters;
using FeaturesCombat.Core.PureLogic;
using FeaturesCombat.UI;
using FeaturesCombat.Wave;
using FeaturesEconomy;
using FeaturesEconomy.PureLogic;
using UnityEngine.EventSystems;
using FarmBeware.Core.Runtime;
using FarmBeware.Data.Runtime;
using PlayerUI;
using FeaturesStoryline;
using FeaturesStoryline.Data;
using FeaturesStoryline.UI;
using FeaturesStoryline.Cutscenes;
using FeaturesFarming;
using FeaturesInteraction;
using Player;
using FarmBeware.Logic.Quests;
using FarmBeware.Features.Quest;
using FarmBeware.Features.Quest.UI;
using FeaturesWorkbench;
using FeaturesWorkbench.Core;
using Object = UnityEngine.Object;

namespace FarmBeware.EditorTests
{
    public static partial class GameplayAndHUDTests
    {

        
                // =========================================================================
        // MILESTONE 1: SHOP INTERACTABLE & ECONOMY AUDIT TESTS (Tests 75 - 78)
        // =========================================================================

        // Test 77: PlayerWallet transaction integrity: buy deduction, sell increment, and full inventory refund
        internal static bool Test_PlayerWallet_TransactionIntegrity_BuyDeduction_SellIncrement_And_FullInventoryRefund()
        {
            var cleanupList = new List<Object>();
            var walletField = typeof(PlayerWallet).GetField("instance", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            var prevWallet = walletField?.GetValue(null);

            try
            {
                var playerGO = new GameObject("Test_Player_WalletAudit");
                cleanupList.Add(playerGO);
                playerGO.tag = "Player";

                var wallet = playerGO.AddComponent<PlayerWallet>();
                walletField?.SetValue(null, wallet);

                var inv = playerGO.AddComponent<InventoryComponent>();
                inv.ResetInventory(16);

                var shopGO = new GameObject("Test_ShopUI_WalletAudit");
                cleanupList.Add(shopGO);
                var shopUI = shopGO.AddComponent<MerchantShopUI>();

                var invField = typeof(MerchantShopUI).GetField("playerInventory", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                invField?.SetValue(shopUI, inv);

                var testSeed = ScriptableObject.CreateInstance<ItemData>();
                cleanupList.Add(testSeed);
                testSeed.itemId = "seed_audit_test";
                testSeed.itemName = "Audit Test Seed";
                testSeed.buyPrice = 150;
                testSeed.sellPrice = 100;
                testSeed.maxStack = 10;
                testSeed.category = ItemCategory.Seed;

                var buyMethod = typeof(MerchantShopUI).GetMethod("TryBuyItem", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                var sellMethod = typeof(MerchantShopUI).GetMethod("TrySellItem", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

                wallet.SetGold(1000);
                if (wallet.CurrentGold != 1000)
                {
                    Debug.LogError($"[Test 77] Initial wallet gold setup failed: got {wallet.CurrentGold}, expected 1000!");
                    return false;
                }

                // 1. Buy transaction: deduct 150G -> 850G, inventory gains 1x seed
                buyMethod.Invoke(shopUI, new object[] { testSeed, 1 });
                if (wallet.CurrentGold != 850 || inv.CountItem(testSeed) != 1)
                {
                    Debug.LogError($"[Test 77] Buy transaction failed! Gold={wallet.CurrentGold} (expected 850), SeedCount={inv.CountItem(testSeed)} (expected 1)");
                    return false;
                }

                // 2. Sell transaction: increment 100G -> 950G, inventory loses 1x seed
                sellMethod.Invoke(shopUI, new object[] { testSeed, 1 });
                if (wallet.CurrentGold != 950 || inv.CountItem(testSeed) != 0)
                {
                    Debug.LogError($"[Test 77] Sell transaction failed! Gold={wallet.CurrentGold} (expected 950), SeedCount={inv.CountItem(testSeed)} (expected 0)");
                    return false;
                }

                // 3. Full inventory refund protection
                var fillerItem = ScriptableObject.CreateInstance<ItemData>();
                cleanupList.Add(fillerItem);
                fillerItem.itemId = "filler_unstackable";
                fillerItem.maxStack = 1;

                for (int i = 0; i < 16; i++)
                {
                    inv.slots[i].item = fillerItem;
                    inv.slots[i].quantity = 1;
                }

                int goldBeforeFullBuy = wallet.CurrentGold;
                buyMethod.Invoke(shopUI, new object[] { testSeed, 1 });
                if (wallet.CurrentGold != goldBeforeFullBuy)
                {
                    Debug.LogError($"[Test 77] Full inventory refund failed! Balance before={goldBeforeFullBuy}, balance after={wallet.CurrentGold}. Gold was not refunded!");
                    return false;
                }
                if (inv.CountItem(testSeed) != 0)
                {
                    Debug.LogError($"[Test 77] Full inventory item integrity failed! Expected 0 seeds, got {inv.CountItem(testSeed)}");
                    return false;
                }

                // 4. Partial inventory overflow exploit prevention (e.g., 2 spaces left when buying 5 items)
                testSeed.maxStack = 20;
                for (int i = 0; i < 15; i++)
                {
                    inv.slots[i].item = fillerItem;
                    inv.slots[i].quantity = 1;
                }
                inv.slots[15].item = testSeed;
                inv.slots[15].quantity = 18; // Exactly 2 spaces left (18/20)

                int goldBeforePartialBuy = wallet.CurrentGold;
                int seedsBeforePartialBuy = inv.CountItem(testSeed);
                buyMethod.Invoke(shopUI, new object[] { testSeed, 5 });

                int netGold = wallet.CurrentGold - goldBeforePartialBuy;
                int netSeeds = inv.CountItem(testSeed) - seedsBeforePartialBuy;

                if (netGold != 0 || netSeeds != 0)
                {
                    Debug.LogError($"[Test 77] Partial inventory overflow guard failed! NetGold={netGold} (expected 0), NetSeeds={netSeeds} (expected 0). Items gained for free!");
                    return false;
                }

                // Comprehensive sweep: k in {1, 3, 4} spaces free
                int[] partialCapacities = new int[] { 1, 3, 4 };
                foreach (int freeSpaces in partialCapacities)
                {
                    inv.slots[15].quantity = testSeed.maxStack - freeSpaces;
                    int goldBeforeSweep = wallet.CurrentGold;
                    int seedsBeforeSweep = inv.CountItem(testSeed);

                    buyMethod.Invoke(shopUI, new object[] { testSeed, 5 });

                    if (wallet.CurrentGold != goldBeforeSweep || inv.CountItem(testSeed) != seedsBeforeSweep)
                    {
                        Debug.LogError($"[Test 77] Matrix sweep ({freeSpaces} spaces free) failed! GoldDiff={wallet.CurrentGold - goldBeforeSweep}, SeedsDiff={inv.CountItem(testSeed) - seedsBeforeSweep}");
                        return false;
                    }
                }

                Debug.Log("✅ Test 77: PlayerWallet buy deduction, sell increment, and full/partial inventory refund verified.");
                return true;
            }
            catch (System.Exception ex)
            {
                Debug.LogError($"[Test 77] Exception: {ex.Message}\n{ex.StackTrace}");
                return false;
            }
            finally
            {
                walletField?.SetValue(null, prevWallet);
                foreach (var obj in cleanupList)
                {
                    if (obj != null) Object.DestroyImmediate(obj);
                }
            }
        }

        // Test 78: DailyEconomyManager daily price rolling, dirty produce discount, and morning report day snapshots
        internal static bool Test_DailyEconomyManager_DailyPriceRolling_DirtyDiscount_And_DayTransitionSnapshot()
        {
            var cleanupList = new List<Object>();
            var mgrField = typeof(DailyEconomyManager).GetField("_instance", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            var prevMgr = mgrField?.GetValue(null);

            try
            {
                var go = new GameObject("Test_DailyEconomyManager_Audit");
                cleanupList.Add(go);
                var mgr = go.AddComponent<DailyEconomyManager>();
                mgrField?.SetValue(null, mgr);

                // 1. 50 iterations bound checking
                for (int i = 0; i < 50; i++)
                {
                    mgr.RollDailyMarketPrices();
                    if (mgr.SweetPotatoPrice < 375 || mgr.SweetPotatoPrice > 500)
                    {
                        Debug.LogError($"[Test 78] SweetPotatoPrice {mgr.SweetPotatoPrice} out of [375, 500] range!");
                        return false;
                    }
                    if (mgr.TaroPrice < 700 || mgr.TaroPrice > 900)
                    {
                        Debug.LogError($"[Test 78] TaroPrice {mgr.TaroPrice} out of [700, 900] range!");
                        return false;
                    }
                    if (mgr.CornPrice < 700 || mgr.CornPrice > 900)
                    {
                        Debug.LogError($"[Test 78] CornPrice {mgr.CornPrice} out of [700, 900] range!");
                        return false;
                    }
                }

                // 2. Dirty produce 50% discount verification
                var cleanPotato = ScriptableObject.CreateInstance<ItemData>();
                cleanupList.Add(cleanPotato);
                cleanPotato.itemId = "crop_sweet_potato";
                cleanPotato.itemName = "Sweet Potato";
                cleanPotato.isDirty = false;

                var dirtyPotato = ScriptableObject.CreateInstance<ItemData>();
                cleanupList.Add(dirtyPotato);
                dirtyPotato.itemId = "crop_sweet_potato_dirty";
                dirtyPotato.itemName = "Dirty Sweet Potato";
                dirtyPotato.isDirty = true;

                int cleanPrice = mgr.GetCropSellPrice(cleanPotato);
                int dirtyPrice = mgr.GetCropSellPrice(dirtyPotato);
                int expectedDirty = Mathf.Max(1, Mathf.RoundToInt(cleanPrice * 0.5f));

                if (cleanPrice != mgr.SweetPotatoPrice || dirtyPrice != expectedDirty)
                {
                    Debug.LogError($"[Test 78] Dirty crop discount calculation mismatch! Clean={cleanPrice} (expected {mgr.SweetPotatoPrice}), Dirty={dirtyPrice} (expected {expectedDirty})");
                    return false;
                }

                // 3. Day transition and operational statistics snapshot verification
                mgr.dailyCropsHarvested = 10;
                mgr.dailyCropsSold = 6;
                mgr.dailyGoldEarnedTrading = 4800;
                mgr.dailyMonstersSlain = 8;
                mgr.dailyGoldEarnedCombat = 600;

                var handleDayMethod = typeof(DailyEconomyManager).GetMethod("HandleDayChanged", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                handleDayMethod.Invoke(mgr, new object[] { 2 });

                if (mgr.lastDayCropsHarvested != 10 ||
                    mgr.lastDayCropsSold != 6 ||
                    mgr.lastDayGoldEarnedTrading != 4800 ||
                    mgr.lastDayMonstersSlain != 8 ||
                    mgr.lastDayGoldEarnedCombat != 600)
                {
                    Debug.LogError("[Test 78] Day transition failed to snapshot operational metrics accurately!");
                    return false;
                }

                if (mgr.dailyCropsHarvested != 0 ||
                    mgr.dailyCropsSold != 0 ||
                    mgr.dailyGoldEarnedTrading != 0 ||
                    mgr.dailyMonstersSlain != 0 ||
                    mgr.dailyGoldEarnedCombat != 0)
                {
                    Debug.LogError("[Test 78] Daily activity counters failed to reset on day transition!");
                    return false;
                }

                Debug.Log("✅ Test 78: DailyEconomyManager daily price rolling, dirty produce discount, and day transition snapshots verified.");
                return true;
            }
            catch (System.Exception ex)
            {
                Debug.LogError($"[Test 78] Exception: {ex.Message}\n{ex.StackTrace}");
                return false;
            }
            finally
            {
                mgrField?.SetValue(null, prevMgr);
                foreach (var obj in cleanupList)
                {
                    if (obj != null) Object.DestroyImmediate(obj);
                }
            }
        }

        // Test 101: Axis 1 — Monte Carlo Economy Solvency, Zero Soft-Lock Proof, and Land Deed ROI Convergence Audit
        public static bool Test_Axis1_EconomyMonteCarloSolvency_And_LandDeedROI_Audit()
        {
            try
            {
                var report = FeaturesEconomy.PureLogic.EconomyConvergenceSimulator.RunMonteCarloAudit(250, 0x9E3779B9u);

                if (report.TotalTrials != 1000)
                {
                    Debug.LogError($"[Test 101] Expected 1000 Monte Carlo trials, got {report.TotalTrials}!");
                    return false;
                }

                if (report.SoftLockCount != 0 || report.SoftLockProbability > 0f)
                {
                    Debug.LogError($"[Test 101] Economy soft-lock detected in {report.SoftLockCount}/{report.TotalTrials} trials!");
                    return false;
                }

                if (report.SweetPotatoDeedPaybackCycles <= 1.0f || report.SweetPotatoDeedPaybackCycles > 1.70f)
                {
                    Debug.LogError($"[Test 101] Sweet Potato Land Deed payback cycles out of expected [1.0, 1.70] range: {report.SweetPotatoDeedPaybackCycles:F2}");
                    return false;
                }

                if (report.TaroCornDeedPaybackCycles <= 0.5f || report.TaroCornDeedPaybackCycles > 1.05f)
                {
                    Debug.LogError($"[Test 101] Taro/Corn Land Deed payback cycles out of expected [0.5, 1.05] range: {report.TaroCornDeedPaybackCycles:F2}");
                    return false;
                }

                if (report.GuaranteedBossCoresAcross5Days != 4 || report.WorstCaseNight1RecoverySeedEquivalents < 7.0f)
                {
                    Debug.LogError($"[Test 101] Boss core count ({report.GuaranteedBossCoresAcross5Days}) or Night 1 solvency floor ({report.WorstCaseNight1RecoverySeedEquivalents:F1}) invalid!");
                    return false;
                }

                Debug.Log($"✅ Test 101: Axis 1 Monte Carlo Economy Audit passed (1,000 trials, 0% soft-lock, SP Deed ROI={report.SweetPotatoDeedPaybackCycles:F2} cycles, Taro/Corn ROI={report.TaroCornDeedPaybackCycles:F2} cycles, Mean Day 5 Gold={report.MeanDay5CumulativeGold:F0} G).");
                return true;
            }
            catch (System.Exception ex)
            {
                Debug.LogError($"[Test 101] Exception: {ex.Message}\n{ex.StackTrace}");
                return false;
            }
        }

        // Test 112: Board Orders (HayDay-style outside perimeter fence), 1.2x multiplier, GDD clean vs dirty crop value alignment, & atomic delivery
        internal static bool Test_BoardOrders_GDDDirtyCleanPricing_Multiplier12x_Delivery_And_ScenePlacement_Audit()
        {
            var cleanupList = new List<Object>();
            var econField = typeof(DailyEconomyManager).GetField("_instance", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            var prevEcon = econField?.GetValue(null);
            var walletField = typeof(PlayerWallet).GetField("instance", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            var prevWallet = walletField?.GetValue(null);
            var prevWalletService = ServiceLocator.Resolve<IWalletService>();
            var prevCatalogService = ServiceLocator.Resolve<IItemCatalog>();

            try
            {
                // 1. GDD Crop Asset & Drop-Rate Balance Audit:
                // Multi-drop 1-3 items/plot (avg 2.0) => Clean unit = 375-500 SP, 700-900 Taro/Corn; Dirty = 50% (188/400/400)
                var cleanSp = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/Data/Items/Crops/Crop_SweetPotato.asset");
                var dirtySp = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/Data/Items/Crops/Crop_SweetPotato_Dirty.asset");
                var cleanTaro = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/Data/Items/Crops/Crop_Taro.asset");
                var dirtyTaro = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/Data/Items/Crops/Crop_Taro_Dirty.asset");
                var cleanCorn = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/Data/Items/Crops/Crop_Corn.asset");
                var dirtyCorn = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/Data/Items/Crops/Crop_Corn_Dirty.asset");

                var seedSp = AssetDatabase.LoadAssetAtPath<SeedItemData>("Assets/Data/Items/Seeds/Seed_SweetPotato.asset");
                var seedTaro = AssetDatabase.LoadAssetAtPath<SeedItemData>("Assets/Data/Items/Seeds/Seed_Taro.asset");
                var seedCorn = AssetDatabase.LoadAssetAtPath<SeedItemData>("Assets/Data/Items/Seeds/Seed_Corn.asset");

                if (cleanSp == null || dirtySp == null || cleanTaro == null || dirtyTaro == null || cleanCorn == null || dirtyCorn == null ||
                    seedSp == null || seedTaro == null || seedCorn == null)
                {
                    Debug.LogError("[Test 112] One or more clean/dirty crop or seed ScriptableObjects could not be loaded.");
                    return false;
                }

                if (seedSp.minYield != 1 || seedSp.maxYield != 3 ||
                    seedTaro.minYield != 1 || seedTaro.maxYield != 3 ||
                    seedCorn.minYield != 1 || seedCorn.maxYield != 3)
                {
                    Debug.LogError("[Test 112] Seed minYield/maxYield must remain 1..3 (avg 2.0) to match Option 2 per-unit crop pricing.");
                    return false;
                }

                if (cleanSp.sellPrice != 375 || dirtySp.sellPrice != 188 ||
                    cleanTaro.sellPrice != 800 || dirtyTaro.sellPrice != 400 ||
                    cleanCorn.sellPrice != 800 || dirtyCorn.sellPrice != 400)
                {
                    Debug.LogError($"[Test 112] Crop asset sellPrice mismatch vs drop-rate-balanced GDD/50% dirty rule: " +
                                   $"SP={cleanSp.sellPrice}/{dirtySp.sellPrice}, Taro={cleanTaro.sellPrice}/{dirtyTaro.sellPrice}, Corn={cleanCorn.sellPrice}/{dirtyCorn.sellPrice}.");
                    return false;
                }

                if (cleanSp.isDirty || cleanTaro.isDirty || cleanCorn.isDirty ||
                    !dirtySp.isDirty || !dirtyTaro.isDirty || !dirtyCorn.isDirty ||
                    dirtySp.cleanVariant != cleanSp || dirtyTaro.cleanVariant != cleanTaro || dirtyCorn.cleanVariant != cleanCorn)
                {
                    Debug.LogError("[Test 112] Dirty crop metadata (isDirty / cleanVariant link) is misaligned.");
                    return false;
                }

                // 2. DailyEconomyManager dynamic clean vs 50% dirty sell rate & 1.2x Board Order Pure Logic math
                if (!Mathf.Approximately(BoardOrderEvaluator.PriceMultiplier, 1.2f))
                {
                    Debug.LogError($"[Test 112] Expected BoardOrderEvaluator.PriceMultiplier=1.2f, got {BoardOrderEvaluator.PriceMultiplier}");
                    return false;
                }

                if (BoardOrderEvaluator.CalculateBoardTotalReward(375, 1) != 450 ||
                    BoardOrderEvaluator.CalculateBoardTotalReward(425, 2) != 1020 ||
                    BoardOrderEvaluator.CalculateBoardTotalReward(800, 2) != 1920)
                {
                    Debug.LogError("[Test 112] BoardOrderEvaluator 1.2x payout math failed exact integer expectations.");
                    return false;
                }

                var dailyOrders = BoardOrderEvaluator.GenerateDailyOrders(1, 0u, BoardOrderEvaluator.DefaultOrderCount);
                if (dailyOrders == null || dailyOrders.Count != 4)
                {
                    Debug.LogError("[Test 112] GenerateDailyOrders must return 4 slots.");
                    return false;
                }

                for (int i = 0; i < dailyOrders.Count; i++)
                {
                    if (dailyOrders[i] == null || !BoardOrderEvaluator.IsCleanCropTemplateId(dailyOrders[i].ItemId))
                    {
                        Debug.LogError($"[Test 112] Board Order slot {i} ({dailyOrders[i]?.ItemId}) must be a clean crop only!");
                        return false;
                    }
                }

                for (int i = 0; i < 12; i++)
                {
                    var rep = BoardOrderEvaluator.CreateReplacementOrder(i % 4, 2, (uint)(500 + i), "crop_sweet_potato");
                    if (rep == null || !BoardOrderEvaluator.IsCleanCropTemplateId(rep.ItemId))
                    {
                        Debug.LogError($"[Test 112] Replacement order generated non-clean item {rep?.ItemId}!");
                        return false;
                    }
                }

                var cleanSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    dailyOrders[0].ItemId,
                    dailyOrders[1].ItemId,
                    dailyOrders[2].ItemId
                };
                if (!cleanSet.Contains("crop_sweet_potato") || !cleanSet.Contains("crop_taro") || !cleanSet.Contains("crop_corn"))
                {
                    Debug.LogError("[Test 112] Daily clean order slots 0..2 failed to cover all three GDD crop tiers.");
                    return false;
                }

                // 3. End-to-End Board Fulfillment & Replacement (Clean + Dirty + Rejection on Insufficient Bag)
                econField?.SetValue(null, null);
                walletField?.SetValue(null, null);

                var econGO = new GameObject("Test_Board_DailyEconomy");
                cleanupList.Add(econGO);
                var econ = econGO.AddComponent<DailyEconomyManager>();
                econField?.SetValue(null, econ);
                econ.RollDailyMarketPrices();

                int spDirtyMarket = econ.GetCropSellPrice(dirtySp);
                int taroDirtyMarket = econ.GetCropSellPrice(dirtyTaro);
                int cornDirtyMarket = econ.GetCropSellPrice(dirtyCorn);
                if (spDirtyMarket != Mathf.Max(1, Mathf.RoundToInt(econ.GetCropSellPrice(cleanSp) * 0.5f)) ||
                    taroDirtyMarket != Mathf.Max(1, Mathf.RoundToInt(econ.GetCropSellPrice(cleanTaro) * 0.5f)) ||
                    cornDirtyMarket != Mathf.Max(1, Mathf.RoundToInt(econ.GetCropSellPrice(cleanCorn) * 0.5f)))
                {
                    Debug.LogError("[Test 112] DailyEconomyManager dirty produce 50% rate invariant failed.");
                    return false;
                }

                var actorGO = new GameObject("Test_Board_Actor");
                cleanupList.Add(actorGO);
                var inventory = actorGO.AddComponent<InventoryComponent>();
                inventory.ResetInventory(16);
                var wallet = actorGO.AddComponent<PlayerWallet>();

                var boardGO = new GameObject("Test_Board_Station");
                cleanupList.Add(boardGO);
                var board = boardGO.AddComponent<OrderBoardInteractable>();
                board.RefreshOrdersForDay(1, 1337u);

                // Insufficient bag stock must reject cleanly without mutating gold/inventory
                if (board.TryFulfillOrder(0, inventory, wallet, out int rejectedGold, out _) || rejectedGold != 0 || wallet.CurrentGold != 0)
                {
                    Debug.LogError("[Test 112] Board fulfilled or mutated wallet when player lacked requested crops.");
                    return false;
                }

                // Fulfill clean order at 1.2x
                BoardOrderSlot cleanSlot = board.ActiveOrders[0];
                string initialCleanOrderId = cleanSlot.OrderId;
                ItemData cleanReqItem = board.ResolveOrderItem(cleanSlot);
                BoardOrderPriceBreakdown cleanBreakdown = board.GetOrderPricing(cleanSlot);
                if (cleanReqItem == null || cleanBreakdown.BoardTotalReward <= cleanBreakdown.BaseTotalPrice)
                {
                    Debug.LogError("[Test 112] Clean order item resolution or 1.2x pricing breakdown invalid.");
                    return false;
                }

                inventory.AddItemAmount(cleanReqItem, cleanSlot.RequiredQuantity);
                if (!board.TryFulfillOrder(0, inventory, wallet, out int cleanPayout, out _))
                {
                    Debug.LogError("[Test 112] Clean order fulfillment failed despite sufficient inventory.");
                    return false;
                }

                if (cleanPayout != cleanBreakdown.BoardTotalReward ||
                    wallet.CurrentGold != cleanPayout ||
                    inventory.CountItem(cleanReqItem) != 0 ||
                    econ.dailyCropsSold != cleanSlot.RequiredQuantity ||
                    econ.dailyGoldEarnedTrading != cleanPayout ||
                    board.ActiveOrders[0].OrderId == initialCleanOrderId)
                {
                    Debug.LogError("[Test 112] Clean order atomic payout, inventory deduction, telemetry, or slot replacement mismatch.");
                    return false;
                }

                // Dirty item guard: even if slot 3 is forced to a dirty ID, Board Order must reject dirty produce
                var boardOrdersListField = typeof(OrderBoardInteractable).GetField("activeOrders", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                var rawOrders = boardOrdersListField?.GetValue(board) as List<BoardOrderSlot>;
                if (rawOrders != null && rawOrders.Count > 3)
                {
                    var originalSlot3 = rawOrders[3];
                    rawOrders[3] = new BoardOrderSlot { OrderId = "DIRTY-GUARD-TEST", CustomerName = "Guard", FlavorNote = "Test", ItemId = "crop_sweet_potato_dirty", RequiredQuantity = 1 };
                    inventory.AddItemAmount(dirtySp, 1);
                    int goldBeforeGuard = wallet.CurrentGold;
                    bool acceptedDirty = board.TryFulfillOrder(3, inventory, wallet, out int rejectedDirtyGold, out _);
                    inventory.RemoveItem(dirtySp, 1);
                    rawOrders[3] = originalSlot3;

                    if (acceptedDirty || rejectedDirtyGold != 0 || wallet.CurrentGold != goldBeforeGuard)
                    {
                        Debug.LogError("[Test 112] Board Order accepted or mutated wallet for a dirty crop!");
                        return false;
                    }
                }

                // Slot 3 generated order must also be clean and fulfill at 1.2x
                BoardOrderSlot fourthSlot = board.ActiveOrders[3];
                ItemData fourthItem = board.ResolveOrderItem(fourthSlot);
                BoardOrderPriceBreakdown fourthBreakdown = board.GetOrderPricing(fourthSlot);
                if (fourthItem == null || fourthItem.isDirty || !BoardOrderEvaluator.IsCleanCropTemplateId(fourthItem.itemId))
                {
                    Debug.LogError("[Test 112] Board Order slot 3 must resolve to a clean crop only!");
                    return false;
                }

                inventory.AddItemAmount(fourthItem, fourthSlot.RequiredQuantity);
                int goldBeforeFourth = wallet.CurrentGold;
                if (!board.TryFulfillOrder(3, inventory, wallet, out int fourthPayout, out _))
                {
                    Debug.LogError("[Test 112] Clean slot 3 order fulfillment failed despite sufficient inventory.");
                    return false;
                }

                if (fourthPayout != fourthBreakdown.BoardTotalReward ||
                    wallet.CurrentGold != goldBeforeFourth + fourthPayout ||
                    inventory.CountItem(fourthItem) != 0)
                {
                    Debug.LogError("[Test 112] Clean slot 3 1.2x payout or inventory deduction mismatch.");
                    return false;
                }

                // Skip/Replace button behavior
                string beforeSkipId = board.ActiveOrders[1].OrderId;
                if (!board.TryReplaceOrder(1) || board.ActiveOrders[1].OrderId == beforeSkipId ||
                    !BoardOrderEvaluator.IsCleanCropTemplateId(board.ActiveOrders[1].ItemId))
                {
                    Debug.LogError("[Test 112] TryReplaceOrder failed to issue a fresh clean crop slip.");
                    return false;
                }

                // 4. MainScene placement outside North perimeter fence (z > 48.11) & clean-only serialized slots
                var sceneBoardGO = GameObject.Find("OrderBoard_Outdoor");
                if (sceneBoardGO == null)
                {
                    Debug.LogError("[Test 112] OrderBoard_Outdoor GameObject is missing from MainScene.");
                    return false;
                }

                if (sceneBoardGO.transform.position.z <= 48.11f)
                {
                    Debug.LogError($"[Test 112] OrderBoard_Outdoor ({sceneBoardGO.transform.position}) is not outside the North perimeter fence (z > 48.11).");
                    return false;
                }

                var sceneBoard = sceneBoardGO.GetComponent<OrderBoardInteractable>();
                var sceneCol = sceneBoardGO.GetComponent<BoxCollider>();
                var sceneLabel = sceneBoardGO.GetComponent<WorldLabel>();
                var sceneHighlight = sceneBoardGO.GetComponent<Highlightable>();
                if (sceneBoard == null || sceneCol == null || sceneLabel == null || sceneHighlight == null ||
                    sceneBoard.ActiveOrders == null || sceneBoard.ActiveOrders.Count < 4)
                {
                    Debug.LogError("[Test 112] OrderBoard_Outdoor in MainScene is missing required components or default 4 slips.");
                    return false;
                }

                foreach (var sceneSlot in sceneBoard.ActiveOrders)
                {
                    var slotItem = sceneBoard.ResolveOrderItem(sceneSlot);
                    if (slotItem == null || slotItem.isDirty || !BoardOrderEvaluator.IsCleanCropTemplateId(slotItem.itemId))
                    {
                        Debug.LogError($"[Test 112] Scene OrderBoard_Outdoor contains non-clean crop request: {sceneSlot?.ItemId}");
                        return false;
                    }
                }

                Debug.Log($"✅ Test 112: Board Orders (HayDay outdoor @ {sceneBoardGO.transform.position}, Clean-Only crops), GDD clean/dirty crop pricing (50% dirty), 1.2x multiplier, & atomic fulfillment audit passed.");
                return true;
            }
            catch (System.Exception ex)
            {
                Debug.LogError($"[Test 112] Exception: {ex.Message}\n{ex.StackTrace}");
                return false;
            }
            finally
            {
                foreach (var obj in cleanupList)
                {
                    if (obj != null) Object.DestroyImmediate(obj);
                }

                econField?.SetValue(null, prevEcon);
                walletField?.SetValue(null, prevWallet);

                if (prevWalletService != null)
                    ServiceLocator.Register<IWalletService>(prevWalletService);
                else
                    ServiceLocator.Unregister<IWalletService>();

                if (prevCatalogService != null)
                    ServiceLocator.Register<IItemCatalog>(prevCatalogService);
                else
                    ServiceLocator.Unregister<IItemCatalog>();
            }
        }

        // Test 123: Verify all 13 V0.4 KitchenRecipe cooking assets match calibrated 720s daytime durations,
        // no BottleOfWater inside ingredients array, Boss Cores canSell == false, and FormatDuration labels match.
        internal static bool Test_KitchenRecipe_MVPCookingDurations_Audit()
        {
            var expectedRecipes = new (string path, float expectedSeconds, string expectedLabel)[]
            {
                ("Assets/Data/Recipes/Cooking/Recipe_SteamedSweetPotatoCup.asset", 20f, "20s"),
                ("Assets/Data/Recipes/Cooking/Recipe_HeartyTaroBroth.asset", 20f, "20s"),
                ("Assets/Data/Recipes/Cooking/Recipe_GoldenElixirSoup.asset", 20f, "20s"),
                ("Assets/Data/Recipes/Cooking/Recipe_GreenhollowBerserkerPlatter.asset", 45f, "45s"),
                ("Assets/Data/Recipes/Cooking/Recipe_TaroChip.asset", 30f, "30s"),
                ("Assets/Data/Recipes/Cooking/Recipe_RoastedSweetPotato.asset", 30f, "30s"),
                ("Assets/Data/Recipes/Cooking/Recipe_CornPorridge.asset", 30f, "30s"),
                ("Assets/Data/Recipes/Cooking/Recipe_TaroDumpling.asset", 20f, "20s"),
                ("Assets/Data/Recipes/Cooking/Recipe_PurpleYamCake.asset", 45f, "45s"),
                ("Assets/Data/Recipes/Cooking/Recipe_SweetPotatoPorridge.asset", 30f, "30s"),
                ("Assets/Data/Recipes/Cooking/Recipe_TaroCoconutStew.asset", 45f, "45s"),
                ("Assets/Data/Recipes/Cooking/Recipe_TaroCornStew.asset", 45f, "45s"),
                ("Assets/Data/Recipes/Cooking/Recipe_SweetPotatoFeast.asset", 45f, "45s")
            };

            var loadedPaths = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
            foreach (var entry in expectedRecipes)
            {
                var recipe = AssetDatabase.LoadAssetAtPath<KitchenRecipe>(entry.path);
                if (recipe == null)
                {
                    Debug.LogError($"[Test 123] Missing KitchenRecipe asset at '{entry.path}'!");
                    return false;
                }

                if (!Mathf.Approximately(recipe.processTime, entry.expectedSeconds))
                {
                    Debug.LogError($"[Test 123] '{recipe.name}' processTime mismatch: got {recipe.processTime}s, expected {entry.expectedSeconds}s!");
                    return false;
                }

                if (recipe.ingredients != null)
                {
                    foreach (var ing in recipe.ingredients)
                    {
                        if (ing != null && ing.item != null && string.Equals(ing.item.itemId, "food_bottle_water", System.StringComparison.OrdinalIgnoreCase))
                        {
                            Debug.LogError($"[Test 123] Recipe '{recipe.name}' still contains food_bottle_water inside ingredients list!");
                            return false;
                        }
                    }
                }

                loadedPaths.Add(entry.path);
            }

            // Ensure no extra uncalibrated cooking recipe asset exists outside the expected 13
            string[] allGuids = AssetDatabase.FindAssets("t:KitchenRecipe", new[] { "Assets/Data/Recipes/Cooking" });
            if (allGuids.Length != expectedRecipes.Length)
            {
                Debug.LogError($"[Test 123] Expected {expectedRecipes.Length} cooking recipe assets, found {allGuids.Length}!");
                return false;
            }

            foreach (string guid in allGuids)
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(guid);
                if (!loadedPaths.Contains(assetPath))
                {
                    Debug.LogError($"[Test 123] Unexpected cooking recipe asset found at '{assetPath}'!");
                    return false;
                }
            }

            // Verify scene KitchenStove references all 13 calibrated recipes
            var sceneStove = Object.FindFirstObjectByType<KitchenStove>(FindObjectsInactive.Include);
            if (sceneStove != null)
            {
                var stoveRecipes = sceneStove.Recipes;
                if (stoveRecipes == null || stoveRecipes.Length != expectedRecipes.Length)
                {
                    Debug.LogError($"[Test 123] Scene KitchenStove recipe count mismatch: {(stoveRecipes != null ? stoveRecipes.Length : 0)} (expected {expectedRecipes.Length})!");
                    return false;
                }

                var uniqueStoveRecipes = new HashSet<KitchenRecipe>();
                foreach (var r in stoveRecipes)
                {
                    if (r == null)
                    {
                        Debug.LogError("[Test 123] Scene KitchenStove contains a null recipe entry!");
                        return false;
                    }
                    if (!uniqueStoveRecipes.Add(r))
                    {
                        Debug.LogError($"[Test 123] Scene KitchenStove contains duplicate recipe '{r.name}'!");
                        return false;
                    }
                }
            }

            // Verify StoveUIManager.FormatDuration formatting for all V0.4 target durations
            var formatMethod = typeof(StoveUIManager).GetMethod(
                "FormatDuration",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            if (formatMethod == null)
            {
                Debug.LogError("[Test 123] StoveUIManager.FormatDuration method not found!");
                return false;
            }

            foreach (var entry in expectedRecipes)
            {
                string formatted = formatMethod.Invoke(null, new object[] { entry.expectedSeconds }) as string;
                if (formatted != entry.expectedLabel)
                {
                    Debug.LogError($"[Test 123] StoveUIManager.FormatDuration({entry.expectedSeconds}) returned '{formatted}', expected '{entry.expectedLabel}'!");
                    return false;
                }
            }

            // Verify Recipe_PurpleYamCake waterRequired == 10 (per Food buff CSV / BUG 015) and all FoodItemData assets have positive buy/sell prices
            var purpleCake = AssetDatabase.LoadAssetAtPath<KitchenRecipe>("Assets/Data/Recipes/Cooking/Recipe_PurpleYamCake.asset");
            if (purpleCake == null || !Mathf.Approximately(purpleCake.WaterLitersRequired, 10f))
            {
                Debug.LogError($"[Test 123] Recipe_PurpleYamCake waterRequired mismatch: got {purpleCake?.WaterLitersRequired}, expected 10!");
                return false;
            }

            // Verify Boss Core Zero Soft-Lock (canSell == false, buyPrice == 0)
            string[] bossCorePaths =
            {
                "Assets/Data/Items/MonsterDrops/Mat_CyclopsEye.asset",
                "Assets/Data/Items/MonsterDrops/Mat_ColossusCore.asset",
                "Assets/Data/Items/MonsterDrops/Mat_CobCore.asset"
            };
            foreach (string corePath in bossCorePaths)
            {
                var core = AssetDatabase.LoadAssetAtPath<ItemData>(corePath);
                if (core == null || core.canSell || core.buyPrice != 0)
                {
                    Debug.LogError($"[Test 123] Boss Core '{corePath}' failed Zero Soft-Lock invariant (canSell={core?.canSell}, buyPrice={core?.buyPrice})!");
                    return false;
                }
            }

            string[] foodGuids = AssetDatabase.FindAssets("t:FoodItemData", new[] { "Assets/Data/Items/Food" });
            if (foodGuids.Length == 0)
            {
                Debug.LogError("[Test 123] No FoodItemData assets found in Assets/Data/Items/Food!");
                return false;
            }
            foreach (string fGuid in foodGuids)
            {
                string fPath = AssetDatabase.GUIDToAssetPath(fGuid);
                var food = AssetDatabase.LoadAssetAtPath<FoodItemData>(fPath);
                if (food == null || food.buyPrice <= 0 || food.sellPrice <= 0)
                {
                    Debug.LogError($"[Test 123] FoodItemData '{fPath}' has invalid pricing: buy={food?.buyPrice}, sell={food?.sellPrice}!");
                    return false;
                }
            }

            // Verify Recipe_TaroCornStew & Recipe_SweetPotatoFeast description/buff parity with FoodItemData (Bab 2 REQ-COOK-011/012)
            var taroCornRecipe = AssetDatabase.LoadAssetAtPath<KitchenRecipe>("Assets/Data/Recipes/Cooking/Recipe_TaroCornStew.asset");
            var feastRecipe = AssetDatabase.LoadAssetAtPath<KitchenRecipe>("Assets/Data/Recipes/Cooking/Recipe_SweetPotatoFeast.asset");
            var feastFood = AssetDatabase.LoadAssetAtPath<FoodItemData>("Assets/Data/Items/Food/Food_SweetPotatoFeast.asset");
            if (taroCornRecipe == null || !taroCornRecipe.description.Contains("+15 Hunger") || !taroCornRecipe.description.Contains("+10 Hydration"))
            {
                Debug.LogError($"[Test 123] Recipe_TaroCornStew description out of sync with Food_TaroCornStew: '{taroCornRecipe?.description}'");
                return false;
            }
            if (feastRecipe == null || !feastRecipe.description.Contains("+20 Hydration") || !feastRecipe.description.Contains("+10% ATK Speed"))
            {
                Debug.LogError($"[Test 123] Recipe_SweetPotatoFeast description out of sync with Food_SweetPotatoFeast: '{feastRecipe?.description}'");
                return false;
            }
            bool hasFeastAtkSpd = false;
            if (feastFood != null && feastFood.buffEffects != null)
            {
                foreach (var b in feastFood.buffEffects)
                {
                    if (b.buffType == BuffType.AttackSpeedPercent && Mathf.Approximately(b.value, 0.1f) && Mathf.Approximately(b.duration, 120f))
                    {
                        hasFeastAtkSpd = true;
                        break;
                    }
                }
            }
            if (feastFood == null || feastFood.buffEffects == null || feastFood.buffEffects.Count != 4 || !hasFeastAtkSpd ||
                feastFood.hungerRestore != 45 || feastFood.hydrationRestore != 20)
            {
                Debug.LogError("[Test 123] Food_SweetPotatoFeast missing +10% AttackSpeedPercent or expected 4 buffEffects / Hunger=45 / Hydration=20!");
                return false;
            }

            Debug.Log("✅ Test 123: All 13 V0.4 KitchenRecipe durations, Water schema, Boss Core non-sellable/non-buyable, and FoodItemData pricing verified.");
            return true;
        }
    }
}
