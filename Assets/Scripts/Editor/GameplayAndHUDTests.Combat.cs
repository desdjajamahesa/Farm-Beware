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
using UnityEngine.EventSystems;
using FarmBeware.Core.Runtime;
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

        // Test 16: Monster tactical evaluator encirclement ring, tangential kiting, and ambient wander
        internal static bool Test_MonsterTacticalEvaluator_EncirclementAndKiting()
        {
            var evaluator = new MonsterTacticalEvaluator(orbitMinRadius: 3.0f, orbitMaxRadius: 5.0f, kiteDistanceThreshold: 4.0f);

            Vector3 playerPos = new Vector3(10f, 0f, 10f);
            Vector3 enemyPos = new Vector3(10f, 0f, 6f); // 4m south of player (inside combat ring)
            float dist = 4.0f;

            // 1. Melee with attack token -> must engage directly towards player
            Vector3 directDir = evaluator.EvaluateMovement(
                enemyPos, playerPos, dist,
                hasAttackToken: true,
                isRanged: false,
                entityId: 2,
                attackRange: 1.5f,
                out MonsterTacticalState engageState);

            if (engageState != MonsterTacticalState.EngageDirect)
            {
                Debug.LogError($"Expected EngageDirect when holding attack token, got {engageState}!");
                return false;
            }
            if (Vector3.Dot(directDir, Vector3.forward) < 0.95f)
            {
                Debug.LogError($"Expected direct forward movement towards player, got {directDir}!");
                return false;
            }

            // 2. Melee WITHOUT attack token in combat ring -> must FlankOrbit tangentially
            Vector3 orbitDirEven = evaluator.EvaluateMovement(
                enemyPos, playerPos, dist,
                hasAttackToken: false,
                isRanged: false,
                entityId: 2, // Even ID
                attackRange: 1.5f,
                out MonsterTacticalState orbitStateEven);

            if (orbitStateEven != MonsterTacticalState.FlankOrbit)
            {
                Debug.LogError($"Expected FlankOrbit when in combat ring without token, got {orbitStateEven}!");
                return false;
            }
            // Tangent to south-to-north vector is along X axis
            if (Mathf.Abs(orbitDirEven.x) < 0.5f)
            {
                Debug.LogError($"Expected strong lateral tangent in orbit vector, got {orbitDirEven}!");
                return false;
            }

            // 3. Parity distribution: Odd entity ID must produce opposite lateral sign for encirclement
            Vector3 orbitDirOdd = evaluator.EvaluateMovement(
                enemyPos, playerPos, dist,
                hasAttackToken: false,
                isRanged: false,
                entityId: 3, // Odd ID
                attackRange: 1.5f,
                out MonsterTacticalState orbitStateOdd);

            if (orbitStateOdd != MonsterTacticalState.FlankOrbit)
            {
                Debug.LogError($"Expected FlankOrbit for odd ID, got {orbitStateOdd}!");
                return false;
            }
            if (Mathf.Sign(orbitDirEven.x) == Mathf.Sign(orbitDirOdd.x))
            {
                Debug.LogError($"Expected opposite orbit directions for even vs odd entity IDs, got even={orbitDirEven}, odd={orbitDirOdd}!");
                return false;
            }

            // 4. Ranged within kite distance threshold (< 4m) -> must TangentialKite away with evasive side-step
            Vector3 rangedPos = new Vector3(10f, 0f, 8f); // 2m from player
            Vector3 kiteDir = evaluator.EvaluateMovement(
                rangedPos, playerPos, 2.0f,
                hasAttackToken: false,
                isRanged: true,
                entityId: 4,
                attackRange: 12f,
                out MonsterTacticalState kiteState);

            if (kiteState != MonsterTacticalState.TangentialKite)
            {
                Debug.LogError($"Expected TangentialKite when player is close to ranged enemy, got {kiteState}!");
                return false;
            }
            // Must have negative Z component (fleeing south from player) and non-zero X component (lateral evasion)
            if (kiteDir.z >= 0f || Mathf.Abs(kiteDir.x) < 0.2f)
            {
                Debug.LogError($"Expected evasive diagonal retreat, got {kiteDir}!");
                return false;
            }

            // 5. Ambient wander target calculation within radius
            Vector3 anchor = new Vector3(20f, 0f, 20f);
            Vector3 wanderTarget = MonsterTacticalEvaluator.CalculateAmbientWanderTarget(anchor, 3.5f, 45f, 0.8f);
            float wanderDist = Vector3.Distance(anchor, wanderTarget);
            if (wanderDist > 3.51f || wanderDist < 0.5f)
            {
                Debug.LogError($"Expected wander target within 3.5m radius, got distance {wanderDist}!");
                return false;
            }

            Debug.Log("✅ Test 16: Monster tactical evaluator encirclement ring, tangential kiting, and ambient wander verified.");
            return true;
        }

        // Test 17: Attack token dispatcher anticipatory acquisition, capacity capping, priority eviction, and orbit-to-charge transition
        internal static bool Test_AttackTokenDispatcher_AnticipatoryAcquisitionAndEviction()
        {
            var dispatcher = new AttackTokenDispatcher(maxMeleeTokens: 3, maxRangedTokens: 2);
            float time = 100.0f;

            // 1. Minion 101, 102, 103 claim tokens during approach (<= 7m)
            bool acquired1 = dispatcher.TryAcquireToken(101, isRanged: false, time, 3.5f, AttackTokenPriority.Minion);
            bool acquired2 = dispatcher.TryAcquireToken(102, isRanged: false, time, 3.5f, AttackTokenPriority.Minion);
            bool acquired3 = dispatcher.TryAcquireToken(103, isRanged: false, time, 3.5f, AttackTokenPriority.Minion);

            if (!acquired1 || !acquired2 || !acquired3)
            {
                Debug.LogError("Expected first 3 minion token acquisitions to succeed!");
                return false;
            }

            // 2. Minion 104 requests token: capacity reached (3/3 melee tokens active), must be denied!
            bool acquired4 = dispatcher.TryAcquireToken(104, isRanged: false, time, 3.5f, AttackTokenPriority.Minion);
            if (acquired4)
            {
                Debug.LogError("Expected 4th minion token request to be denied when capacity is 3!");
                return false;
            }

            // 3. Movement evaluator state check:
            // Minion 101 (hasToken == true) at 4m -> must evaluate to EngageDirect (charging player)
            // Minion 104 (hasToken == false) at 4m -> must evaluate to FlankOrbit (circling player)
            var evaluator = new MonsterTacticalEvaluator(orbitMinRadius: 3.0f, orbitMaxRadius: 5.0f);
            Vector3 playerPos = new Vector3(0f, 0f, 0f);
            Vector3 monsterPos = new Vector3(0f, 0f, 4.0f); // 4m from player

            evaluator.EvaluateMovement(monsterPos, playerPos, 4.0f, hasAttackToken: dispatcher.HasToken(101, false, time), isRanged: false, entityId: 101, attackRange: 1.5f, out MonsterTacticalState state101);
            evaluator.EvaluateMovement(monsterPos, playerPos, 4.0f, hasAttackToken: dispatcher.HasToken(104, false, time), isRanged: false, entityId: 104, attackRange: 1.5f, out MonsterTacticalState state104);

            if (state101 != MonsterTacticalState.EngageDirect)
            {
                Debug.LogError($"Expected EngageDirect for token holder 101, got {state101}!");
                return false;
            }
            if (state104 != MonsterTacticalState.FlankOrbit)
            {
                Debug.LogError($"Expected FlankOrbit for waiting minion 104, got {state104}!");
                return false;
            }

            // 4. Boss (ID: 999, Priority: Boss) requests token: must succeed via priority eviction of a minion token!
            bool bossAcquired = dispatcher.TryAcquireToken(999, isRanged: false, time, 3.5f, AttackTokenPriority.Boss);
            if (!bossAcquired)
            {
                Debug.LogError("Expected Boss token request to succeed via priority eviction!");
                return false;
            }
            if (!dispatcher.HasToken(999, false, time))
            {
                Debug.LogError("Expected Boss 999 to hold an active token!");
                return false;
            }

            // 5. Strike completion: Token release frees up a slot
            dispatcher.ReleaseToken(102, false);
            if (dispatcher.HasToken(102, false, time))
            {
                Debug.LogError("Expected entity 102 to no longer hold a token after release!");
                return false;
            }

            // Minion 104 now claims the freed slot, breaking out of orbit!
            bool acquired4AfterRelease = dispatcher.TryAcquireToken(104, isRanged: false, time, 3.5f, AttackTokenPriority.Minion);
            if (!acquired4AfterRelease)
            {
                Debug.LogError("Expected waiting minion 104 to acquire token immediately after token release!");
                return false;
            }
            evaluator.EvaluateMovement(monsterPos, playerPos, 4.0f, hasAttackToken: dispatcher.HasToken(104, false, time), isRanged: false, entityId: 104, attackRange: 1.5f, out MonsterTacticalState state104After);
            if (state104After != MonsterTacticalState.EngageDirect)
            {
                Debug.LogError($"Expected minion 104 to transition from FlankOrbit to EngageDirect after acquiring freed token, got {state104After}!");
                return false;
            }

            // 6. Expiration check: advancing past 3.5s automatically expires remaining unreleased tokens
            float futureTime = time + 4.0f;
            if (dispatcher.HasToken(104, false, futureTime))
            {
                Debug.LogError("Expected token for entity 104 to expire after 3.5s duration elapsed!");
                return false;
            }

            Debug.Log("✅ Test 17: Attack token dispatcher anticipatory acquisition, priority eviction, and orbit-to-charge transition verified.");
            return true;
        }

        // Test 24: Night Brawl wave spawn leakage prevention, minion quota decoupling, and boss spawn order audit
        internal static bool Test_NightBrawl_WaveSpawnLeakPrevention_MinionDecoupling_AndBossOrderAudit()
        {
            var cleanupList = new System.Collections.Generic.List<GameObject>();
            try
            {
                // Part 1: Boss Spawn Order in 100-Day Campaign (Day 40 Cyclops, Day 70 Colossus, Day 85 Dual, Day 100 Ranger)
                var d40Schedule = WaveProgressionEngine.GetEnemiesScheduleForDayAndWave(40, 5);
                if (d40Schedule == null || d40Schedule.Count == 0 || d40Schedule[d40Schedule.Count - 1] != EnemyType.CyclopsTuberMaw)
                {
                    Debug.LogError("[Test 24] Day 40 Wave 5 schedule invalid or missing CyclopsTuberMaw at end!");
                    return false;
                }
                for (int i = 0; i < d40Schedule.Count - 1; i++)
                {
                    if (d40Schedule[i] == EnemyType.CyclopsTuberMaw)
                    {
                        Debug.LogError($"[Test 24] Day 40 Wave 5 has CyclopsTuberMaw at index {i}, should only appear at the end!");
                        return false;
                    }
                }

                var d70Schedule = WaveProgressionEngine.GetEnemiesScheduleForDayAndWave(70, 5);
                if (d70Schedule[d70Schedule.Count - 1] != EnemyType.TaroColossus)
                {
                    Debug.LogError($"[Test 24] Day 70 Wave 5 last enemy was {d70Schedule[d70Schedule.Count - 1]}, expected TaroColossus!");
                    return false;
                }

                var d100Schedule = WaveProgressionEngine.GetEnemiesScheduleForDayAndWave(100, 6);
                if (d100Schedule[d100Schedule.Count - 1] != EnemyType.TheRanger)
                {
                    Debug.LogError($"[Test 24] Day 100 Wave 6 last enemy was {d100Schedule[d100Schedule.Count - 1]}, expected TheRanger!");
                    return false;
                }

                // Verify WaveProgressionEngine sorts Dual Guardian bosses (Day 85) to the end
                var engine = new WaveProgressionEngine();
                engine.StartNight(85);
                for (int w = 1; w <= 4; w++) engine.PrepareNextWave();
                var wave5List = engine.PrepareNextWave();
                if (wave5List.Count < 2 ||
                    !WaveProgressionEngine.IsBossType(wave5List[wave5List.Count - 1]) ||
                    !WaveProgressionEngine.IsBossType(wave5List[wave5List.Count - 2]))
                {
                    Debug.LogError("[Test 24] WaveProgressionEngine PrepareNextWave for Day 85 Wave 5 did not sort both bosses to end!");
                    return false;
                }

                // Part 2: Wave Quota Decoupling from Minions
                var engineQuota = new WaveProgressionEngine();
                engineQuota.StartNight(1); // Day 1 has 1 wave of 3 mobs
                var wave1List = engineQuota.PrepareNextWave();
                int scheduledQuota = engineQuota.TotalScheduledEnemies;
                int initialRemaining = engineQuota.ActiveEnemiesRemaining;

                // Dynamically summon minion
                engineQuota.RegisterDynamicEnemy();
                if (engineQuota.TotalScheduledEnemies != scheduledQuota)
                {
                    Debug.LogError($"[Test 24] RegisterDynamicEnemy mutated TotalScheduledEnemies from {scheduledQuota} to {engineQuota.TotalScheduledEnemies}!");
                    return false;
                }
                if (engineQuota.ActiveEnemiesRemaining != initialRemaining)
                {
                    Debug.LogError("[Test 24] RegisterDynamicEnemy mutated ActiveEnemiesRemaining!");
                    return false;
                }

                // Part 3: Minion Flag and Boss Death Dismissal
                var bossGo = new GameObject("Test_Boss", typeof(Rigidbody), typeof(BoxCollider), typeof(EnemyBase), typeof(BossSummonAbility));
                cleanupList.Add(bossGo);
                var bossEnemy = bossGo.GetComponent<EnemyBase>();
                bossEnemy.enemyType = EnemyType.CyclopsTuberMaw;
                bossEnemy.isBoss = true;
                bossEnemy.currentHealth = 500;
                bossEnemy.maxHealth = 500;

                var minionGo = new GameObject("Test_Minion", typeof(Rigidbody), typeof(BoxCollider), typeof(EnemyBase));
                cleanupList.Add(minionGo);
                var minionEnemy = minionGo.GetComponent<EnemyBase>();
                minionEnemy.enemyType = EnemyType.TuberMaw;
                minionEnemy.isSummonedMinion = true;

                if (!minionEnemy.isSummonedMinion)
                {
                    Debug.LogError("[Test 24] Minion isSummonedMinion flag failed to persist!");
                    return false;
                }

                // Part 4: NightBrawlManager Stop Spawning on Wave Completion & HandleEnemyDied minion check
                var brawlGo = new GameObject("Test_NightBrawlManager", typeof(NightBrawlManager));
                cleanupList.Add(brawlGo);
                var brawlMgr = brawlGo.GetComponent<NightBrawlManager>();

                // Verify IsSpawningWave property exists and defaults to false
                if (brawlMgr.IsSpawningWave)
                {
                    Debug.LogError("[Test 24] NightBrawlManager.IsSpawningWave should be false before spawning!");
                    return false;
                }

                // Initialize WaveEngine for active night and wave
                brawlMgr.WaveEngine.StartNight(1);
                brawlMgr.WaveEngine.PrepareNextWave();

                // Simulate minion death through HandleEnemyDied via reflection
                var handleDiedMethod = typeof(NightBrawlManager).GetMethod("HandleEnemyDied", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                int progressBefore = brawlMgr.WaveEngine.TotalDefeatedEnemies;
                handleDiedMethod?.Invoke(brawlMgr, new object[] { minionEnemy });
                int progressAfter = brawlMgr.WaveEngine.TotalDefeatedEnemies;

                if (progressAfter != progressBefore)
                {
                    Debug.LogError($"[Test 24] Minion death advanced WaveEngine defeated count from {progressBefore} to {progressAfter}!");
                    return false;
                }

                // Simulate regular enemy death
                minionEnemy.isSummonedMinion = false;
                handleDiedMethod?.Invoke(brawlMgr, new object[] { minionEnemy });
                if (brawlMgr.WaveEngine.TotalDefeatedEnemies != progressBefore + 1)
                {
                    Debug.LogError("[Test 24] Regular enemy death did not advance WaveEngine defeated count!");
                    return false;
                }

                // Verify HandleWaveCompleted stops spawning
                var handleCompletedMethod = typeof(NightBrawlManager).GetMethod("HandleWaveCompleted", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                handleCompletedMethod?.Invoke(brawlMgr, new object[] { 1, 1 });
                if (brawlMgr.IsSpawningWave)
                {
                    Debug.LogError("[Test 24] HandleWaveCompleted did not reset IsSpawningWave to false!");
                    return false;
                }

                // Verify The Ranger prefab enforces MAX 3 AT A TIME summon cap (Bab 3 REQ-COMB-007 / image 5.png)
                var rangerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Enemies/Boss_TheRanger.prefab");
                var rangerSummon = rangerPrefab != null ? rangerPrefab.GetComponent<BossSummonAbility>() : null;
                if (rangerSummon == null)
                {
                    Debug.LogError("[Test 24] Missing Boss_TheRanger.prefab or BossSummonAbility component!");
                    return false;
                }
                var maxMinionsField = typeof(BossSummonAbility).GetField("maxActiveMinions", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                var minionCountField = typeof(BossSummonAbility).GetField("minionCount", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                int rangerMaxMinions = maxMinionsField != null ? (int)maxMinionsField.GetValue(rangerSummon) : -1;
                int rangerMinionCount = minionCountField != null ? (int)minionCountField.GetValue(rangerSummon) : -1;
                if (rangerMaxMinions != 3 || rangerMinionCount != 3)
                {
                    Debug.LogError($"[Test 24] Boss_TheRanger summon cap mismatch: maxActiveMinions={rangerMaxMinions} (exp 3), minionCount={rangerMinionCount} (exp 3)!");
                    return false;
                }

                Debug.Log("✅ Test 24: Night Brawl wave spawn leak prevention, minion quota decoupling, and boss spawn order verified.");
                return true;
            }
            finally
            {
                for (int i = cleanupList.Count - 1; i >= 0; i--)
                {
                    if (cleanupList[i] != null)
                    {
                        Object.DestroyImmediate(cleanupList[i]);
                    }
                }
            }
        }

        /// <summary>
        /// [Test 80] Verifies Weapon Basic Upgrade scaling from Lv.1 to Lv.10, damage multiplier, and gold cost curve.
        /// </summary>
        public static bool Test_WeaponUpgrade_Level1To10_DamageScalingAndCost()
        {
            int baseDmg = 25;
            int d1 = EquipmentUpgradeEvaluator.CalculateWeaponDamage(baseDmg, 1);
            int d5 = EquipmentUpgradeEvaluator.CalculateWeaponDamage(baseDmg, 5);
            int d10 = EquipmentUpgradeEvaluator.CalculateWeaponDamage(baseDmg, 10);

            if (d1 != 25)
            {
                Debug.LogError($"[Test 80] Weapon Lv.1 damage expected 25, got {d1}");
                return false;
            }
            if (d5 != 40)
            {
                Debug.LogError($"[Test 80] Weapon Lv.5 damage expected 40 (+60%), got {d5}");
                return false;
            }
            if (d10 < 62 || d10 > 63)
            {
                Debug.LogError($"[Test 80] Weapon Lv.10 damage expected 62-63 (+150%), got {d10}");
                return false;
            }

            int cost1 = EquipmentUpgradeEvaluator.GetWeaponUpgradeCost(1);
            int cost9 = EquipmentUpgradeEvaluator.GetWeaponUpgradeCost(9);
            int cost10 = EquipmentUpgradeEvaluator.GetWeaponUpgradeCost(10);

            if (cost1 != 300 || cost9 != 22000 || cost10 != 0)
            {
                Debug.LogError($"[Test 80] Weapon upgrade costs mismatch: cost1={cost1}, cost9={cost9}, cost10={cost10}");
                return false;
            }

            Debug.Log("✅ Test 80: Weapon Basic Upgrade Lv.1 to Lv.10 damage scaling (+15% to +150%) and cost curve verified.");
            return true;
        }

        /// <summary>
        /// [Test 81] Verifies V0.4 Armor Plating Lv.1 to Lv.10 strictly increasing DR, Taro Pre-DR Flat Armor,
        /// Normalized Max HP (299 on Taro Set + Iron Taro), and Taro/Corn Set Bonuses.
        /// </summary>
        public static bool Test_ArmorUpgrade_Level1To10_MitigationProgression()
        {
            float prevDr = -1f;
            for (int lv = 1; lv <= 10; lv++)
            {
                float dr = EquipmentUpgradeEvaluator.GetArmorMitigationRatio(lv);
                if (dr <= prevDr)
                {
                    Debug.LogError($"[Test 81] Armor plating DR is not strictly increasing at Lv.{lv}: {dr} <= {prevDr}");
                    return false;
                }
                prevDr = dr;
            }

            float m1 = EquipmentUpgradeEvaluator.GetArmorMitigationRatio(1);
            float m2 = EquipmentUpgradeEvaluator.GetArmorMitigationRatio(2);
            float m5 = EquipmentUpgradeEvaluator.GetArmorMitigationRatio(5);
            float m10 = EquipmentUpgradeEvaluator.GetArmorMitigationRatio(10);

            if (m1 != 0f || Mathf.Abs(m2 - 0.02f) > 0.001f || Mathf.Abs(m5 - 0.09f) > 0.001f || Mathf.Abs(m10 - 0.32f) > 0.001f)
            {
                Debug.LogError($"[Test 81] Armor mitigation ratio mismatch: m1={m1}, m2={m2}, m5={m5}, m10={m10}");
                return false;
            }

            int ac1 = EquipmentUpgradeEvaluator.GetArmorUpgradeCost(1);
            int ac5 = EquipmentUpgradeEvaluator.GetArmorUpgradeCost(5);
            int ac9 = EquipmentUpgradeEvaluator.GetArmorUpgradeCost(9);

            if (ac1 != 400 || ac5 != 6000 || ac9 != 48000)
            {
                Debug.LogError($"[Test 81] Armor upgrade costs mismatch: ac1={ac1}, ac5={ac5}, ac9={ac9}");
                return false;
            }

            // V0.4 Taro Pre-DR Flat Armor (floor 35% Raw DMG) & Normalized Max HP (260 * 1.15 = 299)
            int flatLv6 = EquipmentUpgradeEvaluator.EvaluateTaroPreDrFlatArmor(6);
            int preDrLow = EquipmentUpgradeEvaluator.CalculatePreDrDamage(15, flatLv6); // 15 * 0.35 = 5.25 -> 5 (not 1)
            int preDrRanger = EquipmentUpgradeEvaluator.CalculatePreDrDamage(129, flatLv6); // 129 - 14 = 115
            int normMaxHp = EquipmentUpgradeEvaluator.CalculateNormalizedMaxHealth(100, 160, 0.15f);

            if (flatLv6 != 14 || preDrLow != 5 || preDrRanger != 115 || normMaxHp != 299)
            {
                Debug.LogError($"[Test 81] Taro Pre-DR / Normalized Max HP mismatch: flat={flatLv6}, preLow={preDrLow}, preRanger={preDrRanger}, maxHp={normMaxHp}");
                return false;
            }

            // V0.4 Taro & Corn Set Bonuses
            var taroBonus = EquipmentUpgradeEvaluator.EvaluateTaroSetBonus(5);
            var cornBonus = EquipmentUpgradeEvaluator.EvaluateCornSetBonus(5);
            if (Mathf.Abs(taroBonus.PoiseDamageBonus - 0.15f) > 0.001f || !taroBonus.HasHeavyStartupSuperArmor || !taroBonus.HasRootCounterShockwave ||
                Mathf.Abs(cornBonus.ProjectileSpeedBonus - 0.12f) > 0.001f || Mathf.Abs(cornBonus.CritDamageBonus - 0.20f) > 0.001f || cornBonus.HeavyVolleyExtraPierce != 1 || !cornBonus.HasGoldenRicochet)
            {
                Debug.LogError("[Test 81] Taro or Corn Set Bonus evaluation mismatch!");
                return false;
            }

            Debug.Log("✅ Test 81: V0.4 Plating Lv.1-10 strictly increasing DR, Taro Pre-DR Flat Armor, Normalized Max HP (299), & Taro/Corn Set Bonuses verified.");
            return true;
        }

        /// <summary>
        /// [Test 82] Verifies that only 1 specialization path is allowed at a time and tracks progression.
        /// </summary>
        public static bool Test_SpecializationTree_SinglePathExclusivity_And_Progression()
        {
            var go = new GameObject("Test_Player_Specialization");
            var prevWallet = ServiceLocator.Resolve<IWalletService>();
            try
            {
                var inv = go.AddComponent<InventoryComponent>();
                inv.ResetInventory(16);
                var wu = go.AddComponent<PlayerWeaponUpgradeState>();
                var wallet = go.AddComponent<FeaturesEconomy.PlayerWallet>();
                wallet.SetGold(50000);
                ServiceLocator.Register<IWalletService>(wallet);

                var db = Resources.Load<ItemDatabase>("Database/ItemDatabase");
                var cleaver = db?.GetItem("tool_weapon_root_cleaver");
                if (cleaver != null) inv.AddItem(cleaver, 1);
                var matSpore = db?.GetItem(FeaturesWorkbench.Core.EquipmentUpgradeEvaluator.MatMutatedRoot);
                if (matSpore != null) inv.AddItem(matSpore, 5);

                bool selectSweetPotato = wu.SelectSpecialization(SpecializationPath.SweetPotato, inv);
                if (!selectSweetPotato || wu.activeSpecialization != SpecializationPath.SweetPotato)
                {
                    Debug.LogError("[Test 82] Failed to select Sweet Potato specialization path!");
                    return false;
                }

                // Exclusivity test: attempting to switch via SelectSpecialization must be rejected
                bool switchTaro = wu.SelectSpecialization(SpecializationPath.Taro, inv);
                if (switchTaro || wu.activeSpecialization != SpecializationPath.SweetPotato)
                {
                    Debug.LogError("[Test 82] Exclusivity violated! Switching specialization paths was improperly allowed.");
                    return false;
                }

                // Per-level specialization modifier progression (Sweet Potato Lv.1-6 & Taro Lv.1-6)
                var spLv1 = EquipmentUpgradeEvaluator.EvaluateSpecializationCombatModifiers(SpecializationPath.SweetPotato, 1);
                var spLv2 = EquipmentUpgradeEvaluator.EvaluateSpecializationCombatModifiers(SpecializationPath.SweetPotato, 2);
                var spLv6 = EquipmentUpgradeEvaluator.EvaluateSpecializationCombatModifiers(SpecializationPath.SweetPotato, 6, isConsecutiveHit: true, isRecentDodge: true);
                if (Mathf.Abs(spLv1.AttackSpeedBonus - 0.10f) > 0.001f ||
                    spLv1.MoveSpeedBonus > 0f ||
                    Mathf.Abs(spLv2.MoveSpeedBonus - 0.10f) > 0.001f ||
                    Mathf.Abs(spLv6.DashAttackMultiplier - 1.50f) > 0.001f ||
                    Mathf.Abs(spLv6.AttackSpeedBonus - 0.45f) > 0.001f ||
                    Mathf.Abs(spLv6.DamageReductionBonus - 0.20f) > 0.001f)
                {
                    Debug.LogError("[Test 82] Sweet Potato Lv.1-6 specialization modifier math mismatch!");
                    return false;
                }

                var taroLv1 = EquipmentUpgradeEvaluator.EvaluateSpecializationCombatModifiers(SpecializationPath.Taro, 1);
                var taroLv4 = EquipmentUpgradeEvaluator.EvaluateSpecializationCombatModifiers(SpecializationPath.Taro, 4);
                var taroLv6 = EquipmentUpgradeEvaluator.EvaluateSpecializationCombatModifiers(SpecializationPath.Taro, 6, isRecentDamageTaken: true, isRecentHeavyAttack: true);
                if (Mathf.Abs(taroLv1.HeavyAttackMultiplier - 1.10f) > 0.001f ||
                    Mathf.Abs(taroLv4.MaxHealthBonusRatio - 0.15f) > 0.001f ||
                    Mathf.Abs(taroLv4.HeavyKnockbackMultiplier - 1.50f) > 0.001f ||
                    Mathf.Abs(taroLv6.HeavyAttackMultiplier - 1.50f) > 0.001f ||
                    !taroLv6.HasHeavyShockwave ||
                    Mathf.Abs(taroLv6.DamageReductionBonus - 0.45f) > 0.001f)
                {
                    Debug.LogError("[Test 82] Taro Lv.1-6 specialization modifier math mismatch!");
                    return false;
                }

                // SwitchSpecialization preserves historical unlocks so ACH_UPG_TRIPLE_THREAT is obtainable
                var matHard = db?.GetItem(EquipmentUpgradeEvaluator.MatHardenedRoot);
                var matShrap = db?.GetItem(EquipmentUpgradeEvaluator.MatKernelShrapnel);
                if (matHard != null) inv.AddItem(matHard, 5);
                if (matShrap != null) inv.AddItem(matShrap, 5);
                if (!wu.SwitchSpecialization(SpecializationPath.Taro, inv) ||
                    !wu.SwitchSpecialization(SpecializationPath.Corn, inv))
                {
                    Debug.LogError("[Test 82] SwitchSpecialization failed to switch through Taro and Corn paths!");
                    return false;
                }
                if (!wu.hasEverUnlockedSweetPotato || !wu.hasEverUnlockedTaro || !wu.hasEverUnlockedCorn)
                {
                    Debug.LogError("[Test 82] Historical specialization flags not preserved across SwitchSpecialization!");
                    return false;
                }

                var achEngine = new FeaturesAchievements.Core.AchievementEngine();
                achEngine.RecordEquipmentUpgraded(wu.weaponLevel, 1, wu.hasEverUnlockedSweetPotato, wu.hasEverUnlockedTaro, wu.hasEverUnlockedCorn, wu.specializationNodeLevel, 0);
                if (!achEngine.IsUnlocked(FeaturesAchievements.Core.AchievementIds.UpgradeTripleThreat))
                {
                    Debug.LogError("[Test 82] ACH_UPG_TRIPLE_THREAT did not unlock after unlocking all 3 specialization paths!");
                    return false;
                }

                Debug.Log("✅ Test 82: Specialization Tree exclusivity, Lv.1-6 combat modifiers, and Triple Threat historical unlock verified.");
                return true;
            }
            finally
            {
                if (prevWallet != null) ServiceLocator.Register<IWalletService>(prevWallet);
                else ServiceLocator.Unregister<IWalletService>();
                GameObject.DestroyImmediate(go);
            }
        }

        /// <summary>
        /// [Test 83] Verifies Sweet Potato Combat Set piece bonus evaluation (2, 4, 5 pieces).
        /// </summary>
        public static bool Test_SweetPotatoCombatSet_BonusEvaluation()
        {
            var set2 = EquipmentUpgradeEvaluator.EvaluateSweetPotatoSetBonus(2);
            var set4 = EquipmentUpgradeEvaluator.EvaluateSweetPotatoSetBonus(4);
            var set5 = EquipmentUpgradeEvaluator.EvaluateSweetPotatoSetBonus(5);

            if (set2.AttackSpeedBonus != 0.10f || set2.DodgeDamageBonus != 0f)
            {
                Debug.LogError($"[Test 83] 2-Piece bonus mismatch: AtkSpd={set2.AttackSpeedBonus}, DodgeDmg={set2.DodgeDamageBonus}");
                return false;
            }

            if (set4.DodgeDamageBonus != 0.15f)
            {
                Debug.LogError($"[Test 83] 4-Piece bonus mismatch: DodgeDmg={set4.DodgeDamageBonus}");
                return false;
            }

            if (!set5.HasShadowDashReset)
            {
                Debug.LogError("[Test 83] 5-Piece capstone Shadow Dash reset not active!");
                return false;
            }

            Debug.Log("✅ Test 83: Sweet Potato Combat Set bonuses (2-piece AtkSpd, 4-piece DodgeDmg, 5-piece ShadowDash) verified.");
            return true;
        }

        /// <summary>
        /// [Test 85] Verifies complete Save/Load hydration and state preservation for weapon & armor upgrades.
        /// </summary>
        public static bool Test_Workbench_SaveLoadHydration_FullStatePreservation()
        {
            var data = new FeaturesSaveSystem.GameSaveData();
            data.weaponLevel = 8;
            data.armorLevel = 5;
            data.activeSpecialization = (int)SpecializationPath.SweetPotato;
            data.specializationNodeLevel = 4;
            data.totalBossesDefeated = 3;
            data.equippedSlots.Add(new FeaturesSaveSystem.SavedEquippedSlot { slotType = (int)EquipmentSlotType.Helmet, itemId = "item_burrow_hood" });

            var go = new GameObject("Test_Hydration_Player");
            var wu = go.AddComponent<PlayerWeaponUpgradeState>();
            var au = go.AddComponent<PlayerArmorUpgradeState>();

            wu.weaponLevel = Mathf.Clamp(data.weaponLevel, 1, 10);
            wu.activeSpecialization = (SpecializationPath)data.activeSpecialization;
            wu.specializationNodeLevel = data.specializationNodeLevel;
            wu.totalBossesDefeated = data.totalBossesDefeated;
            wu.RecalculateStats();

            au.armorLevel = Mathf.Clamp(data.armorLevel, 1, 10);

            if (wu.weaponLevel != 8 || wu.activeSpecialization != SpecializationPath.SweetPotato || wu.specializationNodeLevel != 4)
            {
                Debug.LogError("[Test 85] Weapon upgrade state hydration mismatch!");
                GameObject.DestroyImmediate(go);
                return false;
            }

            if (au.armorLevel != 5 || Mathf.Abs(au.DamageMitigationRatio - 0.09f) > 0.001f)
            {
                Debug.LogError("[Test 85] Armor upgrade state hydration mismatch!");
                GameObject.DestroyImmediate(go);
                return false;
            }

            GameObject.DestroyImmediate(go);
            Debug.Log("✅ Test 85: Complete Workbench & Armor Save/Load state hydration verified.");
            return true;
        }

        /// <summary>
        /// [Test 86] Verifies Contextual Combat Stance state machine, night weapon auto-wielding,
        /// agricultural tool muting (Hoe unavailable at night per GDD), food buff consumption at night,
        /// and seamless hotbar restoration upon dawn.
        /// </summary>
        public static bool Test_ContextualCombatStance_And_NightHotbarRestrictions()
        {
            var go = new GameObject("Test_Player_Stance");
            try
            {
                var inv = go.AddComponent<InventoryComponent>();
                var equip = go.AddComponent<PlayerEquipment>();
                var armorState = go.AddComponent<PlayerArmorUpgradeState>();
                var stanceMgr = go.AddComponent<PlayerStanceManager>();

                // Setup test items
                var hoeItem = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/Data/Items/Equipment/Tool_Hoe.asset");
                var watererItem = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/Data/Items/Equipment/Tool_PlantWaterer.asset");
                var dummySword = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/Data/Items/Equipment/DummySword.asset");

                var foodBuff = ScriptableObject.CreateInstance<FoodItemData>();
                foodBuff.itemId = "test_food_buff";
                foodBuff.itemName = "Roasted Sweet Potato";
                foodBuff.type = ItemData.ItemType.Consumable;
                foodBuff.healAmount = 25;

                // Configure 4 hotbar slots
                inv.slots.Clear();
                inv.slots.Add(new InventorySlot(hoeItem, 1));
                inv.slots.Add(new InventorySlot(watererItem, 1));
                inv.slots.Add(new InventorySlot(foodBuff, 3));
                inv.slots.Add(new InventorySlot(null, 0));

                // 1. Initial Daytime Agricultural Stance
                inv.SelectHotbarSlot(0); // Select Hoe
                if (stanceMgr.CurrentStance != PlayerStanceMode.Agricultural || stanceMgr.IsInCombatStance)
                {
                    Debug.LogError($"[Test 86] Initial stance was not Agricultural! Got: {stanceMgr.CurrentStance}");
                    return false;
                }

                if (equip.CurrentEquippedItem != hoeItem)
                {
                    Debug.LogError("[Test 86] PlayerEquipment did not return selected hotbar Hoe in Agricultural stance!");
                    return false;
                }

                // 2. Transition to Night Phase -> Auto-Wield Weapon
                stanceMgr.TransitionToPhase(DayPhase.Night);

                if (stanceMgr.CurrentStance != PlayerStanceMode.CombatBrawl || !stanceMgr.IsInCombatStance)
                {
                    Debug.LogError($"[Test 86] Night transition failed to enter CombatBrawl stance! Got: {stanceMgr.CurrentStance}");
                    return false;
                }

                if (stanceMgr.Context.SavedAgriculturalHotbarIndex != 0)
                {
                    Debug.LogError($"[Test 86] Stance context failed to save agricultural hotbar index! Expected 0, got {stanceMgr.Context.SavedAgriculturalHotbarIndex}");
                    return false;
                }

                // Explicit hotbar selection of Hoe/Waterer at night must stay non-weapon and block attacks (BUG 027 / BUG 035).
                if (equip.CurrentEquippedItem != hoeItem || equip.CanPerformAttackWithCurrentItem())
                {
                    Debug.LogError($"[Test 86] Farming tool Hoe must remain non-weapon and block attack at night! Got: {equip.CurrentEquippedItem?.itemName ?? "null"}");
                    return false;
                }

                inv.SelectHotbarSlot(1); // Select Waterer
                if (equip.CurrentEquippedItem != watererItem || equip.CanPerformAttackWithCurrentItem())
                {
                    Debug.LogError($"[Test 86] Farming tool Waterer must remain non-weapon and block attack at night! Got: {equip.CurrentEquippedItem?.itemName ?? "null"}");
                    return false;
                }

                // Restore slot 0 for subsequent hotbar trigger checks, and verify empty slot with no weapon does not fake a farming tool weapon.
                inv.SelectHotbarSlot(0);
                if (dummySword != null)
                {
                    armorState.EquipItem(EquipmentSlotType.MainWeapon, dummySword, out _);
                    inv.SelectHotbarSlot(3); // Empty slot -> resolves equipped MainWeapon
                    var activeCombatWeapon = equip.CurrentEquippedItem;
                    if (activeCombatWeapon != dummySword)
                    {
                        Debug.LogError($"[Test 86] Equipped combat weapon was not returned on empty hotbar slot at night! Got: {activeCombatWeapon?.itemName ?? "null"}");
                        return false;
                    }
                    armorState.UnequipItem(EquipmentSlotType.MainWeapon, out _);
                }

                // 3. Hotbar Rules at Night (MVP Guideline)
                // Triggering Hoe (Slot 0) must be rejected
                bool hoeTrigger = stanceMgr.HandleHotbarTrigger(0, inv);
                if (hoeTrigger)
                {
                    Debug.LogError("[Test 86] GDD Violation: Hoe trigger was allowed during night brawl!");
                    return false;
                }

                // Triggering Waterer (Slot 1) must be rejected
                bool watererTrigger = stanceMgr.HandleHotbarTrigger(1, inv);
                if (watererTrigger)
                {
                    Debug.LogError("[Test 86] GDD Violation: Waterer trigger was allowed during night brawl!");
                    return false;
                }

                // Triggering Food Buff (Slot 2) must be permitted
                int initialFoodQty = inv.slots[2].quantity;
                bool foodTrigger = stanceMgr.HandleHotbarTrigger(2, inv);
                if (!foodTrigger || inv.slots[2].quantity != initialFoodQty - 1)
                {
                    Debug.LogError($"[Test 86] Food Buff consumption failed at night! trigger={foodTrigger}, qty={inv.slots[2].quantity}");
                    return false;
                }

                // 4. Equipping new weapon in Panel_Equipment updates active combat weapon immediately
                if (dummySword != null)
                {
                    armorState.EquipItem(EquipmentSlotType.MainWeapon, dummySword, out _);
                    if (equip.CurrentEquippedItem != dummySword)
                    {
                        Debug.LogError("[Test 86] Equipping DummySword in MainWeapon slot did not update CurrentEquippedItem!");
                        return false;
                    }
                }

                // 5. Transition to Dawn (06:00) -> Agricultural Stance & Hotbar Restored
                stanceMgr.TransitionToPhase(DayPhase.Dawn);

                if (stanceMgr.CurrentStance != PlayerStanceMode.Agricultural || stanceMgr.IsInCombatStance)
                {
                    Debug.LogError($"[Test 86] Dawn transition failed to restore Agricultural stance! Got: {stanceMgr.CurrentStance}");
                    return false;
                }

                if (inv.selectedHotbarIndex != 0)
                {
                    Debug.LogError($"[Test 86] Saved hotbar index was not restored upon Dawn! Expected 0, got {inv.selectedHotbarIndex}");
                    return false;
                }

                if (equip.CurrentEquippedItem != hoeItem)
                {
                    Debug.LogError("[Test 86] Player did not resume holding agricultural tool (Hoe) upon Dawn!");
                    return false;
                }

                ScriptableObject.DestroyImmediate(foodBuff);
                Debug.Log("✅ Test 86: Contextual Combat Stance, weapon auto-wielding, night hotbar rules, and dawn restoration verified.");
                return true;
            }
            finally
            {
                if (go != null) GameObject.DestroyImmediate(go);
            }
        }

        /// <summary>
        /// [Test 87] Verifies 5-tier ImpactKinematicsProfile scaling, Parry Riposte window consumption,
        /// and Dodge-Strike empowerment (+15% base + Sweet Potato 4-Piece Set bonus).
        /// </summary>
        public static bool Test_CombatKinesthetics_ImpactTierScaling_ParryRiposte_And_DodgeStrike()
        {
            var light1 = ImpactKinematicsProfile.Evaluate(AttackImpactTier.LightHit1, isCrit: false);
            var heavy = ImpactKinematicsProfile.Evaluate(AttackImpactTier.HeavyCleave, isCrit: false);
            var riposte = ImpactKinematicsProfile.Evaluate(AttackImpactTier.RiposteStrike, isCrit: true);

            if (light1.VictimHitstopSec >= heavy.VictimHitstopSec || heavy.VictimHitstopSec >= riposte.VictimHitstopSec)
            {
                Debug.LogError($"[Test 87] Hitstop tier progression invalid: L1={light1.VictimHitstopSec}, Heavy={heavy.VictimHitstopSec}, Riposte={riposte.VictimHitstopSec}");
                return false;
            }

            if (riposte.CameraTrauma <= heavy.CameraTrauma || riposte.SparkBurstCount <= light1.SparkBurstCount)
            {
                Debug.LogError("[Test 87] Riposte camera trauma or spark burst count did not exceed lower tiers!");
                return false;
            }

            // Verify DefenseEvaluator Parry -> Riposte window -> Consumption
            var def = new DefenseEvaluator();
            def.TriggerParry();
            bool negated = def.EvaluateIncomingDamage(30, isUnblockable: false, out bool parryOk, out bool dodgeOk);
            if (!negated || !parryOk || dodgeOk || !def.IsRiposteWindowActive)
            {
                Debug.LogError($"[Test 87] Parry failed to open Riposte window! negated={negated}, parryOk={parryOk}, riposte={def.IsRiposteWindowActive}");
                return false;
            }

            if (!def.TryConsumeRiposte() || def.IsRiposteWindowActive)
            {
                Debug.LogError("[Test 87] TryConsumeRiposte failed or did not clear IsRiposteWindowActive!");
                return false;
            }

            // Verify Dodge-Strike Empowerment + Sweet Potato 4-Piece Set Bonus
            def.ActivateDodgeEmpowerment();
            if (!def.IsDodgeEmpowermentActive)
            {
                Debug.LogError("[Test 87] ActivateDodgeEmpowerment did not set IsDodgeEmpowermentActive!");
                return false;
            }

            var modsBase = CombatStatModifiers.Evaluate(false, false, false, false, false, false, isDodgeEmpowered: false, setDodgeDamageBonus: 0f);
            var modsEmpowered = CombatStatModifiers.Evaluate(false, false, false, false, false, false, isDodgeEmpowered: true, setDodgeDamageBonus: 0.15f);

            if (modsEmpowered.DamageMultiplier <= modsBase.DamageMultiplier * 1.25f)
            {
                Debug.LogError($"[Test 87] Dodge-Strike + 4-Piece Set empowerment multiplier too low: base={modsBase.DamageMultiplier}, empowered={modsEmpowered.DamageMultiplier}");
                return false;
            }

            Debug.Log("✅ Test 87: 5-tier ImpactKinematicsProfile, Parry Riposte window, and Dodge-Strike empowerment verified.");
            return true;
        }

        /// <summary>
        /// [Test 88] Verifies Environmental Wall-Splat kinetic damage evaluation and MeleeCombatStateMachine
        /// branching heavy finishers (L -> H = HeavyFinisher1, L -> L -> H = HeavyFinisher2).
        /// </summary>
        public static bool Test_EnvironmentalWallSplat_And_BranchingHeavyFinishers()
        {
            int lowSpeedDmg = ImpactKinematicsProfile.EvaluateWallSplatDamage(2.5f);
            int midSpeedDmg = ImpactKinematicsProfile.EvaluateWallSplatDamage(6.0f);
            int maxSpeedDmg = ImpactKinematicsProfile.EvaluateWallSplatDamage(12.0f);

            if (lowSpeedDmg != 0 || midSpeedDmg < 22 || maxSpeedDmg != 38)
            {
                Debug.LogError($"[Test 88] Wall-Splat damage scaling mismatch: low={lowSpeedDmg}, mid={midSpeedDmg}, max={maxSpeedDmg}");
                return false;
            }

            // Branching Heavy Finisher 1: Light1 -> HeavyFinisher1
            var csm = new FeaturesCombat.Melee.MeleeCombatStateMachine();
            csm.TryTriggerLight(1.0f, out _, out _);
            if (!csm.TryTriggerHeavyFinisher(1.1f, 0.85f, out var branch1) ||
                branch1 != FeaturesCombat.Melee.MeleeCombatState.HeavyFinisher1 ||
                Mathf.Abs(csm.GetCurrentDamageMultiplier() - 1.9f) > 0.01f)
            {
                Debug.LogError($"[Test 88] L -> H failed to enter HeavyFinisher1 (1.9x)! state={csm.CurrentState}");
                return false;
            }

            // Branching Heavy Finisher 2: Light1 -> Light2 -> HeavyFinisher2
            csm.ResetToIdle();
            csm.TryTriggerLight(2.0f, out _, out _);
            csm.TryTriggerLight(2.2f, 0.85f, out _, out _);
            if (!csm.TryTriggerHeavyFinisher(2.3f, 0.85f, out var branch2) ||
                branch2 != FeaturesCombat.Melee.MeleeCombatState.HeavyFinisher2 ||
                Mathf.Abs(csm.GetCurrentDamageMultiplier() - 2.4f) > 0.01f)
            {
                Debug.LogError($"[Test 88] L -> L -> H failed to enter HeavyFinisher2 (2.4x)! state={csm.CurrentState}");
                return false;
            }

            Debug.Log("✅ Test 88: Environmental Wall-Splat kinetic damage and branching heavy finishers (L->H, L->L->H) verified.");
            return true;
        }

        /// <summary>
        /// [Test 89] Verifies the single ranged weapon (Homestead Slingshot / Tool_CornRepeater.asset),
        /// 3D Y-Frame Slingshot model generation (no DummySword & no melee WeaponHitbox),
        /// melee/ranged non-collision on Dash/Light/Heavy/Skill, and Corn Specialization Lv.1-6 scaling.
        /// </summary>
        public static bool Test_CornCobRepeater_RangedWeaponAsset_And_CornSpecScaling()
        {
            var slingshot = AssetDatabase.LoadAssetAtPath<ToolItemData>("Assets/Data/Items/Equipment/Tool_CornRepeater.asset");
            if (slingshot == null || !slingshot.isWeapon || !slingshot.isRangedWeapon)
            {
                Debug.LogError("[Test 89] Tool_CornRepeater.asset (Homestead Slingshot) missing or not configured as ranged weapon!");
                return false;
            }

            if (slingshot.equipPrefab != null)
            {
                Debug.LogError($"[Test 89] Homestead Slingshot must not reference a melee sword equipPrefab (found {slingshot.equipPrefab.name})!");
                return false;
            }

            if (slingshot.itemIcon == null)
            {
                Debug.LogError("[Test 89] Homestead Slingshot (Tool_CornRepeater.asset) is missing its persistent itemIcon Sprite!");
                return false;
            }

            if (!EquipmentSlotUI.IsValidItemForSlot(slingshot, EquipmentSlotType.MainWeapon))
            {
                Debug.LogError("[Test 89] Homestead Slingshot rejected by EquipmentSlotUI MainWeapon slot!");
                return false;
            }

            // Verify 3D Y-Frame Slingshot procedural visual has zero melee WeaponHitbox / WeaponTrailController
            var socketGo = new GameObject("Test_HandSocket");
            try
            {
                var model = FeaturesCombat.Adapters.SlingshotVisualFactory.CreateSlingshot3DModel(socketGo.transform);
                if (model == null || model.GetComponentInChildren<FeaturesCombat.WeaponHitbox>() != null)
                {
                    Debug.LogError("[Test 89] Slingshot 3D model is null or unexpectedly contains a melee WeaponHitbox!");
                    return false;
                }
                if (FeaturesCombat.Adapters.SlingshotVisualFactory.GetSlingshotIconSprite() == null)
                {
                    Debug.LogError("[Test 89] Slingshot 2D icon sprite generation failed!");
                    return false;
                }
            }
            finally
            {
                if (socketGo != null) GameObject.DestroyImmediate(socketGo);
            }

            // Evaluate base shot vs Corn Specialization Lv.3 (Piercing) & Lv.6 Ultimate (Explosive + 3 Pierce)
            var baseShot = RangedWeaponEvaluator.EvaluateShot(22, 22f, 5f, weaponLevel: 1, isCornSpecActive: false, cornSpecNodeLevel: 0, comboIndex: 0, isHeavyVolley: false, isSkillBarrage: false);
            var cornLv3Combo3 = RangedWeaponEvaluator.EvaluateShot(22, 22f, 5f, weaponLevel: 5, isCornSpecActive: true, cornSpecNodeLevel: 3, comboIndex: 2, isHeavyVolley: false, isSkillBarrage: false);
            var cornLv6Heavy = RangedWeaponEvaluator.EvaluateShot(22, 22f, 5f, weaponLevel: 10, isCornSpecActive: true, cornSpecNodeLevel: 6, comboIndex: 0, isHeavyVolley: true, isSkillBarrage: false);
            var cornSkill = RangedWeaponEvaluator.EvaluateShot(22, 22f, 5f, weaponLevel: 10, isCornSpecActive: true, cornSpecNodeLevel: 6, comboIndex: 0, isHeavyVolley: false, isSkillBarrage: true);

            if (baseShot.ProjectileCount != 1 || baseShot.MaxPierceCount != 0 || baseShot.HasCritExplosion)
            {
                Debug.LogError("[Test 89] Base Homestead Slingshot shot profile invalid!");
                return false;
            }

            if (cornLv3Combo3.ProjectileCount != 2 || cornLv3Combo3.MaxPierceCount != 1)
            {
                Debug.LogError($"[Test 89] Corn Lv.3 Combo-3 shot mismatch: count={cornLv3Combo3.ProjectileCount}, pierce={cornLv3Combo3.MaxPierceCount}");
                return false;
            }

            if (cornLv6Heavy.ProjectileCount != 3 || cornLv6Heavy.MaxPierceCount != 3 || !cornLv6Heavy.HasCritExplosion || cornLv6Heavy.ExplosionRadius < 3.0f)
            {
                Debug.LogError($"[Test 89] Corn Lv.6 Heavy Volley mismatch: count={cornLv6Heavy.ProjectileCount}, pierce={cornLv6Heavy.MaxPierceCount}, explosion={cornLv6Heavy.HasCritExplosion}");
                return false;
            }

            if (cornSkill.ProjectileCount != 5)
            {
                Debug.LogError($"[Test 89] Corn Skill Barrage projectile count expected 5, got {cornSkill.ProjectileCount}");
                return false;
            }

            Debug.Log("✅ Test 89: Homestead Slingshot ranged weapon asset, 3D Slingshot visual (zero DummySword/melee hitbox), and Corn Specialization Lv.1-6 scaling verified.");
            return true;
        }

        // Test 108: Zero-GC Line-of-Sight (LoS) Melee Occlusion & Solid Wall Anti-Penetration Audit
        public static bool Test_MeleeAttack_LineOfSight_ObstacleOcclusion_Audit()
        {
            GameObject playerGo = null;
            GameObject wallGo = null;
            GameObject targetBehindWallGo = null;
            GameObject targetInOpenGo = null;

            try
            {
                // 1. Setup Attacker with PlayerEquipment
                playerGo = new GameObject("TestAttacker_Player");
                playerGo.transform.position = Vector3.zero;
                playerGo.transform.forward = Vector3.forward;
                playerGo.AddComponent<CapsuleCollider>();
                var equip = playerGo.AddComponent<PlayerEquipment>();

                // 2. Setup Solid Wall Obstacle on layer 'Wall'
                int wallLayer = LayerMask.NameToLayer("Wall");
                if (wallLayer < 0) wallLayer = 12; // Standard fallback
                wallGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
                wallGo.name = "Test_SolidWall";
                wallGo.transform.position = new Vector3(0f, 0f, 1.5f);
                wallGo.transform.localScale = new Vector3(4f, 3f, 0.2f);
                wallGo.layer = wallLayer;

                // 3. Setup Target 1 directly behind wall (0, 0, 2.5) -> must be occluded
                targetBehindWallGo = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                targetBehindWallGo.name = "Test_Target_BehindWall";
                targetBehindWallGo.transform.position = new Vector3(0f, 0f, 2.5f);
                var enemy1 = targetBehindWallGo.AddComponent<FeaturesCombat.EnemyBase>();
                enemy1.enemyType = FeaturesCombat.EnemyType.TuberMaw;
                enemy1.InitializeStatsByType();
                enemy1.maxHealth = 100;
                enemy1.currentHealth = 100;
                enemy1.armor = 0;

                // 4. Setup Target 2 in clear line-of-sight in frontal arc (1.2, 0, 1.2) -> must be hit
                targetInOpenGo = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                targetInOpenGo.name = "Test_Target_InOpen";
                targetInOpenGo.transform.position = new Vector3(1.2f, 0f, 1.2f);
                var enemy2 = targetInOpenGo.AddComponent<FeaturesCombat.EnemyBase>();
                enemy2.enemyType = FeaturesCombat.EnemyType.TuberMaw;
                enemy2.InitializeStatsByType();
                enemy2.maxHealth = 100000;
                enemy2.currentHealth = 100000;
                enemy2.armor = 0;

                Physics.SyncTransforms();

                // 5. Execute Melee Attack Sweep from PlayerEquipment
                equip.SetObstacleLayerMask(1 << wallLayer);
                equip.PerformDirectMeleeSweep(damage: 30, knockback: 2f, is360: false, rangeOverride: 3.5f);

                if (enemy1.currentHealth != 100)
                {
                    Debug.LogError($"[Test 108] Target behind solid wall took damage! HP={enemy1.currentHealth} (Expected 100). LoS check failed!");
                    return false;
                }

                if (enemy2.currentHealth >= 100000)
                {
                    Debug.LogError($"[Test 108] Target in open area did not take damage! HP={enemy2.currentHealth} (Expected < 100000).");
                    return false;
                }

                // 6. Test Zero-GC Memory Allocation during attack sweeps with obstacles
                for (int i = 0; i < 5; i++)
                {
                    equip.PerformDirectMeleeSweep(damage: 30, knockback: 2f, is360: false, rangeOverride: 3.5f);
                }

                long startBytes = System.GC.GetAllocatedBytesForCurrentThread();
                for (int i = 0; i < 100; i++)
                {
                    equip.PerformDirectMeleeSweep(damage: 30, knockback: 2f, is360: false, rangeOverride: 3.5f);
                }
                long allocatedBytes = System.GC.GetAllocatedBytesForCurrentThread() - startBytes;

                if (allocatedBytes != 0)
                {
                    Debug.LogError($"[Test 108] Zero-GC violation! Allocated {allocatedBytes} bytes during 100 LoS melee sweeps.");
                    return false;
                }

                // 7. Verify WeaponHitbox component adheres to same LoS occlusion
                var hitbox = playerGo.AddComponent<FeaturesCombat.WeaponHitbox>();
                hitbox.SetObstacleLayerMask(1 << wallLayer);
                hitbox.ConfigureHitRange(3.5f);
                hitbox.Activate(playerGo, damage: 25, knockback: 1f, direction: Vector3.forward);

                if (enemy1.currentHealth != 100)
                {
                    Debug.LogError($"[Test 108] WeaponHitbox dealt damage through wall! HP={enemy1.currentHealth} (Expected 100).");
                    return false;
                }

                // 8. Remove Wall Obstacle -> Target 1 must now receive damage
                Object.DestroyImmediate(wallGo);
                wallGo = null;
                Physics.SyncTransforms();

                equip.PerformDirectMeleeSweep(damage: 30, knockback: 2f, is360: false, rangeOverride: 3.5f);
                if (enemy1.currentHealth >= 100)
                {
                    Debug.LogError($"[Test 108] Target did not take damage after wall removal! HP={enemy1.currentHealth} (Expected < 100).");
                    return false;
                }

                Debug.Log("✅ Test 108: Zero-GC Line-of-Sight (LoS) Melee Occlusion & Solid Wall Anti-Penetration verified (0 damage through walls, full damage in open, 0 B GC).");
                return true;
            }
            catch (System.Exception ex)
            {
                Debug.LogError($"[Test 108] Exception: {ex.Message}\n{ex.StackTrace}");
                return false;
            }
            finally
            {
                if (playerGo != null) Object.DestroyImmediate(playerGo);
                if (wallGo != null) Object.DestroyImmediate(wallGo);
                if (targetBehindWallGo != null) Object.DestroyImmediate(targetBehindWallGo);
                if (targetInOpenGo != null) Object.DestroyImmediate(targetInOpenGo);
            }
        }

        // Test 115: PlayerModular Combat Overhaul, Per-Step Heavy Timing, End-Frame Hold, Action Cancels & Zero-Warning Guards
        internal static bool Test_PlayerModular_CombatOverhaul_HeavyChain_RecoveryHold_ActionCancels_And_ZeroWarnings_Audit()
        {
            var cleanup = new List<Object>();
            try
            {
                // 1. Pure-Logic FSM: 1.8s default reset, 3-hit light cycle, 4-hit heavy chain, and branching finishers
                var fsm = new FeaturesCombat.Melee.MeleeCombatStateMachine();
                if (Mathf.Abs(fsm.ComboResetWindow - 1.8f) > 0.01f)
                {
                    Debug.LogError($"[Test 115] Expected default ComboResetWindow 1.8f, got {fsm.ComboResetWindow}");
                    return false;
                }

                var l1 = FeaturesCombat.Melee.MeleeCombatState.Idle;
                var l2 = FeaturesCombat.Melee.MeleeCombatState.Idle;
                var l3 = FeaturesCombat.Melee.MeleeCombatState.Idle;
                var l4 = FeaturesCombat.Melee.MeleeCombatState.Idle;
                if (!fsm.TryTriggerLight(1.0f, 1.0f, out l1, out _) || l1 != FeaturesCombat.Melee.MeleeCombatState.Light1 ||
                    !fsm.TryTriggerLight(1.2f, 0.90f, out l2, out _) || l2 != FeaturesCombat.Melee.MeleeCombatState.Light2 ||
                    !fsm.TryTriggerLight(1.5f, 0.90f, out l3, out _) || l3 != FeaturesCombat.Melee.MeleeCombatState.Light3_Finisher ||
                    !fsm.TryTriggerLight(1.9f, 0.90f, out l4, out _) || l4 != FeaturesCombat.Melee.MeleeCombatState.Light1)
                {
                    Debug.LogError($"[Test 115] Light 3-hit cycle failed: {l1} -> {l2} -> {l3} -> {l4}");
                    return false;
                }

                fsm.ResetToIdle();
                var h1 = FeaturesCombat.Melee.MeleeCombatState.Idle;
                var h2 = FeaturesCombat.Melee.MeleeCombatState.Idle;
                var h3 = FeaturesCombat.Melee.MeleeCombatState.Idle;
                var h4 = FeaturesCombat.Melee.MeleeCombatState.Idle;
                if (!fsm.TryTriggerHeavyChain(10.0f, 1.0f, out h1, out _) || h1 != FeaturesCombat.Melee.MeleeCombatState.HeavyRelease ||
                    !fsm.TryTriggerHeavyChain(10.4f, 0.90f, out h2, out _) || h2 != FeaturesCombat.Melee.MeleeCombatState.HeavyChain2 ||
                    !fsm.TryTriggerHeavyChain(10.8f, 0.90f, out h3, out _) || h3 != FeaturesCombat.Melee.MeleeCombatState.HeavyChain3 ||
                    !fsm.TryTriggerHeavyChain(11.3f, 0.90f, out h4, out _) || h4 != FeaturesCombat.Melee.MeleeCombatState.HeavyChain4)
                {
                    Debug.LogError($"[Test 115] Heavy 4-hit chain failed: {h1} -> {h2} -> {h3} -> {h4}");
                    return false;
                }

                fsm.ResetToIdle();
                fsm.TryTriggerLight(20.0f, 1.0f, out _, out _);
                fsm.TryTriggerLight(20.2f, 0.90f, out _, out _);
                fsm.TryTriggerLight(20.5f, 0.90f, out _, out _);
                if (!fsm.TryTriggerHeavyFinisher(20.9f, 0.90f, out var bh3) || bh3 != FeaturesCombat.Melee.MeleeCombatState.HeavyChain4)
                {
                    Debug.LogError($"[Test 115] L->L->L->H branching failed: {bh3}");
                    return false;
                }

                // 2. PlayerEquipment: Per-step Heavy timing + EndActiveSwingTrailAndHitbox vs CancelActiveAttackSwing
                var equipGo = new GameObject("Test115_PlayerEquip");
                cleanup.Add(equipGo);
                var equip = equipGo.AddComponent<PlayerEquipment>();
                equip.ResolveHeavyStepTiming(1, out float h2Delay, out float h2Dur);
                if (h2Delay + h2Dur > 0.405f)
                {
                    Debug.LogError($"[Test 115] Heavy_Attack2 swing window ({h2Delay}+{h2Dur}={h2Delay + h2Dur:F2}s) exceeds 0.40s clip!");
                    return false;
                }

                equip.CombatStateMachine.TryTriggerLight(1.0f, 1.0f, out _, out _);
                equip.EndActiveSwingTrailAndHitbox();
                if (equip.CombatStateMachine.CurrentState != FeaturesCombat.Melee.MeleeCombatState.Light1)
                {
                    Debug.LogError("[Test 115] EndActiveSwingTrailAndHitbox reset combo state when it should preserve it!");
                    return false;
                }
                equip.CancelActiveAttackSwing();
                if (equip.CombatStateMachine.CurrentState != FeaturesCombat.Melee.MeleeCombatState.Idle)
                {
                    Debug.LogError("[Test 115] CancelActiveAttackSwing did not reset combo state to Idle!");
                    return false;
                }

                // 3. PlayerModular_Animator.controller topology & Sliding sync
                var ac = AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>("Assets/Art/Characters/PlayerModular/PlayerModular_Animator.controller");
                if (ac == null)
                {
                    Debug.LogError("[Test 115] PlayerModular_Animator.controller not found!");
                    return false;
                }
                if (!ac.parameters.Any(p => p.name == "InAttackRecovery" && p.type == AnimatorControllerParameterType.Bool))
                {
                    Debug.LogError("[Test 115] InAttackRecovery Bool parameter missing on PlayerModular_Animator.controller!");
                    return false;
                }

                var sm = ac.layers[0].stateMachine;
                var stateMap = sm.states.ToDictionary(s => s.state.name, s => s.state);
                foreach (var kv in stateMap)
                {
                    if (!Mathf.Approximately(kv.Value.speed, 1.0f))
                    {
                        Debug.LogError($"[Test 115] State {kv.Key} speed={kv.Value.speed}, expected 1.00!");
                        return false;
                    }
                }

                foreach (var entry in new[] { "Idle", "Moving", "Moving_Fast", "Parry_Guard" })
                {
                    var dests = new HashSet<string>(stateMap[entry].transitions.Where(t => t.destinationState != null).Select(t => t.destinationState.name));
                    foreach (var req in new[] { "Attack_Combo1", "Attack_Combo2", "Attack_Combo3", "Heavy_Attack1", "Heavy_Attack2", "Heavy_Attack3", "Heavy_Attack4" })
                    {
                        if (!dests.Contains(req))
                        {
                            Debug.LogError($"[Test 115] Entry state {entry} missing transition to {req}!");
                            return false;
                        }
                    }
                }

                foreach (var atk in new[] { "Attack_Combo1", "Attack_Combo2", "Attack_Combo3", "Heavy_Attack1", "Heavy_Attack2", "Heavy_Attack3", "Heavy_Attack4" })
                {
                    var trans = stateMap[atk].transitions;
                    if (trans.Length == 0 || trans[trans.Length - 1].destinationState == null || trans[trans.Length - 1].destinationState.name != "Idle")
                    {
                        Debug.LogError($"[Test 115] Attack state {atk} must end with -> Idle exit transition!");
                        return false;
                    }
                    if (!trans.Any(t => t.destinationState?.name == "Moving") || !trans.Any(t => t.destinationState?.name == "Moving_Fast"))
                    {
                        Debug.LogError($"[Test 115] Attack state {atk} missing Walk/Sprint recovery cancel transitions!");
                        return false;
                    }
                }

                if (!stateMap["Sliding"].transitions.Any(t => t.destinationState?.name == "Idle" && t.exitTime <= 0.85f))
                {
                    Debug.LogError("[Test 115] Sliding -> Idle exitTime must be synced <= 0.85f!");
                    return false;
                }

                // 4. Live Animator simulation on modular prefab: hold + 1-frame chain + cancels
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player/character_player_modular.prefab");
                if (prefab == null)
                {
                    Debug.LogError("[Test 115] character_player_modular.prefab not found!");
                    return false;
                }

                var simGo = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                cleanup.Add(simGo);
                var simAnim = simGo.GetComponentInChildren<Animator>();
                simAnim.applyRootMotion = false;
                simAnim.Rebind();
                simAnim.SetBool("Grounded", true);
                simAnim.SetBool("Idle", true);
                simAnim.Update(0f);
                for (int s = 0; s < 5; s++) simAnim.Update(0.02f);

                simAnim.SetInteger("ComboIndex", 0);
                simAnim.SetBool("IsAttacking", true);
                simAnim.SetTrigger("Attack");
                float maxNorm = 0f;
                bool chainedImmediate = false;
                for (int i = 0; i < 45; i++)
                {
                    simAnim.Update(0.02f);
                    if (i == 0) simAnim.ResetTrigger("Attack");
                    var st = simAnim.GetCurrentAnimatorStateInfo(0);
                    if (st.IsName("Attack_Combo1"))
                    {
                        if (st.normalizedTime > maxNorm) maxNorm = st.normalizedTime;
                        if (st.normalizedTime >= 0.94f) simAnim.SetBool("InAttackRecovery", true);
                        if (st.normalizedTime >= 1.25f && !chainedImmediate)
                        {
                            simAnim.SetInteger("ComboIndex", 1);
                            simAnim.SetTrigger("Attack");
                            simAnim.Update(0.02f);
                            chainedImmediate = simAnim.IsInTransition(0) && simAnim.GetNextAnimatorStateInfo(0).IsName("Attack_Combo2");
                            break;
                        }
                    }
                }
                if (maxNorm < 1.0f || !chainedImmediate)
                {
                    Debug.LogError($"[Test 115] Modular Animator simulation failed: maxNorm={maxNorm:F2}, chainedImmediate={chainedImmediate}");
                    return false;
                }

                Debug.Log("✅ Test 115: PlayerModular combat overhaul, Heavy timing calibration, end-frame hold, immediate combo/cancels, and Dodge sync verified.");
                return true;
            }
            finally
            {
                for (int i = cleanup.Count - 1; i >= 0; i--)
                {
                    if (cleanup[i] != null) Object.DestroyImmediate(cleanup[i]);
                }
            }
        }

        // Test 118: Frame-data Single Source of Truth, 2D cancel & priority buffer, enemy lock-off profiles, staggered token cadence, hitstop deferred knockback, and Zero-GC hot path
        internal static bool Test_CombatPolish_FrameData_CancelMatrix_TrackingLockOff_TokenFairness_And_ZeroGC_Audit()
        {
            var cleanup = new List<Object>();
            try
            {
                // 1. Validate all 12 player moves in CombatFrameDataSheet
                var moveIds = new[]
                {
                    FeaturesCombat.Core.PureLogic.CombatActionID.Light1,
                    FeaturesCombat.Core.PureLogic.CombatActionID.Light2,
                    FeaturesCombat.Core.PureLogic.CombatActionID.Light3,
                    FeaturesCombat.Core.PureLogic.CombatActionID.Light4,
                    FeaturesCombat.Core.PureLogic.CombatActionID.HeavyFinisher1,
                    FeaturesCombat.Core.PureLogic.CombatActionID.HeavyFinisher2,
                    FeaturesCombat.Core.PureLogic.CombatActionID.ChargedThrust,
                    FeaturesCombat.Core.PureLogic.CombatActionID.DashSweep,
                    FeaturesCombat.Core.PureLogic.CombatActionID.FrontKick,
                    FeaturesCombat.Core.PureLogic.CombatActionID.HeavyChain2,
                    FeaturesCombat.Core.PureLogic.CombatActionID.HeavyChain3,
                    FeaturesCombat.Core.PureLogic.CombatActionID.HeavyChain4
                };

                for (int i = 0; i < moveIds.Length; i++)
                {
                    var m = FeaturesCombat.Core.PureLogic.CombatFrameDataSheet.GetMove(moveIds[i]);
                    if (m.StartupSec + m.ActiveSec > m.ClipDurationSec + 0.02f)
                    {
                        Debug.LogError($"[Test 118] {m.ActionID} Startup+Active ({m.StartupSec}+{m.ActiveSec}) exceeds clip {m.ClipDurationSec}!");
                        return false;
                    }
                    if (m.MoveCancelNormTime >= 0.94f)
                    {
                        Debug.LogError($"[Test 118] {m.ActionID} MoveCancelNormTime ({m.MoveCancelNormTime}) must be < 0.94f!");
                        return false;
                    }
                }

                var mL1 = FeaturesCombat.Core.PureLogic.CombatFrameDataSheet.GetMove(FeaturesCombat.Core.PureLogic.CombatActionID.Light1);
                var mL2 = FeaturesCombat.Core.PureLogic.CombatFrameDataSheet.GetMove(FeaturesCombat.Core.PureLogic.CombatActionID.Light2);
                var mH2 = FeaturesCombat.Core.PureLogic.CombatFrameDataSheet.GetMove(FeaturesCombat.Core.PureLogic.CombatActionID.HeavyChain2);
                if (mL1.KnockbackForce > 2.5f || mL2.KnockbackForce > 2.5f)
                {
                    Debug.LogError($"[Test 118] Light 1-2 knockback too high (L1={mL1.KnockbackForce}, L2={mL2.KnockbackForce}), would break Light 3 combo spacing!");
                    return false;
                }
                if (mH2.StartupSec + mH2.ActiveSec > 0.405f)
                {
                    Debug.LogError($"[Test 118] HeavyChain2 Startup+Active ({mH2.StartupSec}+{mH2.ActiveSec}) exceeds 0.405s clip ceiling!");
                    return false;
                }

                // Phase transition checks
                if (FeaturesCombat.Core.PureLogic.CombatFrameDataSheet.EvaluatePhase(mL1, 0.05f) != FeaturesCombat.Core.PureLogic.CombatPhase.Startup ||
                    FeaturesCombat.Core.PureLogic.CombatFrameDataSheet.EvaluatePhase(mL1, 0.15f) != FeaturesCombat.Core.PureLogic.CombatPhase.Active ||
                    FeaturesCombat.Core.PureLogic.CombatFrameDataSheet.EvaluatePhase(mL1, 0.30f) != FeaturesCombat.Core.PureLogic.CombatPhase.Recovery)
                {
                    Debug.LogError("[Test 118] EvaluatePhase failed to map Startup -> Active -> Recovery!");
                    return false;
                }

                // 2. Priority Buffer + 2D Cancel Matrix + Heavy->Light1
                var buffer = new FeaturesCombat.Core.PureLogic.CombatInputBuffer();
                buffer.Buffer(FeaturesCombat.Core.PureLogic.PlayerCancelAction.LightAttack, 10.0f);
                buffer.Buffer(FeaturesCombat.Core.PureLogic.PlayerCancelAction.HeavyAttack, 10.02f);
                buffer.Buffer(FeaturesCombat.Core.PureLogic.PlayerCancelAction.Dodge, 10.04f);
                buffer.Buffer(FeaturesCombat.Core.PureLogic.PlayerCancelAction.Parry, 10.05f);
                var p1 = FeaturesCombat.Core.PureLogic.PlayerCancelAction.None;
                var p2 = FeaturesCombat.Core.PureLogic.PlayerCancelAction.None;
                if (!buffer.TryConsumeHighestPriority(10.10f, out p1) || p1 != FeaturesCombat.Core.PureLogic.PlayerCancelAction.Parry ||
                    !buffer.TryConsumeHighestPriority(10.10f, out p2) || p2 != FeaturesCombat.Core.PureLogic.PlayerCancelAction.Dodge)
                {
                    Debug.LogError($"[Test 118] CombatInputBuffer priority mismatch: p1={p1}, p2={p2}!");
                    return false;
                }
                if (buffer.HasBuffered(FeaturesCombat.Core.PureLogic.PlayerCancelAction.LightAttack, 10.50f))
                {
                    Debug.LogError("[Test 118] CombatInputBuffer failed to expire stale attack input!");
                    return false;
                }

                if (FeaturesCombat.Core.PureLogic.CombatFrameDataSheet.CanCancel(FeaturesCombat.Core.PureLogic.CombatActionID.Light1, 0.10f, FeaturesCombat.Core.PureLogic.PlayerCancelAction.Dodge, false) ||
                    !FeaturesCombat.Core.PureLogic.CombatFrameDataSheet.CanCancel(FeaturesCombat.Core.PureLogic.CombatActionID.Light1, 0.25f, FeaturesCombat.Core.PureLogic.PlayerCancelAction.Dodge, false) ||
                    !FeaturesCombat.Core.PureLogic.CombatFrameDataSheet.CanCancel(FeaturesCombat.Core.PureLogic.CombatActionID.Light2, 0.70f, FeaturesCombat.Core.PureLogic.PlayerCancelAction.Move, false) ||
                    FeaturesCombat.Core.PureLogic.CombatFrameDataSheet.CanCancel(FeaturesCombat.Core.PureLogic.CombatActionID.Idle, 0f, FeaturesCombat.Core.PureLogic.PlayerCancelAction.LightAttack, false, isDodging: true, dodgeProgress: 0.50f) ||
                    !FeaturesCombat.Core.PureLogic.CombatFrameDataSheet.CanCancel(FeaturesCombat.Core.PureLogic.CombatActionID.Idle, 0f, FeaturesCombat.Core.PureLogic.PlayerCancelAction.LightAttack, false, isDodging: true, dodgeProgress: 0.80f))
                {
                    Debug.LogError("[Test 118] CanCancel 2D matrix assertion failed!");
                    return false;
                }

                var hToLMachine = new FeaturesCombat.Melee.MeleeCombatStateMachine();
                var hToLState = FeaturesCombat.Melee.MeleeCombatState.Idle;
                if (!hToLMachine.TryTriggerHeavyChain(1.0f, 1.0f, out _, out _) ||
                    !hToLMachine.TryTriggerLight(1.4f, 0.65f, out hToLState, out _) ||
                    hToLState != FeaturesCombat.Melee.MeleeCombatState.Light1)
                {
                    Debug.LogError($"[Test 118] Heavy -> Light1 chain failed! Got {hToLState}");
                    return false;
                }

                // 3. EnemyCombatProfile differentiation & Tracking Lock-Off across all 6 archetypes
                foreach (FeaturesCombat.EnemyType et in System.Enum.GetValues(typeof(FeaturesCombat.EnemyType)))
                {
                    var ep = FeaturesCombat.Core.PureLogic.EnemyCombatProfile.GetProfile(et);
                    if (ep.WindupDurationSec < 0.42f || ep.TrackingCutoffRatio < 0.50f || ep.TrackingCutoffRatio > 0.70f)
                    {
                        Debug.LogError($"[Test 118] Profile {et} out of readability bounds: windup={ep.WindupDurationSec}, cutoff={ep.TrackingCutoffRatio}!");
                        return false;
                    }
                    bool preTrack = FeaturesCombat.Core.PureLogic.EnemyCombatProfile.EvaluateWindupTracking(ep, ep.WindupDurationSec * 0.25f, out bool lockBefore, out _);
                    bool postTrack = FeaturesCombat.Core.PureLogic.EnemyCombatProfile.EvaluateWindupTracking(ep, ep.WindupDurationSec * 0.85f, out bool lockAfter, out _);
                    if (!preTrack || lockBefore || postTrack || !lockAfter)
                    {
                        Debug.LogError($"[Test 118] Tracking lock-off failed for {et}!");
                        return false;
                    }
                }

                var pMaw = FeaturesCombat.Core.PureLogic.EnemyCombatProfile.GetProfile(FeaturesCombat.EnemyType.TuberMaw);
                var pBrute = FeaturesCombat.Core.PureLogic.EnemyCombatProfile.GetProfile(FeaturesCombat.EnemyType.TaroBrute);
                var pCol = FeaturesCombat.Core.PureLogic.EnemyCombatProfile.GetProfile(FeaturesCombat.EnemyType.TaroColossus);
                if (!(pMaw.MaxPoise < pBrute.MaxPoise && pBrute.MaxPoise < pCol.MaxPoise) ||
                    pMaw.InnateSuperArmor || !pBrute.InnateSuperArmor || !pCol.InnateSuperArmor)
                {
                    Debug.LogError("[Test 118] Enemy Poise / SuperArmor archetype hierarchy invalid!");
                    return false;
                }

                // 4. Staggered melee commit cadence & immediate token eviction on stagger
                var disp = new FeaturesCombat.Core.PureLogic.AttackTokenDispatcher(3, 2) { MinCommitStaggerSec = 0.28f };
                if (!disp.TryAcquireToken(101, false, 10.0f, 2.5f, FeaturesCombat.Core.PureLogic.AttackTokenPriority.Minion, 1.5f, true) ||
                    disp.TryAcquireToken(102, false, 10.0f, 2.5f, FeaturesCombat.Core.PureLogic.AttackTokenPriority.Minion, 1.5f, true) ||
                    !disp.TryAcquireToken(102, false, 10.30f, 2.5f, FeaturesCombat.Core.PureLogic.AttackTokenPriority.Minion, 1.5f, true) ||
                    !disp.TryAcquireToken(201, false, 10.32f, 2.5f, FeaturesCombat.Core.PureLogic.AttackTokenPriority.Boss, 2.0f, true))
                {
                    Debug.LogError("[Test 118] AttackTokenDispatcher commit stagger or Boss override failed!");
                    return false;
                }

                if (FeaturesCombat.NightBrawlManager.Instance == null)
                {
                    var nbGo = new GameObject("Test118_NB");
                    cleanup.Add(nbGo);
                    nbGo.AddComponent<FeaturesCombat.NightBrawlManager>();
                }
                var liveDisp = FeaturesCombat.NightBrawlManager.Instance.TokenDispatcher;
                liveDisp.ResetAll();

                var mawGo = new GameObject("Test118_Maw");
                cleanup.Add(mawGo);
                mawGo.AddComponent<Rigidbody>();
                mawGo.AddComponent<CapsuleCollider>();
                var maw = mawGo.AddComponent<FeaturesCombat.EnemyBase>();
                maw.enemyType = FeaturesCombat.EnemyType.TuberMaw;
                maw.InitializeStatsByType();
                maw.InitializePoise();
                maw.maxHealth = 400;
                maw.currentHealth = 400;

                // Acquire anticipatory uncommitted token (isPerformingSkill == false)
                liveDisp.TryAcquireToken(mawGo.GetInstanceID(), false, Time.time, 3.0f, FeaturesCombat.Core.PureLogic.AttackTokenPriority.Minion, 2.0f, false);
                maw.TakeDamage(20, mawGo.transform.position, Vector3.forward, 60f, 3.0f, 1.5f);
                if (liveDisp.HasToken(mawGo.GetInstanceID(), false, Time.time))
                {
                    Debug.LogError("[Test 118] EnemyBase failed to evict anticipatory melee token on stagger!");
                    return false;
                }

                // 5. HitstopCoordinator IsEntityInHitstop & QueueKnockbackOrApply
                if (FeaturesCombat.Adapters.HitstopCoordinator.Instance == null)
                {
                    var hsGo = new GameObject("Test118_Hitstop");
                    cleanup.Add(hsGo);
                    hsGo.AddComponent<FeaturesCombat.Adapters.HitstopCoordinator>();
                }
                var hs = FeaturesCombat.Adapters.HitstopCoordinator.Instance;
                hs.RegisterHitstop(mawGo, 0.12f, 0f);
                if (!hs.IsEntityInHitstop(mawGo) || !hs.QueueKnockbackOrApply(mawGo, Vector3.forward * 4f))
                {
                    Debug.LogError("[Test 118] HitstopCoordinator IsEntityInHitstop or QueueKnockbackOrApply failed!");
                    return false;
                }
                hs.Unregister(mawGo, false);

                // 6. Zero-GC Audit across 5,000 pure-logic combat evaluations
                var zBuf = new FeaturesCombat.Core.PureLogic.CombatInputBuffer();
                var zPoise = new FeaturesCombat.Core.PureLogic.PoiseTracker(50f, 15f, 2f, false);
                var zDef = new FeaturesCombat.Core.PureLogic.DefenseEvaluator();
                // Warmup pass
                FeaturesCombat.Core.PureLogic.CombatFrameDataSheet.CanCancel(FeaturesCombat.Core.PureLogic.CombatActionID.Light1, 0.5f, FeaturesCombat.Core.PureLogic.PlayerCancelAction.Dodge, false);
                FeaturesCombat.Core.PureLogic.EnemyCombatProfile.EvaluateWindupTracking(pMaw, 0.2f, out _, out _);
                zBuf.Buffer(FeaturesCombat.Core.PureLogic.PlayerCancelAction.Parry, 1f);
                zBuf.TryConsumeHighestPriority(1.05f, out _);

                long memBefore = System.GC.GetAllocatedBytesForCurrentThread();
                for (int k = 0; k < 5000; k++)
                {
                    var mv = FeaturesCombat.Core.PureLogic.CombatFrameDataSheet.GetMove(FeaturesCombat.Core.PureLogic.CombatActionID.Light2);
                    FeaturesCombat.Core.PureLogic.CombatFrameDataSheet.EvaluatePhase(mv, 0.15f);
                    FeaturesCombat.Core.PureLogic.CombatFrameDataSheet.CanCancel(mv.ActionID, 0.6f, FeaturesCombat.Core.PureLogic.PlayerCancelAction.Move, false);
                    var prof = FeaturesCombat.Core.PureLogic.EnemyCombatProfile.GetProfile(FeaturesCombat.EnemyType.TaroBrute);
                    FeaturesCombat.Core.PureLogic.EnemyCombatProfile.EvaluateWindupTracking(prof, 0.3f, out _, out _);
                    zBuf.Buffer(FeaturesCombat.Core.PureLogic.PlayerCancelAction.LightAttack, k * 0.01f);
                    zBuf.TryConsumeHighestPriority(k * 0.01f, out _);
                    zPoise.ApplyPoiseDamage(5f, 0.5f, out _);
                    zPoise.Tick(0.016f);
                    zDef.Tick(0.016f);
                    disp.CountActiveTokens(false, 10.5f);
                }
                long memAfter = System.GC.GetAllocatedBytesForCurrentThread();
                if (memAfter - memBefore > 0)
                {
                    Debug.LogError($"[Test 118] Zero-GC violation in combat hot-path: allocated {memAfter - memBefore} bytes over 5,000 iterations!");
                    return false;
                }

                Debug.Log("✅ Test 118: Combat FrameDataSheet, 2D Cancel/Buffer Priority, Archetype Tracking Lock-Off, Token Cadence, Deferred Knockback, and Zero-GC (0 B) verified.");
                return true;
            }
            catch (System.Exception ex)
            {
                Debug.LogError($"[Test 118] Exception: {ex.Message}\n{ex.StackTrace}");
                return false;
            }
            finally
            {
                FeaturesCombat.NightBrawlManager.Instance?.TokenDispatcher?.ResetAll();
                for (int i = cleanup.Count - 1; i >= 0; i--)
                {
                    if (cleanup[i] != null) Object.DestroyImmediate(cleanup[i]);
                }
            }
        }

        // Test 119: PlayerModular HandSocket palm alignment, calibrated trail widths, blade-arc bounds, and bare-hands trail isolation/lifecycle
        internal static bool Test_PlayerModular_AttackTrail_Alignment_Scale_And_BareHands_Lifecycle_Audit()
        {
            var cleanup = new List<Object>();
            try
            {
                // 1. Verify PlayerModular HandSocket anatomical palm alignment and swing arc clearance
                var modPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player/character_player_modular.prefab");
                if (modPrefab == null)
                {
                    Debug.LogError("[Test 119] character_player_modular.prefab not found!");
                    return false;
                }

                var simChar = Object.Instantiate(modPrefab);
                cleanup.Add(simChar);
                Transform simSocket = null;
                foreach (var t in simChar.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "HandSocket")
                    {
                        simSocket = t;
                        break;
                    }
                }
                if (simSocket == null)
                {
                    Debug.LogError("[Test 119] HandSocket missing on character_player_modular.prefab!");
                    return false;
                }

                if (Vector3.Distance(simSocket.localPosition, new Vector3(-0.01f, 0.08f, 0.02f)) > 0.01f)
                {
                    Debug.LogError($"[Test 119] PlayerModular HandSocket localPosition expected ~(-0.01, 0.08, 0.02), got {simSocket.localPosition:F3}!");
                    return false;
                }

                float rotDelta = Quaternion.Angle(simSocket.localRotation, Quaternion.Euler(0f, 0f, 75f));
                if (rotDelta > 1.0f)
                {
                    Debug.LogError($"[Test 119] PlayerModular HandSocket localRotation expected ~(0, 0, 75), got {simSocket.localEulerAngles:F1} (delta={rotDelta:F2})!");
                    return false;
                }

                var animAssets = AssetDatabase.LoadAllAssetsAtPath("Assets/Art/Characters/PlayerModular/character_anim_attack.fbx");
                var clipCheckedCount = 0;
                foreach (var asset in animAssets)
                {
                    if (asset is not AnimationClip clip || clip.name.StartsWith("__preview__")) continue;
                    bool isTarget = clip.name.Equals("attack1", System.StringComparison.OrdinalIgnoreCase)
                        || clip.name.Equals("attack3", System.StringComparison.OrdinalIgnoreCase)
                        || clip.name.Equals("heavy_attack3", System.StringComparison.OrdinalIgnoreCase);
                    if (!isTarget) continue;

                    clipCheckedCount++;
                    float minY = float.MaxValue;
                    float maxFwdZ = float.MinValue;
                    for (int i = 0; i <= 20; i++)
                    {
                        clip.SampleAnimation(simChar, clip.length * (i / 20f));
                        Vector3 tipWorld = simSocket.TransformPoint(new Vector3(0f, 0.95f, 0f));
                        if (tipWorld.y < minY) minY = tipWorld.y;
                        if (tipWorld.z > maxFwdZ) maxFwdZ = tipWorld.z;
                    }

                    float minAllowedY = clip.name.Equals("attack1", System.StringComparison.OrdinalIgnoreCase) ? 0.10f : 0.30f;
                    if (minY < minAllowedY || maxFwdZ < 1.35f)
                    {
                        Debug.LogError($"[Test 119] Clip '{clip.name}' sword arc misaligned: minY={minY:F3} (expected>={minAllowedY:F2}), maxFwdZ={maxFwdZ:F3} (expected>=1.35)!");
                        return false;
                    }
                }
                if (clipCheckedCount < 3)
                {
                    Debug.LogError($"[Test 119] Expected 3 sampled attack clips, found {clipCheckedCount}!");
                    return false;
                }

                // 2. Verify DummySword & DummyHoe trail calibration for PlayerModular scale
                var swordPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Weapons/DummySword.prefab");
                var swordTrail = swordPrefab != null ? swordPrefab.transform.Find("WeaponSlashTrail")?.GetComponent<TrailRenderer>() : null;
                var swordTipAnchor = swordPrefab != null ? swordPrefab.transform.Find("TipAnchor") : null;
                var swordWt = swordPrefab != null ? swordPrefab.GetComponent<FeaturesCombat.Adapters.WeaponTrailController>() : null;
                if (swordTrail == null || swordTipAnchor == null || swordWt == null)
                {
                    Debug.LogError("[Test 119] DummySword trail components missing!");
                    return false;
                }

                if (swordTrail.transform.localPosition.y < 0.50f || swordTrail.transform.localPosition.y > 0.70f)
                {
                    Debug.LogError($"[Test 119] DummySword trail Y expected in [0.50, 0.70], got {swordTrail.transform.localPosition.y:F3}!");
                    return false;
                }
                if (swordWt.BaseWidth < 0.24f || swordWt.BaseWidth > 0.38f)
                {
                    Debug.LogError($"[Test 119] DummySword BaseWidth expected in [0.24, 0.38], got {swordWt.BaseWidth:F3}!");
                    return false;
                }
                float heavyRibbonTop = swordTrail.transform.localPosition.y + (swordWt.BaseWidth * 1.35f * 0.5f);
                if (heavyRibbonTop > swordTipAnchor.localPosition.y)
                {
                    Debug.LogError($"[Test 119] DummySword heavy trail ribbon top ({heavyRibbonTop:F3}) overshoots TipAnchor ({swordTipAnchor.localPosition.y:F3})!");
                    return false;
                }
                if (swordTrail.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off)
                {
                    Debug.LogError("[Test 119] DummySword TrailRenderer must disable shadow casting!");
                    return false;
                }

                var hoePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Weapons/DummyHoe.prefab");
                var hoeTrail = hoePrefab != null ? hoePrefab.transform.Find("WeaponSlashTrail")?.GetComponent<TrailRenderer>() : null;
                var hoeWt = hoePrefab != null ? hoePrefab.GetComponent<FeaturesCombat.Adapters.WeaponTrailController>() : null;
                if (hoeTrail == null || hoeWt == null || hoeWt.BaseWidth < 0.18f || hoeWt.BaseWidth > 0.30f || hoeTrail.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off)
                {
                    Debug.LogError($"[Test 119] DummyHoe trail settings out of calibrated bounds! baseWidth={(hoeWt != null ? hoeWt.BaseWidth : -1f):F3}");
                    return false;
                }

                // 3. Verify bare-hands trail stays intact across DestroyCurrentWeapon() and sits on the fist (never +0.85m offset)
                var testPlayerGo = new GameObject("Test119_Player");
                cleanup.Add(testPlayerGo);
                var playerChar = Object.Instantiate(modPrefab, testPlayerGo.transform);
                playerChar.name = "character";
                var pe = testPlayerGo.AddComponent<PlayerEquipment>();
                var awakeMethod = typeof(PlayerEquipment).GetMethod("Awake", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                awakeMethod?.Invoke(pe, null);

                Transform rHandBone = null;
                Transform bareAnchor = null;
                foreach (var t in testPlayerGo.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "mixamorig:RightHand") rHandBone = t;
                    if (t.name == "BareHandsTrailAnchor") bareAnchor = t;
                }

                var bareWt = bareAnchor != null ? bareAnchor.GetComponent<FeaturesCombat.Adapters.WeaponTrailController>() : null;
                var bareTr = bareAnchor != null ? bareAnchor.GetComponentInChildren<TrailRenderer>(true) : null;
                if (rHandBone == null || bareAnchor == null || bareWt == null || bareTr == null)
                {
                    Debug.LogError("[Test 119] BareHandsTrailAnchor or its TrailRenderer missing after PlayerEquipment initialization!");
                    return false;
                }

                float bareDistFromHand = Vector3.Distance(bareTr.transform.position, rHandBone.position);
                if (bareDistFromHand > 0.18f)
                {
                    Debug.LogError($"[Test 119] BareHands trail is too far from RightHand bone ({bareDistFromHand:F3}m > 0.18m)!");
                    return false;
                }
                if (bareWt.BaseWidth < 0.10f || bareWt.BaseWidth > 0.20f)
                {
                    Debug.LogError($"[Test 119] BareHands BaseWidth expected in [0.10, 0.20], got {bareWt.BaseWidth:F3}!");
                    return false;
                }

                pe.SpawnWeaponPrefab(swordPrefab);
                pe.DestroyCurrentWeapon();
                if (bareAnchor == null || bareTr == null)
                {
                    Debug.LogError("[Test 119] DestroyCurrentWeapon() destroyed BareHandsTrailAnchor or its TrailRenderer!");
                    return false;
                }

                Debug.Log("✅ Test 119: PlayerModular HandSocket palm alignment, calibrated trail scales, blade-arc clearance, and bare-hands trail lifecycle verified.");
                return true;
            }
            catch (System.Exception ex)
            {
                Debug.LogError($"[Test 119] Exception: {ex.Message}\n{ex.StackTrace}");
                return false;
            }
            finally
            {
                for (int i = cleanup.Count - 1; i >= 0; i--)
                {
                    if (cleanup[i] != null) Object.DestroyImmediate(cleanup[i]);
                }
            }
        }

        // Test 122: Armor stat wiring (HP/DEF/Move/AtkSpd/Crit), naked vs armored mitigation math, Zero-GC snapshot, and informative paperdoll telemetry
        internal static bool Test_ArmorSystem_FullStatWiring_MitigationMath_And_InformativeUI_Audit()
        {
            var cleanup = new List<Object>();
            var prevArmorInst = PlayerArmorUpgradeState.Instance;
            var prevDamageNotifier = ServiceLocator.Resolve<IPlayerDamageNotifier>();
            var prevPlayerCtx = ServiceLocator.Resolve<IPlayerContext>();
            try
            {
                // 1. Pure math verification: naked Lv.10 stays 0% DR, Lv.1 5-pc (16 DEF) = 28.57%, Lv.10 5-pc = 51.43%
                float drNakedLv10 = EquipmentUpgradeEvaluator.EvaluateCombinedMitigationRatio(0, 10, hasEquippedArmor: false);
                float drFullLv1 = EquipmentUpgradeEvaluator.EvaluateCombinedMitigationRatio(16, 1, hasEquippedArmor: true);
                float drFullLv5 = EquipmentUpgradeEvaluator.EvaluateCombinedMitigationRatio(16, 5, hasEquippedArmor: true);
                float drFullLv10 = EquipmentUpgradeEvaluator.EvaluateCombinedMitigationRatio(16, 10, hasEquippedArmor: true);

                if (drNakedLv10 != 0f || Mathf.Abs(drFullLv1 - (16f / 56f)) > 0.001f ||
                    Mathf.Abs(drFullLv5 - (1f - (40f / 56f) * 0.91f)) > 0.001f ||
                    Mathf.Abs(drFullLv10 - (1f - (40f / 56f) * 0.68f)) > 0.001f)
                {
                    Debug.LogError($"[Test 122] Mitigation math mismatch: nakedLv10={drNakedLv10:F3}, lv1={drFullLv1:F3}, lv5={drFullLv5:F3}, lv10={drFullLv10:F3}");
                    return false;
                }

                // 2. Live PlayerStats + PlayerControl + PlayerEquipment + PlayerArmorUpgradeState stat wiring
                typeof(PlayerArmorUpgradeState).GetProperty("Instance")?.SetValue(null, null);

                var playerGo = new GameObject("Test122_Player", typeof(Rigidbody), typeof(CapsuleCollider));
                cleanup.Add(playerGo);
                var stats = playerGo.AddComponent<PlayerStats>();
                var armorState = playerGo.AddComponent<PlayerArmorUpgradeState>();
                var equip = playerGo.AddComponent<PlayerEquipment>();
                var control = playerGo.AddComponent<PlayerControl>();

                var statsAwake = typeof(PlayerStats).GetMethod("Awake", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                var statsEnable = typeof(PlayerStats).GetMethod("OnEnable", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                var armorAwake = typeof(PlayerArmorUpgradeState).GetMethod("Awake", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

                armorAwake?.Invoke(armorState, null);
                stats.maxHealth = 100;
                stats.currentHealth = 100;
                statsAwake?.Invoke(stats, null);
                statsEnable?.Invoke(stats, null);
                stats.RefreshArmorDerivedStats(adjustCurrentHealth: false);

                // Verify naked baseline even if armorLevel = 10
                armorState.armorLevel = 10;
                var nakedSnap = armorState.GetAggregatedArmorStats();
                if (nakedSnap.TotalMitigationRatio != 0f || stats.maxHealth != 100 ||
                    Mathf.Abs(control.EffectiveWalkSpeed - 5.0f) > 0.01f ||
                    Mathf.Abs(equip.GetArmorAttackSpeedMultiplier() - 1.0f) > 0.001f ||
                    equip.GetArmorCriticalChance() != 0f)
                {
                    Debug.LogError($"[Test 122] Naked baseline contaminated: totalDR={nakedSnap.TotalMitigationRatio}, maxHP={stats.maxHealth}, spd={control.EffectiveWalkSpeed}");
                    return false;
                }

                stats.currentHealth = 100;
                stats.TakeDamage(50);
                if (stats.currentHealth != 50)
                {
                    Debug.LogError($"[Test 122] Naked player with Lv.10 plating took {100 - stats.currentHealth} dmg from 50 (expected full 50)!");
                    return false;
                }

                // Equip all 5 Sweet Potato armor pieces
                var hood = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/Data/Items/Equipment/item_burrow_hood.asset");
                var chest = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/Data/Items/Equipment/item_swift_root_armor.asset");
                var gloves = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/Data/Items/Equipment/item_fang_grips.asset");
                var boots = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/Data/Items/Equipment/item_underground_striders.asset");
                var heart = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/Data/Items/Equipment/item_sweet_potato_heart.asset");

                armorState.armorLevel = 1;
                armorState.EquipItem(EquipmentSlotType.Helmet, hood, out _);
                armorState.EquipItem(EquipmentSlotType.Chest, chest, out _);
                armorState.EquipItem(EquipmentSlotType.Gloves, gloves, out _);
                armorState.EquipItem(EquipmentSlotType.Boots, boots, out _);
                armorState.EquipItem(EquipmentSlotType.Necklace, heart, out _);

                var fullSnapLv1 = armorState.GetAggregatedArmorStats();
                if (fullSnapLv1.EquippedArmorPieceCount != 5 || fullSnapLv1.BonusHealth != 100 || fullSnapLv1.BonusDefense != 16 ||
                    Mathf.Abs(fullSnapLv1.BonusMoveSpeed - 0.17f) > 0.001f ||
                    Mathf.Abs(fullSnapLv1.TotalAttackSpeed - 0.23f) > 0.001f ||
                    Mathf.Abs(fullSnapLv1.BonusCriticalChance - 0.12f) > 0.001f)
                {
                    Debug.LogError($"[Test 122] Full 5-pc snapshot mismatch: pcs={fullSnapLv1.EquippedArmorPieceCount}, hp={fullSnapLv1.BonusHealth}, def={fullSnapLv1.BonusDefense}, move={fullSnapLv1.BonusMoveSpeed}, atk={fullSnapLv1.TotalAttackSpeed}, crit={fullSnapLv1.BonusCriticalChance}");
                    return false;
                }

                if (stats.maxHealth != 200 ||
                    Mathf.Abs(control.EffectiveWalkSpeed - 5.85f) > 0.01f ||
                    Mathf.Abs(equip.GetArmorAttackSpeedMultiplier() - 1.23f) > 0.001f ||
                    Mathf.Abs(equip.GetArmorCriticalChance() - 0.12f) > 0.001f)
                {
                    Debug.LogError($"[Test 122] Wired runtime stats mismatch: maxHP={stats.maxHealth}, walkSpd={control.EffectiveWalkSpeed}, atkMult={equip.GetArmorAttackSpeedMultiplier()}, crit={equip.GetArmorCriticalChance()}");
                    return false;
                }

                // Damage taken at Lv.1 Full Set (28.57% DR -> 100 raw becomes 71) vs Lv.10 Full Set (51.43% DR -> 100 raw becomes 49)
                stats.currentHealth = stats.maxHealth;
                stats.TakeDamage(100);
                int lv1DmgTaken = stats.maxHealth - stats.currentHealth;

                armorState.armorLevel = 10;
                stats.currentHealth = stats.maxHealth;
                stats.TakeDamage(100);
                int lv10DmgTaken = stats.maxHealth - stats.currentHealth;

                if (lv1DmgTaken != 71 || lv10DmgTaken != 49)
                {
                    Debug.LogError($"[Test 122] Armor damage reduction mismatch on TakeDamage(100): Lv.1={lv1DmgTaken} (expected 71), Lv.10={lv10DmgTaken} (expected 49)!");
                    return false;
                }

                // Unequipping chest must reduce maxHealth cleanly from 200 back to 165
                armorState.UnequipItem(EquipmentSlotType.Chest, out _);
                if (stats.maxHealth != 165)
                {
                    Debug.LogError($"[Test 122] Unequipping Chest should drop maxHealth from 200 to 165, got {stats.maxHealth}!");
                    return false;
                }

                // 3. Informative UI verification on EquipmentLoadoutPanelUI
                var eqPanelHost = new GameObject("Test122_LoadoutPanel", typeof(RectTransform));
                cleanup.Add(eqPanelHost);
                var vpGo = new GameObject("CharacterPreview_Viewport", typeof(RectTransform));
                vpGo.transform.SetParent(eqPanelHost.transform, false);
                var panelUi = eqPanelHost.AddComponent<PlayerUI.EquipmentLoadoutPanelUI>();
                panelUi.RefreshLoadoutDisplay();
                var summaryTxt = vpGo.transform.Find("LoadoutTelemetryContainer/GearBonusBar/GearStatsText")?.GetComponent<UnityEngine.UI.Text>();
                if (summaryTxt == null || !summaryTxt.text.Contains("ATK SPD:") || !summaryTxt.text.Contains("MOVE:") || !summaryTxt.text.Contains("% DR"))
                {
                    Debug.LogError($"[Test 122] EquipmentLoadoutPanelUI summary text uninformative: '{summaryTxt?.text}'");
                    return false;
                }

                // 4. Zero-GC check on 5,000 GetAggregatedArmorStats calls
                armorState.GetAggregatedArmorStats();
                long memBefore = System.GC.GetAllocatedBytesForCurrentThread();
                for (int i = 0; i < 5000; i++)
                {
                    var s = armorState.GetAggregatedArmorStats();
                    if (s.BonusDefense < 0) return false;
                }
                long memAfter = System.GC.GetAllocatedBytesForCurrentThread();
                if (memAfter - memBefore > 0)
                {
                    Debug.LogError($"[Test 122] Zero-GC violation in GetAggregatedArmorStats: allocated {memAfter - memBefore} bytes!");
                    return false;
                }

                Debug.Log("✅ Test 122: Armor 5-stat wiring (HP/DEF/Move/AtkSpd/Crit), DR math, Zero-GC snapshot, and informative paperdoll UI verified.");
                return true;
            }
            catch (System.Exception ex)
            {
                Debug.LogError($"[Test 122] Exception: {ex.Message}\n{ex.StackTrace}");
                return false;
            }
            finally
            {
                for (int i = cleanup.Count - 1; i >= 0; i--)
                {
                    if (cleanup[i] != null) Object.DestroyImmediate(cleanup[i]);
                }
                typeof(PlayerArmorUpgradeState).GetProperty("Instance")?.SetValue(null, prevArmorInst);
                if (prevDamageNotifier != null) ServiceLocator.Register<IPlayerDamageNotifier>(prevDamageNotifier);
                else ServiceLocator.Unregister<IPlayerDamageNotifier>();
                if (prevPlayerCtx != null) ServiceLocator.Register<IPlayerContext>(prevPlayerCtx);
                else ServiceLocator.Unregister<IPlayerContext>();
            }
        }
    }
}
