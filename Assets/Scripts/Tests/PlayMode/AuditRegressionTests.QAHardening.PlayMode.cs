using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using FarmBeware.Core.Runtime;
using FeaturesCombat;
using FeaturesCombat.Core.PureLogic;
using FeaturesEconomy;
using FeaturesFarming;
using FeaturesSaveSystem;
using FeaturesSaveSystem.Contributors;
using FeaturesSaveSystem.Core;
using FeaturesWorkbench;
using NUnit.Framework;
using PlayerUI;
using UnityEngine;
using UnityEngine.TestTools;

namespace FarmBeware.PlayModeTests
{
    [TestFixture]
    public class AuditRegressionTests_QAHardening_PlayMode
    {
        private readonly List<Object> _createdObjects = new List<Object>();

        private T Track<T>(T obj) where T : Object
        {
            if (obj != null) _createdObjects.Add(obj);
            return obj;
        }

        [SetUp]
        public void SetUp()
        {
            ServiceLocator.Reset();
            if (ModalStackManager.HasInstance)
            {
                ModalStackManager.Instance.Clear();
            }
            UIModalHelper.ClearAllPauseLocks();
        }

        [TearDown]
        public void TearDown()
        {
            if (ModalStackManager.HasInstance)
            {
                ModalStackManager.Instance.Clear();
            }
            UIModalHelper.ClearAllPauseLocks();
            for (int i = _createdObjects.Count - 1; i >= 0; i--)
            {
                if (_createdObjects[i] != null)
                {
                    Object.DestroyImmediate(_createdObjects[i]);
                }
            }
            _createdObjects.Clear();
            ServiceLocator.Reset();
        }

        // Scenario 1: Combat vs Farming Tool at Night (BUG 027, BUG 035)
        [UnityTest]
        public IEnumerator Scenario1_NightCombat_FarmingToolsBlocked_RealWeaponWorks()
        {
#if UNITY_EDITOR
            var hoe = UnityEditor.AssetDatabase.LoadAssetAtPath<ToolItemData>("Assets/Data/Items/Equipment/Tool_Hoe.asset");
            var waterer = UnityEditor.AssetDatabase.LoadAssetAtPath<ToolItemData>("Assets/Data/Items/Equipment/Tool_PlantWaterer.asset");
            var sword = UnityEditor.AssetDatabase.LoadAssetAtPath<ToolItemData>("Assets/Data/Items/Equipment/DummySword.asset");
            Assert.IsNotNull(hoe, "Tool_Hoe.asset must exist.");
            Assert.IsNotNull(waterer, "Tool_PlantWaterer.asset must exist.");
            Assert.IsNotNull(sword, "DummySword.asset must exist.");

            // Positive control: farming tool flags and non-weapon invariants
            Assert.IsTrue(hoe.isHoe && !hoe.isWeapon && hoe.baseDamage == 0, "Hoe must be farming-only with 0 baseDamage.");
            Assert.IsTrue(waterer.isWateringCan && !waterer.isWeapon && waterer.baseDamage == 0, "Waterer must be farming-only with 0 baseDamage.");

            var go = Track(new GameObject("Test_Player_S1"));
            var inv = go.AddComponent<InventoryComponent>();
            var stats = go.AddComponent<PlayerStats>();
            var armor = go.AddComponent<PlayerArmorUpgradeState>();
            var equip = go.AddComponent<PlayerEquipment>();
            var stance = go.AddComponent<PlayerStanceManager>();

            inv.slots.Clear();
            inv.slots.Add(new InventorySlot(hoe, 1));
            inv.slots.Add(new InventorySlot(waterer, 1));
            inv.slots.Add(new InventorySlot(null, 0));

            yield return null;

            armor.EquipItem(EquipmentSlotType.MainWeapon, sword, out _);
            stance.TransitionToPhase(DayPhase.Night);
            stats.currentStamina = stats.maxStamina;

            // Negative control: Hoe selected at night blocks all melee/heavy/skill attacks
            inv.SelectHotbarSlot(0);
            Assert.AreSame(hoe, equip.CurrentEquippedItem, "Explicit Hoe selection must not be overridden at night.");
            Assert.IsFalse(equip.CanPerformAttackWithCurrentItem(), "Hoe must block attack at night.");
            Assert.IsFalse(equip.TryPerformAttack(), "Light attack must fail with Hoe.");
            Assert.IsFalse(equip.TryPerformBranchingHeavyFinisher(), "Branching heavy finisher must fail with Hoe.");
            Assert.IsFalse(equip.TryPerformHeavyAttack(), "Heavy attack must fail with Hoe.");
            Assert.IsFalse(equip.TryPerformDashAttack(), "Dash attack must fail with Hoe.");
            Assert.IsFalse(equip.TryPerformSkillAttack(), "Skill attack must fail with Hoe.");

            // Negative control: Waterer selected at night blocks all attacks
            inv.SelectHotbarSlot(1);
            Assert.AreSame(waterer, equip.CurrentEquippedItem, "Explicit Waterer selection must not be overridden at night.");
            Assert.IsFalse(equip.CanPerformAttackWithCurrentItem(), "Waterer must block attack at night.");
            Assert.IsFalse(equip.TryPerformAttack(), "Light attack must fail with Waterer.");
            Assert.IsFalse(equip.TryPerformBranchingHeavyFinisher(), "Branching heavy finisher must fail with Waterer.");

            // Positive control: empty hotbar slot uses equipped MainWeapon and permits attacks
            inv.SelectHotbarSlot(2);
            Assert.AreSame(sword, equip.CurrentEquippedItem, "Empty hotbar slot at night must resolve MainWeapon.");
            Assert.IsTrue(equip.CanPerformAttackWithCurrentItem(), "Real combat weapon must allow attacks at night.");
#else
            yield return null;
#endif
        }

