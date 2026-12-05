using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using FarmBeware.Core.Runtime;
using FeaturesCombat.Data;
using FeaturesInventory;

namespace FarmBeware.EditorTools
{
    /// <summary>
    /// Idempotent V0.4 Asset Migrator & Generator.
    /// Updates Boss Cores, Normal Enemies, Seeds, Existing Recipes/Foods,
    /// generates 10 Armor assets (Taro & Corn sets), 4 Food + 4 Recipe assets,
    /// strips Food_BottleOfWater from recipe ingredient lists, and registers all items in ItemDatabase.
    /// </summary>
    public static class FarmBewareV04AssetMigrator
    {
        private const string ItemDatabasePath = "Assets/Resources/Database/ItemDatabase.asset";

        [MenuItem("FarmBeware/V0.4/Migrate & Generate Assets")]
        public static void RunMigration()
        {
            var db = AssetDatabase.LoadAssetAtPath<ItemDatabase>(ItemDatabasePath);
            if (db == null)
            {
                Debug.LogError($"[V0.4 Migrator] ItemDatabase not found at '{ItemDatabasePath}'.");
                return;
            }

            // 1. Boss Cores: zero soft-lock (canSell = false, buyPrice = 0, sellPrice = 0)
            MigrateBossCore("Assets/Data/Items/MonsterDrops/Mat_CyclopsEye.asset");
            MigrateBossCore("Assets/Data/Items/MonsterDrops/Mat_ColossusCore.asset");
            MigrateBossCore("Assets/Data/Items/MonsterDrops/Mat_CobCore.asset");

            // 2. Enemies: V0.4 Normal Gold 120-260, Boss goldChance = 1.0f
            MigrateEnemy("Assets/Data/Enemies/EnemyData_TuberMaw.asset", 120, 260, 0.5f);
            MigrateEnemy("Assets/Data/Enemies/EnemyData_TaroBrute.asset", 120, 260, 0.5f);
            MigrateEnemy("Assets/Data/Enemies/EnemyData_CornMusketeer.asset", 120, 260, 0.5f);
            MigrateEnemy("Assets/Data/Enemies/EnemyData_CyclopsTuberMaw.asset", 700, 1000, 1.0f);
            MigrateEnemy("Assets/Data/Enemies/EnemyData_TaroColossus.asset", 700, 1000, 1.0f);
            MigrateEnemy("Assets/Data/Enemies/EnemyData_TheRanger.asset", 700, 1000, 1.0f);

            // 3. Seeds: Proportional 720s daytime growth (Sweet Potato 240s, Taro/Corn 600s)
            MigrateSeedGrowth("Assets/Data/Items/Seeds/Seed_SweetPotato.asset", 240f);
            MigrateSeedGrowth("Assets/Data/Items/Seeds/Seed_Taro.asset", 600f);
            MigrateSeedGrowth("Assets/Data/Items/Seeds/Seed_Corn.asset", 600f);

            // 4. Generate 10 Armor Assets (5 Taro + 5 Corn) using existing slot icon references as clean fallbacks
            var iconHead = AssetDatabase.LoadAssetAtPath<EquipmentItemData>("Assets/Data/Items/Equipment/item_burrow_hood.asset")?.itemIcon;
            var iconChest = AssetDatabase.LoadAssetAtPath<EquipmentItemData>("Assets/Data/Items/Equipment/item_swift_root_armor.asset")?.itemIcon;
            var iconGloves = AssetDatabase.LoadAssetAtPath<EquipmentItemData>("Assets/Data/Items/Equipment/item_fang_grips.asset")?.itemIcon;
            var iconBoots = AssetDatabase.LoadAssetAtPath<EquipmentItemData>("Assets/Data/Items/Equipment/item_underground_striders.asset")?.itemIcon;
            var iconAcc = AssetDatabase.LoadAssetAtPath<EquipmentItemData>("Assets/Data/Items/Equipment/item_sweet_potato_heart.asset")?.itemIcon;

            var generatedItems = new List<ItemData>();

            // Taro Combat Set (72,000 G total, +160 HP, +32 DEF, unlockDay = 41)
            generatedItems.Add(UpsertArmor("Assets/Data/Items/Equipment/item_taro_horn_helm.asset",
                "item_taro_horn_helm", "Taro Horn Helm", EquipmentSlotType.Helmet, "Taro", 41,
                10000, 3500, 25, 6, 0f, 0f, 0f, 0f, 0.05f, 0f, 0f, 0f, 0f, iconHead,
                "Reinforced taro-root helm. +25 HP, +6 DEF, +5% Poise Damage."));
            generatedItems.Add(UpsertArmor("Assets/Data/Items/Equipment/item_colossus_bark_plate.asset",
                "item_colossus_bark_plate", "Colossus Bark Plate", EquipmentSlotType.Chest, "Taro", 41,
                22000, 7700, 55, 12, 0f, 0f, 0f, 0f, 0f, 0f, 0.08f, 0f, 0f, iconChest,
                "Dense colossus bark cuirass. +55 HP, +12 DEF, +8% Knockback Resistance."));
            generatedItems.Add(UpsertArmor("Assets/Data/Items/Equipment/item_iron_root_gauntlets.asset",
                "item_iron_root_gauntlets", "Iron Root Gauntlets", EquipmentSlotType.Gloves, "Taro", 41,
                12000, 4200, 20, 4, 0.05f, 0f, 0f, 0f, 0f, 0.10f, 0f, 0f, 0f, iconGloves,
                "Iron-bound root gauntlets. +20 HP, +4 DEF, +5% Atk Spd, +10% Heavy Damage."));
            generatedItems.Add(UpsertArmor("Assets/Data/Items/Equipment/item_earthshaker_greaves.asset",
                "item_earthshaker_greaves", "Earthshaker Greaves", EquipmentSlotType.Boots, "Taro", 41,
                12000, 4200, 25, 5, 0f, 0.05f, 0f, 0f, 0.10f, 0f, 0f, 0f, 0f, iconBoots,
                "Weighted earthen greaves. +25 HP, +5 DEF, +5% Move Spd, +10% Poise Damage."));
            generatedItems.Add(UpsertArmor("Assets/Data/Items/Equipment/item_heartroot_talisman.asset",
                "item_heartroot_talisman", "Heartroot Talisman", EquipmentSlotType.Necklace, "Taro", 41,
                16000, 5600, 35, 5, 0f, 0f, 0.05f, 0f, 0f, 0f, 0f, 0.05f, 0f, iconAcc,
                "Ancient Heartroot relic. +35 HP, +5 DEF, +5% Crit Chance, +5% Healing Received."));

            // Corn Combat Set (84,000 G total, +110 HP, +22 DEF, +20% Crit, +20% Crit DMG, unlockDay = 41)
            generatedItems.Add(UpsertArmor("Assets/Data/Items/Equipment/item_ranger_sight_visor.asset",
                "item_ranger_sight_visor", "Ranger Sight Visor", EquipmentSlotType.Helmet, "Corn", 41,
                12000, 4200, 20, 4, 0f, 0.02f, 0.06f, 0.05f, 0f, 0f, 0f, 0f, 0f, iconHead,
                "Precision corn-husk visor. +20 HP, +4 DEF, +2% Move Spd, +6% Crit, +5% Crit DMG."));
            generatedItems.Add(UpsertArmor("Assets/Data/Items/Equipment/item_golden_husk_coat.asset",
                "item_golden_husk_coat", "Golden Husk Coat", EquipmentSlotType.Chest, "Corn", 41,
                25000, 8750, 35, 8, 0f, 0.03f, 0.04f, 0.05f, 0f, 0f, 0f, 0f, 0f, iconChest,
                "Layered golden husk duster. +35 HP, +8 DEF, +3% Move Spd, +4% Crit, +5% Crit DMG."));
            generatedItems.Add(UpsertArmor("Assets/Data/Items/Equipment/item_kernel_trigger_bracers.asset",
                "item_kernel_trigger_bracers", "Kernel Trigger Bracers", EquipmentSlotType.Gloves, "Corn", 41,
                14000, 4900, 15, 3, 0.08f, 0f, 0.05f, 0.05f, 0f, 0f, 0f, 0f, 0f, iconGloves,
                "Quick-release sling bracers. +15 HP, +3 DEF, +8% Atk Spd, +5% Crit, +5% Crit DMG."));
            generatedItems.Add(UpsertArmor("Assets/Data/Items/Equipment/item_stalker_tread_boots.asset",
                "item_stalker_tread_boots", "Stalker Tread Boots", EquipmentSlotType.Boots, "Corn", 41,
                14000, 4900, 20, 4, 0f, 0.07f, 0f, 0f, 0f, 0f, 0f, 0f, 0.10f, iconBoots,
                "Light field boots. +20 HP, +4 DEF, +7% Move Spd, -10% Dodge Stamina Cost."));
            generatedItems.Add(UpsertArmor("Assets/Data/Items/Equipment/item_golden_cob_emblem.asset",
                "item_golden_cob_emblem", "Golden Cob Emblem", EquipmentSlotType.Necklace, "Corn", 41,
                19000, 6650, 20, 3, 0.04f, 0f, 0.05f, 0.05f, 0f, 0f, 0f, 0f, 0f, iconAcc,
                "Marksman emblem. +20 HP, +3 DEF, +4% Atk Spd, +5% Crit, +5% Crit DMG."));

            // 5. Load ingredients for recipe calibration
            var cropSp = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/Data/Items/Crops/Crop_SweetPotato.asset");
            var cropTaro = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/Data/Items/Crops/Crop_Taro.asset");
            var cropCorn = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/Data/Items/Crops/Crop_Corn.asset");
            var matSeasoning = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/Data/Items/Materials/Mat_Seasoning.asset");
            var matCoconut = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/Data/Items/Materials/Mat_Coconut.asset");

            // Fallback food icons
            var iconPorridge = AssetDatabase.LoadAssetAtPath<FoodItemData>("Assets/Data/Items/Food/Food_SweetPotatoPorridge.asset")?.itemIcon;
            var iconStew = AssetDatabase.LoadAssetAtPath<FoodItemData>("Assets/Data/Items/Food/Food_TaroCoconutStew.asset")?.itemIcon;
            var iconFeast = AssetDatabase.LoadAssetAtPath<FoodItemData>("Assets/Data/Items/Food/Food_SweetPotatoFeast.asset")?.itemIcon;

            // 6. Create 4 New Food Assets (3 Instant Recovery + 1 Master Gastronomy)
            var foodInstantSmall = UpsertFood("Assets/Data/Items/Food/Food_SteamedSweetPotatoCup.asset",
                "food_instant_small", "Steamed Sweet Potato Cup", FoodTier.Small,
                GastronomyBuffType.None, true, 0, 0.10f, 0f, 10f, 5f, 220, 120, iconPorridge,
                "Warm steamed cup. Instant Recovery: +10% Max HP (preserves active battle buffs). (+10 Hunger, +5 Hydration)",
                null);
            var foodInstantMed = UpsertFood("Assets/Data/Items/Food/Food_HeartyTaroBroth.asset",
                "food_instant_medium", "Hearty Taro Broth", FoodTier.Medium,
                GastronomyBuffType.None, true, 0, 0.25f, 0f, 15f, 15f, 450, 260, iconStew,
                "Rich restorative broth. Instant Recovery: +25% Max HP (preserves active battle buffs). (+15 Hunger, +15 Hydration)",
                null);
            var foodInstantLarge = UpsertFood("Assets/Data/Items/Food/Food_GoldenElixirSoup.asset",
                "food_instant_large", "Golden Elixir Soup", FoodTier.Large,
                GastronomyBuffType.None, true, 0, 0.50f, 0.10f, 25f, 20f, 950, 580, iconStew,
                "Concentrated greenhollow elixir. Instant Recovery: +50% Max HP & +10% Stamina (preserves active battle buffs).",
                null);
            var foodBerserker = UpsertFood("Assets/Data/Items/Food/Food_GreenhollowBerserkerPlatter.asset",
                "food_berserker_platter", "Greenhollow Berserker Platter", FoodTier.Master,
                GastronomyBuffType.BerserkerHarvest, false, 0, 0f, 0f, 40f, 15f, 1600, 950, iconFeast,
                "Master Gastronomy feast. Grants Berserker Harvest (+40% Finisher DMG, +15% ATK) for 150s.",
                new List<BuffEffectData>
                {
                    new BuffEffectData(BuffType.AttackDamagePercent, 0.15f, 150f, "Berserker Harvest", "+15% Attack Damage & +40% Finisher DMG")
                });

            generatedItems.Add(foodInstantSmall);
            generatedItems.Add(foodInstantMed);
            generatedItems.Add(foodInstantLarge);
            generatedItems.Add(foodBerserker);

            // 7. Create 4 New Recipes
            var all13Recipes = new List<KitchenRecipe>();
            all13Recipes.Add(UpsertRecipe("Assets/Data/Recipes/Cooking/Recipe_SteamedSweetPotatoCup.asset",
                "Steamed Sweet Potato Cup", foodInstantSmall, 2, 45f, 10f, iconPorridge,
                "Instant Recovery (+10% Max HP). Preserves active battle buff.",
                new[] { (cropSp, 1), (matSeasoning, 1) }));
            all13Recipes.Add(UpsertRecipe("Assets/Data/Recipes/Cooking/Recipe_HeartyTaroBroth.asset",
                "Hearty Taro Broth", foodInstantMed, 2, 75f, 15f, iconStew,
                "Instant Recovery (+25% Max HP). Preserves active battle buff.",
                new[] { (cropTaro, 1), (matSeasoning, 1) }));
            all13Recipes.Add(UpsertRecipe("Assets/Data/Recipes/Cooking/Recipe_GoldenElixirSoup.asset",
                "Golden Elixir Soup", foodInstantLarge, 1, 120f, 20f, iconStew,
                "Instant Recovery (+50% Max HP & +10% Stamina). Preserves active battle buff.",
                new[] { (cropTaro, 1), (cropCorn, 1), (matCoconut, 1) }));
            all13Recipes.Add(UpsertRecipe("Assets/Data/Recipes/Cooking/Recipe_GreenhollowBerserkerPlatter.asset",
                "Greenhollow Berserker Platter", foodBerserker, 1, 300f, 15f, iconFeast,
                "Master Gastronomy: +15% ATK & Berserker Harvest (+40% Finisher DMG) for 150s.",
                new[] { (cropCorn, 2), (cropTaro, 1), (matCoconut, 1) }));

            // 8. Update 9 Existing Food & Recipe Assets (V0.4 720s cook times + explicit GastronomyBuffType + strip BottleOfWater)
            UpdateExistingFoodGastronomy("Assets/Data/Items/Food/Food_TaroCoconutStew.asset", GastronomyBuffType.IronRootStance,
                new List<BuffEffectData>
                {
                    new BuffEffectData(BuffType.AttackDamagePercent, 0.12f, 120f, "Iron Root Stance ATK", "+12% Attack Damage"),
                    new BuffEffectData(BuffType.AttackSpeedPercent, 0.12f, 120f, "Iron Root Stance SPD", "+12% Attack Speed")
                });
            UpdateExistingFoodGastronomy("Assets/Data/Items/Food/Food_TaroCornStew.asset", GastronomyBuffType.ReflectiveShell,
                new List<BuffEffectData>
                {
                    new BuffEffectData(BuffType.AttackDamagePercent, 0.10f, 120f, "Reflective Shell ATK", "+10% Attack Damage"),
                    new BuffEffectData(BuffType.AttackSpeedPercent, 0.10f, 120f, "Reflective Shell SPD", "+10% Attack Speed")
                });
            UpdateExistingFoodGastronomy("Assets/Data/Items/Food/Food_SweetPotatoFeast.asset", GastronomyBuffType.AgilitySurge,
                new List<BuffEffectData>
                {
                    new BuffEffectData(BuffType.MoveSpeedPercent, 0.20f, 120f, "Agility Surge Move", "+20% Movement Speed"),
                    new BuffEffectData(BuffType.StaminaRegenPercent, 0.15f, 120f, "Agility Surge Stam", "+15% Stamina Regen"),
                    new BuffEffectData(BuffType.AttackDamagePercent, 0.10f, 120f, "Agility Surge ATK", "+10% Attack Damage")
                });

            var existingUpdates = new (string path, float duration, float waterLiters)[]
            {
                ("Assets/Data/Recipes/Cooking/Recipe_TaroChip.asset", 60f, 0f),
                ("Assets/Data/Recipes/Cooking/Recipe_RoastedSweetPotato.asset", 60f, 0f),
                ("Assets/Data/Recipes/Cooking/Recipe_CornPorridge.asset", 60f, 10f),
                ("Assets/Data/Recipes/Cooking/Recipe_TaroDumpling.asset", 80f, 15f),
                ("Assets/Data/Recipes/Cooking/Recipe_PurpleYamCake.asset", 120f, 15f),
                ("Assets/Data/Recipes/Cooking/Recipe_SweetPotatoPorridge.asset", 120f, 10f),
                ("Assets/Data/Recipes/Cooking/Recipe_TaroCoconutStew.asset", 200f, 20f),
                ("Assets/Data/Recipes/Cooking/Recipe_TaroCornStew.asset", 200f, 20f),
                ("Assets/Data/Recipes/Cooking/Recipe_SweetPotatoFeast.asset", 280f, 0f)
            };

            foreach (var upd in existingUpdates)
            {
                var r = UpdateExistingRecipe(upd.path, upd.duration, upd.waterLiters);
                if (r != null) all13Recipes.Add(r);
            }

            // 9. Register all generated items in ItemDatabase without duplicates
            RegisterItemsInDatabase(db, generatedItems);

            // 10. Sync active scene KitchenStove recipe catalog if present in editor scene
            var sceneStove = UnityEngine.Object.FindFirstObjectByType<KitchenStove>(FindObjectsInactive.Include);
            if (sceneStove != null && all13Recipes.Count == 13)
            {
                var so = new SerializedObject(sceneStove);
                var prop = so.FindProperty("recipes");
                if (prop != null && prop.isArray)
                {
                    prop.arraySize = all13Recipes.Count;
                    for (int i = 0; i < all13Recipes.Count; i++)
                    {
                        prop.GetArrayElementAtIndex(i).objectReferenceValue = all13Recipes[i];
                    }
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(sceneStove);
                }
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[V0.4 Migrator] Completed idempotent migration: {generatedItems.Count} new/updated items, {all13Recipes.Count} recipes synced.");
        }

        private static void MigrateBossCore(string assetPath)
        {
            var mat = AssetDatabase.LoadAssetAtPath<ItemData>(assetPath);
            if (mat == null) return;
            mat.canSell = false;
            mat.buyPrice = 0;
            mat.sellPrice = 0;
            EditorUtility.SetDirty(mat);
        }

        private static void MigrateEnemy(string assetPath, int minGold, int maxGold, float goldChance)
        {
            var enemy = AssetDatabase.LoadAssetAtPath<EnemyData>(assetPath);
            if (enemy == null) return;
            enemy.minGold = minGold;
            enemy.maxGold = maxGold;
            enemy.goldChance = goldChance;
            EditorUtility.SetDirty(enemy);
        }

        private static void MigrateSeedGrowth(string assetPath, float growthDuration)
        {
            var seed = AssetDatabase.LoadAssetAtPath<SeedItemData>(assetPath);
            if (seed == null) return;
            seed.growthDuration = growthDuration;
            EditorUtility.SetDirty(seed);
        }

        private static EquipmentItemData UpsertArmor(
            string assetPath,
            string itemId,
            string itemName,
            EquipmentSlotType slotType,
            string setName,
            int unlockDay,
            int buyPrice,
            int sellPrice,
            int bonusHealth,
            int bonusDefense,
            float bonusAtkSpd,
            float bonusMoveSpd,
            float bonusCrit,
            float bonusCritDmg,
            float bonusPoise,
            float bonusHeavyDmg,
            float bonusKbRes,
            float bonusHealRec,
            float bonusDodgeStamRed,
            Sprite icon,
            string description)
        {
            var asset = AssetDatabase.LoadAssetAtPath<EquipmentItemData>(assetPath);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<EquipmentItemData>();
                AssetDatabase.CreateAsset(asset, assetPath);
            }

            asset.itemId = itemId;
            asset.itemName = itemName;
            asset.category = ItemCategory.Tool;
            asset.rarity = ItemRarity.Rare;
            asset.type = ItemData.ItemType.Tool;
            asset.maxStack = 1;
            asset.buyPrice = buyPrice;
            asset.sellPrice = sellPrice;
            asset.canSell = true;
            asset.slotType = slotType;
            asset.setName = setName;
            asset.unlockDay = unlockDay;
            asset.bonusHealth = bonusHealth;
            asset.bonusDefense = bonusDefense;
            asset.bonusAttackSpeed = bonusAtkSpd;
            asset.bonusMoveSpeed = bonusMoveSpd;
            asset.bonusCriticalChance = bonusCrit;
            asset.bonusCritDamage = bonusCritDmg;
            asset.bonusPoiseDamage = bonusPoise;
            asset.bonusHeavyDamage = bonusHeavyDmg;
            asset.bonusKnockbackResistance = bonusKbRes;
            asset.bonusHealingReceived = bonusHealRec;
            asset.bonusDodgeStaminaReduction = bonusDodgeStamRed;
            if (asset.itemIcon == null && icon != null) asset.itemIcon = icon;
            asset.description = description;

            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static FoodItemData UpsertFood(
            string assetPath,
            string itemId,
            string itemName,
            FoodTier tier,
            GastronomyBuffType gastronomyBuff,
            bool isInstantRecovery,
            int healAmount,
            float healPercentMaxHp,
            float staminaRestorePercent,
            float hungerRestore,
            float hydrationRestore,
            int buyPrice,
            int sellPrice,
            Sprite icon,
            string description,
            List<BuffEffectData> buffs)
        {
            var asset = AssetDatabase.LoadAssetAtPath<FoodItemData>(assetPath);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<FoodItemData>();
                AssetDatabase.CreateAsset(asset, assetPath);
            }

            asset.itemId = itemId;
            asset.itemName = itemName;
            asset.category = ItemCategory.Food;
            asset.type = ItemData.ItemType.Consumable;
            asset.maxStack = 20;
            asset.foodTier = tier;
            asset.foodCategory = ItemData.FoodCategory.Dish;
            asset.gastronomyBuff = gastronomyBuff;
            asset.isInstantRecovery = isInstantRecovery;
            asset.healAmount = healAmount;
            asset.healPercentMaxHp = healPercentMaxHp;
            asset.staminaRestorePercent = staminaRestorePercent;
            asset.hungerRestore = hungerRestore;
            asset.hydrationRestore = hydrationRestore;
            asset.buyPrice = buyPrice;
            asset.sellPrice = sellPrice;
            asset.canSell = true;
            if (asset.itemIcon == null && icon != null) asset.itemIcon = icon;
            asset.description = description;
            asset.buffEffects = buffs ?? new List<BuffEffectData>();

            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static void UpdateExistingFoodGastronomy(string assetPath, GastronomyBuffType buffType, List<BuffEffectData> updatedBuffs)
        {
            var asset = AssetDatabase.LoadAssetAtPath<FoodItemData>(assetPath);
            if (asset == null) return;
            asset.gastronomyBuff = buffType;
            asset.isInstantRecovery = false;
            if (updatedBuffs != null)
            {
                asset.buffEffects = updatedBuffs;
            }
            EditorUtility.SetDirty(asset);
        }

        private static KitchenRecipe UpsertRecipe(
            string assetPath,
            string recipeName,
            ItemData output,
            int outputCount,
            float processTime,
            float waterRequired,
            Sprite icon,
            string description,
            (ItemData item, int qty)[] ingredients)
        {
            var recipe = AssetDatabase.LoadAssetAtPath<KitchenRecipe>(assetPath);
            if (recipe == null)
            {
                recipe = ScriptableObject.CreateInstance<KitchenRecipe>();
                AssetDatabase.CreateAsset(recipe, assetPath);
            }

            recipe.input = null;
            recipe.recipeName = recipeName;
            recipe.output = output;
            recipe.outputCount = outputCount;
            recipe.processTime = processTime;
            recipe.waterRequired = waterRequired;
            if (recipe.recipeIcon == null && icon != null) recipe.recipeIcon = icon;
            recipe.description = description;

            recipe.ingredients = new List<RecipeIngredient>();
            if (ingredients != null)
            {
                foreach (var entry in ingredients)
                {
                    if (entry.item != null)
                    {
                        recipe.ingredients.Add(new RecipeIngredient { item = entry.item, quantity = entry.qty });
                    }
                }
            }

            EditorUtility.SetDirty(recipe);
            return recipe;
        }

        private static KitchenRecipe UpdateExistingRecipe(string assetPath, float processTime, float waterRequired)
        {
            var recipe = AssetDatabase.LoadAssetAtPath<KitchenRecipe>(assetPath);
            if (recipe == null) return null;

            recipe.processTime = processTime;
            recipe.waterRequired = waterRequired;

            if (recipe.ingredients != null)
            {
                recipe.ingredients.RemoveAll(ing =>
                    ing == null ||
                    ing.item == null ||
                    string.Equals(ing.item.itemId, "food_bottle_water", StringComparison.OrdinalIgnoreCase));
            }

            EditorUtility.SetDirty(recipe);
            return recipe;
        }

        private static void RegisterItemsInDatabase(ItemDatabase db, List<ItemData> itemsToEnsure)
        {
            var so = new SerializedObject(db);
            var prop = so.FindProperty("allItems");
            if (prop == null || !prop.isArray) return;

            var existingSet = new HashSet<ItemData>();
            for (int i = 0; i < prop.arraySize; i++)
            {
                var item = prop.GetArrayElementAtIndex(i).objectReferenceValue as ItemData;
                if (item != null) existingSet.Add(item);
            }

            foreach (var item in itemsToEnsure)
            {
                if (item != null && existingSet.Add(item))
                {
                    int idx = prop.arraySize;
                    prop.InsertArrayElementAtIndex(idx);
                    prop.GetArrayElementAtIndex(idx).objectReferenceValue = item;
                }
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(db);
            db.Initialize();
        }
    }
}
