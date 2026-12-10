using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using FarmBeware.Core.Runtime;
using FarmBeware.Player.Core;
using FeaturesSaveSystem;
using FeaturesWorkbench.Core;
using NUnit.Framework;
using UnityEngine;

namespace FarmBeware.EditorTests
{
    [TestFixture]
    public class AuditRegressionTests_M31bPlayerStats
    {
        private static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        [Test]
        public void M31b_PlayerVitalsModel_DamageArmorDR_EHP_Clamping_AndLethalBoundaries()
        {
            Assert.AreEqual(0f, PlayerVitalsModel.ClampDamageReduction(-0.25f), 0.0001f);
            Assert.AreEqual(PlayerVitalsModel.MaxDamageReductionRatio, PlayerVitalsModel.ClampDamageReduction(0.95f), 0.0001f);

            float ehpAtCap = PlayerVitalsModel.CalculateEffectiveHP(200, 0.90f);
            Assert.AreEqual(800f, ehpAtCap, 0.01f, "EHP must clamp mitigation at 75% (4x maxHP).");

            var zeroDmgInput = new IncomingDamagePipelineInput(0, false, 0, SpecializationPath.None, 0, false, false, false, 0f, 0.5f);
            Assert.AreEqual(0, PlayerVitalsModel.EvaluateMitigatedIncomingDamage(in zeroDmgInput));

            var highDrInput = new IncomingDamagePipelineInput(5, true, 3, SpecializationPath.Taro, 3, false, true, false, 0.20f, 0.75f);
            Assert.AreEqual(1, PlayerVitalsModel.EvaluateMitigatedIncomingDamage(in highDrInput), "Mitigated damage for positive hit must stay >= 1.");

            var taroNormalInput = new IncomingDamagePipelineInput(100, true, 2, SpecializationPath.Taro, 2, false, false, false, 0.10f, 0.50f);
            int expectedMin1 = PlayerVitalsModel.EvaluateMitigatedIncomingDamage(in taroNormalInput);
            Assert.Greater(expectedMin1, 0);
            Assert.Less(expectedMin1, 100);

            var model = new PlayerVitalsModel(maxHealth: 100);
            HealthMutationResult godHit = model.ApplyMitigatedDamage(50, isGodMode: true);
            Assert.AreEqual(0, godHit.AppliedAmount);
            Assert.AreEqual(100, model.CurrentHealth);

            HealthMutationResult nonLethal = model.ApplyMitigatedDamage(80, isGodMode: false);
            Assert.AreEqual(80, nonLethal.AppliedAmount);
            Assert.AreEqual(20, nonLethal.NewHealth);
            Assert.IsTrue(nonLethal.BecameLowHealth);
            Assert.IsFalse(nonLethal.TriggeredDeath);

            HealthMutationResult lethal = model.ApplyMitigatedDamage(999, isGodMode: false);
            Assert.AreEqual(0, lethal.NewHealth);
            Assert.IsTrue(lethal.TriggeredDeath);
            Assert.IsTrue(model.IsDeadHandled);

            HealthMutationResult ignoredDeadHit = model.ApplyMitigatedDamage(10, isGodMode: false);
            Assert.AreEqual(0, ignoredDeadHit.AppliedAmount);
            Assert.IsFalse(ignoredDeadHit.TriggeredDeath);

            Assert.AreEqual(0, model.Heal(-10).AppliedAmount);
            HealthMutationResult healResult = model.Heal(250);
            Assert.AreEqual(100, healResult.AppliedAmount);
            Assert.AreEqual(100, model.CurrentHealth);
            Assert.IsFalse(model.IsDeadHandled, "Healing above 0 must clear IsDeadHandled.");
        }

        [Test]
        public void M31b_PlayerVitalsModel_StaminaUse_ExhaustionDelay_AndClampedRegen()
        {
            var model = new PlayerVitalsModel(maxStamina: 100f, staminaRegenRate: 25f);

            Assert.IsTrue(model.TryUseStamina(60f, currentTime: 1.0f, isGodMode: false, out float afterFirst, out bool changed1));
            Assert.IsTrue(changed1);
            Assert.AreEqual(40f, afterFirst, 0.001f);
            Assert.IsFalse(model.IsExhausted);

            Assert.IsFalse(model.TickStaminaRegen(0.5f, currentTime: 1.8f, regenDelay: 1.2f, out _), "Regen must wait until delay expires.");

            Assert.IsFalse(model.TryUseStamina(45f, currentTime: 2.0f, isGodMode: false, out float depleted, out _));
            Assert.AreEqual(0f, depleted, 0.001f);
            Assert.IsTrue(model.IsExhausted);

            Assert.IsFalse(model.TryUseStamina(10f, currentTime: 2.1f, isGodMode: false, out _, out bool changedEmpty), "Cannot consume when stamina is 0.");
            Assert.IsFalse(changedEmpty);

            Assert.IsTrue(model.TickStaminaRegen(1.0f, currentTime: 3.3f, regenDelay: 1.2f, out float afterRegen));
            Assert.AreEqual(25f, afterRegen, 0.001f);

            model.ApplyBuffModifiers(0, 0f, 0f, staminaModPercent: 0.20f, staminaRegenModPercent: 0f, isWellRestedActive: true, out _, out bool stamCapChanged);
            Assert.IsTrue(stamCapChanged);
            Assert.AreEqual(120f, model.MaxStamina, 0.01f);
            Assert.AreEqual(27.5f, model.StaminaRegenRate, 0.01f, "Well-rested bonus (+10%) should boost stamina regen.");

            Assert.IsTrue(model.TryRegenStamina(500f, out float clamped));
            Assert.AreEqual(120f, clamped, 0.001f);
        }