        // Scenario 2: Crop Freeze at Night (with & without Overdrive) & on Sleep (BUG 028, BUG 029)
        [UnityTest]
        public IEnumerator Scenario2_CropGrowth_DaytimePositive_NightAndSleepFrozen()
        {
            var timeGo = Track(new GameObject("Test_TimeManager_S2"));
            var timeMgr = timeGo.AddComponent<TimeManager>();
            timeMgr.AdvanceToNextDay(); // Ensure Day phase

            var tileGo = Track(new GameObject("FarmlandTile_S2"));
            var tile = tileGo.AddComponent<FarmlandTile>();

            var seed = Track(ScriptableObject.CreateInstance<SeedItemData>());
            seed.itemId = "seed_taro";
            seed.itemName = "Taro Seed";
            seed.growthDuration = 100f;

            yield return null;

            tile.RestoreCropState(TileState.PlantedWatered, seed, progress: 0f, timer: 0f, duration: 100f);

            // Positive control: crop grows during daytime
            float dayProgressStart = tile.GrowthProgress;
            yield return new WaitForSeconds(0.25f);
            float dayProgressEnd = tile.GrowthProgress;
            Assert.Greater(dayProgressEnd, dayProgressStart, "Crop must grow during daytime (positive control).");

            // Freeze at night (normal night)
            timeMgr.StartNightPhase();
            Assert.AreEqual(TimeManager.DayPhase.Night, timeMgr.currentPhase);
            float nightProgressStart = tile.GrowthProgress;
            yield return new WaitForSeconds(0.25f);
            Assert.AreEqual(nightProgressStart, tile.GrowthProgress, 0.0001f, "Crop must remain frozen at night.");

            // Freeze at night even when NightOverdriveEvaluator is queried with overdrive active
            Assert.AreEqual(0f, NightOverdriveEvaluator.EvaluateCropNightGrowthDelta(10f, 2f, isOverdriveActive: true), 0.0001f,
                "Overdrive night growth must be 0 per GDD V0.1.");

            // Freeze on sleep (AdvanceDay)
            float preSleepProgress = tile.GrowthProgress;
            tile.AdvanceDay();
            Assert.AreEqual(preSleepProgress, tile.GrowthProgress, 0.0001f, "Crop must not skip growth when sleeping.");
            Assert.AreEqual(TileState.PlantedDry, tile.CurrentState, "Watered crop transitions to PlantedDry without gaining progress.");
        }

