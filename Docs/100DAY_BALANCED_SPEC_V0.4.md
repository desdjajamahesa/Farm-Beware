# Spesifikasi Rebalancing Kampanye 100 Hari — Farm-Beware (`V0.4`)

> **Status Dokumen:** **Implemented in `V0.4`** — lihat [`GAME_STATS_REFERENCE.md`](GAME_STATS_REFERENCE.md) untuk angka runtime terbaru (SSOT). *(Catatan: durasi siang runtime aktual di `MainScene.unity` & `DayNightTimeManager.Awake()` dipertahankan pada `1080s` / 18 menit real).*  
> **Baseline Teknis:** [`GAME_STATS_REFERENCE.md`](GAME_STATS_REFERENCE.md) (`V0.4`, `Rafi-branch` @ `c68bd6a`, **`264/264` Passed**) & [`MVP Version Guideline V0.1`](MVP%20Version%20Guideline%20V0%201/MVP%20Version%20Guideline%20V0%201%203d697560e11a80f8b396d0dcc1cfbc28.md)  
> **Mandat Final:** **ONLY 100-DAY CAMPAIGN (Greenhollow & Heartroot, Day 1 – Day 100)**. Konsep dan preset `FiveDayMvp` dihapus total dari wave schedule, scaling musuh, ekonomi, dan dokumentasi referensi.

---

## Ringkasan Eksekutif

Audit terhadap `Alpha 0.3.0` menemukan 5 cacat sistemik ketika kampanye dipindahkan ke loop **100 Hari / 500 Wave**:
1. **Soft-Lock Boss Core & Ult Lv 6:** Setiap jalur spesialisasi membutuhkan `6` Boss Core dan `5` Boss Kills, tetapi kampanye 100 hari hanya menjadwalkan 1 kali kemunculan tiap boss (Day 40, 70, 100), sementara `Cob Core` tidak dijual di Merchant (`0` suplai sebelum Day 100).
2. **Ketimpangan Combat Scaling & Flat Armor:** `Taro Path Flat Armor (-15)` diterapkan setelah persentase DR (Tahap 4), membuat pemain hampir kebal (`1 DMG`) di Day 15–50 sekaligus meniadakan ancaman serangan normal di Day 100; sementara `Plating Lv 1 → Lv 2` membebankan `300 G` untuk `0% DR`, dan belum ada armor set mid-to-late game untuk build Taro & Corn.
3. **Hiper-Inflasi Ekonomi & Bottleneck Logistik:** Harga `Land Expansion Deed` datar (`2,500 G` per 2 plot) membuat 16 plot terbuka sebelum Day 12, menghasilkan surplus jutaan Gold tanpa sink progresif; sementara cuci crop `10s/item` di Sink dan botol `100L` (`2×` isi ulang = `200L/hari` vs `270 Thirst/hari`) menciptakan bottleneck dan defisit hidrasi kronis.
4. **Kesenjangan Resep & Gastronomy Buff:** 4 buff `CombatStatModifiers` (`Agility Surge`, `Iron Root Stance`, `Berserker Harvest`, `Reflective Shell`) belum terhubung ke resep dapur, dan `Instant Recovery Food` (`+10%/+25%/+50% HP`) belum tersedia untuk menghadapi Boss DMG Day 70–100.
5. **Fatigue Kampanye ~47 Jam:** Siang `1080s` (18 menit) × 100 hari + 500 wave dengan `30s` intermission menghasilkan durasi total ~47 jam yang rentan memicu kejenuhan tanpa fitur anti-fatigue.

---

## Bagian 1: Change Log Keputusan Desain

| Kategori | Masalah Lama (`V0.3.0`) | Solusi 100-Day Final (`V0.4`) | Skrip / Asset Terdampak |
|---|---|---|---|
| **1. Campaign Scope** | `WaveCampaignMode.FiveDayMvp` & `GetFiveDayMvpSchedule()` masih aktif sebagai preset di engine dan dokumen; referensi ekonomi masih memakai basis 5 hari. | **Hapus total `FiveDayMvp`**. Seluruh wave, scaling, boss schedule, ekonomi, resep, dan achievement berjalan pada **1 lintasan tunggal Day 1–100 (*Greenhollow & Heartroot*)**. | `WaveProgressionEngine.cs`, `EnemyDayScalingEvaluator.cs`, `NightBrawlManager.cs`, `GAME_STATS_REFERENCE.md` |
| **2. Boss Core Soft-Lock & Merchant** | Tiap path butuh `6` Boss Core + `5` Boss Kills, namun hanya ada 3 boss encounter total (Day 40, 70, 100). `Cyclops Eye` (`1,000 G`) & `Colossus Core` (`1,500 G`) dijual di Merchant, sedangkan `Cob Core` tidak dijual (`—`). | **Hapus seluruh 3 Boss Core dari stok beli Merchant** (`buyPrice = 0`, tetap bisa dijual `600 / 900 / 1,200 G`). Tambah jadwal **Recurring & Vanguard Boss** (18 encounter total, **17 sebelum Day 100**) + drop **`2×` Core** pada Story Climax (Day 40, 70, 90, 96, 100) → suplai organik **`7× Cyclops Eye`, `8× Colossus Core`, `6× Cob Core` sebelum Day 100** (`8×` pasca-Day 100). | `WaveProgressionEngine.cs`, `EnemyBase.cs`, `Assets/Data/Items/Materials/mat_cyclops_eye.asset`, `mat_colossus_core.asset`, `mat_cob_core.asset`, `MerchantInventory` |
| **3. Enemy Scaling Day 1–100** | DMG scaling `1.0x → 2.35x` membuat Ranger Mortar Day 100 (`141 Raw`) terlalu menghukum build ringan, dan Gold drop normal `200–500 G` × `2.75x` memicu inflasi masif pada 500 wave. | Pertahankan HP `1.00× → 4.00×` & Armor `1.00× → 1.75×`. Kalibrasi **DMG `1.00× → 2.15×`** (D10: `1.12×`, D40: `1.45×`, D70: `1.80×`, D100: `2.15×`). Turunkan base gold drop monster normal `200–500 G` → **`120–260 G`** dengan scaling **`1.00× → 2.00×`**. | `EnemyDayScalingEvaluator.cs`, `Assets/Data/Enemies/*.asset` |
| **4. Taro Path Flat Armor** | Flat Armor `-15` diterapkan di **Tahap 4 (post-DR)**, membuat hit normal/early-mid game menjadi `1 DMG` (invincible) dan di Day 100 membuat Ranger (`60`) turun menjadi `4 DMG`. | Pindahkan Flat Armor ke **Tahap 2 (pre-DR)**, skalakan per level node **`flatArmor = 2 + (taroNodeLevel × 2)`** (`4` di Lv 1 → `14` di Lv 6 Ult), dan terapkan floor **`35%` Raw DMG**: `PostFlat = max(Raw * 0.35, Raw - flatArmor)` sebelum Combat Modifier & Combined DR (hard cap `75%`). | `PlayerStats.cs`, `EquipmentUpgradeEvaluator.cs`, `CombatStatModifiers.cs` |
| **5. Armor Plating Lv 1 → Lv 2** | Plating Lv 2 memakan biaya `300 G` tetapi tetap memberi **`0% DR`** (dead upgrade). Lonjakan harga Lv 6 (`1,800 G`) ke Lv 7 (`12,500 G`) terlalu ekstrem (`6.94×`). | Kurva baru Lv 1–10 mulus tanpa dead level: **`0% / 2% / 4% / 6% / 9% / 12% / 16% / 21% / 26% / 32%` DR** dengan biaya **`0 / 400 / 900 / 1,800 / 3,200 / 6,000 / 12,000 / 22,000 / 34,000 / 48,000 G`** (Total **`128,300 G`**). | `EquipmentUpgradeEvaluator.cs`, `PlayerArmorUpgradeState.cs` |
| **6. Armor Set Mid-to-Late Game** | Hanya tersedia 1 set armor (*Sweet Potato Set*, `28,500 G`, `+100 HP`, `+16 DEF`). Pemain build Taro & Corn tidak memiliki progresi gear lanjutan untuk Arc 5–10. | Tambah **Taro Combat Set (5 pcs, `72,000 G`, `+160 HP`, `+32 DEF` = `44.44%` Gear DR, EHP `688.2` w/ Lv 10 Plating)** & **Corn Combat Set (5 pcs, `84,000 G`, `+110 HP`, `+22 DEF` = `35.48%` Gear DR, EHP `478.7`, `+20% Crit`, `+20% Crit DMG`)** beserta Set Bonus 2/4/5-pc. | `EquipmentUpgradeEvaluator.cs`, `Assets/Data/Items/Equipment/item_*.asset` |
| **7. Ekonomi & Logistik Dapur/Air** | Land Expansion datar `2,500 G` per deed; cuci crop `10s/item` (60 crop = 10 menit real hanya berdiri di sink); `Bottle of Water` `100L` × `2` refill (`200L/hari`) defisit vs `270 Thirst/hari`. | **Land Expansion bertingkat** (`8k / 20k / 45k / 85k / 140k G` = `298,000 G`). Tambah **Sink Lv 1–4** (`122k G`, batch wash hingga `8` item / `2.5s`), **Stove Lv 1–3** (`90k G`, hingga `-45%` waktu masak + 4 burner), **Water Bottle Lv 1–4** (`100L→300L`, `2→4` refill/hari, `105k G`), **Plant Waterer Lv 1–3** (`100L→350L`, `55k G`). | `DailyEconomyManager.cs`, `KitchenSinkInteractable.cs`, `KitchenStove.cs`, `PlayerWaterBottle.cs`, `WaterWellInteractable.cs` |
| **8. Defisit Hidrasi & Lapar** | Thirst drain `0.25/s` (`270/hari` pada 1080s) memicu dehidrasi bahkan dengan `2×` isi botol (`200L`). | Kalibrasi drain siang menjadi **Thirst `0.18/s`** & **Hunger `0.15/s`** (`129.6 Thirst` & `108 Hunger` per siang 720s). Dikombinasikan dengan Bottle Lv 2–4 (`150L–300L`), kebutuhan hidrasi & memasak tercukupi. | `PlayerStats.cs`, `PlayerWaterBottle.cs` |
| **9. Gastronomy Buff, Instant Heal & Makanan Malam** | 4 Gastronomy buff (`Agility Surge`, `Iron Root Stance`, `Berserker Harvest`, `Reflective Shell`) terisolasi di kode tanpa resep; tidak ada Instant Heal; dokumen lama masih menyebut batas 3 slot makanan. | Hubungkan **4 Gastronomy Buff** ke 4 resep Large/Master. Tambah **3 Instant Recovery Food (`+10% / +25% / +50% Max HP`)** yang kebal overwrite buff aktif. Tetapkan aturan tunggal malam: **Unlimited carry + `3.0s` cooldown (`Bottle of Water` exempt) + Non-stacking Battle Buff**. | `Assets/Data/Recipes/Cooking/*.asset`, `Assets/Data/Items/Food/*.asset`, `PlayerBuffManager.cs`, `InventoryComponent.cs`, `NightBrawlManager.cs` |
| **10. Pacing 100 Hari Anti-Fatigue** | Siang `1080s` (18m) × 100 + 500 wave (`30s` intermission) = ~47 jam playtime dengan repetisi tinggi di Arc 2–8. | Kalibrasi **Siang `720s` (12m)** + crop growth proporsional (`SP 240s`, `Taro/Corn 600s`), **Early Sleep tanpa penalti** (+buff *Well-Rested* `+10% Stamina Regen` Wave 1), **Intermission `15s` (normal) / `30s` (boss)** + tombol **Skip `[F]`**, serta **Night Events** (Elite Surge & Harvest Moon). | `DayNightTimeManager.cs`, `WaveProgressionEngine.cs`, `CropData.cs`, `NightBrawlManager.cs` |

