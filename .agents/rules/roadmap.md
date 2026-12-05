# Roadmap.md

Roadmap and milestone tracking for **Farm-Beware** (`Alpha 0.3.0`).

---

## 1. Core MVP Game Loop

- **Day Phase**: Exploration, tilling/watering/harvesting, sink washing, cooking buffs, pickup driving, Outdoor Order Board & Trading Post sales, Workbench upgrades.
- **Sleep Transition**: Bed interaction (`BedInteractable`) advances to night brawl or morning harvest credit.
- **Night Phase**: 100-day *Greenhollow & Heartroot* escalating wave defense (`WaveProgressionEngine`: 500 cumulative waves, bosses **Cyclops Tuber Maw** Day 40, **Taro Colossus** Day 70, **The Ranger** Day 100, plus explicit `FiveDayMvp` preset) for seeds and monster materials.

---

## 2. Project Milestones

### Milestone 1: House, Kitchen & Foundation (COMPLETED)
- `CameraManager` modes, `KitchenStove` escrow FSM, `KitchenSinkInteractable` washing, `ItemDatabase`, `Wardrobe` + `MirrorCamera`, 1920x1080 `ModalStackManager`.

### Milestone 1.5: Graphics, Shaders & Pipeline (COMPLETED)
- URP Deferred+ & GPU Resident Drawer (BRG), `MonsterFresnelLit.shader`, `DitheredBuildingLit.shader`, ACES + post-processing stack.

### Milestone 2: Combat Engine & Hardening (COMPLETED)
- `CombatStateEvaluator` 3-hit & heavy chain FSM, `PoiseTracker`, priority `AttackTokenDispatcher`, `DefenseEvaluator` (300ms dodge i-frames, 350ms parry lockout), pooled overhead & boss health bars, `PlayerModular` rig & action cancels.

### Milestone 3: Persistence, Menus & NUnit CI (COMPLETED)
- 3-slot `SaveSystemManager` JSON persistence, stylized fantasy Main/Pause menus, `FarmBeware.Editor.Tests` NUnit EditMode runner (`131/131` passing).

### Milestone 4: Farming & Agriculture (COMPLETED)
- 16–32 farmland plots, calibrated Sweet Potato / Taro / Corn cycles, `PlayerWaterBottle` (100L, well refill cap), crop growth countdown UI.

### Milestone 5: Economy, Trading Post & World Map (COMPLETED)
- 225m Western roadway, `TradingPost_Complex`, `DailyEconomyManager` calibrated pricing (`375–500G` SP, `700–900G` Taro/Corn), Outdoor `OrderBoard` (`1.2x` clean bonus), `WorldMapUI` (`M`) & `MapProjectionMath`.

### Milestone 6: Weapon Forge, Quests & Storyline (COMPLETED)
- Lv 1–10 Weapon/Armor upgrades + Sweet Potato set bonuses, Contextual Combat Stance, 100-day *Greenhollow & Heartroot* storyline (`StoryDatabase`), Opening & Night 1 cutscenes, Journal (`J`) & Quest Log (`Q`), `WoodenBoardStyle` UI theme.

### Milestone 7: Architecture Hardening & QA Remediation (COMPLETED)
- Full 22-ASMDEF DAG, typed `Core/Contracts/` replacing all runtime `SendMessage`, zero empty `catch {}`, partial `*.Layout.cs` UI split, QA HUB `BUG-009..024` fixes (`d54add2`).

---

## 3. Milestones

### Milestone 8: QA V0.3.0 Retest & Polish (IN PROGRESS)
- [x] 60 FPS combat SSOT, trails, ground-safe spawns, 5-stat armor mitigation, `90s–420s` recipes, sip UI, water checks, scoped transition locks (**Tests 118–124**, `124/124`).
- [ ] Re-verify `BUG-009..024` & `BUG 025..027` in `Alpha 0.3.0` PlayMode QA pass.
- [ ] Multi-phase boss telegraph polish & Day 100 victory soak test.

### Milestone 9: MVP Guideline V0.1 Sync (COMPLETED — `131/131`)
- See `Docs/MVP_GUIDELINE_SYNC_STATUS.md` for full Task 1–7 summary:
- [x] **Food Carry & Buffs**: Unlimited night carry, `3.0s` cooldown (`FoodConsumptionCooldown`), non-stacking replacement (**Test 125**).
- [x] **HitReact Parity**: All non-zero monster combat hits trigger `HitReact` w/ Super Armor/attack/death/starvation guards (**Test 126**).
- [x] **74 Achievements**: 8 categories, persistence, telemetry hooks, Gold/Wardrobe payouts, `[K]` modal & FIFO toast (**Tests 127–129**).
- [x] **100-Day Wave & Greenhollow Storyline**: 500-wave scaling (`FiveDayMvp` preset, Days 40/70/100 bosses) + 10-arc/11-milestone *Greenhollow & Heartroot* storyline (`StoryDatabase`, `StorylineManager`, **Tests 36, 43, 66, 130–131**).
