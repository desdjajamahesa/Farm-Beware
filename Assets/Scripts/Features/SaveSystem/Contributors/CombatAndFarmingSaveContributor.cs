using System.Collections.Generic;
using UnityEngine;
using FeaturesCombat;
using FeaturesCombat.UI;
using FeaturesFarming;
using FeaturesSaveSystem.Core;

namespace FeaturesSaveSystem.Contributors
{
    /// <summary>
    /// Captures and hydrates Night Brawl combat wave/enemy state, world drops cleanup,
    /// farmland expansion capacity/hoe/harvest-moon state, and individual FarmlandTile crops.
    /// </summary>
    public sealed class CombatAndFarmingSaveContributor : ISaveStateContributor
    {
        public string ContributorId => "CombatAndFarming";
        public int CaptureOrder => 500;
        public int HydrationOrder => 500;

        public void Capture(GameSaveData data, SaveContributorContext context)
        {
            if (data == null || context == null)
            {
                return;
            }

            CaptureCombatState(data, context);
            CaptureFarmingState(data, context);
        }

        public void Hydrate(GameSaveData data, SaveContributorContext context)
        {
            if (data == null || context == null)
            {
                return;
            }

            HydrateCombatState(data, context);
            HydrateFarmingState(data, context);
        }

        public void ClearCaches()
        {
        }

        private static void CaptureCombatState(GameSaveData data, SaveContributorContext context)
        {
            NightBrawlManager brawl = context.ResolveNightBrawl();
            if (brawl == null)
            {
                return;
            }

            data.nightCurrentWave = brawl.CurrentWave;
            data.nightTotalWaves = brawl.TotalWaves;
            data.isNightBrawlActive = brawl.IsNightBrawlActive;

            IReadOnlyList<EnemyBase> enemies = brawl.ActiveEnemies;
            if (enemies != null)
            {
                for (int i = 0; i < enemies.Count; i++)
                {
                    EnemyBase enemy = enemies[i];
                    if (enemy != null && !enemy.IsDead)
                    {
                        data.activeEnemies.Add(new SavedEnemyData
                        {
                            enemyType = (int)enemy.enemyType,
                            currentHealth = enemy.currentHealth,
                            maxHealth = enemy.maxHealth,
                            posX = enemy.transform.position.x,
                            posY = enemy.transform.position.y,
                            posZ = enemy.transform.position.z,
                            rotY = enemy.transform.eulerAngles.y
                        });
                    }
                }
            }

            IReadOnlyList<EnemyType> pendingSpawns = brawl.PendingWaveSpawns;
            if (pendingSpawns != null)
            {
                for (int i = 0; i < pendingSpawns.Count; i++)
                {
                    data.nightBrawlPendingWaveEnemies.Add((int)pendingSpawns[i]);
                }
            }
        }

        private static void CaptureFarmingState(GameSaveData data, SaveContributorContext context)
        {
            FarmlandExpansionManager expansion = context.ResolveFarmlandExpansion();
            if (expansion != null)
            {
                data.unlockedFarmlandPlots = expansion.UnlockedPlotCount;
                data.hoeLevel = expansion.HoeLevel;
                data.isHarvestMoonNextDay = expansion.IsHarvestMoonNextDay;
                data.isHarvestMoonActiveToday = expansion.IsHarvestMoonActiveToday;
            }
            else
            {
                data.unlockedFarmlandPlots = 6;
            }

            FarmlandTile[] tiles = Object.FindObjectsByType<FarmlandTile>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (tiles == null)
            {
                return;
            }

            for (int i = 0; i < tiles.Length; i++)
            {
                FarmlandTile tile = tiles[i];
                if (tile == null) continue;

                string seedId = "";
                if (tile.PlantedSeed != null)
                {
                    seedId = !string.IsNullOrEmpty(tile.PlantedSeed.itemId) ? tile.PlantedSeed.itemId : tile.PlantedSeed.name;
                }

                data.farmlandTiles.Add(new SavedFarmlandTile
                {
                    tileName = tile.gameObject.name,
                    tileState = (int)tile.CurrentState,
                    seedItemId = seedId,
                    growthProgress = tile.GrowthProgress,
                    currentTimer = tile.CurrentTimer,
                    growthDuration = tile.GrowthDuration,
                    remainingPerfectTimingSeconds = tile.RemainingPerfectTimingSeconds
                });
            }
        }

