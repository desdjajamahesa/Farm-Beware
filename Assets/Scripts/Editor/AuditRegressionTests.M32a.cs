using System;
using System.IO;
using System.Text.RegularExpressions;
using FeaturesCombat;
using FeaturesCombat.Core.PureLogic;
using NUnit.Framework;
using UnityEngine;

namespace FarmBeware.EditorTests
{
    [TestFixture]
    public class AuditRegressionTests_M32aEnemyBase
    {
        private static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        [Test]
        public void M32a_EnemyHealthAndPoiseController_DamageArmorMitigation_LethalClamp_PoiseStagger_AndPhaseTransition()
        {
            Assert.AreEqual(0, EnemyHealthAndPoiseController.CalculateArmorMitigatedDamage(0, 40));
            Assert.AreEqual(0, EnemyHealthAndPoiseController.CalculateArmorMitigatedDamage(-20, 40));
            Assert.AreEqual(1, EnemyHealthAndPoiseController.CalculateArmorMitigatedDamage(5, 100), "Minimum damage on positive hit must be 1.");
            Assert.AreEqual(20, EnemyHealthAndPoiseController.CalculateArmorMitigatedDamage(30, 40));

            var ctrl = new EnemyHealthAndPoiseController();
            ctrl.ConfigureRuntimeStats(maxHealth: 200, currentHealth: 200, armor: 40, originalArmor: 40);
            ctrl.InitializePoise(maxPoise: 50f, regenRate: 10f, regenDelay: 2f, hasInnateSuperArmor: false);
            Assert.AreEqual(1, ctrl.CurrentPhase);

            EnemyDamageResult hit1 = ctrl.ApplyDamage(
                rawDamage: 120,
                explicitPoiseDamage: 60f,
                explicitImpulse: 2.2f,
                hitDirectionMagnitude: 1f,
                isUnstaggerable: false,
                isPerformingSkill: true,
                isBurrowed: false,
                evictTokenOnStagger: true,
                isBoss: true);

            Assert.AreEqual(110, hit1.EffectiveDamage);
            Assert.AreEqual(90, hit1.NewHealth);
            Assert.IsFalse(hit1.Killed);
            Assert.IsTrue(hit1.PoiseBroken);
            Assert.AreEqual(StaggerTier.Knockdown, hit1.StaggerTier);
            Assert.IsTrue(hit1.ShouldInterruptSkill);
            Assert.IsTrue(hit1.ShouldEvictToken);
            Assert.IsTrue(hit1.PhaseChanged, "Dropping boss below 50% HP must transition phase 1 -> 2.");
            Assert.AreEqual(2, hit1.NewPhase);

            EnemyDamageResult killHit = ctrl.ApplyDamage(9999, 0f, 0f, 0f, false, false, false, true, true);
            Assert.IsTrue(killHit.Killed);
            Assert.AreEqual(0, ctrl.CurrentHealth);
            Assert.IsTrue(ctrl.IsDead);

            EnemyDamageResult postDeadHit = ctrl.ApplyDamage(50, 10f, 1f, 1f, false, false, false, true, true);
            Assert.AreEqual(0, postDeadHit.EffectiveDamage);
        }

        [Test]
        public void M32a_EnemyArchetypeCatalog_ZeroGCSkillCooldown_DistanceEligibility_AndScaleDispatch()
        {
            foreach (EnemyType type in Enum.GetValues(typeof(EnemyType)))
            {
                EnemyArchetypeSpec spec = EnemyArchetypeCatalog.GetSpec(type);
                Assert.AreEqual(type, spec.Type);
                Assert.Greater(EnemyArchetypeCatalog.GetSkillCooldown(type), 0f);
                Assert.Greater(EnemyArchetypeCatalog.GetDefaultScale(type).sqrMagnitude, 0.1f);
            }

            Assert.IsFalse(EnemyArchetypeCatalog.CanExecuteSkillAtDistance(EnemyType.TuberMaw, 1.5f), "TuberMaw gap-closer requires >= 2.5m.");
            Assert.IsTrue(EnemyArchetypeCatalog.CanExecuteSkillAtDistance(EnemyType.TuberMaw, 5.0f));
            Assert.IsTrue(EnemyArchetypeCatalog.CanExecuteSkillAtDistance(EnemyType.TaroColossus, 6.5f));
            Assert.IsFalse(EnemyArchetypeCatalog.CanExecuteSkillAtDistance(EnemyType.TaroColossus, 9.0f));
            Assert.IsTrue(EnemyArchetypeCatalog.IsRangedArchetype(EnemyType.CornMusketeer));
            Assert.IsTrue(EnemyArchetypeCatalog.IsRangedArchetype(EnemyType.TheRanger));
            Assert.IsTrue(EnemyArchetypeCatalog.IsDefensiveSkillArchetype(EnemyType.TaroBrute));
            Assert.AreEqual(10f, EnemyArchetypeCatalog.SanitizeAttackRange(EnemyType.TheRanger, 4f), 0.001f);
            Assert.AreEqual(1.5f, EnemyArchetypeCatalog.SanitizeAttackRange(EnemyType.TuberMaw, 5f), 0.001f);
        }

