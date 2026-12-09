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
- [ ] Resolve `RC09_LegacyV022Json_BackwardCompatible_NoExceptionsAndSafeFallbacks` (`PlayMode` baseline failure: `StorageChest` count `0` vs `3`).
- [ ] Re-verify `BUG-009..024` & `BUG-025..027` in `PlayMode` QA pass; Day 100 victory soak test.

### M11 Forensic SOLID Refactoring (IN PROGRESS)
- [x] Phase 1–2 Forensic Audit, `FarmBeware.Editor.Tools.asmdef`, & rules sync (`e5dfac2`).
- [x] Wave 0 `M0.1` Hot-path & runtime LINQ cleanup (`be9bc2f`), `M0.2` Orphan audit & cleanup (`bdc7139`), & `M0.3` Core Contracts ISP split (`IStorylineService`, `IPlayerContext`, `IDayNightTimeService`, `IAchievementService`) + `ServiceLocator` sub-interface indexing.
- [ ] Wave 1 `M1.1` (`RC09` PlayMode fix) → Wave 2–3 incremental SOLID refactor.