---

## Bagian 2: Tabel Pacing & Boss Schedule Day 1–100

### 2.1 Distribusi 10 Story Arcs, 500 Waves, Boss Schedule & Estimasi Performa Player

Seluruh kampanye **Greenhollow & Heartroot** mencakup **100 hari** dan **tepat `500` cumulative waves**:
- **Day 1–4**: Ramp `1 → 2 → 3 → 4` wave (`10` waves).
- **Day 5–90**: `5` wave/malam (`86 × 5 = 430` waves).
- **Day 91–100**: `6` wave/malam (`10 × 6 = 60` waves).
- **Total Kumulatif Day 100**: `10 + 430 + 60 = 500` waves.

| Arc & Hari | Judul Story Arc | Wave/Malam & Total Wave (Kumulatif) | Enemy Roster & Event Khusus | Jadwal Boss (Debut / Recurring / Climax) & Drop Core | Scaling Musuh (`HP / DMG / Armor / Gold`) | Target Gear & Estimasi DPS / EHP Player |
|---|---|---:|---|---|---|---|
| **Arc 1**<br>Day 1–10 | **The Return** | D1–4: `1–4`<br>D5–10: `5`<br>**40** (`40`) | `Tuber Maw` only (4–6/wave).<br>D10: *Soil Discovery* event. | — | HP: `1.00× → 1.25×`<br>DMG: `1.00× → 1.12×`<br>Armor: `1.00×`<br>Gold: `1.00× → 1.10×` | Cleaver Lv 1–3 (`25–33` base)<br>Plating Lv 1–2 (`0–2%`)<br>**DPS:** `45–68` \| **EHP:** `100–130` |
| **Arc 2**<br>Day 11–20 | **The Corrupted Soil** | `5` / malam<br>**50** (`90`) | `Tuber Maw` + `Taro Brute` (5–6/wave).<br>D15: *Elite Root Surge*. | — | HP: `1.25× → 1.55×`<br>DMG: `1.12× → 1.24×`<br>Armor: `1.00× → 1.08×`<br>Gold: `1.10× → 1.25×` | Cleaver Lv 4–5 (`36–40`)<br>2–3 Pc SP Set + Plating Lv 3–4<br>**DPS:** `78–105` \| **EHP:** `165–225` |
| **Arc 3**<br>Day 21–30 | **The Three Seeds** | `5` / malam<br>**50** (`140`) | `Tuber Maw` + `Taro Brute` + `Corn Musketeer` (5–7/wave).<br>D25: *Harvest Moon*. | — | HP: `1.55× → 1.85×`<br>DMG: `1.24× → 1.34×`<br>Armor: `1.08× → 1.16×`<br>Gold: `1.25× → 1.40×` | Cleaver/Slingshot Lv 5–6 (`40–44`)<br>5/5 SP Set + Plating Lv 5 (`9%`)<br>**DPS:** `115–145` \| **EHP:** `260–308` |
| **Arc 4**<br>Day 31–40 | **The First Guardian** | `5` / malam<br>**50** (`190`) | Semua 3 family (6–7/wave).<br>D35: *Elite Pack Night*. | **Day 40 (Debut Climax):**<br>**Cyclops Tuber Maw** (`2× Cyclops Eye`) | HP: `1.85× → 2.15×`<br>DMG: `1.34× → 1.45×`<br>Armor: `1.16× → 1.25×`<br>Gold: `1.40× → 1.50×` | Weapon Lv 6–7 (`44–48`) + Path Lv 1<br>5/5 SP Set + Plating Lv 6 (`12%`)<br>**DPS:** `155–185` \| **EHP:** `318–350` |
| **Arc 5**<br>Day 41–50 | **The Underground** | `5` / malam<br>**50** (`240`) | Semua 3 family + Elite chance `15%` (6–7/wave).<br>D50: *Heartroot Pulse*. | **Day 45 (Recurring):** Cyclops (`1× Eye`)<br>**Day 50 (Recurring):** Cyclops (`1× Eye`) | HP: `2.15× → 2.45×`<br>DMG: `1.45× → 1.57×`<br>Armor: `1.25× → 1.33×`<br>Gold: `1.50× → 1.60×` | Weapon Lv 7–8 (`48–51`) + Path Lv 3<br>Transisi **Taro / Corn Set** + Plating Lv 7<br>**DPS:** `195–230` \| **EHP:** `380–460` |
| **Arc 6**<br>Day 51–60 | **The Broken Regulator** | `5` / malam<br>**50** (`290`) | Semua 3 family + Elite chance `20%` (6–8/wave).<br>D58: *Regulator Surge*. | **Day 55 (Recurring):** Cyclops (`1× Eye`)<br>**Day 60 (Recurring):** Cyclops (`1× Eye`) → *SP Ult Lv 6 Ready!* | HP: `2.45× → 2.75×`<br>DMG: `1.57× → 1.68×`<br>Armor: `1.33× → 1.42×`<br>Gold: `1.60× → 1.70×` | Weapon Lv 8 (`51`) + SP Path Lv 6 Ult<br>Full Taro/Corn Set + Plating Lv 7–8<br>**DPS:** `245–290` \| **EHP:** `440–580` |
| **Arc 7**<br>Day 61–70 | **The Colossus** | `5` / malam<br>**50** (`340`) | Dominasi `Taro Brute` + `Corn Musketeer` (7–8/wave).<br>D65: *Harvest Moon*. | **Day 70 (Debut Climax):**<br>**Taro Colossus** (`2× Colossus Core`) | HP: `2.75× → 3.05×`<br>DMG: `1.68× → 1.80×`<br>Armor: `1.42× → 1.50×`<br>Gold: `1.70× → 1.80×` | Weapon Lv 9 (`55`) + Taro/Corn Lv 2<br>Taro/Corn Set + Plating Lv 8 (`21%`)<br>**DPS:** `295–345` \| **EHP:** `480–620` |
| **Arc 8**<br>Day 71–80 | **The Deepening Corruption** | `5` / malam<br>**50** (`390`) | Elite chance `25%` (7–8/wave).<br>D78: *Sniper Ambush*. | **Day 75:** Colossus (`1× Core`)<br>**Day 78 (Vanguard):** The Ranger (`1× Cob Core`)<br>**Day 80:** Colossus (`1× Core`) | HP: `3.05× → 3.37×`<br>DMG: `1.80× → 1.92×`<br>Armor: `1.50× → 1.58×`<br>Gold: `1.80× → 1.87×` | Weapon Lv 9–10 (`55–63`) + Path Lv 4<br>Taro/Corn Set + Plating Lv 9 (`26%`)<br>**DPS:** `350–410` \| **EHP:** `520–650` |
| **Arc 9**<br>Day 81–90 | **The Final Preparation** | `5` / malam<br>**50** (`440`) | Elite chance `30%` (7–8/wave).<br>D85: *Dual Guardian Siege*. | **Day 82:** Ranger Vanguard (`1× Cob`)<br>**Day 85 (Dual):** Cyclops (`1× Eye`) + Colossus (`1× Core`)<br>**Day 86:** Ranger Vanguard (`1× Cob`)<br>**Day 90 (Climax):** Colossus (`2× Core`) → *Taro Ult Lv 6 Ready!* | HP: `3.37× → 3.68×`<br>DMG: `1.92× → 2.03×`<br>Armor: `1.58× → 1.67×`<br>Gold: `1.87× → 1.93×` | Weapon Lv 10 (`63` / `55`) + Taro Ult Lv 6<br>Taro/Corn Set + Plating Lv 9–10 (`32%`)<br>**DPS:** `410–480` \| **EHP:** `560–688` |
| **Arc 10**<br>Day 91–100 | **The Last Harvest** | `6` / malam<br>**60** (`500`) | Crimson Corruption Sky; 8/wave; Elite `35%`. | **Day 92:** Ranger Vanguard (`1× Cob`)<br>**Day 95:** Colossus (`1× Core`)<br>**Day 96 (Vanguard Climax):** Ranger (`2× Cob`) → *Corn Ult Lv 6 Ready!*<br>**Day 100 (True Form Climax):** **The Ranger** (`2× Cob Core`) | HP: `3.68× → 4.00×`<br>DMG: `2.03× → 2.15×`<br>Armor: `1.67× → 1.75×`<br>Gold: `1.93× → 2.00×` | All Max Lv 10 + 3 Paths Ult Lv 6<br>Full Set + Gastronomy Buffs<br>**DPS:** `480–580+` \| **EHP:** `688.2` *(Taro)* / `478.7` *(Corn)* |

---

### 2.2 Ringkasan Akumulasi Boss Core & Kill Milestones (Zero Soft-Lock)

Setiap Specialization Path membutuhkan **`6` Boss Core** (`1` di Lv 2, `2` di Lv 4, `3` di Lv 6 Ult) dan **`5` total Boss Kills** di Lv 6. Tabel di bawah membuktikan semua syarat terpenuhi **secara organik sebelum Day 100 tanpa Merchant**:

