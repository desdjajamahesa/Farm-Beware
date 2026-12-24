using System;
using System.Collections.Generic;
using UnityEngine;
using FarmBeware.Core.Runtime;
using FeaturesWorkbench.Core;

namespace FeaturesWorkbench
{
    /// <summary>
    /// Thin MonoBehaviour Adapter managing player armor progression (Lv. 1 to 10)
    /// and tracking equipped gear pieces for set bonus calculations.
    /// </summary>
    [DisallowMultipleComponent]
    public class PlayerArmorUpgradeState : MonoBehaviour, IChestArmorStateProvider
    {
        public static PlayerArmorUpgradeState Instance { get; private set; }

        public bool HasCombatChestArmorEquipped => GetEquippedItem(EquipmentSlotType.Chest) != null;

        public event Action OnArmorUpgraded;
        public event Action<EquipmentSlotType, ItemData> OnEquipmentChanged;

        [Header("Armor Level")]
        [Range(1, 10)] public int armorLevel = 1;

        [Header("Equipped Items By Slot")]
        [SerializeField] private List<EquippedSlotEntry> equippedEntries = new List<EquippedSlotEntry>();

        [Serializable]
        public struct EquippedSlotEntry
        {
            public EquipmentSlotType slotType;
            public ItemData item;

            public EquippedSlotEntry(EquipmentSlotType slot, ItemData itemData)
            {
                slotType = slot;
                item = itemData;
            }
        }

        private readonly Dictionary<EquipmentSlotType, ItemData> _equippedMap = new Dictionary<EquipmentSlotType, ItemData>();
        private ArmorStatSnapshot _cachedSnapshot;
        private bool _snapshotInitialized = false;
        private int _lastComputedArmorLevel = -1;

