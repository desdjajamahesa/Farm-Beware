using System;
using System.IO;
using System.Text.RegularExpressions;
using FarmBeware.Core.Runtime;
using FarmBeware.Player.Core;
using FeaturesCombat.Core.PureLogic;
using FeaturesCombat.Melee;
using NUnit.Framework;
using UnityEngine;

namespace FarmBeware.EditorTests
{
    [TestFixture]
    public class AuditRegressionTests_M31aPlayerEquipment
    {
        private static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        private interface IM31aTestService
        {
            int Marker { get; }
        }

        private sealed class FakeUnityTestService : MonoBehaviour, IM31aTestService
        {
            public int Marker => 42;
        }

        private sealed class FakeEquipmentCallbacks : IEquipmentUseCallbacks
        {
            public float ConsumedStamina;
            public int RangedCalls;
            public int MeleeCalls;
            public int SkillCalls;
            public EquipmentUseContext LastContext;

            public void ConsumeAttackStamina(float amount)
            {
                ConsumedStamina += amount;
            }

            public bool ExecuteRangedUse(in EquipmentUseContext context)
            {
                RangedCalls++;
                LastContext = context;
                return true;
            }

            public bool ExecuteMeleeUse(in EquipmentUseContext context)
            {
                MeleeCalls++;
                LastContext = context;
                return true;
            }

            public bool ExecuteSkillUse(in EquipmentUseContext context)
            {
                SkillCalls++;
                LastContext = context;
                return true;
            }
        }

        [Test]
        public void M31a_CachedServiceRef_LazyResolve_UnityDestroyInvalidation_AndClear()
        {
            GameObject goA = new GameObject("M31a_ServiceA");
            GameObject goB = null;
            try
            {
                FakeUnityTestService serviceA = goA.AddComponent<FakeUnityTestService>();
                ServiceLocator.Register<IM31aTestService>(serviceA);

                CachedServiceRef<IM31aTestService> serviceRef = default;
                Assert.IsFalse(serviceRef.HasLiveValue);

                IM31aTestService resolved = serviceRef.Resolve();
                Assert.AreSame(serviceA, resolved);
                Assert.IsTrue(serviceRef.HasLiveValue);

                ServiceLocator.Unregister<IM31aTestService>();
                UnityEngine.Object.DestroyImmediate(goA);
                goA = null;

                Assert.IsFalse(serviceRef.HasLiveValue, "Destroyed UnityEngine.Object must invalidate HasLiveValue.");
                Assert.IsFalse(serviceRef.TryResolve(out IM31aTestService stale), "TryResolve must return false after destruction.");
                Assert.IsNull(stale);

                goB = new GameObject("M31a_ServiceB");
                FakeUnityTestService serviceB = goB.AddComponent<FakeUnityTestService>();
                ServiceLocator.Register<IM31aTestService>(serviceB);

                Assert.IsTrue(serviceRef.TryResolve(out IM31aTestService reResolved));
                Assert.AreSame(serviceB, reResolved);

                serviceRef.Clear();
                Assert.IsFalse(serviceRef.HasLiveValue, "Clear() must drop cached service reference.");
            }
            finally
            {
                ServiceLocator.Unregister<IM31aTestService>();
                if (goA != null) UnityEngine.Object.DestroyImmediate(goA);
                if (goB != null) UnityEngine.Object.DestroyImmediate(goB);
            }
        }