        [Test]
        public void M32a_EnemyHealthAndPoiseController_ResetForPool_ClearsAllResidualCombatState()
        {
            var ctrl = new EnemyHealthAndPoiseController();
            ctrl.CaptureBaseStats(EnemyType.CyclopsTuberMaw, maxHealth: 600, armor: 40, contactDamage: 30, minGold: 700, maxGold: 1000);
            ctrl.ConfigureRuntimeStats(maxHealth: 600, currentHealth: 600, armor: 40, originalArmor: 40);
            ctrl.InitializePoise(160f, 25f, 3.2f, true);

            EnemyDayScaleResult day5 = ctrl.ApplyDayScaling(healthMult: 4.0f, armorMult: 1.75f, damageMult: 2.15f, goldMult: 2.0f);
            Assert.AreEqual(2400, day5.ScaledMaxHealth);
            ctrl.TryApplyEliteSurge(isBoss: false);
            Assert.IsTrue(ctrl.IsEliteSurge);

            ctrl.TickTimers(20f);
            Assert.IsTrue(ctrl.IsSkillReady(15f));
            ctrl.ApplyDamage(3000, 300f, 2.5f, 1f, false, false, false, true, isBoss: true);
            Assert.AreEqual(2, ctrl.CurrentPhase);

            EnemyDayScaleResult pooledReset = ctrl.ResetForPool(EnemyType.CyclopsTuberMaw, 160f, 25f, 3.2f, true);
            Assert.IsFalse(ctrl.IsEliteSurge, "ResetForPool must clear IsEliteSurge.");
            Assert.AreEqual(1, ctrl.CurrentPhase, "ResetForPool must reset boss phase to 1.");
            Assert.AreEqual(0f, ctrl.SkillCooldownTimer, 0.0001f, "ResetForPool must clear residual skill cooldown.");
            Assert.AreEqual(1.0f, ctrl.DayDamageScale, 0.0001f, "ResetForPool must reset day damage multiplier.");
            Assert.AreEqual(600, ctrl.MaxHealth, "ResetForPool must restore unscaled base maxHealth.");
            Assert.AreEqual(600, ctrl.CurrentHealth);
            Assert.AreEqual(40, pooledReset.ScaledArmor);
            Assert.IsFalse(ctrl.Poise.IsStaggered, "ResetForPool must clear residual stagger state.");
            Assert.AreEqual(160f, ctrl.Poise.CurrentPoise, 0.01f);
        }

        [Test]
        public void M32a_EnemyBase_AggregateStaticSolidDipOcpHotPathLinqGuard()
        {
            string enemyDir = Path.Combine(ProjectRoot, "Assets/Scripts/Features/Combat/Enemy");
            string catalogPath = Path.Combine(ProjectRoot, "Assets/Scripts/Features/Combat/Core/PureLogic/EnemyArchetypeCatalog.cs");
            string ctrlPath = Path.Combine(ProjectRoot, "Assets/Scripts/Features/Combat/Core/PureLogic/EnemyHealthAndPoiseController.cs");
            string[] enemyFiles = Directory.GetFiles(enemyDir, "EnemyBase*.cs", SearchOption.TopDirectoryOnly);

            Assert.AreEqual(2, enemyFiles.Length, "Expected 2 EnemyBase*.cs files.");
            Assert.IsTrue(File.Exists(catalogPath), "Expected EnemyArchetypeCatalog.cs.");
            Assert.IsTrue(File.Exists(ctrlPath), "Expected EnemyHealthAndPoiseController.cs.");

            int totalLoc = 0;
            int totalInstances = 0;
            int totalSwitches = 0;
            int totalCases = 0;
            int totalIsConcrete = 0;
            int totalCameraMain = 0;
            int totalUnsafeCoalesce = 0;

            foreach (string file in enemyFiles)
            {
                string src = File.ReadAllText(file);
                totalLoc += File.ReadAllLines(file).Length;
                totalInstances += Regex.Matches(src, @"\.Instance\b").Count;
                totalSwitches += Regex.Matches(src, @"\bswitch\s*\(").Count;
                totalCases += Regex.Matches(src, @"\bcase\s+").Count;
                totalIsConcrete += Regex.Matches(src, @"\bis\s+(?!null\b|not\b|true\b|false\b)[A-Z]\w*").Count;
                totalCameraMain += Regex.Matches(src, @"Camera\.main").Count;
                totalUnsafeCoalesce += Regex.Matches(src, @"GetComponent<[^>]+>\(\)\s*\?\?").Count;
                Assert.IsFalse(src.Contains("using System.Linq"), $"{Path.GetFileName(file)} must not import System.Linq.");
            }

            Assert.LessOrEqual(totalLoc, 2250, $"Aggregate EnemyBase*.cs LOC ({totalLoc}) must decrease substantially from baseline 2,585.");
            Assert.LessOrEqual(totalInstances, 10, $"Aggregate EnemyBase*.cs .Instance ({totalInstances}) must be <= 10 (baseline 86).");
            Assert.AreEqual(0, totalSwitches, "EnemyBase*.cs must have 0 switch statements.");
            Assert.AreEqual(0, totalCases, "EnemyBase*.cs must have 0 case labels.");
            Assert.AreEqual(0, totalIsConcrete, "EnemyBase*.cs must have 0 concrete 'is Type' checks.");
            Assert.AreEqual(0, totalCameraMain, "EnemyBase*.cs must have 0 Camera.main calls.");
            Assert.AreEqual(0, totalUnsafeCoalesce, "EnemyBase*.cs must have 0 UNT0007 'GetComponent<T>() ??' expressions.");
            Assert.IsFalse(File.ReadAllText(catalogPath).Contains("using System.Linq"));
            Assert.IsFalse(File.ReadAllText(ctrlPath).Contains("using System.Linq"));
        }
    }
}
