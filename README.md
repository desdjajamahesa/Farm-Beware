# 🌾 Farm-Beware

<div align="center">

[![Unity](https://img.shields.io/badge/Unity-6000.3.20f1%20(6%20LTS)-black?logo=unity&style=for-the-badge)](https://unity.com/)
[![Render Pipeline](https://img.shields.io/badge/Render%20Pipeline-URP%20(Universal)-blue?style=for-the-badge)](https://unity.com/srp/universal-render-pipeline)
[![Language](https://img.shields.io/badge/Language-C%23%209.0-239120?logo=csharp&style=for-the-badge)](https://docs.microsoft.com/en-us/dotnet/csharp/)
[![Platform](https://img.shields.io/badge/Platform-Windows%20PC-0078D6?logo=windows&style=for-the-badge)](https://microsoft.com/windows)
[![Architecture](https://img.shields.io/badge/Architecture-Clean%20%2F%20SOLID%20DAG-orange?style=for-the-badge)](#-system-architecture)

**Farm by Day. Feast for Power. Defend Your Homestead by Night.**

*An isometric 3D farming survival, culinary alchemy, and tactical night-brawl combat game built on Unity 6 URP.*

[Key Features](#-key-features) • [Gameplay Loop](#-core-gameplay-loop) • [Timeline & Schedule](#-18-minute-daytime-timeline) • [Controls](#-controls--input) • [Game Stats](Docs/GAME_STATS_REFERENCE.md) • [MVP Sync Status](Docs/MVP_GUIDELINE_SYNC_STATUS.md) • [Architecture](#-system-architecture) • [Getting Started](#-quick-start)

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
- **Outdoor Order Board & Land Deeds**: Fulfill clean-only produce orders outdoors for a **1.2× payout bonus**, or buy Land Expansion Deeds (`2,500 G` per `+2` plots) at the Trading Post to expand from 6 up to **16 plots**.
- **Realistic Farming Pipeline**: Till dirt with hoes $\rightarrow$ Plant seeds $\rightarrow$ Irrigate with watering cans $\rightarrow$ Harvest dirty crops $\rightarrow$ Wash at the kitchen sink before selling or cooking.
- **Diurnal Crop Growth**: Crops only grow while the sun shines. When night falls, growth progress freezes and resumes at dawn.

### 🍳 2. Kitchen Culinary Alchemy
- **Transactional Escrow Cooking (3 Concurrent Burners)**: Craft meals in your indoor kitchen using produce and water. Aborting mid-cooking safely rolls back ingredients without loss.
- **9 MVP-Calibrated Recipes Across 3 Tiers**:
  - **Small Meals** *(1m 30s – 2m cook time, 0–15L water)*: Quick stamina, move speed, and HP regen rations (*Taro Chip*, *Roasted Sweet Potato Slice*, *Corn Porridge*, *Taro Dumpling*).
  - **Medium Meals** *(3m cook time, 10–15L water)*: Sustained max HP & stamina buffers (*Purple Taro Cake*, *Sweet Potato Porridge Bowl*).
  - **Large Battle Meals** *(5m – 7m cook time, 0–20L water)*: High-impact offense & mobility buffs up to `+12% ATK & +12% ATK SPD` (*Taro Coconut Stew*, *Taro Corn Stew*, *Whole Roasted Sweet Potato Feast*).
- **Water Logistics**: Portable 100L water bottle (`50` Hydration per `25L` sip, live liter/sip HUD tooltip) for field hydration and water-based cooking, refillable at the Kitchen Sink (`30s`, max 2×/day, quick-refill via inventory click).
- **Tactical Night Rationing**: Unlimited food carry slots into Night Brawl (`NightBrawlManager`) paired with a **`3.0s` food consumption cooldown** (`FoodConsumptionCooldown`, `Bottle of Water` exempt) and **non-stacking buff replacement** (`PlayerBuffManager`).

### 🛡️ 3. Armor, Weapons, Achievements & Progression
- **Sweet Potato 5-Piece Combat Set**: Equip *Burrow Hood*, *Swift Root Armor*, *Fang Grips*, *Underground Striders*, and *Sweet Potato Heart* (`+100 Max HP`, `+16 DEF`, `+17% Move Spd`, `+23% Atk Spd` w/ 2-pc bonus, `+12% Crit`) plus 4-piece dodge empowerment and 5-piece Shadow Dash cooldown reset.
- **Workbench Upgrading & Mitigation**: Upgrade weapons (`Lv 1–10`, up to `+150%` base damage), specialize across **3 Seed Doctrines** (*Sweet Potato*, *Taro*, *Corn*), and reinforce armor plating (`Lv 1–10`, `0%–32%` DR combined multiplicatively with diminishing-returns Gear Defense `D/(D+40)`). Full numbers are cataloged in [GAME_STATS_REFERENCE.md](Docs/GAME_STATS_REFERENCE.md).
- **74 Achievements & Cosmetics (`[K]`)**: Track 74 milestones across 8 categories with persistent save state, FIFO unlock toasts, Gold rewards (`+2,000 G`, `+10,000 G`, `+200,000 G`), and Master Farmer Vest cosmetic rewards.

### ⚔️ 4. 100-Day Greenhollow & Heartroot Siege & Monster Evolutions
- **100-Day Story & Wave Escalation (`WaveCampaignMode.HundredDayGreenhollow`, 500 Total Waves)** *(retains explicit `FiveDayMvp` preset; see [MVP Guideline Sync Status](Docs/MVP_GUIDELINE_SYNC_STATUS.md))*:
  - **Days 1–10 (*The Return*)**: 1→5 waves ramping into Tuber Maws.
  - **Days 11–40 (*Corrupted Soil → The First Guardian*)**: Taro Brutes (`Day 11+`), Corn Musketeers (`Day 21+`), culminating in **Day 40 Boss I: Cyclops Tuber Maw**.
  - **Days 41–70 (*The Underground → The Colossus*)**: Uncover the subterranean **Heartroot** (`Day 50`) & broken **Heartroot Regulator** (`Day 60`), culminating in **Day 70 Boss II: Taro Colossus**.
  - **Days 71–100 (*Deepening Corruption → The Last Harvest*)**: Escalating corruption to Arc 10 Crimson Horizon (`Days 91–100`, 6 waves/night), culminating in **Day 100 Final Boss: The Ranger** & stabilizing the **Heartroot Regulator**.
- **30-Second Tactical Intermission**: Prep windows between waves to reposition, drink water, and consume food buffs.
- **Evolving Flora Species**:
  | Crop Archetype | Normal Form | Boss Evolution | Attribute Focus |
  | :--- | :--- | :--- | :--- |
  | **Sweet Potato** | Tuber Maw | Cyclops Tuber Maw | Swarming & Agility |
  | **Taro** | Taro Brute | Taro Colossus | Heavy Armor & Ground Slams |
  | **Corn** | Corn Musketeer | The Ranger | Long-Range Artillery |

### ⏰ 5. Diurnal Time Engine & Smart Sleep
- **18-Minute Daytime Pace**: 1 real minute = 40 in-game minutes.
- **Persistent Activity HUD**: Dynamic banner guides you through 10 optimized farm activities without clutter.
- **Dusk Bell Alert**: Resonates at **15:00 real time (16:00 in-game)**, warning that only 3 minutes remain before dark.
- **Auto-Sleep**: Enforced bedtime at **18:00** transitions the world to night combat.
- **Ripening Crop Warning Modal**: Attempting to sleep early triggers an intelligent confirmation dialog if crops are $\le$ 3 minutes away from harvest, preventing accidental crop neglect.

### 🏡 6. Living Homestead Compound
- **Modular Compound Architecture**: Perimeter fences, north main gate, stone walkways, and outdoor campfire zone.
- **Interactive Stations**: Bed, Indoor Stove, Kitchen Sink, Water Well, Forge Workbench, Wardrobe Mirror, and Merchant Stall.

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
├── FarmBeware.Editor.Tests          (GameplayAndHUDTests 67 + AuditRegression RC01..RC13 31 + M01..M53 77 = 175 EditMode)
└── FarmBeware.PlayMode.Tests        (58 PlayMode Regression & Real-Scene Smoke Tests)
```

- **Zero-GC & Contract Hardening**: 0 runtime `SendMessage` calls, 0 empty `catch {}` blocks, object-pooled enemy HUD/combat paths.
- **Automated Verification**: **67/67** `GameplayAndHUDTests.RunAllTests()`, **175/175** `FarmBeware.Editor.Tests` (`EditMode`), and **58/58** `FarmBeware.PlayMode.Tests` (`PlayMode`, including real-scene `MainScene.unity` smoke gate).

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