| Milestone Hari | Boss Encounter | Cyclops Eye (Kumulatif) | Colossus Core (Kumulatif) | Cob Core (Kumulatif) | Total Boss Kills | Unlock Spesialisasi Terbuka |
|---|---|---:|---:|---:|---:|---|
| **Day 40** | Cyclops Tuber Maw (Debut) | **2** | 0 | 0 | **1** | Sweet Potato Lv 2 (`1×`) |
| **Day 45** | Cyclops Tuber Maw (Rec.) | **3** | 0 | 0 | **2** | Sweet Potato Lv 4 (`2×` total `3`) |
| **Day 50 – 55** | Cyclops Tuber Maw (×2) | **5** | 0 | 0 | **4** | Persiapan Sweet Potato Ult |
| **Day 60** | Cyclops Tuber Maw (Rec.) | **6** | 0 | 0 | **5** | **Sweet Potato Ult Lv 6** (`6` Core + `5` Kills) |
| **Day 70** | Taro Colossus (Debut) | 6 | **2** | 0 | **6** | Taro Lv 2 (`1×`) |
| **Day 75** | Taro Colossus (Rec.) | 6 | **3** | 0 | **7** | Taro Lv 4 (`2×` total `3`) |
| **Day 78** | The Ranger (Vanguard) | 6 | 3 | **1** | **8** | Corn Lv 2 (`1×`) |
| **Day 80** | Taro Colossus (Rec.) | 6 | **4** | 1 | **9** | — |
| **Day 82** | The Ranger (Vanguard) | 6 | 4 | **2** | **10** | — |
| **Day 85** | Dual: Cyclops + Colossus | **7** | **5** | 2 | **12** | Buffer `+1` Cyclops Eye |
| **Day 86** | The Ranger (Vanguard) | 7 | 5 | **3** | **13** | Corn Lv 4 (`2×` total `3`) |
| **Day 90** | Taro Colossus (Climax `2×`) | 7 | **7** | 3 | **14** | **Taro Ult Lv 6** (`6` Core + `1` cadangan) |
| **Day 92** | The Ranger (Vanguard) | 7 | 7 | **4** | **15** | — |
| **Day 95** | Taro Colossus (Rec.) | 7 | **8** | 4 | **16** | Buffer `+2` Colossus Core |
| **Day 96** | The Ranger (Vanguard `2×`) | 7 | 8 | **6** | **17** | **Corn Ult Lv 6 (`Triple Threat` siap sebelum Day 100!)** |
| **Day 100** | The Ranger (True Form `2×`) | **7** | **8** | **8** | **18** | Total Kampanye (`17` pre-D100, `18` total) |

---

### 2.3 Rebalanced Armor Plating & 2 Armor Set Mid-to-Late Game

#### A. Kurva Workbench Armor Plating (`Lv 1` – `Lv 10`) — Fix Dead Level Lv 2
| Plating Level | Biaya Upgrade | Total Kumulatif | Plating DR *(≥1 pc)* | Combined DR (Sweet Potato `16 DEF`) | Combined DR (Corn `22 DEF`) | Combined DR (Taro `32 DEF`) |
| :---: |---:|---:|---:|---:|---:|---:|
| **Lv 1** | — | `0 G` | `0%` | `28.57%` | `35.48%` | `44.44%` |
| **Lv 2** | `400 G` | `400 G` | **`2%`** | `30.00%` | `36.77%` | `45.56%` |
| **Lv 3** | `900 G` | `1,300 G` | **`4%`** | `31.43%` | `38.06%` | `46.67%` |
| **Lv 4** | `1,800 G` | `3,100 G` | **`6%`** | `32.86%` | `39.35%` | `47.78%` |
| **Lv 5** | `3,200 G` | `6,300 G` | **`9%`** | `35.00%` | `41.29%` | `49.44%` |
| **Lv 6** | `6,000 G` | `12,300 G` | **`12%`** | `37.14%` | `43.23%` | `51.11%` |
| **Lv 7** | `12,000 G` | `24,300 G` | **`16%`** | `40.00%` | `45.81%` | `53.33%` |
| **Lv 8** | `22,000 G` | `46,300 G` | **`21%`** | `43.57%` | `49.03%` | `56.11%` |
| **Lv 9** | `34,000 G` | `80,300 G` | **`26%`** | `47.14%` | `52.26%` | `58.89%` |
| **Lv 10 (Max)** | `48,000 G` | **`128,300 G`** | **`32%`** | **`51.43%`** | **`56.13%`** | **`62.22%`** |

#### B. Taro Combat Set (5 Pieces — Heavy Tank & Poise Breaker, Buka di Arc 5 / Day 41+)
| Nama Item | Asset ID | Slot | Harga Beli / Jual | Bonus HP | Bonus DEF | Move Spd | Atk Spd | Crit% | Stat Spesial |
|---|---|---|---:|---:|---:|---:|---:|---:|---|
| **Taro Horn Helm** | `item_taro_horn_helm` | Head | `10,000 G` / `3,500 G` | `+25` | `+6` | `+0%` | `+0%` | `+0%` | `+5%` Poise DMG |
| **Colossus Bark Plate** | `item_colossus_bark_plate` | Chest | `22,000 G` / `7,700 G` | **`+55`** | **`+12`** | `+0%` | `+0%` | `+0%` | `+8%` Knockback Res |
| **Iron Root Gauntlets** | `item_iron_root_gauntlets` | Gloves | `12,000 G` / `4,200 G` | `+20` | `+4` | `+0%` | `+5%` | `+0%` | `+10%` Heavy DMG |
| **Earthshaker Greaves** | `item_earthshaker_greaves` | Boots | `12,000 G` / `4,200 G` | `+25` | `+5` | `+5%` | `+0%` | `+0%` | `+10%` Poise DMG |
| **Heartroot Talisman** | `item_heartroot_talisman` | Accessory | `16,000 G` / `5,600 G` | `+35` | `+5` | `+0%` | `+0%` | `+5%` | `+5%` Healing Received |
| **TOTAL GEAR (5/5)** | `Taro Combat Set` | All 5 Slots | **`72,000 G`** | **`+160` (`260 HP`)** | **`+32`** (`44.44%` DR) | `+5%` | `+5%` | `+5%` | **EHP Lv 10: `688.2`** |

- **Set Bonus `Taro Combat Set`**:
  - **2 Pieces**: **`+15% Poise Damage`** & **`+15% Knockback Resistance`**.
  - **4 Pieces**: **`+12% Heavy Attack Damage`** & Passive Super Armor saat startup Heavy Attack.
  - **5+ Pieces**: **Root Counter Shockwave** — setelah memblokir atau menerima hit saat Super Armor, serangan Heavy berikutnya memberi **`+25%` Bonus DMG** + shockwave `2.5m` (ICD `6.0s`).

#### C. Corn Combat Set (5 Pieces — Ranged Crit & Artillery, Buka di Arc 5 / Day 41+)
| Nama Item | Asset ID | Slot | Harga Beli / Jual | Bonus HP | Bonus DEF | Move Spd | Atk Spd | Crit% | Stat Spesial |
|---|---|---|---:|---:|---:|---:|---:|---:|---|
| **Ranger Sight Visor** | `item_ranger_sight_visor` | Head | `12,000 G` / `4,200 G` | `+20` | `+4` | `+2%` | `+0%` | **`+6%`** | `+5%` Crit DMG |
| **Golden Husk Coat** | `item_golden_husk_coat` | Chest | `25,000 G` / `8,750 G` | **`+35`** | **`+8`** | `+3%` | `+0%` | `+4%` | `+5%` Crit DMG |
| **Kernel Trigger Bracers** | `item_kernel_trigger_bracers` | Gloves | `14,000 G` / `4,900 G` | `+15` | `+3` | `+0%` | **`+8%`** | `+5%` | `+5%` Crit DMG |
| **Stalker Tread Boots** | `item_stalker_tread_boots` | Boots | `14,000 G` / `4,900 G` | `+20` | `+4` | **`+7%`** | `+0%` | `+0%` | `-10%` Dodge Stamina |
| **Golden Cob Emblem** | `item_golden_cob_emblem` | Accessory | `19,000 G` / `6,650 G` | `+20` | `+3` | `+0%` | `+4%` | `+5%` | `+5%` Crit DMG |
| **TOTAL GEAR (5/5)** | `Corn Combat Set` | All 5 Slots | **`84,000 G`** | **`+110` (`210 HP`)** | **`+22`** (`35.48%` DR) | **`+12%`** | **`+12%`** | **`+20%`** | **`+20%` Crit DMG \| EHP Lv 10: `478.7`** |

- **Set Bonus `Corn Combat Set`**:
  - **2 Pieces**: **`+12% Projectile Speed`** & **`+10% Ranged Range`**.
  - **4 Pieces**: **`+20% Critical Damage`** tambahan (menumpuk dengan stat piece menjadi total **`+40%` Crit DMG**) & `+1` Pierce pada Heavy Volley.
  - **5+ Pieces**: **Golden Ricochet** — setiap Critical Hit memulihkan **`8` Stamina** dan memicu *mini-kernel burst* **`35%` weapon DMG** ke 1 musuh terdekat (`r = 3.5m`, ICD `1.5s`).

---

### 2.4 Verifikasi Mitigasi & Taro Flat Armor Pre-DR (`V0.4`)

Formula pipeline baru (`PlayerStats.TakeDamage`):
1. **Tahap 1 — Parry / Dodge i-Frames**: `0` DMG jika aktif.
2. **Tahap 2 — Taro Path Flat Armor (Pre-DR) & Combat Modifier**:
   - `taroFlatArmor = 2 + (taroNodeLevel × 2)` → `4` (Lv 1), `6` (Lv 2), `8` (Lv 3), `10` (Lv 4), `12` (Lv 5), **`14` (Lv 6 Ult)**.
   - Floor **`35%` Raw DMG**: $\text{PostFlat} = \max\bigl(\text{Raw} \times 0.35,\; \text{Raw} - \text{taroFlatArmor}\bigr)$.
   - Terapkan `CombatStatModifiers.DamageMitigationRatio` (contoh: *Thick Skin* `10%`, *Iron Root Stance* `25%`).
3. **Tahap 3 — Combined Armor Mitigation (Gear DR + Plating DR, hard cap `75%`)**:
   - $\text{Total DR} = \min\bigl(0.75,\; 1 - (1 - \text{Gear DR})(1 - \text{Plating DR})\bigr)$.
   - $\text{Final DMG} = \max\bigl(1,\; \text{round}(\text{AfterMod} \times (1 - \text{Total DR}))\bigr)$.

| Skenario Pertarungan | Raw DMG | Naked (`100 HP`) | SP Set Lv 10 (`51.43%`, `200 HP`) | Corn Set Lv 10 (`56.13%`, `210 HP`) | Taro Set Lv 10 (`62.22%`, `260 HP`) | Taro Set Lv 10 + Taro Path *(No Food)* | Taro Set Lv 10 + Taro Ult + *Iron Root* (`25%`) |
|---|---:|---:|---:|---:|---:|---:|---:|
| **D20 Taro Brute** (`1.24×`) | `31` | `31` *(4 hit)* | `15` *(14 hit)* | `14` *(15 hit)* | `12` *(22 hit)* | **`9`** *(Node Lv 2: `6` flat, `29 hit`)* | **`7`** *(38 hit)* |
| **D40 Cyclops Contact** (`1.45×`) | `44` | `44` *(3 hit)* | `21` *(10 hit)* | `19` *(12 hit)* | `17` *(16 hit)* | **`12`** *(Node Lv 3: `8` flat, `22 hit`)* | **`9`** *(29 hit)* |
| **D70 Colossus Contact** (`1.80×`) | `81` | `81` *(2 hit)* | `39` *(6 hit)* | `36` *(6 hit)* | `31` *(9 hit)* | **`24`** *(Node Lv 4: `10` flat, `13 hit`)* | **`17`** *(18 hit)* |
| **D100 Ranger Mortar** (`2.15×`) | `129` | `129` *(1-shot!)* | `63` *(4 hit)* | `57` *(4 hit)* | `49` *(6 hit)* | **`39`** *(Node Lv 6: `14` flat + `10%` Thick Skin, `299 HP` = `8 hit`)* | **`28`** *(`299 HP` = `11 hit`)* |

