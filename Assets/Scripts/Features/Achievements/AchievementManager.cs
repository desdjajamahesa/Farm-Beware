using System;
using UnityEngine;
using FarmBeware.Core.Runtime;
using FeaturesAchievements.Core;

namespace FeaturesAchievements
{
    /// <summary>
    /// Thin MonoBehaviour Adapter hosting the Pure-C# AchievementEngine,
    /// registering IAchievementService in ServiceLocator, and exposing persistence hooks.
    /// </summary>
    [DisallowMultipleComponent]
    public class AchievementManager : MonoBehaviour, IAchievementService
    {
        private static AchievementManager _instance;
        private static Action _activeUnsubscribeAction;
        private static bool _isQuitting;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _activeUnsubscribeAction?.Invoke();
            _activeUnsubscribeAction = null;
            _instance = null;
            _isQuitting = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            if (_isQuitting || !Application.isPlaying) return;
            if (_instance == null)
            {
                var existing = FindFirstObjectByType<AchievementManager>(FindObjectsInactive.Include);
                if (existing != null)
                {
                    existing.EnsureInitialized();
                }
                else
                {
                    var go = new GameObject("AchievementManager");
                    go.AddComponent<AchievementManager>();
                }
            }
        }

        public static AchievementManager Instance
        {
            get
            {
                if (!Application.isPlaying) _isQuitting = false;
                else if (_isQuitting) return null;

                if (_instance == null)
                {
                    var found = FindObjectsByType<AchievementManager>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                    if (found != null && found.Length > 0)
                    {
                        _instance = found[0];
                        _instance.EnsureInitialized();
                    }
                    else if (Application.isPlaying)
                    {
                        var go = new GameObject("AchievementManager");
                        _instance = go.AddComponent<AchievementManager>();
                    }
                }
                return _instance;
            }
            private set => _instance = value;
        }

        private readonly AchievementEngine _engine = new AchievementEngine();
        private bool _isInitialized;
        private bool _hooksSubscribed;

        public AchievementEngine Engine => _engine;
        public int TotalCount => _engine.TotalCount;
        public int UnlockedCount => _engine.UnlockedCount;

        public event Action<string> OnAchievementUnlocked;
        public event Action<AchievementDefinition> OnAchievementDefinitionUnlocked;
        public event Action OnAchievementsChanged;

        public void EnsureInitialized()
        {
            if (_isInitialized)
            {
                if (_instance == this) SubscribeTelemetryHooks();
                return;
            }
            if (_instance != null && _instance != this) return;

            _instance = this;
            _isInitialized = true;
            _engine.OnAchievementUnlocked -= HandleEngineUnlocked;
            _engine.OnAchievementUnlocked += HandleEngineUnlocked;
            _engine.OnStateChanged -= HandleEngineStateChanged;
            _engine.OnStateChanged += HandleEngineStateChanged;
            SubscribeTelemetryHooks();
            ServiceLocator.Register<IAchievementService>(this);
        }

        private void OnEnable()
        {
            if (_isInitialized)
            {
                SubscribeTelemetryHooks();
            }
        }

        private void OnDisable()
        {
            UnsubscribeTelemetryHooks();
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                if (Application.isPlaying)
                    Destroy(this);
                else
                    DestroyImmediate(this);
                return;
            }