        [Test]
        public void M31a_EquipmentLoadoutModel_EquipUnequipSwapCompatibilityAndBonusAggregation()
        {
            EquipmentItemData helmet = ScriptableObject.CreateInstance<EquipmentItemData>();
            EquipmentItemData ring1 = ScriptableObject.CreateInstance<EquipmentItemData>();
            EquipmentItemData ring2 = ScriptableObject.CreateInstance<EquipmentItemData>();
            ToolItemData sword = ScriptableObject.CreateInstance<ToolItemData>();

            try
            {
                helmet.slotType = EquipmentSlotType.Helmet;
                helmet.bonusHealth = 25;
                helmet.bonusDefense = 6;
                helmet.bonusMoveSpeed = 0.25f;

                ring1.slotType = EquipmentSlotType.Ring1;
                ring1.bonusCriticalChance = 0.12f;
                ring1.bonusCritDamage = 0.35f;

                ring2.slotType = EquipmentSlotType.Ring2;
                ring2.bonusAttackSpeed = 0.15f;
                ring2.bonusPoiseDamage = 8f;
                ring2.bonusHeavyDamage = 0.2f;

                sword.isWeapon = true;
                sword.baseDamage = 40;

                EquipmentLoadoutModel model = new EquipmentLoadoutModel();

                Assert.IsFalse(model.TryEquip(EquipmentSlotType.Helmet, ring1, out _), "Ring must not equip into Helmet slot.");
                Assert.IsFalse(model.TryEquip(EquipmentSlotType.Chest, sword, out _), "Weapon must not equip into Chest slot.");

                Assert.IsTrue(model.TryEquip(EquipmentSlotType.Helmet, helmet, out ItemData prevHelmet));
                Assert.IsNull(prevHelmet);
                Assert.IsTrue(model.TryEquip(EquipmentSlotType.MainWeapon, sword, out _));
                Assert.IsTrue(model.TryEquip(EquipmentSlotType.Ring1, ring1, out _));
                Assert.IsTrue(model.TryEquip(EquipmentSlotType.Ring2, ring2, out _));

                Assert.IsFalse(model.TrySwap(EquipmentSlotType.Helmet, EquipmentSlotType.Ring1), "Incompatible slots must reject swap.");
                Assert.IsTrue(model.TrySwap(EquipmentSlotType.Ring1, EquipmentSlotType.Ring2), "Ring1 and Ring2 must swap cleanly.");
                Assert.AreSame(ring2, model.GetEquipped(EquipmentSlotType.Ring1));
                Assert.AreSame(ring1, model.GetEquipped(EquipmentSlotType.Ring2));

                EquipmentSlotBonus bonus = model.ComputeAggregatedBonuses();
                Assert.AreEqual(25, bonus.BonusHealth);
                Assert.AreEqual(6, bonus.BonusDefense);
                Assert.AreEqual(0.25f, bonus.BonusMoveSpeed, 0.0001f);
                Assert.AreEqual(0.15f, bonus.BonusAttackSpeed, 0.0001f);
                Assert.AreEqual(0.12f, bonus.BonusCriticalChance, 0.0001f);
                Assert.AreEqual(0.35f, bonus.BonusCritDamage, 0.0001f);
                Assert.AreEqual(8f, bonus.BonusPoiseDamage, 0.0001f);
                Assert.AreEqual(0.2f, bonus.BonusHeavyDamage, 0.0001f);

                Assert.IsTrue(model.TryUnequip(EquipmentSlotType.Helmet, out ItemData removedHelmet));
                Assert.AreSame(helmet, removedHelmet);
                Assert.IsNull(model.GetEquipped(EquipmentSlotType.Helmet));
                Assert.IsFalse(model.TryUnequip(EquipmentSlotType.Helmet, out _));
                Assert.AreEqual(0, model.ComputeAggregatedBonuses().BonusHealth);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(helmet);
                UnityEngine.Object.DestroyImmediate(ring1);
                UnityEngine.Object.DestroyImmediate(ring2);
                UnityEngine.Object.DestroyImmediate(sword);
            }
        }

        [Test]
        public void M31a_EquipmentUseDispatcher_HandlesRangedMeleeBareHandsAndMapsCombatStates()
        {
            ToolItemData bow = ScriptableObject.CreateInstance<ToolItemData>();
            ToolItemData hoeWeapon = ScriptableObject.CreateInstance<ToolItemData>();
            ItemData nonWeapon = ScriptableObject.CreateInstance<ItemData>();

            try
            {
                bow.isWeapon = true;
                bow.isRangedWeapon = true;
                bow.baseDamage = 30;
                bow.projectileSpeed = 26f;

                hoeWeapon.isWeapon = true;
                hoeWeapon.isRangedWeapon = false;
                hoeWeapon.baseDamage = 24;

                EquipmentUseDispatcher dispatcher = new EquipmentUseDispatcher();
                FakeEquipmentCallbacks callbacks = new FakeEquipmentCallbacks();

                EquippedWeaponDescriptor bowDesc = EquipmentLoadoutModel.DescribeWeapon(bow);
                EquipmentUseContext rangedCtx = new EquipmentUseContext(
                    in bowDesc, EquipmentAttackKind.Light, 12f, false, false, 0, 0, false, 0f, false);
                Assert.IsTrue(dispatcher.TryDispatch(in rangedCtx, callbacks));
                Assert.AreEqual(1, callbacks.RangedCalls);
                Assert.AreEqual(12f, callbacks.ConsumedStamina, 0.0001f);

                EquippedWeaponDescriptor meleeDesc = EquipmentLoadoutModel.DescribeWeapon(hoeWeapon);
                EquipmentUseContext meleeCtx = new EquipmentUseContext(
                    in meleeDesc, EquipmentAttackKind.Heavy, 0f, false, false, 0, 1, false, 0f, false);
                Assert.IsTrue(dispatcher.TryDispatch(in meleeCtx, callbacks));
                Assert.AreEqual(1, callbacks.MeleeCalls);

                EquipmentUseContext skillCtx = new EquipmentUseContext(
                    in meleeDesc, EquipmentAttackKind.Skill, 0f, false, false, 0, 0, false, 0f, false);
                Assert.IsTrue(dispatcher.TryDispatch(in skillCtx, callbacks));
                Assert.AreEqual(1, callbacks.SkillCalls);

                EquippedWeaponDescriptor bareDesc = EquipmentLoadoutModel.DescribeWeapon(nonWeapon);
                EquipmentUseContext deniedBareCtx = new EquipmentUseContext(
                    in bareDesc, EquipmentAttackKind.Light, 0f, false, false, 0, 0, false, 0f, false);
                Assert.IsFalse(dispatcher.TryDispatch(in deniedBareCtx, callbacks), "Bare hands must be rejected when allowBareHands is false.");

                EquipmentUseContext allowedBareCtx = new EquipmentUseContext(
                    in bareDesc, EquipmentAttackKind.Light, 0f, false, true, 0, 0, false, 0f, false);
                Assert.IsTrue(dispatcher.TryDispatch(in allowedBareCtx, callbacks));
                Assert.AreEqual(2, callbacks.MeleeCalls);

                foreach (MeleeCombatState state in Enum.GetValues(typeof(MeleeCombatState)))
                {
                    CombatActionID normalId = EquipmentLoadoutModel.MapCombatStateToActionId(state, isExecutingSkill: false);
                    Assert.IsTrue(Enum.IsDefined(typeof(CombatActionID), normalId), $"Unmapped CombatActionID for {state}.");

                    if (state != MeleeCombatState.Idle &&
                        state != MeleeCombatState.HeavyCharging &&
                        state != MeleeCombatState.FrontKick)
                    {
                        string[] expectedStates = EquipmentLoadoutModel.GetExpectedAnimatorStateNames(state);
                        Assert.IsNotNull(expectedStates, $"Expected animator states missing for {state}.");
                        Assert.Greater(expectedStates.Length, 0);
                    }
                }

                Assert.AreEqual(CombatActionID.ChargedThrust, EquipmentLoadoutModel.MapCombatStateToActionId(MeleeCombatState.Light1, isExecutingSkill: true));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(bow);
                UnityEngine.Object.DestroyImmediate(hoeWeapon);
                UnityEngine.Object.DestroyImmediate(nonWeapon);
            }
        }

