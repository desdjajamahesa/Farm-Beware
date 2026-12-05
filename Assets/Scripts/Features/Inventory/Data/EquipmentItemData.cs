using UnityEngine;
using FarmBeware.Core.Runtime;

[CreateAssetMenu(fileName = "NewEquipmentItem", menuName = "Inventory/Equipment Item Data")]
public class EquipmentItemData : ItemData
{
    [Header("Equipment Slot")]
    public EquipmentSlotType slotType = EquipmentSlotType.Chest;

    [Header("Set Identity & Unlock")]
    public string setName = "Sweet Potato"; // e.g. "Sweet Potato", "Taro", "Corn"
    [Tooltip("Hari minimal agar item ini tersedia di Merchant (1 = Day 1, 41 = Arc 5).")]
    public int unlockDay = 1;

    [Header("Equipment Bonus Stats")]
    public int bonusHealth = 0;
    public int bonusDefense = 0;
    public float bonusAttackSpeed = 0f;
    public float bonusMoveSpeed = 0f;
    public float bonusCriticalChance = 0f;
    public float bonusCritDamage = 0f;
    public float bonusPoiseDamage = 0f;
    public float bonusHeavyDamage = 0f;
    public float bonusKnockbackResistance = 0f;
    public float bonusHealingReceived = 0f;
    public float bonusDodgeStaminaReduction = 0f;

    void OnEnable()
    {
        type = ItemType.Tool;
        maxStack = 1;
    }
}

