using System.Collections.Generic;
using UnityEngine;

namespace FeaturesFarming
{
    /// <summary>
    /// Central farming system manager.
    /// Controls all farmland plots and synchronizes crop lifecycle with TimeManager.
    /// </summary>
    public class FarmingManager : MonoBehaviour, FarmBeware.Core.Runtime.IFarmingService
    {
        public static FarmingManager Instance { get; private set; }
        public static bool HasInstance => Instance != null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Instance = null;
        }

        [Header("Farmland Plot Registry")]
        [SerializeField] private List<FarmlandTile> farmTiles = new List<FarmlandTile>();
        public IReadOnlyList<FarmlandTile> FarmTiles
        {
            get
            {
                EnsureFarmTilesInitialized();
                return farmTiles;
            }
        }

        private TimeManager _subscribedTimeManager;
        private bool _hasBootstrappedTiles;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            FarmBeware.Core.Runtime.ServiceLocator.Register<FarmBeware.Core.Runtime.IFarmingService>(this);
        }

        private void OnEnable()
        {
            _subscribedTimeManager = TimeManager.Instance;
            if (_subscribedTimeManager != null)
            {
                _subscribedTimeManager.OnDayChanged -= HandleDayChanged;
                _subscribedTimeManager.OnDayChanged += HandleDayChanged;
                _subscribedTimeManager.OnPhaseChanged -= HandlePhaseChanged;
                _subscribedTimeManager.OnPhaseChanged += HandlePhaseChanged;
            }
        }

        private void OnDisable()
        {
            if (_subscribedTimeManager != null)
            {
                _subscribedTimeManager.OnDayChanged -= HandleDayChanged;
                _subscribedTimeManager.OnPhaseChanged -= HandlePhaseChanged;
                _subscribedTimeManager = null;
            }
        }

        private void OnDestroy()
        {
            if (_subscribedTimeManager != null)
            {
                _subscribedTimeManager.OnDayChanged -= HandleDayChanged;
                _subscribedTimeManager.OnPhaseChanged -= HandlePhaseChanged;
                _subscribedTimeManager = null;
            }

            if (Instance == this)
            {
                if (ReferenceEquals(FarmBeware.Core.Runtime.ServiceLocator.Resolve<FarmBeware.Core.Runtime.IFarmingService>(), this))
                {
                    FarmBeware.Core.Runtime.ServiceLocator.Unregister<FarmBeware.Core.Runtime.IFarmingService>();
                }
                Instance = null;
            }
        }

        private void HandlePhaseChanged(TimeManager.DayPhase newPhase)
        {
            EnsureFarmTilesInitialized();
            Debug.Log($"[FarmingManager] Phase changed to {newPhase}. Updating farm tiles...");
            foreach (var tile in farmTiles)
            {
                if (tile != null)
                {
                    tile.UpdateLabelText(null);
                }
            }
        }

        private void Start()
        {
            EnsureFarmTilesInitialized();
        }

        private void EnsureFarmTilesInitialized()
        {
            if (_hasBootstrappedTiles)
            {
                return;
            }

            RefreshFarmTiles();
        }

        public void RefreshFarmTiles()
        {
            farmTiles.Clear();
            var found = FindObjectsByType<FarmlandTile>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            farmTiles.AddRange(found);
            _hasBootstrappedTiles = true;
            Debug.Log($"[FarmingManager] Registered {farmTiles.Count} active farmland plots.");
        }

        private void HandleDayChanged(int newDay)
        {
            EnsureFarmTilesInitialized();
            Debug.Log($"[FarmingManager] New day {newDay}! Updating all farmland plots...");
            foreach (var tile in farmTiles)
            {
                if (tile != null)
                {
                    tile.AdvanceDay();
                }
            }
        }

        public void RegisterTile(FarmlandTile tile)
        {
            if (tile != null && !farmTiles.Contains(tile))
            {
                farmTiles.Add(tile);
            }
        }

        public void UnregisterTile(FarmlandTile tile)
        {
            if (tile != null && farmTiles.Contains(tile))
            {
                farmTiles.Remove(tile);
            }
        }

        public int UnlockedPlotCount => FarmlandExpansionManager.Instance != null ? FarmlandExpansionManager.Instance.UnlockedPlotCount : 6;
        public int MaxPlotCount => FarmlandExpansionManager.MaxPlotCount;
        public bool IsFullyExpanded => FarmlandExpansionManager.Instance != null ? FarmlandExpansionManager.Instance.IsFullyExpanded : false;
        public bool TryExpandPlots(FarmBeware.Core.Runtime.IWalletService wallet) => FarmlandExpansionManager.Instance != null && FarmlandExpansionManager.Instance.TryExpand(wallet);
        public void SetHarvestMoonNextDay(bool active)
        {
            if (FarmlandExpansionManager.Instance != null)
            {
                FarmlandExpansionManager.Instance.SetHarvestMoonNextDay(active);
            }
        }

        public bool HasCropsAboutToRipen(float thresholdSeconds, out string cropSummary)
        {
            EnsureFarmTilesInitialized();
            cropSummary = string.Empty;
            int ripeningCount = 0;
            float minRemaining = float.MaxValue;
            string cropName = "Crops";

            foreach (var tile in farmTiles)
            {
                if (tile == null) continue;
                if (tile.CurrentState == TileState.ReadyToHarvest)
                {
                    ripeningCount++;
                    minRemaining = 0f;
                    if (tile.PlantedSeed != null) cropName = tile.PlantedSeed.itemName;
                }
                else if (tile.CurrentState == TileState.PlantedWatered)
                {
                    float rem = tile.GrowthDuration - tile.CurrentTimer;
                    if (rem <= thresholdSeconds && rem > 0f)
                    {
                        ripeningCount++;
                        if (rem < minRemaining)
                        {
                            minRemaining = rem;
                            if (tile.PlantedSeed != null) cropName = tile.PlantedSeed.itemName;
                        }
                    }
                }
            }

            if (ripeningCount > 0)
            {
                string timeStr = minRemaining <= 1f ? "Ready to Harvest!" : $"ripening in {Mathf.CeilToInt(minRemaining)}s";
                cropSummary = $"{ripeningCount}x {cropName} ({timeStr})";
                return true;
            }

            return false;
        }
    }
}
