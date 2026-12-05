using System;
using System.Collections.Generic;

namespace FeaturesCombat.Wave
{
    /// <summary>
    /// Readonly struct encapsulating metadata for a wave completion milestone on the combat progress track.
    /// Zero-GC allocation.
    /// </summary>
    public readonly struct WaveMilestoneData
    {
        public readonly int WaveIndex;
        public readonly int EnemyQuota;
        public readonly int CumulativeThreshold;
        public readonly float NormalizedProgress;
        public readonly bool IsBossWave;
        public readonly string MilestoneTitle;

        public WaveMilestoneData(int waveIndex, int enemyQuota, int cumulativeThreshold, float normalizedProgress, bool isBossWave, string milestoneTitle)
        {
            WaveIndex = waveIndex;
            EnemyQuota = enemyQuota;
            CumulativeThreshold = cumulativeThreshold;
            NormalizedProgress = normalizedProgress;
            IsBossWave = isBossWave;
            MilestoneTitle = milestoneTitle;
        }
    }

    /// <summary>
    /// Readonly summary of the precomputed night wave progression and milestone layout.
    /// </summary>
    public readonly struct NightScheduleSummary
    {
        public readonly int Day;
        public readonly int TotalWaves;
        public readonly int TotalScheduledEnemies;
        public readonly WaveMilestoneData[] Milestones;

        public NightScheduleSummary(int day, int totalWaves, int totalScheduledEnemies, WaveMilestoneData[] milestones)
        {
            Day = day;
            TotalWaves = totalWaves;
            TotalScheduledEnemies = totalScheduledEnemies;
            Milestones = milestones ?? Array.Empty<WaveMilestoneData>();
        }
    }

    /// <summary>
    /// Pure C# POCO class governing wave progression rules, enemy scheduling across the 100-Day Greenhollow
    /// & Heartroot campaign (500 cumulative waves, 18 boss encounters), and win condition tracking.
    /// Operates without MonoBehaviour lifecycle or per-frame polling.
    /// </summary>
    public class WaveProgressionEngine
    {
        public const float NormalIntermissionSeconds = 15f;
        public const float BossIntermissionSeconds = 30f;
        public const int SkipIntermissionGoldBonus = 100;

        private int _currentDay = 1;
        private int _currentWaveIndex = 0;
        private int _totalWavesForDay = 1;
        private int _activeEnemiesRemaining = 0;
        private bool _isNightActive = false;
        private int _totalScheduledEnemies = 0;
        private int _totalDefeatedEnemies = 0;
        private NightScheduleSummary _currentNightSummary;
        private int _lastReachedMilestoneIndex = -1;

        public int CurrentDay => _currentDay;
        public int CurrentWaveIndex => _currentWaveIndex;
        public int TotalWavesForDay => _totalWavesForDay;
        public int ActiveEnemiesRemaining => _activeEnemiesRemaining;
        public bool IsNightActive => _isNightActive;
        public bool HasMoreWaves => _currentWaveIndex < _totalWavesForDay;
        public int TotalScheduledEnemies => _totalScheduledEnemies;
        public int TotalDefeatedEnemies => _totalDefeatedEnemies;
        public float NightProgress => _totalScheduledEnemies > 0 ? Math.Min(1f, (float)_totalDefeatedEnemies / _totalScheduledEnemies) : 0f;
        public NightScheduleSummary CurrentNightSummary => _currentNightSummary;

        public event Action<int, int> OnWaveStarted;             // (day, waveIndex)
        public event Action<int, int> OnWaveCompleted;           // (day, waveIndex)
        public event Action<int> OnAllWavesCleared;              // (day)
        public event Action<int> OnEnemiesRemainingChanged;      // (remainingCount)
        public event Action<NightScheduleSummary> OnNightInitialized;
        public event Action<float, int, int> OnNightProgressChanged; // (progress [0..1], defeated, total)
        public event Action<WaveMilestoneData> OnWaveMilestoneReached;

        public static bool IsBossType(EnemyType type)
        {
            return type == EnemyType.CyclopsTuberMaw || type == EnemyType.TaroColossus || type == EnemyType.TheRanger;
        }

