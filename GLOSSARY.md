# Glossary — Farm-Beware Domain Language

Canonical terms shared across design documents, QA reports, and code. Use these exact terms in conversations, specs, and new identifiers.

## Farming & Resources

- **Farmland Plot** *(code alias: `FarmlandTile`)*: A single tillable plot of soil that progresses through `Untilled → Tilled → PlantedDry → PlantedWatered → ReadyToHarvest`. Six plots are unlocked on Day 1; remaining plots stay locked until unlocked via Land Expansion.
- **Crop Freeze Invariant**: Watered crops progress exclusively during the **Day Phase**. Growth freezes completely during the **Night Phase** (including Night Overdrive) and during sleep (`AdvanceDay`).
- **Plant Waterer**: A non-weapon farming tool used solely to water **Farmland Plots** (100L capacity, refilled at the Garden Well). Never triggers combat attacks or bare-hands fallback.
- **Bottle of Water**: A consumable/cooking water container (100L, repurchase price `5,000 G`) used for drinking and kitchen recipes. Distinct from the **Plant Waterer**.
- **Recipe Tier (Cooking)**: The three official MVP V0.1 cooking-time tiers: **Recovery** (`20s`), **Stamina** (`30s`), and **Battle** (`45s`).

## Time & Combat

- **Day Phase**: The 18-real-minute daytime cycle (`06:00` → `18:00` in-game) where farming, cooking, trading, and upgrades take place.
- **Dusk Bell**: The warning bell at `16:00` in-game (real minute `15:00`) signaling two in-game hours remain before nightfall.
- **Auto-Sleep**: Forced transition at `18:00` in-game that dismisses all open UI modals, restores normal time scale, cancels active player dodge/combat actions, moves the player into the farmhouse kitchen, and starts the **Night Phase**.
- **Night Phase / Night Brawl**: The timerless night combat phase that ends when all enemy waves are defeated.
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
