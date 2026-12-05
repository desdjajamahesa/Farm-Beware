using System;
using System.Collections.Generic;
using FarmBeware.Core.Runtime;

namespace FeaturesAchievements.Core
{
    public struct AchievementRuntimeState
    {
        public int CurrentProgress;
        public bool IsUnlocked;
        public bool RewardClaimed;
    }

    /// <summary>
    /// Pure-C# Zero-GC state machine tracking all 74 achievements, cumulative counters,
    /// idempotent unlock/reward gating, and save-payload round-trip serialization.
    /// </summary>
    public sealed partial class AchievementEngine
    {
        private readonly AchievementRuntimeState[] _states;
        private readonly HashSet<string> _unlockedCosmetics = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> _unreadIds = new HashSet<string>(StringComparer.Ordinal);
        private AchievementCountersSaveData _counters;
        private int _unlockedCount;

        // Transient per-night / per-wave / per-boss tracking (reset on Reset, NightStart, or ImportSavePayload)
        private int _lastPlayerHealth = 100;
        private int _lastPlayerMaxHealth = 100;
        private bool _tookDamageThisWave;
        private int _damageTakenThisWave;
        private bool _diedThisNight;
        private bool _diedInCurrentBossFight;
        private bool _lostOverHalfHpInWave;
        private int _bossStaggerCountCurrentFight;
        private int _distinctFoodTiersUsedTonightBitmask;

        public AchievementCountersSaveData Counters => _counters;
        public int TotalCount => AchievementDatabase.Count;
        public int UnlockedCount => _unlockedCount;
        public int UnreadCount => _unreadIds.Count;

        public int UnclaimedRewardCount
        {
            get
            {
                int count = 0;
                IReadOnlyList<AchievementDefinition> all = AchievementDatabase.All;
                for (int i = 0; i < _states.Length; i++)
                {
                    if (_states[i].IsUnlocked && !_states[i].RewardClaimed && HasClaimableReward(all[i]))
                    {
                        count++;
                    }
                }
                return count;
            }
        }

        public static bool HasClaimableReward(AchievementDefinition def)
        {
            return def != null && (def.RewardGold > 0 || !string.IsNullOrEmpty(def.RewardCosmeticId));
        }

        public event Action<AchievementDefinition> OnAchievementUnlocked;
        public event Action OnStateChanged;

        public AchievementEngine()
        {
            _states = new AchievementRuntimeState[AchievementDatabase.Count];
            _counters = new AchievementCountersSaveData();
        }

        public bool IsUnlocked(string achievementId)
        {
            return AchievementDatabase.TryGetIndex(achievementId, out int idx) && _states[idx].IsUnlocked;
        }

        public bool IsRewardClaimed(string achievementId)
        {
            return AchievementDatabase.TryGetIndex(achievementId, out int idx) && _states[idx].RewardClaimed;
        }

        public bool CanClaimReward(string achievementId)
        {
            return AchievementDatabase.TryGetIndex(achievementId, out int idx) &&
                   _states[idx].IsUnlocked &&
                   !_states[idx].RewardClaimed &&
                   HasClaimableReward(AchievementDatabase.All[idx]);
        }

        public bool MarkAllRead()
        {
            if (_unreadIds.Count == 0) return false;
            _unreadIds.Clear();
            OnStateChanged?.Invoke();
            return true;
        }

        public bool IsCosmeticUnlocked(string cosmeticId)
        {
            return !string.IsNullOrEmpty(cosmeticId) && _unlockedCosmetics.Contains(cosmeticId);
        }

        public bool UnlockCosmetic(string cosmeticId)
        {
            if (string.IsNullOrEmpty(cosmeticId)) return false;
            return _unlockedCosmetics.Add(cosmeticId);
        }

        public int GetProgress(string achievementId)
        {
            return AchievementDatabase.TryGetIndex(achievementId, out int idx) ? _states[idx].CurrentProgress : 0;
        }

        public AchievementRuntimeState GetStateAt(int index)
        {
            if (index < 0 || index >= _states.Length)
                return default;
            return _states[index];
        }