> **Kesimpulan Balance:** Taro Path tidak lagi menciptakan invincibility `1 DMG` di early/mid-game, tetapi tetap menjadi build tank terkuat di Day 100 (`8–11 hit` terhadap boss tersakit vs `4 hit` untuk build assassin/ranged).

---

### 2.5 Opsi Rekomendasi Pacing Anti-Fatigue (100 Hari)

Durasi default `1080s` siang + `30s` intermission untuk 500 wave menghasilkan total waktu bermain **`~46.7 jam`** (berisiko fatigue berat pada Arc 4–8). Tiga pilar berikut memangkas playtime menjadi **`~22–26 jam`** yang padat tanpa memotong satu pun dari 100 hari maupun 500 wave:

1. **Durasi Siang Ideal `720s` (12 Menit Real) + Skala Crop Proporsional:**
   - `06:00 → 18:00` in-game (`1 menit real = 60 menit in-game`). Dusk Bell pada menit ke-`10:00` (`600s`).
   - Waktu tumbuh tanaman diskalakan proporsional (`2/3×`): **Sweet Potato `240s` (4 menit)**, **Taro & Corn `600s` (10 menit)** — menjaga ritme 2× panen Sweet Potato + 1× panen Taro/Corn per hari tetap identik, sekaligus menghemat `6 menit × 100 hari = 10 jam` waktu tunggu pasif.
2. **Fitur Early Sleep Tanpa Penalti Berlebihan:**
   - Pemain bebas tidur kapan saja setelah selesai bertani/memasak (dialog konfirmasi hanya muncul jika ada crop `< 60s` menuju panen).
   - **Bonus *Well-Rested***: Tidur lebih awal sebelum Dusk Bell memberi **`+10% Stamina Regen`** pada Wave 1 malam tersebut.
3. **Intermission Adaptif (`15s` / `30s`) + Tombol Skip `[F]` + Night Events:**
   - Kurangi jeda antar-wave normal dari `30s` → **`15s`** (pertahankan **`30s`** khusus sebelum Wave Boss untuk makan Battle Food), plus tombol **`[F] Start Next Wave Immediately`** yang memberi bonus **`+100 G`**.
   - Variasi event antar-arc: **Elite Surge Night** (setiap hari kelipatan `5` non-boss: 2 musuh menjadi Elite HP `1.8×` + drop `2×` Material & Gold) dan **Harvest Moon Night** (hari kelipatan `25`: kecepatan tumbuh crop hari berikutnya `+25%`).

---

## Bagian 3: Tabel Ekonomi 100 Hari

### 3.1 Proyeksi Income vs Gold Sink per 20 Hari (`Day 1 – Day 100`)

Asumsi baseline pemain aktif rata-rata: kombinasi Sweet Potato (aktif) & Taro/Corn (pasif), menjual `~75%` hasil panen dan menyisihkan `~25%` untuk memasak buff/heal, memanfaatkan Order Board (`1.2×`) secara berkala, serta menyelesaikan milestone Achievement.

| Periode (20 Hari) | Plot Aktif | Income Farming (Net Seed) | Income Combat & Boss | Reward Achievement | Total Income Periode | Target Gold Sinks Utama Periode | Total Gold Sink | Saldo Kumulatif (Net) |
|---|---|---:|---:|---:|---:|---|---:|---:|
| **Day 1 – 20**<br>*(Arc 1–2)* | `6 → 10` plot | `145,000 G` | `42,000 G` | `12,000 G` *(First Harvest + Green Thumb)* | **`199,000 G`** | Land Deed 1–2 (`28k`), Cleaver/Slingshot Lv 1–5 (`8.6k`), Plating Lv 1–4 (`3.1k`), SP Set penuh (`28.5k`), Sink Lv 2 (`12k`), Bottle Lv 2 (`15k`), Waterer Lv 2 (`18k`), Path Lv 1 (`30k`), Bahan Dapur (`18k`) | **`161,200 G`** | **`+37,800 G`** |
| **Day 21 – 40**<br>*(Arc 3–4)* | `10 → 14` plot | `265,000 G` | `78,000 G` | `0 G` | **`343,000 G`** | Land Deed 3–4 (`130k`), Weapon Lv 6–7 (`22k`), Plating Lv 5–6 (`9.2k`), Path Lv 2 (`60k`), Stove Lv 2 (`25k`), Sink Lv 3 (`35k`), Bottle Lv 3 (`35k`), Bahan Dapur (`22k`) | **`338,200 G`** | **`+42,600 G`** |
| **Day 41 – 60**<br>*(Arc 5–6)* | `14 → 16` plot | `350,000 G` | `110,000 G` | `0 G` | **`460,000 G`** | Land Deed 5 (`140k`), Taro Set (`72k`), Weapon Lv 8 (`22k`), Plating Lv 7–8 (`34k`), SP Path Lv 3–6 (`245k` incl. Ult `100k`), Waterer Lv 3 (`37k`), Bahan Dapur (`25k`) | **`575,000 G`** | **`-72,400 G`** *(defisit sehat; tunda 1 sink ke Arc 7)* |
| **Day 61 – 80**<br>*(Arc 7–8)* | `16` plot *(max)* | `395,000 G` | `145,000 G` | `200,000 G` *(Master Farmer: 1,000 crops)* | **`740,000 G`** | Corn Set (`84k`), Weapon Lv 9–10 (`76k`), Plating Lv 9 (`34k`), Stove Lv 3 (`65k`), Sink Lv 4 (`75k`), Bottle Lv 4 (`55k`), Taro Path Lv 2–5 (`165k`), Bahan Dapur (`25k`) | **`579,000 G`** | **`+88,600 G`** |
| **Day 81 – 100**<br>*(Arc 9–10)* | `16` plot *(max)* | `410,000 G` | `195,000 G` | `0 G` | **`605,000 G`** | Taro Ult Lv 6 (`100k`), Corn Path Lv 2–6 (`245k`), Plating Lv 10 (`48k`), Bahan Dapur Master Buff (`30k`) | **`423,000 G`** | **`+270,600 G`** *(Endgame surplus wajar / Order Board buffer)* |
| **TOTAL 100 HARI** | **`6 → 16` plot** | **`1,565,000 G`** | **`570,000 G`** | **`212,000 G`** | **`2,347,000 G`** *(tanpa Order Board bonus: `~1,917,000 G`)* | **Seluruh Upgrade Maksimal + 3 Set + 3 Ult + Logistik** | **`2,076,400 G`** | **`+270,600 G`** *(Rasio Sink/Base Income = `1.08`, Sink/Full Income = `0.88`)* |

> **Catatan Keseimbangan:** Pemain *casual* (tanpa optimasi Order Board, income `~1,917,000 G`) harus memilih prioritas build antara **2 Armor Set + 2 Specialization Ult** atau menyelesaikan semua di Day 95–100, sehingga **hiper-inflasi mid-game Day 40–100 teratasi total**.

---

### 3.2 Rincian Harga Progresif Seluruh Gold Sinks (`2,076,400 G`)

#### A. Land Expansion Deeds (6 → 16 Plot)
| Deed | Membuka Plot | Harga (`V0.4`) | Total Kumulatif | Target Arc |
|---|---|---:|---:|---|
| **Starter Farm** | `6` plot awal | `0 G` | `0 G` | Day 1 |
| **Land Deed I** | `6 → 8` plot | **`8,000 G`** | `8,000 G` | Arc 1 (Day 7–10) |
| **Land Deed II** | `8 → 10` plot | **`20,000 G`** | `28,000 G` | Arc 2 (Day 14–18) |
| **Land Deed III** | `10 → 12` plot | **`45,000 G`** | `73,000 G` | Arc 3 (Day 24–28) |
| **Land Deed IV** | `12 → 14` plot | **`85,000 G`** | `158,000 G` | Arc 4 (Day 34–38) |
| **Land Deed V** | `14 → 16` plot | **`140,000 G`** | **`298,000 G`** | Arc 5 (Day 45–52) |

#### B. Kitchen Sink, Stove, Water Bottle & Plant Waterer Upgrades
| Stasiun / Alat | Level 1 (Starter) | Level 2 | Level 3 | Level 4 | Total Sink |
|---|---|---|---|---|---:|
| **Kitchen Sink** *(Batch Wash)* | `0 G` — `1` item / `10s` | **`12,000 G`** — `3` item / `6s` | **`35,000 G`** — `5` item / `4s` | **`75,000 G`** — `8` item / `2.5s` | **`122,000 G`** |
| **Kitchen Stove** *(Speed & Burner)* | `0 G` — `3` burner, `1.0×` | **`25,000 G`** — `3` burner, `-25%` durasi | **`65,000 G`** — `4` burner, `-45%` durasi | — | **`90,000 G`** |
| **Bottle of Water** *(Kapasitas & Refill)* | `0 G` — `100 L`, `2×/hari` | **`15,000 G`** — `150 L`, `3×/hari` | **`35,000 G`** — `225 L`, `3×/hari` | **`55,000 G`** — `300 L`, `4×/hari` | **`105,000 G`** |
| **Plant Waterer** *(Kapasitas Siram)* | `0 G` — `100 L`, `2×/hari` | **`18,000 G`** — `200 L`, `3×/hari` | **`37,000 G`** — `350 L`, `4×/hari` | — | **`55,000 G`** |

*(Catatan: Pembelian ulang `Bottle of Water` jika hilang/terbuang tetap `2,000 G`; upgrade kapasitas dilakukan di Workbench/Merchant tanpa mengganti item).*

#### C. Rekap Total Seluruh Kategori Sink (100 Hari)
| Kategori Sink | Rincian Item | Total Biaya |
|---|---|---:|
| **Land Expansion** | 5 Deeds (`8k + 20k + 45k + 85k + 140k`) | `298,000 G` |
| **3 Combat Armor Sets** | Sweet Potato (`28,500`) + Taro (`72,000`) + Corn (`84,000`) | `184,500 G` |
| **Weapons Lv 1–10** | Root Cleaver (`64,300`) + Homestead Slingshot (`64,300`) | `128,600 G` |
| **Armor Plating Lv 1–10** | Plating `0 → 32%` DR (`400 → 48,000`) | `128,300 G` |
| **3 Specialization Paths** | Sweet Potato (`275k`) + Taro (`275k`) + Corn (`275k`) | `825,000 G` |
| **Kitchen & Water Upgrades** | Sink (`122k`) + Stove (`90k`) + Bottle (`105k`) + Waterer (`55k`) | `372,000 G` |
| **Bahan Dapur & Operasional** | Oil, Flour, Coconut, Seasoning (~`1,400 G/hari` aktif) | `140,000 G` |
| **GRAND TOTAL SINKS** | **100% Max Progression** | **`2,076,400 G`** |