        // Scenario 3: Dodge Obstacle vs Trigger (BUG 031)
        [UnityTest]
        public IEnumerator Scenario3_DodgeRoll_PassesThroughTrigger_StopsAtWall()
        {
            int wallLayer = LayerMask.NameToLayer("Wall");
            if (wallLayer < 0) wallLayer = 12;

            var floor = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
            floor.name = "Test_Floor_S3";
            floor.transform.position = new Vector3(0f, -0.5f, 0f);
            floor.transform.localScale = new Vector3(30f, 1f, 30f);

            var playerGo = Track(new GameObject("Test_Player_S3"));
            playerGo.transform.position = new Vector3(0f, 0.1f, 0f);
            playerGo.transform.forward = Vector3.forward;
            var rb = playerGo.AddComponent<Rigidbody>();
            rb.useGravity = false;
            rb.constraints = RigidbodyConstraints.FreezeRotation | RigidbodyConstraints.FreezePositionY;
            var cap = playerGo.AddComponent<CapsuleCollider>();
            cap.center = new Vector3(0f, 0.9f, 0f);
            cap.height = 1.8f;
            cap.radius = 0.35f;
            var stats = playerGo.AddComponent<PlayerStats>();
            var control = playerGo.AddComponent<PlayerControl>();
            rb.constraints = RigidbodyConstraints.FreezeRotation | RigidbodyConstraints.FreezePositionY;
            stats.maxStamina = 100f;
            stats.currentStamina = 100f;

            // Case A: Trigger collider on Wall layer in front of player (must NOT interrupt dodge)
            var triggerObj = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
            triggerObj.name = "Test_Trigger_S3";
            triggerObj.layer = wallLayer;
            triggerObj.transform.position = new Vector3(0f, 1f, 0.9f);
            triggerObj.transform.localScale = new Vector3(4f, 2f, 0.2f);
            triggerObj.GetComponent<Collider>().isTrigger = true;

            Physics.SyncTransforms();
            yield return new WaitForFixedUpdate();

            stats.currentStamina = stats.maxStamina;
            float startZTrigger = playerGo.transform.position.z;
            Assert.IsTrue(control.PerformDodgeRoll(),
                $"Dodge must start in front of trigger (locked={control.isInputLocked}, dodging={control.IsDodging}, stam={stats.currentStamina}/{stats.maxStamina}, hasModal={ResolveTestHasModal()}).");
            yield return new WaitForSeconds(control.dodgeDuration + 0.12f);
            float traveledTrigger = playerGo.transform.position.z - startZTrigger;
            Assert.Greater(traveledTrigger, 0.8f, $"Dodge must pass through trigger collider (traveled {traveledTrigger:F2}m).");
            Assert.IsFalse(control.IsDodging, "First dodge must finish before starting wall test.");

            // Case B: Solid wall collider directly in front of player (must stop early)
            Object.DestroyImmediate(triggerObj);
            playerGo.transform.position = new Vector3(0f, 0.1f, 0f);
            playerGo.transform.forward = Vector3.forward;
            rb.linearVelocity = Vector3.zero;
            stats.currentStamina = stats.maxStamina;

            var wallObj = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
            wallObj.name = "Test_Wall_S3";
            wallObj.layer = wallLayer;
            wallObj.transform.position = new Vector3(0f, 1f, 0.8f);
            wallObj.transform.localScale = new Vector3(4f, 2f, 0.4f);
            Physics.SyncTransforms();
            yield return new WaitForFixedUpdate();

            Assert.IsTrue(control.PerformDodgeRoll(), "Dodge must start before solid wall.");
            yield return new WaitForSeconds(0.15f);
            Assert.IsFalse(control.IsDodging, "Dodge must terminate early when hitting solid wall collider.");
            Assert.Less(Mathf.Abs(rb.linearVelocity.z), 0.1f, "Horizontal velocity must be zeroed on wall hit.");
            Assert.Less(playerGo.transform.position.z, 0.7f, "Player must not tunnel through solid wall.");
        }

