using System;
using UnityEngine;
using FarmBeware.Core.Runtime;

namespace FeaturesFarming
{
    /// <summary>
    /// Manages farmland plot capacity progression, land deeds, and locked plot gating.
    /// Default Day 1 campaign begins with 6 arable plots (FarmlandPlot_1..6).
    /// Additional plots are unlocked in pairs (+2 plots for 2,500 G) up to the 16-plot maximum.
    /// </summary>
    [DisallowMultipleComponent]
    public class FarmlandExpansionManager : MonoBehaviour
    {
        public static FarmlandExpansionManager Instance { get; set; }

        public const int InitialPlotCount = 6;
        public const int MaxPlotCount = 16;
        public const int PlotsPerExpansion = 2;
        public const int ExpansionCostGold = 8000;

        [Header("Farmland Plot Progression")]
        [Range(InitialPlotCount, MaxPlotCount)]
        [SerializeField] private int unlockedPlotCount = InitialPlotCount;

        [Header("V0.4 Harvest Moon State")]
        [SerializeField] private bool isHarvestMoonNextDay = false;
        [SerializeField] private bool isHarvestMoonActiveToday = false;

        [Header("Farming Hoe Upgrade (Lv.1-3)")]
        [Range(1, HomesteadLogisticsEvaluator.MaxHoeLevel)]
        [SerializeField] private int hoeLevel = 1;

        public int UnlockedPlotCount => unlockedPlotCount;
        public int HoeLevel => hoeLevel;
        public bool IsFullyExpanded => unlockedPlotCount >= MaxPlotCount;
        public int NextExpansionCost => HomesteadLogisticsEvaluator.GetLandExpansionCost(unlockedPlotCount);
        public bool IsHarvestMoonNextDay => isHarvestMoonNextDay;
        public bool IsHarvestMoonActiveToday => isHarvestMoonActiveToday;

        public void SetHarvestMoonNextDay(bool active) => isHarvestMoonNextDay = active;

        public void SetHarvestMoonState(bool activeToday, bool nextDay)
        {
            isHarvestMoonActiveToday = activeToday;
            isHarvestMoonNextDay = nextDay;
        }

        public void AdvanceHarvestMoonDay()
        {
            isHarvestMoonActiveToday = isHarvestMoonNextDay;
            isHarvestMoonNextDay = false;
        }

        public event Action<int> OnPlotsExpanded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoInitialize()
        {
            if (Instance == null)
            {
                var existing = UnityEngine.Object.FindFirstObjectByType<FarmlandExpansionManager>(
                    UnityEngine.FindObjectsInactive.Include);
                if (existing != null)
                {
                    Instance = existing;
                }
                else
                {
                    var go = new GameObject("FarmlandExpansionManager");
                    Instance = go.AddComponent<FarmlandExpansionManager>();
                    UnityEngine.Object.DontDestroyOnLoad(go);
                }
            }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                if (Application.isPlaying)
                {
                    Destroy(gameObject);
                    return;
                }
            }

            Instance = this;
            RefreshAllPlots();
        }

        private void OnEnable()
        {
            FeaturesTime.DayNightTimeManager.OnAnyDayTransitioned -= HandleDayTransitioned;
            FeaturesTime.DayNightTimeManager.OnAnyDayTransitioned += HandleDayTransitioned;
        }

        private void OnDisable()
        {
            FeaturesTime.DayNightTimeManager.OnAnyDayTransitioned -= HandleDayTransitioned;
        }

