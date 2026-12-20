# Glossary — Farm-Beware Domain Language

Canonical terms shared across design documents, QA reports, and code. Use these exact terms in conversations, specs, and new identifiers.

## Farming & Resources

- **Farmland Plot** *(code alias: `FarmlandTile`)*: A single tillable plot of soil that progresses through `Untilled → Tilled → PlantedDry → PlantedWatered → ReadyToHarvest`. Six plots are unlocked on Day 1; remaining plots stay locked until unlocked via Land Expansion.
- **Crop Freeze Invariant**: Watered crops progress exclusively during the **Day Phase**. Growth freezes completely during the **Night Phase** (including Night Overdrive) and during sleep (`AdvanceDay`).
- **Plant Waterer**: A non-weapon farming tool used solely to water **Farmland Plots** (`Lv 1–3`, `100L / 200L / 350L` capacity, refilled at the Garden Well; `+4% / +8% / +10%` crop growth bonus). Never triggers combat attacks or bare-hands fallback.
- **Bottle of Water**: A consumable/cooking water container (`Lv 1–4`, `100L / 150L / 225L / 300L`, `2 / 3 / 3 / 4` refills/day, repurchase price `2,000 G`) granting **`+50` Hydration per `25L` sip** (`2.0×` ratio). Distinct from the **Plant Waterer**; physical ownership in inventory is required for water-based cooking and drinking.
- **Homestead Upgrades**: The 5 Workbench logistics upgrade tracks in `V0.4`: **Kitchen Sink** (`Lv 1–4`), **Kitchen Stove** (`Lv 1–3`, `3` burners → `4` at `Lv 3`), **Bottle of Water** (`Lv 1–4`), **Plant Waterer** (`Lv 1–3`), and **Hoe** (`Lv 1–3`).
- **Recipe Tier (Cooking)**: The four `V0.4` cooking categories across `13` recipes (`Assets/Data/Recipes/Cooking/`): **Recovery** (`45s–120s`, instant HP heal exempt from buff overwrite), **Small** (`60s–80s`), **Medium** (`120s`), and **Gastronomy** (`200s–300s`, battle buffs).

## Time, Combat & Ambience

- **Day Phase**: The **18-real-minute** daytime cycle (`daytimeDurationRealSeconds = 1080f`, `06:00` → `18:00` in-game; `1` real minute = `40` in-game minutes) where farming, cooking, trading, and upgrades take place.
- **Dusk Bell**: The warning bell at `16:00` in-game (real minute `15:00`) signaling two in-game hours (`3` real minutes) remain before nightfall.
- **Auto-Sleep**: Forced transition at `18:00` in-game that dismisses all open UI modals, restores normal time scale, cancels active player dodge/combat actions, moves the player into the farmhouse kitchen, and starts the **Night Phase**.
- **Night Phase / Night Brawl**: The timerless night combat phase that ends when all enemy waves are defeated. `OldFarmPickup_Truck` is locked during Night (`IsNightRestricted()`).
- **Harvest Moon / Blood Moon**: Special night event on **Days `25, 50, 75, 100`** (`EnemyDayScalingEvaluator.IsHarvestMoonDay`). Renders with the **Gothic Grimdark / Blood Moon** preset throughout that day and night, then reverts visually to **Mediterranean Toon** on **Days `26, 51, 76, 101`** while the **`1.25×` daytime crop growth buff** (`IsHarvestMoonActiveToday`) runs.
- **Bio-Catalyst Night Overdrive**: Voluntary night risk/reward modifier requiring strictly **`2× mat_mutated_root`** (`NightOverdriveEvaluator.DefaultCatalystMaterialId`). Applies **`+15%` enemy speed**, **`+30%` loot drop bonus**, and **`+25%` gold** while maintaining the **Crop Freeze Invariant** (`0×` night growth).
- **Mediterranean Toon & Gothic Grimdark**: The two canonical dual-theme URP Deferred+ ambience profiles orchestrated by `LightingAndAtmosphereDirector` (with `FX_Ambient_Fireflies` vs. `FX_Ambient_Embers`, perceptual Dawn/Dusk stops, and ACES post-processing).
- **Enemy Archetype**: One of six canonical monster forms paired across three crop families — **Tuber Maw** & **Cyclops Tuber Maw** (Sweet Potato), **Taro Brute** & **Taro Colossus** (Taro), **Corn Musketeer** & **The Ranger** (Corn). Only **Tuber Maw** uses the low-HP *Tunnel Rush* retreat-and-heal behavior.

## Narrative

- **Heartroot**: The radiation-corrupted ancient root beneath Greenhollow that drives the 100-day campaign premise (*Greenhollow & Heartroot*).

## Deprecated / Synonym Mapping

| Avoid | Use instead |
|---|---|
| `Corn Musket` | **Corn Musketeer** |
| `Corn Ranger` | **The Ranger** |
| `Purple Yam Cake` | **Purple Taro Cake** |
| `growing media slot` | **Farmland Plot** |
| `watering container` | **Plant Waterer** (for farming) or **Bottle of Water** (for drinking/cooking) |