        // Scenario 4: Enemy Prefab Runtime Stats, Retreat Only TuberMaw, TaroBrute No Teleport (BUG 033, BUG 034)
        [UnityTest]
        public IEnumerator Scenario4_EnemyPrefabs_RuntimeStats_RetreatOnlyTuberMaw_TaroBruteNoTeleport()
        {
            var cases = new (string path, EnemyType type, float speed, float range, float rate, bool canRetreat)[]
            {
                ("Enemies/Enemy_TuberMaw", EnemyType.TuberMaw, 3.0f, 1.5f, 0.4f, true),
                ("Enemies/Boss_CyclopsTuberMaw", EnemyType.CyclopsTuberMaw, 3.0f, 1.5f, 0.4f, false),
                ("Enemies/Enemy_TaroBrute", EnemyType.TaroBrute, 1.0f, 2.5f, 0.5f, false),
                ("Enemies/Boss_TaroColossus", EnemyType.TaroColossus, 2.0f, 2.0f, 0.5f, false),
                ("Enemies/Enemy_CornMusketeer", EnemyType.CornMusketeer, 3.0f, 10.0f, 0.8f, false),
                ("Enemies/Boss_TheRanger", EnemyType.TheRanger, 0.0f, 10.0f, 0.5f, false)
            };

            foreach (var c in cases)
            {
                var prefab = Resources.Load<GameObject>(c.path);
                Assert.IsNotNull(prefab, $"Enemy prefab '{c.path}' must exist in Resources.");
                var spec = EnemyArchetypeCatalog.GetSpec(c.type);
                Assert.AreEqual(c.canRetreat, spec.CanRetreatAndHeal, $"{c.type} CanRetreatAndHeal mismatch.");
                Assert.AreEqual(c.speed, spec.MoveSpeed, 0.01f, $"{c.type} catalog MoveSpeed mismatch.");
                Assert.AreEqual(c.range, spec.AttackRange, 0.01f, $"{c.type} catalog AttackRange mismatch.");
                Assert.AreEqual(c.rate, spec.AttackRate, 0.01f, $"{c.type} catalog AttackRate mismatch.");

                var inst = Track(Object.Instantiate(prefab, Vector3.zero, Quaternion.identity));
                var enemy = inst.GetComponent<EnemyBase>();
                Assert.IsNotNull(enemy, $"{c.path} missing EnemyBase component.");
                yield return null;

                // Verify critical-HP retreat gating via real controller snapshot
                var ctrl = new EnemyHealthAndPoiseController();
                ctrl.ConfigureRuntimeStats(spec.MaxHealth, currentHealth: 1, spec.Armor, spec.Armor);
                bool canRetreatNow = ctrl.CanTriggerLowHealthRetreat(c.type, false, 100f, 15f);
                Assert.AreEqual(c.canRetreat, canRetreatNow, $"{c.type} runtime retreat check mismatch.");

                // TaroBrute no-teleport check under hit/knockback
                if (c.type == EnemyType.TaroBrute)
                {
                    Vector3 prevPos = inst.transform.position;
                    enemy.TakeDamage(10, prevPos, Vector3.back * 5f);
                    for (int f = 0; f < 5; f++)
                    {
                        yield return null;
                        float frameDelta = Vector3.Distance(prevPos, inst.transform.position);
                        Assert.Less(frameDelta, 2.0f, $"TaroBrute exhibited abnormal position jump ({frameDelta:F2}m in 1 frame).");
                        prevPos = inst.transform.position;
                    }
                }

                Object.DestroyImmediate(inst);
            }
        }

        // Scenario 5: Economy Bottle of Water Price & PurpleYamCake Water (BUG 015)
        [UnityTest]
        public IEnumerator Scenario5_Economy_BottleOfWaterPrice_And_CookingSpecs()
        {
#if UNITY_EDITOR
            var waterBottle = UnityEditor.AssetDatabase.LoadAssetAtPath<ItemData>("Assets/Data/Items/Food/Food_BottleOfWater.asset");
            Assert.IsNotNull(waterBottle, "Food_BottleOfWater.asset must exist.");
            Assert.AreEqual(5000, waterBottle.buyPrice, "Bottle of Water buyPrice must be 5000 G per GDD V0.1.");

            var walletGo = Track(new GameObject("Test_Wallet_S5"));
            var wallet = walletGo.AddComponent<PlayerWallet>();
            wallet.SetGold(4999);
            Assert.IsFalse(wallet.SpendGold(waterBottle.buyPrice), "4999 G must be rejected for 5000 G Bottle of Water.");
            Assert.AreEqual(4999, wallet.CurrentGold);

            wallet.SetGold(5000);
            Assert.IsTrue(wallet.SpendGold(waterBottle.buyPrice), "5000 G must succeed for 5000 G Bottle of Water.");
            Assert.AreEqual(0, wallet.CurrentGold);

            var purpleCake = UnityEditor.AssetDatabase.LoadAssetAtPath<KitchenRecipe>("Assets/Data/Recipes/Cooking/Recipe_PurpleYamCake.asset");
            var recoverySample = UnityEditor.AssetDatabase.LoadAssetAtPath<KitchenRecipe>("Assets/Data/Recipes/Cooking/Recipe_SteamedSweetPotatoCup.asset");
            var staminaSample = UnityEditor.AssetDatabase.LoadAssetAtPath<KitchenRecipe>("Assets/Data/Recipes/Cooking/Recipe_CornPorridge.asset");

            Assert.IsNotNull(purpleCake);
            Assert.AreEqual(10f, purpleCake.WaterLitersRequired, 0.01f, "Purple Taro Cake must require 10L water.");
            Assert.AreEqual(45f, purpleCake.processTime, 0.01f, "Purple Taro Cake must cook in 45s.");
            Assert.AreEqual(20f, recoverySample.processTime, 0.01f, "Recovery sample must cook in 20s.");
            Assert.AreEqual(30f, staminaSample.processTime, 0.01f, "Stamina sample must cook in 30s.");
#endif
            yield return null;
        }