        public static float GetIntermissionDelay(bool nextWaveIsBoss)
        {
            return nextWaveIsBoss ? BossIntermissionSeconds : NormalIntermissionSeconds;
        }

        public static bool IsBossNight(int day)
        {
            switch (day)
            {
                case 40:
                case 45:
                case 50:
                case 55:
                case 60:
                case 70:
                case 75:
                case 78:
                case 80:
                case 82:
                case 85:
                case 86:
                case 90:
                case 92:
                case 95:
                case 96:
                case 100:
                    return true;
                default:
                    return false;
            }
        }

        public static int GetBossCoreDropCount(int day, EnemyType bossType)
        {
            if (!IsBossType(bossType)) return 0;

            if ((day == 40 && bossType == EnemyType.CyclopsTuberMaw) ||
                ((day == 70 || day == 90) && bossType == EnemyType.TaroColossus) ||
                ((day == 96 || day == 100) && bossType == EnemyType.TheRanger))
            {
                return 2;
            }

            return 1;
        }

        public static int GetTotalWavesForDay(int day)
        {
            int safeDay = Math.Max(1, day);
            if (safeDay <= 4) return safeDay;
            if (safeDay <= 90) return 5;
            if (safeDay <= 100) return 6;
            return (safeDay % 10 == 0) ? 6 : 5;
        }

        public static int SumWavesUpToDay(int maxDay)
        {
            int total = 0;
            for (int d = 1; d <= maxDay; d++)
            {
                total += GetTotalWavesForDay(d);
            }
            return total;
        }

        public void StartNight(int day)
        {
            _currentDay = Math.Max(1, day);
            _totalWavesForDay = GetTotalWavesForDay(_currentDay);
            _currentWaveIndex = 0;
            _activeEnemiesRemaining = 0;
            _isNightActive = true;
            _totalDefeatedEnemies = 0;
            _lastReachedMilestoneIndex = -1;

            PrecomputeNightSchedule();

            OnNightInitialized?.Invoke(_currentNightSummary);
            OnNightProgressChanged?.Invoke(0f, 0, _totalScheduledEnemies);
        }

        /// <summary>
        /// Restores state of an active or partially progressed night brawl session (used by Save/Load system).
        /// </summary>
        public void RestoreNightState(int day, int waveIndex, int activeEnemies)
        {
            _currentDay = Math.Max(1, day);
            _totalWavesForDay = GetTotalWavesForDay(_currentDay);
            _currentWaveIndex = waveIndex;
            _activeEnemiesRemaining = activeEnemies;
            _isNightActive = true;
            _lastReachedMilestoneIndex = Math.Max(-1, waveIndex - 1);

            PrecomputeNightSchedule();

            int cumulative = 0;
            for (int w = 1; w < _currentWaveIndex; w++)
            {
                var schedule = GetEnemiesScheduleForDayAndWave(_currentDay, w);
                cumulative += schedule.Count;
            }
            _totalDefeatedEnemies = cumulative;

            OnNightInitialized?.Invoke(_currentNightSummary);
            if (_currentWaveIndex > 0)
            {
                OnWaveStarted?.Invoke(_currentDay, _currentWaveIndex);
            }
            OnEnemiesRemainingChanged?.Invoke(_activeEnemiesRemaining);
            OnNightProgressChanged?.Invoke(NightProgress, _totalDefeatedEnemies, _totalScheduledEnemies);
        }

