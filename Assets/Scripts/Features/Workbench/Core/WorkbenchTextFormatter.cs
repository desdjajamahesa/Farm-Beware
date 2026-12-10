using System;
using System.Text;

namespace FeaturesWorkbench.Core
{
    /// <summary>
    /// Stateless rich-text formatter helpers for Workbench UI cards, stat deltas, pip bars, and CTAs.
    /// </summary>
    public static class WorkbenchTextFormatter
    {
        private static readonly Func<int, string>[] LogisticsSpecFormatters =
        {
            static (int lv) => $"{EquipmentUpgradeEvaluator.GetKitchenSinkBatchSize(lv)} item / {EquipmentUpgradeEvaluator.GetKitchenSinkWashDuration(lv):0.#}s",
            static (int lv) => $"{EquipmentUpgradeEvaluator.GetKitchenStoveBurnerCount(lv)} Burners | {(int)MathF.Round(EquipmentUpgradeEvaluator.GetKitchenStoveDurationMultiplier(lv) * 100f)}% Time",
            static (int lv) => $"{EquipmentUpgradeEvaluator.GetWaterBottleMaxLiters(lv):0}L | {EquipmentUpgradeEvaluator.GetWaterBottleDailyRefills(lv)}x Refill/Day",
            static (int lv) => $"{EquipmentUpgradeEvaluator.GetPlantWatererMaxLiters(lv):0}L | {EquipmentUpgradeEvaluator.GetPlantWatererDailyRefills(lv)}x Well/Day",
            static (int lv) =>
            {
                int growthPct = lv * 2;
                int dropPct = lv == 1 ? 1 : (lv == 2 ? 3 : 6);
                return $"+{growthPct}% Growth | +{dropPct}% Drops";
            }
        };

        public static string BuildPipBar(int current, int max, string activeHex)
        {
            var sb = new StringBuilder(64);
            sb.Append("<color=").Append(activeHex).Append('>');
            for (int i = 1; i <= max; i++)
            {
                if (i == current + 1)
                {
                    sb.Append("</color><color=#2C3340>");
                }

                sb.Append(i <= current ? "# " : "□ ");
            }
            sb.Append("</color>");
            return sb.ToString();
        }

        public static string FormatGoldReserves(int currentGold)
        {
            return $"<color=#8A94A6>GOLD RESERVES</color>   <size=19><color=#FFD54F><b>{currentGold:N0} G</b></color></size>";
        }

        public static string FormatMaterialLedger(int roots, int shrapnel, int eyes, int cores, int cobs, int bosses)
        {
            return
                $"<color=#8A94A6>ROOTS:</color> <b>{roots}</b>   " +
                $"<color=#FFD54F>SHRAPNEL:</color> <b>{shrapnel}</b>   " +
                $"<color=#B388FF>EYE:</color> <b>{eyes}</b>   " +
                $"<color=#4FC3F7>COLOSSUS:</color> <b>{cores}</b>   " +
                $"<color=#FFD54F>COB:</color> <b>{cobs}</b>   " +
                $"<color=#FF8A65>BOSSES SLAIN:</color> <b>{bosses}</b>";
        }

        public static string FormatWeaponPipBar(int currentLevel, int maxLevel)
        {
            return $"{BuildPipBar(currentLevel, maxLevel, "#F5AE2E")}  <b>LV. {currentLevel:00} / {maxLevel:00}</b>";
        }

