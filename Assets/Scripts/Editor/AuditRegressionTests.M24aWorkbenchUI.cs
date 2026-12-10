using System.IO;
using System.Text.RegularExpressions;
using FarmBeware.Core.Runtime;
using FeaturesWorkbench.Core;
using NUnit.Framework;
using UnityEngine;

namespace FarmBeware.EditorTests
{
    [TestFixture]
    public class AuditRegressionTests_M24aWorkbenchUI
    {
        private static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        [Test]
        public void M24a_Presenter_WeaponAndArmorUpgradeValidation()
        {
            // Weapon base upgrade validation
            UpgradeValidationResult missingWeapon = WorkbenchUpgradePresenter.ValidateWeaponBaseUpgrade(1, hasWeapon: false, nextCost: 300, currentGold: 5000);
            Assert.AreEqual(UpgradeValidationStatus.MissingPrerequisiteItem, missingWeapon.Status);
            Assert.IsFalse(missingWeapon.IsValid);

            UpgradeValidationResult lowGoldWeapon = WorkbenchUpgradePresenter.ValidateWeaponBaseUpgrade(2, hasWeapon: true, nextCost: 600, currentGold: 450);
            Assert.AreEqual(UpgradeValidationStatus.InsufficientGold, lowGoldWeapon.Status);
            Assert.AreEqual(150, lowGoldWeapon.GoldDeficit);

            UpgradeValidationResult okWeapon = WorkbenchUpgradePresenter.ValidateWeaponBaseUpgrade(1, hasWeapon: true, nextCost: 300, currentGold: 300);
            Assert.IsTrue(okWeapon.IsValid);

            UpgradeValidationResult maxWeapon = WorkbenchUpgradePresenter.ValidateWeaponBaseUpgrade(EquipmentUpgradeEvaluator.MaxWeaponLevel, hasWeapon: true, nextCost: 0, currentGold: 999999);
            Assert.AreEqual(UpgradeValidationStatus.MaxLevelReached, maxWeapon.Status);

            // Armor plating validation
            UpgradeValidationResult missingArmor = WorkbenchUpgradePresenter.ValidateArmorBaseUpgrade(1, hasArmor: false, nextCost: 400, currentGold: 5000);
            Assert.AreEqual(UpgradeValidationStatus.MissingPrerequisiteItem, missingArmor.Status);

            UpgradeValidationResult maxArmor = WorkbenchUpgradePresenter.ValidateArmorBaseUpgrade(EquipmentUpgradeEvaluator.MaxArmorLevel, hasArmor: true, nextCost: 0, currentGold: 999999);
            Assert.AreEqual(UpgradeValidationStatus.MaxLevelReached, maxArmor.Status);

            UpgradeValidationResult okArmor = WorkbenchUpgradePresenter.ValidateArmorBaseUpgrade(1, hasArmor: true, nextCost: 400, currentGold: 500);
            Assert.IsTrue(okArmor.IsValid);
        }

