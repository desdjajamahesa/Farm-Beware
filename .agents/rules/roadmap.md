# Roadmap.md

Roadmap and milestone tracking for **Farm-Beware** (`V0.6` / `Alpha 0.3.0`).

---

## 1. Core MVP Game Loop

- **Day Phase**: Exploration, tilling/watering/harvesting, sink washing, cooking buffs, pickup driving, Outdoor Order Board & Trading Post sales, Workbench upgrades.
- **Sleep Transition**: Bed interaction (`BedInteractable`) advances to night brawl or morning harvest credit.
- **Night Phase**: 100-day *Greenhollow & Heartroot* escalating wave defense (`WaveProgressionEngine`: 500 waves; bosses **Cyclops Tuber Maw** Day 40, **Taro Colossus** Day 70, **The Ranger** Day 100, plus `FiveDayMvp` preset).

---

## 2. Completed Milestones (1–7 & 9–11)

- **M1 House, Kitchen & Foundation**: `CameraManager`, `KitchenStove` escrow FSM, `KitchenSinkInteractable`, `ItemDatabase`, `Wardrobe` + `MirrorCamera`, `ModalStackManager`.
- **M1.5 Graphics & URP**: URP Deferred+ & BRG, `MonsterFresnelLit.shader`, `DitheredBuildingLit.shader`, ACES post-processing.
- **M2 Combat Engine**: `CombatStateEvaluator`, `PoiseTracker`, `AttackTokenDispatcher`, `DefenseEvaluator`, pooled enemy HUDs, `PlayerModular` rig.
- **M3 Persistence & CI**: 3-slot `SaveSystemManager` JSON persistence, Main/Pause menus, `FarmBeware.Editor.Tests`.
- **M4 Farming**: 16–32 farmland plots, Sweet Potato / Taro / Corn cycles, `PlayerWaterBottle` (100L), growth countdown UI.
- **M5 Economy & Map**: 225m roadway, `TradingPost_Complex`, `DailyEconomyManager`, Outdoor `OrderBoard` (`1.2x`), `WorldMapUI` (`M`) & `MapProjectionMath`.
- **M6 Forge, Quests & Storyline**: Lv 1–10 Weapon/Armor + Sweet Potato set, Contextual Stance, 100-day storyline (`StoryDatabase`), Journal (`J`), Quest Log (`Q`), `WoodenBoardStyle`.
- **M7 Architecture Hardening**: Acyclic ASMDEF DAG, `Core/Contracts/` replacing `SendMessage`, zero empty `catch {}`, `*.Layout.cs` split, `BUG-009..024` fixes.
- **M9 MVP Guideline V0.1 Sync**: Unlimited night food carry, `3.0s` cooldown, non-stacking buffs, all-hit `HitReact`, 74 Achievements (`[K]`), 500-wave scaling & *Greenhollow* 10-arc storyline.
- **M10 V0.4–V0.6 Polish & QA**: V0.4 100-day balance/gastronomy, V0.5 18-encounter boss narrative & cutscene skip teardown, V0.6 manual achievement claims & pause side-panel, `MVPQATestToolkit` (`\`/`F9`), `98` EditMode (`67` + `31` RC) & `51` PlayMode tests.

---

## 3. Active & Upcoming

### M8 QA Retest & Polish (IN PROGRESS)
- [x] 60 FPS combat SSOT, trails, ground-safe spawns, 5-stat armor mitigation, `90s–420s` recipes, scoped transition locks.
- [x] Resolve `RC09_LegacyV022Json_BackwardCompatible_NoExceptionsAndSafeFallbacks` (`M1.1`: `51/51` PlayMode Passed).
- [ ] Re-verify `BUG-009..024` & `BUG-025..027` in `PlayMode` QA pass; Day 100 victory soak test.

### M11 Forensic SOLID Refactoring (COMPLETE — Wave 0–5 Done)
- [x] Phase 1–2 Forensic Audit, `FarmBeware.Editor.Tools.asmdef`, & rules sync (`e5dfac2`).
- [x] Wave 0 (`M0.1` `be9bc2f`, `M0.2` `bdc7139`, `M0.3` `5cc4c61`), Wave 1 `M1.1` (`708fc6e`, **51/51**), & Wave 2 complete (`M2.1` `c61874d`, `M2.2` `d646286`, `M2.3` `4b5cfa0`, `M2.4a` `81ca44a`, `M2.4b` `a84bd51`).
- [x] Wave 3 (`M3.1` `e1035e3/a529005/f818fcc`, `M3.2a/b` `c9deaaa/92da48b`, `M3.3a/b` `6a5d581/6d698c7`, `M3.4` `958d81c` SaveSystem contributors).
- [x] Wave 4 (`M4.1` `a8ddbb4`, `M4.2a/b/c` `943e756/a8c7d12/1d70d56`, `M4.3` `08db17e`: `ProceduralUIFactory` + `-1,211` runtime Net LOC) & `DailyReportModalUI` hotfix (`7267b41`; **169/169** EditMode, **53/53** PlayMode).
- [x] Wave 5 (`M5.1` `5f70a62`, `M5.2` `6fc2f5e`, `M5.3` `ca1d9f9`): Door/Fade softlock fixes, hot-path GC/material leaks, real-scene `MainScene.unity` smoke gate, dead-code & asmdef trim (**175/175** EditMode, **58/58** PlayMode).