        [Test]
        public void M31a_PlayerEquipment_StaticSolidLocLspDipGuard()
        {
            string adapterPath = Path.Combine(ProjectRoot, "Assets/Scripts/Player/PlayerEquipment.cs");
            string visualsPath = Path.Combine(ProjectRoot, "Assets/Scripts/Player/PlayerEquipment.VisualsAndAudio.cs");
            string cachedRefPath = Path.Combine(ProjectRoot, "Assets/Scripts/Core/CachedServiceRef.cs");
            string loadoutPath = Path.Combine(ProjectRoot, "Assets/Scripts/Player/Core/EquipmentLoadoutModel.cs");
            string handlerPath = Path.Combine(ProjectRoot, "Assets/Scripts/Player/Core/IEquipmentUseHandler.cs");

            Assert.IsTrue(File.Exists(adapterPath), "Missing PlayerEquipment.cs");
            Assert.IsTrue(File.Exists(visualsPath), "Missing PlayerEquipment.VisualsAndAudio.cs");
            Assert.IsTrue(File.Exists(cachedRefPath), "Missing CachedServiceRef.cs");
            Assert.IsTrue(File.Exists(loadoutPath), "Missing EquipmentLoadoutModel.cs");
            Assert.IsTrue(File.Exists(handlerPath), "Missing IEquipmentUseHandler.cs");

            string[] adapterLines = File.ReadAllLines(adapterPath);
            string adapterSrc = File.ReadAllText(adapterPath);
            string visualsSrc = File.ReadAllText(visualsPath);
            string loadoutSrc = File.ReadAllText(loadoutPath);
            string handlerSrc = File.ReadAllText(handlerPath);

            Assert.LessOrEqual(adapterLines.Length, 1097, $"PlayerEquipment.cs LOC ({adapterLines.Length}) must be <= 1097 (>=35% reduction from baseline 1,688).");
            Assert.AreEqual(0, Regex.Matches(adapterSrc, @"\bswitch\s*\(").Count, "PlayerEquipment.cs must have 0 switch statements.");
            Assert.AreEqual(0, Regex.Matches(adapterSrc, @"\bis\s+\w*Data\b").Count, "PlayerEquipment.cs must have 0 concrete ItemData/ToolItemData type checks.");
            Assert.LessOrEqual(Regex.Matches(adapterSrc, @"\bis\s+(?!null\b|not\b|true\b|false\b)[A-Z]\w*").Count, 2, "PlayerEquipment.cs concrete 'is' checks must be <= 2.");
            Assert.LessOrEqual(Regex.Matches(adapterSrc, @"\.Instance\b").Count, 8, "PlayerEquipment.cs .Instance calls must stay <= 8.");
            Assert.AreEqual(0, Regex.Matches(adapterSrc, @"Camera\.main").Count, "PlayerEquipment.cs must use CameraCacheUtility.Main instead of Camera.main.");

            string[] noLinqFiles = { adapterSrc, visualsSrc, loadoutSrc, handlerSrc };
            foreach (string src in noLinqFiles)
            {
                Assert.IsFalse(src.Contains("using System.Linq"), "Runtime M3.1a files must not import System.Linq.");
            }
        }
    }
}