        // Scenario 6: Save/Load Buff Round-Trip + HUD Initial Pull (BUG 036)
        [UnityTest]
        public IEnumerator Scenario6_SaveLoad_BuffRoundTrip_And_BuffHUDPull()
        {
            var playerGo = Track(new GameObject("Test_Player_S6"));
            playerGo.tag = "Player";
            playerGo.AddComponent<PlayerStats>();
            var buffMgr = playerGo.AddComponent<PlayerBuffManager>();

            var buff = new BuffEffectData
            {
                buffName = "Test ATK Buff",
                buffType = BuffType.AttackDamagePercent,
                value = 0.25f,
                duration = 120f,
                description = "+25% ATK"
            };

            yield return null;

            buffMgr.ApplyBuff(buff);
            Assert.AreEqual(1, buffMgr.ActiveBuffs.Count);
            Assert.AreEqual(1.25f, buffMgr.GetAttackDamageMultiplier(), 0.01f);

            // Capture via real SaveContributor + JsonUtility round-trip
            var contributor = new PlayerAndEquipmentSaveContributor();
            var saveData = new GameSaveData();
            var context = new SaveContributorContext();
            context.BeginPass();
            contributor.Capture(saveData, context);

            string json = JsonUtility.ToJson(saveData);
            var reloadedData = JsonUtility.FromJson<GameSaveData>(json);
            Assert.AreEqual(1, reloadedData.activeBuffs.Count, "JsonUtility round-trip must preserve activeBuffs.");

            // Wipe runtime buffs & hydrate BEFORE HUD is created/enabled
            buffMgr.ClearAllBuffs();
            Assert.AreEqual(0, buffMgr.ActiveBuffs.Count);
            contributor.Hydrate(reloadedData, context);

            // Now create ActiveBuffHUDController AFTER Hydrate() to verify initial pull in OnEnable/Start
            var hudGo = Track(new GameObject("Test_BuffHUD_S6"));
            var hud = hudGo.AddComponent<ActiveBuffHUDController>();
            yield return null;

            Assert.AreEqual(1, buffMgr.ActiveBuffs.Count, "Buff must be restored after Hydrate.");
            Assert.AreEqual(1.25f, buffMgr.GetAttackDamageMultiplier(), 0.01f, "Buff stat multiplier must be active after Hydrate.");

            var slotsField = typeof(ActiveBuffHUDController).GetField("activeSlots", BindingFlags.NonPublic | BindingFlags.Instance);
            var activeSlots = slotsField?.GetValue(hud) as System.Collections.IList;
            Assert.IsNotNull(activeSlots);
            Assert.GreaterOrEqual(activeSlots.Count, 1, "Buff HUD must pull active buffs on OnEnable/Start even when hydrated before HUD binds.");
        }

        private static bool ResolveTestHasModal()
        {
            var stack = ServiceLocator.Resolve<IModalStackService>()
                ?? (ModalStackManager.HasInstance ? ModalStackManager.Instance : null);
            return stack != null && stack.HasActiveModal;
        }

