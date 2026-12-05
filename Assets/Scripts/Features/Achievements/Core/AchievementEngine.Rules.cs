using System;
using FarmBeware.Core.Runtime;

namespace FeaturesAchievements.Core
{
    public sealed partial class AchievementEngine
    {
        private const int MaxWeaponUpgradeLevel = 10;
        private const int MaxArmorUpgradeLevel = 10;
        private const int InitialFarmlandPlotCount = 6;
        private const int PlotsPerExpansionDeed = 2;
        private const int TotalExpansionDeeds = 5;
        private const int RequiredArmorSlotsForFullyEquipped = 5;
        private const float EarlyBirdCutoffHour = 7.0f;
        private const float PerfectTimingWindowSeconds = 10.0f;
        private const float LowHpRatioThreshold = 0.10f;

        public void UpdatePlayerHealthSnapshot(int currentHealth, int maxHealth)
        {
            _lastPlayerHealth = currentHealth < 0 ? 0 : currentHealth;
            if (maxHealth > 0)
            {
                _lastPlayerMaxHealth = maxHealth;
            }
        }

        public void RecordDayChanged(int newDay)
        {
            if (newDay > _counters.highestDayReached)
            {
                _counters.highestDayReached = newDay;
            }

            if (newDay != _counters.trackedDay)
            {
                _counters.trackedDay = newDay;
                _counters.harvestedSweetPotatoToday = false;
                _counters.harvestedTaroToday = false;
                _counters.harvestedCornToday = false;
                _counters.farmedToday = false;
                _counters.cookedToday = false;
                _counters.soldCropToday = false;
                _counters.upgradedToday = false;
                _counters.skippedDayWithBed = false;
            }

            if (newDay >= 2)
            {
                Unlock(AchievementIds.SurvivalNewBeginning);
            }

            SetProgress(AchievementIds.SurvivalTheLongJourney, _counters.highestDayReached);
            SetProgress(AchievementIds.SurvivalOneHundredDays, _counters.highestDayReached);
        }

        public void RecordDaySkippedToNight()
        {
            _counters.skippedDayWithBed = true;
            _counters.consecutiveNightsNoSkip = 0;
            SetProgress(AchievementIds.SpecialNoRestForTheFarmer, 0, allowDecrease: true);
        }

        public void RecordFarmingActivity()
        {
            _counters.farmedToday = true;
            UpdateWorkaholicProgress();
        }