        public static string FormatWeaponStats(
            bool isRepeaterEquipped,
            bool hasWeapon,
            in WeaponPreviewSnapshot preview,
            SpecializationPath activeSpec,
            int specNodeLevel)
        {
            string weaponName = isRepeaterEquipped ? "Homestead Slingshot (Ranged)" : "Root Cleaver (Melee)";
            string statusBadge = hasWeapon
                ? "<color=#38C773>[READY FOR NIGHT BRAWL]</color>"
                : "<color=#FF5252>[NO WEAPON IN BAG]</color>";

            string dmgDelta = preview.IsMaxLevel
                ? $"<b>{preview.CurrentDamage}</b> <color=#38C773>(MAX +{preview.CurrentBonusPct:F0}%)</color>"
                : $"<b>{preview.CurrentDamage}</b> <color=#8A94A6>-></color> <color=#38C773><b>{preview.NextDamage}</b> (+{preview.NextBonusPct:F0}%)</color>";

            string kbDelta = preview.IsMaxLevel
                ? $"<b>{preview.CurrentKnockback:F1}m</b> <color=#38C773>(MAX)</color>"
                : $"<b>{preview.CurrentKnockback:F1}m</b> <color=#8A94A6>-></color> <color=#38C773><b>{preview.NextKnockback:F1}m</b></color>";

            DoctrineDisplayDescriptor desc = WorkbenchUpgradePresenter.GetDoctrineDescriptor(activeSpec);
            string activeSpecName = activeSpec == SpecializationPath.None
                ? $"<color={desc.AccentHex}>Uncommitted (Select Doctrine on Right)</color>"
                : $"<color={desc.AccentHex}>{desc.ShortName} Doctrine (Node {specNodeLevel}/6)</color>";

            return
                $"<size=17><b>{weaponName}</b></size>   {statusBadge}\n" +
                $"<color=#8A94A6>ATTACK POWER:</color> {dmgDelta}    <color=#8A94A6>IMPULSE:</color> {kbDelta}\n" +
                $"<color=#8A94A6>ACTIVE DOCTRINE:</color> {activeSpecName}";
        }

        public static string FormatWeaponUpgradeButton(in UpgradeValidationResult validation, int nextLevel)
        {
            if (validation.Status == UpgradeValidationStatus.MaxLevelReached)
            {
                return "[OK] MAXIMUM WEAPON CALIBRATION REACHED (LV. 10)";
            }

            if (validation.Status == UpgradeValidationStatus.MissingPrerequisiteItem)
            {
                return $"WEAPON REQUIRED IN BAG OR SLOT (TO LV. {nextLevel})";
            }

            if (validation.IsValid)
            {
                return $"[+] FORGE WEAPON CALIBRATION TO LV. {nextLevel}   [{validation.GoldCost:N0} GOLD]";
            }

            return $"LOCKED: FORGE TO LV. {nextLevel} [{validation.GoldCost:N0} G] — <color=#FF8A80>NEED {validation.GoldDeficit:N0} MORE GOLD</color>";
        }

        public static string FormatArmorPipBar(int currentLevel, int maxLevel)
        {
            return $"{BuildPipBar(currentLevel, maxLevel, "#3DD5F3")}  <b>LV. {currentLevel:00} / {maxLevel:00}</b>";
        }

        public static string FormatArmorStats(in ArmorPreviewSnapshot preview)
        {
            string mitDelta = preview.IsMaxLevel
                ? $"<b>{preview.CurrentPlatingPct:F0}%</b> <color=#38C773>(MAX PLATING)</color>"
                : $"<b>{preview.CurrentPlatingPct:F0}%</b> <color=#8A94A6>-></color> <color=#3DD5F3><b>{preview.NextPlatingPct:F0}%</b></color>";

            string effectiveLine = preview.HasEquippedGear
                ? $"<color=#38C773>EQUIPPED ({preview.EquippedPieceCount}/5):</color> +{preview.BonusHealth} HP | +{preview.BonusDefense} DEF | Total DR: <b>{preview.CurrentTotalDrPct:0.0}%</b> -> <color=#3DD5F3><b>{preview.NextTotalDrPct:0.0}%</b></color> | EHP: <b>{preview.EffectiveHp}</b>"
                : "<color=#FF8A80>NO ARMOR EQUIPPED:</color> Plating & Gear Defense stay inactive (0% DR) until you equip at least 1 piece.";

            return
                $"<size=17><b>Reinforced Homestead Plating</b></size>\n" +
                $"<color=#8A94A6>PLATING BONUS:</color> {mitDelta}   <color=#8A94A6>(MAX CAP: 32% AT LV.10)</color>\n" +
                $"{effectiveLine}";
        }