        [Test]
        public void M31b_PlayerVitalsModel_HungerThirstDecay_StarvationDehydrationPenalty_AndRecovery()
        {
            var model = new PlayerVitalsModel(maxHealth: 100, maxHunger: 100f, maxThirst: 100f);

            DecayTickResult smallTick = model.TickSurvivalDecay(1.0f, hungerDrainRate: 0.1f, thirstDrainRate: 0.1f, isGodMode: false);
            Assert.AreEqual(99.9f, smallTick.NewHunger, 0.001f);
            Assert.IsTrue(smallTick.ShouldNotifyHunger, "First tick from uninitialized notify state emits UI sync.");

            DecayTickResult subThresholdTick = model.TickSurvivalDecay(0.5f, hungerDrainRate: 0.1f, thirstDrainRate: 0.1f, isGodMode: false);
            Assert.IsFalse(subThresholdTick.ShouldNotifyHunger, "Sub-0.2 delta must suppress UI churn.");

            DecayTickResult emptyTick = model.TickSurvivalDecay(1000f, hungerDrainRate: 1f, thirstDrainRate: 1f, isGodMode: false);
            Assert.AreEqual(0f, emptyTick.NewHunger, 0.001f);
            Assert.AreEqual(0f, emptyTick.NewThirst, 0.001f);
            Assert.IsTrue(model.IsStarving);
            Assert.IsTrue(model.IsDehydrated);
            Assert.IsTrue(emptyTick.ShouldApplyEmptyPenalty);

            Assert.IsTrue(model.TryConsumeEmptyPenaltyInterval(true, currentTime: 0f, damageInterval: 3f));
            Assert.IsFalse(model.TryConsumeEmptyPenaltyInterval(true, currentTime: 1.5f, damageInterval: 3f));
            Assert.IsTrue(model.TryConsumeEmptyPenaltyInterval(true, currentTime: 3.1f, damageInterval: 3f));

            Assert.AreEqual(100f, model.Eat(250f), 0.001f);
            Assert.AreEqual(45f, model.Drink(45f), 0.001f);
            Assert.IsFalse(model.IsStarving);
            Assert.IsFalse(model.IsDehydrated);

            model.ApplyMitigatedDamage(100, false);
            Assert.IsTrue(model.IsDeadHandled);
            model.RestoreVitals(hp: 0, stamina: 150f, hunger: -5f, thirst: 200f);
            Assert.AreEqual(1, model.CurrentHealth, "RestoreVitals clamps HP >= 1.");
            Assert.IsFalse(model.IsDeadHandled);
            Assert.AreEqual(0f, model.CurrentHunger, 0.001f);
            Assert.AreEqual(100f, model.CurrentThirst, 0.001f);
        }

