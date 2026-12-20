using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using FarmBeware.Core.Runtime;

namespace FeaturesEconomy
{
    /// <summary>
    /// Central manager for daily market rates and morning financial summary.
    /// Manages randomized daily per-unit clean crop prices balanced around 1-3 drops/plot (avg 2.0):
    /// Sweet Potato: 375-500G/unit (avg 750-1000G/plot), Taro & Corn: 700-900G/unit (avg 1400-1800G/plot),
    /// and logs operational metrics (monsters slain, crops harvested/sold, gold earned) for the Daily Morning Report.
    /// </summary>
    public class DailyEconomyManager : SingletonBehaviour<DailyEconomyManager>, IDailyEconomyService
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState() => ResetSingletonState();

        public static DailyEconomyManager Instance
        {
            get => FindOrCreateSingleton(autoCreate: true, persistAcrossScenes: true, respectQuitGuard: true, includeInactive: true);
            private set => RawInstance = value;
        }

        [Header("Current Daily Market Prices (Gold per Clean Unit)")]
        [SerializeField] private int sweetPotatoPrice = 425;
        [SerializeField] private int taroPrice = 800;
        [SerializeField] private int cornPrice = 800;

        public int SweetPotatoPrice => sweetPotatoPrice;
        public int TaroPrice => taroPrice;
        public int CornPrice => cornPrice;

        public void RestoreEconomyState(int sweetPotato, int taro, int corn, int cropsHarvested, int cropsSold, int goldTrading, int monstersSlain, int goldCombat)
        {
            if (sweetPotato > 0) sweetPotatoPrice = sweetPotato;
            if (taro > 0) taroPrice = taro;
            if (corn > 0) cornPrice = corn;

            dailyCropsHarvested = cropsHarvested;
            dailyCropsSold = cropsSold;
            dailyGoldEarnedTrading = goldTrading;
            dailyMonstersSlain = monstersSlain;
            dailyGoldEarnedCombat = goldCombat;

            Debug.Log($"[DailyEconomyManager] Economy restored: Sweet Potato={sweetPotatoPrice}G, Taro={taroPrice}G, Corn={cornPrice}G");
            OnMarketPricesChanged?.Invoke();
        }

        /// <summary>
        /// Resets all economy states, daily statistics, and rolls fresh market prices for New Game.
        /// </summary>
        public void ResetEconomyState()
        {
            dailyCropsHarvested = 0;
            dailyCropsSold = 0;
            dailyGoldEarnedTrading = 0;
            dailyMonstersSlain = 0;
            dailyGoldEarnedCombat = 0;

            lastDayMonstersSlain = 0;
            lastDayGoldEarnedCombat = 0;
            lastDayCropsHarvested = 0;
            lastDayCropsSold = 0;
            lastDayGoldEarnedTrading = 0;

            _lastRolledTimeService = null;
            _lastRolledDay = int.MinValue;
            RollDailyMarketPrices();
            Debug.Log("[DailyEconomyManager] Economy state fully reset for New Game.");
        }

        [Header("Daily Activity Statistics (Reset on New Day)")]
        public int dailyCropsHarvested = 0;
        public int dailyCropsSold = 0;
        public int dailyGoldEarnedTrading = 0;
        public int dailyMonstersSlain = 0;
        public int dailyGoldEarnedCombat = 0;

        // Snapshot of the day just concluded (for morning report display)
        public int lastDayMonstersSlain { get; private set; }
        public int lastDayGoldEarnedCombat { get; private set; }
        public int lastDayCropsHarvested { get; private set; }
        public int lastDayCropsSold { get; private set; }
        public int lastDayGoldEarnedTrading { get; private set; }

        public event Action OnMarketPricesChanged;

        private ITimeService _lastRolledTimeService;
        private int _lastRolledDay = int.MinValue;

        private void Awake()
        {
            if (!ClaimSingleton(persistAcrossScenes: false, destroyGameObjectOnDuplicate: true)) return;

            ServiceLocator.Register<IDailyEconomyService>(this);
            RollDailyMarketPrices();
        }

        private ITimeService _subscribedTimeService;

        private static bool IsServiceAlive(ITimeService service)
        {
            return service != null && !(service is UnityEngine.Object uObj && uObj == null);
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            SceneManager.sceneLoaded += HandleSceneLoaded;
            EnsureTimeServiceSubscription();
        }

        private void Start()
        {
            EnsureTimeServiceSubscription();
            EnsureDailyReportServiceRegistered();
        }

        private void Update()
        {
            if (!IsServiceAlive(_subscribedTimeService))
            {
                EnsureTimeServiceSubscription();
            }
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            EnsureTimeServiceSubscription();
            EnsureDailyReportServiceRegistered();
        }

        private static void EnsureDailyReportServiceRegistered()
        {
            if (ServiceLocator.TryResolve(out IDailyReportService existing) &&
                existing != null &&
                !(existing is UnityEngine.Object uObj && uObj == null))
            {
                return;
            }

            if (GameObject.Find("UI_Canvas") == null)
            {
                return;
            }

            _ = DailyReportModalUI.Instance;
        }

        private void EnsureTimeServiceSubscription()
        {
            ITimeService current = ServiceLocator.Resolve<ITimeService>();
            if (IsServiceAlive(_subscribedTimeService) && ReferenceEquals(_subscribedTimeService, current))
            {
                return;
            }

            UnsubscribeTimeService();

            if (IsServiceAlive(current))
            {
                current.OnDayChanged -= HandleDayChanged;
                current.OnDayChanged += HandleDayChanged;
                _subscribedTimeService = current;
            }
        }