        public static string FormatArmorUpgradeButton(in UpgradeValidationResult validation, int nextLevel)
        {
            if (validation.Status == UpgradeValidationStatus.MaxLevelReached)
            {
                return "[OK] MAXIMUM ARMOR PLATING REACHED (LV. 10)";
            }

            if (validation.Status == UpgradeValidationStatus.MissingPrerequisiteItem)
            {
                return "ARMOR REQUIRED IN BAG OR SLOT (CRAFT OR BUY FIRST)";
            }

            if (validation.IsValid)
            {
                return $"[+] REINFORCE ARMOR PLATING TO LV. {nextLevel}   [{validation.GoldCost:N0} GOLD]";
            }

            return $"LOCKED: REINFORCE TO LV. {nextLevel} [{validation.GoldCost:N0} G] — <color=#FF8A80>NEED {validation.GoldDeficit:N0} MORE GOLD</color>";
        }

        public static string FormatSetSynergyMatrix(int equippedPieces)
        {
            string c2 = equippedPieces >= 2 ? "#38C773" : "#666E7A";
            string c4 = equippedPieces >= 4 ? "#38C773" : "#666E7A";
            string c5 = equippedPieces >= 5 ? "#38C773" : "#666E7A";

            return
                $"<b>SWEET POTATO COMBAT SET SYNERGY</b>   <color=#F5AE2E>[{equippedPieces} / 5 EQUIPPED]</color>\n\n" +
                $"<color={c2}>• <b>[2-PIECE BONUS]</b>  +10% Weapon Attack Speed {(equippedPieces >= 2 ? "(ACTIVE)" : "(LOCKED)")}</color>\n" +
                $"<color={c4}>• <b>[4-PIECE BONUS]</b>  +15% Phantom Dodge Counter Damage for 3.0s {(equippedPieces >= 4 ? "(ACTIVE)" : "(LOCKED)")}</color>\n" +
                $"<color={c5}>• <b>[5-PIECE CAPSTONE]</b>  Shadow Dash Cooldown Reset on Monster Kill {(equippedPieces >= 5 ? "(ACTIVE)" : "(LOCKED)")}</color>\n\n" +
                "<size=11><color=#8A94A6>TIP: Click 'EQUIP NOW' on any crafted piece on the right, or drag & drop in Tab Character Sheet.</color></size>";
        }

        public static string FormatBlueprintCardText(string slotLabel, string displayName, string statDesc, int goldCost, int ownedRoots, int matCount)
        {
            string rootColor = ownedRoots >= matCount ? "#38C773" : "#FF8A80";
            return
                $"<color=#8A94A6>[{slotLabel}]</color>  <b>{displayName}</b>\n" +
                $"<color=#B0B8C4>{statDesc}</color>\n" +
                $"<size=11><color=#FFD54F>{goldCost:N0} Gold</color> + <color={rootColor}>{ownedRoots}/{matCount} Mutated Roots</color></size>";
        }

        public static string FormatDoctrineHeader(SpecializationPath inspectedPath, SpecializationPath activePath, out string subHeader)
        {
            bool hasLockedPath = activePath != SpecializationPath.None;
            string inspectedDisplay = WorkbenchUpgradePresenter.GetPathDisplayName(inspectedPath);

            subHeader = hasLockedPath
                ? $"Active Doctrine: <color=#38C773><b>{activePath}</b></color>. Inspect another path to switch doctrines, or Reset Path (historical mastery achievements remain preserved)."
                : "Inspect all 6 nodes below. Committing to a Doctrine activates its 6-tier mastery ladder (you can switch or reset anytime).";

            return hasLockedPath
                ? $"<b>DOCTRINE TREE // {inspectedDisplay}</b>   <size=12><color=#38C773>[COMMITTED PATH: {activePath.ToString().ToUpperInvariant()}]</color></size>"
                : $"<b>DOCTRINE TREE INSPECTOR // {inspectedDisplay}</b>   <size=12><color=#F5AE2E>[UNCOMMITTED — PREVIEWING]</color></size>";
        }

