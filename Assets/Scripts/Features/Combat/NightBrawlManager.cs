using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using FarmBeware.Core.Runtime;
using FeaturesTime.UI;

namespace FeaturesCombat
{
    /// <summary>
    /// Manager pengontrol gelombang pertempuran malam hari (Night Brawl) untuk kampanye 100-Day Greenhollow & Heartroot (V0.4).
    /// </summary>
    public class NightBrawlManager : MonoBehaviour
    {
        public enum NightEncounterPhase
        {
            DaytimeDormant,
            WaitingForCutscene,
            SpawningWave,
            WaveCombatActive,
            InterWaveRest,
            EncounterCleared
        }

        private static NightBrawlManager _instance;
        public static NightBrawlManager Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = FindFirstObjectByType<NightBrawlManager>(FindObjectsInactive.Include);
                }
                return _instance;
            }
            set => _instance = value;
        }

        public FeaturesCombat.Core.PureLogic.AttackTokenDispatcher TokenDispatcher { get; private set; } =
            new FeaturesCombat.Core.PureLogic.AttackTokenDispatcher() { MinCommitStaggerSec = 0.28f };

        [Header("Arena Center & Spawn Bounds")]
        [SerializeField] private Vector3 arenaCenter = new Vector3(21f, 0.5f, 36f);

        [Header("Front Gate Spawn Points")]
        [Tooltip("Spawn points located at the front entrance gate area.")]
        [SerializeField] private Vector3[] frontGateSpawnPoints = new Vector3[3]
        {
            new Vector3(37.4f, 0.08f, 64.2f), // Point 1: Left
            new Vector3(21.9f, 0.08f, 64.6f), // Point 2: Center
            new Vector3(14.5f, 0.08f, 64.5f)  // Point 3: Right (clear of Roadside_Tree_01_Pine)
        };

        [Tooltip("Optional transform anchors in the scene. If assigned or found under MonsterSpawnPoints, their positions will override frontGateSpawnPoints.")]
        [SerializeField] private Transform[] frontGateSpawnTransforms;

        [Tooltip("Horizontal scatter radius around each spawn point to prevent overlapping spawns.")]
        [SerializeField] private float spawnScatterRadius = 1.0f;

        public IReadOnlyList<Vector3> FrontGateSpawnPoints => frontGateSpawnPoints;
        public Transform[] FrontGateSpawnTransforms => frontGateSpawnTransforms;
        public float SpawnScatterRadius => spawnScatterRadius;

        private Transform _cachedMonsterSpawnPointsRoot;

        /// <summary>
        /// Collects all active spawn points from MonsterSpawnPoints (and its children) or frontGateSpawnTransforms.
        /// Respects 100% of scene-configured spawn positions.
        /// </summary>
        public List<Vector3> GetAllActiveSpawnPoints()
        {
            var points = new List<Vector3>();

            // 1. Resolve and cache MonsterSpawnPoints root transform in the scene hierarchy
            if (_cachedMonsterSpawnPointsRoot == null)
            {
                var mspObj = GameObject.Find("MonsterSpawnPoints");
                if (mspObj != null)
                {
                    _cachedMonsterSpawnPointsRoot = mspObj.transform;
                }
            }

            if (_cachedMonsterSpawnPointsRoot != null && _cachedMonsterSpawnPointsRoot.gameObject.activeInHierarchy)
            {
                if (_cachedMonsterSpawnPointsRoot.childCount > 0)
                {
                    for (int i = 0; i < _cachedMonsterSpawnPointsRoot.childCount; i++)
                    {
                        var child = _cachedMonsterSpawnPointsRoot.GetChild(i);
                        if (child != null && child.gameObject.activeInHierarchy)
                        {
                            points.Add(child.position);
                        }
                    }
                }
                else
                {
                    points.Add(_cachedMonsterSpawnPointsRoot.position);
                }
            }

            // 2. Fallback to Inspector-assigned frontGateSpawnTransforms if none were found
            if (points.Count == 0 && frontGateSpawnTransforms != null && frontGateSpawnTransforms.Length > 0)
            {
                for (int i = 0; i < frontGateSpawnTransforms.Length; i++)
                {
                    if (frontGateSpawnTransforms[i] != null)
                    {
                        points.Add(frontGateSpawnTransforms[i].position);
                    }
                }
            }

            // 3. Fallback default jika masih kosong
            if (points.Count == 0)
            {
                if (frontGateSpawnPoints != null && frontGateSpawnPoints.Length > 0)
                {
                    points.AddRange(frontGateSpawnPoints);
                }
                else
                {
                    points.Add(new Vector3(37.4f, 0.08f, 64.2f));
                    points.Add(new Vector3(21.9f, 0.08f, 64.6f));
                    points.Add(new Vector3(14.5f, 0.08f, 64.5f));
                }
            }

            return points;
        }

        public Vector3 GetSpawnPoint(int index)
        {
            var points = GetAllActiveSpawnPoints();
            if (points != null && points.Count > 0)
            {
                int safeIndex = Mathf.Clamp(index, 0, points.Count - 1);
                return points[safeIndex];
            }
            return new Vector3(21.9f, 0.08f, 64.6f);
        }

        [Header("Wave Progress")]
        [SerializeField] private int currentDay = 1;
        [SerializeField] private int currentWave = 0;
        [SerializeField] private int totalWaves = 1;
        [SerializeField] private float waveIntermissionDelay = 15f;

        [Header("Staggered Spawning Settings")]
        [Tooltip("Minimum interval in seconds between consecutive monster arrivals in a wave (6 to 10s range).")]
        [SerializeField] private float spawnIntervalMin = 2.0f;

        [Tooltip("Maximum interval in seconds between consecutive monster arrivals in a wave (6 to 10s range).")]
        [SerializeField] private float spawnIntervalMax = 3.5f;

        public float SpawnIntervalMin => spawnIntervalMin;
        public float SpawnIntervalMax => spawnIntervalMax;
        public float WaveIntermissionDelay => waveIntermissionDelay;

        private readonly List<EnemyBase> activeEnemies = new List<EnemyBase>();
        private readonly List<EnemyType> _pendingWaveSpawns = new List<EnemyType>();
        private readonly Wave.WaveProgressionEngine waveEngine = new Wave.WaveProgressionEngine();
        private bool isWaveInProgress = false;
        private bool isSpawningWave = false;
        private bool _hasNight1CutscenePlayed = false;
        private Coroutine intermissionCoroutine;
        private Coroutine spawnCoroutine;
        private Coroutine _night1CutsceneWaitingRoutine;

        public bool HasNight1CutscenePlayed => _hasNight1CutscenePlayed;
        public bool IsOverdriveNightActive { get; private set; }

        public NightEncounterPhase CurrentEncounterPhase
        {
            get
            {
                if (_night1CutsceneWaitingRoutine != null) return NightEncounterPhase.WaitingForCutscene;
                if (isSpawningWave) return NightEncounterPhase.SpawningWave;
                if (intermissionCoroutine != null || _isIntermissionActive) return NightEncounterPhase.InterWaveRest;
                if (isWaveInProgress || activeEnemies.Count > 0) return NightEncounterPhase.WaveCombatActive;
                if (currentWave >= totalWaves && totalWaves > 0 && currentWave > 0) return NightEncounterPhase.EncounterCleared;
                return NightEncounterPhase.DaytimeDormant;
            }
        }

        public void SetOverdriveNightActive(bool active)
        {
            IsOverdriveNightActive = active;
        }

        /// <summary>
        /// Attempts to arm Bio-Catalyst Night Overdrive by consuming 2 monster materials.
        /// Enables 50% nocturnal crop growth, automatic Clean Harvest purification, +25% gold, and +30% material drops.
        /// </summary>
        public bool TryActivateNightOverdrive(InventoryComponent playerInv = null)
        {
            if (playerInv == null)
            {
                var player = GameObject.FindWithTag("Player") ?? GameObject.Find("Player");
                if (player != null) playerInv = player.GetComponent<InventoryComponent>();
            }

            int availableCatalysts = 0;
            if (playerInv != null && playerInv.slots != null)
            {
                for (int i = 0; i < playerInv.slots.Count; i++)
                {
                    var slot = playerInv.slots[i];
                    if (slot != null && !slot.IsEmpty && slot.item != null)
                    {
                        if (slot.item.category == ItemCategory.Material ||
                            (slot.item.itemId != null && slot.item.itemId.StartsWith("mat_", System.StringComparison.OrdinalIgnoreCase)))
                        {
                            availableCatalysts += slot.quantity;
                        }
                    }
                }
            }

            if (!Core.PureLogic.NightOverdriveEvaluator.CanActivateOverdrive(IsOverdriveNightActive, availableCatalysts))
            {
                return false;
            }

            int remainingToConsume = Core.PureLogic.NightOverdriveEvaluator.RequiredCatalystMaterialCount;
            if (playerInv != null && playerInv.slots != null)
            {
                for (int i = 0; i < playerInv.slots.Count && remainingToConsume > 0; i++)
                {
                    var slot = playerInv.slots[i];
                    if (slot != null && !slot.IsEmpty && slot.item != null)
                    {
                        if (slot.item.category == ItemCategory.Material ||
                            (slot.item.itemId != null && slot.item.itemId.StartsWith("mat_", System.StringComparison.OrdinalIgnoreCase)))
                        {
                            int take = Mathf.Min(slot.quantity, remainingToConsume);
                            slot.quantity -= take;
                            if (slot.quantity <= 0) { slot.item = null; slot.quantity = 0; }
                            remainingToConsume -= take;
                        }
                    }
                }
                playerInv.OnInventoryChanged?.Invoke();
            }

            IsOverdriveNightActive = true;

            if (FloatingCombatTextManager.Instance != null)
            {
                var player = GameObject.FindWithTag("Player");
                Vector3 notifPos = player != null ? player.transform.position + Vector3.up * 2f : arenaCenter;
                FloatingCombatTextManager.Instance.SpawnText(
                    notifPos,
                    "BIO-CATALYST OVERDRIVE ARMED! (+50% Night Growth & Clean Harvest)",
                    new Color(1f, 0.45f, 0.15f));
            }

            return true;
        }

        public void ResetNight1CutsceneState()
        {
            _hasNight1CutscenePlayed = false;
        }

        /// <summary>
        /// Configures the staggered spawn interval bounds with strict [6f, 10f] design envelope enforcement.
        /// </summary>
        public void SetSpawnIntervals(float min, float max)
        {
            spawnIntervalMin = Mathf.Clamp(min, 1.0f, 5.0f);
            spawnIntervalMax = Mathf.Clamp(max, spawnIntervalMin, 5.0f);
        }

        private float _intermissionElapsedTime = 0f;
        private bool _isIntermissionActive = false;
        private bool _intermissionSkipAwarded = false;
        private int _elitesSpawnedTonight = 0;
        public const float IntermissionSkipGraceDelay = 0.6f;

        public bool CanAcceptIntermissionSkipInput()
        {
            return CurrentEncounterPhase == NightEncounterPhase.InterWaveRest &&
                   _intermissionElapsedTime >= IntermissionSkipGraceDelay;
        }

        public bool TryConsumeIntermissionSkipBonus(FarmBeware.Core.Runtime.IWalletService wallet = null)
        {
            if (_intermissionSkipAwarded || !CanAcceptIntermissionSkipInput()) return false;
            _intermissionSkipAwarded = true;
            wallet ??= FarmBeware.Core.Runtime.ServiceLocator.Resolve<FarmBeware.Core.Runtime.IWalletService>();
            wallet?.AddGold(Wave.WaveProgressionEngine.SkipIntermissionGoldBonus);
            return true;
        }

        public void SetIntermissionStateForTest(bool active, float elapsedSeconds, bool resetAwardFlag = true)
        {
            _isIntermissionActive = active;
            _intermissionElapsedTime = Mathf.Max(0f, elapsedSeconds);
            if (resetAwardFlag) _intermissionSkipAwarded = false;
        }

        private void ValidateSpawnIntervals()
        {
            if (waveIntermissionDelay < Wave.WaveProgressionEngine.NormalIntermissionSeconds)
            {
                waveIntermissionDelay = Wave.WaveProgressionEngine.NormalIntermissionSeconds;
            }
            // Auto-migrate legacy 15s-20s serialized scene values to the 6-10s specification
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

        public event System.Action<EnemyBase> OnEnemySpawned;
        public event System.Action<EnemyBase> OnEnemyDied;
        public IReadOnlyList<EnemyBase> ActiveEnemies => activeEnemies;
        public IReadOnlyList<EnemyType> PendingWaveSpawns => _pendingWaveSpawns;
        public int ActiveEnemiesCount => activeEnemies.Count;
        public bool IsNightBrawlActive => isWaveInProgress;
        public bool IsSpawningWave => isSpawningWave;
        public Wave.WaveProgressionEngine WaveEngine => waveEngine;
        public int CurrentWave => currentWave;
        public int TotalWaves => totalWaves;

        private void StopSpawnCoroutine()
        {
            if (spawnCoroutine != null)
            {
                StopCoroutine(spawnCoroutine);
                spawnCoroutine = null;
            }
            isSpawningWave = false;
            _pendingWaveSpawns.Clear();
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                if (Application.isPlaying) Destroy(gameObject);
                else DestroyImmediate(gameObject);
                return;
            }
            _instance = this;
            ValidateSpawnIntervals();
        }

        private void OnValidate()
        {
            ValidateSpawnIntervals();
        }

        private void OnEnable()
        {
            if (TimeManager.Instance != null)
            {
                TimeManager.Instance.OnPhaseChanged += HandlePhaseChanged;
                TimeManager.Instance.OnDayChanged += HandleDayChanged;
            }
            EnemyBase.OnAnyEnemyDied += HandleEnemyDied;

            waveEngine.OnWaveStarted += HandleWaveStarted;
            waveEngine.OnWaveCompleted += HandleWaveCompleted;
            waveEngine.OnAllWavesCleared += HandleAllWavesCleared;
            waveEngine.OnEnemiesRemainingChanged += HandleEnemiesRemainingChanged;
        }

        private void OnDisable()
        {
            if (TimeManager.Instance != null)
            {
                TimeManager.Instance.OnPhaseChanged -= HandlePhaseChanged;
                TimeManager.Instance.OnDayChanged -= HandleDayChanged;
            }
            EnemyBase.OnAnyEnemyDied -= HandleEnemyDied;

            waveEngine.OnWaveStarted -= HandleWaveStarted;
            waveEngine.OnWaveCompleted -= HandleWaveCompleted;
            waveEngine.OnAllWavesCleared -= HandleAllWavesCleared;
            waveEngine.OnEnemiesRemainingChanged -= HandleEnemiesRemainingChanged;

            StopSpawnCoroutine();

            if (_night1CutsceneWaitingRoutine != null)
            {
                StopCoroutine(_night1CutsceneWaitingRoutine);
                _night1CutsceneWaitingRoutine = null;
            }

            if (intermissionCoroutine != null)
            {
                StopCoroutine(intermissionCoroutine);
                intermissionCoroutine = null;
            }
            _isIntermissionActive = false;
            _intermissionSkipAwarded = false;
        }

        private void Start()
        {
            EnsureHealthBarManagers();

            if (TimeManager.Instance != null)
            {
                currentDay = TimeManager.Instance.currentDay;
                if (TimeManager.Instance.currentPhase == TimeManager.DayPhase.Night)
                {
                    StartNightBrawl();
                }
            }
        }

        private void HandleDayChanged(int day)
        {
            currentDay = day;
        }

        private void HandlePhaseChanged(TimeManager.DayPhase phase)
        {
            if (phase == TimeManager.DayPhase.Night)
            {
                StartNightBrawl();
            }
            else
            {
                EndNightBrawl(cleanupRemaining: true);
            }
        }

        private bool ShouldPlayNight1Cutscene()
        {
            if (currentDay != 1 || _hasNight1CutscenePlayed) return false;

            if (FarmBeware.Core.Runtime.ServiceLocator.TryResolve<FarmBeware.Core.Runtime.INarrativeFactBoard>(out var facts) && facts != null)
            {
                if (facts.GetFact(FarmBeware.Core.Runtime.NarrativeFactKey.Night1CutsceneCompleted) > 0)
                {
                    _hasNight1CutscenePlayed = true;
                    return false;
                }
            }
            return true;
        }

        public void StartNightBrawl()
        {
            if (isWaveInProgress) return;

            if (FarmBeware.Core.Runtime.ServiceLocator.TryResolve<FarmBeware.Core.Runtime.ITimeService>(out var timeService) && timeService != null)
            {
                currentDay = timeService.CurrentDay;
            }
            else if (TimeManager.Instance != null)
            {
                currentDay = TimeManager.Instance.currentDay;
            }

            if (currentDay <= 0)
            {
                Debug.Log("[NightBrawlManager] Day 0 is arrival day. Night Brawl is suspended until Day 1.");
                return;
            }

            if (ShouldPlayNight1Cutscene())
            {
                _hasNight1CutscenePlayed = true;
                if (_night1CutsceneWaitingRoutine != null)
                {
                    StopCoroutine(_night1CutsceneWaitingRoutine);
                }
                _night1CutsceneWaitingRoutine = StartCoroutine(RoutinePlayNight1CutsceneThenStartBrawl());
                return;
            }

            BeginNightBrawlActive();
        }

        private IEnumerator RoutinePlayNight1CutsceneThenStartBrawl()
        {
            // 1. Await DayTransitionUI if currently displaying day/night transition card
            while (DayTransitionUI.IsAnyTransitionActive)
            {
                yield return null;
            }

            yield return new WaitForEndOfFrame();

            // 2. Play Night 1 in-engine cutscene via ICutsceneService
            bool cutsceneFinished = false;
            if (FarmBeware.Core.Runtime.ServiceLocator.TryResolve<FarmBeware.Core.Runtime.ICutsceneService>(out var cutsceneService) && cutsceneService != null)
            {
                cutsceneService.PlayNight1Cutscene(() =>
                {
                    cutsceneFinished = true;
                });
            }
            else
            {
                cutsceneFinished = true;
            }

            while (!cutsceneFinished)
            {
                yield return null;
            }

            // 3. Clean handoff into Wave 1 active brawl
            _night1CutsceneWaitingRoutine = null;
            BeginNightBrawlActive();
        }

        private void BeginNightBrawlActive()
        {
            EnsureHealthBarManagers();
            EnsureWaveTrackerActive();

            // Explicitly ensure player hotbar HUD is visible for quick access to food/drinks during combat
            var invUI = UnityEngine.Object.FindFirstObjectByType<InventoryManagerUI>();
            if (invUI != null && invUI.playerHotbarContainer != null)
            {
                invUI.playerHotbarContainer.gameObject.SetActive(true);
            }

            isWaveInProgress = true;
            _elitesSpawnedTonight = 0;
            waveEngine.StartNight(currentDay);
            totalWaves = waveEngine.TotalWavesForDay;
            currentWave = 0;

            var playerObj = GameObject.FindWithTag("Player") ?? GameObject.Find("Player");
            var playerInv = playerObj != null ? playerObj.GetComponent<InventoryComponent>() : null;
            FoodAchievementClassifier.CountCarriedFoods(playerInv, out int distinctFoodTypes, out int totalFoods);
            FarmBeware.Core.Runtime.AchievementTelemetryHooks.ReportNightStarted(currentDay, -1f, distinctFoodTypes, totalFoods);

            if (TimeManager.Instance != null)
            {
                TimeManager.Instance.isNightEncounterCleared = false;
            }

            if (CombatPhaseTrackerUI.Instance != null)
            {
                CombatPhaseTrackerUI.Instance.SetWaveInfo(1, totalWaves);
            }

            if (intermissionCoroutine != null)
            {
                StopCoroutine(intermissionCoroutine);
                intermissionCoroutine = null;
            }

            intermissionCoroutine = StartCoroutine(RoutineInitialSuspenseDelay());
        }

        private IEnumerator RoutineInitialSuspenseDelay()
        {
            yield return new WaitForSeconds(2.5f);
            SpawnNextWave();
            intermissionCoroutine = null;
        }

        private void SpawnNextWave()
        {
            activeEnemies.Clear();
            List<EnemyType> toSpawn = waveEngine.PrepareNextWave();
            currentWave = waveEngine.CurrentWaveIndex;

            StopSpawnCoroutine();
            _pendingWaveSpawns.Clear();
            if (toSpawn != null)
                _pendingWaveSpawns.AddRange(toSpawn);

            spawnCoroutine = StartCoroutine(RoutineSpawnWaveStaggered(toSpawn));
        }

        private IEnumerator RoutineSpawnWaveStaggered(List<EnemyType> toSpawn, bool hasLeadingDelay = false)
        {
            if (toSpawn == null || toSpawn.Count == 0)
            {
                isSpawningWave = false;
                spawnCoroutine = null;
                yield break;
            }

            isSpawningWave = true;
            if (hasLeadingDelay)
            {
                float initialWait = UnityEngine.Random.Range(spawnIntervalMin, spawnIntervalMax);
                yield return new WaitForSeconds(initialWait);
            }

            int totalCount = toSpawn.Count;
            for (int i = 0; i < totalCount; i++)
            {
                if (!isWaveInProgress)
                {
                    isSpawningWave = false;
                    spawnCoroutine = null;
                    yield break;
                }

                EnemyType type = toSpawn[i];
                _pendingWaveSpawns.Remove(type);
                Vector3 spawnPos = CalculateRandomSpawnPoint();
                EnemyBase enemy = EnemyObjectPool.Instance != null
                    ? EnemyObjectPool.Instance.Spawn(type, spawnPos)
                    : EnemyPrefabFactory.CreateEnemy(type, spawnPos).GetComponent<EnemyBase>();

                if (enemy != null)
                {
                    enemy.isSummonedMinion = false;
                    enemy.ApplyDayScaling(currentDay);
                    if (enemy.isBoss)
                    {
                        enemy.SetBossCoreDropCount(Wave.WaveProgressionEngine.GetBossCoreDropCount(currentDay, type));
                    }
                    else if (Wave.EnemyDayScalingEvaluator.IsEliteSurgeDay(currentDay) && _elitesSpawnedTonight < 2)
                    {
                        enemy.ApplyEliteSurgeModifier();
                        _elitesSpawnedTonight++;
                    }
                    if (IsOverdriveNightActive)
                    {
                        float speedMult = Core.PureLogic.NightOverdriveEvaluator.GetEnemySpeedMultiplier(true);
                        enemy.moveSpeed *= speedMult;
                        if (enemy.TryGetComponent<NavMeshAgent>(out var navAgent) && navAgent != null)
                        {
                            navAgent.speed = enemy.moveSpeed;
                        }
                    }
                    activeEnemies.Add(enemy);
                    OnEnemySpawned?.Invoke(enemy);
                    if (enemy.isBoss)
                    {
                        FarmBeware.Core.Runtime.AchievementTelemetryHooks.ReportBossSpawned(enemy.enemyType.ToString());
                    }
                }

                // If not the last enemy in wave, wait 6-10 seconds before spawning the next monster
                if (i < totalCount - 1)
                {
                    float interval = UnityEngine.Random.Range(spawnIntervalMin, spawnIntervalMax);
                    yield return new WaitForSeconds(interval);
                }
            }

            Debug.Log($"[NightBrawlManager] Day {currentDay} Wave {currentWave} completed staggered spawn: {activeEnemies.Count} enemies.");
            isSpawningWave = false;
            spawnCoroutine = null;
        }

        private void HandleWaveStarted(int day, int wave)
        {
            if (FloatingCombatTextManager.Instance != null)
            {
                var player = GameObject.FindWithTag("Player");
                Vector3 notifPos = player != null ? player.transform.position + Vector3.up * 2f : arenaCenter;
                FloatingCombatTextManager.Instance.SpawnText(
                    notifPos,
                    $"WAVE {wave} / {totalWaves} INCOMING!",
                    new Color(1f, 0.25f, 0.25f));
            }

            if (CombatPhaseTrackerUI.Instance != null)
            {
                CombatPhaseTrackerUI.Instance.SetWaveInfo(wave, totalWaves);
            }
        }

        private void HandleEnemiesRemainingChanged(int count)
        {
            if (CombatPhaseTrackerUI.Instance != null)
            {
                CombatPhaseTrackerUI.Instance.SetEnemiesRemaining(count);
            }
        }

        private void HandleWaveCompleted(int day, int wave)
        {
            StopSpawnCoroutine();
            FarmBeware.Core.Runtime.AchievementTelemetryHooks.ReportWaveCompleted(wave, totalWaves, -1f);

            if (wave == 1)
            {
                var playerObj = GameObject.FindWithTag("Player") ?? GameObject.Find("Player");
                var vitals = playerObj != null ? playerObj.GetComponent<FarmBeware.Core.Runtime.IPlayerVitalsAction>() : null;
                vitals?.SetWellRestedActive(false);
            }

            if (waveEngine.HasMoreWaves)
            {
                bool nextIsBoss = false;
                var nextSchedule = Wave.WaveProgressionEngine.GetEnemiesScheduleForDayAndWave(day, wave + 1);
                if (nextSchedule != null)
                {
                    for (int i = 0; i < nextSchedule.Count; i++)
                    {
                        if (Wave.WaveProgressionEngine.IsBossType(nextSchedule[i]))
                        {
                            nextIsBoss = true;
                            break;
                        }
                    }
                }
                float activeDelay = Wave.WaveProgressionEngine.GetIntermissionDelay(nextIsBoss);

                if (FloatingCombatTextManager.Instance != null)
                {
                    var player = GameObject.FindWithTag("Player");
                    Vector3 notifPos = player != null ? player.transform.position + Vector3.up * 2f : arenaCenter;
                    FloatingCombatTextManager.Instance.SpawnText(
                        notifPos,
                        $"Wave {wave} Cleared! Next wave in {Mathf.RoundToInt(activeDelay)}s ([F] / [Enter] Skip +100G)",
                        new Color(0.4f, 0.9f, 0.4f));
                }

                if (intermissionCoroutine != null)
                    StopCoroutine(intermissionCoroutine);

                intermissionCoroutine = StartCoroutine(RoutineIntermissionCountdown(activeDelay));
            }
        }

        private IEnumerator RoutineIntermissionCountdown(float initialDelay = -1f)
        {
            float countdown = initialDelay > 0f ? initialDelay : Wave.WaveProgressionEngine.NormalIntermissionSeconds;
            _isIntermissionActive = true;
            _intermissionSkipAwarded = false;
            _intermissionElapsedTime = 0f;
            int lastUpdatedSecond = -1;
            while (countdown > 0f)
            {
                int currentSecond = Mathf.CeilToInt(countdown);
                if (currentSecond != lastUpdatedSecond)
                {
                    lastUpdatedSecond = currentSecond;
                    if (CombatPhaseTrackerUI.Instance != null)
                    {
                        CombatPhaseTrackerUI.Instance.SetIntermissionCountdown(currentSecond, currentWave + 1, totalWaves);
                    }
                }

                // Check for instant skip input ([F], [Enter], or [N]) after 0.6s grace delay.
                // Guard strictly by modal state / UI consumption — NEVER IsPointerOverGameObject() for keyboard [F].
                float elapsed = 0f;
                bool skipped = false;
                while (elapsed < 1f)
                {
                    bool storyDialogueBlocking = FarmBeware.Core.Runtime.ServiceLocator.TryResolve<FarmBeware.Core.Runtime.IStorylineService>(out var storySvc) &&
                                                 storySvc != null &&
                                                 storySvc.IsBlockingDialogueActive;
                    bool cutsceneBlocking = FarmBeware.Core.Runtime.ServiceLocator.TryResolve<FarmBeware.Core.Runtime.ICutsceneService>(out var cutsceneSvc) &&
                                            cutsceneSvc != null &&
                                            (cutsceneSvc.IsCutscenePlaying || cutsceneSvc.IsBossFocusActive);
                    bool isModalOpen = FarmBeware.Core.Runtime.UIModalHelper.IsSaveUIOpen ||
                                       FarmBeware.Core.Runtime.UIModalHelper.WasUIInputConsumedThisFrame ||
                                       storyDialogueBlocking ||
                                       cutsceneBlocking ||
                                       (FarmBeware.Core.Runtime.ModalStackManager.HasInstance && FarmBeware.Core.Runtime.ModalStackManager.Instance.HasActiveModal) ||
                                       (InventoryManagerUI.Instance != null && InventoryManagerUI.Instance.IsAnyInventoryUIRelatedOpen());

                    if (!isModalOpen && _intermissionElapsedTime >= IntermissionSkipGraceDelay)
                    {
                        bool skipPressed = false;
                        if (UnityEngine.InputSystem.Keyboard.current != null)
                        {
                            var kb = UnityEngine.InputSystem.Keyboard.current;
                            skipPressed = kb.fKey.wasPressedThisFrame ||
                                          kb.enterKey.wasPressedThisFrame ||
                                          kb.numpadEnterKey.wasPressedThisFrame ||
                                          kb.nKey.wasPressedThisFrame;
                        }

                        if (skipPressed)
                        {
                            skipped = true;
                            break;
                        }
                    }

                    elapsed += Time.deltaTime;
                    _intermissionElapsedTime += Time.deltaTime;
                    yield return null;
                }

                if (skipped)
                {
                    if (TryConsumeIntermissionSkipBonus() && FloatingCombatTextManager.Instance != null)
                    {
                        var player = GameObject.FindWithTag("Player");
                        Vector3 pos = player != null ? player.transform.position + Vector3.up * 2f : arenaCenter;
                        FloatingCombatTextManager.Instance.SpawnText(pos, $"+{Wave.WaveProgressionEngine.SkipIntermissionGoldBonus} G (Wave Skip!)", new Color(1f, 0.85f, 0.2f));
                    }
                    break;
                }

                countdown -= 1f;
            }

            _isIntermissionActive = false;
            _intermissionElapsedTime = 0f;
            if (CombatPhaseTrackerUI.Instance != null)
            {
                CombatPhaseTrackerUI.Instance.ClearIntermissionCountdown();
            }

            SpawnNextWave();
            intermissionCoroutine = null;
        }

        /// <summary>
        /// Mendaftarkan musuh baru hasil pemanggilan (summon) bos ke dalam daftar musuh aktif wave saat ini.
        /// Minion tidak menambah kuota waveEngine dan ditandai sebagai isSummonedMinion = true.
        /// </summary>
        public void RegisterDynamicEnemy(EnemyBase enemy)
        {
            if (enemy == null || activeEnemies.Contains(enemy)) return;
            enemy.isSummonedMinion = true;
            activeEnemies.Add(enemy);
            OnEnemySpawned?.Invoke(enemy);
        }

        private List<EnemyType> GetEnemiesListForDayAndWave(int day, int wave)
        {
            return Wave.WaveProgressionEngine.GetEnemiesScheduleForDayAndWave(day, wave);
        }

        /// <summary>
        /// Mengecek apakah sebuah koordinat dunia berada di dalam interior rumah.
        /// Batas rumah: X: [9.5, 31.5], Z: [4.5, 26.5].
        /// </summary>
        public static bool IsInsideHouse(Vector3 pos)
        {
            return FarmBeware.Core.Runtime.NonAllocPhysics.IsInsideHouseBounds(pos);
        }

        /// <summary>
        /// Menghasilkan titik outdoor terdekat di luar perimeter rumah dengan margin aman.
        /// Digunakan untuk mengusir monster keluar atau membatasi pergerakan skill agar tidak menembus rumah.
        /// </summary>
        public static Vector3 GetNearestOutdoorPosition(Vector3 pos, float margin = 1.5f)
        {
            float minX = 9.5f - margin;
            float maxX = 31.5f + margin;
            float minZ = 4.5f - margin;
            float maxZ = 26.5f + margin;

            float distNorth = Mathf.Abs(maxZ - pos.z);
            float distSouth = Mathf.Abs(pos.z - minZ);
            float distWest = Mathf.Abs(pos.x - minX);
            float distEast = Mathf.Abs(maxX - pos.x);

            float minDist = Mathf.Min(distNorth, Mathf.Min(distSouth, Mathf.Min(distWest, distEast)));

            Vector3 outdoor = pos;
            if (Mathf.Approximately(minDist, distNorth)) outdoor.z = maxZ;
            else if (Mathf.Approximately(minDist, distSouth)) outdoor.z = minZ;
            else if (Mathf.Approximately(minDist, distWest)) outdoor.x = minX;
            else outdoor.x = maxX;

            outdoor.y = Mathf.Max(0.1f, pos.y);
            return outdoor;
        }

        /// <summary>
        /// Mengecek apakah sebuah koordinat dunia berada di dalam batas kompleks pekarangan (Homestead Perimeter).
        /// Batas pagar baru (42m x 65m): X: [0.0, 42.0], Z: [-17.0, 48.0].
        /// </summary>
        public static bool IsInsideCompound(Vector3 pos)
        {
            return pos.x >= 0.0f && pos.x <= 42.0f && pos.z >= -17.0f && pos.z <= 48.0f;
        }

        private static readonly RaycastHit[] _spawnRayHits = new RaycastHit[16];
        private static readonly Collider[] _spawnObstacleHits = new Collider[16];

        /// <summary>
        /// Resolves a ground-level spawn position near candidate using NavMesh-first sampling anchored
        /// at referenceGroundY, falling back to non-alloc raycasts that ignore tree/wall colliders.
        /// </summary>
        public static Vector3 ResolveGroundSafeSpawnPoint(Vector3 candidate, float referenceGroundY, float maxElevationDelta = 1.25f)
        {
            Vector3 groundQuery = new Vector3(candidate.x, referenceGroundY, candidate.z);

            if (NavMesh.SamplePosition(groundQuery, out NavMeshHit navHit, 3.5f, NavMesh.AllAreas) &&
                Mathf.Abs(navHit.position.y - referenceGroundY) <= maxElevationDelta)
            {
                return navHit.position;
            }

            int wallLayer = LayerMask.NameToLayer("Wall");
            int ignoreRaycastLayer = LayerMask.NameToLayer("Ignore Raycast");
            int excludeMask = 0;
            if (ignoreRaycastLayer >= 0) excludeMask |= (1 << ignoreRaycastLayer);
            if (wallLayer >= 0) excludeMask |= (1 << wallLayer);
            int groundMask = ~excludeMask;

            Vector3 rayOrigin = new Vector3(candidate.x, referenceGroundY + 1.8f, candidate.z);
            int hitCount = Physics.RaycastNonAlloc(rayOrigin, Vector3.down, _spawnRayHits, 6.0f, groundMask, QueryTriggerInteraction.Ignore);

            float bestTerrainScore = float.MaxValue;
            float bestOtherScore = float.MaxValue;
            Vector3 bestTerrainPoint = Vector3.zero;
            Vector3 bestOtherPoint = Vector3.zero;
            bool foundTerrain = false;
            bool foundOther = false;

            float minAllowedY = referenceGroundY - 2.0f;
            float maxAllowedY = referenceGroundY + maxElevationDelta;

            for (int i = 0; i < hitCount; i++)
            {
                var hit = _spawnRayHits[i];
                if (hit.collider == null) continue;
                float hitY = hit.point.y;
                if (hitY < minAllowedY || hitY > maxAllowedY) continue;

                float score = Mathf.Abs(hitY - referenceGroundY);
                if (hit.collider is TerrainCollider)
                {
                    if (score < bestTerrainScore)
                    {
                        bestTerrainScore = score;
                        bestTerrainPoint = hit.point;
                        foundTerrain = true;
                    }
                }
                else if (score < bestOtherScore)
                {
                    bestOtherScore = score;
                    bestOtherPoint = hit.point;
                    foundOther = true;
                }
            }

            if (foundTerrain) return bestTerrainPoint + Vector3.up * 0.05f;
            if (foundOther) return bestOtherPoint + Vector3.up * 0.05f;

            return new Vector3(candidate.x, referenceGroundY + 0.05f, candidate.z);
        }

        /// <summary>
        /// Checks that pos has capsule clearance against Wall colliders (tree trunks/fences) and no overhead tree canopies.
        /// </summary>
        public static bool IsSpawnPositionClearOfTreesAndWalls(Vector3 pos)
        {
            int wallLayer = LayerMask.NameToLayer("Wall");
            if (wallLayer < 0) return true;
            int wallMask = 1 << wallLayer;

            int overlapCount = Physics.OverlapCapsuleNonAlloc(
                pos + Vector3.up * 0.45f,
                pos + Vector3.up * 1.85f,
                0.65f,
                _spawnObstacleHits,
                wallMask,
                QueryTriggerInteraction.Ignore);
            if (overlapCount > 0) return false;

            int upHits = Physics.RaycastNonAlloc(pos + Vector3.up * 0.5f, Vector3.up, _spawnRayHits, 8.5f, wallMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < upHits; i++)
            {
                var col = _spawnRayHits[i].collider;
                if (col == null) continue;
                string colName = col.name;
                if (colName.IndexOf("Canopy", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    colName.IndexOf("Tree", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    colName.IndexOf("Trunk", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Selects a randomized ground-safe spawn position from active scene spawn points, avoiding trees and walls.
        /// </summary>
        public Vector3 CalculateRandomSpawnPoint()
        {
            var points = GetAllActiveSpawnPoints();
            if (points == null || points.Count == 0)
            {
                return new Vector3(21.9f, 0.08f, 64.6f);
            }

            int startIndex = UnityEngine.Random.Range(0, points.Count);
            Vector3 primaryBase = points[startIndex];
            Vector3 bestGroundFallback = ResolveGroundSafeSpawnPoint(primaryBase, primaryBase.y);

            for (int offset = 0; offset < points.Count; offset++)
            {
                Vector3 basePoint = points[(startIndex + offset) % points.Count];

                for (int attempt = 0; attempt < 9; attempt++)
                {
                    Vector2 scatter = attempt < 8
                        ? UnityEngine.Random.insideUnitCircle * spawnScatterRadius
                        : Vector2.zero;
                    Vector3 candidate = basePoint + new Vector3(scatter.x, 0f, scatter.y);
                    Vector3 resolved = ResolveGroundSafeSpawnPoint(candidate, basePoint.y);

                    // Keep scatter/NavMesh snapping within 2.5m horizontally of the configured spawn point
                    float distFromBase = Vector2.Distance(new Vector2(resolved.x, resolved.z), new Vector2(basePoint.x, basePoint.z));
                    if (distFromBase > 2.5f)
                    {
                        Vector3 clamped = new Vector3(basePoint.x + scatter.x, basePoint.y, basePoint.z + scatter.y);
                        resolved = ResolveGroundSafeSpawnPoint(clamped, basePoint.y);
                    }

                    if (offset == 0 && attempt == 0)
                    {
                        bestGroundFallback = resolved;
                    }

                    if (IsSpawnPositionClearOfTreesAndWalls(resolved))
                    {
                        return resolved;
                    }
                }
            }

            return bestGroundFallback;
        }

        private void HandleEnemyDied(EnemyBase enemy)
        {
            activeEnemies.Remove(enemy);
            OnEnemyDied?.Invoke(enemy);

            // Minion hasil summon bos tidak boleh memajukan kuota atau progres waveEngine
            if (enemy == null || !enemy.isSummonedMinion)
            {
                waveEngine.RecordEnemyDefeated();
            }
        }

        private void HandleAllWavesCleared(int day)
        {
            StopSpawnCoroutine();
            isWaveInProgress = false;
            FarmBeware.Core.Runtime.AchievementTelemetryHooks.ReportNightSurvived(day, totalWaves);

            if (Wave.EnemyDayScalingEvaluator.IsHarvestMoonDay(day))
            {
                FarmBeware.Core.Runtime.ServiceLocator.Resolve<FarmBeware.Core.Runtime.IFarmingService>()?.SetHarvestMoonNextDay(true);
            }

            if (TimeManager.Instance != null)
            {
                TimeManager.Instance.isNightEncounterCleared = true;
            }

            if (FloatingCombatTextManager.Instance != null)
            {
                var player = GameObject.FindWithTag("Player");
                Vector3 notifPos = player != null ? player.transform.position + Vector3.up * 2.2f : arenaCenter;
                FloatingCombatTextManager.Instance.SpawnText(
                    notifPos,
                    "NIGHT BRAWL CLEARED! Sleep in bed to start the next day.",
                    new Color(0.2f, 0.95f, 0.4f));
            }

            if (CombatPhaseTrackerUI.Instance != null)
            {
                CombatPhaseTrackerUI.Instance.SetEnemiesRemaining(0);
            }

            Debug.Log("[NightBrawlManager] All night brawl waves cleared! Next day transition ready.");
        }

        /// <summary>
        /// Restores complete night brawl state from save data.
        /// </summary>
        private static void SafeDestroyObject(GameObject go)
        {
            if (go == null) return;
            if (Application.isPlaying) Destroy(go);
            else DestroyImmediate(go);
        }

        public void RestoreNightBrawlState(int day, int wave, int total, bool isCleared, bool isBrawlActive, List<FeaturesSaveSystem.SavedEnemyData> savedEnemies, List<int> pendingEnemyTypes = null)
        {
            if (intermissionCoroutine != null)
            {
                StopCoroutine(intermissionCoroutine);
                intermissionCoroutine = null;
            }

            StopSpawnCoroutine();

            // Cleanup any existing active enemies
            foreach (var enemy in activeEnemies)
            {
                if (enemy != null)
                {
                    if (EnemyObjectPool.Instance != null) EnemyObjectPool.Instance.ReturnToPool(enemy);
                    else SafeDestroyObject(enemy.gameObject);
                }
            }
            activeEnemies.Clear();

            // Also clean up any orphan EnemyBase in scene
            var allEnemies = FindObjectsByType<EnemyBase>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var enemy in allEnemies)
            {
                if (enemy != null) SafeDestroyObject(enemy.gameObject);
            }

            // Also clean up stray projectiles and dropped item pickups from previous sessions
            if (Projectiles.CombatProjectilePool.Instance != null)
            {
                Projectiles.CombatProjectilePool.Instance.ReturnAll();
            }
            var projectiles = FindObjectsByType<Projectiles.CombatProjectile>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (var p in projectiles)
            {
                if (p != null) p.Despawn();
            }

            var pickups = FindObjectsByType<WorldItemPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var pi in pickups)
            {
                if (pi != null) SafeDestroyObject(pi.gameObject);
            }

            // Also clean up UI overhead health bars
            if (UI.EnemyHealthBarManager.Instance != null) UI.EnemyHealthBarManager.Instance.ReleaseAllBars();
            if (UI.BossHealthBarManager.Instance != null) UI.BossHealthBarManager.Instance.ClearAllBosses();

            currentDay = day;
            totalWaves = total > 0 ? total : Wave.WaveProgressionEngine.GetTotalWavesForDay(currentDay);
            currentWave = wave;

            bool isDay = TimeManager.Instance != null && TimeManager.Instance.currentPhase == TimeManager.DayPhase.Day;
            bool hasSavedEnemies = (savedEnemies != null && savedEnemies.Count > 0);

            // Check if night encounter is cleared: explicitly cleared, or final wave completed with no enemies
            bool isEncounterDone = isCleared || (currentWave >= totalWaves && !hasSavedEnemies && currentWave > 0);

            // Scenario 1: Night is cleared OR day phase
            if (isDay || isEncounterDone)
            {
                isWaveInProgress = false;
                waveEngine.EndNight();

                if (TimeManager.Instance != null)
                {
                    TimeManager.Instance.isNightEncounterCleared = isEncounterDone;
                }

                if (CombatPhaseTrackerUI.Instance != null)
                {
                    CombatPhaseTrackerUI.Instance.SetEnemiesRemaining(0);
                    if (isEncounterDone)
                    {
                        CombatPhaseTrackerUI.Instance.SetWaveInfo(totalWaves, totalWaves);
                    }
                }

                var allBehaviours = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                foreach (var b in allBehaviours)
                {
                    if (b is FarmBeware.Core.Runtime.IBedInteractable bed)
                    {
                        bed.UpdateLabel();
                    }
                }
                return;
            }

            // Scenario 2: It is Night and encounter is active/not cleared
            isWaveInProgress = false; // Reset lock so wave spawning is never blocked
            EnsureHealthBarManagers();

            if (TimeManager.Instance != null)
            {
                TimeManager.Instance.isNightEncounterCleared = false;
            }

            // Are there specific active saved enemies?
            if (hasSavedEnemies)
            {
                isWaveInProgress = true;
                currentWave = Mathf.Max(1, wave);

                var remainingToSpawn = new List<EnemyType>();
                if (pendingEnemyTypes != null && pendingEnemyTypes.Count > 0)
                {
                    for (int i = 0; i < pendingEnemyTypes.Count; i++)
                    {
                        remainingToSpawn.Add((EnemyType)pendingEnemyTypes[i]);
                    }
                }
                else if (pendingEnemyTypes == null && savedEnemies.Count == 1 && !Wave.WaveProgressionEngine.IsBossType((EnemyType)savedEnemies[0].enemyType))
                {
                    var fullSchedule = Wave.WaveProgressionEngine.GetEnemiesScheduleForDayAndWave(currentDay, currentWave);
                    if (fullSchedule != null && fullSchedule.Count > 1)
                    {
                        fullSchedule.Remove((EnemyType)savedEnemies[0].enemyType);
                        remainingToSpawn.AddRange(fullSchedule);
                    }
                }

                int totalRemainingInWave = savedEnemies.Count + remainingToSpawn.Count;
                waveEngine.RestoreNightState(currentDay, currentWave, totalRemainingInWave);

                foreach (var se in savedEnemies)
                {
                    Vector3 pos = new Vector3(se.posX, se.posY, se.posZ);
                    GameObject go = EnemyPrefabFactory.CreateEnemy((EnemyType)se.enemyType, pos);
                    go.transform.rotation = Quaternion.Euler(0f, se.rotY, 0f);

                    EnemyBase enemy = go.GetComponent<EnemyBase>();
                    if (enemy != null)
                    {
                        enemy.ApplyDayScaling(currentDay);
                        enemy.currentHealth = Mathf.Clamp(se.currentHealth, 1, Mathf.Max(enemy.maxHealth, se.maxHealth));
                        activeEnemies.Add(enemy);
                        OnEnemySpawned?.Invoke(enemy);
                    }
                }

                _pendingWaveSpawns.Clear();
                if (remainingToSpawn.Count > 0)
                {
                    _pendingWaveSpawns.AddRange(remainingToSpawn);
                    spawnCoroutine = StartCoroutine(RoutineSpawnWaveStaggered(remainingToSpawn, hasLeadingDelay: true));
                }

                if (CombatPhaseTrackerUI.Instance != null)
                {
                    CombatPhaseTrackerUI.Instance.SetWaveInfo(currentWave, totalWaves);
                    CombatPhaseTrackerUI.Instance.SetEnemiesRemaining(totalRemainingInWave);
                }
            }
            else if (isBrawlActive && currentWave > 0 && currentWave < totalWaves)
            {
                // Intermission between waves: resume countdown to next wave
                isWaveInProgress = true;
                waveEngine.RestoreNightState(currentDay, currentWave, 0);

                if (CombatPhaseTrackerUI.Instance != null)
                {
                    CombatPhaseTrackerUI.Instance.SetWaveInfo(currentWave, totalWaves);
                    CombatPhaseTrackerUI.Instance.SetEnemiesRemaining(0);
                }

                bool nextIsBoss = false;
                var nextSchedule = Wave.WaveProgressionEngine.GetEnemiesScheduleForDayAndWave(currentDay, currentWave + 1);
                if (nextSchedule != null)
                {
                    for (int i = 0; i < nextSchedule.Count; i++)
                    {
                        if (Wave.WaveProgressionEngine.IsBossType(nextSchedule[i]))
                        {
                            nextIsBoss = true;
                            break;
                        }
                    }
                }
                float activeDelay = Wave.WaveProgressionEngine.GetIntermissionDelay(nextIsBoss);
                intermissionCoroutine = StartCoroutine(RoutineIntermissionCountdown(activeDelay));
            }
            else
            {
                // Night just started from beginning
                StartNightBrawl();
            }

            var allBehavioursAfter = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var b in allBehavioursAfter)
            {
                if (b is FarmBeware.Core.Runtime.IBedInteractable bed)
                {
                    bed.UpdateLabel();
                }
            }
        }

        /// <summary>
        /// Explicit abort routine terminating the active brawl, clearing all remaining enemies,
        /// and resetting wave progress immediately upon player defeat.
        /// </summary>
        public void AbortBrawl()
        {
            EndNightBrawl(cleanupRemaining: true);
        }

        public void EndNightBrawl(bool cleanupRemaining)
        {
            if (_night1CutsceneWaitingRoutine != null)
            {
                StopCoroutine(_night1CutsceneWaitingRoutine);
                _night1CutsceneWaitingRoutine = null;
            }

            if (intermissionCoroutine != null)
            {
                StopCoroutine(intermissionCoroutine);
                intermissionCoroutine = null;
            }

            StopSpawnCoroutine();

            isWaveInProgress = false;
            IsOverdriveNightActive = false;
            waveEngine.EndNight();

            if (cleanupRemaining)
            {
                foreach (var enemy in activeEnemies)
                {
                    if (enemy != null)
                    {
                        if (EnemyObjectPool.Instance != null)
                        {
                            EnemyObjectPool.Instance.ReturnToPool(enemy);
                        }
                        else
                        {
                            Destroy(enemy.gameObject);
                        }
                    }
                }
                activeEnemies.Clear();

                var allEnemies = FindObjectsByType<EnemyBase>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                foreach (var enemy in allEnemies)
                {
                    if (enemy != null)
                    {
                        Destroy(enemy.gameObject);
                    }
                }
            }
        }

        private void EnsureHealthBarManagers()
        {
            var targetCanvas = FarmBeware.Core.Runtime.CanvasHelper.ResolveMainUICanvas();
            if (targetCanvas == null) return;

            if (FeaturesCombat.UI.EnemyHealthBarManager.Instance == null)
            {
                var mgrObj = new GameObject("EnemyHealthBarManager", typeof(FeaturesCombat.UI.EnemyHealthBarManager));
                mgrObj.transform.SetParent(targetCanvas.transform, false);
            }
            else if (FeaturesCombat.UI.EnemyHealthBarManager.Instance.transform.parent != targetCanvas.transform)
            {
                FeaturesCombat.UI.EnemyHealthBarManager.Instance.transform.SetParent(targetCanvas.transform, false);
            }

            if (FeaturesCombat.UI.BossHealthBarManager.Instance == null)
            {
                var bossMgrObj = new GameObject("BossHealthBarManager", typeof(FeaturesCombat.UI.BossHealthBarManager));
                bossMgrObj.transform.SetParent(targetCanvas.transform, false);
            }
            else if (FeaturesCombat.UI.BossHealthBarManager.Instance.transform.parent != targetCanvas.transform)
            {
                FeaturesCombat.UI.BossHealthBarManager.Instance.transform.SetParent(targetCanvas.transform, false);
            }
        }

        private void EnsureWaveTrackerActive()
        {
            var targetCanvas = FarmBeware.Core.Runtime.CanvasHelper.ResolveMainUICanvas();
            if (targetCanvas != null)
            {
                var tracker = targetCanvas.transform.Find("HUD_NightBrawlWaveTracker");
                if (tracker != null && !tracker.gameObject.activeSelf)
                {
                    tracker.gameObject.SetActive(true);
                }
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.35f, 0.1f, 0.85f);
            var points = GetAllActiveSpawnPoints();
            if (points != null)
            {
                for (int i = 0; i < points.Count; i++)
                {
                    Gizmos.DrawWireSphere(points[i], spawnScatterRadius);
                    Gizmos.DrawSphere(points[i], 0.35f);
                }
            }
        }
    }
}