        public float DamageMitigationRatio => EquipmentUpgradeEvaluator.GetArmorMitigationRatio(armorLevel);

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
            ServiceLocator.Register<IChestArmorStateProvider>(this);
            RebuildEquippedMap();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
                if (ServiceLocator.TryResolve<IChestArmorStateProvider>(out var registered) && ReferenceEquals(registered, this))
                {
                    ServiceLocator.Unregister<IChestArmorStateProvider>();
                }
            }
        }

        private void RebuildEquippedMap()
        {
            _equippedMap.Clear();
            foreach (var entry in equippedEntries)
            {
                if (entry.item != null)
                {
                    _equippedMap[entry.slotType] = entry.item;
                }
            }
            RecalculateSnapshot();
        }

        private void RecalculateSnapshot()
        {
            int armorPieceCount = 0;
            int bonusHp = 0;
            int bonusDef = 0;
            float bonusMoveSpd = 0f;
            float gearAtkSpd = 0f;
            float bonusCrit = 0f;
            float bonusCritDmg = 0f;
            float bonusPoise = 0f;
            float bonusHeavyDmg = 0f;
            float bonusKbRes = 0f;
            float bonusHealRec = 0f;
            float bonusDodgeStamRed = 0f;
            int sweetPotatoPieces = 0;
            int taroPieces = 0;
            int cornPieces = 0;

            foreach (var kvp in _equippedMap)
            {
                var item = kvp.Value;
                if (item == null) continue;

                if (item is EquipmentItemData eq)
                {
                    if (kvp.Key != EquipmentSlotType.MainWeapon)
                    {
                        armorPieceCount++;
                        bonusHp += eq.bonusHealth;
                        bonusDef += eq.bonusDefense;
                        bonusMoveSpd += eq.bonusMoveSpeed;
                        gearAtkSpd += eq.bonusAttackSpeed;
                        bonusCrit += eq.bonusCriticalChance;
                        bonusCritDmg += eq.bonusCritDamage;
                        bonusPoise += eq.bonusPoiseDamage;
                        bonusHeavyDmg += eq.bonusHeavyDamage;
                        bonusKbRes += eq.bonusKnockbackResistance;
                        bonusHealRec += eq.bonusHealingReceived;
                        bonusDodgeStamRed += eq.bonusDodgeStaminaReduction;
                    }

                    if (string.Equals(eq.setName, "Sweet Potato", StringComparison.OrdinalIgnoreCase))
                    {
                        sweetPotatoPieces++;
                    }
                    else if (string.Equals(eq.setName, "Taro", StringComparison.OrdinalIgnoreCase))
                    {
                        taroPieces++;
                    }
                    else if (string.Equals(eq.setName, "Corn", StringComparison.OrdinalIgnoreCase))
                    {
                        cornPieces++;
                    }
                }
                else if (kvp.Key == EquipmentSlotType.MainWeapon)
                {
                    if (string.Equals(item.itemId, "tool_weapon_root_cleaver", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(item.itemId, "dummysword", StringComparison.OrdinalIgnoreCase))
                    {
                        sweetPotatoPieces++;
                    }
                    else if (string.Equals(item.itemId, "tool_weapon_corn_repeater", StringComparison.OrdinalIgnoreCase))
                    {
                        cornPieces++;
                    }
                }
            }

            SetBonusState setBonus = EquipmentUpgradeEvaluator.EvaluateSweetPotatoSetBonus(sweetPotatoPieces);
            TaroSetBonusState taroBonus = EquipmentUpgradeEvaluator.EvaluateTaroSetBonus(taroPieces);
            CornSetBonusState cornBonus = EquipmentUpgradeEvaluator.EvaluateCornSetBonus(cornPieces);

            bool hasEquippedArmor = armorPieceCount > 0;
            float gearDr = EquipmentUpgradeEvaluator.EvaluateDefenseMitigationRatio(bonusDef);
            float platingDr = hasEquippedArmor ? EquipmentUpgradeEvaluator.GetArmorMitigationRatio(armorLevel) : 0f;
            float totalDr = EquipmentUpgradeEvaluator.EvaluateCombinedMitigationRatio(bonusDef, armorLevel, hasEquippedArmor);
            float setAtkSpd = setBonus.AttackSpeedBonus;

            _cachedSnapshot = new ArmorStatSnapshot(
                equippedArmorPieceCount: armorPieceCount,
                bonusHealth: bonusHp,
                bonusDefense: bonusDef,
                gearDefenseMitigationRatio: gearDr,
                platingMitigationRatio: platingDr,
                totalMitigationRatio: totalDr,
                bonusMoveSpeed: bonusMoveSpd,
                gearAttackSpeed: gearAtkSpd,
                setAttackSpeed: setAtkSpd,
                totalAttackSpeed: gearAtkSpd + setAtkSpd,
                bonusCriticalChance: bonusCrit,
                bonusCritDamage: bonusCritDmg + cornBonus.CritDamageBonus,
                bonusPoiseDamage: bonusPoise + taroBonus.PoiseDamageBonus,
                bonusHeavyDamage: bonusHeavyDmg + taroBonus.HeavyDamageBonus,
                bonusKnockbackResistance: Mathf.Clamp01(bonusKbRes + taroBonus.KnockbackResistanceBonus),
                bonusHealingReceived: bonusHealRec,
                bonusDodgeStaminaReduction: Mathf.Clamp(bonusDodgeStamRed, 0f, 0.50f),
                setBonus: setBonus,
                taroSetBonus: taroBonus,
                cornSetBonus: cornBonus);

            _lastComputedArmorLevel = armorLevel;
            _snapshotInitialized = true;
        }

        /// <summary>
        /// Returns the cached immutable snapshot of aggregated armor gear stats, plating mitigation,
        /// and Sweet Potato set bonuses with zero runtime heap allocations.
        /// </summary>
        public ArmorStatSnapshot GetAggregatedArmorStats()
        {
            if (!_snapshotInitialized || _lastComputedArmorLevel != armorLevel)
            {
                RecalculateSnapshot();
            }
            return _cachedSnapshot;
        }

        private void SyncEntriesList()
        {
            equippedEntries.Clear();
            foreach (var kvp in _equippedMap)
            {
                if (kvp.Value != null)
                {
                    equippedEntries.Add(new EquippedSlotEntry(kvp.Key, kvp.Value));
                }
            }
        }

        public ItemData GetEquippedItem(EquipmentSlotType slot)
        {
            _equippedMap.TryGetValue(slot, out var item);
            return item;
        }

        public bool EquipItem(EquipmentSlotType slot, ItemData item, out ItemData previousItem)
        {
            _equippedMap.TryGetValue(slot, out previousItem);
            _equippedMap[slot] = item;
            SyncEntriesList();
            RecalculateSnapshot();

            OnEquipmentChanged?.Invoke(slot, item);
            ReportEquipmentSnapshotToAchievements(0);
            return true;
        }

        private void ReportEquipmentSnapshotToAchievements(int goldSpent)
        {
            var wpn = PlayerWeaponUpgradeState.Instance;
            AchievementTelemetryHooks.ReportEquipmentSnapshot(
                wpn != null ? wpn.weaponLevel : 1,
                armorLevel,
                _cachedSnapshot.EquippedArmorPieceCount,
                wpn != null ? (int)wpn.activeSpecialization : 0,
                wpn != null ? wpn.specializationNodeLevel : 0,
                wpn != null && (wpn.hasEverUnlockedSweetPotato || wpn.sweetPotatoPathUnlocked),
                wpn != null && (wpn.hasEverUnlockedTaro || wpn.taroPathUnlocked),
                wpn != null && (wpn.hasEverUnlockedCorn || wpn.cornPathUnlocked),
                goldSpent);
        }

        public bool UnequipItem(EquipmentSlotType slot, out ItemData unequippedItem)
        {
            if (_equippedMap.TryGetValue(slot, out unequippedItem))
            {
                _equippedMap.Remove(slot);
                SyncEntriesList();
                RecalculateSnapshot();
                OnEquipmentChanged?.Invoke(slot, null);
                return true;
            }

            unequippedItem = null;
            return false;
        }

        /// <summary>
        /// Clears all equipped armor/weapon slots cleanly (used before hydrating a loaded save).
        /// </summary>
        public void ClearAllEquippedItems()
        {
            if (_equippedMap.Count == 0 && equippedEntries.Count == 0)
            {
                RecalculateSnapshot();
                return;
            }

            var clearedSlots = new List<EquipmentSlotType>(_equippedMap.Keys);
            _equippedMap.Clear();
            SyncEntriesList();
            RecalculateSnapshot();

            for (int i = 0; i < clearedSlots.Count; i++)
            {
                OnEquipmentChanged?.Invoke(clearedSlots[i], null);
            }
        }

        public int GetNextUpgradeCost()
        {
            return EquipmentUpgradeEvaluator.GetArmorUpgradeCost(armorLevel);
        }

        /// <summary>
        /// Checks whether the player owns or has equipped at least one armor piece.
        /// Strict equipment ownership gating: plating cannot be upgraded without owning armor.
        /// </summary>
        public bool HasAnyArmorPiece(InventoryComponent inv = null)
        {
            // Check equipped armor slots (excluding weapon)
            foreach (var kvp in _equippedMap)
            {
                if (kvp.Key != EquipmentSlotType.MainWeapon && kvp.Value != null)
                {
                    return true;
                }
            }

            if (inv == null)
            {
                inv = GetComponent<InventoryComponent>();
            }
            if (inv == null)
            {
                var player = GameObject.FindWithTag("Player");
                if (player == null) player = GameObject.Find("Player");
                if (player != null)
                {
                    inv = player.GetComponent<InventoryComponent>();
                }
            }

            if (inv != null && inv.slots != null)
            {
                for (int i = 0; i < inv.slots.Count; i++)
                {
                    var slot = inv.slots[i];
                    if (slot != null && !slot.IsEmpty && slot.item != null)
                    {
                        if (slot.item is EquipmentItemData ||
                            string.Equals(slot.item.itemId, "item_burrow_hood", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(slot.item.itemId, "item_swift_root_armor", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(slot.item.itemId, "item_fang_grips", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(slot.item.itemId, "item_underground_striders", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(slot.item.itemId, "item_sweet_potato_heart", StringComparison.OrdinalIgnoreCase))
                        {
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        public bool UpgradeArmor(IWalletService wallet = null, InventoryComponent inv = null)
        {
            if (armorLevel >= EquipmentUpgradeEvaluator.MaxArmorLevel) return false;

            if (!HasAnyArmorPiece(inv))
            {
                return false;
            }

            int cost = GetNextUpgradeCost();
            if (cost <= 0) return false;

            if (wallet == null)
            {
                wallet = ServiceLocator.Resolve<IWalletService>();
            }

            if (wallet == null)
            {
                Debug.LogWarning("[PlayerArmorUpgradeState] UpgradeArmor rejected: no IWalletService registered.");
                return false;
            }
            if (!wallet.CanAfford(cost)) return false;
            if (!wallet.SpendGold(cost)) return false;

            armorLevel++;
            RecalculateSnapshot();
            OnArmorUpgraded?.Invoke();
            ReportEquipmentSnapshotToAchievements(cost);
            return true;
        }

        public SetBonusState GetCurrentSetBonus(string targetSetName = "Sweet Potato")
        {
            int matchCount = 0;
            foreach (var kvp in _equippedMap)
            {
                if (kvp.Value is EquipmentItemData eq && string.Equals(eq.setName, targetSetName, StringComparison.OrdinalIgnoreCase))
                {
                    matchCount++;
                }
                else if (string.Equals(targetSetName, "Sweet Potato", StringComparison.OrdinalIgnoreCase) &&
                         kvp.Key == EquipmentSlotType.MainWeapon && kvp.Value != null)
                {
                    // Root Cleaver counts toward the Sweet Potato combat set
                    if (string.Equals(kvp.Value.itemId, "tool_weapon_root_cleaver", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(kvp.Value.itemId, "dummysword", StringComparison.OrdinalIgnoreCase))
                    {
                        matchCount++;
                    }
                }
            }

            return EquipmentUpgradeEvaluator.EvaluateSweetPotatoSetBonus(matchCount);
        }
    }
}