        [Test]
        public void M24a_Presenter_WeaponAndArmorStatDeltaPreviewAndFormatting()
        {
            WeaponPreviewSnapshot wLv1 = WorkbenchUpgradePresenter.ComputeWeaponPreview(1, 25, 7f, cornPathUnlocked: false, taroPathUnlocked: false);
            Assert.AreEqual(1, wLv1.CurrentLevel);
            Assert.AreEqual(2, wLv1.NextLevel);
            Assert.IsFalse(wLv1.IsMaxLevel);
            Assert.AreEqual(29, wLv1.NextDamage); // 25 * 1.15 = 28.75 -> 29
            Assert.AreEqual(15f, wLv1.NextBonusPct, 0.01f);
            Assert.AreEqual(7.75f, wLv1.NextKnockback, 0.001f);

            WeaponPreviewSnapshot wCornTaro = WorkbenchUpgradePresenter.ComputeWeaponPreview(1, 31, 10.5f, cornPathUnlocked: true, taroPathUnlocked: true);
            Assert.AreEqual(36, wCornTaro.NextDamage); // round(29 * 1.25) = 36
            Assert.AreEqual(7.75f * 1.5f, wCornTaro.NextKnockback, 0.001f);

            ArmorStatSnapshot emptySnap = default;
            ArmorPreviewSnapshot aNoGear = WorkbenchUpgradePresenter.ComputeArmorPreview(1, in emptySnap, 0f);
            Assert.IsFalse(aNoGear.HasEquippedGear);
            Assert.AreEqual(0f, aNoGear.CurrentTotalDrPct, 0.001f);
            StringAssert.Contains("NO ARMOR EQUIPPED", WorkbenchTextFormatter.FormatArmorStats(in aNoGear));

            var equippedSnap = new ArmorStatSnapshot(
                equippedArmorPieceCount: 2,
                bonusHealth: 50,
                bonusDefense: 40,
                gearDefenseMitigationRatio: 0.5f,
                platingMitigationRatio: 0.02f,
                totalMitigationRatio: 0.51f,
                bonusMoveSpeed: 0f,
                gearAttackSpeed: 0f,
                setAttackSpeed: 0.1f,
                totalAttackSpeed: 0.1f,
                bonusCriticalChance: 0f,
                setBonus: new SetBonusState(2, 0.1f, 0f, false));
            ArmorPreviewSnapshot aGeared = WorkbenchUpgradePresenter.ComputeArmorPreview(2, in equippedSnap, 0.02f);
            Assert.IsTrue(aGeared.HasEquippedGear);
            Assert.AreEqual(2, aGeared.EquippedPieceCount);
            Assert.Greater(aGeared.NextTotalDrPct, aGeared.CurrentTotalDrPct);
            Assert.Greater(aGeared.EffectiveHp, 150);

            StringAssert.Contains("# # ", WorkbenchTextFormatter.FormatWeaponPipBar(2, 10));
            StringAssert.Contains("MAXIMUM WEAPON CALIBRATION", WorkbenchTextFormatter.FormatWeaponUpgradeButton(
                WorkbenchUpgradePresenter.ValidateWeaponBaseUpgrade(10, true, 0, 999999), 10));
            Assert.AreEqual("THE WAY OF SWEET POTATO", WorkbenchUpgradePresenter.GetPathDisplayName(SpecializationPath.SweetPotato));
        }

        [Test]
        public void M24a_Presenter_SpecializationAndCraftAtomicityGuards()
        {
            // Node 6 Ultimate requires mats + gold + 5 boss kills
            UpgradeValidationResult missingMat = WorkbenchUpgradePresenter.ValidateSpecializationNode(
                SpecializationPath.Taro, 6, hasWeapon: true, currentGold: 200000, ownedMaterialCount: 2, totalBossesDefeated: 10);
            Assert.AreEqual(UpgradeValidationStatus.InsufficientMaterials, missingMat.Status);

            UpgradeValidationResult missingBossKills = WorkbenchUpgradePresenter.ValidateSpecializationNode(
                SpecializationPath.Taro, 6, hasWeapon: true, currentGold: 200000, ownedMaterialCount: 3, totalBossesDefeated: 4);
            Assert.AreEqual(UpgradeValidationStatus.InsufficientBossKills, missingBossKills.Status);

            UpgradeValidationResult validUlt = WorkbenchUpgradePresenter.ValidateSpecializationNode(
                SpecializationPath.Taro, 6, hasWeapon: true, currentGold: 100000, ownedMaterialCount: 3, totalBossesDefeated: 5);
            Assert.IsTrue(validUlt.IsValid);

            // Craft atomicity guard: missing gold OR missing materials must block before mutation
            Assert.AreEqual(UpgradeValidationStatus.InsufficientGold,
                WorkbenchUpgradePresenter.ValidateCraft(3000, 2999, 5, 10, hasValidDependencies: true).Status);
            Assert.AreEqual(UpgradeValidationStatus.InsufficientMaterials,
                WorkbenchUpgradePresenter.ValidateCraft(3000, 5000, 5, 4, hasValidDependencies: true).Status);
            Assert.IsTrue(WorkbenchUpgradePresenter.ValidateCraft(3000, 3000, 5, 5, hasValidDependencies: true).IsValid);

            EquipmentItemData eq = null;
            ToolItemData cleaver = null;
            try
            {
                eq = ScriptableObject.CreateInstance<EquipmentItemData>();
                eq.slotType = EquipmentSlotType.Boots;
                Assert.IsTrue(WorkbenchUpgradePresenter.TryResolveAutoEquipSlot(eq, out EquipmentSlotType eqSlot));
                Assert.AreEqual(EquipmentSlotType.Boots, eqSlot);

                cleaver = ScriptableObject.CreateInstance<ToolItemData>();
                cleaver.itemId = "tool_weapon_root_cleaver";
                Assert.IsTrue(WorkbenchUpgradePresenter.TryResolveAutoEquipSlot(cleaver, out EquipmentSlotType wepSlot));
                Assert.AreEqual(EquipmentSlotType.MainWeapon, wepSlot);
            }
            finally
            {
                if (eq != null) Object.DestroyImmediate(eq);
                if (cleaver != null) Object.DestroyImmediate(cleaver);
            }
        }