        /// <summary>
        /// Sets progress toward an achievement target (monotonic by default; resettable for streak achievements prior to unlock).
        /// </summary>
        public bool SetProgress(string achievementId, int progress, bool allowDecrease = false)
        {
            if (!AchievementDatabase.TryGetIndex(achievementId, out int idx))
                return false;

            AchievementDefinition def = AchievementDatabase.All[idx];
            int clamped = progress < 0 ? 0 : (progress > def.TargetProgress ? def.TargetProgress : progress);

            ref AchievementRuntimeState state = ref _states[idx];
            if (state.IsUnlocked)
            {
                if (state.CurrentProgress != def.TargetProgress)
                {
                    state.CurrentProgress = def.TargetProgress;
                }
                return false;
            }

            if (!allowDecrease && clamped <= state.CurrentProgress && clamped < def.TargetProgress)
                return false;

            bool changed = clamped != state.CurrentProgress;
            state.CurrentProgress = clamped;

            if (clamped >= def.TargetProgress)
            {
                state.IsUnlocked = true;
                if (!HasClaimableReward(def))
                {
                    state.RewardClaimed = true;
                }
                _unreadIds.Add(def.Id);
                _unlockedCount++;
                OnAchievementUnlocked?.Invoke(def);
                OnStateChanged?.Invoke();
                return true;
            }

            if (changed)
            {
                OnStateChanged?.Invoke();
            }

            return false;
        }

        public bool IncrementProgress(string achievementId, int delta = 1)
        {
            if (delta <= 0 || !AchievementDatabase.TryGetIndex(achievementId, out int idx))
                return false;

            int next = _states[idx].CurrentProgress + delta;
            return SetProgress(achievementId, next);
        }

        public bool Unlock(string achievementId)
        {
            if (!AchievementDatabase.TryGetIndex(achievementId, out int idx))
                return false;

            return SetProgress(achievementId, AchievementDatabase.All[idx].TargetProgress);
        }

        /// <summary>
        /// Atomically marks an unlocked achievement's reward as claimed so payouts can never duplicate.
        /// </summary>
        public bool TryMarkRewardClaimed(string achievementId, out int rewardGold, out string rewardCosmeticId)
        {
            rewardGold = 0;
            rewardCosmeticId = "";

            if (!AchievementDatabase.TryGetIndex(achievementId, out int idx))
                return false;

            ref AchievementRuntimeState state = ref _states[idx];
            AchievementDefinition def = AchievementDatabase.All[idx];
            if (!state.IsUnlocked || state.RewardClaimed || !HasClaimableReward(def))
                return false;

            state.RewardClaimed = true;
            _unreadIds.Remove(def.Id);
            rewardGold = def.RewardGold;
            rewardCosmeticId = def.RewardCosmeticId;
            return true;
        }

        public void Reset()
        {
            Array.Clear(_states, 0, _states.Length);
            _unlockedCosmetics.Clear();
            _unreadIds.Clear();
            _counters = new AchievementCountersSaveData();
            _unlockedCount = 0;
            _lastPlayerHealth = 100;
            _lastPlayerMaxHealth = 100;
            ResetTransientRuntimeState();
            OnStateChanged?.Invoke();
        }

        private void ResetTransientRuntimeState()
        {
            _tookDamageThisWave = false;
            _damageTakenThisWave = 0;
            _diedThisNight = false;
            _diedInCurrentBossFight = false;
            _lostOverHalfHpInWave = false;
            _bossStaggerCountCurrentFight = 0;
            _distinctFoodTiersUsedTonightBitmask = 0;
        }

        public AchievementSavePayload ExportSavePayload()
        {
            var payload = new AchievementSavePayload
            {
                schemaVersion = 1,
                entries = new List<AchievementSaveEntry>(_states.Length),
                counters = CloneCounters(_counters),
                unlockedCosmetics = new List<string>(_unlockedCosmetics),
                unreadAchievementIds = new List<string>(_unreadIds)
            };

            IReadOnlyList<AchievementDefinition> all = AchievementDatabase.All;
            for (int i = 0; i < _states.Length; i++)
            {
                ref AchievementRuntimeState state = ref _states[i];
                if (state.CurrentProgress == 0 && !state.IsUnlocked && !state.RewardClaimed)
                    continue;

                payload.entries.Add(new AchievementSaveEntry
                {
                    id = all[i].Id,
                    currentProgress = state.CurrentProgress,
                    isUnlocked = state.IsUnlocked,
                    rewardClaimed = state.RewardClaimed
                });
            }

            return payload;
        }