        public static string FormatDoctrineNodeCard(
            in SpecializationNodeInfo info,
            string matName,
            int ownedMat,
            int bossKills,
            bool isUnlocked,
            bool isNextToUnlock,
            bool isLockedOtherPath)
        {
            string stateBadge;
            if (isUnlocked) stateBadge = "<color=#38C773><b>[UNLOCKED]</b></color>";
            else if (isNextToUnlock) stateBadge = "<color=#F5AE2E><b>[> NEXT NODE]</b></color>";
            else if (isLockedOtherPath) stateBadge = "<color=#666E7A>[PATH LOCKED]</color>";
            else stateBadge = "<color=#8A94A6>[PREVIEW]</color>";

            string reqText = $"{info.GoldCost:N0}G";
            if (!string.IsNullOrEmpty(info.RequiredMaterialId) && info.RequiredMaterialCount > 0)
            {
                string safeMatName = string.IsNullOrEmpty(matName) ? info.RequiredMaterialId : matName;
                string matCol = ownedMat >= info.RequiredMaterialCount ? "#38C773" : "#FF8A80";
                reqText += $" + <color={matCol}>{ownedMat}/{info.RequiredMaterialCount} {safeMatName}</color>";
            }

            if (info.IsUltimate && info.RequiredBossKills > 0)
            {
                string killCol = bossKills >= info.RequiredBossKills ? "#38C773" : "#FF8A80";
                reqText += $" + <color={killCol}>{bossKills}/{info.RequiredBossKills} Bosses</color>";
            }

            return
                $"<b>{info.Title}</b>   {stateBadge}\n" +
                $"<color=#4FC3F7>{info.EffectSummary}</color> — <color=#B0B8C4>{info.Description}</color>\n" +
                $"<size=11><color=#8A94A6>REQ:</color> {reqText}</size>";
        }

        public static string FormatCommitPathButton(
            SpecializationPath inspectedPath,
            in SpecializationNodeInfo node1,
            string matName,
            int currentGold,
            in UpgradeValidationResult validation)
        {
            if (validation.Status == UpgradeValidationStatus.MissingPrerequisiteItem)
            {
                return "WEAPON REQUIRED IN BAG OR SLOT TO COMMIT DOCTRINE";
            }

            string safeMatName = string.IsNullOrEmpty(matName)
                ? (!string.IsNullOrEmpty(node1.RequiredMaterialId) ? node1.RequiredMaterialId : "Materials")
                : matName;

            if (validation.Status == UpgradeValidationStatus.InsufficientMaterials)
            {
                return $"REQUIRES {node1.RequiredMaterialCount}x {safeMatName.ToUpperInvariant()} ({validation.OwnedMaterialCount}/{node1.RequiredMaterialCount}) TO COMMIT DOCTRINE";
            }

            if (validation.Status == UpgradeValidationStatus.InsufficientGold)
            {
                return $"REQUIRES {node1.GoldCost:N0} GOLD (HAVE {currentGold:N0} G) TO COMMIT DOCTRINE";
            }

            return $"* COMMIT TO {WorkbenchUpgradePresenter.GetPathDisplayName(inspectedPath)} & UNLOCK NODE 1 ({node1.GoldCost:N0} GOLD + {node1.RequiredMaterialCount}x {safeMatName})";
        }

        public static string FormatAdvanceSpecButton(
            in SpecializationNodeInfo nextNode,
            string matName,
            int bossKills,
            in UpgradeValidationResult validation)
        {
            if (validation.Status == UpgradeValidationStatus.MissingPrerequisiteItem)
            {
                return "WEAPON REQUIRED IN BAG OR SLOT TO ADVANCE DOCTRINE";
            }

            if (validation.Status == UpgradeValidationStatus.MaxLevelReached)
            {
                return "[OK] ULTIMATE DOCTRINE MASTERED (6 / 6 NODES UNLOCKED)";
            }

            string costDesc = $"{nextNode.GoldCost:N0}G";
            if (nextNode.RequiredMaterialCount > 0)
            {
                string safeMatName = string.IsNullOrEmpty(matName) ? nextNode.RequiredMaterialId : matName;
                costDesc += $" + {safeMatName} [{validation.OwnedMaterialCount}/{nextNode.RequiredMaterialCount}]";
            }

            if (nextNode.IsUltimate)
            {
                costDesc += $" + Boss Kills [{bossKills}/{nextNode.RequiredBossKills}]";
            }

            string prefix = validation.IsValid ? "[+] UNLOCK" : "LOCKED:";
            return $"{prefix} {nextNode.Title.ToUpperInvariant()}   [{costDesc}]";
        }