        private void PrecomputeNightSchedule()
        {
            var milestones = new WaveMilestoneData[_totalWavesForDay];
            int cumulative = 0;

            // Pass 1: Compute total scheduled enemies
            for (int w = 1; w <= _totalWavesForDay; w++)
            {
                var schedule = GetEnemiesScheduleForDayAndWave(_currentDay, w);
                cumulative += schedule.Count;
            }

            _totalScheduledEnemies = cumulative;
            float invTotal = _totalScheduledEnemies > 0 ? (1.0f / _totalScheduledEnemies) : 1.0f;

            // Pass 2: Calculate strictly normalized anchor positions [0.0, 1.0] and metadata
            cumulative = 0;
            for (int w = 1; w <= _totalWavesForDay; w++)
            {
                var schedule = GetEnemiesScheduleForDayAndWave(_currentDay, w);
                cumulative += schedule.Count;

                bool isBoss = false;
                string bossName = null;
                for (int i = 0; i < schedule.Count; i++)
                {
                    if (IsBossType(schedule[i]))
                    {
                        isBoss = true;
                        bossName = schedule[i].ToString();
                    }
                }

                float normalizedPos = (w == _totalWavesForDay) ? 1.0f : (cumulative * invTotal);
                string title;
                if (isBoss)
                {
                    if (_currentDay == 100 && w == _totalWavesForDay)
                    {
                        title = "Final Climax: The Ranger";
                    }
                    else if (_currentDay == 85 && w == _totalWavesForDay)
                    {
                        title = "Dual Guardian: Cyclops & Colossus";
                    }
                    else
                    {
                        title = $"Boss Encounter: {bossName}";
                    }
                }
                else
                {
                    title = $"Wave {w}";
                }

                milestones[w - 1] = new WaveMilestoneData(w, schedule.Count, cumulative, normalizedPos, isBoss, title);
            }

            _currentNightSummary = new NightScheduleSummary(_currentDay, _totalWavesForDay, _totalScheduledEnemies, milestones);
        }

        public void EndNight()
        {
            _isNightActive = false;
            _activeEnemiesRemaining = 0;
            _totalDefeatedEnemies = 0;
            OnEnemiesRemainingChanged?.Invoke(0);
            OnNightProgressChanged?.Invoke(0f, 0, 0);
        }

        /// <summary>
        /// Advances to the next wave, populating and returning the list of enemies to spawn.
        /// </summary>
        public List<EnemyType> PrepareNextWave()
        {
            if (!_isNightActive) return new List<EnemyType>();

            _currentWaveIndex++;
            List<EnemyType> enemies = GetEnemiesScheduleForDayAndWave(_currentDay, _currentWaveIndex);

            // Enforce design rule: in boss waves, all non-boss monsters spawn first, and the boss(es) spawn strictly last as the climax
            enemies.Sort((a, b) =>
            {
                bool aIsBoss = IsBossType(a);
                bool bIsBoss = IsBossType(b);
                if (aIsBoss == bIsBoss) return 0;
                return aIsBoss ? 1 : -1;
            });

            _activeEnemiesRemaining = enemies.Count;

            OnWaveStarted?.Invoke(_currentDay, _currentWaveIndex);
            OnEnemiesRemainingChanged?.Invoke(_activeEnemiesRemaining);

            return enemies;
        }

        /// <summary>
        /// Registers dynamically summoned minions (e.g. from boss abilities).
        /// Note: Summoned minions are secondary combat adds and do not mutate the canonical scheduled wave quota.
        /// </summary>
        public void RegisterDynamicEnemy()
        {
            // Summoned minions do not advance or mutate the fixed wave milestone quota.
        }

        /// <summary>
        /// Records an enemy defeat. When count hits zero, automatically fires wave completion or victory events.
        /// </summary>
        public void RecordEnemyDefeated()
        {
            if (!_isNightActive || _activeEnemiesRemaining <= 0) return;

            _activeEnemiesRemaining--;
            _totalDefeatedEnemies = Math.Min(_totalDefeatedEnemies + 1, _totalScheduledEnemies);

            OnEnemiesRemainingChanged?.Invoke(_activeEnemiesRemaining);
            OnNightProgressChanged?.Invoke(NightProgress, _totalDefeatedEnemies, _totalScheduledEnemies);

            // Check milestone flags
            if (_currentNightSummary.Milestones != null)
            {
                for (int i = _lastReachedMilestoneIndex + 1; i < _currentNightSummary.Milestones.Length; i++)
                {
                    if (_totalDefeatedEnemies >= _currentNightSummary.Milestones[i].CumulativeThreshold)
                    {
                        _lastReachedMilestoneIndex = i;
                        OnWaveMilestoneReached?.Invoke(_currentNightSummary.Milestones[i]);
                    }
                }
            }

            if (_activeEnemiesRemaining == 0)
            {
                OnWaveCompleted?.Invoke(_currentDay, _currentWaveIndex);

                if (!HasMoreWaves)
                {
                    _isNightActive = false;
                    _totalDefeatedEnemies = _totalScheduledEnemies;
                    OnNightProgressChanged?.Invoke(1.0f, _totalScheduledEnemies, _totalScheduledEnemies);
                    OnAllWavesCleared?.Invoke(_currentDay);
                }
            }
        }

