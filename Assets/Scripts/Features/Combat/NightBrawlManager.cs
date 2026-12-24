using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using FarmBeware.Core.Runtime;
using FeaturesCombat.Core.PureLogic;
using FeaturesCombat.Wave;
using FeaturesTime.UI;

namespace FeaturesCombat
{
    /// <summary>
    /// Manager pengontrol gelombang pertempuran malam hari (Night Brawl) untuk kampanye 100-Day Greenhollow & Heartroot (V0.4).
    /// Thin MonoBehaviour adapter delegating wave pacing, quotas, and state reset to NightBrawlWaveOrchestrator.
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
        public static bool HasInstance => _instance != null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _instance = null;
        }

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

        public AttackTokenDispatcher TokenDispatcher { get; private set; } =
            new AttackTokenDispatcher() { MinCommitStaggerSec = 0.28f };

        [Header("Arena Center & Spawn Bounds")]
        [SerializeField] private Vector3 arenaCenter = new Vector3(21f, 0.5f, 36f);

        [Header("Front Gate Spawn Points")]
        [Tooltip("Spawn points located at the front entrance gate area.")]
        [SerializeField] private Vector3[] frontGateSpawnPoints = new Vector3[3]
        {
            new Vector3(37.4f, 0.08f, 64.2f),
            new Vector3(21.9f, 0.08f, 64.6f),
            new Vector3(14.5f, 0.08f, 64.5f)
        };

        [Tooltip("Optional transform anchors in the scene. If assigned or found under MonsterSpawnPoints, their positions will override frontGateSpawnPoints.")]
        [SerializeField] private Transform[] frontGateSpawnTransforms;

        [Tooltip("Horizontal scatter radius around each spawn point to prevent overlapping spawns.")]
        [SerializeField] private float spawnScatterRadius = 1.0f;

        public IReadOnlyList<Vector3> FrontGateSpawnPoints => frontGateSpawnPoints;
        public Transform[] FrontGateSpawnTransforms => frontGateSpawnTransforms;
        public float SpawnScatterRadius => spawnScatterRadius;

        private Transform _cachedMonsterSpawnPointsRoot;
        private readonly List<Vector3> _spawnPointsBuffer = new List<Vector3>(8);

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

        private readonly List<EnemyBase> activeEnemies = new List<EnemyBase>(16);
        private readonly NightBrawlWaveOrchestrator _orchestrator = new NightBrawlWaveOrchestrator();
        private Coroutine intermissionCoroutine;
        private Coroutine spawnCoroutine;
        private Coroutine _night1CutsceneWaitingRoutine;

        private CachedServiceRef<ITimeService> _timeServiceRef;
        private CachedServiceRef<TimeManager> _timeManagerRef;
        private CachedServiceRef<IStorylineQuery> _storylineQueryRef;
        private CachedServiceRef<ICutsceneService> _cutsceneRef;
        private CachedServiceRef<INarrativeFactBoard> _narrativeFactsRef;
        private CachedServiceRef<IPlayerLocomotionService> _playerLocomotionRef;
        private CachedServiceRef<IFloatingTextService> _floatingTextRef;
        private CachedServiceRef<IFarmingService> _farmingRef;
        private CachedServiceRef<IWalletService> _walletRef;
        private CachedServiceRef<IModalStackService> _modalStackRef;
        private CachedServiceRef<CombatPhaseTrackerUI> _trackerUiRef;
        private CachedServiceRef<EnemyObjectPool> _enemyPoolRef;
        private CachedServiceRef<Projectiles.CombatProjectilePool> _projPoolRef;
        private CachedServiceRef<UI.EnemyHealthBarManager> _enemyHpBarRef;
        private CachedServiceRef<UI.BossHealthBarManager> _bossHpBarRef;
        private CachedServiceRef<InventoryManagerUI> _inventoryUiRef;

        private static readonly RaycastHit[] _spawnRayHits = new RaycastHit[16];
        private static readonly Collider[] _spawnObstacleHits = new Collider[16];

        public const float IntermissionSkipGraceDelay = 0.6f;

        public event Action<EnemyBase> OnEnemySpawned;
        public event Action<EnemyBase> OnEnemyDied;

        public IReadOnlyList<EnemyBase> ActiveEnemies => activeEnemies;
        public IReadOnlyList<EnemyType> PendingWaveSpawns => _orchestrator.PendingSpawns;
        public int ActiveEnemiesCount => activeEnemies.Count;
        public bool IsNightBrawlActive => _orchestrator.IsWaveInProgress;
        public bool IsSpawningWave => _orchestrator.IsSpawningWave;
        public WaveProgressionEngine WaveEngine => _orchestrator.WaveEngine;
        public int CurrentWave => currentWave;
        public int TotalWaves => totalWaves;
        public bool HasNight1CutscenePlayed => _orchestrator.HasNight1CutscenePlayed;
        public bool IsOverdriveNightActive
        {
            get => _orchestrator.IsOverdriveNightActive;
            private set => _orchestrator.IsOverdriveNightActive = value;
        }

        public NightEncounterPhase CurrentEncounterPhase
        {
            get
            {
                if (_night1CutsceneWaitingRoutine != null) return NightEncounterPhase.WaitingForCutscene;
                if (_orchestrator.IsSpawningWave) return NightEncounterPhase.SpawningWave;
                if (intermissionCoroutine != null || _orchestrator.IsIntermissionActive) return NightEncounterPhase.InterWaveRest;
                if (_orchestrator.IsWaveInProgress || activeEnemies.Count > 0) return NightEncounterPhase.WaveCombatActive;
                if (currentWave >= totalWaves && totalWaves > 0 && currentWave > 0) return NightEncounterPhase.EncounterCleared;
                return NightEncounterPhase.DaytimeDormant;
            }
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                RuntimeUnityHelpers.SafeDestroy(gameObject);
                return;
            }
            _instance = this;
            ValidateSpawnIntervals();
        }

        private void OnValidate() => ValidateSpawnIntervals();

        private void OnEnable()
        {
            TimeManager tm = ResolveTimeManager();
            if (tm != null)
            {
                tm.OnPhaseChanged -= HandlePhaseChanged;
                tm.OnPhaseChanged += HandlePhaseChanged;
                tm.OnDayChanged -= HandleDayChanged;
                tm.OnDayChanged += HandleDayChanged;
            }
            EnemyBase.OnAnyEnemyDied -= HandleEnemyDied;
            EnemyBase.OnAnyEnemyDied += HandleEnemyDied;

            WaveProgressionEngine engine = _orchestrator.WaveEngine;
            engine.OnWaveStarted -= HandleWaveStarted;
            engine.OnWaveStarted += HandleWaveStarted;
            engine.OnWaveCompleted -= HandleWaveCompleted;
            engine.OnWaveCompleted += HandleWaveCompleted;
            engine.OnAllWavesCleared -= HandleAllWavesCleared;
            engine.OnAllWavesCleared += HandleAllWavesCleared;
            engine.OnEnemiesRemainingChanged -= HandleEnemiesRemainingChanged;
            engine.OnEnemiesRemainingChanged += HandleEnemiesRemainingChanged;
        }

        private void OnDisable()
        {
            if (_timeManagerRef.HasLiveValue)
            {
                TimeManager tm = _timeManagerRef.Resolve();
                if (tm != null)
                {
                    tm.OnPhaseChanged -= HandlePhaseChanged;
                    tm.OnDayChanged -= HandleDayChanged;
                }
            }
            EnemyBase.OnAnyEnemyDied -= HandleEnemyDied;

            WaveProgressionEngine engine = _orchestrator.WaveEngine;
            engine.OnWaveStarted -= HandleWaveStarted;
            engine.OnWaveCompleted -= HandleWaveCompleted;
            engine.OnAllWavesCleared -= HandleAllWavesCleared;
            engine.OnEnemiesRemainingChanged -= HandleEnemiesRemainingChanged;

            StopSpawnCoroutine();
            StopIntermissionCoroutine();
            StopCutsceneWaitingRoutine();
            _orchestrator.EndIntermission();
            ClearCachedServices();
        }

        private void OnDestroy()
        {
            ClearCachedServices();
            if (_instance == this) _instance = null;
        }

        private void ClearCachedServices()
        {
            _timeServiceRef.Clear();
            _timeManagerRef.Clear();
            _storylineQueryRef.Clear();
            _cutsceneRef.Clear();
            _narrativeFactsRef.Clear();
            _playerLocomotionRef.Clear();
            _floatingTextRef.Clear();
            _farmingRef.Clear();
            _walletRef.Clear();
            _modalStackRef.Clear();
            _trackerUiRef.Clear();
            _enemyPoolRef.Clear();
            _projPoolRef.Clear();
            _enemyHpBarRef.Clear();
            _bossHpBarRef.Clear();
            _inventoryUiRef.Clear();
        }

        private TimeManager ResolveTimeManager() =>
            _timeManagerRef.ResolveOrFallback(() => TimeManager.Instance);

        private CombatPhaseTrackerUI ResolveTrackerUI() =>
            _trackerUiRef.ResolveOrFallback(() => CombatPhaseTrackerUI.Instance);

        private EnemyObjectPool ResolveEnemyPool() =>
            _enemyPoolRef.ResolveOrFallback(() => EnemyObjectPool.Instance);

        private Projectiles.CombatProjectilePool ResolveProjectilePool() =>
            _projPoolRef.ResolveOrFallback(() => Projectiles.CombatProjectilePool.Instance);

        private UI.EnemyHealthBarManager ResolveEnemyHealthBarManager() =>
            _enemyHpBarRef.ResolveOrFallback(() => UI.EnemyHealthBarManager.Instance);

        private UI.BossHealthBarManager ResolveBossHealthBarManager() =>
            _bossHpBarRef.ResolveOrFallback(() => UI.BossHealthBarManager.Instance);

        private InventoryManagerUI ResolveInventoryUI() =>
            _inventoryUiRef.ResolveOrFallback(() => InventoryManagerUI.Instance);

        private bool ResolveHasActiveModal()
        {
            IModalStackService stack = _modalStackRef.ResolveOrFallback(
                () => ModalStackManager.HasInstance ? ModalStackManager.Instance : null);
            return stack != null && stack.HasActiveModal;
        }

        private GameObject ResolvePlayerGameObject()
        {
            if (_playerLocomotionRef.TryResolve(out IPlayerLocomotionService loc) && loc.Transform != null)
            {
                return loc.Transform.gameObject;
            }
            GameObject tagged = GameObject.FindWithTag("Player");
            if (tagged != null) return tagged;
            return GameObject.Find("Player");
        }

        private void SpawnFloatingNotice(Vector3 fallbackOffset, string message, Color color)
        {
            if (!_floatingTextRef.TryResolve(out IFloatingTextService textService)) return;
            GameObject player = ResolvePlayerGameObject();
            Vector3 pos = player != null ? player.transform.position + fallbackOffset : arenaCenter;
            textService.SpawnText(pos, message, color);
        }

        private void SyncWaveFieldsFromOrchestrator()
        {
            currentDay = _orchestrator.CurrentDay;
            currentWave = _orchestrator.CurrentWave;
            totalWaves = _orchestrator.TotalWaves;
        }

        private void ValidateSpawnIntervals()
        {
            NightBrawlWaveOrchestrator.ValidateSpawnIntervalBounds(ref waveIntermissionDelay, ref spawnIntervalMin, ref spawnIntervalMax);
        }

        private void Start()
        {
            EnsureHealthBarManagers();

            TimeManager tm = ResolveTimeManager();
            if (tm != null)
            {
                currentDay = tm.currentDay;
                if (tm.currentPhase == TimeManager.DayPhase.Night) StartNightBrawl();
            }
        }

        private void CollectActiveSpawnPoints(List<Vector3> targetBuffer)
        {
            targetBuffer.Clear();

            if (_cachedMonsterSpawnPointsRoot == null)
            {
                GameObject mspObj = GameObject.Find("MonsterSpawnPoints");
                if (mspObj != null) _cachedMonsterSpawnPointsRoot = mspObj.transform;
            }

            if (_cachedMonsterSpawnPointsRoot != null && _cachedMonsterSpawnPointsRoot.gameObject.activeInHierarchy)
            {
                if (_cachedMonsterSpawnPointsRoot.childCount > 0)
                {
                    for (int i = 0; i < _cachedMonsterSpawnPointsRoot.childCount; i++)
                    {
                        Transform child = _cachedMonsterSpawnPointsRoot.GetChild(i);
                        if (child != null && child.gameObject.activeInHierarchy) targetBuffer.Add(child.position);
                    }
                }
                else
                {
                    targetBuffer.Add(_cachedMonsterSpawnPointsRoot.position);
                }
            }

            if (targetBuffer.Count == 0 && frontGateSpawnTransforms != null && frontGateSpawnTransforms.Length > 0)
            {
                for (int i = 0; i < frontGateSpawnTransforms.Length; i++)
                {
                    if (frontGateSpawnTransforms[i] != null) targetBuffer.Add(frontGateSpawnTransforms[i].position);
                }
            }

            if (targetBuffer.Count == 0)
            {
                if (frontGateSpawnPoints != null && frontGateSpawnPoints.Length > 0)
                {
                    targetBuffer.AddRange(frontGateSpawnPoints);
                }
                else
                {
                    targetBuffer.Add(new Vector3(37.4f, 0.08f, 64.2f));
                    targetBuffer.Add(new Vector3(21.9f, 0.08f, 64.6f));
                    targetBuffer.Add(new Vector3(14.5f, 0.08f, 64.5f));
                }
            }
        }

        public List<Vector3> GetAllActiveSpawnPoints()
        {
            var points = new List<Vector3>(8);
            CollectActiveSpawnPoints(points);
            return points;
        }

        public Vector3 GetSpawnPoint(int index)
        {
            CollectActiveSpawnPoints(_spawnPointsBuffer);
            if (_spawnPointsBuffer.Count > 0)
            {
                int safeIndex = Mathf.Clamp(index, 0, _spawnPointsBuffer.Count - 1);
                return _spawnPointsBuffer[safeIndex];
            }
            return new Vector3(21.9f, 0.08f, 64.6f);
        }

        public void SetOverdriveNightActive(bool active) => _orchestrator.IsOverdriveNightActive = active;

        public bool TryActivateNightOverdrive(InventoryComponent playerInv = null)
        {
            if (playerInv == null)
            {
                GameObject player = ResolvePlayerGameObject();
                if (player != null) playerInv = player.GetComponent<InventoryComponent>();
            }

            int availableCatalysts = 0;
            if (playerInv != null && playerInv.slots != null)
            {
                for (int i = 0; i < playerInv.slots.Count; i++)
                {
                    InventorySlot slot = playerInv.slots[i];
                    if (slot != null && !slot.IsEmpty && slot.item != null &&
                        string.Equals(slot.item.itemId, NightOverdriveEvaluator.DefaultCatalystMaterialId, StringComparison.OrdinalIgnoreCase))
                    {
                        availableCatalysts += slot.quantity;
                    }
                }
            }

            if (!NightOverdriveEvaluator.CanActivateOverdrive(IsOverdriveNightActive, availableCatalysts))
            {
                return false;
            }

            int remainingToConsume = NightOverdriveEvaluator.RequiredCatalystMaterialCount;
            if (playerInv != null && playerInv.slots != null)
            {
                for (int i = 0; i < playerInv.slots.Count && remainingToConsume > 0; i++)
                {
                    InventorySlot slot = playerInv.slots[i];
                    if (slot != null && !slot.IsEmpty && slot.item != null &&
                        string.Equals(slot.item.itemId, NightOverdriveEvaluator.DefaultCatalystMaterialId, StringComparison.OrdinalIgnoreCase))
                    {
                        int take = Mathf.Min(slot.quantity, remainingToConsume);
                        slot.quantity -= take;
                        if (slot.quantity <= 0) { slot.item = null; slot.quantity = 0; }
                        remainingToConsume -= take;
                    }
                }
                playerInv.OnInventoryChanged?.Invoke();
            }

            _orchestrator.IsOverdriveNightActive = true;
            SpawnFloatingNotice(Vector3.up * 2f, "BIO-CATALYST OVERDRIVE ARMED! (+15% Enemy Speed, +30% Loot, +25% Gold)", new Color(1f, 0.45f, 0.15f));
            return true;
        }

        public void ResetNight1CutsceneState() => _orchestrator.HasNight1CutscenePlayed = false;

        public void SetSpawnIntervals(float min, float max)
        {
            spawnIntervalMin = Mathf.Clamp(min, 1.0f, 5.0f);
            spawnIntervalMax = Mathf.Clamp(max, spawnIntervalMin, 5.0f);
        }

        public bool CanAcceptIntermissionSkipInput() =>
            _orchestrator.CanAcceptIntermissionSkip(_night1CutsceneWaitingRoutine != null, intermissionCoroutine != null, IntermissionSkipGraceDelay);

        public bool TryConsumeIntermissionSkipBonus(IWalletService wallet = null)
        {
            if (!_orchestrator.TryConsumeIntermissionSkip(_night1CutsceneWaitingRoutine != null, intermissionCoroutine != null, IntermissionSkipGraceDelay))
            {
                return false;
            }

            if (wallet == null) _walletRef.TryResolve(out wallet);
            if (wallet != null) wallet.AddGold(WaveProgressionEngine.SkipIntermissionGoldBonus);
            return true;
        }

        public void SetIntermissionStateForTest(bool active, float elapsedSeconds, bool resetAwardFlag = true) =>
            _orchestrator.SetIntermissionForTest(active, elapsedSeconds, resetAwardFlag);

        private void StopSpawnCoroutine()
        {
            if (spawnCoroutine != null)
            {
                StopCoroutine(spawnCoroutine);
                spawnCoroutine = null;
            }
            _orchestrator.ClearPendingSpawns();
        }

        private void StopIntermissionCoroutine()
        {
            if (intermissionCoroutine != null)
            {
                StopCoroutine(intermissionCoroutine);
                intermissionCoroutine = null;
            }
        }

        private void StopCutsceneWaitingRoutine()
        {
            if (_night1CutsceneWaitingRoutine != null)
            {
                StopCoroutine(_night1CutsceneWaitingRoutine);
                _night1CutsceneWaitingRoutine = null;
            }
        }

        private void HandleDayChanged(int day) => currentDay = day;

        private void HandlePhaseChanged(TimeManager.DayPhase phase)
        {
            if (phase == TimeManager.DayPhase.Night) StartNightBrawl();
            else EndNightBrawl(cleanupRemaining: true);
        }

        private bool ShouldPlayNight1Cutscene()
        {
            if (currentDay != 1 || _orchestrator.HasNight1CutscenePlayed) return false;
            if (_narrativeFactsRef.TryResolve(out INarrativeFactBoard facts) &&
                facts.GetFact(NarrativeFactKey.Night1CutsceneCompleted) > 0)
            {
                _orchestrator.HasNight1CutscenePlayed = true;
                return false;
            }
            return true;
        }

        public void StartNightBrawl()
        {
            if (_orchestrator.IsWaveInProgress) return;

            if (_timeServiceRef.TryResolve(out ITimeService timeService))
            {
                currentDay = timeService.CurrentDay;
            }
            else
            {
                TimeManager tm = ResolveTimeManager();
                if (tm != null) currentDay = tm.currentDay;
            }

            if (currentDay <= 0)
            {
                Debug.Log("[NightBrawlManager] Day 0 is arrival day. Night Brawl is suspended until Day 1.");
                return;
            }

            if (ShouldPlayNight1Cutscene())
            {
                _orchestrator.HasNight1CutscenePlayed = true;
                StopCutsceneWaitingRoutine();
                _night1CutsceneWaitingRoutine = StartCoroutine(RoutinePlayNight1CutsceneThenStartBrawl());
                return;
            }

            BeginNightBrawlActive();
        }

        private IEnumerator RoutinePlayNight1CutsceneThenStartBrawl()
        {
            while (DayTransitionUI.IsAnyTransitionActive) yield return null;
            yield return new WaitForEndOfFrame();

            bool cutsceneFinished = false;
            if (_cutsceneRef.TryResolve(out ICutsceneService cutsceneService))
            {
                cutsceneService.PlayNight1Cutscene(() => cutsceneFinished = true);
            }
            else
            {
                cutsceneFinished = true;
            }

            while (!cutsceneFinished) yield return null;

            _night1CutsceneWaitingRoutine = null;
            BeginNightBrawlActive();
        }

        private void BeginNightBrawlActive()
        {
            EnsureHealthBarManagers();
            EnsureWaveTrackerActive();

            InventoryManagerUI invUI = ResolveInventoryUI();
            if (invUI != null && invUI.playerHotbarContainer != null)
            {
                invUI.playerHotbarContainer.gameObject.SetActive(true);
            }

            _orchestrator.TryStartNight(currentDay);
            SyncWaveFieldsFromOrchestrator();

            GameObject playerObj = ResolvePlayerGameObject();
            InventoryComponent playerInv = playerObj != null ? playerObj.GetComponent<InventoryComponent>() : null;
            FoodAchievementClassifier.CountCarriedFoods(playerInv, out int distinctFoodTypes, out int totalFoods);
            AchievementTelemetryHooks.ReportNightStarted(currentDay, -1f, distinctFoodTypes, totalFoods);

            TimeManager tm = ResolveTimeManager();
            if (tm != null) tm.isNightEncounterCleared = false;

            CombatPhaseTrackerUI tracker = ResolveTrackerUI();
            if (tracker != null) tracker.SetWaveInfo(1, totalWaves);

            StopIntermissionCoroutine();
            intermissionCoroutine = StartCoroutine(RoutineInitialSuspenseDelay());
        }

        private bool HasExitedNightPhase()
        {
            if (_timeServiceRef.TryResolve(out ITimeService timeService) && timeService != null)
            {
                return !timeService.IsNight;
            }
            TimeManager tm = ResolveTimeManager();
            return tm != null && tm.currentPhase != TimeManager.DayPhase.Night;
        }

        private IEnumerator RoutineInitialSuspenseDelay()
        {
            yield return new WaitForSeconds(2.5f);
            intermissionCoroutine = null;
            if (!_orchestrator.IsWaveInProgress || HasExitedNightPhase())
            {
                EndNightBrawl(cleanupRemaining: true);
                yield break;
            }
            SpawnNextWave();
        }

        private void SpawnNextWave()
        {
            activeEnemies.Clear();
            StopSpawnCoroutine();
            _orchestrator.BeginNextWave();
            SyncWaveFieldsFromOrchestrator();
            spawnCoroutine = StartCoroutine(RoutineSpawnWaveStaggered());
        }

        private IEnumerator RoutineSpawnWaveStaggered(bool hasLeadingDelay = false)
        {
            if (_orchestrator.PendingSpawnCount == 0)
            {
                _orchestrator.ClearPendingSpawns();
                spawnCoroutine = null;
                yield break;
            }

            if (hasLeadingDelay)
            {
                yield return new WaitForSeconds(UnityEngine.Random.Range(spawnIntervalMin, spawnIntervalMax));
            }

            while (_orchestrator.PendingSpawnCount > 0)
            {
                if (!_orchestrator.IsWaveInProgress || HasExitedNightPhase())
                {
                    _orchestrator.ClearPendingSpawns();
                    spawnCoroutine = null;
                    if (HasExitedNightPhase()) EndNightBrawl(cleanupRemaining: true);
                    yield break;
                }

                if (_orchestrator.TickSpawnPacing(1f, 0.1f, out EnemyType type))
                {
                    Vector3 spawnPos = CalculateRandomSpawnPoint();
                    EnemyObjectPool pool = ResolveEnemyPool();
                    EnemyBase enemy = pool != null
                        ? pool.Spawn(type, spawnPos)
                        : EnemyPrefabFactory.CreateEnemy(type, spawnPos).GetComponent<EnemyBase>();

                    if (enemy != null)
                    {
                        enemy.isSummonedMinion = false;
                        enemy.ApplyDayScaling(currentDay);
                        if (enemy.isBoss)
                        {
                            enemy.SetBossCoreDropCount(WaveProgressionEngine.GetBossCoreDropCount(currentDay, type));
                        }
                        else if (_orchestrator.TryConsumeEliteSurgeQuota(currentDay, isBoss: false))
                        {
                            enemy.ApplyEliteSurgeModifier();
                        }

                        if (IsOverdriveNightActive)
                        {
                            float speedMult = NightOverdriveEvaluator.GetEnemySpeedMultiplier(true);
                            enemy.moveSpeed *= speedMult;
                            if (enemy.TryGetComponent<NavMeshAgent>(out NavMeshAgent navAgent) && navAgent != null)
                            {
                                navAgent.speed = enemy.moveSpeed;
                            }
                        }

                        activeEnemies.Add(enemy);
                        _orchestrator.RecordEnemySpawned(isSummonedMinion: false);
                        OnEnemySpawned?.Invoke(enemy);
                        if (enemy.isBoss) AchievementTelemetryHooks.ReportBossSpawned(enemy.enemyType.ToString());
                    }

                    if (_orchestrator.PendingSpawnCount > 0)
                    {
                        yield return new WaitForSeconds(UnityEngine.Random.Range(spawnIntervalMin, spawnIntervalMax));
                    }
                }
                else
                {
                    yield return null;
                }
            }

            Debug.Log($"[NightBrawlManager] Day {currentDay} Wave {currentWave} completed staggered spawn: {activeEnemies.Count} enemies.");
            _orchestrator.ClearPendingSpawns();
            spawnCoroutine = null;
        }

        private void HandleWaveStarted(int day, int wave)
        {
            SpawnFloatingNotice(Vector3.up * 2f, $"WAVE {wave} / {totalWaves} INCOMING!", new Color(1f, 0.25f, 0.25f));
            CombatPhaseTrackerUI tracker = ResolveTrackerUI();
            if (tracker != null) tracker.SetWaveInfo(wave, totalWaves);
        }

        private void HandleEnemiesRemainingChanged(int count)
        {
            CombatPhaseTrackerUI tracker = ResolveTrackerUI();
            if (tracker != null) tracker.SetEnemiesRemaining(count);
        }

        private void HandleWaveCompleted(int day, int wave)
        {
            StopSpawnCoroutine();
            AchievementTelemetryHooks.ReportWaveCompleted(wave, totalWaves, -1f);

            if (wave == 1)
            {
                GameObject playerObj = ResolvePlayerGameObject();
                IPlayerVitalsAction vitals = playerObj != null ? playerObj.GetComponent<IPlayerVitalsAction>() : null;
                if (vitals != null) vitals.SetWellRestedActive(false);
            }

            if (_orchestrator.WaveEngine.HasMoreWaves)
            {
                float activeDelay = NightBrawlWaveOrchestrator.EvaluateNextWaveIntermissionDelay(day, wave + 1);
                SpawnFloatingNotice(
                    Vector3.up * 2f,
                    $"Wave {wave} Cleared! Next wave in {Mathf.RoundToInt(activeDelay)}s ([F] / [Enter] Skip +100G)",
                    new Color(0.4f, 0.9f, 0.4f));

                StopIntermissionCoroutine();
                intermissionCoroutine = StartCoroutine(RoutineIntermissionCountdown(activeDelay));
            }
        }

        private IEnumerator RoutineIntermissionCountdown(float initialDelay = -1f)
        {
            float countdown = initialDelay > 0f ? initialDelay : WaveProgressionEngine.NormalIntermissionSeconds;
            _orchestrator.BeginIntermission();
            int lastUpdatedSecond = -1;

            while (countdown > 0f)
            {
                int currentSecond = Mathf.CeilToInt(countdown);
                if (currentSecond != lastUpdatedSecond)
                {
                    lastUpdatedSecond = currentSecond;
                    CombatPhaseTrackerUI tracker = ResolveTrackerUI();
                    if (tracker != null) tracker.SetIntermissionCountdown(currentSecond, currentWave + 1, totalWaves);
                }

                float elapsed = 0f;
                bool skipped = false;
                while (elapsed < 1f)
                {
                    bool storyDialogueBlocking = _storylineQueryRef.TryResolve(out IStorylineQuery storyQuery) &&
                                                 storyQuery.IsBlockingDialogueActive;
                    bool cutsceneBlocking = _cutsceneRef.TryResolve(out ICutsceneService cutsceneSvc) &&
                                            (cutsceneSvc.IsCutscenePlaying || cutsceneSvc.IsBossFocusActive);
                    InventoryManagerUI invUi = ResolveInventoryUI();
                    bool isModalOpen = UIModalHelper.IsSaveUIOpen ||
                                       UIModalHelper.WasUIInputConsumedThisFrame ||
                                       storyDialogueBlocking ||
                                       cutsceneBlocking ||
                                       ResolveHasActiveModal() ||
                                       (invUi != null && invUi.IsAnyInventoryUIRelatedOpen());

                    if (!isModalOpen && _orchestrator.IntermissionElapsedTime >= IntermissionSkipGraceDelay)
                    {
                        UnityEngine.InputSystem.Keyboard kb = UnityEngine.InputSystem.Keyboard.current;
                        if (kb != null && (kb.fKey.wasPressedThisFrame ||
                                           kb.enterKey.wasPressedThisFrame ||
                                           kb.numpadEnterKey.wasPressedThisFrame ||
                                           kb.nKey.wasPressedThisFrame))
                        {
                            skipped = true;
                            break;
                        }
                    }

                    elapsed += Time.deltaTime;
                    _orchestrator.TickIntermission(Time.deltaTime);
                    yield return null;
                }

                if (skipped)
                {
                    if (TryConsumeIntermissionSkipBonus())
                    {
                        SpawnFloatingNotice(
                            Vector3.up * 2f,
                            $"+{WaveProgressionEngine.SkipIntermissionGoldBonus} G (Wave Skip!)",
                            new Color(1f, 0.85f, 0.2f));
                    }
                    break;
                }

                countdown -= 1f;
            }

            _orchestrator.EndIntermission();
            CombatPhaseTrackerUI trackerAfter = ResolveTrackerUI();
            if (trackerAfter != null) trackerAfter.ClearIntermissionCountdown();

            SpawnNextWave();
            intermissionCoroutine = null;
        }

        public void RegisterDynamicEnemy(EnemyBase enemy)
        {
            if (enemy == null || activeEnemies.Contains(enemy)) return;
            enemy.isSummonedMinion = true;
            activeEnemies.Add(enemy);
            _orchestrator.RecordEnemySpawned(isSummonedMinion: true);
            OnEnemySpawned?.Invoke(enemy);
        }

        public static bool IsInsideHouse(Vector3 pos) => NonAllocPhysics.IsInsideHouseBounds(pos);

        public static Vector3 GetNearestOutdoorPosition(Vector3 pos, float margin = 1.5f) =>
            NightBrawlWaveOrchestrator.ComputeNearestOutdoorPosition(pos, margin);

        public static bool IsInsideCompound(Vector3 pos) =>
            NightBrawlWaveOrchestrator.IsInsideCompoundBounds(pos);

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
                RaycastHit hit = _spawnRayHits[i];
                if (hit.collider == null) continue;
                float hitY = hit.point.y;
                if (hitY < minAllowedY || hitY > maxAllowedY) continue;

                float score = Mathf.Abs(hitY - referenceGroundY);
                if (hit.collider is TerrainCollider)
                {
                    if (score < bestTerrainScore) { bestTerrainScore = score; bestTerrainPoint = hit.point; foundTerrain = true; }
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

        public static bool IsSpawnPositionClearOfTreesAndWalls(Vector3 pos)
        {
            int wallLayer = LayerMask.NameToLayer("Wall");
            if (wallLayer < 0) return true;
            int wallMask = 1 << wallLayer;

            int overlapCount = Physics.OverlapCapsuleNonAlloc(
                pos + Vector3.up * 0.45f, pos + Vector3.up * 1.85f, 0.65f, _spawnObstacleHits, wallMask, QueryTriggerInteraction.Ignore);
            if (overlapCount > 0) return false;

            int upHits = Physics.RaycastNonAlloc(pos + Vector3.up * 0.5f, Vector3.up, _spawnRayHits, 8.5f, wallMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < upHits; i++)
            {
                Collider col = _spawnRayHits[i].collider;
                if (col == null) continue;
                string colName = col.name;
                if (colName.IndexOf("Canopy", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    colName.IndexOf("Tree", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    colName.IndexOf("Trunk", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return false;
                }
            }

            return true;
        }

        public Vector3 CalculateRandomSpawnPoint()
        {
            CollectActiveSpawnPoints(_spawnPointsBuffer);
            if (_spawnPointsBuffer.Count == 0) return new Vector3(21.9f, 0.08f, 64.6f);

            int startIndex = UnityEngine.Random.Range(0, _spawnPointsBuffer.Count);
            Vector3 primaryBase = _spawnPointsBuffer[startIndex];
            Vector3 bestGroundFallback = ResolveGroundSafeSpawnPoint(primaryBase, primaryBase.y);

            for (int offset = 0; offset < _spawnPointsBuffer.Count; offset++)
            {
                Vector3 basePoint = _spawnPointsBuffer[(startIndex + offset) % _spawnPointsBuffer.Count];
                for (int attempt = 0; attempt < 9; attempt++)
                {
                    Vector2 scatter = attempt < 8 ? UnityEngine.Random.insideUnitCircle * spawnScatterRadius : Vector2.zero;
                    Vector3 candidate = basePoint + new Vector3(scatter.x, 0f, scatter.y);
                    Vector3 resolved = ResolveGroundSafeSpawnPoint(candidate, basePoint.y);

                    if (Vector2.Distance(new Vector2(resolved.x, resolved.z), new Vector2(basePoint.x, basePoint.z)) > 2.5f)
                    {
                        Vector3 clamped = new Vector3(basePoint.x + scatter.x, basePoint.y, basePoint.z + scatter.y);
                        resolved = ResolveGroundSafeSpawnPoint(clamped, basePoint.y);
                    }

                    if (offset == 0 && attempt == 0) bestGroundFallback = resolved;
                    if (IsSpawnPositionClearOfTreesAndWalls(resolved)) return resolved;
                }
            }

            return bestGroundFallback;
        }

        private void HandleEnemyDied(EnemyBase enemy)
        {
            activeEnemies.Remove(enemy);
            OnEnemyDied?.Invoke(enemy);
            _orchestrator.RecordEnemyDefeated(enemy != null && enemy.isSummonedMinion);
        }

        private void HandleAllWavesCleared(int day)
        {
            StopSpawnCoroutine();
            _orchestrator.CompleteAllWavesForNight();
            AchievementTelemetryHooks.ReportNightSurvived(day, totalWaves);

            if (EnemyDayScalingEvaluator.IsHarvestMoonDay(day) &&
                _farmingRef.TryResolve(out IFarmingService farming))
            {
                farming.SetHarvestMoonNextDay(true);
            }

            TimeManager tm = ResolveTimeManager();
            if (tm != null) tm.isNightEncounterCleared = true;

            SpawnFloatingNotice(Vector3.up * 2.2f, "NIGHT BRAWL CLEARED! Sleep in bed to start the next day.", new Color(0.2f, 0.95f, 0.4f));

            CombatPhaseTrackerUI tracker = ResolveTrackerUI();
            if (tracker != null) tracker.SetEnemiesRemaining(0);

            Debug.Log("[NightBrawlManager] All night brawl waves cleared! Next day transition ready.");
        }

        private static void SafeDestroyObject(GameObject go) => RuntimeUnityHelpers.SafeDestroy(go);

        private void RefreshAllBedLabels()
        {
            MonoBehaviour[] allBehaviours = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < allBehaviours.Length; i++)
            {
                if (allBehaviours[i] is IBedInteractable bed) bed.UpdateLabel();
            }
        }

        public void RestoreNightBrawlState(
            int day,
            int wave,
            int total,
            bool isCleared,
            bool isBrawlActive,
            List<FeaturesSaveSystem.SavedEnemyData> savedEnemies,
            List<int> pendingEnemyTypes = null)
        {
            StopIntermissionCoroutine();
            StopSpawnCoroutine();

            EnemyObjectPool pool = ResolveEnemyPool();
            for (int i = 0; i < activeEnemies.Count; i++)
            {
                EnemyBase enemy = activeEnemies[i];
                if (enemy == null) continue;
                if (pool != null) pool.ReturnToPool(enemy);
                else SafeDestroyObject(enemy.gameObject);
            }
            activeEnemies.Clear();

            EnemyBase[] allEnemies = FindObjectsByType<EnemyBase>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < allEnemies.Length; i++)
            {
                if (allEnemies[i] != null) SafeDestroyObject(allEnemies[i].gameObject);
            }

            Projectiles.CombatProjectilePool projPool = ResolveProjectilePool();
            if (projPool != null) projPool.ReturnAll();

            Projectiles.CombatProjectile[] projectiles = FindObjectsByType<Projectiles.CombatProjectile>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < projectiles.Length; i++)
            {
                if (projectiles[i] != null) projectiles[i].Despawn();
            }

            WorldItemPickup[] pickups = FindObjectsByType<WorldItemPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < pickups.Length; i++)
            {
                if (pickups[i] != null) SafeDestroyObject(pickups[i].gameObject);
            }

            UI.EnemyHealthBarManager enemyHpBar = ResolveEnemyHealthBarManager();
            if (enemyHpBar != null) enemyHpBar.ReleaseAllBars();
            UI.BossHealthBarManager bossHpBar = ResolveBossHealthBarManager();
            if (bossHpBar != null) bossHpBar.ClearAllBosses();

            totalWaves = total > 0 ? total : WaveProgressionEngine.GetTotalWavesForDay(day);
            currentDay = day;
            currentWave = wave;

            TimeManager tm = ResolveTimeManager();
            bool isDay = tm != null && tm.currentPhase == TimeManager.DayPhase.Day;
            bool hasSavedEnemies = savedEnemies != null && savedEnemies.Count > 0;
            bool isEncounterDone = isCleared || (currentWave >= totalWaves && !hasSavedEnemies && currentWave > 0);

            if (isDay || isEncounterDone)
            {
                _orchestrator.RestoreState(day, wave, totalWaves, 0, markWaveActive: false);
                SyncWaveFieldsFromOrchestrator();
                if (tm != null) tm.isNightEncounterCleared = isEncounterDone;

                CombatPhaseTrackerUI tracker = ResolveTrackerUI();
                if (tracker != null)
                {
                    tracker.SetEnemiesRemaining(0);
                    if (isEncounterDone) tracker.SetWaveInfo(totalWaves, totalWaves);
                }

                RefreshAllBedLabels();
                return;
            }

            EnsureHealthBarManagers();
            if (tm != null) tm.isNightEncounterCleared = false;

            if (hasSavedEnemies)
            {
                currentWave = Mathf.Max(1, wave);
                var remainingToSpawn = new List<EnemyType>(8);
                if (pendingEnemyTypes != null && pendingEnemyTypes.Count > 0)
                {
                    for (int i = 0; i < pendingEnemyTypes.Count; i++) remainingToSpawn.Add((EnemyType)pendingEnemyTypes[i]);
                }
                else if (pendingEnemyTypes == null && savedEnemies.Count == 1 && !WaveProgressionEngine.IsBossType((EnemyType)savedEnemies[0].enemyType))
                {
                    List<EnemyType> fullSchedule = WaveProgressionEngine.GetEnemiesScheduleForDayAndWave(currentDay, currentWave);
                    if (fullSchedule != null && fullSchedule.Count > 1)
                    {
                        fullSchedule.Remove((EnemyType)savedEnemies[0].enemyType);
                        remainingToSpawn.AddRange(fullSchedule);
                    }
                }

                int totalRemainingInWave = savedEnemies.Count + remainingToSpawn.Count;
                _orchestrator.RestoreState(currentDay, currentWave, totalWaves, totalRemainingInWave, markWaveActive: true);

                for (int i = 0; i < savedEnemies.Count; i++)
                {
                    FeaturesSaveSystem.SavedEnemyData se = savedEnemies[i];
                    GameObject go = EnemyPrefabFactory.CreateEnemy((EnemyType)se.enemyType, new Vector3(se.posX, se.posY, se.posZ));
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

                if (remainingToSpawn.Count > 0)
                {
                    _orchestrator.LoadPendingSpawns(remainingToSpawn);
                    spawnCoroutine = StartCoroutine(RoutineSpawnWaveStaggered(hasLeadingDelay: true));
                }

                CombatPhaseTrackerUI tracker = ResolveTrackerUI();
                if (tracker != null)
                {
                    tracker.SetWaveInfo(currentWave, totalWaves);
                    tracker.SetEnemiesRemaining(totalRemainingInWave);
                }
            }
            else if (isBrawlActive && currentWave > 0 && currentWave < totalWaves)
            {
                _orchestrator.RestoreState(currentDay, currentWave, totalWaves, 0, markWaveActive: true);
                CombatPhaseTrackerUI tracker = ResolveTrackerUI();
                if (tracker != null)
                {
                    tracker.SetWaveInfo(currentWave, totalWaves);
                    tracker.SetEnemiesRemaining(0);
                }
                intermissionCoroutine = StartCoroutine(RoutineIntermissionCountdown(
                    NightBrawlWaveOrchestrator.EvaluateNextWaveIntermissionDelay(currentDay, currentWave + 1)));
            }
            else
            {
                _orchestrator.RestoreState(currentDay, 0, totalWaves, 0, markWaveActive: false);
                StartNightBrawl();
            }

            RefreshAllBedLabels();
        }

        public void AbortBrawl() => EndNightBrawl(cleanupRemaining: true);

        public void EndNightBrawl(bool cleanupRemaining)
        {
            StopCutsceneWaitingRoutine();
            StopIntermissionCoroutine();
            StopSpawnCoroutine();
            _orchestrator.ResetForDawnOrAbort();

            if (!cleanupRemaining) return;

            ClearActiveAndSceneEnemies();
        }

        private void ClearActiveAndSceneEnemies()
        {
            EnemyObjectPool pool = ResolveEnemyPool();
            for (int i = 0; i < activeEnemies.Count; i++)
            {
                EnemyBase enemy = activeEnemies[i];
                if (enemy == null) continue;
                if (pool != null) pool.ReturnToPool(enemy);
                else RuntimeUnityHelpers.SafeDestroy(enemy.gameObject);
            }
            activeEnemies.Clear();

            EnemyBase[] allEnemies = FindObjectsByType<EnemyBase>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < allEnemies.Length; i++)
            {
                if (allEnemies[i] != null) RuntimeUnityHelpers.SafeDestroy(allEnemies[i].gameObject);
            }
        }

        private static void EnsureCanvasManager<T>(Transform canvasTransform, string goName, T existing) where T : Component
        {
            if (existing == null)
            {
                var mgrObj = new GameObject(goName, typeof(T));
                mgrObj.transform.SetParent(canvasTransform, false);
            }
            else if (existing.transform.parent != canvasTransform)
            {
                existing.transform.SetParent(canvasTransform, false);
            }
        }

        private void EnsureHealthBarManagers()
        {
            Canvas targetCanvas = CanvasHelper.ResolveMainUICanvas();
            if (targetCanvas == null) return;

            EnsureCanvasManager(targetCanvas.transform, "EnemyHealthBarManager", ResolveEnemyHealthBarManager());
            EnsureCanvasManager(targetCanvas.transform, "BossHealthBarManager", ResolveBossHealthBarManager());
        }

        private void EnsureWaveTrackerActive()
        {
            Canvas targetCanvas = CanvasHelper.ResolveMainUICanvas();
            if (targetCanvas == null) return;
            Transform tracker = targetCanvas.transform.Find("HUD_NightBrawlWaveTracker");
            if (tracker != null && !tracker.gameObject.activeSelf) tracker.gameObject.SetActive(true);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.35f, 0.1f, 0.85f);
            CollectActiveSpawnPoints(_spawnPointsBuffer);
            for (int i = 0; i < _spawnPointsBuffer.Count; i++)
            {
                Gizmos.DrawWireSphere(_spawnPointsBuffer[i], spawnScatterRadius);
                Gizmos.DrawSphere(_spawnPointsBuffer[i], 0.35f);
            }
        }
    }
}
