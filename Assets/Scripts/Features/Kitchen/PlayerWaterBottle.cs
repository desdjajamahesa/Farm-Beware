using UnityEngine;
using FarmBeware.Core.Runtime;

namespace FeaturesKitchen
{
    /// <summary>
    /// Manages the player's refillable drinking water bottle system (100L -> 300L).
    /// </summary>
    public class PlayerWaterBottle : WaterContainerBase, IWaterService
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
                        if (player != null) _instance = player.AddComponent<PlayerWaterBottle>();
                    }
                }
                return _instance;
            }
            private set => _instance = value;
        }
        private static PlayerWaterBottle _instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState() => _instance = null;

        [Header("Water Bottle Capacity (100L -> 300L)")]
        [SerializeField] private int bottleLevel = 1;

        public int BottleLevel => bottleLevel;
        protected override int ContainerLevel { get => bottleLevel; set => bottleLevel = value; }
        protected override int MaxContainerLevel => HomesteadLogisticsEvaluator.MaxWaterBottleLevel;
        protected override float GetMaxLitersForLevel(int level) => HomesteadLogisticsEvaluator.GetWaterBottleMaxLiters(level);
        protected override int GetUpgradeCostForLevel(int level) => HomesteadLogisticsEvaluator.GetWaterBottleUpgradeCost(level);
        protected override void SyncStationDailyRefills(int level)
        {
            if (KitchenSinkInteractable.Instance != null)
                KitchenSinkInteractable.Instance.SetMaxBottleRefillsPerDay(HomesteadLogisticsEvaluator.GetWaterBottleDailyRefills(level));
        }

        public void SetBottleLevel(int level) => SetContainerLevelCore(level);
        public bool TryUpgradeBottle(IWalletService wallet = null) => TryUpgradeCore(wallet);

        public static string FormatBottleWaterStatusLine() =>
            WaterBottleStatusFormatter.Format(ServiceLocator.Resolve<IWaterService>() ?? Instance);

        private void Awake()
        {
            if (_instance != null && _instance != this) { Destroy(this); return; }
            _instance = this;
            ServiceLocator.Register<IWaterService>(this);
        }

        private void Start()
        {
            if (KitchenSinkInteractable.Instance == null || !KitchenSinkInteractable.Instance.HasBottleInSink)
                EnsureItemInInventory("food_bottle_water", preferDatabaseSingleton: false);
            RaiseWaterChanged();
        }

        private const float HydrationPerLiter = 2f;

        public bool DrinkSip(float amount = 25f)
        {
            if (currentWater < 1f) return false;

            IPlayerContext player = ServiceLocator.Resolve<IPlayerContext>();
            InventoryComponent inventory = player != null && player.Transform != null
                ? player.Transform.GetComponent<InventoryComponent>()
                : GetComponent<InventoryComponent>();
            if (inventory != null && !KitchenStove.HasWaterBottleInInventory(inventory))
                return false;

            float volumeToConsume = Mathf.Min(amount, currentWater);
            currentWater = Mathf.Max(0f, currentWater - volumeToConsume);
            RaiseWaterChanged();

            IPlayerVitalsAction vitals = player != null && player.Transform != null
                ? player.Transform.GetComponent<IPlayerVitalsAction>()
                : GetComponent<IPlayerVitalsAction>();
            vitals?.Drink(volumeToConsume * HydrationPerLiter);
            return true;
        }

        void IWaterService.DrinkSip(float amount) => DrinkSip(amount);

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