---

## Bagian 4: Tabel Master Resep & Gastronomy Buffs

### 4.1 Aturan Final Konsumsi Makanan Malam (Tidak Kontradiktif)
1. **Unlimited Carry:** Pemain dapat membawa **slot makanan tanpa batas** ke fase malam (`NightBrawlManager` tidak memotong ke 3 slot).
2. **Global Food Cooldown `3.0 s`:** Setiap konsumsi makanan memicu cooldown **`3.0 s`** (`FoodConsumptionCooldown`) sebelum makanan berikutnya bisa dimakan. **`Bottle of Water` dikecualikan (`0 s` cooldown)**.
3. **Non-Stacking Battle / Gastronomy Buff:** Hanya **`1` paket Battle/Gastronomy Buff** yang aktif pada satu waktu. Mengonsumsi hidangan ber-buff baru **menggantikan** paket buff sebelumnya (`PlayerBuffManager.ApplyBuffs()`).
4. **Instant Recovery Exemption:** Hidangan kategori **Instant Recovery** (`+10% / +25% / +50% Max HP`) **memicu cooldown `3.0 s`**, tetapi **TIDAK menghapus atau menimpa** Battle/Gastronomy Buff yang sedang aktif — sehingga pemain dapat menyembuhkan diri di tengah pertarungan boss tanpa kehilangan buff *Iron Root Stance* atau *Berserker Harvest*.

### 4.2 Tabel Master 13 Resep Memasak (`KitchenStove`)

| Nama Resep | Asset ID | Kategori & Tier | Durasi Masak *(Base / Stove Lv 3)* | Air | Bahan Resep | Output | Hunger / Hydration | Efek Instant Heal / Stat Buff & Gastronomy Link | Durasi |
|---|---|---|---:|---:|---|---:|---|---|---:|
| **Steamed Sweet Potato Cup** *(Baru)* | `recipe_instant_small` | **Recovery** (Small) | `45 s` / `25 s` | `10 L` | `1× Sweet Potato`, `1× Water`, `1× Seasoning` | `2×` | `+10` / `+5` | **Instant Heal `+10% Max HP`** *(tidak menimpa buff)* | Instant |
| **Hearty Taro Broth** *(Baru)* | `recipe_instant_medium` | **Recovery** (Medium) | `75 s` / `41 s` | `15 L` | `1× Taro`, `1× Seasoning`, `1× Water` | `2×` | `+15` / `+15` | **Instant Heal `+25% Max HP`** *(tidak menimpa buff)* | Instant |
| **Golden Elixir Soup** *(Baru)* | `recipe_instant_large` | **Recovery** (Large) | `120 s` / `66 s` | `20 L` | `1× Taro`, `1× Corn`, `1× Coconut` *(+`20L` Water)* | `1×` | `+25` / `+20` | **Instant Heal `+50% Max HP`** + `+10%` Stam Restore *(tidak menimpa buff)* | Instant |
| **Taro Chip** | `recipe_taro_chip` | Stamina / Regen (Small) | `60 s` / `33 s` | `0 L` | `1× Taro`, `1× Oil`, `1× Seasoning` | `2×` | `+10` / `-5` | `+5% Max Stamina`, `+2 HP/tick` Regen | `30 s` |
| **Roasted Sweet Potato Slice** | `recipe_roasted_sp` | Mobility (Small) | `60 s` / `33 s` | `0 L` | `1× Sweet Potato`, `1× Oil`, `1× Seasoning` | `2×` | `+10` / `-8` | `+10% Max Stamina`, `+10% Move Spd` | `30 s` |
| **Corn Porridge** | `recipe_corn_porridge` | Stamina (Small) | `60 s` / `33 s` | `10 L` | `1× Corn`, `1× Flour`, `1× Water` | `1×` | `+10` / `+10` | `+20% Stamina Recovery` | `90 s` |
| **Taro Dumpling** | `recipe_taro_dumpling` | Regen (Small) | `80 s` / `44 s` | `15 L` | `1× Taro`, `1× Flour`, `1× Water` | `2×` | `+10` / `+5` | `+5 HP/tick` Regen | `15 s` |
| **Purple Taro Cake** | `recipe_purple_taro_cake` | Vitality (Medium) | `120 s` / `66 s` | `15 L` | `3× Taro`, `1× Corn`, `1× Oil` *(+`15L` Water)* | `1×` | `+15` / `0` | `+15% Max HP` | `90 s` |
| **Sweet Potato Porridge Bowl** | `recipe_sp_porridge` | Vitality (Medium) | `120 s` / `66 s` | `10 L` | `3× Sweet Potato`, `1× Flour`, `1× Water` | `1×` | `+10` / `+15` | `+10% Max HP`, `+15% Max Stamina` | `90 s` |
| **Taro Coconut Stew Bowl** | `recipe_taro_coconut_stew` | **Gastronomy** (Large) | `200 s` / `110 s` | `20 L` | `1× Taro`, `1× Coconut`, `1× Water` | `1×` | `+20` / `+10` | `+12% ATK & +12% ATK Spd` + **Iron Root Stance** *(Super Armor + `25%` DR)* | `120 s` |
| **Taro Corn Stew Bowl** | `recipe_taro_corn_stew` | **Gastronomy** (Large) | `200 s` / `110 s` | `20 L` | `1× Taro`, `1× Corn`, `1× Water` | `1×` | `+15` / `+10` | `+10% ATK & +10% ATK Spd` + **Reflective Shell** *(`+0.06s` Parry Window)* | `120 s` |
| **Whole Roasted Sweet Potato Feast** | `recipe_whole_roast_feast` | **Gastronomy** (Large) | `280 s` / `154 s` | `0 L` | `1× Sweet Potato`, `1× Taro`, `1× Seasoning` | `1×` | `+45` / `+20` | `+20% Move Spd`, `+15% Stam Regen`, `+10% ATK` + **Agility Surge** *(`+20% AtkSpd`, `+0.07s` i-Frames)* | `120 s` |
| **Greenhollow Berserker Platter** *(Baru)* | `recipe_berserker_platter` | **Gastronomy** (Master) | `300 s` / `165 s` | `15 L` | `2× Corn`, `1× Taro`, `1× Coconut` *(+`15L` Water)* | `1×` | `+40` / `+15` | `+15% ATK`, `+10% Crit Chance` + **Berserker Harvest** *(`+40%` Finisher DMG)* | `150 s` |

---

## Bagian 5: Diff Patch List untuk `GAME_STATS_REFERENCE.md`

Patch di bawah disusun per bagian terhadap [`GAME_STATS_REFERENCE.md`](GAME_STATS_REFERENCE.md) agar seluruh statistik runtime, jadwal boss, kurva ekonomi, resep, dan siklus waktu 100% sinkron dengan spesifikasi **`V0.4`** (100-Day Only).

### Patch 1 — Header & Daftar Isi (Hapus `FiveDayMvp`)
```diff
--- a/Docs/GAME_STATS_REFERENCE.md
+++ b/Docs/GAME_STATS_REFERENCE.md
@@ -1,7 +1,7 @@
-# Referensi Lengkap Statistik Game — Farm-Beware (`Alpha 0.3.0`)
+# Referensi Lengkap Statistik Game — Farm-Beware (`V0.4 — 100-Day Balanced`)
 
-Dokumen ini adalah **Single Source of Truth** statistik runtime yang diekstrak langsung dari skrip C# (`PureLogic`, `Player`, `FeaturesCombat`, `FeaturesWorkbench`, `FeaturesKitchen`, `FeaturesEconomy`, `FeaturesTime`) dan aset `ScriptableObject` (`Assets/Data/**/*.asset`) per **5 Desember 2026** (**55/55 Consolidated Audit Tests Passed**; termasuk Task 1–7 *MVP Version Guideline V0.1*: makanan malam tak terbatas + jeda `3.0s` + buff non-stacking, HitReact semua serangan monster, **74 Achievement**, dan kampanye 100 hari *Greenhollow & Heartroot* dengan preset `FiveDayMvp`). Lihat ringkasan sinkronisasi di [MVP_GUIDELINE_SYNC_STATUS.md](MVP_GUIDELINE_SYNC_STATUS.md).
+Dokumen ini adalah **Single Source of Truth** statistik runtime untuk kampanye tunggal **100 Hari (*Greenhollow & Heartroot*)** berdasarkan [`100DAY_BALANCED_SPEC_V0.4.md`](100DAY_BALANCED_SPEC_V0.4.md). Seluruh referensi dan preset `FiveDayMvp` telah dihapus.
```

### Patch 2 — Seksi 1.1 (Kalibrasi Hunger & Thirst Drain)
```diff
--- a/Docs/GAME_STATS_REFERENCE.md
+++ b/Docs/GAME_STATS_REFERENCE.md
@@ -30,8 +30,8 @@
 | **Sprint Stamina Drain** | `20 / detik` | Berhenti sprint otomatis saat exhausted (`currentStamina <= 0.1`) |
 | **Stamina Regen Delay** | `1.2 s` | Jeda setelah pemakaian stamina terakhir |
-| **Max Hunger** | `100` | Drain `0.20 / detik` (~`8m 20s` penuh ke kosong); pause di Day 0 |
-| **Max Thirst** | `100` | Drain `0.25 / detik` (~`6m 40s` penuh ke kosong); pause di Day 0 |
+| **Max Hunger** | `100` | Drain `0.15 / detik` (~`11m 06s` penuh ke kosong; `108` total per siang `720s`); pause di Day 0 |
+| **Max Thirst** | `100` | Drain `0.18 / detik` (~`9m 15s` penuh ke kosong; `129.6` total per siang `720s`); pause di Day 0 |
```

