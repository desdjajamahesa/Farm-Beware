using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using FarmBeware.Core.Runtime;
using FeaturesCombat;
using FeaturesCombat.Core.PureLogic;
using FeaturesCombat.Wave;
using FeaturesEconomy;
using FeaturesFarming;
using FeaturesInventory;
using FeaturesKitchen;
using FeaturesSaveSystem;
using FeaturesTime;
using FeaturesWorkbench;
using FeaturesWorkbench.Core;
using Object = UnityEngine.Object;

namespace FarmBeware.EditorTests
{
    public static partial class GameplayAndHUDTests
    {
        // Test 128: V0.4 100-Day Campaign (500 cumulative waves, zero FiveDayMvp), Boss Core pre-D100 supply (17 kills, 7/8/6 cores, 2x core nights), & adaptive intermission skip guard
        internal static bool Test_V04_Campaign100Day_BossSupply_And_AdaptiveIntermissionSkip_Audit()
        {
            GameObject brawlGo = null;
            GameObject walletGo = null;
            var prevBrawlInstance = NightBrawlManager.Instance;
            var prevWallet = ServiceLocator.Resolve<IWalletService>();

            try
            {
                // 1. Verify FiveDayMvp & WaveCampaignMode have been completely purged
                var combatAssembly = typeof(WaveProgressionEngine).Assembly;
                if (combatAssembly.GetType("FeaturesCombat.Wave.WaveCampaignMode") != null ||
                    typeof(WaveProgressionEngine).GetMethod("GetFiveDayMvpSchedule", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static) != null)
                {
                    Debug.LogError("[Test 128] FiveDayMvp or WaveCampaignMode still exists after V0.4 purge!");
                    return false;
                }

                // 2. Verify exact 500 cumulative waves across Day 1..100 & Pre-D100 boss supply
                int cumulativeWaves = 0;
                int preD100Kills = 0;
                int preD100CyclopsCores = 0;
                int preD100ColossusCores = 0;
                int preD100CobCores = 0;
                int d100CobCores = 0;

                for (int day = 1; day <= 100; day++)
                {
                    int waves = WaveProgressionEngine.GetTotalWavesForDay(day);
                    cumulativeWaves += waves;

                    for (int w = 1; w <= waves; w++)
                    {
                        var sched = WaveProgressionEngine.GetEnemiesScheduleForDayAndWave(day, w);
                        if (sched == null) continue;
                        for (int i = 0; i < sched.Count; i++)
                        {
                            var et = sched[i];
                            if (!WaveProgressionEngine.IsBossType(et)) continue;

                            int drops = WaveProgressionEngine.GetBossCoreDropCount(day, et);
                            if (day < 100)
                            {
                                preD100Kills++;
                                if (et == EnemyType.CyclopsTuberMaw) preD100CyclopsCores += drops;
                                else if (et == EnemyType.TaroColossus) preD100ColossusCores += drops;
                                else if (et == EnemyType.TheRanger) preD100CobCores += drops;
                            }
                            else
                            {
                                d100CobCores += drops;
                            }
                        }
                    }
                }

                if (cumulativeWaves != 500)
                {
                    Debug.LogError($"[Test 128] Expected 500 cumulative waves Day 1..100, got {cumulativeWaves}!");
                    return false;
                }

                if (preD100Kills != 17 || preD100CyclopsCores != 7 || preD100ColossusCores != 8 || preD100CobCores != 6 || d100CobCores != 2)
                {
                    Debug.LogError($"[Test 128] Boss supply mismatch! kills={preD100Kills}/17, Cyclops={preD100CyclopsCores}/7, Colossus={preD100ColossusCores}/8, Cob(pre-D100)={preD100CobCores}/6, Cob(D100)={d100CobCores}/2");
                    return false;
                }

                // Explicit 2x core drops check on Days 40, 70, 90, 96, 100 vs 1x on standard boss nights
                if (WaveProgressionEngine.GetBossCoreDropCount(40, EnemyType.CyclopsTuberMaw) != 2 ||
                    WaveProgressionEngine.GetBossCoreDropCount(70, EnemyType.TaroColossus) != 2 ||
                    WaveProgressionEngine.GetBossCoreDropCount(90, EnemyType.TaroColossus) != 2 ||
                    WaveProgressionEngine.GetBossCoreDropCount(96, EnemyType.TheRanger) != 2 ||
                    WaveProgressionEngine.GetBossCoreDropCount(100, EnemyType.TheRanger) != 2 ||
                    WaveProgressionEngine.GetBossCoreDropCount(10, EnemyType.CyclopsTuberMaw) != 1 ||
                    WaveProgressionEngine.GetBossCoreDropCount(45, EnemyType.CyclopsTuberMaw) != 1)
                {
                    Debug.LogError("[Test 128] Boss core drop multiplier mismatch for 2x / 1x boss nights!");
                    return false;
                }

                // 3. Adaptive intermission (15s normal / 30s boss), 0.6s grace delay & double-skip protection
                if (!Mathf.Approximately(WaveProgressionEngine.GetIntermissionDelay(false), 15f) ||
                    !Mathf.Approximately(WaveProgressionEngine.GetIntermissionDelay(true), 30f))
                {
                    Debug.LogError("[Test 128] Intermission delay must be 15s (normal) / 30s (boss)!");
                    return false;
                }

                brawlGo = new GameObject("Test128_NightBrawl");
                var brawl = brawlGo.AddComponent<NightBrawlManager>();
                walletGo = new GameObject("Test128_Wallet");
                var wallet = walletGo.AddComponent<PlayerWallet>();
                wallet.SetGold(0);

                brawl.SetIntermissionStateForTest(active: true, elapsedSeconds: 0.25f, resetAwardFlag: true);
                if (brawl.CanAcceptIntermissionSkipInput() || brawl.TryConsumeIntermissionSkipBonus(wallet))
                {
                    Debug.LogError("[Test 128] Skip input must be rejected before 0.6s grace delay!");
                    return false;
                }

                brawl.SetIntermissionStateForTest(active: true, elapsedSeconds: NightBrawlManager.IntermissionSkipGraceDelay, resetAwardFlag: false);
                if (!brawl.CanAcceptIntermissionSkipInput())
                {
                    Debug.LogError("[Test 128] Skip input should be accepted at 0.6s grace delay!");
                    return false;
                }

                bool firstSkip = brawl.TryConsumeIntermissionSkipBonus(wallet);
                bool secondSkip = brawl.TryConsumeIntermissionSkipBonus(wallet);
                if (!firstSkip || secondSkip || wallet.CurrentGold != WaveProgressionEngine.SkipIntermissionGoldBonus)
                {
                    Debug.LogError($"[Test 128] Intermission skip bonus double-award check failed! first={firstSkip}, second={secondSkip}, gold={wallet.CurrentGold}");
                    return false;
                }

                Debug.Log("✅ Test 128: 500-wave 100-day campaign, 17 pre-D100 boss kills (7/8/6 cores), 15s/30s intermission, 0.6s skip grace, and single +100G skip payout verified.");
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[Test 128] Exception: {ex.Message}\n{ex.StackTrace}");
                return false;
            }
            finally
            {
                NightBrawlManager.Instance = prevBrawlInstance;
                if (brawlGo != null) Object.DestroyImmediate(brawlGo);
                if (walletGo != null) Object.DestroyImmediate(walletGo);
                if (prevWallet != null) ServiceLocator.Register<IWalletService>(prevWallet);
                else ServiceLocator.Unregister<IWalletService>();
            }
        }