        private sealed class FakeModalWindow : IModalWindow
        {
            private readonly System.Action _onClose;
            public bool IsOpen { get; set; } = true;
            public bool CanDismissWithEscape => true;
            public FakeModalWindow(System.Action onClose = null) => _onClose = onClose;
            public void OpenModal() => IsOpen = true;
            public void CloseModal()
            {
                IsOpen = false;
                _onClose?.Invoke();
            }
        }

        // Scenario 7: Auto-Sleep (18:00) closes active modals, restores Time.timeScale, and clears dodge/action locks
        [UnityTest]
        public IEnumerator Scenario7_AutoSleep_ClosesActiveModals_AndClearsActionLocks()
        {
            var prevTimeScale = Time.timeScale;
            try
            {
                var dntGo = Track(new GameObject("Test_DayNight_S7"));
                var dnt = dntGo.AddComponent<FeaturesTime.DayNightTimeManager>();
                var modalStack = ModalStackManager.Instance;
                modalStack.Clear();

                var playerGo = Track(new GameObject("Test_Player_S7"));
                playerGo.tag = "Player";
                playerGo.transform.position = Vector3.zero;
                playerGo.transform.forward = Vector3.forward;
                var rb = playerGo.AddComponent<Rigidbody>();
                rb.useGravity = false;
                rb.constraints = RigidbodyConstraints.FreezeRotation | RigidbodyConstraints.FreezePositionY;
                var stats = playerGo.AddComponent<PlayerStats>();
                var control = playerGo.AddComponent<PlayerControl>();
                stats.maxStamina = 100f;
                stats.currentStamina = 100f;

                yield return null;

                // Baseline: open a simulated Shop/Cooking modal holding an input lock + pause lock, AND start a dodge roll
                Assert.IsTrue(control.PerformDodgeRoll(),
                    $"Baseline dodge must start before auto-sleep (locked={control.isInputLocked}, dodging={control.IsDodging}, stam={stats.currentStamina}/{stats.maxStamina}, hasModal={ResolveTestHasModal()}).");
                Assert.IsTrue(control.IsDodging, "Player must be dodging prior to auto-sleep.");

                control.AddInputLock("SimulatedShopModal");
                UIModalHelper.AddPauseLock("SimulatedShopModal");
                var fakeModal = new FakeModalWindow(() =>
                {
                    control.RemoveInputLock("SimulatedShopModal");
                    UIModalHelper.RemovePauseLock("SimulatedShopModal");
                });
                modalStack.Push(fakeModal);
                Assert.IsTrue(fakeModal.IsOpen);
                Assert.AreEqual(0f, Time.timeScale, 0.001f);

                // Invoke real TriggerAutoSleep()
                var triggerMethod = typeof(FeaturesTime.DayNightTimeManager).GetMethod("TriggerAutoSleep", BindingFlags.NonPublic | BindingFlags.Instance);
                Assert.IsNotNull(triggerMethod, "TriggerAutoSleep method must exist on DayNightTimeManager.");
                triggerMethod.Invoke(dnt, null);

                yield return null;

                // Observable outcomes: modal closed, Time.timeScale restored to 1f, dodge cleared, velocity stopped, player unlocked
                Assert.IsFalse(fakeModal.IsOpen, "Auto-sleep must close active modals.");
                Assert.IsFalse(modalStack.HasActiveModal, "Modal stack must be empty after auto-sleep.");
                Assert.AreEqual(1f, Time.timeScale, 0.001f, "Auto-sleep must restore Time.timeScale to 1f.");
                Assert.IsFalse(UIModalHelper.HasActivePauseLock, "No lingering pause locks may remain after auto-sleep.");
                Assert.IsFalse(control.IsDodging, "Auto-sleep must cancel active dodge roll.");
                Assert.IsFalse(control.isInputLocked, "Player input lock from modal must be released after auto-sleep.");
                Assert.Less(Mathf.Abs(rb.linearVelocity.x), 0.01f, "Horizontal velocity X must be zeroed after auto-sleep.");
                Assert.Less(Mathf.Abs(rb.linearVelocity.z), 0.01f, "Horizontal velocity Z must be zeroed after auto-sleep.");
            }
            finally
            {
                UIModalHelper.ClearAllPauseLocks();
                Time.timeScale = prevTimeScale > 0f ? prevTimeScale : 1f;
            }
        }
    }
}
