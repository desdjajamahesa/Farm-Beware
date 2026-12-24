# MVP Version Guideline V0.1 — Sync Status & Required Changes

> **Updated Notion Source**: [`MVP Version Guideline V0 1 3d697560e11a80f8b396d0dcc1cfbc28.md`](MVP%20Version%20Guideline%20V0%201/MVP%20Version%20Guideline%20V0%201%203d697560e11a80f8b396d0dcc1cfbc28.md) (preserved unmodified to avoid future Notion export collisions)  
> **Codebase Baseline**: **`V0.4`** dev branch (`Rafi-branch`, Wave C from `889ebb5`, **`306/306` Passed — `211` EditMode + `95` PlayMode**, `AX-03` ratchets all `0`, `Assets/Resources/` `203` files / `5.08 MB`; `ProjectSettings.asset` `bundleVersion: 0.2.2`)  
> **Last Audited**: `2026-12-24`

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
   - `The way of Sweet Potato/Ultimate Specialization (Underground Predator) 40b97560e11a80e2adaad7635b05703a.md` was omitted from the new export (its row remains in [`The way of Sweet Potato` CSV](MVP%20Version%20Guideline%20V0%201/MVP%20Version%20Guideline%20V0%201/The%20way%20of%20Sweet%20Potato%2040b97560e11a80e9bcdbc9b6dd450fbb.csv)).
   - Local repo additions (prior pending QA retest status and calibrated `1-3` crop drop / Clean vs. Dirty / Order Board `1.2x` notes) were overwritten by Notion defaults.

---

## 2. Required Code & System Changes (Gap Analysis vs Current `V0.4`)

| Area | Updated Guideline Requirement | Current `V0.4` Implementation | Required Action |
|---|---|---|---|
| **Night Food Limit** | Parenthetical rule states *"bring as much as you like"* (contradicting *"Only 3 food slots..."* prefix on the same line) | **Verified (`264/264`)**: Removed `EnforceNightFoodLimit()` cap in `NightBrawlManager` so unlimited food slots carry into night; updated `DayActivityTimelineManager` text | Done |
| **Food Consumption Delay** | **3s delay** before using another food item | **Verified (`264/264`)**: Pure-C# `FoodConsumptionCooldown` (`3.0s`) and `InventoryComponent.TryUseItem()` gate (keeping `Bottle of Water` exempt) + `PlayerStanceManager` return propagation | Done |
| **Non-Stacking Food Buffs** | *"the food buffs dont stack → player constantly have to use the food again in mid fight"* | **Verified (`264/264`)**: `PlayerBuffManager.ApplyBuffs()` replaces active battle/gastronomy buffs cleanly while Instant Recovery foods remain exempt | Done |
| **100-Day Storyline** | **Greenhollow / Heartroot / Regulator** 100-day campaign (`Day 40` Cyclops, `Day 70` Colossus, `Day 100` Ranger) | **Verified (`264/264`)**: `StorylineEngine.GetArcChapterForDay` maps Days 1–100 into 10 story arcs; `StoryDatabase.cs` implements 10 collectible journals, 11 main story milestones, Days 40/70/100 boss triggers, & `D100_VICTORY -> EPILOGUE_STATS` | Done |
| **100-Day Wave & Economy Scaling** | Storyline & Survival Achievements span **Days 1–100** (500 total waves) | **Verified (`264/264`)**: `WaveProgressionEngine` runs exclusively on the **100-Day *Greenhollow & Heartroot* Campaign** (`500` cumulative waves, `18` boss encounters, non-compounding `EnemyDayScalingEvaluator`, progressive Land Deeds & 5-track Homestead Upgrades) | Done |
| **Achievements System** | **74 Achievements** across 8 categories with gold/cosmetic rewards and persistence | **Verified (`264/264`)**: Pure-C# `AchievementDatabase` (74 entries), `AchievementEngine`, `AchievementsUI` (`[K]`), `AchievementToastUI`, manual claim rewards & `ISaveStateContributor` persistence | Done |
| **Hit-by-Monster Reaction** | New `1. Hit by Monster` sketch (`1000281800.jpg`) | **Verified (`264/264`)**: `DefenseEvaluator.ShouldTriggerHitReaction()` and `PlayerStats` trigger `HitReact` on non-lethal monster hits (`> 0 DMG`), preserving Super Armor, active attack, and starvation/dehydration guards | Done |

