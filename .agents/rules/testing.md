# Testing.md

Testing strategies, automated verification, and checklists for **Farm-Beware**.

---

## 1. Quality Assurance Standards

1. **Official Verification Channels**:
   - **Menu / Roslyn Runner**: `FarmBeware.EditorTests.GameplayAndHUDTests.RunAllTests()` (**67/67** consolidated audit tests).
   - **EditMode Suite**: `run_tests(mode: "EditMode", assembly_names: ["FarmBeware.Editor.Tests"])` (**175/175**: 67 `GameplayAndHUDNUnitSuite` + 31 `RC01..RC13` + 77 `M01..M53` tests).
   - **PlayMode Suite**: `run_tests(mode: "PlayMode", assembly_names: ["FarmBeware.PlayMode.Tests"])` (**58/58 Passed**: 0 failures, 0 skipped).
2. **Clean Console Mandate**: 0 compilation errors, 0 script warnings, 0 unhandled exceptions via `read_console`.
3. **Zero-SendMessage & Contract Discipline**: Never invoke runtime `SendMessage`; enforce typed interfaces (`Core/Contracts/`) and explicit null/lifecycle guards (no empty `catch {}` blocks).
4. **Anti-Regression 5 Interaction Edges**: Every feature must handle *UI Interrupt* (ESC/modal lock cleanup), *Phase Jump* (Day/Night/Sleep), *Save/Reload* hydration, *Combat Interrupt*, and *Cancel Rollback*.
5. **Single-Source-of-Truth Registry**: Register domain tests in `GameplayAndHUDTests.TestRegistry`; keep new EditMode test filenames short (`AuditRegressionTests.M*.cs`) for Unity 6 ASMDEF scanner reliability, revert `ProjectSettings/EditorSettings.asset` after PlayMode runs, and check `!UNITY_EDITOR` builds via `CompilePlayerScripts` before push.

---

## 2. Automated Audit Coverage (175 EditMode + 58 PlayMode)

- **Core, UI, Vehicle, WorldMap & Achievements (19)**: Day/Night, bed gating, `PlayerWaterBottle`, 16-slot inventory, `8x` buff tick, `ModalStack`, `VehicleDynamicsCore`, `WorldMap` Zero-GC, `PauseLock`/`RefillFSM`, `WoodenBoardStyle`, `90s–420s` recipes, night food carry/`3s` cooldown/non-stacking buffs, and 74 Achievements.
- **Combat, Waves & Modular Player (13)**: Tactical evaluator, `AttackTokenDispatcher`, Night Brawl wave/boss order, Contextual Stance, parry/dodge, wall splat, `CornCobRepeater`, LoS occlusion, `PlayerModular` 60 FPS SSOT, trails, `HitReact`, and 100-day waves (`500` waves).
- **Economy, Workbench & Armor (10)**: `PlayerWallet`, `DailyEconomyManager`, Lv 1–10 Weapon/Armor upgrades, 5-stat armor DR, Specialization Tree, Sweet Potato set, Workbench save/load, solvency/Land Deed ROI, `1.2x` `OrderBoard`.
- **Farming (5)**: Full-inventory pickup, multi-stack seed priority, night growth lock, Bio-Catalyst overdrive, Day 1 capacity.
- **Narrative, Storyline & Quests (8)**: Storyline engine, rule specificity, Zero-GC, Night Brawl modal gate, Day 0->1 fade/starter kit, `FirstSteps`, `QuestLogUI`, 100-day *Greenhollow & Heartroot* milestones.
- **V0.4 / V0.5 / V0.6 Suites (12)**: 100-day balance/boss supply (`4`), 18-encounter boss narrative/cutscene director/resources parity (`5`), manual achievement claim/pause side-panel/ESC guards (`3`).
- **RC01..RC13 EditMode (31) & PlayMode (58)**: Dependency pinning, scene/test isolation, `EnemyBase.OnDisable`, startup atmosphere, save/load, UI lifecycle, `DailyReportModalUI` bootstrap, `M51` Door/Fade softlocks, and `M53` real-scene `MainScene.unity` smoke gate (33 `ServiceLocator` contracts).

---

## 3. Manual PlayMode Verification Checklist

1. **Vehicle & Opening**: `MainMenuScene` -> New Game -> truck arrives -> Ucup dismounts cleanly.
2. **Farming & Economy**: Till (`1`), plant, water (`PlayerWaterBottle`), wash crops at sink, fulfill clean orders (`OrderBoard` `1.2x`) or trade at Trading Post.
3. **UI & Modals**: Verify `Tab` (Inventory), `Q` (Quest Log), `M` (World Map), `J` (Journal), `K` (Achievements), and `ESC` pause stack without input lock leaks.
4. **Night Brawl**: Defend perimeter using `PlayerModular` combos, charged heavies, parries (`V`), and dodges (`C`).
