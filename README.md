# 🌾 Farm-Beware

<div align="center">

[![Unity](https://img.shields.io/badge/Unity-6000.3.20f1%20(6%20LTS)-black?logo=unity&style=for-the-badge)](https://unity.com/)
[![Render Pipeline](https://img.shields.io/badge/Render%20Pipeline-URP%20(Universal)-blue?style=for-the-badge)](https://unity.com/srp/universal-render-pipeline)
[![Language](https://img.shields.io/badge/Language-C%23%209.0-239120?logo=csharp&style=for-the-badge)](https://docs.microsoft.com/en-us/dotnet/csharp/)
[![Platform](https://img.shields.io/badge/Platform-Windows%20PC-0078D6?logo=windows&style=for-the-badge)](https://microsoft.com/windows)
[![Architecture](https://img.shields.io/badge/Architecture-Clean%20%2F%20SOLID%20DAG-orange?style=for-the-badge)](#-system-architecture)

**Farm by Day. Feast for Power. Defend Your Homestead by Night.**

*An isometric 3D farming survival, culinary alchemy, and tactical night-brawl combat game built on Unity 6 URP.*

[Key Features](#-key-features) • [Gameplay Loop](#-core-gameplay-loop) • [Timeline & Schedule](#-18-minute-daytime-timeline) • [Controls](#-controls--input) • [Project Status](PROJECT.md) • [Glossary](GLOSSARY.md) • [Game Stats](Docs/GAME_STATS_REFERENCE.md) • [MVP Sync Status](Docs/MVP_GUIDELINE_SYNC_STATUS.md) • [Changelog](Docs/CHANGELOG.md) • [Architecture](#-system-architecture) • [Getting Started](#-quick-start)

</div>

---

## 📖 Overview

**Farm-Beware** puts you in the boots of an isolated farmer defending an ancestral homestead against corrupted flora monstrosities. The world follows a strict diurnal-nocturnal cycle: 

- **Daytime (18 Real Minutes / 06:00 → 18:00 In-Game)**: Till fertile soil, plant seeds, irrigate crops, harvest produce, wash dirty roots, cook stat-boosting meals in your kitchen, upgrade weapons at the workbench, and trade with merchants.
- **Nightfall (Nocturnal Siege)**: Night descends and timers halt. Hordes of mutated crop monsters assault your perimeter fence in escalating waves. Consume your cooked meals, wield upgraded weapons, and survive until dawn.

---

## 🔄 Core Gameplay Loop

```mermaid
graph TD
    A[🌾 Plant Seeds & Irrigate] --> B[🧺 Harvest Dirty Produce]
    B --> C[🚰 Wash at Sink]
    C --> D{Strategic Choice}
    D -->|Sell to Merchant| E[💰 Earn Gold Currency]
    D -->|Cook at Stove| F[🍲 Craft Buff Foods & Meals]
    E --> G[🔨 Upgrade Weapons at Workbench]
    F --> H[🎒 Pack Cooked Battle Meals]
    G --> I[🌙 Night Brawl Siege]
    H --> I
    I --> J[⚔️ Defeat Corrupted Flora & Bosses]
    J --> K[🌱 Collect Rare Seeds & Monster Loot]
    K --> A
```

---

## ✨ Key Features

### 🌾 1. Agriculture & Crop Economy
- **3 Dynamic Crop Archetypes** *(Calibrated Base Market Price)*:
  - **Sweet Potato** *(Fast: 6 min growth)* — **375 – 500G / unit** *(Clean; 50% dirty discount)*. Drops from *Tuber Maw*.
  - **Taro** *(Medium: 15 min growth)* — **700 – 900G / unit** *(Clean; 50% dirty discount)*. Drops from *Taro Brute*.
  - **Corn** *(Medium: 15 min growth)* — **700 – 900G / unit** *(Clean; 50% dirty discount)*. Drops from *Corn Musketeer*.
- **Outdoor Order Board & Land Deeds**: Fulfill clean-only produce orders outdoors for a **1.2× payout bonus**, or buy progressive Land Expansion Deeds (`8,000 G` → `20,000 G` → `45,000 G` → `85,000 G` → `140,000 G`, total `298,000 G`) at the Trading Post to expand from **6** up to **16 plots**.
- **Realistic Farming Pipeline & Gear Bonuses**: Till dirt with hoes → Plant seeds → Irrigate with the `Plant Waterer` (`Lv 1–3`, `100L–350L`) → Harvest dirty crops → Wash at the kitchen sink (`Lv 1–4`, up to `8` items/`2.5s`) before selling or cooking. Starter & upgraded farm gear boosts growth speed (`Straw Hat +5%`, `Hoe +2%/+4%/+6%`, `Plant Waterer +4%/+8%/+10%`, max **`+21%`**) and harvest yield (`Farmer Suit +10%`, `Hoe +1%/+3%/+6%`, max **`+16%`**).
- **Crop Freeze Invariant & Harvest Moon**: Watered crops grow exclusively during the **Day Phase** (`0×` growth during Night, Sleep, and Night Overdrive). Clearing a **Harvest Moon** night (`Days 25, 50, 75, 100`) grants a **`1.25×` daytime growth multiplier** on the following day (`Days 26, 51, 76, 101`).

### 🍳 2. Kitchen Culinary Alchemy & Homestead Upgrades
- **Transactional Escrow Cooking (`KitchenStove`, Lv 1–3)**: Starts at **Lv 1** (**3 burners**, `1.00×` time), upgrades to `Lv 2` (`3` burners, `0.75×`), and `Lv 3` (**4 burners**, `0.55×`). Aborting mid-cooking safely rolls back ingredients and water without loss.
- **13 V0.4 Recipes Across 4 Tiers (`Assets/Data/Recipes/Cooking/`)**:
  - **Instant Recovery** *(3 recipes, exempt from buff overwrite)*: *Steamed Sweet Potato Cup* (`+10% HP`), *Hearty Taro Broth* (`+25% HP`), *Golden Elixir Soup* (`+50% HP` + stamina).
  - **Small Meals** *(4 recipes, `60s–80s` base)*: *Taro Chip*, *Roasted Sweet Potato Slice*, *Corn Porridge*, *Taro Dumpling*.
  - **Medium Meals** *(2 recipes, `120s` base)*: *Purple Taro Cake*, *Sweet Potato Porridge Bowl*.
  - **Gastronomy Battle Meals** *(4 recipes, `200s–300s` base)*: *Taro Coconut Stew Bowl* (`Iron Root Stance`), *Taro Corn Stew Bowl* (`Reflective Shell`), *Whole Roasted Sweet Potato Feast* (`Agility Surge`), *Greenhollow Berserker Platter* (`Berserker Harvest`).
- **5-Track Homestead Upgrades (Workbench)**: `Kitchen Sink` (`Lv 1–4`), `Kitchen Stove` (`Lv 1–3`), `Bottle of Water` (`Lv 1–4`, `100L → 300L`, `2–4` refills/day, **`+50` Hydration per `25L` sip**, `2.0×` ratio; physical ownership required), `Plant Waterer` (`Lv 1–3`, `100L → 350L`), and `Hoe` (`Lv 1–3`).
- **Tactical Night Rationing**: Unlimited food carry slots into Night Brawl (`NightBrawlManager`) paired with a **`3.0s` food consumption cooldown** (`FoodConsumptionCooldown`, `Bottle of Water` exempt) and **non-stacking buff replacement** (`PlayerBuffManager`).

### 🛡️ 3. Armor Sets, Weapons, Achievements & Trophies
- **3 Full 5-Piece Combat Armor Sets (15 `EquipmentItemData` + 5 Tools/Weapons = `20` Assets)**:
  - **Sweet Potato Set** *(Early–Mid, `+100 HP`, `+16 DEF`, `+17% Move Spd`, `+23% Atk Spd` w/ 2-pc, `+12% Crit`)*
  - **Taro Combat Set (Colossus)** *(Day 41+, `+160 HP`, `+32 DEF`, `+15% Poise DMG`, Super Armor heavy startup, Root Counter Shockwave)*
  - **Corn Combat Set (Ranger)** *(Day 41+, `+110 HP`, `+22 DEF`, `+12% Move/Atk Spd`, `+20% Crit`, `+40% Crit DMG` w/ 4-pc, Golden Ricochet)*
- **Workbench Upgrading & Mitigation**: Upgrade melee/ranged weapons (`Root Cleaver`, `Homestead Slingshot` / `Tool_CornRepeater`, `Lv 1–10`, up to `+150%` base damage), specialize across **3 Seed Doctrines** (*Sweet Potato*, *Taro*, *Corn*), and reinforce armor plating (`Lv 1–10`, `0%–32%` DR combined multiplicatively with diminishing-returns Gear Defense `D/(D+40)`, hard cap `75%`). Full numbers are cataloged in [GAME_STATS_REFERENCE.md](Docs/GAME_STATS_REFERENCE.md).
- **74 Achievements (`[K]`) & 12 Trophies**: Track 74 milestones across 8 categories with persistent save state, FIFO unlock toasts, Gold rewards, and cosmetic unlocks, alongside 12 displayable Trophies.

### ⚔️ 4. 100-Day Greenhollow & Heartroot Siege (Single Campaign)
- **100-Day Story & Wave Escalation (`WaveProgressionEngine`, 500 Total Waves, 18 Boss Encounters)**:
  - **Days 1–10 (*The Return*)**: `1→5` waves ramping into Tuber Maws.
  - **Days 11–40 (*Corrupted Soil → The First Guardian*)**: Taro Brutes (`Day 11+`), Corn Musketeers (`Day 21+`), culminating in **Day 40 Boss I: Cyclops Tuber Maw** (`2× Cyclops Eye`).
  - **Days 41–70 (*The Underground → The Colossus*)**: Recurring Cyclops fights, uncovering the **Heartroot** (`Day 50`) and broken **Heartroot Regulator** (`Day 60`), culminating in **Day 70 Boss II: Taro Colossus** (`2× Colossus Core`).
  - **Days 71–100 (*Deepening Corruption → The Last Harvest*)**: Arc 10 Crimson Horizon (`Days 91–100`, `6` waves/night), recurring Colossus & Ranger Vanguard encounters, culminating in **Day 100 Final Boss: The Ranger** (`2× Cob Core`).
- **Bio-Catalyst Night Overdrive**: Voluntary high-risk night modifier consuming strictly **`2× mat_mutated_root`** (`NightOverdriveEvaluator.DefaultCatalystMaterialId`) for **`+15%` enemy speed**, **`+30%` loot drop bonus**, and **`+25%` gold** while preserving the Crop Freeze Invariant (`0×` night growth).
- **Night Vehicle Lock**: `OldFarmPickup_Truck` (`ArcadeVehicleController`) blocks interaction/entry during the Night Phase (`IsNightRestricted()`) except during scripted cutscenes.
- **30-Second Tactical Intermission** (normal `15s`, boss `30s`, skippable with `[F]`/`[Enter]`/`[N]` for `+100 G`).
- **Evolving Flora Species**:
  | Crop Archetype | Normal Form | Boss Evolution | Attribute Focus |
  | :--- | :--- | :--- | :--- |
  | **Sweet Potato** | Tuber Maw | Cyclops Tuber Maw | Swarming & Agility |
  | **Taro** | Taro Brute | Taro Colossus | Heavy Armor & Ground Slams |
  | **Corn** | Corn Musketeer | The Ranger | Long-Range Artillery |

### 🌅 5. Dual-Theme URP Deferred+ Ambience & Rendering
- **Single-Source-of-Truth Lighting (`LightingAndAtmosphereDirector`)**: Drives `RenderSettings`, `sunLight`, `FogExp2`, `DayNightVolumeController` (`ACES` tonemapping), practical lights (`OutdoorGardenLamp` shadowless), `VisionSource` (`WorldSpaceVisionFeature`), `HeroNightHighlightReceiver`, `CombatTelegraphDecal`, and Zero-GC `AmbientAtmosphereVfxController` (`FX_Ambient_Fireflies` ↔ `FX_Ambient_Embers`).
- **Option A Dual-Theme Switching (Zero Scene Reload)**:
  - **Normal Days (`Mediterranean Toon`)**: High-key sunlit day (`#FFFBE6`, `1.60`, `EV +0.11`, `FogExp2 0.0040`, `fireflies`), perceptual golden Dawn/Dusk stops, and readable Royal Blue night (`#80BFFF`, `0.82`, `EV +0.08`, amber lamps `#FFB84D`).
  - **Harvest Moon Days (`Days 25, 50, 75, 100` — `Gothic Grimdark / Blood Moon`)**: Desaturated overcast warning day (`FilmGrain 0.05`, `#FF6A2B` `0.35×` lamps, rising ash embers) → Blood Moon night (`#FF3D54`, `0.78`, `FilmGrain 0.06`, `1.35×` flickering lamps, rising orange embers, warm-gold hero rim + shadowless `PlayerLantern`, solar amber-gold `CombatTelegraphDecal`). Reverts cleanly to `Mediterranean Toon` on `Days 26, 51, 76, 101` while the `1.25×` Harvest Moon growth buff runs.

### ⏰ 6. Diurnal Time Engine, Persistence & Living Homestead
- **18-Minute Daytime Pace (`daytimeDurationRealSeconds = 1080f`)**: Verified in both `MainScene.unity` and `DayNightTimeManager.Awake()` (`1` real minute = `40` in-game minutes; Dusk Bell at `15:00` real / `16:00` in-game; Auto-Sleep at `18:00`).
- **Persistent Activity HUD & Ripening Warning Modal**: Dynamic banner guides daily farm activities; sleeping early triggers a confirmation dialog if crops are `<= 3` minutes from harvest.
- **Dynamic Multi-Slot JSON Save System (`SaveSystemManager` / `ScrollSlots`)**: Unlimited/dynamic JSON save slots scoped to `Application.persistentDataPath` with atomic backup recovery and **`6` `ISaveStateContributor`s** orchestrated by `SaveStateOrchestrator`.
- **Living Homestead Compound**: Perimeter fences, north main gate, stone walkways, outdoor campfire zone, Bed, Stove, Sink, Water Well, Workbench, Wardrobe Mirror, and Merchant Stall.

---

## ⏱️ 18-Minute Daytime Timeline

| Real Time | In-Game Clock | Recommended Activity |
| :---: | :---: | :--- |
| **0:00 – 1:00** | 06:00 – 06:40 | Collect overnight harvest, sell goods, plant Taro / Corn + Sweet Potato |
| **1:00 – 3:00** | 06:40 – 08:00 | Fetch water at well, start cooking pot recipes |
| **3:00 – 6:00** | 08:00 – 10:00 | Upgrade gear at the Workbench, trade with outdoor Merchant |
| **6:30 – 7:30** | 10:20 – 11:00 | **Sweet Potato Cycle 1 Ripens**: Harvest & plant Cycle 2 |
| **7:30 – 12:00** | 11:00 – 14:00 | Wash harvest at sink, cook Cycle 2 foods, second water run |
| **12:30 – 13:30**| 14:00 – 15:20 | **Sweet Potato Cycle 2 Ripens**: Harvest & plant Cycle 3 |
| **13:30 – 14:30**| 15:20 – 16:00 | Quick wash, prepare tonight's battle food rations |
| **15:00** | **16:00** | 🔔 **DUSK BELL RINGS** *(3 real minutes remaining until night)* |
| **15:00 – 16:30**| 16:00 – 17:30 | **Taro & Corn Harvest**: Replant overnight seeds |
| **16:30 – 18:00**| 17:30 – 18:00 | Final combat preparations, equip weapons, eat battle buffs |
| **18:00** | **18:00** | 🌙 **NIGHT BRAWL COMMENCES** |

---

## 🎮 Controls & Input

| Action | Key / Input | Description |
| :--- | :---: | :--- |
| **Movement** | `W` `A` `S` `D` | Move character in isometric 3D space / steer pickup truck |
| **Sprint / Jump** | `Left Shift` / `Space` | Sprint or Jump (Handbrake when driving) |
| **Interact / Action** | `E` / `Left Mouse` | Interact with stations, plots, Order Board, Merchant, Bed, Truck |
| **Primary / Heavy Attack** | `Left Click` (Tap / Hold) | 3-hit light combo or Charged Heavy attack |
| **Kick / Dodge / Parry** | `F` / `C` (`Left Alt`) / `V` (`Left Ctrl`) | Front kick, Dodge roll (300ms i-frames), Precision Parry |
| **Inventory / Quest / Map / Journal** | `Tab` (`I`) / `Q` / `M` / `J` | Open Inventory, Quest Log, World Map, or Story Journal |
| **Hotbar Slots** | `1` – `4` / `Scroll` | Select active handheld tool, weapon, seed, or food ration |
| **Orbit Camera** | `Right Click` (Hold + Drag) | Rotate isometric camera around homestead |
| **Skip / Close / Pause** | `Esc` | Hold to skip cutscene, tap to close modal or toggle Pause Menu |

---

## 🏗️ System Architecture

The codebase separates **Pure C# Logic (Zero-GC)** from **Thin MonoBehaviour Adapters**, wired via **Typed Contracts (`Core/Contracts/`)** and a **26-ASMDEF DAG** (`23` Runtime + `1` Editor Tools + `1` EditMode Test + `1` PlayMode Test):

```
[Tier 0: Core & Data]
├── FarmBeware.Core.Runtime          (ServiceLocator, CachedServiceRef<T>, CameraCacheUtility, ModalStackManager, SceneNames, MapProjectionMath, WoodenBoardStyle, Contracts & M0.3 ISP Sub-Interfaces)
└── FarmBeware.Data.Runtime          (ItemData, CropData, SeedItemData, GameSaveData)
         ▲
[Tier 1: Foundation Modules]
├── FarmBeware.Features.Common       (RefillStationStateMachine, ProceduralUIFactory)
├── FarmBeware.Features.Time         (DayNightTimeManager, DayActivityTimelineManager, DuskBell)
├── FarmBeware.Features.Economy      (PlayerWallet, DailyEconomyManager, DailyReportModalUI, MerchantShopUI, OrderBoard)
├── FarmBeware.Features.Inventory    (InventoryComponent, ItemDatabase, Storage)
├── FarmBeware.Features.SaveSystem   (SaveSystemManager, SaveSystemUI, SaveStateOrchestrator, ISaveStateContributor)
└── FarmBeware.Features.Interaction  (BedInteractable, PlayerInteractor, HoverLabelController)
         ▲
[Tier 2: Domain Modules]
├── Achievements, Farming, Kitchen, Combat, Quest, Storyline, Camera, Environment, Trophy, Vehicles, Wardrobe, Workbench, MainMenu
         ▲
[Tier 3: Presentation, Rendering & CI Verification]
├── FarmBeware.Gameplay.Runtime      (PlayerControl, PlayerStats, WorldMapUI)
├── FarmBeware.Rendering.Runtime     (URP Deferred+ Lighting & Stress Validation)
├── FarmBeware.Editor.Tools          (Assets/Editor/ Idempotent Asset Migrators)
├── FarmBeware.Editor.Tests          (183 NUnit EditMode Tests: ArchitectureGuardrail, CoreInfrastructure, EnemySpecSync, AuditRegression)
└── FarmBeware.PlayMode.Tests        (81 NUnit PlayMode Tests: MainScene Smoke, RC03/RC14, WavesEG, PlayTestFixes, AmbienceUpgrade)
```

- **Zero-GC & Contract Hardening**: 0 runtime `SendMessage`, 0 `System.Linq`, 0 `Camera.main`, 0 empty `catch {}` blocks, object-pooled enemy HUD/combat paths, and shadowless outdoor/player fill lights (`0` URP shadow-atlas warnings).
- **Automated Verification (`c68bd6a`)**: **`183/183` EditMode (`FarmBeware.Editor.Tests`) + `81/81` PlayMode (`FarmBeware.PlayMode.Tests`) = `264/264` Passed** (`0` failures, `0` skipped, `0` Missing Scripts, `0` compiler warnings, `64` Player DLLs compiled cleanly under `!UNITY_EDITOR`).

---

## 🚀 Quick Start

### Prerequisites
- **Unity Editor**: `Unity 6000.3.20f1` (Unity 6)
- **Target OS**: Windows 10/11 (64-bit)
- **Graphics API**: DirectX 11 / 12 or Vulkan (Universal Render Pipeline compatible)

### Installation
1. Clone the repository:
   ```bash
   git clone https://github.com/desdjajamahesa/Farm-Beware.git
   ```
2. Open **Unity Hub** $\rightarrow$ **Add project from disk** $\rightarrow$ select the `Farm-Beware` folder.
3. Allow Unity to import packages and compile shaders.
4. Open `Assets/Scenes/MainMenuScene.unity` (or `Assets/Scenes/MainScene.unity` for direct sandbox testing).
5. Press **Play (`Ctrl + P`)** in the Unity Editor.

---

## 🤝 Contribution & Branch Guidelines

- **Branching Topology**: Layer 1 (`main`, `staging`) $\leftarrow$ Layer 2 (`development`) $\leftarrow$ Layer 3 (`Rafi-branch`, `bas-branch`, `roi-branch`, `bhaskoro-branch`)
- **Commit Convention**:
  ```
  <type>(<scope>): <description>
  ```
  - `feat(...)`, `fix(...)`, `test(...)`, `refactor(...)`, `chore(...)`, `docs(...)`, `assets(...)`

---

<div align="center">
<sub>Crafted with passion for the Farm-Beware development team. May your harvest be bountiful and your defenses hold!</sub>
</div>