### Patch 3 — Seksi 2.1, 2.2, 2.3 & 2.5 (Taro Flat Armor Pre-DR, Plating Lv 2, & 2 Armor Set Baru)
```diff
--- a/Docs/GAME_STATS_REFERENCE.md
+++ b/Docs/GAME_STATS_REFERENCE.md
@@ -68,16 +68,17 @@
 1. **Tahap 1 — Parry / Dodge i-Frames (`DefenseEvaluator.EvaluateIncomingDamage`)**: Jika aktif dan serangan dapat diblokir, **100% damage dibatalkan (`0` DMG)**.
-2. **Tahap 2 — Combat Modifier Mitigation (`CombatStatModifiers.DamageMitigationRatio`)**: Diterapkan bila buff aktif (*Iron Root Stance*: `25%`, *Taro Weapon Path*: `10%`).
+2. **Tahap 2 — Taro Flat Armor (Pre-DR) & Combat Modifier (`PlayerStats.TakeDamage`)**:
+   - Jika *Taro Path* aktif: `flatArmor = 2 + (taroNodeLevel * 2)` (`4` di Lv 1 → `14` di Lv 6 Ult), dengan floor `35%` Raw DMG: $\text{PostFlat} = \max(\text{Raw} \times 0.35,\; \text{Raw} - \text{flatArmor})$.
+   - Dilanjutkan `CombatStatModifiers.DamageMitigationRatio` (*Iron Root Stance*: `25%`, *Taro Thick Skin*: `10%`).
 3. **Tahap 3 — Combined Armor Mitigation (`EquipmentUpgradeEvaluator`)**:
    - **Gear Defense Mitigation** *(diminishing returns)*:
      $$\text{Gear DR} = \frac{\text{DEF}}{\text{DEF} + 40}$$
-   - **Workbench Plating Mitigation** *(aktif hanya jika minimal 1 piece armor terpasang)*: naik dari `0%` (Lv 1–2) hingga `32%` (Lv 10).
+   - **Workbench Plating Mitigation** *(aktif jika minimal 1 piece armor terpasang)*: naik mulus dari `0%` (Lv 1), `2%` (Lv 2) hingga `32%` (Lv 10).
    - **Combined Mitigation Ratio** *(perkalian multiplikatif, hard cap `75%`)*:
      $$\text{Total DR} = \min\Bigl(0.75,\; 1 - (1 - \text{Gear DR}) \times (1 - \text{Plating DR})\Bigr)$$
-   - **Final Damage & Effective HP (EHP)**:
-     $$\text{Final DMG} = \max\Bigl(1,\; \text{round}\bigl(\text{Raw DMG} \times (1 - \text{Total DR})\bigr)\Bigr), \qquad \text{EHP} = \frac{\text{Total Max HP}}{1 - \text{Total DR}}$$
-4. **Tahap 4 — Taro Weapon Path Flat Armor**: Jika *Taro Path* aktif pada senjata, damage dikurangi flat **`15`** lagi (minimum tetap `1` damage per hit).
+4. **Tahap 4 — Final Clamping**:
+   $$\text{Final DMG} = \max\Bigl(1,\; \text{round}\bigl(\text{AfterMod} \times (1 - \text{Total DR})\bigr)\Bigr), \qquad \text{EHP} = \frac{\text{Total Max HP}}{1 - \text{Total DR}}$$
```

```diff
--- a/Docs/GAME_STATS_REFERENCE.md
+++ b/Docs/GAME_STATS_REFERENCE.md
@@ -98,21 +98,25 @@
 - **5+ Pieces (5 Armor / 6 incl. Root Cleaver)**: **Shadow Dash Reset** — me-reset cooldown dodge saat membunuh monster (**ICD `5.0s`**).
 
+### 2.2B & 2.2C Taro Combat Set & Corn Combat Set (Mid-to-Late Game, Arc 5+)
+- **Taro Combat Set (5/5 — `72,000 G`)**: `+160 HP` (`260` Total), `+32 DEF` (`44.44%` Gear DR / `62.22%` w/ Lv 10 Plating = **`688.2` EHP**), `+5% Move Spd`, `+5% Atk Spd`, `+5% Crit`, `+15% Poise DMG` & `+8% KB Res`. Set Bonus: 2-pc `+15% Poise DMG & +15% KB Res`; 4-pc `+12% Heavy DMG + Heavy Super Armor`; 5-pc *Root Counter Shockwave* (`+25%` next Heavy + `2.5m` AoE, ICD `6.0s`).
+- **Corn Combat Set (5/5 — `84,000 G`)**: `+110 HP` (`210` Total), `+22 DEF` (`35.48%` Gear DR / `56.13%` w/ Lv 10 Plating = **`478.7` EHP**), `+12% Move Spd`, `+12% Atk Spd`, **`+20% Crit Chance`**, **`+20% Crit DMG`**. Set Bonus: 2-pc `+12% Proj Spd & +10% Range`; 4-pc `+20% Crit DMG` (total `+40%`) + `+1` Heavy Volley Pierce; 5-pc *Golden Ricochet* (`+8` Stamina + `35%` AoE burst on Crit, ICD `1.5s`).
+
 ---
 
 ### 2.3 Tabel Progresi Workbench Armor Plating (`Lv 1` – `Lv 10`)
 
 | Plating Level | Biaya Upgrade Gold | Total Biaya Kumulatif | Plating DR *(≥1 piece)* | Combined DR w/ 1 Pc Chest (`6 DEF`) | Combined DR w/ Full Set (`16 DEF`) | EHP Full Set (`200 Max HP`) |
 | :---: |---:|---:|---:|---:|---:|---:|
 | **Lv 1 (Base)** | — | `0 G` | `0%` | `13.04%` | `28.57%` | `280.0` |
-| **Lv 2** | `300 G` | `300 G` | `0%` | `13.04%` | `28.57%` | `280.0` |
-| **Lv 3** | `500 G` | `800 G` | `2%` | `14.78%` | `30.00%` | `285.7` |
-| **Lv 4** | `800 G` | `1,600 G` | `4%` | `16.52%` | `31.43%` | `291.7` |
-| **Lv 5** | `1,200 G` | `2,800 G` | `6%` | `18.26%` | `32.86%` | `297.9` |
-| **Lv 6** | `1,800 G` | `4,600 G` | `8%` | `20.00%` | `34.29%` | `304.3` |
-| **Lv 7** | `12,500 G` | `17,100 G` | `12%` | `23.48%` | `37.14%` | `318.2` |
-| **Lv 8** | `23,500 G` | `40,600 G` | `17%` | `27.83%` | `40.71%` | `337.3` |
-| **Lv 9** | `35,000 G` | `75,600 G` | `22%` | `32.17%` | `44.29%` | `359.0` |
-| **Lv 10 (Max)** | `47,000 G` | **`122,600 G`** | **`32%`** | **`40.87%`** | **`51.43%`** | **`411.8`** |
+| **Lv 2** | `400 G` | `400 G` | **`2%`** | `14.78%` | `30.00%` | `285.7` |
+| **Lv 3** | `900 G` | `1,300 G` | **`4%`** | `16.52%` | `31.43%` | `291.7` |
+| **Lv 4** | `1,800 G` | `3,100 G` | **`6%`** | `18.26%` | `32.86%` | `297.9` |
+| **Lv 5** | `3,200 G` | `6,300 G` | **`9%`** | `20.87%` | `35.00%` | `307.7` |
+| **Lv 6** | `6,000 G` | `12,300 G` | **`12%`** | `23.48%` | `37.14%` | `318.2` |
+| **Lv 7** | `12,000 G` | `24,300 G` | **`16%`** | `26.96%` | `40.00%` | `333.3` |
+| **Lv 8** | `22,000 G` | `46,300 G` | **`21%`** | `31.30%` | `43.57%` | `354.4` |
+| **Lv 9** | `34,000 G` | `80,300 G` | **`26%`** | `35.65%` | `47.14%` | `378.4` |
+| **Lv 10 (Max)** | `48,000 G` | **`128,300 G`** | **`32%`** | **`40.87%`** | **`51.43%`** | **`411.8`** |
```

```diff
--- a/Docs/GAME_STATS_REFERENCE.md
+++ b/Docs/GAME_STATS_REFERENCE.md
@@ -161,2 +161,2 @@
-> **Contoh Sinergi Maksimal (*Full Set Lv 10 + Iron Root Buff 25% + Taro Path 10% + Taro Flat -15*):**
-> Serangan boss **The Ranger (`60 DMG`)** turun menjadi: `60 × (1 - 0.35)` = `39` → `39 × (1 - 0.5143)` = `19` → `max(1, 19 - 15)` = **`4 DMG` per hit** (tahan **`50` hit** dari `200 HP`!).
+> **Contoh Sinergi Maksimal Day 100 (*Taro Set Lv 10 + Taro Ult Lv 6 + Iron Root Buff 25%*):**
+> Serangan boss **The Ranger (`129 Raw DMG` di Day 100)** turun melalui Tahap 2 Pre-DR: `max(129 * 0.35, 129 - 14) = 115` → `115 × (1 - 0.35) = 74.75` → Tahap 3 Combined DR `62.22%`: `74.75 × 0.3778` = **`28 DMG` per hit** (tahan **`11` hit** dari `299 HP`!).
```

### Patch 4 — Seksi 4.3 (Update Taro Path Flat Armor Modifier)
```diff
--- a/Docs/GAME_STATS_REFERENCE.md
+++ b/Docs/GAME_STATS_REFERENCE.md
@@ -253,1 +253,1 @@
-| **Taro Path** *(Weapon)* | `+35% Poise DMG`, `+30% Knockback`, `+10% Damage Mitigation`, **`+15` Flat Armor** (`TakeDamage`) |
+| **Taro Path** *(Weapon)* | `+35% Poise DMG`, `+30% Knockback`, `+10% Damage Mitigation`, **`2 + (nodeLv * 2)` Pre-DR Flat Armor** (`4–14` dengan floor `35%` Raw DMG) |
```

