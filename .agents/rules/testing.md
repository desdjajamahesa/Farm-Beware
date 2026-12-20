# Testing.md

Testing strategies, automated verification, and checklists for **Farm-Beware**.

---

## 1. Quality Assurance Standards

1. **Official Verification Channels**:
   - **EditMode Suite**: `run_tests(mode: "EditMode", assembly_names: ["FarmBeware.Editor.Tests"])` (**`183/183` Passed**: `ArchitectureGuardrailTests`, `CoreInfrastructureTests`, `EnemySpecSync`, `AuditRegression`, domain suites).
   - **PlayMode Suite**: `run_tests(mode: "PlayMode", assembly_names: ["FarmBeware.PlayMode.Tests"])` (**`81/81` Passed**: 0 failures, 0 skipped, including `MainScene` smoke, `RC03`/`RC14`, `WavesEG`, `PlayTestFixes`, `AmbienceUpgrade`).
2. **Clean Console Mandate**: 0 compilation errors, 0 script warnings, 0 unhandled exceptions via `read_console`.
3. **Zero-SendMessage & Contract Discipline**: Never invoke runtime `SendMessage`; enforce typed interfaces (`Core/Contracts/`) and explicit null/lifecycle guards (no empty `catch {}` blocks).
4. **Anti-Regression 5 Interaction Edges**: Every feature must handle *UI Interrupt* (ESC/modal lock cleanup), *Phase Jump* (Day/Night/Sleep), *Save/Reload* hydration, *Combat Interrupt*, and *Cancel Rollback*.
5. **Test Hygiene & Build Gates**: Keep new EditMode test filenames short (`AuditRegressionTests.M*.cs`) for Unity 6 ASMDEF scanner reliability, revert `ProjectSettings/EditorSettings.asset` after PlayMode runs, and check `!UNITY_EDITOR` builds via `PlayerBuildInterface.CompilePlayerScripts` (`64` DLLs) before push.

---

## 2. Automated Audit Coverage (`183` EditMode + `81` PlayMode = `264/264`)

- **Guardrails & Core Infrastructure**: `ArchitectureGuardrailTests` (0 `System.Linq`, 0 `Camera.main`, 0 inline `Destroy`, 0 `.material` clones, 0 `UNT0007`, asmdef boundaries), `CoreInfrastructureTests`, `EnemySpecSync`.
- **Combat, Waves & Modular Player**: Tactical evaluator, `AttackTokenDispatcher`, Night Brawl wave/boss order, parry/dodge, wall splat, `CornCobRepeater`, `PlayerModular` 60 FPS SSOT, `HitReact`, 100-day waves (`500` waves, `18` bosses), and Bio-Catalyst Night Overdrive (`2× mat_mutated_root`).
- **Economy, Workbench, Armor & Kitchen**: `PlayerWallet`, `DailyEconomyManager`, Lv 1–10 Weapon/Armor upgrades, 3 Combat Armor Sets (`Sweet Potato`, `Taro`, `Corn`), 5-track Homestead Upgrades, 13 cooking recipes, `Bottle of Water` physical ownership (`+50` Hydration / `25L`), `1.2x` `OrderBoard`.
- **Farming, Narrative, Achievements & Persistence**: Full-inventory pickup, Crop Freeze Invariant, starter gear farming bonuses, 100-day *Greenhollow & Heartroot* milestones, 74 Achievements, dynamic multi-slot JSON save (`6` `ISaveStateContributor`s).
- **PlayMode Suites (`81/81`)**: `MainScene` smoke gate, `RC03`/`RC14` startup/reload isolation, `OpeningNightDrivePlayModeTests`, `WavesEG`, `PlayTestFixes` (`BUG-001`–`BUG-010`), and `AmbienceUpgrade` (Option A `Mediterranean Toon` ↔ `Blood Moon`).

---

## 3. Manual PlayMode Verification Checklist

1. **Vehicle & Opening**: `MainMenuScene` -> New Game -> truck arrives -> Ucup dismounts cleanly.
2. **Farming & Economy**: Till (`1`), plant, water (`PlayerWaterBottle`), wash crops at sink, fulfill clean orders (`OrderBoard` `1.2x`) or trade at Trading Post.
3. **UI & Modals**: Verify `Tab` (Inventory), `Q` (Quest Log), `M` (World Map), `J` (Journal), `K` (Achievements), and `ESC` pause stack without input lock leaks.
4. **Night Brawl**: Defend perimeter using `PlayerModular` combos, charged heavies, parries (`V`), and dodges (`C`).
