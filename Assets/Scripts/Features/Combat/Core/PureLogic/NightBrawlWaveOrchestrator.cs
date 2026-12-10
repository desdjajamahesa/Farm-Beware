using System;
using System.Collections.Generic;
using FeaturesCombat.Wave;
using UnityEngine;

namespace FeaturesCombat.Core.PureLogic
{
    /// <summary>
    /// Pure C# Zero-GC orchestrator for Night Brawl wave progression, spawn pacing,
    /// active enemy caps, elite surge quotas, intermission state, and deterministic reset/restore.
    /// </summary>
    public sealed class NightBrawlWaveOrchestrator
    {
        public const int MaxElitesPerNight = 2;

        public WaveProgressionEngine WaveEngine { get; } = new WaveProgressionEngine();

        private readonly List<EnemyType> _pendingSpawns = new List<EnemyType>(12);
        private int _pendingHeadIndex;
        private float _spawnTimer;

        public int CurrentDay { get; private set; } = 1;
        public int CurrentWave { get; private set; }
        public int TotalWaves { get; private set; } = 1;
        public bool IsWaveInProgress { get; private set; }
        public bool IsSpawningWave { get; private set; }
        public bool IsIntermissionActive { get; private set; }
        public float IntermissionElapsedTime { get; private set; }
        public bool IntermissionSkipAwarded { get; private set; }
        public int ElitesSpawnedTonight { get; private set; }
        public int ActiveEnemyCount { get; private set; }
        public int MaxActiveEnemiesCap { get; set; }
        public bool IsOverdriveNightActive { get; set; }
        public bool HasNight1CutscenePlayed { get; set; }

        public IReadOnlyList<EnemyType> PendingSpawns => _pendingSpawns;
        public int PendingSpawnCount => Math.Max(0, _pendingSpawns.Count - _pendingHeadIndex);

        public void SyncConfiguration(int day, int wave, int totalWaves)
        {
            CurrentDay = day;
            CurrentWave = wave;
            TotalWaves = Math.Max(1, totalWaves);
        }

        public bool TryStartNight(int day)
        {
            if (IsWaveInProgress || day <= 0)
            {
                return false;
            }

            CurrentDay = day;
            IsWaveInProgress = true;
            ElitesSpawnedTonight = 0;
            ActiveEnemyCount = 0;
            _pendingSpawns.Clear();
            _pendingHeadIndex = 0;
            _spawnTimer = 0f;
            WaveEngine.StartNight(day);
            TotalWaves = WaveEngine.TotalWavesForDay;
            CurrentWave = 0;
            return true;
        }

        public int BeginNextWave()
        {
            _pendingSpawns.Clear();
            _pendingHeadIndex = 0;
            _spawnTimer = 0f;
            ActiveEnemyCount = 0;

            List<EnemyType> scheduled = WaveEngine.PrepareNextWave();
            CurrentWave = WaveEngine.CurrentWaveIndex;
            if (scheduled != null && scheduled.Count > 0)
            {
                for (int i = 0; i < scheduled.Count; i++)
                {
                    _pendingSpawns.Add(scheduled[i]);
                }
                IsSpawningWave = true;
            }
            else
            {
                IsSpawningWave = false;
            }

            return _pendingSpawns.Count;
        }

        public void LoadPendingSpawns(IReadOnlyList<EnemyType> spawns)
        {
            _pendingSpawns.Clear();
            _pendingHeadIndex = 0;
            _spawnTimer = 0f;
            if (spawns != null && spawns.Count > 0)
            {
                for (int i = 0; i < spawns.Count; i++)
                {
                    _pendingSpawns.Add(spawns[i]);
                }
                IsSpawningWave = true;
            }
            else
            {
                IsSpawningWave = false;
            }
        }