### Patch 5 — Seksi 6.1 & 6.4 (Gold Drop Normal, Scaling `V0.4`, Jadwal Boss 18 Encounter & Hapus `FiveDayMvp`)
```diff
--- a/Docs/GAME_STATS_REFERENCE.md
+++ b/Docs/GAME_STATS_REFERENCE.md
@@ -303,10 +303,10 @@
-| **Tuber Maw** | Normal | `100` | `20` (`-5 DMG`) | `3.0 m/s` | `15` | `0.4/s` | `1.5 m` | `6 m` | `20%` | `200–500 G` (`50%` vs Mat) | `1–3` Mutated Root (`50%`) + `1–4` SP Seed (`60%`) |
-| **Taro Brute** | Normal | `150` | `15` (`-4 DMG`) | `1.5 m/s` | `25` | `0.5/s` | `1.8 m` | `6 m` | `80%` | `200–500 G` (`50%` vs Mat) | `1–3` Hardened Root (`50%`) + `1–3` Taro Seed (`70%`) |
-| **Corn Musketeer** | Ranged | `85` | `0` (`0 DMG`) | `3.0 m/s` | `15` | `0.8/s` | `10 m` | `10 m` | `15%` | `200–500 G` (`50%` vs Mat) | `1–3` Kernel Shrapnel (`50%`) + `1–3` Corn Seed (`70%`) |
-| **Cyclops Tuber Maw** | **Boss** | `600` | `40` (`-10 DMG`) | `3.0 m/s` | `30` | `0.4/s` | `2.4 m` | `12 m` | `35%` | `700–1,000 G` (`70%`) | `1` Cyclops Eye (**`100%`**) + `2–4` SP Seed (`100%`) |
-| **Taro Colossus** | **Boss** | `900` | `55` (`-14 DMG`) | `2.0 m/s` | `45` | `0.5/s` | `2.0 m` | `12 m` | `100%` *(immune)* | `700–1,000 G` (`80%`) | `1` Colossus Core (**`100%`**) |
-| **The Ranger** | **Boss** | `750` | `30` (`-8 DMG`) | `0 m/s` *(Stationary)* | `60` | `0.5/s` | `10 m` | `14 m` | `100%` *(immune)* | `700–1,000 G` (`85%`) | `1` Cob Core (**`100%`**) |
+| **Tuber Maw** | Normal | `100` | `20` (`-5 DMG`) | `3.0 m/s` | `15` | `0.4/s` | `1.5 m` | `6 m` | `20%` | `120–260 G` (`50%` vs Mat) | `1–3` Mutated Root (`50%`) + `1–4` SP Seed (`60%`) |
+| **Taro Brute** | Normal | `150` | `15` (`-4 DMG`) | `1.5 m/s` | `25` | `0.5/s` | `1.8 m` | `6 m` | `80%` | `120–260 G` (`50%` vs Mat) | `1–3` Hardened Root (`50%`) + `1–3` Taro Seed (`70%`) |
+| **Corn Musketeer** | Ranged | `85` | `0` (`0 DMG`) | `3.0 m/s` | `15` | `0.8/s` | `10 m` | `10 m` | `15%` | `120–260 G` (`50%` vs Mat) | `1–3` Kernel Shrapnel (`50%`) + `1–3` Corn Seed (`70%`) |
+| **Cyclops Tuber Maw** | **Boss** | `600` | `40` (`-10 DMG`) | `3.0 m/s` | `30` | `0.4/s` | `2.4 m` | `12 m` | `35%` | `700–1,000 G` (`100%`) | `1` Cyclops Eye (`2×` di Day 40) + `2–4` SP Seed (`100%`) |
+| **Taro Colossus** | **Boss** | `900` | `55` (`-14 DMG`) | `2.0 m/s` | `45` | `0.5/s` | `2.0 m` | `12 m` | `100%` *(immune)* | `700–1,000 G` (`100%`) | `1` Colossus Core (`2×` di Day 70 & 90) |
+| **The Ranger** | **Boss** | `750` | `30` (`-8 DMG`) | `0 m/s` *(Stationary)* | `60` | `0.5/s` | `10 m` | `14 m` | `100%` *(immune)* | `700–1,000 G` (`100%`) | `1` Cob Core (`2×` di Day 96 & 100) |
```

```diff
--- a/Docs/GAME_STATS_REFERENCE.md
+++ b/Docs/GAME_STATS_REFERENCE.md
@@ -337,13 +337,15 @@
-### 6.4 Progresi Wave Malam (`Day 1` – `Day 100` Default & `FiveDayMvp` Preset)
-- **Intermission Antar Wave**: **`30.0 s`** (`waveIntermissionDelay`)
+### 6.4 Progresi Wave Malam (`Day 1` – `Day 100` — Single Campaign Mode)
+- **Intermission Antar Wave**: **`15.0 s`** (wave normal) / **`30.0 s`** (sebelum wave boss) + tombol Skip `[F]` (`+100 G`)
 - **Interval Spawn Dalam Wave**: `2.0 s – 3.5 s` (auto-clamped `1.0 s – 5.0 s`)
-- **Kurva Kampanye Aktif (`WaveCampaignMode.HundredDayGreenhollow`, Default)**: `1→6` wave/malam (**500** total wave hingga Day 100; arc roster gating: `Days 1–10` Tuber Maw, `Days 11–20` +Taro Brute, `Days 21+` +Corn Musketeer), Boss **Cyclops Tuber Maw** (`Day 40`), **Taro Colossus** (`Day 70`), **The Ranger** (`Day 100`), serta penskalaan non-kompounding HP (`1.0x→4.0x`), DMG (`1.0x→2.35x`), Armor (`1.0x→1.75x`), Gold (`1.0x→2.75x`). Preset **`FiveDayMvp`** tetap tersedia eksplisit di `WaveProgressionEngine` & `NightBrawlManager` dengan rincian Day 1–5 berikut ([MVP_GUIDELINE_SYNC_STATUS.md](MVP_GUIDELINE_SYNC_STATUS.md)):
-
-| Hari | Jumlah Wave | Komposisi Wave Detail (`WaveProgressionEngine`) | Total Musuh Terjadwal |
-| :---: | :---: |---|---:|
-| **Day 1** | `1` | W1: `4` Tuber Maw + `1` Taro Brute | **`5`** |
-| **Day 2** | `2` | W1: `2` Tuber Maw + `1` Taro Brute + `1` Corn Musketeer (`4`)<br>W2: `2` Taro Brute + `2` Tuber Maw + `1` Corn Musketeer (`5`) | **`9`** |
-| **Day 3** | `3` | W1: `2` Corn + `2` Tuber (`4`) • W2: `2` Brute + `1` Corn + `2` Tuber (`5`)<br>W3: `2` Brute + `2` Corn + `1` Tuber + **Cyclops Tuber Maw** (`6`) | **`15`** |
-| **Day 4** | `4` | W1: `2` Corn + `1` Brute + `1` Tuber (`4`) • W2: `2` Corn + `1` Brute + `1` Tuber (`4`) • W3: `2` Tuber + `2` Brute + `1` Corn (`5`)<br>W4: `2` Brute + `1` Corn + `1` Tuber + **Taro Colossus** (`5`) | **`18`** |
-| **Day 5** | `5` | W1: `4` normal • W2: `5` normal • W3: `6` normal<br>W4: **Taro Colossus** (`1`) • W5: `3` normal + **The Ranger** (`4`) | **`20`** |
+- **Kurva Kampanye Aktif (100-Day Only, 500 Total Waves)**: `1→4` (D1–4), `5` (D5–90), `6` (D91–100) = tepat **500 wave**. Penskalaan non-kompounding: HP (`1.00×→4.00×`), DMG (`1.00×→2.15×`), Armor (`1.00×→1.75×`), Gold (`1.00×→2.00×`).
+- **Jadwal Boss (18 Encounters)**:
+  - **Cyclops Tuber Maw**: Day `40` (`2×`), `45`, `50`, `55`, `60`, `85` (Total `7× Cyclops Eye`).
+  - **Taro Colossus**: Day `70` (`2×`), `75`, `80`, `85`, `90` (`2×`), `95` (Total `8× Colossus Core`).
+  - **The Ranger**: Day `78`, `82`, `86`, `92`, `96` (`2×`), `100` (`2×`) (Total `6× Cob Core` pre-D100, `8×` total).
```

### Patch 6 — Seksi 7.1 & 7.2 (Crop Growth Proporsional, Land Expansion Bertingkat, & Hapus Boss Core dari Toko)
```diff
--- a/Docs/GAME_STATS_REFERENCE.md
+++ b/Docs/GAME_STATS_REFERENCE.md
@@ -359,6 +359,6 @@
-| **Sweet Potato** | `360 s` (**6 menit**) | `1–3` *(rata-rata `2`)* | `150 G` / `75 G` | `375 – 500 G` *(base asset `375 G`)* | `~188 – 250 G` | `450 – 600 G / unit` |
-| **Taro** | `900 s` (**15 menit**) | `1–3` *(rata-rata `2`)* | `250 G` / `120 G` | `700 – 900 G` *(base asset `800 G`)* | `~350 – 450 G` | `840 – 1,080 G / unit` |
-| **Corn** | `900 s` (**15 menit**) | `1–3` *(rata-rata `2`)* | `250 G` / `50 G` | `700 – 900 G` *(base asset `800 G`)* | `~350 – 450 G` | `840 – 1,080 G / unit` |
+| **Sweet Potato** | `240 s` (**4 menit**) | `1–3` *(rata-rata `2`)* | `150 G` / `75 G` | `375 – 500 G` *(base asset `375 G`)* | `~188 – 250 G` | `450 – 600 G / unit` |
+| **Taro** | `600 s` (**10 menit**) | `1–3` *(rata-rata `2`)* | `250 G` / `120 G` | `700 – 900 G` *(base asset `800 G`)* | `~350 – 450 G` | `840 – 1,080 G / unit` |
+| **Corn** | `600 s` (**10 menit**) | `1–3` *(rata-rata `2`)* | `250 G` / `50 G` | `700 – 900 G` *(base asset `800 G`)* | `~350 – 450 G` | `840 – 1,080 G / unit` |
 
-- **Ekspansi Lahan**: Awal **`6` plot** terbuka (maks `16` plot di farm, tiap **Land Expansion Deed** seharga **`2,500 G`** membuka **`+2` plot**).
+- **Ekspansi Lahan**: Awal **`6` plot** terbuka (maks `16` plot, total **`298,000 G`**) dengan kurva bertingkat: Deed I `8,000 G`, Deed II `20,000 G`, Deed III `45,000 G`, Deed IV `85,000 G`, Deed V `140,000 G` (`+2` plot/deed).
```

```diff
--- a/Docs/GAME_STATS_REFERENCE.md
+++ b/Docs/GAME_STATS_REFERENCE.md
@@ -375,3 +375,3 @@
-| **Boss Core** | Cyclops Eye (`mat_cyclops_eye`) | `1,000 G` | `600 G` |
-| | Cob Core (`mat_cob_core`) | — | `850 G` |
-| | Colossus Core (`mat_colossus_core`) | `1,500 G` | `900 G` |
+| **Boss Core** | Cyclops Eye (`mat_cyclops_eye`) | — *(Drop Boss Only)* | `600 G` |
+| | Colossus Core (`mat_colossus_core`) | — *(Drop Boss Only)* | `900 G` |
+| | Cob Core (`mat_cob_core`) | — *(Drop Boss Only)* | `1,200 G` |
```

