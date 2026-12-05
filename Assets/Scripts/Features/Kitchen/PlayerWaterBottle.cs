using System;
using UnityEngine;
using FarmBeware.Core.Runtime;

namespace FeaturesKitchen
{
    /// <summary>
    /// Manages the player's refillable 100L water bottle system as specified in the MVP design guidelines.
    /// Tracks current water volume (0-100L) used for drinking, cooking recipes, and irrigating farmland tiles.
    /// </summary>
    public class PlayerWaterBottle : MonoBehaviour, IWaterService
    {
        public static PlayerWaterBottle Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = FindFirstObjectByType<PlayerWaterBottle>(FindObjectsInactive.Include);
                    if (_instance == null)
                    {
                        var player = GameObject.FindWithTag("Player");
                        if (player != null)
                        {
                            _instance = player.AddComponent<PlayerWaterBottle>();
                        }
                    }
                }
                return _instance;
            }
            private set => _instance = value;
        }
        private static PlayerWaterBottle _instance;

        [Header("Water Bottle Capacity (100L -> 300L)")]
        [SerializeField] private int bottleLevel = 1;
        [SerializeField] private float maxWater = 100f;
        [SerializeField] private float currentWater = 100f;

        public int BottleLevel => bottleLevel;
        public float MaxWater => maxWater;
        public float CurrentWater => currentWater;

        public void SetBottleLevel(int level)
        {
            bottleLevel = Mathf.Clamp(level, 1, HomesteadLogisticsEvaluator.MaxWaterBottleLevel);
            maxWater = HomesteadLogisticsEvaluator.GetWaterBottleMaxLiters(bottleLevel);
            currentWater = Mathf.Clamp(currentWater, 0f, maxWater);
            if (KitchenSinkInteractable.Instance != null)
            {
                KitchenSinkInteractable.Instance.SetMaxBottleRefillsPerDay(
                    HomesteadLogisticsEvaluator.GetWaterBottleDailyRefills(bottleLevel));
            }
            OnWaterChanged?.Invoke(currentWater, maxWater);
        }

        public bool TryUpgradeBottle(IWalletService wallet = null)
        {
            if (bottleLevel >= HomesteadLogisticsEvaluator.MaxWaterBottleLevel) return false;
            int cost = HomesteadLogisticsEvaluator.GetWaterBottleUpgradeCost(bottleLevel);
            if (wallet == null) wallet = ServiceLocator.Resolve<IWalletService>();
            if (wallet == null || cost <= 0 || !wallet.SpendGold(cost)) return false;

            AchievementTelemetryHooks.ReportUpgradeGoldSpent(cost);
            SetBottleLevel(bottleLevel + 1);
            RefillWater(maxWater);
            return true;
        }

        public event Action<float, float> OnWaterChanged;

        /// <summary>
        /// Formats a rich-text status line showing current water volume and sip charges
        /// for item description panels across Inventory and Kitchen UIs.
        /// </summary>
        public static string FormatBottleWaterStatusLine()
        {
            return WaterBottleStatusFormatter.Format(ServiceLocator.Resolve<IWaterService>() ?? Instance);
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(this);
                return;
            }
            _instance = this;
            ServiceLocator.Register<IWaterService>(this);
        }

        private void Start()
        {
            EnsureBottleInInventory();
            OnWaterChanged?.Invoke(currentWater, maxWater);
        }

        private void EnsureBottleInInventory()
        {
            if (KitchenSinkInteractable.Instance != null && KitchenSinkInteractable.Instance.HasBottleInSink)
            {
                return;
            }

            var inv = GetComponent<InventoryComponent>() ?? ServiceLocator.Resolve<IPlayerContext>()?.GetPlayerComponent<InventoryComponent>();
            if (inv != null)
            {
                var db = Resources.Load<ItemDatabase>("Database/ItemDatabase");
                if (db != null)
                {
                    var bottleItem = db.GetItem("food_bottle_water");
                    if (bottleItem != null && inv.CountItem(bottleItem) == 0)
                    {
                        inv.AddItem(bottleItem, 1);
                    }
                }
            }
        }

        /// <summary>
        /// Checks whether the bottle has at least the specified amount of water.
        /// </summary>
        public bool HasWater(float amount)
        {
            return currentWater >= amount;
        }

        /// <summary>
        /// Consumes water from the bottle. Returns true if successful, false if insufficient water.
        /// </summary>
        public bool ConsumeWater(float amount)
        {
            if (amount <= 0f) return true;

            if (currentWater >= amount)
            {
                currentWater -= amount;
                OnWaterChanged?.Invoke(currentWater, maxWater);
                return true;
            }

            return false;
        }

        /// <summary>
        /// Refills water into the bottle. If amount <= 0, refills to full capacity (100L).
        /// </summary>
        public void RefillWater(float amount = -1f)
        {
            if (amount <= 0f)
            {
                currentWater = maxWater;
            }
            else
            {
                currentWater = Mathf.Clamp(currentWater + amount, 0f, maxWater);
            }

            OnWaterChanged?.Invoke(currentWater, maxWater);
        }

        /// <summary>
        /// Sips water from the bottle to restore player hydration (default 25L / 25 Hydration).
        /// </summary>
        public bool DrinkSip(float amount = 25f)
        {
            if (currentWater < 1f)
            {
                return false;
            }

            float volumeToConsume = Mathf.Min(amount, currentWater);
            currentWater = Mathf.Max(0f, currentWater - volumeToConsume);
            OnWaterChanged?.Invoke(currentWater, maxWater);

            float thirstRestored = volumeToConsume;

            var player = ServiceLocator.Resolve<IPlayerContext>();
            IPlayerVitalsAction vitals = player != null && player.Transform != null
                ? player.Transform.GetComponent<IPlayerVitalsAction>()
                : GetComponent<IPlayerVitalsAction>();
            vitals?.Drink(thirstRestored);

            return true;
        }

        /// <summary>
        /// Sets current water directly (used by Save/Load system).
        /// </summary>
        public void SetWater(float amount)
        {
            currentWater = Mathf.Clamp(amount, 0f, maxWater);
            OnWaterChanged?.Invoke(currentWater, maxWater);
        }

        void IWaterService.DrinkSip(float amount)
        {
            DrinkSip(amount);
        }

        private void OnDestroy()
        {
            if (_instance == this)
            {
                ServiceLocator.Unregister<IWaterService>();
                _instance = null;
            }
        }
    }
}