        [Test]
        public void M24a_WorkbenchUI_StaticSolidAndLayoutHygieneGuard()
        {
            string wbPath = Path.Combine(ProjectRoot, "Assets/Scripts/Features/Workbench/UI/WorkbenchUI.cs");
            string layoutPath = Path.Combine(ProjectRoot, "Assets/Scripts/Features/Workbench/UI/WorkbenchUI.Layout.cs");
            Assert.IsTrue(File.Exists(wbPath), "WorkbenchUI.cs not found.");
            Assert.IsTrue(File.Exists(layoutPath), "WorkbenchUI.Layout.cs not found.");

            string wbSrc = File.ReadAllText(wbPath);
            string layoutSrc = File.ReadAllText(layoutPath);
            int wbLoc = File.ReadAllLines(wbPath).Length;
            int layoutLoc = File.ReadAllLines(layoutPath).Length;

            Assert.LessOrEqual(wbLoc, 1360, $"WorkbenchUI.cs LOC must drop meaningfully from 1,741 (<=1360); actual={wbLoc}.");
            Assert.LessOrEqual(layoutLoc, 560, $"WorkbenchUI.Layout.cs must remain lean (<=560); actual={layoutLoc}.");
            Assert.IsFalse(Regex.IsMatch(wbSrc, @"\busing\s+System\.Linq\s*;"), "WorkbenchUI.cs must not import System.Linq.");
            Assert.IsFalse(Regex.IsMatch(layoutSrc, @"\busing\s+System\.Linq\s*;"), "WorkbenchUI.Layout.cs must not import System.Linq.");

            int switchCount = Regex.Matches(wbSrc, @"\bswitch\s*\(|\s+switch\b").Count + Regex.Matches(layoutSrc, @"\bswitch\s*\(|\s+switch\b").Count;
            Assert.AreEqual(0, switchCount, "WorkbenchUI partial files must contain 0 switch statements/expressions.");

            int concreteItemChecks = Regex.Matches(wbSrc, @"\bis\s+[A-Z]\w*Data\b").Count;
            Assert.AreEqual(0, concreteItemChecks, $"WorkbenchUI.cs must contain 0 scattered is *Data checks; actual={concreteItemChecks}.");

            int instanceCount = Regex.Matches(wbSrc, @"\.Instance\b").Count;
            Assert.LessOrEqual(instanceCount, 8, $"WorkbenchUI.cs .Instance refs must stay <=8 (down from 19); actual={instanceCount}.");
        }
    }
}