---

## 3. Resolved Design Decisions (`V0.4` Complete)

1. **5-Day MVP vs 100-Day Campaign Scope (Resolved)**: **100-Day *Greenhollow & Heartroot* Campaign** is the sole campaign mode across wave progression (`500` cumulative waves, `18` bosses), economy, and narrative (`10` arcs, `11` milestones). The legacy short-campaign preset has been purged.
2. **Food Carry Cap Contradiction (Resolved)**: Unlimited food carry into Night Brawl enabled with `3.0s` food cooldown (`FoodConsumptionCooldown`, `Bottle of Water` exempt) and non-stacking dish buff replacement (`PlayerBuffManager`).
3. **Achievement Catalog Deduplication & Rewards (Resolved)**: All 74 achievements implemented in `AchievementDatabase` across 8 categories; Gold payouts and cosmetic Wardrobe Vest reward (`vest_master_farmer`) wired idempotently via `AchievementEngine`.

---

## 4. Calibrated `V0.4` Systems Ahead of Inline Guideline Text

The following systems are verified in [`GAME_STATS_REFERENCE.md`](GAME_STATS_REFERENCE.md) (**`306/306` Passed — `211` EditMode + `95` PlayMode**; deferred backlog: `Enemy_TaroBrute.prefab`, `Spare_Hub`/`Spare_Bracket`, `EDGE-002/004/005/007–012`):

- **Crop Pricing, Washing & Starter Farm Gear Bonuses**: `1–3` Dirty crops/plot; Clean prices `375–500 G` (Sweet Potato) and `700–900 G` (Taro/Corn), `50%` Dirty discount, Kitchen Sink batch wash (`Lv 1–4`, up to `8` items/`2.5s`), Outdoor `OrderBoard` `1.2×` Clean-only payout, and **full farming gear bonuses implemented** via `FarmingGearBonusEvaluator` (`Straw Hat +5%` growth, `Farmer Suit +10%` drop, `Hoe +2%/+4%/+6%` growth & `+1%/+3%/+6%` drop, `Plant Waterer +4%/+8%/+10%` growth).
- **13 Cooking Recipes & Water Bottle**: All **13 recipes** (`3` Instant Recovery items exempt from buff overwrite, `4` Small, `2` Medium, and `4` Gastronomy Buff recipes mapped to `IronRootStance`, `ReflectiveShell`, `AgilitySurge`, and `BerserkerHarvest`, runtime durations `20s–45s` matching `.asset` SSOT) implemented; `KitchenStove` starts at **`Lv 1` (`3` burners → `4` at `Lv 3`)**; `Bottle of Water` (`Lv 1–4`, `100L–300L`, `5,000 G` repurchase, **`+50` Hydration per `25L` sip**) enforces physical ownership checks.
- **3 Combat Armor Sets & Homestead Upgrades**: Full 5-piece sets for **Sweet Potato**, **Taro (Colossus)**, and **Corn (Ranger)** (`15` armor + `5` weapon/tool assets = `20` equipment assets) + Lv 1–10 Workbench plating (`0%–32%` DR, `75%` hard cap), plus all **5 Homestead Upgrade tracks** (`Sink`, `Stove`, `Bottle of Water`, `Plant Waterer`, `Hoe`).
- **Weapon Specializations, Night Overdrive & Vehicle Lock**: All 3 doctrine paths (including *Underground Predator*, *Ancient Guardian*, *Golden Storm* + *Homestead Slingshot*) implemented in `EquipmentUpgradeEvaluator.cs`; Bio-Catalyst Night Overdrive strictly consumes `2× mat_mutated_root`; `OldFarmPickup_Truck` locks during Night Phase (`IsNightRestricted()`).
- **Dual-Theme URP Deferred+ Ambience**: `LightingAndAtmosphereDirector` (SSOT) drives **Mediterranean Toon** (normal days) and **Gothic Grimdark / Blood Moon** (Harvest Moon Days 25/50/75/100; reverts cleanly on Days 26/51/76/101 while the `1.25×` growth buff runs) with `FX_Ambient_Fireflies` / `FX_Ambient_Embers`, shadowless `OutdoorGardenLamp` & `PlayerLantern`, and amber-gold `CombatTelegraphDecal`.
