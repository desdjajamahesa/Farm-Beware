# Testing.md

Testing strategies, automated verification, and checklists for **Farm-Beware**.

---

## 1. Quality Assurance Standards

1. **Official Verification Channels (55/55)**:
   - Menu / Roslyn runner: `FarmBeware.EditorTests.GameplayAndHUDTests.RunAllTests()`
   - Unity Test Runner (`EditMode` / CI): assembly `FarmBeware.Editor.Tests` (`GameplayAndHUDTests.cs` / `GameplayAndHUDNUnitSuite` `[TestCaseSource]`) via `run_tests`.
   - **Target**: **55/55 Passed** (0 failures, 0 skipped).
2. **Clean Console Mandate**: 0 compilation errors, 0 script warnings, 0 unhandled exceptions via `read_console`.
3. **Zero-SendMessage & Contract Discipline**: Never invoke runtime `SendMessage`; enforce typed interfaces (`Core/Contracts/`) and explicit null/lifecycle guards (no empty `catch {}` blocks).
4. **Anti-Regression 5 Interaction Edges**: Every feature must handle *UI Interrupt* (ESC/modal lock cleanup), *Phase Jump* (Day/Night/Sleep), *Save/Reload* hydration, *Combat Interrupt*, and *Cancel Rollback*.
5. **Single-Source-of-Truth Registry**: Register new high-signal domain tests in `GameplayAndHUDTests.TestRegistry` (avoid redundant micro-tests or duplicate bugfix grab-bags).

---

## 2. Automated Audit Coverage (55 Consolidated Tests)

- **Core, UI, Vehicle, WorldMap & Achievements (19)**: Day/Night progression, bed gating, `PlayerWaterBottle` charges, 16-slot inventory & pickup protection, `8x` buff tick & sleep purge, multi-source input locks & `ModalStack`, `VehicleDynamicsCore`, `WorldMap` Zero-GC math, explicit state machines (`PauseLock`/`RefillFSM`), `WoodenBoardStyle` hierarchy, `90s–420s` recipes, transition pause lock, unlimited night food/`3s` cooldown/non-stacking buffs, and 74 Achievements (core, hooks, `[K]` modal & FIFO toast).
- **Combat, Waves & Modular Player (13)**: Tactical evaluator, `AttackTokenDispatcher`, Night Brawl spawn/boss order, Contextual Stance, kinesthetics/parry/dodge, wall splat/heavy finishers, `CornCobRepeater`, melee LoS occlusion, `PlayerModular` combat overhaul, 60 FPS SSOT & tracking lock-off, attack trails, all-hit `HitReact` guards, and 100-day wave scaling (`500` cumulative waves, `FiveDayMvp` preset).
- **Economy, Workbench & Armor (10)**: `PlayerWallet`, `DailyEconomyManager`, Lv 1–10 Weapon & Armor upgrades, 5-stat armor DR wiring, Specialization Tree exclusivity, Sweet Potato set bonus, Workbench save/load hydration, Monte Carlo solvency/Land Deed ROI, and `1.2x` `OrderBoard`.
- **Farming (5)**: Full-inventory pickup spawn, multi-stack seed hotbar consumption, night growth lock, Bio-Catalyst night overdrive, and Day 1 capacity/Workbench expansion.
- **Narrative, Storyline & Quests (8)**: Storyline engine & persistence, rule specificity determinism, Zero-GC invariant, Night Brawl modal safety gate, Day 0->1 sleep fade & starter kit, `FirstSteps` side quest, `QuestLogUI` filters/Zero-GC, and 100-day *Greenhollow & Heartroot* milestones & journals.

---

## 3. Manual PlayMode Verification Checklist

1. **Vehicle & Opening**: `MainMenuScene` -> New Game -> truck arrives -> Ucup dismounts cleanly.
2. **Farming & Economy**: Till (`1`), plant, water (`PlayerWaterBottle`), wash crops at sink, fulfill clean orders at Outdoor Order Board (`1.2x`) or trade at Trading Post.
3. **UI & Modals**: Verify `Tab` (Inventory), `Q` (Quest Log), `M` (World Map), `J` (Journal), and `ESC` pause stack without input lock leaks.
4. **Night Brawl**: Defend perimeter using `PlayerModular` combos, charged heavies, parries (`V`), and dodges (`C`).
