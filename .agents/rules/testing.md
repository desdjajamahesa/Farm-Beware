# Testing.md

Testing strategies, automated verification, and checklists for **Farm-Beware**.

---

## 1. Quality Assurance Standards

1. **Official Verification Channels (131/131)**:
   - Menu / Roslyn runner: `FarmBeware.EditorTests.GameplayAndHUDTests.RunAllTests()`
   - Unity Test Runner (`EditMode` / CI): assembly `FarmBeware.Editor.Tests` (`GameplayAndHUDTests.NUnitAdapter.cs`) via `run_tests`.
   - **Target**: **131/131 Passed** (0 failures, 0 skipped).
2. **Clean Console Mandate**: 0 compilation errors, 0 script warnings, 0 unhandled exceptions via `read_console`.
3. **Zero-SendMessage & Contract Discipline**: Never invoke runtime `SendMessage`; enforce typed interfaces (`Core/Contracts/`) and explicit null/lifecycle guards (no empty `catch {}` blocks).
4. **Anti-Regression 5 Interaction Edges**: Every feature must handle *UI Interrupt* (ESC/modal lock cleanup), *Phase Jump* (Day/Night/Sleep), *Save/Reload* hydration, *Combat Interrupt*, and *Cancel Rollback*.
5. **Continuous Audit Expansion**: Append a new regression test to `GameplayAndHUDTests` for every milestone or bug fix.

---

## 2. Automated Audit Coverage (131 Tests)

- **Combat & Night Brawl (1–27)**: Poise, knockdowns, attack tokens, fence nav, sleep buff purge, input locks, health bars, wave/seed drops, combat FSM.
- **Narrative & Vehicles (28–50)**: Storyline FSM, 100-day *Greenhollow* Monte Carlo reachability, cutscenes, `VehicleDynamicsCore`, `NarrativeFactBoard`.
- **Agriculture, UI & Quests (51–70)**: Plot gating, night growth lock, fridge, pointer bypass, Journal (`J`), Quests, Zero-GC, player rig.
- **Economy & World Map (71–79, 98–107)**: Day/night deconfliction, cooking escrow, `MerchantShopUI`, `PlayerWallet`, Trading Post, `WorldMapUI`.
- **Upgrades & Rig (80–97, 108–110)**: Lv 1–10 Weapon/Armor, SP set bonuses, Contextual Stance, `Night1CutsceneController`, Wardrobe.
- **Architecture & Overhaul (111–117)**: `ProceduralUIAssetCache` (111), `1.2x` `OrderBoard` (112), `QuestLogUI` (113), `BUG-009..024` (114), `PlayerModular` (115), `WoodenBoardStyle` (116), typed contracts / 0 `SendMessage` (117).
- **Polish & Transitions (118–124)**: 60 FPS SSOT & trails (118–119), NavMesh spawns (120), UI layout & 5-stat armor DR (121–122), `90s–420s` recipes & transition locks (123–124).
- **MVP Guideline V0.1 (125–131)**: Unlimited food/`3s` cooldown/non-stacking buffs (125), all-hit `HitReact` (126), 74 Achievements core/hooks/`[K]` UI (127–129), 100-day waves (`500` total, `FiveDayMvp` preset) (130), 100-day *Greenhollow & Heartroot* storyline (131).

---

## 3. Manual PlayMode Verification Checklist

1. **Vehicle & Opening**: `MainMenuScene` -> New Game -> truck arrives -> Ucup dismounts cleanly.
2. **Farming & Economy**: Till (`1`), plant, water (`PlayerWaterBottle`), wash crops at sink, fulfill clean orders at Outdoor Order Board (`1.2x`) or trade at Trading Post.
3. **UI & Modals**: Verify `Tab` (Inventory), `Q` (Quest Log), `M` (World Map), `J` (Journal), and `ESC` pause stack without input lock leaks.
4. **Night Brawl**: Defend perimeter using `PlayerModular` combos, charged heavies, parries (`V`), and dodges (`C`).