        private static void HydrateCombatState(GameSaveData data, SaveContributorContext context)
        {
            EnemyHealthBarManager enemyBars = context.ResolveEnemyHealthBars();
            if (enemyBars != null)
            {
                enemyBars.ReleaseAllBars();
            }

            BossHealthBarManager bossBars = context.ResolveBossHealthBars();
            if (bossBars != null)
            {
                bossBars.ClearAllBosses();
            }

            NightBrawlManager brawl = context.ResolveNightBrawl();
            if (brawl != null)
            {
                brawl.RestoreNightBrawlState(
                    data.currentDay,
                    data.nightCurrentWave,
                    data.nightTotalWaves,
                    data.isNightEncounterCleared,
                    data.isNightBrawlActive,
                    data.activeEnemies,
                    data.nightBrawlPendingWaveEnemies);
            }
            else
            {
                EnemyBase[] existingEnemies = Object.FindObjectsByType<EnemyBase>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                for (int i = 0; i < existingEnemies.Length; i++)
                {
                    if (existingEnemies[i] != null) Object.Destroy(existingEnemies[i].gameObject);
                }
            }

            WorldItemPickup[] worldPickups = Object.FindObjectsByType<WorldItemPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < worldPickups.Length; i++)
            {
                if (worldPickups[i] != null) Object.Destroy(worldPickups[i].gameObject);
            }
        }

        private static void HydrateFarmingState(GameSaveData data, SaveContributorContext context)
        {
            FarmlandExpansionManager expansion = context.ResolveFarmlandExpansion();
            if (expansion != null)
            {
                int targetPlots = data.unlockedFarmlandPlots >= 6 ? data.unlockedFarmlandPlots : 6;
                expansion.SetUnlockedPlotCount(targetPlots);
                expansion.SetHoeLevel(Mathf.Max(1, data.hoeLevel));
                expansion.SetHarvestMoonState(data.isHarvestMoonActiveToday, data.isHarvestMoonNextDay);
                expansion.RefreshAllPlots();
            }

            FarmlandTile[] tiles = Object.FindObjectsByType<FarmlandTile>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (tiles == null)
            {
                return;
            }

            for (int i = 0; i < tiles.Length; i++)
            {
                if (tiles[i] != null) tiles[i].ResetTileState();
            }

            if (data.farmlandTiles == null || data.farmlandTiles.Count == 0)
            {
                return;
            }

            var tileLookup = new Dictionary<string, FarmlandTile>(tiles.Length);
            for (int i = 0; i < tiles.Length; i++)
            {
                FarmlandTile t = tiles[i];
                if (t != null && !tileLookup.ContainsKey(t.gameObject.name))
                {
                    tileLookup.Add(t.gameObject.name, t);
                }
            }

            for (int i = 0; i < data.farmlandTiles.Count; i++)
            {
                SavedFarmlandTile savedTile = data.farmlandTiles[i];
                if (savedTile != null && tileLookup.TryGetValue(savedTile.tileName, out var tile))
                {
                    SeedItemData seed = null;
                    if (!string.IsNullOrEmpty(savedTile.seedItemId))
                    {
                        seed = context.ResolveItem(savedTile.seedItemId) as SeedItemData;
                    }

                    tile.RestoreCropState(
                        (TileState)savedTile.tileState,
                        seed,
                        savedTile.growthProgress,
                        savedTile.currentTimer,
                        savedTile.growthDuration);
                    tile.RestorePerfectTimingRemaining(savedTile.remainingPerfectTimingSeconds);
                }
            }
        }
    }
}
