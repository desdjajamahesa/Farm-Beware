# Roadmap.md

Roadmap and milestone tracking for **Farm-Beware** (`V0.4`, `Rafi-branch` @ `c68bd6a`).

---

## 1. Core Game Loop

- **Day Phase (18m real, `1080s`)**: Till/water/harvest crops, sink wash, cook buffs, pickup driving, Order Board & Trading Post sales, Workbench upgrades.
- **Sleep Transition**: Bed (`BedInteractable`) advances to night brawl or morning harvest credit.
- **Night Phase**: 100-day *Greenhollow & Heartroot* single-campaign defense (`WaveProgressionEngine`: 500 waves, 18 bosses; **Cyclops Tuber Maw** D40, **Taro Colossus** D70, **The Ranger** D100).

---

## 2. Completed Milestones

- **M1–M1.5 Foundation & URP**: `CameraManager`, `KitchenStove` escrow FSM, `KitchenSinkInteractable`, `Wardrobe`, `ModalStackManager`, URP Deferred+ & BRG, custom shaders.
- **M2 Combat Engine**: `CombatStateEvaluator`, `PoiseTracker`, `AttackTokenDispatcher`, `DefenseEvaluator`, pooled enemy HUDs, `PlayerModular` rig.
- **M3 Persistence & CI**: Dynamic multi-slot `SaveSystemManager` JSON (`ScrollSlots`, `6` `ISaveStateContributor`s), Main/Pause menus, `FarmBeware.Editor.Tests`.
- **M4–M5 Farming, Economy & Map**: 6 starting → 16 expandable plots, Sweet Potato / Taro / Corn, `PlayerWaterBottle` (`Lv 1–4`), `Plant Waterer` (`Lv 1–3`), 225m roadway, `TradingPost_Complex`, `OrderBoard` (`1.2x`), `WorldMapUI` (`M`).
- **M6–M7 Forge, Storyline & Hardening**: Lv 1–10 Weapon/Armor, 3 Combat Armor Sets, 100-day storyline (`StoryDatabase`), Journal (`J`), Quest Log (`Q`), `WoodenBoardStyle`, acyclic ASMDEF DAG, `Core/Contracts/`, `*.Layout.cs` split.
- **M9–M10 `V0.4` Balance & Guideline Sync**: Unlimited night food carry, `3.0s` cooldown, non-stacking buffs, all-hit `HitReact`, 74 Achievements (`[K]`), 12 Trophies, 13 recipes, 5-track Homestead Upgrades, 18-encounter boss narrative, cutscene teardown.
- **M11 SOLID Refactoring (Waves 0–5 Complete)**: `FarmBeware.Editor.Tools.asmdef`, M0.3 ISP contracts, SaveSystem contributors (`M3.4`), `ProceduralUIFactory` (`-1,211` LOC), Door/Fade softlock fixes, hot-path GC/material leaks, `MainScene` smoke gate, asmdef trim.
- **M12 QA Audit, URP Ambience & Test Modernization (`c68bd6a`)**:
  - Test Modernization (`Waves A–G`, `T1–T4`): **`183/183` EditMode + `81/81` PlayMode = `264/264` Passed**, `ArchitectureGuardrailTests` enforced.
  - 10-Iter Live Play Mode Audit & Wave Fix (`1b66709..6693d74`): `BUG-001`–`BUG-010`, Night Overdrive `2× mat_mutated_root`, Night Vehicle Lock, English logs, shadowless `OutdoorGardenLamp`.
  - Truck Wheel Fix (`8d4c41d`) & Dual-Theme URP Deferred+ Ambience (`fb234bb..c68bd6a`): `Mediterranean Toon` ↔ `Gothic Grimdark / Blood Moon` (Opsi A Days `25/50/75/100`), Zero-GC `fireflies`/`embers`, `0.00%` day clipping, WCAG `10.15:1 / 6.75:1 / 8.99:1`, `0` shadow-atlas warnings.

---

## 3. Active & Upcoming

### M8 QA Retest & Release Prep (IN PROGRESS)
- [x] 60 FPS combat SSOT, ground-safe spawns, 5-stat armor mitigation, `1080s` daytime calibration, scoped transition locks.
- [x] Legacy JSON compatibility & real-scene PlayMode smoke gates (`81/81`).
- [ ] Replace `Enemy_TaroBrute.prefab` placeholder box mesh; resolve deferred minor items (`EDGE-002/004/005/007–012`); Day 100 victory soak test.