### Patch 7 — Seksi 8.1 & 8.2 (13 Resep Master, Upgrade Dapur/Air & Aturan Final Malam)
```diff
--- a/Docs/GAME_STATS_REFERENCE.md
+++ b/Docs/GAME_STATS_REFERENCE.md
@@ -385,12 +385,16 @@
-### 8.1 Tabel Lengkap 9 Resep Memasak (`KitchenStove` — 3 Burner Paralel)
+### 8.1 Tabel Master 13 Resep Memasak (`KitchenStove` — `3` Burner / `4` Burner di Lv 3)
+*(Durasi dasar dikalibrasi untuk siang `720s`; Stove Lv 2 `-25%`, Stove Lv 3 `-45%`. Lihat Bagian 4 `100DAY_BALANCED_SPEC_V0.4.md` untuk tabel penuh.)*
 | Resep | Tier | Durasi Masak | Air | Bahan Resep | Output | Hunger / Hydration | Efek Food Buff & Durasi |
 |---|---|---:|---:|---|---:|---|---|
-| **Taro Chip** | Small | **`90 s`** (`1m 30s`) | `0 L` | `1× Taro`, `1× Oil`, `1× Seasoning` | `2×` | `+10` / `-5` | `+5% Max Stamina` & `+2 HP/tick Regen` (`30s`) |
-| **Roasted Sweet Potato Slice** | Small | **`90 s`** (`1m 30s`) | `0 L` | `1× Sweet Potato`, `1× Oil`, `1× Seasoning` | `2×` | `+10` / `-8` | `+10% Max Stamina` & `+10% Move Spd` (`30s`) |
-| **Corn Porridge** | Small | **`90 s`** (`1m 30s`) | `10 L` | `1× Corn`, `1× Flour`, `1× Water` | `1×` | `+10` / `+10` | `+15% Stamina Recovery` (`90s`) |
-| **Taro Dumpling** | Small | **`120 s`** (`2m`) | `15 L` | `1× Taro`, `1× Flour`, `1× Water` | `2×` | `+10` / `+5` | `+4 HP/tick Regen` (`10s`) |
-| **Purple Taro Cake** | Medium | **`180 s`** (`3m`) | `15 L` | `3× Taro`, `1× Corn`, `1× Oil` | `1×` | `+15` / `0` | `+10% Max HP` (`60s`) |
-| **Sweet Potato Porridge Bowl** | Medium | **`180 s`** (`3m`) | `10 L` | `3× Sweet Potato`, `1× Flour`, `1× Water` | `1×` | `+10` / `+15` | `+5% Max HP` & `+10% Max Stamina` (`90s`) |
-| **Taro Coconut Stew Bowl** | Large | **`300 s`** (`5m`) | `20 L` | `1× Taro`, `1× Coconut`, `1× Water` | `1×` | `+20` / `+10` | **`+12% ATK & +12% ATK Spd`** (`120s`) |
-| **Taro Corn Stew Bowl** | Large | **`300 s`** (`5m`) | `20 L` | `1× Taro`, `1× Corn`, `1× Water` | `1×` | `+15` / `+10` | **`+8% ATK & +8% ATK Spd`** (`120s`) |
-| **Whole Roasted Sweet Potato Feast** | Large | **`420 s`** (`7m`) | `0 L` | `1× Sweet Potato`, `1× Taro`, `1× Seasoning` | `1×` | `+45` / `+20` | `+20% Move Spd`, `+10% Stam Regen`, **`+10% ATK & +10% ATK Spd`** (`120s`) |
+| **Steamed Sweet Potato Cup** | Recovery Small | **`45 s`** | `10 L` | `1× Sweet Potato`, `1× Water`, `1× Seasoning` | `2×` | `+10` / `+5` | **Instant Heal `+10% Max HP`** *(tidak menimpa buff)* |
+| **Hearty Taro Broth** | Recovery Medium | **`75 s`** | `15 L` | `1× Taro`, `1× Seasoning`, `1× Water` | `2×` | `+15` / `+15` | **Instant Heal `+25% Max HP`** *(tidak menimpa buff)* |
+| **Golden Elixir Soup** | Recovery Large | **`120 s`** | `20 L` | `1× Taro`, `1× Corn`, `1× Coconut` *(+Water)* | `1×` | `+25` / `+20` | **Instant Heal `+50% Max HP`** + `+10%` Stam Restore |
+| **Taro Chip** | Small | **`60 s`** | `0 L` | `1× Taro`, `1× Oil`, `1× Seasoning` | `2×` | `+10` / `-5` | `+5% Max Stamina` & `+2 HP/tick Regen` (`30s`) |
+| **Roasted Sweet Potato Slice** | Small | **`60 s`** | `0 L` | `1× Sweet Potato`, `1× Oil`, `1× Seasoning` | `2×` | `+10` / `-8` | `+10% Max Stamina` & `+10% Move Spd` (`30s`) |
+| **Corn Porridge** | Small | **`60 s`** | `10 L` | `1× Corn`, `1× Flour`, `1× Water` | `1×` | `+10` / `+10` | `+20% Stamina Recovery` (`90s`) |
+| **Taro Dumpling** | Small | **`80 s`** | `15 L` | `1× Taro`, `1× Flour`, `1× Water` | `2×` | `+10` / `+5` | `+5 HP/tick Regen` (`15s`) |
+| **Purple Taro Cake** | Medium | **`120 s`** | `15 L` | `3× Taro`, `1× Corn`, `1× Oil` *(+Water)* | `1×` | `+15` / `0` | `+15% Max HP` (`90s`) |
+| **Sweet Potato Porridge Bowl** | Medium | **`120 s`** | `10 L` | `3× Sweet Potato`, `1× Flour`, `1× Water` | `1×` | `+10` / `+15` | `+10% Max HP` & `+15% Max Stamina` (`90s`) |
+| **Taro Coconut Stew Bowl** | Gastronomy Large | **`200 s`** | `20 L` | `1× Taro`, `1× Coconut`, `1× Water` | `1×` | `+20` / `+10` | `+12% ATK/ATK Spd` + **Iron Root Stance** (`120s`) |
+| **Taro Corn Stew Bowl** | Gastronomy Large | **`200 s`** | `20 L` | `1× Taro`, `1× Corn`, `1× Water` | `1×` | `+15` / `+10` | `+10% ATK/ATK Spd` + **Reflective Shell** (`120s`) |
+| **Whole Roasted Sweet Potato Feast** | Gastronomy Large | **`280 s`** | `0 L` | `1× Sweet Potato`, `1× Taro`, `1× Seasoning` | `1×` | `+45` / `+20` | `+20% Move Spd`, `+15% Stam`, `+10% ATK` + **Agility Surge** (`120s`) |
+| **Greenhollow Berserker Platter** | Gastronomy Master | **`300 s`** | `15 L` | `2× Corn`, `1× Taro`, `1× Coconut` *(+Water)* | `1×` | `+40` / `+15` | `+15% ATK`, `+10% Crit` + **Berserker Harvest** (`150s`) |
```

```diff
--- a/Docs/GAME_STATS_REFERENCE.md
+++ b/Docs/GAME_STATS_REFERENCE.md
@@ -399,8 +399,9 @@
-- **Bottle of Water** (`food_bottle_water`): Kapasitas **`100 L`**, memulihkan **`+50` Hydration** saat diminum (`25 L` per teguk = `4` charges, tooltip inventori/sink menampilkan `Water: X/100 L (Y/4 Sips)`); wajib dibawa di inventori untuk seluruh resep berbahan air; harga beli ulang di Merchant **`2,000 G`** (tidak bisa dijual).
-- **Kitchen Sink (`KitchenSinkInteractable`)**:
-  - Durasi mencuci crop kotor → bersih: **`10 s / item`**.
-  - Durasi isi ulang Botol Air di wastafel: **`30 s`** (maks **`2× / hari`** sesuai MVP; mendukung shortcut klik langsung `Bottle of Water` di grid sink).
-- **Water Well (`WaterWellInteractable`)**: Mengisi ulang *Plant Waterer* (`100 L`) dalam **`10 s`** (maks **`2× / hari`**).
-- **Aturan Slot & Stacking Makanan Malam**:
-  - **Runtime `V0.3.0` Saat Ini**: `NightBrawlManager.EnforceNightFoodLimit()` masih membatasi maksimal **`3` slot makanan** saat malam tiba (kelebihan dipindah ke kulkas/storage), `InventoryComponent` belum memiliki jeda konsumsi `3 s`, dan `PlayerBuffManager` menjumlahkan buff makanan berbeda bertipe sama.
-  - **Target Pembaruan `MVP Version Guideline V0.1`**: Membawa makanan sebanyak mungkin ke malam hari dengan **delay konsumsi `3 s`** antar makanan dan **food buff tidak stack** (lihat [MVP_GUIDELINE_SYNC_STATUS.md](MVP_GUIDELINE_SYNC_STATUS.md)).
+- **Bottle of Water** (`food_bottle_water`): Kapasitas progresif **`100 L → 300 L`** (Lv 1–4, `2→4` refill/hari; total upgrade `105,000 G`), `+50` Hydration (`25 L`/teguk); beli ulang **`2,000 G`**.
+- **Kitchen Sink (`KitchenSinkInteractable`)**: Lv 1 (`1` item/`10s`) → Lv 4 (`8` item/`2.5s` batch wash; total `122,000 G`); isi ulang botol **`30 s`**.
+- **Water Well (`WaterWellInteractable`)**: Mengisi ulang *Plant Waterer* (**`100 L → 350 L`**, Lv 1–3, `2→4` refill/hari; total `55,000 G`) dalam **`10 s`**.
+- **Aturan Final Makanan Malam (`V0.4`)**:
+  1. **Unlimited Carry**: Tanpa batas jumlah slot makanan saat masuk malam.
+  2. **Cooldown Konsumsi `3.0 s`**: Terapkan jeda `3.0s` antar makanan (`Bottle of Water` dikecualikan).
+  3. **Non-Stacking Battle/Gastronomy Buff**: Mengonsumsi dish ber-buff menggantikan buff aktif sebelumnya; **Instant Recovery Food** (`+10/25/50% HP`) **tidak menimpa** battle buff yang sedang aktif.
```

### Patch 8 — Seksi 9 (Siklus Waktu Siang `720s` & Early Sleep)
```diff
--- a/Docs/GAME_STATS_REFERENCE.md
+++ b/Docs/GAME_STATS_REFERENCE.md
@@ -416,5 +416,5 @@
-| **Durasi Fase Siang** | `1080 s` (**18 menit real**) | `06:00 -> 18:00` in-game (`1 menit real = 40 menit in-game`) |
-| **Dusk Bell** | Menit ke-`15:00` (`900 s`) | `16:00` in-game; peringatan 3 menit menuju malam |
-| **Auto-Sleep / Curfew** | Menit ke-`18:00` (`1080 s`) | `18:00` in-game; transisi ke Night Brawl & curfew dapur |
+| **Durasi Fase Siang** | `720 s` (**12 menit real**) | `06:00 -> 18:00` in-game (`1 menit real = 60 menit in-game`) |
+| **Dusk Bell** | Menit ke-`10:00` (`600 s`) | `16:00` in-game; peringatan 2 menit menuju malam |
+| **Auto-Sleep / Curfew** | Menit ke-`12:00` (`720 s`) | `18:00` in-game; Early Sleep sebelum Dusk Bell memberi buff *Well-Rested* (`+10% Stamina Regen` di Wave 1) |
```
