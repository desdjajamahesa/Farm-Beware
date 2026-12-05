# MVP Version Guideline V0.1 — Sync Status & Required Changes

> **Updated Notion Source**: [`MVP Version Guideline V0 1 3d697560e11a80f8b396d0dcc1cfbc28.md`](MVP%20Version%20Guideline%20V0.1/MVP%20Version%20Guideline%20V0%201%203d697560e11a80f8b396d0dcc1cfbc28.md) (preserved unmodified to avoid future Notion export collisions)  
> **Codebase Baseline**: `Alpha 0.3.0` dev branch (`Rafi-branch`, **55/55** consolidated EditMode audit tests passing; `ProjectSettings.asset` `bundleVersion: 0.2.2`)  
> **Last Audited**: `2026-12-05`

---

## 1. Summary of Changes in the Updated Guideline

Comparing the newly exported `Docs/MVP Version Guideline V0.1` directory against the prior repository baseline (`HEAD`):

1. **Night Food Carry, Cooldown & Buff Stacking Rule** (`Line 318`):
   - **Previous**: `Only 3 food slots can be carried into the night.`
   - **Updated**: `Only 3 food slots can be carried into the night (bring as much as you like but there is 3s delay before using another one, the food buffs dont stack → player constantly have to use the food again in mid fight)`
2. **New Animation Reference Sketch** (`Lines 384–386`):
   - Added **1. Hit by Monster** (`1000281800.jpg`) under `# Frame`.