        // Test 129: Armor Plating Lv1-10 strictly increasing, Taro Pre-DR Flat Armor + 35% floor, Normalized MaxHP (299), Day100 Ranger mitigation (39 / 28 DMG), Dodge i-Frame 0.30s SSOT & Taro/Corn set effects
        internal static bool Test_V04_CombatScaling_TaroPreDR_NormalizedMaxHP_And_SetBonuses_Audit()
        {
            GameObject playerGo = null;
            var prevDmg = ServiceLocator.Resolve<IPlayerDamageNotifier>();
            var prevBuff = ServiceLocator.Resolve<IBuffStateService>();

            try
            {
                // 1. Plating Lv 1..10 strictly increasing (0 -> 2 -> 4 -> 6 -> 9 -> 12 -> 16 -> 21 -> 26 -> 32%)
                float[] expectedDr = { 0.00f, 0.02f, 0.04f, 0.06f, 0.09f, 0.12f, 0.16f, 0.21f, 0.26f, 0.32f };
                for (int lv = 1; lv <= 10; lv++)
                {
                    float dr = EquipmentUpgradeEvaluator.GetArmorMitigationRatio(lv);
                    if (Mathf.Abs(dr - expectedDr[lv - 1]) > 0.0001f)
                    {
                        Debug.LogError($"[Test 129] Plating Lv {lv} DR mismatch: expected {expectedDr[lv - 1]}, got {dr}");
                        return false;
                    }
                    if (lv > 1 && dr <= EquipmentUpgradeEvaluator.GetArmorMitigationRatio(lv - 1))
                    {
                        Debug.LogError($"[Test 129] Dead level detected at Plating Lv {lv}!");
                        return false;
                    }
                }

                // 2. Taro Pre-DR Flat Armor & 35% floor
                for (int lv = 1; lv <= 6; lv++)
                {
                    int expectedFlat = 2 + lv * 2;
                    if (EquipmentUpgradeEvaluator.EvaluateTaroPreDrFlatArmor(lv) != expectedFlat)
                    {
                        Debug.LogError($"[Test 129] Taro Flat Armor Lv {lv} expected {expectedFlat}");
                        return false;
                    }
                }
                int flooredEarly = EquipmentUpgradeEvaluator.CalculatePreDrDamage(10, 14);
                if (flooredEarly != 4) // max(10 * 0.35 = 3.5, -4) -> Round(3.5) = 4
                {
                    Debug.LogError($"[Test 129] Taro Pre-DR 35% floor mismatch on 10 Raw vs 14 Flat: expected 4, got {flooredEarly}");
                    return false;
                }

                // 3. Normalized MaxHP (260 * 1.15 = 299) & Full Taro Set + Day 100 Ranger (129 Raw -> 39 DMG / 28 DMG with Iron Root Stance)
                int taroMaxHp = EquipmentUpgradeEvaluator.CalculateNormalizedMaxHealth(100, 160, 0.15f);
                if (taroMaxHp != 299)
                {
                    Debug.LogError($"[Test 129] Normalized Max HP expected 299 (260 * 1.15), got {taroMaxHp}");
                    return false;
                }

                var taroHelm = AssetDatabase.LoadAssetAtPath<EquipmentItemData>("Assets/Data/Items/Equipment/item_taro_horn_helm.asset");
                var taroChest = AssetDatabase.LoadAssetAtPath<EquipmentItemData>("Assets/Data/Items/Equipment/item_colossus_bark_plate.asset");
                var taroGloves = AssetDatabase.LoadAssetAtPath<EquipmentItemData>("Assets/Data/Items/Equipment/item_iron_root_gauntlets.asset");
                var taroBoots = AssetDatabase.LoadAssetAtPath<EquipmentItemData>("Assets/Data/Items/Equipment/item_earthshaker_greaves.asset");
                var taroTalisman = AssetDatabase.LoadAssetAtPath<EquipmentItemData>("Assets/Data/Items/Equipment/item_heartroot_talisman.asset");

                var cornVisor = AssetDatabase.LoadAssetAtPath<EquipmentItemData>("Assets/Data/Items/Equipment/item_ranger_sight_visor.asset");
                var cornCoat = AssetDatabase.LoadAssetAtPath<EquipmentItemData>("Assets/Data/Items/Equipment/item_golden_husk_coat.asset");
                var cornBracers = AssetDatabase.LoadAssetAtPath<EquipmentItemData>("Assets/Data/Items/Equipment/item_kernel_trigger_bracers.asset");
                var cornBoots = AssetDatabase.LoadAssetAtPath<EquipmentItemData>("Assets/Data/Items/Equipment/item_stalker_tread_boots.asset");
                var cornEmblem = AssetDatabase.LoadAssetAtPath<EquipmentItemData>("Assets/Data/Items/Equipment/item_golden_cob_emblem.asset");

                if (taroHelm == null || taroChest == null || taroGloves == null || taroBoots == null || taroTalisman == null ||
                    cornVisor == null || cornCoat == null || cornBracers == null || cornBoots == null || cornEmblem == null)
                {
                    Debug.LogError("[Test 129] Missing one or more Taro/Corn Armor assets!");
                    return false;
                }

                playerGo = new GameObject("Test129_Player");
                playerGo.AddComponent<Rigidbody>();
                var pCtrl = playerGo.AddComponent<PlayerControl>();
                var buffMgr = playerGo.AddComponent<PlayerBuffManager>();
                var armorState = playerGo.AddComponent<PlayerArmorUpgradeState>();
                var weaponState = playerGo.AddComponent<PlayerWeaponUpgradeState>();
                var stats = playerGo.AddComponent<PlayerStats>();
                stats.maxHealth = 100;
                stats.currentHealth = 100;

                // Single Source of Truth Dodge i-Frames
                if (!Mathf.Approximately(DefenseEvaluator.DEFAULT_DODGE_IFRAME_DURATION, 0.30f) ||
                    !Mathf.Approximately(pCtrl.DodgeIFrameDuration, DefenseEvaluator.DEFAULT_DODGE_IFRAME_DURATION))
                {
                    Debug.LogError($"[Test 129] Dodge i-Frame SSOT mismatch! Evaluator={DefenseEvaluator.DEFAULT_DODGE_IFRAME_DURATION}, Control={pCtrl.DodgeIFrameDuration}");
                    return false;
                }

                // Equip Full Taro Set + Plating Lv 10 + Taro Spec Lv 6
                armorState.armorLevel = 10;
                armorState.EquipItem(EquipmentSlotType.Helmet, taroHelm, out _);
                armorState.EquipItem(EquipmentSlotType.Chest, taroChest, out _);
                armorState.EquipItem(EquipmentSlotType.Gloves, taroGloves, out _);
                armorState.EquipItem(EquipmentSlotType.Boots, taroBoots, out _);
                armorState.EquipItem(EquipmentSlotType.Necklace, taroTalisman, out _);

                weaponState.activeSpecialization = SpecializationPath.Taro;
                weaponState.taroPathUnlocked = true;
                weaponState.specializationNodeLevel = 6;

                stats.RefreshArmorDerivedStats(adjustCurrentHealth: true);
                if (stats.maxHealth != 299)
                {
                    Debug.LogError($"[Test 129] PlayerStats Runtime MaxHealth expected 299, got {stats.maxHealth}");
                    return false;
                }

                var taroSnap = armorState.GetAggregatedArmorStats();
                if (taroSnap.TaroSetBonus.EquippedPieceCount != 5 ||
                    !taroSnap.TaroSetBonus.HasHeavyStartupSuperArmor ||
                    !taroSnap.TaroSetBonus.HasRootCounterShockwave ||
                    Mathf.Abs(taroSnap.BonusHealingReceived - 0.05f) > 0.001f)
                {
                    Debug.LogError("[Test 129] Full Taro Set bonus aggregation mismatch!");
                    return false;
                }

                // Day 100 Ranger hit 1 (no food, no recent damage) -> 39 DMG
                stats.currentHealth = 299;
                stats.TakeDamage(129, Vector3.zero, Vector3.back);
                int normalTaken = 299 - stats.currentHealth;
                if (normalTaken != 39)
                {
                    Debug.LogError($"[Test 129] Day 100 Ranger vs Full Taro Lv10+Spec6 expected 39 DMG, got {normalTaken}!");
                    return false;
                }

                // Follow-up hit within 3s triggers Taro Lv.5 Unbreakable Root (+15%) + Iron Root Stance (+25%) + Thick Skin (+10%) = 50% Stage 2 -> 22 DMG
                stats.currentHealth = 299;
                buffMgr.SetActiveGastronomyBuff(GastronomyBuffType.IronRootStance, 60f);
                stats.TakeDamage(129, Vector3.zero, Vector3.back);
                int ironRootAdaptiveTaken = 299 - stats.currentHealth;
                if (ironRootAdaptiveTaken != 22)
                {
                    Debug.LogError($"[Test 129] Day 100 Ranger vs Iron Root + Unbreakable Root expected 22 DMG, got {ironRootAdaptiveTaken}!");
                    return false;
                }

                // Fresh hit with Iron Root Stance active (without prior Unbreakable Root proc) -> 28 DMG exact V0.4 table
                Object.DestroyImmediate(stats);
                stats = playerGo.AddComponent<PlayerStats>();
                stats.maxHealth = 299;
                stats.currentHealth = 299;
                stats.TakeDamage(129, Vector3.zero, Vector3.back);
                int ironRootFreshTaken = 299 - stats.currentHealth;
                if (ironRootFreshTaken != 28)
                {
                    Debug.LogError($"[Test 129] Day 100 Ranger vs fresh Iron Root Stance expected 28 DMG, got {ironRootFreshTaken}!");
                    return false;
                }

                // Taro 5-pc Root Counter Shockwave arm -> consume -> ICD 6.0s blocks immediate re-arm
                if (!Mathf.Approximately(PlayerStats.RootCounterShockwaveICD, 6.0f))
                {
                    Debug.LogError("[Test 129] RootCounterShockwaveICD must be 6.0f!");
                    return false;
                }
                stats.ArmRootCounterIfEligible();
                if (!stats.IsRootCounterArmed || !stats.TryConsumeRootCounter() || stats.IsRootCounterArmed)
                {
                    Debug.LogError("[Test 129] RootCounter arm/consume lifecycle failed!");
                    return false;
                }
                stats.ArmRootCounterIfEligible();
                if (stats.IsRootCounterArmed)
                {
                    Debug.LogError("[Test 129] RootCounter bypassed 6.0s internal cooldown!");
                    return false;
                }

                // Equip Full Corn Set: check 2/4/5-pc bonuses & -10% Dodge Stamina from Stalker Tread Boots
                armorState.EquipItem(EquipmentSlotType.Helmet, cornVisor, out _);
                armorState.EquipItem(EquipmentSlotType.Chest, cornCoat, out _);
                armorState.EquipItem(EquipmentSlotType.Gloves, cornBracers, out _);
                armorState.EquipItem(EquipmentSlotType.Boots, cornBoots, out _);
                armorState.EquipItem(EquipmentSlotType.Necklace, cornEmblem, out _);

                var cornSnap = armorState.GetAggregatedArmorStats();
                if (cornSnap.CornSetBonus.EquippedPieceCount != 5 ||
                    Mathf.Abs(cornSnap.CornSetBonus.ProjectileSpeedBonus - 0.12f) > 0.001f ||
                    Mathf.Abs(cornSnap.CornSetBonus.RangedRangeBonus - 0.10f) > 0.001f ||
                    Mathf.Abs(cornSnap.CornSetBonus.CritDamageBonus - 0.20f) > 0.001f ||
                    cornSnap.CornSetBonus.HeavyVolleyExtraPierce != 1 ||
                    !cornSnap.CornSetBonus.HasGoldenRicochet ||
                    Mathf.Abs(cornSnap.BonusDodgeStaminaReduction - 0.10f) > 0.001f ||
                    !Mathf.Approximately(PlayerEquipment.GoldenRicochetICD, 1.5f))
                {
                    Debug.LogError($"[Test 129] Corn Set or Stalker Boots Dodge Stamina mismatch! dodgeRed={cornSnap.BonusDodgeStaminaReduction}, ricochet={cornSnap.CornSetBonus.HasGoldenRicochet}");
                    return false;
                }

                Debug.Log("✅ Test 129: Plating Lv1-10, Taro Pre-DR (35% floor), 299 MaxHP, Day100 Ranger (39/28 DMG), 0.30s i-Frames SSOT, & Taro/Corn set bonuses verified.");
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[Test 129] Exception: {ex.Message}\n{ex.StackTrace}");
                return false;
            }
            finally
            {
                if (playerGo != null) Object.DestroyImmediate(playerGo);
                if (prevBuff != null) ServiceLocator.Register<IBuffStateService>(prevBuff);
                else ServiceLocator.Unregister<IBuffStateService>();
                if (prevDmg != null) ServiceLocator.Register<IPlayerDamageNotifier>(prevDmg);
                else ServiceLocator.Unregister<IPlayerDamageNotifier>();
            }
        }