        [Test]
        public void M31b_PlayerVitalsModel_ActiveBuffLifecycle_ZeroGCTickExpire_AndSnapshotRoundTrip()
        {
            var model = new PlayerVitalsModel();
            var regenBuff = new BuffSnapshotData("Corn Stew", (int)BuffType.HealthRegenTick, 4f, 3.5f, 3.5f, "+4 HP/s");
            var maxHpBuff = new BuffSnapshotData("Root Soup", (int)BuffType.MaxHealthPercent, 0.20f, 10f, 10f, "+20% Max HP");

            model.ApplyOrRefreshBuff(in regenBuff);
            model.ApplyOrRefreshBuff(in maxHpBuff);
            Assert.AreEqual(2, model.ActiveBuffCount);
            Assert.AreEqual(0.20f, model.GetTotalBuffModifier(BuffType.MaxHealthPercent), 0.0001f);

            var refreshedMaxHp = new BuffSnapshotData("Root Soup II", (int)BuffType.MaxHealthPercent, 0.30f, 12f, 12f, "+30% Max HP");
            model.ApplyOrRefreshBuff(in refreshedMaxHp, replaceSameType: true);
            Assert.AreEqual(2, model.ActiveBuffCount);
            Assert.AreEqual(0.30f, model.GetTotalBuffModifier(BuffType.MaxHealthPercent), 0.0001f);

            model.TickActiveBuffs(1.1f, timeMultiplier: 2f, out int healTick1, out bool expired1);
            Assert.AreEqual(8, healTick1, "2.2s effective dt should fire 2 regen ticks of 4 HP.");
            Assert.IsFalse(expired1);

            var exported = new List<BuffSnapshotData>();
            model.ExportBuffSnapshots(exported);
            Assert.AreEqual(2, exported.Count);

            var savedDtos = new List<SavedActiveBuff>();
            for (int i = 0; i < exported.Count; i++)
            {
                savedDtos.Add(new SavedActiveBuff
                {
                    buffName = exported[i].BuffName,
                    buffType = exported[i].BuffType,
                    value = exported[i].Value,
                    duration = exported[i].Duration,
                    remainingDuration = exported[i].RemainingDuration,
                    description = exported[i].Description
                });
            }

            var restoredModel = new PlayerVitalsModel();
            var reimported = new List<BuffSnapshotData>();
            for (int i = 0; i < savedDtos.Count; i++)
            {
                SavedActiveBuff dto = savedDtos[i];
                reimported.Add(new BuffSnapshotData(dto.buffName, dto.buffType, dto.value, dto.duration, dto.remainingDuration, dto.description));
            }
            restoredModel.RestoreBuffSnapshots(reimported);
            Assert.AreEqual(2, restoredModel.ActiveBuffCount);
            Assert.AreEqual(0.30f, restoredModel.GetTotalBuffModifier(BuffType.MaxHealthPercent), 0.0001f);

            restoredModel.TickActiveBuffs(2.0f, timeMultiplier: 1f, out int healTick2, out bool expired2);
            Assert.AreEqual(8, healTick2, "2.0s step triggers regen ticks at t=1.0s and t=2.0s before expiring.");
            Assert.IsTrue(expired2);
            Assert.AreEqual(1, restoredModel.ActiveBuffCount);

            restoredModel.ClearAllBuffs();
            Assert.AreEqual(0, restoredModel.ActiveBuffCount);
        }

        [Test]
        public void M31b_PlayerStats_AggregateStaticSolidDipLspLinqGuard()
        {
            string playerDir = Path.Combine(ProjectRoot, "Assets/Scripts/Player");
            string modelPath = Path.Combine(ProjectRoot, "Assets/Scripts/Player/Core/PlayerVitalsModel.cs");
            string[] statsFiles = Directory.GetFiles(playerDir, "PlayerStats*.cs", SearchOption.TopDirectoryOnly);

            Assert.GreaterOrEqual(statsFiles.Length, 1, "Expected PlayerStats*.cs files.");
            Assert.IsTrue(File.Exists(modelPath), "Expected PlayerVitalsModel.cs.");
            Assert.IsTrue(typeof(IPlayerVitalsSnapshot).IsAssignableFrom(typeof(PlayerStats)), "PlayerStats must implement IPlayerVitalsSnapshot.");

            int totalLoc = 0;
            int totalInstances = 0;
            int totalSwitches = 0;
            int totalIsConcrete = 0;
            int totalCameraMain = 0;

            foreach (string file in statsFiles)
            {
                string src = File.ReadAllText(file);
                totalLoc += File.ReadAllLines(file).Length;
                totalInstances += Regex.Matches(src, @"\.Instance\b").Count;
                totalSwitches += Regex.Matches(src, @"\bswitch\s*\(").Count;
                totalIsConcrete += Regex.Matches(src, @"\bis\s+(?!null\b|not\b|true\b|false\b)[A-Z]\w*").Count;
                totalCameraMain += Regex.Matches(src, @"Camera\.main").Count;
                Assert.IsFalse(src.Contains("using System.Linq"), $"{Path.GetFileName(file)} must not import System.Linq.");
            }

            Assert.LessOrEqual(totalLoc, 700, $"Aggregate PlayerStats*.cs LOC ({totalLoc}) should be < baseline 798 (<= 700).");
            Assert.LessOrEqual(totalInstances, 8, $"Aggregate PlayerStats*.cs .Instance ({totalInstances}) must be <= 8 (baseline 24).");
            Assert.AreEqual(0, totalSwitches, "PlayerStats*.cs must have 0 switch statements.");
            Assert.AreEqual(0, totalIsConcrete, "PlayerStats*.cs must have 0 concrete 'is Type' checks (baseline 4).");
            Assert.AreEqual(0, totalCameraMain, "PlayerStats*.cs must have 0 Camera.main calls.");
            Assert.IsFalse(File.ReadAllText(modelPath).Contains("using System.Linq"), "PlayerVitalsModel.cs must not import System.Linq.");
        }
    }
}
