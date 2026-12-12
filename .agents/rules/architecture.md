# Architecture.md

System design, ASMDEF topology, and contracts for **Farm-Beware** (`V0.6` / `Alpha 0.3.0`).

---

## 1. Engine & Code Separation

- **Engine**: Unity `6000.3.20f1`, URP Deferred+, GPU Resident Drawer (BRG), Input System `1.19.0`, AI Navigation `2.0.13`, Cinemachine `3.1.7`, uGUI `2.0.0`.
- **Pure Logic vs. Thin Adapter**: Game logic (`CropData`, `MapProjectionMath`, `CombatStateEvaluator`, `PoiseTracker`, `EnemyHealthAndPoiseController`, `EnemyArchetypeCatalog`, `NightBrawlWaveOrchestrator`, `StorylineEngine`, `StorylineCoordinatorCore`, `StoryObjectiveCatalog`, `CutscenePlaybackGuardModel`, `CutsceneCameraAndHudGuard`, `RefillStationStateMachine`, `VehicleDynamicsCore`, `DailyEconomyManager`, `EquipmentLoadoutModel`, `IEquipmentUseHandler`, `PlayerVitalsModel`, `PlayerInputLockModel`, `PlayerLocomotionMath`) runs in Zero-GC POCOs; `MonoBehaviour`s stay thin.
- **Invariants**: `0` runtime `SendMessage`, `0` empty `catch {}`, typed `Core/Contracts/`, `CachedServiceRef<T>` lazy DIP cache, `ProceduralUIAssetCache`. See `solid_and_refactor.md`.

---

## 2. ASMDEF Topology (26 Total: 23 Runtime + 1 Editor Tools + 2 Test)

- **Tier 0 (`Core` / `Data`)**: `FarmBeware.Core.Runtime` (`ServiceLocator`, `CachedServiceRef<T>`, `ModalStackManager`, `SceneNames`, `MapProjectionMath`, `ProceduralUIAssetCache`, `WoodenBoardStyle`, `Core/Contracts/`), `FarmBeware.Data.Runtime` (`ItemData`, `SeedItemData`, `CropData`, `GameSaveData`).
- **Tier 1 (Foundation)**: `Common` (`RefillStationStateMachine`, `ProceduralUIFactory`; `Core.Runtime` stays TMP-free), `Time`, `Economy` (`DailyEconomyManager`, `DailyReportModalUI`, `MerchantCatalogPresenter`, `ShopPricingFormatter`, `MerchantShopUI`), `Inventory`, `SaveSystem` (`ISaveStateContributor`, `SaveStateOrchestrator`), `Interaction`.
- **Tier 2 (Features)**: `Achievements` (`AchievementsUI`, `AchievementViewAggregator`, `AchievementTextFormatter`), `Camera`, `Environment`, `Farming`, `Kitchen`, `Combat`, `Quest`, `Storyline`, `Trophy`, `Vehicles`, `Wardrobe`, `Workbench` (`WorkbenchUpgradePresenter`), `MainMenu`.
- **Tier 3 (Composition & Rendering)**: `FarmBeware.Gameplay.Runtime` (`PlayerControl`, `PlayerEquipment`, `Player/Core/`, `PlayerStats`, `WorldMapUI`), `FarmBeware.Rendering.Runtime`.
- **Editor & CI**: `FarmBeware.Editor.Tools` (`Assets/Editor/`), `FarmBeware.Editor.Tests`, `FarmBeware.PlayMode.Tests`.

---

## 3. Typed Cross-Module Contracts (`Core/Contracts/`)

- `ICutsceneService`, `ICutsceneSuppressibleHud`, `IPlayerVitalsAction`, `IStarterKitProvider`, `IStatsDisplayRefreshable`, `IDialogueDismissible`, `IFoodBuffApplier`, `IFarmingService`, `INarrativeObjectiveService`, `IResettableQuestService`, `INarrativeFactBoard`, `IItemCatalog`.
- **ISP Composites & Sub-Interfaces**:
  - `IStorylineService`: `IStorylineQuery`, `IStorylineJournalService`, `IStorylineDispatcher`, `IStorylinePersistence`
  - `IPlayerContext`: `IPlayerInputLockService`, `IPlayerLocomotionService`, `IPlayerVitalsSnapshot`, `IPlayerActionFeedback`
  - `IDayNightTimeService` (`FeaturesTime`): `IDayNightClockReader`, `IDayNightClockEvents`, `IDayNightClockController`
  - `IAchievementService`: `IAchievementQuery`, `IAchievementRewardActions`, `IAchievementPersistence`

---

## 4. Environment, UI Split & Rendering

- **Partial UI Layout**: `MerchantShopUI`, `WorkbenchUI`, `StoveUIManager`, `StorylineUI`, `MainMenuController` isolate layout in `*.Layout.cs` and share `ProceduralUIFactory` (`Features/Common/UI/`, also used by `SinkManager.Layout` & `AchievementsUI`).
- **Western Corridor & Outpost**: 225m Catmull-Rom road (`Road_Homestead_To_TradingPost`) on `TerrainCollider` to `TradingPost_Complex` (`-175, 0, 70`), South counter (`Z = 63.5`).
- **Rendering & NavMesh**: URP Deferred+ (Static Batching off for BRG), Light Layer 0 (Sun/Moon) / Layer 1 (Interior), `MonsterFresnelLit` & `DitheredBuildingLit` (Bayer 4x4), NavMesh obstacles on Campfire, Pond, Plots, Trading Post.