        private void HandleDayTransitioned(int newDay)
        {
            if (newDay <= 0)
                SetHarvestMoonState(false, false);
            else
                AdvanceHarvestMoonDay();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        /// <summary>
        /// Parses plot index number from GameObject name (e.g. 'FarmlandPlot_10' -> 10).
        /// </summary>
        public static int ParsePlotIndex(string tileName)
        {
            if (string.IsNullOrEmpty(tileName)) return 1;

            int lastUnderscore = tileName.LastIndexOf('_');
            if (lastUnderscore >= 0 && lastUnderscore < tileName.Length - 1)
            {
                string suffix = tileName.Substring(lastUnderscore + 1);
                if (int.TryParse(suffix, out int idx))
                {
                    return idx;
                }
            }

            return 1;
        }

        /// <summary>
        /// Returns whether a plot index is within the currently unlocked capacity.
        /// </summary>
        public bool IsPlotUnlocked(int plotIndex)
        {
            if (plotIndex <= 0) return true;
            return plotIndex <= unlockedPlotCount;
        }

        public bool CanExpand(IWalletService wallet = null)
        {
            if (IsFullyExpanded) return false;
            int cost = NextExpansionCost;
            if (cost <= 0) return false;
            if (wallet == null) wallet = ServiceLocator.Resolve<IWalletService>();
            return wallet != null && wallet.CanAfford(cost);
        }

        /// <summary>
        /// Attempts to purchase the next 2-plot expansion deed using progressive V0.4 pricing (8k/20k/45k/85k/140k G).
        /// </summary>
        public bool TryExpand(IWalletService wallet = null)
        {
            if (IsFullyExpanded)
            {
                Debug.LogWarning("[FarmlandExpansionManager] Farmland is already fully expanded to 16 plots!");
                return false;
            }

            if (wallet == null)
            {
                wallet = ServiceLocator.Resolve<IWalletService>();
            }

            int cost = NextExpansionCost;
            if (wallet == null || cost <= 0 || !wallet.CanAfford(cost))
            {
                Debug.LogWarning($"[FarmlandExpansionManager] Insufficient gold ({cost:N0} G required) to purchase Land Expansion Deed!");
                return false;
            }

            if (!wallet.SpendGold(cost))
            {
                return false;
            }
            FarmBeware.Core.Runtime.AchievementTelemetryHooks.ReportUpgradeGoldSpent(cost);

            unlockedPlotCount = Mathf.Min(MaxPlotCount, unlockedPlotCount + PlotsPerExpansion);
            RefreshAllPlots();
            OnPlotsExpanded?.Invoke(unlockedPlotCount);
            FarmBeware.Core.Runtime.AchievementTelemetryHooks.ReportFarmlandPlotsExpanded(unlockedPlotCount);

            var player = GameObject.FindWithTag("Player");
            if (player == null) player = GameObject.Find("Player");
            var spawnPos = player != null ? player.transform.position + Vector3.up * 1.5f : Vector3.zero;
            ServiceLocator.Resolve<IFloatingTextService>()?.SpawnText(
                spawnPos,
                $"Farmland Expanded! ({unlockedPlotCount}/16 Plots Active)",
                new Color(0.25f, 0.95f, 0.45f));

            Debug.Log($"[FarmlandExpansionManager] Successfully expanded farmland capacity to {unlockedPlotCount}/16 plots!");
            return true;
        }

        /// <summary>
        /// Overwrites unlocked plot count (e.g. from save data or test fixture).
        /// </summary>
        public void SetUnlockedPlotCount(int count)
        {
            unlockedPlotCount = Mathf.Clamp(count, InitialPlotCount, MaxPlotCount);
            RefreshAllPlots();
            OnPlotsExpanded?.Invoke(unlockedPlotCount);
        }

        public void SetHoeLevel(int level)
        {
            hoeLevel = Mathf.Clamp(level, 1, HomesteadLogisticsEvaluator.MaxHoeLevel);
        }

        public bool TryUpgradeHoe(IWalletService wallet = null)
        {
            if (hoeLevel >= HomesteadLogisticsEvaluator.MaxHoeLevel) return false;
            int cost = HomesteadLogisticsEvaluator.GetHoeUpgradeCost(hoeLevel);
            if (wallet == null) wallet = ServiceLocator.Resolve<IWalletService>();
            if (wallet == null || cost <= 0 || !wallet.SpendGold(cost)) return false;

            AchievementTelemetryHooks.ReportUpgradeGoldSpent(cost);
            SetHoeLevel(hoeLevel + 1);
            return true;
        }

        /// <summary>
        /// Resynchronizes all FarmlandTile instances in the scene with the current unlocked count.
        /// </summary>
        public void RefreshAllPlots()
        {
            var tiles = UnityEngine.Object.FindObjectsByType<FarmlandTile>(
                UnityEngine.FindObjectsInactive.Include, UnityEngine.FindObjectsSortMode.None);

            if (tiles != null)
            {
                for (int i = 0; i < tiles.Length; i++)
                {
                    if (tiles[i] != null)
                    {
                        tiles[i].RefreshLockState();
                    }
                }
            }
        }
    }
}