        public void RecordCropHarvested(string cropFamilyId, int count, float secondsSinceMature, float currentHour)
        {
            if (count <= 0) return;

            _counters.farmedToday = true;
            _counters.totalCropsHarvested += count;

            SetProgress(AchievementIds.FarmFirstHarvest, _counters.totalCropsHarvested);
            SetProgress(AchievementIds.FarmGreenThumb, _counters.totalCropsHarvested);
            SetProgress(AchievementIds.FarmDedicatedFarmer, _counters.totalCropsHarvested);
            SetProgress(AchievementIds.FarmMasterFarmer, _counters.totalCropsHarvested);

            if (!string.IsNullOrEmpty(cropFamilyId))
            {
                if (cropFamilyId.IndexOf("sweet", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    _counters.sweetPotatoHarvested += count;
                    _counters.harvestedSweetPotatoToday = true;
                    SetProgress(AchievementIds.FarmSweetPotatoSpecialist, _counters.sweetPotatoHarvested);
                }
                else if (cropFamilyId.IndexOf("taro", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    _counters.taroHarvested += count;
                    _counters.harvestedTaroToday = true;
                    SetProgress(AchievementIds.FarmTaroSpecialist, _counters.taroHarvested);
                }
                else if (cropFamilyId.IndexOf("corn", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    _counters.cornHarvested += count;
                    _counters.harvestedCornToday = true;
                    SetProgress(AchievementIds.FarmCornSpecialist, _counters.cornHarvested);
                }
            }

            int todayVariety = CountTrue(
                _counters.harvestedSweetPotatoToday,
                _counters.harvestedTaroToday,
                _counters.harvestedCornToday);
            SetProgress(AchievementIds.FarmThreeOfAKind, todayVariety);

            if (secondsSinceMature >= 0f && secondsSinceMature <= PerfectTimingWindowSeconds)
            {
                Unlock(AchievementIds.FarmPerfectTiming);
            }

            if (currentHour >= 0f && currentHour < EarlyBirdCutoffHour)
            {
                Unlock(AchievementIds.SpecialEarlyBird);
            }

            UpdateWorkaholicProgress();
        }

        public void RecordFarmlandPlotsExpanded(int unlockedPlotCount)
        {
            int clamped = unlockedPlotCount < InitialFarmlandPlotCount ? InitialFarmlandPlotCount : unlockedPlotCount;
            if (clamped > _counters.highestFarmlandPlotsUnlocked)
            {
                _counters.highestFarmlandPlotsUnlocked = clamped;
            }

            int deeds = (_counters.highestFarmlandPlotsUnlocked - InitialFarmlandPlotCount) / PlotsPerExpansionDeed;
            if (deeds < 0) deeds = 0;
            else if (deeds > TotalExpansionDeeds) deeds = TotalExpansionDeeds;

            SetProgress(AchievementIds.FarmOfDreams, deeds);
        }

        public void RecordCropSold(int count, int goldEarned)
        {
            if (count > 0)
            {
                _counters.totalCropsSold += count;
            }
            if (goldEarned > 0)
            {
                _counters.totalGoldEarnedFromFarming += goldEarned;
            }

            _counters.soldCropToday = true;

            SetProgress(AchievementIds.EconFirstSale, _counters.totalCropsSold);
            SetProgress(AchievementIds.EconSmallBusiness, _counters.totalGoldEarnedFromFarming);
            SetProgress(AchievementIds.EconGrowingBusiness, _counters.totalGoldEarnedFromFarming);
            SetProgress(AchievementIds.EconFarmingTycoon, _counters.totalGoldEarnedFromFarming);

            UpdateResourceManagerAndFarmersChoice();
            UpdateWorkaholicProgress();
        }

        public void RecordGoldEarned(int goldEarned)
        {
            if (goldEarned <= 0) return;
            _counters.totalGoldEarned += goldEarned;
            SetProgress(AchievementIds.EconMillionaireFarmer, _counters.totalGoldEarned);
        }

        public void RecordGoldBalanceChanged(int currentGold)
        {
            SetProgress(AchievementIds.EconRichFarmer, currentGold);
        }

        public void RecordUpgradeGoldSpent(int goldSpent)
        {
            if (goldSpent <= 0) return;

            _counters.totalGoldSpentOnUpgrades += goldSpent;
            _counters.upgradedToday = true;

            SetProgress(AchievementIds.EconBigSpender, _counters.totalGoldSpentOnUpgrades);
            UpdateWorkaholicProgress();
        }

        public void RecordDishCooked(bool isBattleFood, int count = 1)
        {
            if (count <= 0) return;

            _counters.totalFoodsCooked += count;
            _counters.cookedToday = true;

            SetProgress(AchievementIds.CookFirstRecipe, _counters.totalFoodsCooked);
            SetProgress(AchievementIds.CookChefsApprentice, _counters.totalFoodsCooked);
            SetProgress(AchievementIds.CookMasterChef, _counters.totalFoodsCooked);

            if (isBattleFood)
            {
                Unlock(AchievementIds.CookPreparedForBattle);
            }

            UpdateResourceManagerAndFarmersChoice();
            UpdateWorkaholicProgress();
        }

        public void RecordFoodConsumed(AchievementFoodType foodType, int healAmount, int maxHealth, bool isInCombat)
        {
            int resolvedMaxHp = maxHealth > 0 ? maxHealth : _lastPlayerMaxHealth;

            if (foodType == AchievementFoodType.Recovery && isInCombat)
            {
                Unlock(AchievementIds.CookSurvivalMeal);
            }

            if (healAmount > 0 && resolvedMaxHp > 0)
            {
                RecordFoodRestoredHealth(healAmount, resolvedMaxHp);
            }

            if (isInCombat && foodType >= AchievementFoodType.Recovery && foodType <= AchievementFoodType.Battle)
            {
                _distinctFoodTiersUsedTonightBitmask |= (1 << ((int)foodType - 1));
                SetProgress(AchievementIds.CookFeastBeforeBattle, CountSetBits(_distinctFoodTiersUsedTonightBitmask, 3));
            }
        }

        public void RecordFoodRestoredHealth(int cumulativeFoodHeal, int maxHealth)
        {
            int resolvedMaxHp = maxHealth > 0 ? maxHealth : _lastPlayerMaxHealth;
            if (cumulativeFoodHeal > 0 && resolvedMaxHp > 0 && cumulativeFoodHeal * 2 >= resolvedMaxHp)
            {
                Unlock(AchievementIds.CookSecondWind);
            }
        }

        public void RecordBossSpawned(string bossTypeId)
        {
            _bossStaggerCountCurrentFight = 0;
            _diedInCurrentBossFight = false;
        }

        public void RecordBossStaggered(string bossTypeId)
        {
            _bossStaggerCountCurrentFight++;
            SetProgress(AchievementIds.BossBreaker, _bossStaggerCountCurrentFight);
        }

        public void RecordEnemyDefeated(string enemyTypeId, bool isBoss, bool killedBySpecEffect)
        {
            _counters.totalMonstersKilled++;

            SetProgress(AchievementIds.CombatFirstBlood, _counters.totalMonstersKilled);
            SetProgress(AchievementIds.CombatMonsterHunter, _counters.totalMonstersKilled);
            SetProgress(AchievementIds.CombatSlayer, _counters.totalMonstersKilled);
            SetProgress(AchievementIds.CombatExterminator, _counters.totalMonstersKilled);

            if (killedBySpecEffect)
            {
                Unlock(AchievementIds.SpecialResourceful);
            }

            if (!string.IsNullOrEmpty(enemyTypeId))
            {
                if (string.Equals(enemyTypeId, "TuberMaw", StringComparison.OrdinalIgnoreCase))
                {
                    _counters.tuberMawKilled++;
                    SetProgress(AchievementIds.CombatRootSlayer, _counters.tuberMawKilled);
                }
                else if (string.Equals(enemyTypeId, "TaroBrute", StringComparison.OrdinalIgnoreCase))
                {
                    _counters.taroBruteKilled++;
                    SetProgress(AchievementIds.CombatHeavyHitter, _counters.taroBruteKilled);
                }
                else if (string.Equals(enemyTypeId, "CornMusketeer", StringComparison.OrdinalIgnoreCase))
                {
                    _counters.cornMusketeerKilled++;
                    SetProgress(AchievementIds.CombatSharpshooter, _counters.cornMusketeerKilled);
                }
                else if (string.Equals(enemyTypeId, "CyclopsTuberMaw", StringComparison.OrdinalIgnoreCase))
                {
                    _counters.defeatedCyclops = true;
                    _counters.runDefeatedCyclops = true;
                    Unlock(AchievementIds.BossCyclopsSlayer);
                }
                else if (string.Equals(enemyTypeId, "TaroColossus", StringComparison.OrdinalIgnoreCase))
                {
                    _counters.defeatedColossus = true;
                    _counters.runDefeatedColossus = true;
                    Unlock(AchievementIds.BossColossusSlayer);
                }
                else if (string.Equals(enemyTypeId, "TheRanger", StringComparison.OrdinalIgnoreCase))
                {
                    _counters.defeatedRanger = true;
                    _counters.runDefeatedRanger = true;
                    Unlock(AchievementIds.BossRangerSlayer);
                }
            }

            if (isBoss)
            {
                int lifetimeBosses = CountTrue(_counters.defeatedCyclops, _counters.defeatedColossus, _counters.defeatedRanger);
                int runBosses = CountTrue(_counters.runDefeatedCyclops, _counters.runDefeatedColossus, _counters.runDefeatedRanger);
                SetProgress(AchievementIds.BossHunter, lifetimeBosses);
                SetProgress(AchievementIds.BossApexHunter, runBosses);

                if (!_diedInCurrentBossFight)
                {
                    Unlock(AchievementIds.BossNoFear);
                }

                _bossStaggerCountCurrentFight = 0;
                _diedInCurrentBossFight = false;
            }
        }

        public void RecordPlayerDodgedAttack()
        {
            _counters.dodgesCount++;
            SetProgress(AchievementIds.CombatDodgeMaster, _counters.dodgesCount);
        }

        public void RecordPlayerDamaged(int damageAmount, int currentHealth, int maxHealth, bool isCombatHit)
        {
            UpdatePlayerHealthSnapshot(currentHealth, maxHealth);
            if (!isCombatHit || damageAmount <= 0) return;

            _tookDamageThisWave = true;
            _damageTakenThisWave += damageAmount;

            int resolvedMaxHp = maxHealth > 0 ? maxHealth : _lastPlayerMaxHealth;
            if (resolvedMaxHp > 0 && _damageTakenThisWave * 2 >= resolvedMaxHp)
            {
                _lostOverHalfHpInWave = true;
            }
        }

        public void RecordPlayerDied(bool isDuringNight)
        {
            if (isDuringNight)
            {
                _diedThisNight = true;
            }
            _diedInCurrentBossFight = true;

            _counters.runDefeatedCyclops = false;
            _counters.runDefeatedColossus = false;
            _counters.runDefeatedRanger = false;
            SetProgress(AchievementIds.BossApexHunter, 0, allowDecrease: true);
        }

        public void RecordWaveCompleted(int waveIndex, int totalWaves, float remainingHpRatio)
        {
            _counters.totalWavesCompleted++;
            SetProgress(AchievementIds.SurvivalNightWatch, _counters.totalWavesCompleted);
            SetProgress(AchievementIds.SurvivalEndlessDefender, _counters.totalWavesCompleted);
            SetProgress(AchievementIds.SurvivalWaveSurvivor, _counters.totalWavesCompleted);

            if (!_tookDamageThisWave)
            {
                Unlock(AchievementIds.CombatUntouchable);
            }

            float hpRatio = ResolveHpRatio(remainingHpRatio);
            if (hpRatio > 0f && hpRatio < LowHpRatioThreshold)
            {
                Unlock(AchievementIds.CombatLastStand);
            }

            _tookDamageThisWave = false;
            _damageTakenThisWave = 0;
        }

        public void RecordNightStarted(int dayNumber, float currentHpRatio, int distinctFoodTypesCarried, int totalFoodsCarried)
        {
            ResetTransientRuntimeState();

            float hpRatio = ResolveHpRatio(currentHpRatio);
            if (hpRatio > 0f && hpRatio < LowHpRatioThreshold)
            {
                Unlock(AchievementIds.SpecialNightOwl);
            }

            SetProgress(AchievementIds.CookFullyPrepared, distinctFoodTypesCarried);

            if (_counters.highestWeaponLevel >= MaxWeaponUpgradeLevel && totalFoodsCarried >= 3)
            {
                Unlock(AchievementIds.SpecialFullyPrepared);
            }
        }

        public void RecordNightSurvived(int dayNumber, int totalWavesClearedInNight)
        {
            if (dayNumber <= 0) return;

            _counters.nightsSurvived++;
            if (dayNumber > _counters.highestDayReached)
            {
                _counters.highestDayReached = dayNumber;
            }

            if (dayNumber >= 1)
            {
                Unlock(AchievementIds.SurvivalNewBeginning);
            }

            SetProgress(AchievementIds.SurvivalGettingStarted, _counters.nightsSurvived);
            SetProgress(AchievementIds.SurvivalFarmDefender, _counters.nightsSurvived);
            SetProgress(AchievementIds.SurvivalExperiencedFarmer, _counters.nightsSurvived);
            SetProgress(AchievementIds.SurvivalVeteranSurvivor, _counters.nightsSurvived);
            SetProgress(AchievementIds.SurvivalCenturyOfSurvival, _counters.nightsSurvived);

            SetProgress(AchievementIds.SurvivalTheLongJourney, _counters.highestDayReached);
            SetProgress(AchievementIds.SurvivalOneHundredDays, _counters.highestDayReached);

            if (dayNumber >= 100)
            {
                Unlock(AchievementIds.SurvivalGuardianOfGreenhollow);
            }

            if (totalWavesClearedInNight >= 5)
            {
                Unlock(AchievementIds.CombatSurvivor);
                if (!_diedThisNight)
                {
                    Unlock(AchievementIds.CombatPerfectDefense);
                }
            }

            if (_lostOverHalfHpInWave)
            {
                Unlock(AchievementIds.SpecialAgainstAllOdds);
            }

            if (!_counters.skippedDayWithBed)
            {
                _counters.consecutiveNightsNoSkip++;
            }
            else
            {
                _counters.consecutiveNightsNoSkip = 0;
            }

            SetProgress(AchievementIds.SpecialNoRestForTheFarmer, _counters.consecutiveNightsNoSkip, allowDecrease: true);
        }

        public void RecordEquipmentUpgraded(
            int weaponLevel,
            int armorLevel,
            bool spUnlocked,
            bool taroUnlocked,
            bool cornUnlocked,
            int activeSpecNodeLevel,
            int goldSpent)
        {
            int enabledCount = CountTrue(spUnlocked, taroUnlocked, cornUnlocked);
            int inferredPath = enabledCount == 1
                ? (spUnlocked ? 1 : (taroUnlocked ? 2 : 3))
                : 0;

            RecordEquipmentSnapshot(
                weaponLevel,
                armorLevel,
                _counters.highestEquippedArmorPieceCount,
                inferredPath,
                activeSpecNodeLevel,
                spUnlocked,
                taroUnlocked,
                cornUnlocked,
                goldSpent);
        }

        public void RecordEquipmentSnapshot(
            int weaponLevel,
            int armorLevel,
            int equippedArmorPieceCount,
            int activeSpecPath,
            int activeSpecNodeLevel,
            bool spUnlocked,
            bool taroUnlocked,
            bool cornUnlocked,
            int goldSpent)
        {
            if (weaponLevel > _counters.highestWeaponLevel)
            {
                _counters.highestWeaponLevel = weaponLevel;
            }
            if (armorLevel > _counters.highestArmorLevel)
            {
                _counters.highestArmorLevel = armorLevel;
            }
            if (equippedArmorPieceCount > _counters.highestEquippedArmorPieceCount)
            {
                _counters.highestEquippedArmorPieceCount = equippedArmorPieceCount;
            }

            if (goldSpent > 0)
            {
                _counters.totalGoldSpentOnUpgrades += goldSpent;
                _counters.upgradedToday = true;
                SetProgress(AchievementIds.EconBigSpender, _counters.totalGoldSpentOnUpgrades);
            }

            if (weaponLevel >= 2)
            {
                _counters.upgradedToday = true;
                Unlock(AchievementIds.UpgradeFirstUpgrade);
            }
            else if (armorLevel >= 2 || spUnlocked || taroUnlocked || cornUnlocked || activeSpecPath != 0)
            {
                _counters.upgradedToday = true;
            }

            SetProgress(AchievementIds.UpgradeGettingStronger, _counters.highestWeaponLevel);
            SetProgress(AchievementIds.UpgradeWeaponMaster, _counters.highestWeaponLevel);

            if (_counters.highestWeaponLevel >= MaxWeaponUpgradeLevel &&
                _counters.highestArmorLevel >= MaxArmorUpgradeLevel &&
                _counters.highestEquippedArmorPieceCount >= RequiredArmorSlotsForFullyEquipped)
            {
                Unlock(AchievementIds.UpgradeFullyEquipped);
            }

            bool spHistorical = spUnlocked || (activeSpecPath == 1 && activeSpecNodeLevel > 0);
            bool taroHistorical = taroUnlocked || (activeSpecPath == 2 && activeSpecNodeLevel > 0);
            bool cornHistorical = cornUnlocked || (activeSpecPath == 3 && activeSpecNodeLevel > 0);

            if (spHistorical || taroHistorical || cornHistorical)
            {
                Unlock(AchievementIds.UpgradeSpecialization);
            }

            if (spHistorical)
            {
                _counters.unlockedSweetPotatoSpec = true;
            }
            if (taroHistorical)
            {
                _counters.unlockedTaroSpec = true;
            }
            if (cornHistorical)
            {
                _counters.unlockedCornSpec = true;
            }

            // Per-doctrine node progress: only advance the single currently active doctrine to avoid cross-pollution.
            switch (activeSpecPath)
            {
                case 1:
                    if (activeSpecNodeLevel > _counters.sweetPotatoMaxNodeLevel)
                    {
                        _counters.sweetPotatoMaxNodeLevel = activeSpecNodeLevel;
                    }
                    SetProgress(AchievementIds.UpgradeSweetPotatoMastery, _counters.sweetPotatoMaxNodeLevel);
                    break;

                case 2:
                    if (activeSpecNodeLevel > _counters.taroMaxNodeLevel)
                    {
                        _counters.taroMaxNodeLevel = activeSpecNodeLevel;
                    }
                    SetProgress(AchievementIds.UpgradeTaroMastery, _counters.taroMaxNodeLevel);
                    break;

                case 3:
                    if (activeSpecNodeLevel > _counters.cornMaxNodeLevel)
                    {
                        _counters.cornMaxNodeLevel = activeSpecNodeLevel;
                    }
                    SetProgress(AchievementIds.UpgradeCornMastery, _counters.cornMaxNodeLevel);
                    break;
            }

            int specCount = CountTrue(
                _counters.unlockedSweetPotatoSpec,
                _counters.unlockedTaroSpec,
                _counters.unlockedCornSpec);
            SetProgress(AchievementIds.UpgradeTripleThreat, specCount);

            UpdateWorkaholicProgress();
        }

        private void UpdateResourceManagerAndFarmersChoice()
        {
            int resourceManagerCount = (_counters.soldCropToday ? 1 : 0) + (_counters.cookedToday ? 1 : 0);
            SetProgress(AchievementIds.EconResourceManager, resourceManagerCount);

            int soldCap = _counters.totalCropsSold > 100 ? 100 : _counters.totalCropsSold;
            int cookedCap = _counters.totalFoodsCooked > 100 ? 100 : _counters.totalFoodsCooked;
            SetProgress(AchievementIds.SpecialFarmersChoice, soldCap + cookedCap);
        }

        private void UpdateWorkaholicProgress()
        {
            int activitiesDone = (_counters.farmedToday ? 1 : 0) +
                                 (_counters.cookedToday ? 1 : 0) +
                                 (_counters.soldCropToday ? 1 : 0) +
                                 (_counters.upgradedToday ? 1 : 0);
            SetProgress(AchievementIds.SpecialWorkaholic, activitiesDone);
        }

        private float ResolveHpRatio(float explicitRatio)
        {
            if (explicitRatio >= 0f) return explicitRatio;
            if (_lastPlayerMaxHealth <= 0) return 1f;
            return (float)_lastPlayerHealth / _lastPlayerMaxHealth;
        }

        private static int CountTrue(bool a, bool b, bool c)
        {
            return (a ? 1 : 0) + (b ? 1 : 0) + (c ? 1 : 0);
        }

        private static int CountSetBits(int mask, int maxBits)
        {
            int count = 0;
            for (int i = 0; i < maxBits; i++)
            {
                if ((mask & (1 << i)) != 0) count++;
            }
            return count;
        }
    }
}
