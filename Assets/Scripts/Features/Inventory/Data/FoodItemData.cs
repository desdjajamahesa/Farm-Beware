using System.Collections.Generic;
using UnityEngine;

public enum FoodTier
{
    Small,
    Medium,
    Large,
    Master
}

public enum GastronomyBuffType
{
    None = 0,
    IronRootStance = 1,
    ReflectiveShell = 2,
    AgilitySurge = 3,
    BerserkerHarvest = 4
}

[CreateAssetMenu(fileName = "NewFoodItem", menuName = "Inventory/Food Item Data")]
public class FoodItemData : ItemData
{
    [Header("Food Classification")]
    public FoodTier foodTier = FoodTier.Small;
    public FoodCategory foodCategory;
    [Tooltip("Identitas Gastronomy Buff eksplisit agar tidak bergantung pada keyword string nama resep.")]
    public GastronomyBuffType gastronomyBuff = GastronomyBuffType.None;
    [Tooltip("Jika true, makanan ini bersifat Instant Recovery dan TIDAK menimpa Battle/Gastronomy Buff yang sedang aktif.")]
    public bool isInstantRecovery = false;

    [Header("Nutritional Value")]
    [Tooltip("Jumlah pemulihan HP langsung (flat) saat dikonsumsi.")]
    public int healAmount = 0;

    [Tooltip("Persentase pemulihan HP langsung terhadap Max HP (0.10 = +10%, 0.25 = +25%, 0.50 = +50%).")]
    [Range(0f, 1f)]
    public float healPercentMaxHp = 0f;

    [Tooltip("Persentase pemulihan Stamina langsung terhadap Max Stamina (misal 0.10 = +10%).")]
    [Range(0f, 1f)]
    public float staminaRestorePercent = 0f;

    [Tooltip("Jumlah pemulihan rasa lapar (Hunger).")]
    public float hungerRestore = 0f;

    [Tooltip("Jumlah pemulihan rasa haus / hidrasi (Thirst/Hydration). Bisa bernilai negatif jika makanan mengeringkan.")]
    public float hydrationRestore = 0f;

    [Header("Buff Effects")]
    [Tooltip("Daftar efek buff status yang diberikan saat memakan item ini.")]
    public List<BuffEffectData> buffEffects = new List<BuffEffectData>();

    private void OnEnable()
    {
        type = ItemType.Consumable;
        category = ItemCategory.Food;
    }
}