3. **Brand-New MVP Storyline — 100-Day "Greenhollow & Heartroot" Arc** (`Lines 388–423`):
   - Replaces the previous 5-day *NexaPhyto Bio-Hazard* (`Ucup`, `Lot 417-B`, `Valve #09`) overview with a **100-day campaign** centered on grandfather's abandoned farm in **Greenhollow**, radiation-mutated soil/flora, the underground **Heartroot**, and repairing the damaged **Heartroot Regulator**.
   - **10 Story Arcs & Milestones (Days 1–100)**:
     - Days 1–10 (*The Return*, Sweet Potato monsters) → Days 11–20 (*The Corrupted Soil*, Taro monsters, grandfather's research) → Days 21–30 (*The Three Seeds*, Corn monsters) → Days 31–40 (*The First Guardian*, defeat **Cyclops Tuber Maw** on Day 40) → Days 41–50 (*The Underground*, discover **Heartroot** on Day 50) → Days 51–60 (*The Broken Regulator*, Day 60) → Days 61–70 (*The Colossus*, defeat **Taro Colossus** on Day 70) → Days 71–80 (*The Deepening Corruption*, Day 80) → Days 81–90 (*The Final Preparation*, Day 90) → Days 91–100 (*The Last Harvest*, defeat **The Ranger** & stabilize Heartroot on Day 100).
4. **Brand-New Achievements System — 74 Achievements Across 8 Categories** (`Lines 425–541`):
   - **Farming** (`10`), **Economy** (`8`), **Cooking** (`8`), **Combat** (`12`), **Boss** (`7`), **Weapon & Upgrade** (`9`), **Survival & Day Progression** (`12`, built around the 100-day target), and **Special** (`8`).
   - Explicit milestone rewards listed for *First Harvest* (`+2k golds`), *Green Thumb* (`+10k golds`), and *Master Farmer* (`+200k golds & 1 unque cosmetic`).
5. **Notion Re-Export Folder & Side-Effect Overwrites**:
   - Subfolder reverted from `MVP Version Guideline V0.1/` to `MVP Version Guideline V0 1/` and root file renamed to `MVP Version Guideline V0 1 3d697560e11a80f8b396d0dcc1cfbc28.md`.
   - `The way of Sweet Potato/Ultimate Specialization (Underground Predator) 40b97560e11a80e2adaad7635b05703a.md` was omitted from the new export (its row remains in [`The way of Sweet Potato` CSV](MVP%20Version%20Guideline%20V0.1/MVP%20Version%20Guideline%20V0%201/The%20way%20of%20Sweet%20Potato%2040b97560e11a80e9bcdbc9b6dd450fbb.csv)).
   - Local repo additions (`Status: Implemented (MVP V0.1 — Pending QA V0.3.0 Retest)` and the calibrated `1-3` crop drop / Clean vs. Dirty / Order Board `1.2x` notes) were overwritten by Notion defaults.

---

## 2. Required Code & System Changes (Gap Analysis vs Current `V0.3.0`)

| Area | Updated Guideline Requirement | Current `V0.3.0` Implementation | Required Action |
|---|---|---|---|
| **Night Food Limit** | Parenthetical rule states *"bring as much as you like"* (contradicting *"Only 3 food slots..."* prefix on the same line) | **Task 1 Verified (`55/55`)**: Removed `EnforceNightFoodLimit()` cap in `NightBrawlManager` so unlimited food slots carry into night; updated `DayActivityTimelineManager` text | Done |
| **Food Consumption Delay** | **3s delay** before using another food item | **Task 1 Verified (`55/55`)**: Added Pure-C# `FoodConsumptionCooldown` (`3.0s`) and `InventoryComponent.TryUseItem()` gate (keeping `Bottle of Water` exempt) + `PlayerStanceManager` return propagation | Done |
| **Non-Stacking Food Buffs** | *"the food buffs dont stack → player constantly have to use the food again in mid fight"* | **Task 1 Verified (`55/55`)**: `PlayerBuffManager.ApplyBuffs()` clears active buffs before applying newly eaten dish's buffs (`1` food buff bundle active at a time); `ApplyBuff()` overwrites matching `BuffType` | Done |
| **100-Day Storyline** | **Greenhollow / Heartroot / Regulator** 100-day campaign (`Day 40` Cyclops, `Day 70` Colossus, `Day 100` Ranger) | **Task 7 Verified (`55/55`)**: `StorylineEngine.GetArcChapterForDay` maps Days 1–100 into 10 story arcs; `StoryDatabase.cs` migrated cleanly to **Greenhollow & Heartroot** (10 collectible journals, 11 main story milestone beats, Days 40/70/100 boss triggers, & `D100_VICTORY -> EPILOGUE_STATS`); `StorylineManager.cs` adds `SyncDayProgress`, milestone QuestLog objectives, Arc 10 Days 91–100 crimson corruption sky, and Day 100 completion; `StorylineSandboxDebugger.cs` updated for Days 1–100 (`Test_HundredDayGreenhollowStoryline_MilestonesJournalsAndObjectives_Audit`) | Done |
| **100-Day Wave & Economy Scaling** | Storyline & Survival Achievements span **Days 1–100** (up to 500 total waves) | **Task 6 Verified (`55/55`)**: `WaveProgressionEngine` switched to `WaveCampaignMode.HundredDayGreenhollow` default (retaining `WaveCampaignMode.FiveDayMvp` preset), ramping 1→5→6 waves/night to **500** cumulative waves by Day 100, gating enemy families across arcs (`1–10` TuberMaw, `11–20` +TaroBrute, `21+` +CornMusketeer) with bosses on **Days 40 / 70 / 100**, and non-compounding `EnemyDayScalingEvaluator` HP/DMG/Armor/Gold multipliers applied in `EnemyBase` & `NightBrawlManager` | Done *(Economy balance docs reflect 5-day MVP baseline; gameplay wave scaling 1–100 complete)* |
| **Achievements System** | **74 Achievements** across 8 categories with gold/cosmetic rewards and persistence | **Tasks 3–5 Verified (`55/55`)**: Pure-C# `AchievementDatabase` (74 entries), `AchievementEngine` + `AchievementEngine.Rules`, `AchievementViewAggregator`, `AchievementsUI` (`WoodenBoard_TwoColumn` modal `[K]`, 74 pooled rows, category/state filters), `AchievementToastUI` (FIFO top-right toast), `FoodAchievementClassifier`, `AchievementTelemetryHooks`, `AchievementManager` idempotent Gold/Cosmetic payouts, and `GameSaveData` / `SaveSystemManager` persistence | Done |
| **Hit-by-Monster Reaction** | New `1. Hit by Monster` sketch (`1000281800.jpg`) | **Task 2 Verified (`55/55`)**: Added `DefenseEvaluator.ShouldTriggerHitReaction()` and updated `PlayerStats` to trigger `HitReact` on all non-lethal monster hits (`> 0 DMG`), while keeping Super Armor, active attack, and starvation/dehydration (`isCombatHit: false`) guards | Done |

---

## 3. Resolved Design Decisions (Tasks 1–7 Complete)

1. **5-Day MVP vs 100-Day Campaign Scope (Resolved)**: Default progression switched to the **100-Day *Greenhollow & Heartroot* Campaign** across both wave progression (`WaveCampaignMode.HundredDayGreenhollow`, Days 40 / 70 / 100 bosses, 500 cumulative waves) and narrative (`StoryDatabase`, `StorylineManager`, 10 arcs, 11 milestones), while preserving `WaveCampaignMode.FiveDayMvp` as an explicit preset for fast smoke testing.
2. **Food Carry Cap Contradiction (Resolved)**: Unlimited food carry into Night Brawl enabled with `3.0s` food cooldown (`FoodConsumptionCooldown`, `Bottle of Water` exempt) and non-stacking dish buff replacement (`PlayerBuffManager`).
3. **Achievement Catalog Deduplication & Rewards (Resolved)**: All 74 achievements implemented in `AchievementDatabase` across 8 categories; Gold payouts (`+2,000 G`, `+10,000 G`, `+200,000 G`) and cosmetic Wardrobe Vest reward (`vest_master_farmer`) wired idempotently via `AchievementEngine`.

---

## 4. Calibrated `V0.3.0` Systems Already Ahead of Inline Guideline Text

The following systems are calibrated against the Notion sub-CSVs and verified in [`GAME_STATS_REFERENCE.md`](GAME_STATS_REFERENCE.md) (**55/55 Passed** in the consolidated EditMode suite covering Tasks 1–7):

- **Crop Pricing & Washing**: `1–3` Dirty crops/plot; Clean prices `375–500 G` (Sweet Potato) and `700–900 G` (Taro/Corn), `50%` Dirty discount, `1:1` Kitchen Sink washing (`10 s/item`), and Outdoor `OrderBoard` `1.2×` Clean-only payout.
- **Cooking Recipes & Bottle Cost**: All 9 recipes calibrated to the [`Food buff` CSV](MVP%20Version%20Guideline%20V0.1/MVP%20Version%20Guideline%20V0%201/Food%20buff%203da97560e11a808da4dfde70b8c9607a.csv) (`90s–420s` cook times, `120s` battle buffs `+8%/+10%/+12%`, `2,000 G` Bottle of Water repurchase), rather than the older inline summary table (`20s/30s/45s`, `+25%`, `5,000 G`).
- **Armor & Equipment**: 5-piece *Sweet Potato* set provides positive stats (`+100 HP`, `+16 DEF`, `+17% MoveSpd`, `+23% AtkSpd` incl. 2-pc, `+12% Crit`) + Lv 1–10 Workbench plating (`0%–32%` DR, `75%` hard cap), replacing the placeholder `-5% Defense` / `-20% Dash CDR` draft values. *(Starter gear farming bonuses on Straw Hat / Farmer Suit / Hoe / Watering Can remain unimplemented in `V0.3.0`.)*
- **Weapon Specializations**: All 3 paths (including *Underground Predator*, *Ancient Guardian*, *Golden Storm* + *Homestead Slingshot*) are implemented in `EquipmentUpgradeEvaluator.cs`.