        /// <summary>
        /// Zero-GC deterministic spawn ticker honoring MaxActiveEnemiesCap when > 0.
        /// </summary>
        public bool TickSpawnPacing(float deltaTime, float spawnInterval, out EnemyType spawnedType)
        {
            spawnedType = default;
            if (!IsWaveInProgress || !IsSpawningWave || PendingSpawnCount <= 0)
            {
                IsSpawningWave = false;
                return false;
            }

            if (MaxActiveEnemiesCap > 0 && ActiveEnemyCount >= MaxActiveEnemiesCap)
            {
                return false;
            }

            _spawnTimer -= deltaTime;
            if (_spawnTimer > 0f)
            {
                return false;
            }

            spawnedType = _pendingSpawns[_pendingHeadIndex++];
            _spawnTimer = MathF.Max(0.1f, spawnInterval);
            if (PendingSpawnCount == 0)
            {
                IsSpawningWave = false;
            }

            return true;
        }

        public bool ConsumePendingEnemy(EnemyType type)
        {
            for (int i = _pendingHeadIndex; i < _pendingSpawns.Count; i++)
            {
                if (_pendingSpawns[i] == type)
                {
                    _pendingSpawns.RemoveAt(i);
                    return true;
                }
            }
            return false;
        }

        public void ClearPendingSpawns()
        {
            _pendingSpawns.Clear();
            _pendingHeadIndex = 0;
            _spawnTimer = 0f;
            IsSpawningWave = false;
        }

        public void RecordEnemySpawned(bool isSummonedMinion)
        {
            ActiveEnemyCount++;
        }

        public void RecordEnemyDefeated(bool isSummonedMinion)
        {
            if (ActiveEnemyCount > 0)
            {
                ActiveEnemyCount--;
            }

            if (!isSummonedMinion)
            {
                WaveEngine.RecordEnemyDefeated();
                if (!WaveEngine.HasMoreWaves && WaveEngine.ActiveEnemiesRemaining == 0 && !WaveEngine.IsNightActive)
                {
                    IsWaveInProgress = false;
                    IsSpawningWave = false;
                }
            }
        }

        public bool TryConsumeEliteSurgeQuota(int day, bool isBoss)
        {
            if (isBoss || !EnemyDayScalingEvaluator.IsEliteSurgeDay(day) || ElitesSpawnedTonight >= MaxElitesPerNight)
            {
                return false;
            }

            ElitesSpawnedTonight++;
            return true;
        }

        public static float EvaluateNextWaveIntermissionDelay(int day, int nextWave)
        {
            bool nextIsBoss = false;
            List<EnemyType> nextSchedule = WaveProgressionEngine.GetEnemiesScheduleForDayAndWave(day, nextWave);
            if (nextSchedule != null)
            {
                for (int i = 0; i < nextSchedule.Count; i++)
                {
                    if (WaveProgressionEngine.IsBossType(nextSchedule[i]))
                    {
                        nextIsBoss = true;
                        break;
                    }
                }
            }

            return WaveProgressionEngine.GetIntermissionDelay(nextIsBoss);
        }

        public void BeginIntermission()
        {
            IsIntermissionActive = true;
            IntermissionElapsedTime = 0f;
            IntermissionSkipAwarded = false;
        }

        public void SetIntermissionForTest(bool active, float elapsedSeconds, bool resetAwardFlag = true)
        {
            IsIntermissionActive = active;
            IntermissionElapsedTime = MathF.Max(0f, elapsedSeconds);
            if (resetAwardFlag) IntermissionSkipAwarded = false;
        }

        public void TickIntermission(float deltaTime)
        {
            if (!IsIntermissionActive || deltaTime <= 0f) return;
            IntermissionElapsedTime += deltaTime;
        }

        public void EndIntermission()
        {
            IsIntermissionActive = false;
            IntermissionElapsedTime = 0f;
        }

        public bool CanAcceptIntermissionSkip(bool isWaitingCutscene, bool hasIntermissionRoutine, float graceDelay)
        {
            bool inIntermission = !isWaitingCutscene && !IsSpawningWave && (hasIntermissionRoutine || IsIntermissionActive);
            return inIntermission && IntermissionElapsedTime >= graceDelay;
        }