        /// <summary>
        /// Returns the predetermined enemy composition for a given day and wave (100-Day Greenhollow & Heartroot V0.4).
        /// </summary>
        public static List<EnemyType> GetEnemiesScheduleForDayAndWave(int day, int wave)
        {
            return GetHundredDayGreenhollowSchedule(day, wave);
        }

        private static List<EnemyType> GetHundredDayGreenhollowSchedule(int day, int wave)
        {
            int safeDay = Math.Max(1, day);
            int totalWaves = GetTotalWavesForDay(safeDay);
            int safeWave = Math.Clamp(wave, 1, totalWaves);
            var list = new List<EnemyType>(10);

            // 18 Boss Encounters across 17 Boss Nights (Day 85 spawns Dual Guardian: Cyclops + Colossus)
            if (safeWave == totalWaves && IsBossNight(safeDay))
            {
                if (safeDay == 40 || safeDay == 45 || safeDay == 50 || safeDay == 55 || safeDay == 60)
                {
                    list.Add(EnemyType.TuberMaw);
                    list.Add(EnemyType.TuberMaw);
                    list.Add(EnemyType.TaroBrute);
                    list.Add(EnemyType.TaroBrute);
                    list.Add(EnemyType.CyclopsTuberMaw);
                    return list;
                }

                if (safeDay == 70 || safeDay == 75 || safeDay == 80 || safeDay == 90 || safeDay == 95)
                {
                    list.Add(EnemyType.TuberMaw);
                    list.Add(EnemyType.TuberMaw);
                    list.Add(EnemyType.TaroBrute);
                    list.Add(EnemyType.TaroBrute);
                    list.Add(EnemyType.CornMusketeer);
                    list.Add(EnemyType.CornMusketeer);
                    list.Add(EnemyType.TaroColossus);
                    return list;
                }

                if (safeDay == 85)
                {
                    list.Add(EnemyType.TuberMaw);
                    list.Add(EnemyType.TaroBrute);
                    list.Add(EnemyType.CornMusketeer);
                    list.Add(EnemyType.CyclopsTuberMaw);
                    list.Add(EnemyType.TaroColossus);
                    return list;
                }

                if (safeDay == 78 || safeDay == 82 || safeDay == 86 || safeDay == 92 || safeDay == 96 || safeDay == 100)
                {
                    list.Add(EnemyType.TuberMaw);
                    list.Add(EnemyType.TaroBrute);
                    list.Add(EnemyType.TaroBrute);
                    list.Add(EnemyType.CornMusketeer);
                    list.Add(EnemyType.CornMusketeer);
                    list.Add(EnemyType.TheRanger);
                    return list;
                }
            }

            // Story Arc Roster Progression:
            // Days 1-10: The Return (Sweet Potato TuberMaw only)
            // Days 11-20: The Corrupted Soil (TuberMaw + TaroBrute)
            // Days 21+: The Three Seeds onward (TuberMaw + TaroBrute + CornMusketeer)
            int arcTier = (safeDay - 1) / 10; // 0..9 across Days 1..100
            int baseCount = 3 + safeWave + (arcTier / 3);
            if (safeDay == 1) baseCount = 4;
            int enemyCount = Math.Clamp(baseCount, 4, 8);

            for (int i = 0; i < enemyCount; i++)
            {
                if (safeDay <= 10)
                {
                    list.Add(EnemyType.TuberMaw);
                }
                else if (safeDay <= 20)
                {
                    bool useTaro = ((i + safeWave + safeDay) % 3) == 1;
                    list.Add(useTaro ? EnemyType.TaroBrute : EnemyType.TuberMaw);
                }
                else
                {
                    int mod = (i + safeWave * 2 + safeDay) % 4;
                    if (mod == 0) list.Add(EnemyType.TuberMaw);
                    else if (mod == 1) list.Add(EnemyType.TaroBrute);
                    else if (mod == 2) list.Add(EnemyType.CornMusketeer);
                    else list.Add(safeDay >= 61 ? EnemyType.TaroBrute : EnemyType.TuberMaw);
                }
            }

            return list;
        }
    }
}
