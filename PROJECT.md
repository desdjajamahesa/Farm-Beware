# Project: Farm-Beware — Architecture, Core Loop & V0.3.0 Status

## Overview & Stack
- **Version**: Alpha `0.3.0` dev branch (`ProjectSettings.asset`: `bundleVersion: 0.2.2`, `companyName: ReiyaStudios`, `com.farmbewarestudio.farmbeware`)
- **Engine & Pipeline**: Unity `6000.3.20f1` (Unity 6), Universal Render Pipeline (URP Deferred+), GPU Resident Drawer, New Input System `1.19.0`, AI Navigation `2.0.13`, Cinemachine `3.1.7`, uGUI `2.0.0`.
- **Active Build Scenes**: `Assets/Scenes/MainMenuScene.unity`, `Assets/Scenes/MainScene.unity`.

## System Architecture (26 ASMDEFs: 23 Runtime + 1 Editor Tools + 1 EditMode Test + 1 PlayMode Test)
- **Pure Logic vs. Thin Adapter**: Game logic (crop pricing/growth, combat FSM, poise, wave progression, map projection math, inventory stacking, refill state machine, cutscene guards, save contributors) resides in Zero-GC pure C# POCOs; `MonoBehaviour` classes act as thin Unity adapters using `CameraCacheUtility` & `CachedServiceRef<T>`.
- **Typed Interface Contracts (`Assets/Scripts/Core/Contracts/`)**:
  - Cross-module communication uses `ServiceLocator` and explicit contracts (`ICutsceneService`, `ICutsceneSuppressibleHud`, `IPlayerVitalsAction`, `IStarterKitProvider`, `IStatsDisplayRefreshable`, `IDialogueDismissible`, `IFoodBuffApplier`, `IFarmingService`, `INarrativeObjectiveService`, `IResettableQuestService`, `INarrativeFactBoard`, `IAchievementService`), narrow M0.3 ISP sub-interfaces (`IStoryline*`, `IPlayer*`, `IDayNightClock*`, `IAchievement*`), and deterministic `ISaveStateContributor` / `SaveStateOrchestrator` with **0 runtime `SendMessage`** calls and **0 empty `catch {}`** blocks.
- **Procedural UI Theme & Partial Layout Split**:
  - Unified `WoodenBoardStyle` & shared `ProceduralUIAssetCache`.
  - Oversized UI managers (`MerchantShopUI`, `WorkbenchUI`, `StoveUIManager`, `StorylineUI`, `MainMenuController`) cleanly separated into behavior + `*.Layout.cs` partial files.

## Key Implemented Features (V0.3.0)
- **Diurnal Loop & Kitchen/Farming Economy**: 18-minute day cycle, 6 starting farmland plots expandable up to 16 via Land Expansion Deeds (`2,500 G` per +2 plots), indoor 3-burner stove (enforced `Bottle of Water` checks + live capacity/sip tooltip) & `WoodenBoard_TwoColumn` kitchen sink (quick-refill shortcut), Outdoor Order Board (`1.2×` clean-only bonus), Trading Post (`MerchantShopUI`), calibrated crop pricing (`375–500G` SP, `700–900G` Taro & Corn per unit, 50% dirty discount), unlimited night food carry with `3.0s` food-use cooldown & non-stacking dish replacement (`PlayerBuffManager`), and all 9 cooking recipes aligned to the MVP Food Buff table (`90s–420s`).
- **Combat Polish SSOT, 100-Day Wave Scaling & Armor Stats**: `PlayerModular` combat chains driven by a 60 FPS Single Source of Truth (`CombatFrameDataSheet`, 2D cancel priority matrix, `ImpactKinematicsProfile`, `EnemyCombatProfile` tracking lock-off & token eviction), all-hit monster combat `HitReact` gating (Super Armor/dead/starvation safe), aligned weapon/bare-hands attack trails, ground-safe NavMesh enemy spawning, full wiring of all 5 Sweet Potato armor gear stats (`HP`, `DEF`, `MoveSpd`, `AtkSpd`, `Crit`) combined with Lv 1–10 Workbench plating mitigation + UI telemetry, parries (`V`), dodge rolls (`C`), 10-level Weapon/Armor upgrades, and 100-day escalating wave progression (`WaveCampaignMode.HundredDayGreenhollow` default reaching **500** cumulative waves & **Day 40 Cyclops**, **Day 70 Taro Colossus**, **Day 100 The Ranger**, plus `FiveDayMvp` preset).
- **Greenhollow Storyline, Achievements & Persistence**: 100-day *Greenhollow & Heartroot* storyline across 10 arcs & 11 milestones (`StoryDatabase`, `StorylineEngine`, `StorylineManager`), 10 collectible journals (`J`), Opening & Night 1 cutscenes, dialogue click-through attack guard, **74 Achievements** (`[K]` UI modal + FIFO toast + Gold/Wardrobe rewards via `AchievementManager`), Quest Log (`Q`), World Map (`M`), Wardrobe (`WardrobeUI`), 3-slot JSON Save System (`SaveSystemManager`) scoped to `Application.persistentDataPath`, and `Assets/link.xml` build stripping preservation.
- **Stats & Guideline Sync**: See [Docs/GAME_STATS_REFERENCE.md](Docs/GAME_STATS_REFERENCE.md) for the complete numerical reference and [Docs/MVP_GUIDELINE_SYNC_STATUS.md](Docs/MVP_GUIDELINE_SYNC_STATUS.md) — **Tasks 1–7 Complete & Verified** against `MVP Version Guideline V0.1`.

## Automated Verification & CI Status
- **Official Consolidated Suite**: `FarmBeware.EditorTests.GameplayAndHUDTests.RunAllTests()` — **67/67 Passed** (consolidated EditMode audit suite).
- **Unity Test Runner (`EditMode`)**: `FarmBeware.Editor.Tests` (`67` `GameplayAndHUDNUnitSuite` + `31` `RC01..RC13` + `64` `M01..M34`) — **162/162 Passed**.
- **Unity Test Runner (`PlayMode`)**: `FarmBeware.PlayMode.Tests` (**51/51 Passed**, 0 failures, 0 skipped).
- **Compiler & Assets**: 0 compilation errors/warnings; `FarmBeware.Editor.Tools` (`Assets/Editor/`) + Roslyn analyzer DLLs scoped to Editor-only; 100% English codebase comments and identifiers.
