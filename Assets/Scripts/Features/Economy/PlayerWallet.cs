using System;
using UnityEngine;
using FarmBeware.Core.Runtime;

namespace FeaturesEconomy
{
    /// <summary>
    /// Manages the player's currency (Gold).
    /// Provides methods for spending and earning gold, firing events for UI updates.
    /// </summary>
    public class PlayerWallet : MonoBehaviour, IWalletService
    {
        public static bool HasInstance => instance != null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            instance = null;
        }

        public static PlayerWallet Instance
        {
            get
            {
                if (instance == null)
                {
                    instance = FindFirstObjectByType<PlayerWallet>();
                    if (instance == null)
                    {
                        var player = GameObject.Find("Player");
                        if (player == null) player = GameObject.FindWithTag("Player");
                        if (player != null)
                        {
                            instance = player.GetComponent<PlayerWallet>();
                            if (instance == null) instance = player.AddComponent<PlayerWallet>();
                        }
                    }
                }
                return instance;
            }
            private set => instance = value;
        }
        private static PlayerWallet instance;

        [Header("Starting Balance")]
        [Tooltip("Initial amount of gold the player starts with.")]
        [SerializeField] private int startingGold = 0;

        [Header("Runtime Balance")]
        [SerializeField] private int currentGold = 0;

        public int CurrentGold => currentGold;

        public event Action<int> OnGoldChanged;

        private bool hasInitialized = false;

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(this);
                return;
            }
            instance = this;
            ServiceLocator.Register<IWalletService>(this);
            if (!hasInitialized)
            {
                currentGold = startingGold;
                hasInitialized = true;
            }
        }

        private void OnDestroy()
        {
            if (instance == this)
            {
                ServiceLocator.Unregister<IWalletService>();
                instance = null;
            }
        }

        private void Start()
        {
            OnGoldChanged?.Invoke(currentGold);
        }

        public bool CanAfford(int amount)
        {
            return currentGold >= amount;
        }

        public bool SpendGold(int amount)
        {
            if (amount < 0) return false;
            if (currentGold < amount) return false;

            currentGold -= amount;
            OnGoldChanged?.Invoke(currentGold);
            FarmBeware.Core.Runtime.AchievementTelemetryHooks.ReportGoldBalanceChanged(currentGold);
            return true;
        }

        public void AddGold(int amount)
        {
            AddGold(amount, true);
        }

        public void AddGold(int amount, bool countTowardEarnedAchievements)
        {
            if (amount <= 0) return;

            currentGold += amount;
            OnGoldChanged?.Invoke(currentGold);
            if (countTowardEarnedAchievements)
            {
                FarmBeware.Core.Runtime.AchievementTelemetryHooks.ReportGoldEarned(amount);
            }
            FarmBeware.Core.Runtime.AchievementTelemetryHooks.ReportGoldBalanceChanged(currentGold);
        }

        /// <summary>
        /// Sets gold directly (used by Save/Load system).
        /// </summary>
        public void SetGold(int amount)
        {
            currentGold = Mathf.Max(0, amount);
            OnGoldChanged?.Invoke(currentGold);
            FarmBeware.Core.Runtime.AchievementTelemetryHooks.ReportGoldBalanceChanged(currentGold);
        }
    }
}
