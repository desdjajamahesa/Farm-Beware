using UnityEngine;
using FarmBeware.Core.Runtime;
using FarmBeware.Data.Runtime;

namespace FeaturesFarming
{
    /// <summary>
    /// Manages the player's dedicated agricultural Plant Waterer (Watering Can) system.
    /// Can ONLY be refilled at the garden well.
    /// </summary>
    public class PlantWaterer : WaterContainerBase
    {
        public static PlantWaterer Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = FindFirstObjectByType<PlantWaterer>(FindObjectsInactive.Include);
                    if (_instance == null)
                    {
                        var player = GameObject.FindWithTag("Player");
                        if (player != null) _instance = player.AddComponent<PlantWaterer>();
                    }
                }
                return _instance;
            }
            private set => _instance = value;
        }
        private static PlantWaterer _instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState() => _instance = null;

        [Header("Plant Waterer Capacity (100L -> 350L)")]
        [SerializeField] private int watererLevel = 1;

        public int WatererLevel => watererLevel;
        protected override int ContainerLevel { get => watererLevel; set => watererLevel = value; }
        protected override int MaxContainerLevel => HomesteadLogisticsEvaluator.MaxPlantWatererLevel;
        protected override float GetMaxLitersForLevel(int level) => HomesteadLogisticsEvaluator.GetPlantWatererMaxLiters(level);
        protected override int GetUpgradeCostForLevel(int level) => HomesteadLogisticsEvaluator.GetPlantWatererUpgradeCost(level);
        protected override void SyncStationDailyRefills(int level)
        {
            if (WaterWellInteractable.Instance != null)
                WaterWellInteractable.Instance.SetMaxRefillsPerDay(HomesteadLogisticsEvaluator.GetPlantWatererDailyRefills(level));
        }

        public void SetWatererLevel(int level) => SetContainerLevelCore(level);
        public bool TryUpgradeWaterer(IWalletService wallet = null) => TryUpgradeCore(wallet);

        private void Awake()
        {
            if (_instance != null && _instance != this) { Destroy(this); return; }
            _instance = this;
            ServiceLocator.Register<PlantWaterer>(this);
        }

        private void Start()
        {
            EnsureWatererInInventory();
            RaiseWaterChanged();
        }

        public void EnsureWatererInInventory() => EnsureItemInInventory("tool_plant_waterer", preferDatabaseSingleton: true);

        public override void SetWater(float amount)
        {
            currentWater = Mathf.Clamp(amount, 0f, maxWater);
            EnsureWatererInInventory();
            RaiseWaterChanged();
        }

        private void OnDestroy()
        {
            if (_instance == this)
            {
                ServiceLocator.Unregister<PlantWaterer>();
                _instance = null;
            }
        }
    }
}
