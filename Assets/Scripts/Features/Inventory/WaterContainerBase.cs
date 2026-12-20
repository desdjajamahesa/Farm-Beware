using System;
using UnityEngine;
using FarmBeware.Core.Runtime;
using FarmBeware.Data.Runtime;

/// <summary>
/// Shared MonoBehaviour base for player water containers (Plant Waterer, Water Bottle).
/// Concrete subclasses retain serialized level/capacity fields and ServiceLocator contracts.
/// </summary>
public abstract class WaterContainerBase : MonoBehaviour
{
    [SerializeField] protected float maxWater = 100f;
    [SerializeField] protected float currentWater = 100f;

    public float MaxWater => maxWater;
    public float CurrentWater => currentWater;

    public event Action<float, float> OnWaterChanged;

    protected abstract int ContainerLevel { get; set; }
    protected abstract int MaxContainerLevel { get; }
    protected abstract float GetMaxLitersForLevel(int level);
    protected abstract int GetUpgradeCostForLevel(int level);
    protected abstract void SyncStationDailyRefills(int level);

    protected void RaiseWaterChanged() => OnWaterChanged?.Invoke(currentWater, maxWater);

    protected void SetContainerLevelCore(int level)
    {
        int clamped = Mathf.Clamp(level, 1, MaxContainerLevel);
        ContainerLevel = clamped;
        maxWater = GetMaxLitersForLevel(clamped);
        currentWater = Mathf.Clamp(currentWater, 0f, maxWater);
        SyncStationDailyRefills(clamped);
        RaiseWaterChanged();
    }

    protected bool TryUpgradeCore(IWalletService wallet)
    {
        int level = ContainerLevel;
        if (level >= MaxContainerLevel) return false;
        int cost = GetUpgradeCostForLevel(level);
        if (wallet == null) wallet = ServiceLocator.Resolve<IWalletService>();
        if (wallet == null || cost <= 0 || !wallet.SpendGold(cost)) return false;

        AchievementTelemetryHooks.ReportUpgradeGoldSpent(cost);
        SetContainerLevelCore(level + 1);
        RefillWater(maxWater);
        return true;
    }

    protected void EnsureItemInInventory(string itemId, bool preferDatabaseSingleton)
    {
        InventoryComponent inv = GetComponent<InventoryComponent>();
        if (inv == null && ServiceLocator.TryResolve(out IPlayerContext ctx) && ctx != null)
            inv = ctx.GetPlayerComponent<InventoryComponent>();
        if (inv == null) return;

        ItemDatabase db = preferDatabaseSingleton ? ItemDatabase.Instance : null;
        if (db == null) db = Resources.Load<ItemDatabase>("Database/ItemDatabase");
        if (db == null) return;

        ItemData item = db.GetItem(itemId);
        if (item != null && inv.CountItem(item) == 0)
            inv.AddItem(item, 1);
    }

    public bool HasWater(float amount) => currentWater >= amount;

    public bool ConsumeWater(float amount)
    {
        if (amount <= 0f) return true;
        if (currentWater < amount) return false;
        currentWater -= amount;
        RaiseWaterChanged();
        return true;
    }

    public void RefillWater(float amount = -1f)
    {
        currentWater = amount <= 0f ? maxWater : Mathf.Clamp(currentWater + amount, 0f, maxWater);
        RaiseWaterChanged();
    }

    public virtual void SetWater(float amount)
    {
        currentWater = Mathf.Clamp(amount, 0f, maxWater);
        RaiseWaterChanged();
    }
}