        public static string FormatSwitchSpecButton(
            SpecializationPath inspectedPath,
            in SpecializationNodeInfo node1,
            string matName,
            in UpgradeValidationResult validation)
        {
            if (validation.Status == UpgradeValidationStatus.MissingPrerequisiteItem)
            {
                return "WEAPON REQUIRED TO SWITCH DOCTRINE";
            }

            string safeMatName = string.IsNullOrEmpty(matName)
                ? (!string.IsNullOrEmpty(node1.RequiredMaterialId) ? node1.RequiredMaterialId : "Materials")
                : matName;

            if (validation.IsValid)
            {
                return $"<-> SWITCH TO {inspectedPath.ToString().ToUpperInvariant()} ({node1.GoldCost:N0}G + {node1.RequiredMaterialCount}x {safeMatName})";
            }

            return $"SWITCH LOCKED: NEED {node1.GoldCost:N0}G + {validation.OwnedMaterialCount}/{node1.RequiredMaterialCount} {safeMatName.ToUpperInvariant()}";
        }

        public static string FormatFarmlandStatus(int unlocked, int maxPlots, int nextCount, int cost, bool isMax, bool harvestMoon)
        {
            string hmBadge = harvestMoon ? "  <color=#FFD54F>[HARVEST MOON +25% GROWTH]</color>" : string.Empty;
            string deedLine = isMax ? "Max Capacity" : $"+2 Plots ({unlocked} -> {nextCount})";
            string costLine = isMax ? "—" : $"<color=#FFD54F><b>{cost:N0} G</b></color>";
            return
                $"<size=17><color=#38C773><b>HOMESTEAD & LAND DEEDS</b></color></size>{hmBadge}\n" +
                $"<color=#B0B8C4>Active Plots: <b>{unlocked} / {maxPlots}</b></color>\n\n" +
                $"<color=#8A94A6>NEXT DEED:</color> {deedLine}\n" +
                $"<color=#8A94A6>DEED COST:</color> {costLine}";
        }

        public static string FormatFarmlandTelemetry(int unlocked, int maxPlots)
        {
            string pips = BuildPipBar(unlocked, maxPlots, "#38C773");
            return
                $"<b>ARABLE CAPACITY</b>  {pips}  <b>{unlocked}/{maxPlots}</b>\n" +
                "<size=12><color=#8A94A6>Progressive Deed Curve: 8k / 20k / 45k / 85k / 140k G</color></size>";
        }

        public static string FormatFarmlandButton(in UpgradeValidationResult validation, int maxPlots)
        {
            if (validation.Status == UpgradeValidationStatus.MaxLevelReached)
            {
                return $"[OK] MAX FARMLAND ({maxPlots} / {maxPlots})";
            }

            return validation.IsValid
                ? $"[+] BUY LAND DEED (+2 PLOTS) [{validation.GoldCost:N0} G]"
                : $"LAND DEED [{validation.GoldCost:N0} G] (NEED {validation.GoldDeficit:N0} G)";
        }

        public static string FormatLogisticsSpecLine(int idx, int level)
        {
            if (idx < 0 || idx >= LogisticsSpecFormatters.Length)
            {
                return string.Empty;
            }

            return LogisticsSpecFormatters[idx](level);
        }

        public static string FormatLogisticsCard(string title, int level, int maxLevel, string specLine)
        {
            return
                $"<b>{title}</b>  <color=#FFD54F>Lv.{level}/{maxLevel}</color>\n" +
                $"<size=12><color=#B0B8C4>{specLine}</color></size>";
        }

        public static string FormatLogisticsButton(in UpgradeValidationResult validation)
        {
            if (validation.Status == UpgradeValidationStatus.MaxLevelReached)
            {
                return "MAX";
            }

            return validation.IsValid
                ? $"UPGRADE ({validation.GoldCost:N0} G)"
                : $"NEED {validation.GoldCost:N0} G";
        }