        private void UnsubscribeTimeService()
        {
            if (_subscribedTimeService != null)
            {
                _subscribedTimeService.OnDayChanged -= HandleDayChanged;
                _subscribedTimeService = null;
            }
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            UnsubscribeTimeService();
        }

        private void HandleDayChanged(int newDay)
        {
            if (ReferenceEquals(_subscribedTimeService, _lastRolledTimeService) && newDay == _lastRolledDay) return;
            // Skip duplicate roll when Day 0/initial Awake already rolled today's prices
            if (newDay <= 0 && _lastRolledDay != int.MinValue) return;

            // Snapshot yesterday's stats before rolling new day
            lastDayMonstersSlain = dailyMonstersSlain;
            lastDayGoldEarnedCombat = dailyGoldEarnedCombat;
            lastDayCropsHarvested = dailyCropsHarvested;
            lastDayCropsSold = dailyCropsSold;
            lastDayGoldEarnedTrading = dailyGoldEarnedTrading;

            // Roll new market prices for the new day
            RollDailyMarketPrices();
            _lastRolledTimeService = _subscribedTimeService;
            _lastRolledDay = newDay;

            // Reset current daily accumulators
            dailyCropsHarvested = 0;
            dailyCropsSold = 0;
            dailyGoldEarnedTrading = 0;
            dailyMonstersSlain = 0;
            dailyGoldEarnedCombat = 0;
        }

        public void RecordMonsterSlain()
        {
            dailyMonstersSlain++;
        }

        /// <summary>
        /// Records combat gold directly gained from monster drops or wave bonuses.
        /// </summary>
        public void RecordCombatGold(int gold)
        {
            if (gold > 0)
            {
                dailyGoldEarnedCombat += gold;
            }
        }

        /// <summary>
        /// Rolls daily per-unit clean market prices balanced around 1-3 harvest drops per plot (avg 2.0):
        /// - Sweet Potato: 375 – 500 Gold / unit (~750 – 1,000 G per plot avg)
        /// - Taro: 700 – 900 Gold / unit (~1,400 – 1,800 G per plot avg)
        /// - Corn: 700 – 900 Gold / unit (~1,400 – 1,800 G per plot avg)
        /// </summary>
        public void RollDailyMarketPrices()
        {
            sweetPotatoPrice = UnityEngine.Random.Range(375, 501);
            taroPrice = UnityEngine.Random.Range(700, 901);
            cornPrice = UnityEngine.Random.Range(700, 901);
            if (ServiceLocator.TryResolve(out ITimeService timeSvc) && timeSvc != null)
            {
                _lastRolledTimeService = timeSvc;
                _lastRolledDay = timeSvc.CurrentDay;
            }
            else if (_lastRolledDay == int.MinValue)
            {
                _lastRolledDay = 0;
            }

            Debug.Log($"[DailyEconomyManager] Market prices updated today: Sweet Potato={sweetPotatoPrice}G, Taro={taroPrice}G, Corn={cornPrice}G");
            OnMarketPricesChanged?.Invoke();
        }

        /// <summary>
        /// Resolves the current market sell price for a given item.
        /// Accounts for clean vs dirty variants (dirty variants sell for 50%).
        /// </summary>
        public int GetCropSellPrice(ItemData item)
        {
            if (item == null) return 0;

            string id = item.itemId != null ? item.itemId.ToLowerInvariant() : "";
            string name = item.itemName != null ? item.itemName.ToLowerInvariant() : "";

            bool isSeed = item is SeedItemData ||
                          item.category == ItemCategory.Seed ||
                          id.StartsWith("seed_") ||
                          name.Contains("seed");
            bool isDish = item is FoodItemData foodItem && foodItem.foodCategory == ItemData.FoodCategory.Dish;
            bool isToolOrWeapon = item is ToolItemData ||
                                  item.category == ItemCategory.Tool ||
                                  item.category == ItemCategory.Weapon ||
                                  item.type == ItemData.ItemType.Tool;

            if (isSeed || isDish || isToolOrWeapon)
            {
                return item.sellPrice > 0 ? item.sellPrice : 50;
            }

            bool isDirty = item.isDirty || id.Contains("dirty") || name.Contains("dirty");

            int basePrice;
            if (id.Contains("sweet_potato") || name.Contains("sweet potato") || name.Contains("sweetpotato"))
            {
                basePrice = sweetPotatoPrice;
            }
            else if (id.Contains("taro") || name.Contains("taro"))
            {
                basePrice = taroPrice;
            }
            else if (id.Contains("corn") || name.Contains("corn") || name.Contains("jagung"))
            {
                basePrice = cornPrice;
            }
            else
            {
                basePrice = item.sellPrice > 0 ? item.sellPrice : 50;
            }

            if (isDirty)
            {
                basePrice = Mathf.Max(1, Mathf.RoundToInt(basePrice * 0.5f));
            }

            return basePrice;
        }

        public void RecordCropHarvested(ItemData item, int count)
        {
            dailyCropsHarvested += count;
        }

        public void RecordCropSold(ItemData item, int count, int goldEarned)
        {
            dailyCropsSold += count;
            dailyGoldEarnedTrading += goldEarned;
            FarmBeware.Core.Runtime.AchievementTelemetryHooks.ReportCropSold(count, goldEarned);
        }

        void IDailyEconomyService.RecordCropHarvested(object item, int count)
        {
            RecordCropHarvested(item as ItemData, count);
        }

        protected override void OnDestroy()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            UnsubscribeTimeService();

            if (Instance == this && ReferenceEquals(ServiceLocator.Resolve<IDailyEconomyService>(), this))
                ServiceLocator.Unregister<IDailyEconomyService>();
            base.OnDestroy();
        }
    }
}