        public void ImportSavePayload(AchievementSavePayload payload)
        {
            Array.Clear(_states, 0, _states.Length);
            _unlockedCosmetics.Clear();
            _unreadIds.Clear();
            _unlockedCount = 0;
            ResetTransientRuntimeState();

            if (payload == null)
            {
                _counters = new AchievementCountersSaveData();
                OnStateChanged?.Invoke();
                return;
            }

            _counters = payload.counters != null ? CloneCounters(payload.counters) : new AchievementCountersSaveData();
            if (_counters.highestFarmlandPlotsUnlocked < 6)
            {
                _counters.highestFarmlandPlotsUnlocked = 6;
            }

            if (payload.unlockedCosmetics != null)
            {
                for (int i = 0; i < payload.unlockedCosmetics.Count; i++)
                {
                    if (!string.IsNullOrEmpty(payload.unlockedCosmetics[i]))
                    {
                        _unlockedCosmetics.Add(payload.unlockedCosmetics[i]);
                    }
                }
            }

            if (payload.entries != null)
            {
                for (int i = 0; i < payload.entries.Count; i++)
                {
                    AchievementSaveEntry entry = payload.entries[i];
                    if (entry == null || !AchievementDatabase.TryGetIndex(entry.id, out int idx))
                        continue;

                    AchievementDefinition def = AchievementDatabase.All[idx];
                    bool unlocked = entry.isUnlocked || entry.currentProgress >= def.TargetProgress;
                    int progress = unlocked
                        ? def.TargetProgress
                        : (entry.currentProgress < 0 ? 0 : entry.currentProgress);

                    if (!_states[idx].IsUnlocked && unlocked)
                    {
                        _unlockedCount++;
                    }

                    bool hasReward = HasClaimableReward(def);
                    bool claimed = unlocked && (entry.rewardClaimed || !hasReward);
                    _states[idx] = new AchievementRuntimeState
                    {
                        CurrentProgress = progress,
                        IsUnlocked = unlocked,
                        RewardClaimed = claimed
                    };

                    if (unlocked && claimed && !string.IsNullOrEmpty(def.RewardCosmeticId))
                    {
                        _unlockedCosmetics.Add(def.RewardCosmeticId);
                    }
                }
            }

            if (payload.unreadAchievementIds != null)
            {
                for (int i = 0; i < payload.unreadAchievementIds.Count; i++)
                {
                    string unreadId = payload.unreadAchievementIds[i];
                    if (AchievementDatabase.TryGetIndex(unreadId, out int idx) && _states[idx].IsUnlocked)
                    {
                        _unreadIds.Add(unreadId);
                    }
                }
            }

            OnStateChanged?.Invoke();
        }

        private static AchievementCountersSaveData CloneCounters(AchievementCountersSaveData src)
        {
            if (src == null) return new AchievementCountersSaveData();

            return new AchievementCountersSaveData
            {
                totalCropsHarvested = src.totalCropsHarvested,
                sweetPotatoHarvested = src.sweetPotatoHarvested,
                taroHarvested = src.taroHarvested,
                cornHarvested = src.cornHarvested,
                totalCropsSold = src.totalCropsSold,
                totalGoldEarnedFromFarming = src.totalGoldEarnedFromFarming,
                totalGoldSpentOnUpgrades = src.totalGoldSpentOnUpgrades,
                totalGoldEarned = src.totalGoldEarned,
                totalFoodsCooked = src.totalFoodsCooked,
                totalMonstersKilled = src.totalMonstersKilled,
                tuberMawKilled = src.tuberMawKilled,
                taroBruteKilled = src.taroBruteKilled,
                cornMusketeerKilled = src.cornMusketeerKilled,
                dodgesCount = src.dodgesCount,
                nightsSurvived = src.nightsSurvived,
                totalWavesCompleted = src.totalWavesCompleted,
                consecutiveNightsNoSkip = src.consecutiveNightsNoSkip,
                defeatedCyclops = src.defeatedCyclops,
                defeatedColossus = src.defeatedColossus,
                defeatedRanger = src.defeatedRanger,
                unlockedSweetPotatoSpec = src.unlockedSweetPotatoSpec,
                unlockedTaroSpec = src.unlockedTaroSpec,
                unlockedCornSpec = src.unlockedCornSpec,
                trackedDay = src.trackedDay,
                harvestedSweetPotatoToday = src.harvestedSweetPotatoToday,
                harvestedTaroToday = src.harvestedTaroToday,
                harvestedCornToday = src.harvestedCornToday,
                farmedToday = src.farmedToday,
                cookedToday = src.cookedToday,
                soldCropToday = src.soldCropToday,
                upgradedToday = src.upgradedToday,
                skippedDayWithBed = src.skippedDayWithBed,
                highestDayReached = src.highestDayReached,
                highestWeaponLevel = src.highestWeaponLevel,
                highestArmorLevel = src.highestArmorLevel,
                runDefeatedCyclops = src.runDefeatedCyclops,
                runDefeatedColossus = src.runDefeatedColossus,
                runDefeatedRanger = src.runDefeatedRanger,
                sweetPotatoMaxNodeLevel = src.sweetPotatoMaxNodeLevel,
                taroMaxNodeLevel = src.taroMaxNodeLevel,
                cornMaxNodeLevel = src.cornMaxNodeLevel,
                highestFarmlandPlotsUnlocked = src.highestFarmlandPlotsUnlocked < 6 ? 6 : src.highestFarmlandPlotsUnlocked,
                highestEquippedArmorPieceCount = src.highestEquippedArmorPieceCount
            };
        }
    }
}