        public static string FormatOverdriveBanner(bool isOverdrive)
        {
            return isOverdrive
                ? "<size=18><color=#FFAB40><b>BIO-CATALYST NIGHT OVERDRIVE: ARMED FOR TONIGHT</b></color></size>\n" +
                  "<color=#FFE0B2>Nocturnal Soil Irrigator & Mutagenic Beacon are active. Crops will grow at 50% speed tonight and auto-purify!</color>"
                : "<size=18><color=#4FC3F7><b>REACTOR STANDBY // STANDARD NIGHT PROTOCOL</b></color></size>\n" +
                  "<color=#B0B8C4>Inject 2x Monster Bio-Materials to supercharge farm irrigation tonight in exchange for heightened monster aggression.</color>";
        }

        public static string FormatOverdriveTelemetry(int totalCatalysts, int requiredCatalysts)
        {
            return
                "<b>SYSTEMIC IMPACT COMPARISON (STANDARD NIGHT VS. OVERDRIVE NIGHT)</b>\n\n" +
                "• <color=#8A94A6>NOCTURNAL CROP GROWTH:</color>   0% (Paused at Night)   <color=#8A94A6>-></color>   <color=#38C773><b>50% Daytime Growth Speed All Night</b></color>\n\n" +
                "• <color=#8A94A6>HARVEST PURIFICATION:</color>    Dirty Crop (Needs Sink) <color=#8A94A6>-></color>   <color=#38C773><b>100% Clean Harvest Automatically</b></color>\n\n" +
                "• <color=#8A94A6>MONSTER GOLD BOUNTY:</color>     100% Base Gold         <color=#8A94A6>-></color>   <color=#FFD54F><b>125% Gold (+25% Bonus Bounty)</b></color>\n\n" +
                "• <color=#8A94A6>MATERIAL DROP RATE:</color>      Base Drop Chance       <color=#8A94A6>-></color>   <color=#FFD54F><b>+30% Flat Material Drop Chance</b></color>\n\n" +
                "• <color=#8A94A6>HAZARD ESCALATION:</color>       100% Monster Speed     <color=#8A94A6>-></color>   <color=#FF8A65><b>115% Monster Move Speed (+15% Threat)</b></color>\n\n" +
                $"<color=#8A94A6>AVAILABLE MONSTER BIO-MATERIALS IN BAG:</color> <b>{totalCatalysts}</b> <color=#8A94A6>(Requires {requiredCatalysts})</color>";
        }

        public static string FormatOverdriveButton(bool isOverdrive, bool canArm, int totalCatalysts, int requiredCatalysts)
        {
            if (isOverdrive)
            {
                return "[OK] BIO-CATALYST NIGHT OVERDRIVE IS ARMED";
            }

            return canArm
                ? $"INJECT {requiredCatalysts}x MONSTER MATERIALS & ARM NIGHT OVERDRIVE   [{totalCatalysts}/{requiredCatalysts} AVAILABLE]"
                : $"LOCKED: NEED {requiredCatalysts} MONSTER MATERIALS IN BAG   [{totalCatalysts}/{requiredCatalysts} AVAILABLE]";
        }

        public static string FormatSpecConfirmSwitchBody(SpecializationPath activeSpec, SpecializationPath targetSpec, in SpecializationNodeInfo node1)
        {
            return
                $"Switching from <b>{activeSpec}</b> resets active node progress to <b>Node 1</b> of <b>{targetSpec}</b> " +
                $"and consumes <b>{node1.GoldCost:N0} G</b> + <b>{node1.RequiredMaterialCount}x</b> required materials.\n\n" +
                "<color=#81C784>Historical mastery & Triple Threat achievement progress remain preserved.</color>";
        }

        public static string FormatSpecConfirmResetBody(SpecializationPath activeSpec)
        {
            return
                $"Resetting <b>{activeSpec}</b> clears your active specialization node level back to 0 so you can commit to another path.\n\n" +
                "<color=#81C784>Historical mastery & Triple Threat achievement progress remain preserved.</color>";
        }
    }
}