        public bool TryConsumeIntermissionSkip(bool isWaitingCutscene, bool hasIntermissionRoutine, float graceDelay)
        {
            if (IntermissionSkipAwarded || !CanAcceptIntermissionSkip(isWaitingCutscene, hasIntermissionRoutine, graceDelay))
            {
                return false;
            }

            IntermissionSkipAwarded = true;
            return true;
        }

        public void RestoreState(int day, int wave, int totalWaves, int remainingEnemiesCount, bool markWaveActive)
        {
            CurrentDay = day;
            TotalWaves = totalWaves > 0 ? totalWaves : WaveProgressionEngine.GetTotalWavesForDay(day);
            CurrentWave = wave;
            IsWaveInProgress = markWaveActive;
            ActiveEnemyCount = Math.Max(0, remainingEnemiesCount);
            if (markWaveActive)
            {
                WaveEngine.RestoreNightState(day, Math.Max(1, wave), Math.Max(0, remainingEnemiesCount));
            }
            else
            {
                WaveEngine.EndNight();
            }
        }

        public void CompleteAllWavesForNight()
        {
            ClearPendingSpawns();
            EndIntermission();
            IntermissionSkipAwarded = false;
            IsWaveInProgress = false;
        }

        public void ResetForDawnOrAbort()
        {
            ClearPendingSpawns();
            EndIntermission();
            IntermissionSkipAwarded = false;
            IsWaveInProgress = false;
            IsOverdriveNightActive = false;
            ElitesSpawnedTonight = 0;
            ActiveEnemyCount = 0;
            WaveEngine.EndNight();
        }

        public void ResetForLoadOrNewGame()
        {
            ResetForDawnOrAbort();
            CurrentDay = 1;
            CurrentWave = 0;
            TotalWaves = WaveProgressionEngine.GetTotalWavesForDay(1);
            HasNight1CutscenePlayed = false;
        }

        public static void ValidateSpawnIntervalBounds(ref float waveIntermissionDelay, ref float spawnIntervalMin, ref float spawnIntervalMax)
        {
            if (waveIntermissionDelay < WaveProgressionEngine.NormalIntermissionSeconds)
            {
                waveIntermissionDelay = WaveProgressionEngine.NormalIntermissionSeconds;
            }
            if (spawnIntervalMin > 4.0f || spawnIntervalMin < 1.0f)
            {
                spawnIntervalMin = 2.0f;
            }
            if (spawnIntervalMax > 5.0f || spawnIntervalMax < 1.0f)
            {
                spawnIntervalMax = 3.5f;
            }
            if (spawnIntervalMin > spawnIntervalMax)
            {
                spawnIntervalMin = spawnIntervalMax;
            }
        }

        public static Vector3 ComputeNearestOutdoorPosition(Vector3 pos, float margin = 1.5f)
        {
            float minX = 9.5f - margin;
            float maxX = 31.5f + margin;
            float minZ = 4.5f - margin;
            float maxZ = 26.5f + margin;

            float distNorth = MathF.Abs(maxZ - pos.z);
            float distSouth = MathF.Abs(pos.z - minZ);
            float distWest = MathF.Abs(pos.x - minX);
            float distEast = MathF.Abs(maxX - pos.x);
            float minDist = MathF.Min(distNorth, MathF.Min(distSouth, MathF.Min(distWest, distEast)));

            Vector3 outdoor = pos;
            if (MathF.Abs(minDist - distNorth) < 0.0001f) outdoor.z = maxZ;
            else if (MathF.Abs(minDist - distSouth) < 0.0001f) outdoor.z = minZ;
            else if (MathF.Abs(minDist - distWest) < 0.0001f) outdoor.x = minX;
            else outdoor.x = maxX;

            outdoor.y = MathF.Max(0.1f, pos.y);
            return outdoor;
        }

        public static bool IsInsideCompoundBounds(Vector3 pos)
        {
            return pos.x >= 0.0f && pos.x <= 42.0f && pos.z >= -17.0f && pos.z <= 48.0f;
        }
    }
}