            EnsureInitialized();
            if (transform.parent == null && Application.isPlaying)
            {
                DontDestroyOnLoad(gameObject);
            }
        }

        private void OnApplicationQuit()
        {
            _isQuitting = true;
        }

        private void Start()
        {
            ClaimPendingRewards();
        }

        private void OnDestroy()
        {
            UnsubscribeTelemetryHooks();
            _engine.OnAchievementUnlocked -= HandleEngineUnlocked;
            _engine.OnStateChanged -= HandleEngineStateChanged;

            if (_instance == this)
            {
                _instance = null;
                _isInitialized = false;
                ServiceLocator.Unregister<IAchievementService>();
            }
        }

        public bool IsUnlocked(string achievementId) => _engine.IsUnlocked(achievementId);

        public int GetProgress(string achievementId) => _engine.GetProgress(achievementId);

        public bool IsCosmeticUnlocked(string cosmeticId) => _engine.IsCosmeticUnlocked(cosmeticId);

        public AchievementSavePayload ExportSavePayload() => _engine.ExportSavePayload();

        public void ImportSavePayload(AchievementSavePayload payload) => _engine.ImportSavePayload(payload);

        public void ResetAchievements() => _engine.Reset();

        public void ClaimPendingRewards()
        {
            var wallet = ServiceLocator.Resolve<IWalletService>();
            if (wallet == null) return;

            var all = AchievementDatabase.All;
            for (int i = 0; i < all.Count; i++)
            {
                var def = all[i];
                if (_engine.IsUnlocked(def.Id) && !_engine.IsRewardClaimed(def.Id))
                {
                    if (_engine.TryMarkRewardClaimed(def.Id, out int gold, out _))
                    {
                        if (gold > 0)
                        {
                            wallet.AddGold(gold);
                        }
                    }
                }
            }
        }

        private void HandleEngineUnlocked(AchievementDefinition definition)
        {
            if (definition == null) return;

            if (!string.IsNullOrEmpty(definition.RewardCosmeticId))
            {
                if (_engine.UnlockCosmetic(definition.RewardCosmeticId))
                {
                    AchievementTelemetryHooks.ReportCosmeticUnlocked(definition.RewardCosmeticId);
                }
            }

            if (definition.RewardGold > 0)
            {
                var wallet = ServiceLocator.Resolve<IWalletService>();
                if (wallet != null && _engine.TryMarkRewardClaimed(definition.Id, out int rewardGold, out _))
                {
                    wallet.AddGold(rewardGold);
                    Debug.Log($"[AchievementManager] Paid reward +{rewardGold:N0} Gold for '{definition.Title}'.");
                }
            }
            else
            {
                _engine.TryMarkRewardClaimed(definition.Id, out _, out _);
            }

            Debug.Log($"[AchievementManager] Unlocked: {definition.Title} ({definition.Id})");
            OnAchievementDefinitionUnlocked?.Invoke(definition);
            OnAchievementUnlocked?.Invoke(definition.Id);
        }

        private void HandleEngineStateChanged()
        {
            OnAchievementsChanged?.Invoke();
        }

        public void ReleaseForTests()
        {
            UnsubscribeTelemetryHooks();
            _engine.OnAchievementUnlocked -= HandleEngineUnlocked;
            _engine.OnStateChanged -= HandleEngineStateChanged;
            if (_instance == this)
            {
                _instance = null;
                _isInitialized = false;
            }
        }

        private void SubscribeTelemetryHooks()
        {
            if (_hooksSubscribed) return;

            // Ensure any previous/leaked instance (e.g., EditMode DestroyImmediate without OnDestroy) is unsubscribed first
            if (_activeUnsubscribeAction != null && _activeUnsubscribeAction != (Action)UnsubscribeTelemetryHooks)
            {
                _activeUnsubscribeAction.Invoke();
            }

            _hooksSubscribed = true;
            _activeUnsubscribeAction = UnsubscribeTelemetryHooks;

            AchievementTelemetryHooks.OnCropHarvested += _engine.RecordCropHarvested;
            AchievementTelemetryHooks.OnFarmingActivity += _engine.RecordFarmingActivity;
            AchievementTelemetryHooks.OnCropSold += _engine.RecordCropSold;
            AchievementTelemetryHooks.OnGoldEarned += _engine.RecordGoldEarned;
            AchievementTelemetryHooks.OnGoldBalanceChanged += _engine.RecordGoldBalanceChanged;
            AchievementTelemetryHooks.OnUpgradeGoldSpent += _engine.RecordUpgradeGoldSpent;
            AchievementTelemetryHooks.OnDishCooked += HandleDishCookedHook;
            AchievementTelemetryHooks.OnFoodConsumed += _engine.RecordFoodConsumed;
            AchievementTelemetryHooks.OnFoodRestoredHealth += _engine.RecordFoodRestoredHealth;
            AchievementTelemetryHooks.OnEnemyDefeated += _engine.RecordEnemyDefeated;
            AchievementTelemetryHooks.OnPlayerDodgedAttack += _engine.RecordPlayerDodgedAttack;
            AchievementTelemetryHooks.OnPlayerDamaged += _engine.RecordPlayerDamaged;
            AchievementTelemetryHooks.OnPlayerHealthSnapshot += _engine.UpdatePlayerHealthSnapshot;
            AchievementTelemetryHooks.OnPlayerDied += _engine.RecordPlayerDied;
            AchievementTelemetryHooks.OnBossSpawned += _engine.RecordBossSpawned;
            AchievementTelemetryHooks.OnBossStaggered += _engine.RecordBossStaggered;
            AchievementTelemetryHooks.OnWaveCompleted += _engine.RecordWaveCompleted;
            AchievementTelemetryHooks.OnNightStarted += _engine.RecordNightStarted;
            AchievementTelemetryHooks.OnNightSurvived += _engine.RecordNightSurvived;
            AchievementTelemetryHooks.OnDayChanged += _engine.RecordDayChanged;
            AchievementTelemetryHooks.OnDaySkippedToNight += _engine.RecordDaySkippedToNight;
            AchievementTelemetryHooks.OnEquipmentUpgraded += _engine.RecordEquipmentUpgraded;
        }

        private void UnsubscribeTelemetryHooks()
        {
            if (!_hooksSubscribed) return;
            _hooksSubscribed = false;
            if (_activeUnsubscribeAction == (Action)UnsubscribeTelemetryHooks)
            {
                _activeUnsubscribeAction = null;
            }

            AchievementTelemetryHooks.OnCropHarvested -= _engine.RecordCropHarvested;
            AchievementTelemetryHooks.OnFarmingActivity -= _engine.RecordFarmingActivity;
            AchievementTelemetryHooks.OnCropSold -= _engine.RecordCropSold;
            AchievementTelemetryHooks.OnGoldEarned -= _engine.RecordGoldEarned;
            AchievementTelemetryHooks.OnGoldBalanceChanged -= _engine.RecordGoldBalanceChanged;
            AchievementTelemetryHooks.OnUpgradeGoldSpent -= _engine.RecordUpgradeGoldSpent;
            AchievementTelemetryHooks.OnDishCooked -= HandleDishCookedHook;
            AchievementTelemetryHooks.OnFoodConsumed -= _engine.RecordFoodConsumed;
            AchievementTelemetryHooks.OnFoodRestoredHealth -= _engine.RecordFoodRestoredHealth;
            AchievementTelemetryHooks.OnEnemyDefeated -= _engine.RecordEnemyDefeated;
            AchievementTelemetryHooks.OnPlayerDodgedAttack -= _engine.RecordPlayerDodgedAttack;
            AchievementTelemetryHooks.OnPlayerDamaged -= _engine.RecordPlayerDamaged;
            AchievementTelemetryHooks.OnPlayerHealthSnapshot -= _engine.UpdatePlayerHealthSnapshot;
            AchievementTelemetryHooks.OnPlayerDied -= _engine.RecordPlayerDied;
            AchievementTelemetryHooks.OnBossSpawned -= _engine.RecordBossSpawned;
            AchievementTelemetryHooks.OnBossStaggered -= _engine.RecordBossStaggered;
            AchievementTelemetryHooks.OnWaveCompleted -= _engine.RecordWaveCompleted;
            AchievementTelemetryHooks.OnNightStarted -= _engine.RecordNightStarted;
            AchievementTelemetryHooks.OnNightSurvived -= _engine.RecordNightSurvived;
            AchievementTelemetryHooks.OnDayChanged -= _engine.RecordDayChanged;
            AchievementTelemetryHooks.OnDaySkippedToNight -= _engine.RecordDaySkippedToNight;
            AchievementTelemetryHooks.OnEquipmentUpgraded -= _engine.RecordEquipmentUpgraded;
        }

        private void HandleDishCookedHook(bool isBattleFood, int count)
        {
            _engine.RecordDishCooked(isBattleFood, count);
        }
    }
}