        // Test 130: Gastronomy enum buffs, Instant Recovery preserves active buffs + Heartroot +5% heal, KitchenStove water validation & 4-burner speedups, Boss Core 0G guards & Day 41 shop gating
        internal static bool Test_V04_FoodGastronomy_InstantRecovery_KitchenWater_And_MerchantGuards_Audit()
        {
            GameObject playerGo = null;
            GameObject stoveGo = null;
            GameObject tempBottleGo = null;
            var prevTime = ServiceLocator.Resolve<ITimeService>();
            var prevBuff = ServiceLocator.Resolve<IBuffStateService>();
            var prevDmg = ServiceLocator.Resolve<IPlayerDamageNotifier>();
            var prevWater = ServiceLocator.Resolve<IWaterService>();

            var existingBottle = PlayerWaterBottle.Instance;
            int prevBottleLv = existingBottle != null ? existingBottle.BottleLevel : 1;
            float prevBottleWater = existingBottle != null ? existingBottle.CurrentWater : 100f;

            try
            {
                // 1. Food Gastronomy enum, Instant Recovery (+10/25/50% + Heartroot +5%), cooldown 3.0s & buff preservation
                playerGo = new GameObject("Test130_Player");
                var inv = playerGo.AddComponent<InventoryComponent>();
                inv.maxCapacity = 16;
                inv.slots = new List<InventorySlot>();
                for (int i = 0; i < 16; i++) inv.slots.Add(new InventorySlot());

                var armorState = playerGo.AddComponent<PlayerArmorUpgradeState>();
                var stats = playerGo.AddComponent<PlayerStats>();
                var buffMgr = playerGo.AddComponent<PlayerBuffManager>();
                stats.maxHealth = 200;
                stats.currentHealth = 50;
                stats.maxStamina = 120f;
                stats.currentStamina = 40f;

                var talisman = AssetDatabase.LoadAssetAtPath<EquipmentItemData>("Assets/Data/Items/Equipment/item_heartroot_talisman.asset");
                if (talisman != null) armorState.EquipItem(EquipmentSlotType.Necklace, talisman, out _); // +5% Healing Received (+35 HP)

                stats.RefreshArmorDerivedStats(adjustCurrentHealth: false); // 200 + 35 = 235 Max HP

                var cup = AssetDatabase.LoadAssetAtPath<FoodItemData>("Assets/Data/Items/Food/Food_SteamedSweetPotatoCup.asset");
                var broth = AssetDatabase.LoadAssetAtPath<FoodItemData>("Assets/Data/Items/Food/Food_HeartyTaroBroth.asset");
                var elixir = AssetDatabase.LoadAssetAtPath<FoodItemData>("Assets/Data/Items/Food/Food_GoldenElixirSoup.asset");
                var platter = AssetDatabase.LoadAssetAtPath<FoodItemData>("Assets/Data/Items/Food/Food_GreenhollowBerserkerPlatter.asset");
                var bottleItem = AssetDatabase.LoadAssetAtPath<FoodItemData>("Assets/Data/Items/Food/Food_BottleOfWater.asset");

                if (cup == null || broth == null || elixir == null || platter == null || bottleItem == null)
                {
                    Debug.LogError("[Test 130] Missing one or more V0.4 Food assets!");
                    return false;
                }

                if (!cup.isInstantRecovery || !Mathf.Approximately(cup.healPercentMaxHp, 0.10f) ||
                    !broth.isInstantRecovery || !Mathf.Approximately(broth.healPercentMaxHp, 0.25f) ||
                    !elixir.isInstantRecovery || !Mathf.Approximately(elixir.healPercentMaxHp, 0.50f) ||
                    !Mathf.Approximately(elixir.staminaRestorePercent, 0.10f) ||
                    platter.gastronomyBuff != GastronomyBuffType.BerserkerHarvest)
                {
                    Debug.LogError("[Test 130] V0.4 Food asset properties mismatch!");
                    return false;
                }

                // Consume Gastronomy food first at t=100
                inv.SetFoodCooldownTimeOverride(100.0);
                inv.slots[0].item = platter;
                inv.slots[0].quantity = 1;
                inv.slots[1].item = elixir;
                inv.slots[1].quantity = 2;
                inv.slots[2].item = bottleItem;
                inv.slots[2].quantity = 1;

                if (!inv.TryUseItem(0) || buffMgr.ActiveGastronomyBuff != GastronomyBuffType.BerserkerHarvest)
                {
                    Debug.LogError("[Test 130] Consuming Gastronomy Platter did not activate BerserkerHarvest!");
                    return false;
                }

                // Cooldown 3.0s blocks immediate Instant Recovery food, while Bottle of Water remains exempt
                if (inv.TryUseItem(1))
                {
                    Debug.LogError("[Test 130] Instant Recovery bypassed 3.0s global food cooldown!");
                    return false;
                }
                if (existingBottle == null)
                {
                    tempBottleGo = new GameObject("Test130_Bottle");
                    existingBottle = tempBottleGo.AddComponent<PlayerWaterBottle>();
                }
                existingBottle.SetBottleLevel(1);
                existingBottle.SetWater(100f);
                ServiceLocator.Register<IWaterService>(existingBottle);
                if (!inv.TryUseItem(2))
                {
                    Debug.LogError("[Test 130] Bottle of Water should be exempt from 3.0s food cooldown!");
                    return false;
                }

                // After 3.0s, Instant Recovery Elixir heals round(235 * 0.50 * 1.05) = 123 HP, restores 12 Stam, AND preserves BerserkerHarvest!
                inv.SetFoodCooldownTimeOverride(103.5);
                stats.currentHealth = 50;
                stats.currentStamina = 40f;
                int expectedElixirHeal = Mathf.RoundToInt(stats.maxHealth * 0.50f * 1.05f);
                if (!inv.TryUseItem(1) ||
                    stats.currentHealth != 50 + expectedElixirHeal ||
                    !Mathf.Approximately(stats.currentStamina, 52f) ||
                    buffMgr.ActiveGastronomyBuff != GastronomyBuffType.BerserkerHarvest)
                {
                    Debug.LogError($"[Test 130] Instant Recovery failed! hp={stats.currentHealth}/{50 + expectedElixirHeal}, stam={stats.currentStamina}, buff={buffMgr.ActiveGastronomyBuff}");
                    return false;
                }

                // 2. Verify all 13 KitchenRecipe assets strip Food_BottleOfWater from ingredients[]
                string[] recipeGuids = AssetDatabase.FindAssets("t:KitchenRecipe", new[] { "Assets/Data/Recipes/Cooking" });
                if (recipeGuids.Length != 13)
                {
                    Debug.LogError($"[Test 130] Expected 13 KitchenRecipe assets, found {recipeGuids.Length}!");
                    return false;
                }

                KitchenRecipe waterRecipe = null;
                for (int i = 0; i < recipeGuids.Length; i++)
                {
                    var rec = AssetDatabase.LoadAssetAtPath<KitchenRecipe>(AssetDatabase.GUIDToAssetPath(recipeGuids[i]));
                    if (rec == null) continue;
                    var ingList = rec.GetAllIngredients();
                    for (int k = 0; k < ingList.Count; k++)
                    {
                        if (ingList[k]?.item != null && string.Equals(ingList[k].item.itemId, "food_bottle_water", StringComparison.OrdinalIgnoreCase))
                        {
                            Debug.LogError($"[Test 130] Recipe '{rec.recipeName}' still contains food_bottle_water inside ingredients[]!");
                            return false;
                        }
                    }
                    if (rec.WaterLitersRequired > 0f && waterRecipe == null)
                    {
                        waterRecipe = rec;
                    }
                }

                // 3. KitchenStove explicit WaterLitersRequired check & Lv 1..3 burner counts/durations
                stoveGo = new GameObject("Test130_Stove");
                var stove = stoveGo.AddComponent<KitchenStove>();
                stove.SetStoveLevel(1);
                if (stove.ActiveBurnerCount != 3 || !Mathf.Approximately(stove.CookingDurationMultiplier, 1.00f))
                {
                    Debug.LogError("[Test 130] Stove Lv 1 burner/multiplier mismatch!");
                    return false;
                }
                stove.SetStoveLevel(3);
                if (stove.ActiveBurnerCount != 4 || !Mathf.Approximately(stove.CookingDurationMultiplier, 0.55f))
                {
                    Debug.LogError("[Test 130] Stove Lv 3 4-burner/0.55x multiplier mismatch!");
                    return false;
                }

                // Populate solid ingredients for waterRecipe, empty the water bottle -> must reject!
                var cookInv = playerGo.GetComponent<InventoryComponent>();
                var waterIngs = waterRecipe.GetAllIngredients();
                for (int i = 0; i < waterIngs.Count && i + 4 < cookInv.slots.Count; i++)
                {
                    cookInv.slots[i + 4].item = waterIngs[i].item;
                    cookInv.slots[i + 4].quantity = waterIngs[i].quantity;
                }
                existingBottle.SetWater(Mathf.Max(0f, waterRecipe.WaterLitersRequired - 1f));
                if (stove.CanCookSlot(waterRecipe, cookInv, 0, out string failReason))
                {
                    Debug.LogError("[Test 130] KitchenStove allowed cooking without sufficient WaterLitersRequired!");
                    return false;
                }
                existingBottle.SetWater(waterRecipe.WaterLitersRequired + 5f);
                if (!stove.CanCookSlot(waterRecipe, cookInv, 0, out failReason))
                {
                    Debug.LogError($"[Test 130] KitchenStove blocked valid cooking when water & ingredients present: {failReason}");
                    return false;
                }

                // 4. Boss Core Merchant Buy & Sell Guards (0 G buy-block + canSell==false) + Day 41 Armor Gating
                string[] bossCorePaths =
                {
                    "Assets/Data/Items/MonsterDrops/Mat_CyclopsEye.asset",
                    "Assets/Data/Items/MonsterDrops/Mat_ColossusCore.asset",
                    "Assets/Data/Items/MonsterDrops/Mat_CobCore.asset"
                };
                foreach (var p in bossCorePaths)
                {
                    var core = AssetDatabase.LoadAssetAtPath<ItemData>(p);
                    if (core == null || core.canSell || core.buyPrice != 0 || core.sellPrice != 0 ||
                        !MerchantShopUI.IsUnsellableKeyItem(core) || MerchantShopUI.CanPurchaseItem(core))
                    {
                        Debug.LogError($"[Test 130] Boss Core Merchant guard failed for '{p}'! canSell={core?.canSell}, buy={core?.buyPrice}, sell={core?.sellPrice}");
                        return false;
                    }
                }

                var mockTime = new MockTimeService();
                ServiceLocator.Register<ITimeService>(mockTime);
                string[] armorPaths =
                {
                    "Assets/Data/Items/Equipment/item_taro_horn_helm.asset",
                    "Assets/Data/Items/Equipment/item_colossus_bark_plate.asset",
                    "Assets/Data/Items/Equipment/item_iron_root_gauntlets.asset",
                    "Assets/Data/Items/Equipment/item_earthshaker_greaves.asset",
                    "Assets/Data/Items/Equipment/item_heartroot_talisman.asset",
                    "Assets/Data/Items/Equipment/item_ranger_sight_visor.asset",
                    "Assets/Data/Items/Equipment/item_golden_husk_coat.asset",
                    "Assets/Data/Items/Equipment/item_kernel_trigger_bracers.asset",
                    "Assets/Data/Items/Equipment/item_stalker_tread_boots.asset",
                    "Assets/Data/Items/Equipment/item_golden_cob_emblem.asset"
                };
                foreach (var p in armorPaths)
                {
                    var eq = AssetDatabase.LoadAssetAtPath<EquipmentItemData>(p);
                    if (eq == null || eq.unlockDay != 41)
                    {
                        Debug.LogError($"[Test 130] Armor '{p}' unlockDay expected 41, got {eq?.unlockDay}");
                        return false;
                    }
                    mockTime.CurrentDay = 40;
                    if (MerchantShopUI.IsEquipmentUnlockedToday(eq) || MerchantShopUI.CanPurchaseItem(eq))
                    {
                        Debug.LogError($"[Test 130] Armor '{p}' unlocked prematurely on Day 40!");
                        return false;
                    }
                    mockTime.CurrentDay = 41;
                    if (!MerchantShopUI.IsEquipmentUnlockedToday(eq) || !MerchantShopUI.CanPurchaseItem(eq))
                    {
                        Debug.LogError($"[Test 130] Armor '{p}' still locked on Day 41!");
                        return false;
                    }
                }

                Debug.Log("✅ Test 130: Instant Recovery (+10/25/50% + Heartroot +5%), Gastronomy Buff preservation, 13 water-decoupled recipes, Stove water guard, Boss Core 0G/canSell guards & Day 41 gating verified.");
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[Test 130] Exception: {ex.Message}\n{ex.StackTrace}");
                return false;
            }
            finally
            {
                if (existingBottle != null && existingBottle != tempBottleGo?.GetComponent<PlayerWaterBottle>())
                {
                    existingBottle.SetBottleLevel(prevBottleLv);
                    existingBottle.SetWater(prevBottleWater);
                }
                if (stoveGo != null) Object.DestroyImmediate(stoveGo);
                if (tempBottleGo != null) Object.DestroyImmediate(tempBottleGo);
                if (playerGo != null) Object.DestroyImmediate(playerGo);

                if (prevWater != null) ServiceLocator.Register<IWaterService>(prevWater);
                else ServiceLocator.Unregister<IWaterService>();
                if (prevBuff != null) ServiceLocator.Register<IBuffStateService>(prevBuff);
                else ServiceLocator.Unregister<IBuffStateService>();
                if (prevDmg != null) ServiceLocator.Register<IPlayerDamageNotifier>(prevDmg);
                else ServiceLocator.Unregister<IPlayerDamageNotifier>();
                if (prevTime != null) ServiceLocator.Register<ITimeService>(prevTime);
                else ServiceLocator.Unregister<ITimeService>();
            }
        }

        // Test 131: Homestead Logistics curves, Harvest Moon (+25% growth & auto-reset), Well-Rested lifecycle, & Backward-Safe Save/Load compatibility
        internal static bool Test_V04_HomesteadLogistics_HarvestMoon_WellRested_And_SaveCompatibility_Audit()
        {
            GameObject sinkGo = null;
            GameObject stoveGo = null;
            GameObject bottleGo = null;
            GameObject watererGo = null;
            GameObject farmExpGo = null;
            GameObject playerGo = null;

            var prevExp = FarmlandExpansionManager.Instance;
            var prevBuff = ServiceLocator.Resolve<IBuffStateService>();
            var prevDmg = ServiceLocator.Resolve<IPlayerDamageNotifier>();

            try
            {
                // 1. Homestead Logistics progression curves
                int[] expectedDeeds = { 8000, 20000, 45000, 85000, 140000 };
                for (int i = 0; i < expectedDeeds.Length; i++)
                {
                    int plots = 6 + i * 2;
                    if (HomesteadLogisticsEvaluator.GetLandExpansionCost(plots) != expectedDeeds[i])
                    {
                        Debug.LogError($"[Test 131] Land Deed cost mismatch for {plots} plots!");
                        return false;
                    }
                }
                if (HomesteadLogisticsEvaluator.GetKitchenSinkBatchSize(1) != 1 || HomesteadLogisticsEvaluator.GetKitchenSinkBatchSize(4) != 8 ||
                    !Mathf.Approximately(HomesteadLogisticsEvaluator.GetKitchenSinkWashDuration(1), 10f) ||
                    !Mathf.Approximately(HomesteadLogisticsEvaluator.GetKitchenSinkWashDuration(4), 2.5f) ||
                    !Mathf.Approximately(HomesteadLogisticsEvaluator.GetWaterBottleMaxLiters(1), 100f) ||
                    !Mathf.Approximately(HomesteadLogisticsEvaluator.GetWaterBottleMaxLiters(4), 300f) ||
                    HomesteadLogisticsEvaluator.GetWaterBottleDailyRefills(4) != 4 ||
                    !Mathf.Approximately(HomesteadLogisticsEvaluator.GetPlantWatererMaxLiters(3), 350f) ||
                    HomesteadLogisticsEvaluator.GetPlantWatererDailyRefills(3) != 4)
                {
                    Debug.LogError("[Test 131] HomesteadLogisticsEvaluator upgrade curve mismatch!");
                    return false;
                }

                // 2. Harvest Moon cadence (25/50/75/100) + next-day activation + auto-reset
                if (!EnemyDayScalingEvaluator.IsHarvestMoonDay(25) || !EnemyDayScalingEvaluator.IsHarvestMoonDay(100) || EnemyDayScalingEvaluator.IsHarvestMoonDay(10))
                {
                    Debug.LogError("[Test 131] IsHarvestMoonDay cadence mismatch!");
                    return false;
                }

                farmExpGo = new GameObject("Test131_FarmExpansion");
                var expMgr = farmExpGo.AddComponent<FarmlandExpansionManager>();
                expMgr.SetHarvestMoonState(activeToday: false, nextDay: true);
                expMgr.AdvanceHarvestMoonDay();
                if (!expMgr.IsHarvestMoonActiveToday || expMgr.IsHarvestMoonNextDay)
                {
                    Debug.LogError("[Test 131] Harvest Moon did not activate on next day!");
                    return false;
                }
                expMgr.AdvanceHarvestMoonDay();
                if (expMgr.IsHarvestMoonActiveToday || expMgr.IsHarvestMoonNextDay)
                {
                    Debug.LogError("[Test 131] Harvest Moon did not auto-reset on the following day!");
                    return false;
                }

                // 3. Well-Rested Early Sleep lifecycle & Wave 1 clear
                playerGo = new GameObject("Test131_Player");
                var stats = playerGo.AddComponent<PlayerStats>();
                var buffMgr = playerGo.AddComponent<PlayerBuffManager>();
                float baseRegen = stats.staminaRegenRate;
                stats.SetWellRestedActive(true);
                if (!stats.IsWellRestedActive || !Mathf.Approximately(stats.staminaRegenRate, baseRegen * 1.10f))
                {
                    Debug.LogError($"[Test 131] Well-Rested should grant +10% Stamina Regen! active={stats.IsWellRestedActive}, rate={stats.staminaRegenRate}");
                    return false;
                }
                stats.SetWellRestedActive(false);
                if (stats.IsWellRestedActive || !Mathf.Approximately(stats.staminaRegenRate, baseRegen))
                {
                    Debug.LogError("[Test 131] Well-Rested did not clean up cleanly on Wave 1 completion!");
                    return false;
                }

                // 4a. Legacy Alpha 0.3.0 JSON Compatibility: missing/0 upgrade levels clamp safely to Lv 1 (100 L, 3 burners)
                sinkGo = new GameObject("Test131_Sink");
                sinkGo.AddComponent<InventoryComponent>();
                var sink = sinkGo.AddComponent<KitchenSinkInteractable>();

                stoveGo = new GameObject("Test131_Stove");
                var stove = stoveGo.AddComponent<KitchenStove>();
                var cup = AssetDatabase.LoadAssetAtPath<FoodItemData>("Assets/Data/Items/Food/Food_SteamedSweetPotatoCup.asset");
                var cupRecipe = AssetDatabase.LoadAssetAtPath<KitchenRecipe>("Assets/Data/Recipes/Cooking/Recipe_SteamedSweetPotatoCup.asset");
                if (cupRecipe != null) stove.SetRecipes(new[] { cupRecipe });

                bottleGo = new GameObject("Test131_Bottle");
                var bottle = bottleGo.AddComponent<PlayerWaterBottle>();

                watererGo = new GameObject("Test131_Waterer");
                var waterer = watererGo.AddComponent<PlantWaterer>();

                var legacyData = JsonUtility.FromJson<GameSaveData>("{\"gold\":5000,\"currentDay\":10,\"waterBottleAmount\":80}");
                SaveSystemManager.RestoreV04HomesteadLevelsAndWater(legacyData, sink, stove, bottle, waterer);
                if (sink.SinkLevel != 1 || stove.StoveLevel != 1 || stove.ActiveBurnerCount != 3 ||
                    bottle.BottleLevel != 1 || !Mathf.Approximately(bottle.MaxWater, 100f) || !Mathf.Approximately(bottle.CurrentWater, 80f) ||
                    waterer.WatererLevel != 1 || !Mathf.Approximately(waterer.MaxWater, 100f))
                {
                    Debug.LogError($"[Test 131] Legacy Alpha 0.3.0 save clamp to Lv 1 failed! sink={sink.SinkLevel}, stove={stove.StoveLevel}, bottle={bottle.BottleLevel}/{bottle.MaxWater}, waterer={waterer.WatererLevel}");
                    return false;
                }

                // 4b. Round-trip V0.4 JSON Save/Load with Lv 3 Stove (burner #4 active), Lv 4 Bottle (300 L), Harvest Moon, Well-Rested & Gastronomy Buff
                var v04Save = new GameSaveData
                {
                    kitchenSinkLevel = 4,
                    kitchenStoveLevel = 3,
                    waterBottleLevel = 4,
                    waterBottleAmount = 275f,
                    plantWatererLevel = 3,
                    plantWatererAmount = 320f,
                    isHarvestMoonNextDay = true,
                    isHarvestMoonActiveToday = false,
                    hasWellRestedBuff = true,
                    activeGastronomyBuff = (int)GastronomyBuffType.IronRootStance
                };
                v04Save.stoveBurnerSlots.Add(new SavedStoveBurnerSlot
                {
                    slotIndex = 3, // 4th burner (only valid on Stove Lv 3)
                    state = (int)CookingState.Cooking,
                    recipeName = cupRecipe != null ? cupRecipe.recipeName : "Steamed Sweet Potato Cup",
                    remainingTime = 20f,
                    totalDuration = 24.75f,
                    outputItemId = cup != null ? cup.itemId : "food_instant_small",
                    outputQuantity = 2
                });

                string json = JsonUtility.ToJson(v04Save);
                var reloaded = JsonUtility.FromJson<GameSaveData>(json);

                // Reset components back to Lv 1 before restore to prove restore order runs levels BEFORE volume/slot hydration
                sink.SetSinkLevel(1);
                stove.SetStoveLevel(1);
                bottle.SetBottleLevel(1);
                waterer.SetWatererLevel(1);

                SaveSystemManager.RestoreV04HomesteadLevelsAndWater(reloaded, sink, stove, bottle, waterer);
                stove.RestoreStoveState(reloaded.stoveBurnerSlots, id => cup);
                expMgr.SetHarvestMoonState(reloaded.isHarvestMoonActiveToday, reloaded.isHarvestMoonNextDay);
                stats.SetWellRestedActive(reloaded.hasWellRestedBuff);
                buffMgr.RestoreGastronomyBuff(reloaded.activeGastronomyBuff, 120f);

                var slot4 = stove.GetSlot(3);
                if (sink.SinkLevel != 4 ||
                    stove.StoveLevel != 3 || stove.ActiveBurnerCount != 4 || slot4 == null || !slot4.IsCooking ||
                    bottle.BottleLevel != 4 || !Mathf.Approximately(bottle.MaxWater, 300f) || !Mathf.Approximately(bottle.CurrentWater, 275f) ||
                    waterer.WatererLevel != 3 || !Mathf.Approximately(waterer.CurrentWater, 320f) ||
                    !expMgr.IsHarvestMoonNextDay || !stats.IsWellRestedActive || buffMgr.ActiveGastronomyBuff != GastronomyBuffType.IronRootStance)
                {
                    Debug.LogError($"[Test 131] V0.4 Round-trip Save/Load failed! bottle={bottle.CurrentWater}/{bottle.MaxWater}, slot4Cooking={slot4?.IsCooking}, wellRested={stats.IsWellRestedActive}, gastro={buffMgr.ActiveGastronomyBuff}");
                    return false;
                }

                Debug.Log("✅ Test 131: Homestead Logistics curves, Harvest Moon, Well-Rested, Alpha 0.3.0 clamp & Lv3/Lv4 V0.4 Save/Load round-trip verified.");
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[Test 131] Exception: {ex.Message}\n{ex.StackTrace}");
                return false;
            }
            finally
            {
                FarmlandExpansionManager.Instance = prevExp;
                if (sinkGo != null) Object.DestroyImmediate(sinkGo);
                if (stoveGo != null) Object.DestroyImmediate(stoveGo);
                if (bottleGo != null) Object.DestroyImmediate(bottleGo);
                if (watererGo != null) Object.DestroyImmediate(watererGo);
                if (farmExpGo != null) Object.DestroyImmediate(farmExpGo);
                if (playerGo != null) Object.DestroyImmediate(playerGo);

                if (prevBuff != null) ServiceLocator.Register<IBuffStateService>(prevBuff);
                else ServiceLocator.Unregister<IBuffStateService>();
                if (prevDmg != null) ServiceLocator.Register<IPlayerDamageNotifier>(prevDmg);
                else ServiceLocator.Unregister<IPlayerDamageNotifier>();
            }
        }
    }
}
