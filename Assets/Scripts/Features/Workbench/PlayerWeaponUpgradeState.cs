using System;
using UnityEngine;
using FarmBeware.Core.Runtime;
using FeaturesWorkbench.Core;

namespace FeaturesWorkbench
{
    /// <summary>
    /// Manages player weapon upgrade state (Basic Level 1-10) and the single active seed specialization path (Level 1-5 + Ultimate).
    /// Fully decoupled with pure logic delegated to EquipmentUpgradeEvaluator.
    /// Preserves complete backwards-compatibility for legacy callers and tests.
    /// </summary>
    [DisallowMultipleComponent]
    public class PlayerWeaponUpgradeState : MonoBehaviour
    {
        public static PlayerWeaponUpgradeState Instance { get; private set; }

        public event Action OnUpgradesChanged;

        [Header("Base Weapon Level")]
        [Range(1, EquipmentUpgradeEvaluator.MaxWeaponLevel)] public int weaponLevel = 1;
        public int baseDamage = 25;
        public float baseKnockback = 7f;

        [Header("Single Active Specialization")]
        [Tooltip("Active seed specialization path. Only 1 path can be active at a time.")]
        public SpecializationPath activeSpecialization = SpecializationPath.None;

        [Range(0, EquipmentUpgradeEvaluator.MaxSpecializationNodeLevel)]
        public int specializationNodeLevel = 0;

        [Header("Boss Encounter Record")]
        [Min(0)] public int totalBossesDefeated = 0;

        [Header("Historical Specialization Unlocks")]
        public bool hasEverUnlockedSweetPotato = false;
        public bool hasEverUnlockedTaro = false;
        public bool hasEverUnlockedCorn = false;

        public void RecordHistoricalUnlock(SpecializationPath path)
        {
            switch (path)
            {
                case SpecializationPath.SweetPotato:
                    hasEverUnlockedSweetPotato = true;
                    break;
                case SpecializationPath.Taro:
                    hasEverUnlockedTaro = true;
                    break;
                case SpecializationPath.Corn:
                    hasEverUnlockedCorn = true;
                    break;
            }
        }

        // Legacy compatibility properties
        public bool sweetPotatoPathUnlocked
        {
            get => activeSpecialization == SpecializationPath.SweetPotato && specializationNodeLevel > 0;
            set
            {
                if (value)
                {
                    activeSpecialization = SpecializationPath.SweetPotato;
                    specializationNodeLevel = Math.Max(1, specializationNodeLevel);
                    RecalculateStats();
                }
            }
        }

        public bool taroPathUnlocked
        {
            get => activeSpecialization == SpecializationPath.Taro && specializationNodeLevel > 0;
            set
            {
                if (value)
                {
                    activeSpecialization = SpecializationPath.Taro;
                    specializationNodeLevel = Math.Max(1, specializationNodeLevel);
                    RecalculateStats();
                }
            }
        }

        public bool cornPathUnlocked
        {
            get => activeSpecialization == SpecializationPath.Corn && specializationNodeLevel > 0;
            set
            {
                if (value)
                {
                    activeSpecialization = SpecializationPath.Corn;
                    specializationNodeLevel = Math.Max(1, specializationNodeLevel);
                    RecalculateStats();
                }
            }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
            RecalculateStats();
        }

        private void OnEnable()
        {
            FeaturesCombat.EnemyBase.OnAnyEnemyDied += HandleEnemyDied;
        }

        private void OnDisable()
        {
            FeaturesCombat.EnemyBase.OnAnyEnemyDied -= HandleEnemyDied;
        }

        private void HandleEnemyDied(FeaturesCombat.EnemyBase enemy)
        {
            if (enemy != null && enemy.isBoss)
            {
                totalBossesDefeated++;
            }
        }

        public void RecalculateStats()
        {
            // Level 1 = 25 Base Damage, scales up to Lv 10 (+150% = 63 damage)
            baseDamage = EquipmentUpgradeEvaluator.CalculateWeaponDamage(25, weaponLevel);

            // Knockback scales from 7.0f to 14.0f
            baseKnockback = 7f + ((weaponLevel - 1) * 0.75f);

            if (taroPathUnlocked)
            {
                baseKnockback *= 1.5f; // +50% knockback
            }

            if (cornPathUnlocked)
            {
                baseDamage = Mathf.RoundToInt(baseDamage * 1.25f); // +25% damage
            }
        }

        public int GetNextUpgradeCost()
        {
            return EquipmentUpgradeEvaluator.GetWeaponUpgradeCost(weaponLevel);
        }

        /// <summary>
        /// Pure static validation helper ensuring only real combat weapons qualify (excluding hoes and plant waterers).
        /// </summary>
        public static bool IsValidCombatWeapon(ItemData item)
        {
            if (item == null) return false;
            if (item is ToolItemData tool)
            {
                if (tool.isHoe) return false;
                if (string.Equals(tool.itemId, "tool_plant_waterer", StringComparison.OrdinalIgnoreCase) ||
                    (tool.itemName != null && tool.itemName.IndexOf("Water", StringComparison.OrdinalIgnoreCase) >= 0))
                    return false;
                if (tool.isWeapon || tool.isRangedWeapon) return true;
            }
            if (item.category == ItemCategory.Weapon) return true;
            if (string.Equals(item.itemId, "tool_weapon_root_cleaver", StringComparison.OrdinalIgnoreCase)) return true;
            if (string.Equals(item.itemId, "tool_weapon_corn_repeater", StringComparison.OrdinalIgnoreCase)) return true;
            if (string.Equals(item.itemName, "Root Cleaver", StringComparison.OrdinalIgnoreCase)) return true;
            if (string.Equals(item.itemName, "Homestead Slingshot", StringComparison.OrdinalIgnoreCase)) return true;
            if (string.Equals(item.itemName, "Corn Cob Repeater", StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>
        /// Checks whether the player possesses a valid combat weapon (Root Cleaver or Slingshot) in inventory or equipped slot.
        /// Strict invariant: Farming hoes and plant waterers NEVER count as combat weapons.
        /// </summary>
        public bool HasDummySword(InventoryComponent inv = null)
        {
            if (inv == null)
            {
                var player = GameObject.FindWithTag("Player");
                if (player == null) player = GameObject.Find("Player");
                if (player != null)
                {
                    inv = player.GetComponent<InventoryComponent>();
                }
            }

            // Also check equipped weapon slot in PlayerArmorUpgradeState if present
            if (PlayerArmorUpgradeState.Instance != null)
            {
                var equipped = PlayerArmorUpgradeState.Instance.GetEquippedItem(EquipmentSlotType.MainWeapon);
                if (equipped != null && IsValidCombatWeapon(equipped))
                {
                    return true;
                }
            }

            if (inv == null || inv.slots == null) return false;

            foreach (var slot in inv.slots)
            {
                if (slot != null && !slot.IsEmpty && slot.item != null)
                {
                    if (IsValidCombatWeapon(slot.item))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        public bool UpgradeBaseLevel(InventoryComponent inv = null)
        {
            if (weaponLevel >= EquipmentUpgradeEvaluator.MaxWeaponLevel) return false;

            if (!HasDummySword(inv))
            {
                return false;
            }

            int cost = GetNextUpgradeCost();
            var wallet = ServiceLocator.Resolve<IWalletService>();
            if (wallet != null && wallet.SpendGold(cost))
            {
                weaponLevel++;
                RecalculateStats();

                var fct = ServiceLocator.Resolve<IFloatingTextService>();
                if (fct != null)
                {
                    fct.SpawnText(
                        transform.position + Vector3.up * 1.5f,
                        $"Weapon Upgraded to Lv.{weaponLevel}!",
                        new Color(0.2f, 0.95f, 0.4f));
                }

                OnUpgradesChanged?.Invoke();
                FarmBeware.Core.Runtime.NarrativeTelemetry.ReportWeaponUpgraded(weaponLevel, sweetPotatoPathUnlocked, taroPathUnlocked, cornPathUnlocked);
                FarmBeware.Core.Runtime.NarrativeTelemetry.ReportWeaponProgressChanged(weaponLevel, (int)activeSpecialization, specializationNodeLevel);
                var armor = PlayerArmorUpgradeState.Instance;
                int equippedArmorPieces = armor != null ? armor.GetAggregatedArmorStats().EquippedArmorPieceCount : 0;
                FarmBeware.Core.Runtime.AchievementTelemetryHooks.ReportEquipmentSnapshot(
                    weaponLevel,
                    armor != null ? armor.armorLevel : 1,
                    equippedArmorPieces,
                    (int)activeSpecialization,
                    specializationNodeLevel,
                    hasEverUnlockedSweetPotato || sweetPotatoPathUnlocked,
                    hasEverUnlockedTaro || taroPathUnlocked,
                    hasEverUnlockedCorn || cornPathUnlocked,
                    cost);
                return true;
            }

            return false;
        }

        /// <summary>
        /// Selects and commits to the single active specialization path. Enforces weapon ownership and Node 1 material/gold gating.
        /// </summary>
        public bool SelectSpecialization(SpecializationPath path, InventoryComponent inv = null)
        {
            if (path == SpecializationPath.None) return false;

            if (activeSpecialization != SpecializationPath.None && activeSpecialization != path)
            {
                return false;
            }

            if (!HasDummySword(inv))
            {
                return false;
            }

            if (inv == null)
            {
                var player = GameObject.FindWithTag("Player");
                if (player == null) player = GameObject.Find("Player");
                if (player != null) inv = player.GetComponent<InventoryComponent>();
            }

            var node1 = EquipmentUpgradeEvaluator.GetNodeInfo(path, 1);
            if (!string.IsNullOrEmpty(node1.RequiredMaterialId) && node1.RequiredMaterialCount > 0)
            {
                var db = ResolveItemDatabase();
                var mat = db?.GetItem(node1.RequiredMaterialId);
                int matCount = (mat != null && inv != null) ? inv.CountItem(mat) : 0;
                if (matCount < node1.RequiredMaterialCount)
                {
                    Debug.LogWarning($"[PlayerWeaponUpgradeState] Cannot commit doctrine {path}: Requires {node1.RequiredMaterialCount}x {node1.RequiredMaterialId} (has {matCount})!");
                    return false;
                }
            }

            var wallet = ServiceLocator.Resolve<IWalletService>();
            if (wallet != null && node1.GoldCost > 0 && !wallet.CanAfford(node1.GoldCost))
            {
                Debug.LogWarning($"[PlayerWeaponUpgradeState] Cannot commit doctrine {path}: Requires {node1.GoldCost} gold!");
                return false;
            }

            activeSpecialization = path;
            specializationNodeLevel = 0; // ready for Node 1 unlock
            RecalculateStats();

            // Automatically unlock Node 1 using the materials & gold
            bool unlockedNode1 = UpgradeActiveSpecialization(inv);
            if (!unlockedNode1)
            {
                // If unlock failed, revert
                activeSpecialization = SpecializationPath.None;
                specializationNodeLevel = 0;
                RecalculateStats();
                OnUpgradesChanged?.Invoke();
                return false;
            }

            OnUpgradesChanged?.Invoke();
            return true;
        }

        private static ItemDatabase ResolveItemDatabase()
        {
            ItemDatabase db = ItemDatabase.Instance;
            if (db == null) db = Resources.Load<ItemDatabase>("Database/ItemDatabase");
            return db;
        }

        public bool UpgradeActiveSpecialization(InventoryComponent inv = null)
        {
            if (activeSpecialization == SpecializationPath.None) return false;
            if (specializationNodeLevel >= EquipmentUpgradeEvaluator.MaxSpecializationNodeLevel) return false;

            if (!HasDummySword(inv))
            {
                Debug.LogWarning("[PlayerWeaponUpgradeState] Cannot upgrade specialization doctrine: Player does not possess weapon!");
                return false;
            }

            int nextNodeLevel = specializationNodeLevel + 1;
            var nodeInfo = EquipmentUpgradeEvaluator.GetNodeInfo(activeSpecialization, nextNodeLevel);

            if (nodeInfo.IsUltimate && totalBossesDefeated < nodeInfo.RequiredBossKills)
            {
                Debug.LogWarning($"[PlayerWeaponUpgradeState] Ultimate requires {nodeInfo.RequiredBossKills} boss kills! Current: {totalBossesDefeated}");
                return false;
            }

            var wallet = ServiceLocator.Resolve<IWalletService>();
            if (wallet == null || !wallet.CanAfford(nodeInfo.GoldCost))
            {
                Debug.LogWarning("[PlayerWeaponUpgradeState] Insufficient gold for specialization node!");
                return false;
            }

            if (inv == null)
            {
                var player = GameObject.FindWithTag("Player");
                if (player == null) player = GameObject.Find("Player");
                if (player != null) inv = player.GetComponent<InventoryComponent>();
            }

            ItemData requiredItem = null;
            if (!string.IsNullOrEmpty(nodeInfo.RequiredMaterialId) && nodeInfo.RequiredMaterialCount > 0)
            {
                var db = ResolveItemDatabase();
                requiredItem = db != null ? db.GetItem(nodeInfo.RequiredMaterialId) : null;
                if (requiredItem == null || inv == null || inv.CountItem(requiredItem) < nodeInfo.RequiredMaterialCount)
                {
                    Debug.LogWarning($"[PlayerWeaponUpgradeState] Insufficient materials ({nodeInfo.RequiredMaterialId} x{nodeInfo.RequiredMaterialCount})!");
                    return false;
                }
            }

            // Deduct costs
            wallet.SpendGold(nodeInfo.GoldCost);
            if (requiredItem != null && inv != null)
            {
                inv.RemoveItem(requiredItem, nodeInfo.RequiredMaterialCount);
            }

            specializationNodeLevel = nextNodeLevel;
            RecordHistoricalUnlock(activeSpecialization);
            RecalculateStats();

            // Corn Doctrine Node 1 rewards the Homestead Slingshot
            if (activeSpecialization == SpecializationPath.Corn && specializationNodeLevel == 1)
            {
                var db = ResolveItemDatabase();
                var slingshot = db?.GetItem("tool_weapon_corn_repeater");
                if (slingshot != null)
                {
                    int remainder = inv != null ? inv.AddItemReturningRemainder(slingshot, 1) : 1;
                    if (remainder > 0)
                    {
                        Vector3 dropOrigin = inv != null ? inv.transform.position : transform.position;
                        FeaturesCombat.WorldItemPickup.Spawn(
                            dropOrigin,
                            slingshot,
                            remainder,
                            Vector3.up * 0.5f + transform.forward * 0.6f);
                        Debug.LogWarning("[PlayerWeaponUpgradeState] Backpack full! Dropped Homestead Slingshot onto the ground near player.");
                    }
                    else
                    {
                        Debug.Log("[PlayerWeaponUpgradeState] 🏹 Awarded Homestead Slingshot for unlocking Corn Doctrine Node 1!");
                    }
                }
            }

            var fct = ServiceLocator.Resolve<IFloatingTextService>();
            if (fct != null)
            {
                fct.SpawnText(
                    transform.position + Vector3.up * 1.5f,
                    $"{nodeInfo.Title} Unlocked!",
                    new Color(0.95f, 0.85f, 0.25f));
            }

            OnUpgradesChanged?.Invoke();
            FarmBeware.Core.Runtime.NarrativeTelemetry.ReportWeaponUpgraded(weaponLevel, sweetPotatoPathUnlocked, taroPathUnlocked, cornPathUnlocked);
            FarmBeware.Core.Runtime.NarrativeTelemetry.ReportWeaponProgressChanged(weaponLevel, (int)activeSpecialization, specializationNodeLevel);
            var armor = PlayerArmorUpgradeState.Instance;
            int equippedArmorPieces = armor != null ? armor.GetAggregatedArmorStats().EquippedArmorPieceCount : 0;
            FarmBeware.Core.Runtime.AchievementTelemetryHooks.ReportEquipmentSnapshot(
                weaponLevel,
                armor != null ? armor.armorLevel : 1,
                equippedArmorPieces,
                (int)activeSpecialization,
                specializationNodeLevel,
                hasEverUnlockedSweetPotato || sweetPotatoPathUnlocked,
                hasEverUnlockedTaro || taroPathUnlocked,
                hasEverUnlockedCorn || cornPathUnlocked,
                nodeInfo.GoldCost);
            return true;
        }

        /// <summary>
        /// Resets the currently active specialization path so the player can commit to a different doctrine
        /// while preserving historical unlocks for achievement progression (e.g. Triple Threat).
        /// </summary>
        public bool ResetSpecialization()
        {
            if (activeSpecialization == SpecializationPath.None && specializationNodeLevel == 0)
            {
                return false;
            }

            if (specializationNodeLevel > 0)
            {
                RecordHistoricalUnlock(activeSpecialization);
            }

            activeSpecialization = SpecializationPath.None;
            specializationNodeLevel = 0;
            RecalculateStats();
            OnUpgradesChanged?.Invoke();
            return true;
        }

        /// <summary>
        /// Switches to a different specialization path by resetting the active path first,
        /// restoring the previous path if the new Node 1 unlock fails.
        /// </summary>
        public bool SwitchSpecialization(SpecializationPath newPath, InventoryComponent inv = null)
        {
            if (newPath == SpecializationPath.None) return false;
            if (activeSpecialization == newPath) return true;

            var prevPath = activeSpecialization;
            int prevLevel = specializationNodeLevel;

            if (prevPath != SpecializationPath.None)
            {
                ResetSpecialization();
            }

            if (SelectSpecialization(newPath, inv))
            {
                return true;
            }

            activeSpecialization = prevPath;
            specializationNodeLevel = prevLevel;
            RecalculateStats();
            OnUpgradesChanged?.Invoke();
            return false;
        }

        public void IncrementBossKill()
        {
            totalBossesDefeated++;
        }

        // Legacy wrapper preserving old signature
        public bool UnlockSpecialPath(string pathName, int goldCost, ItemData requiredMat, int matCount, InventoryComponent inv)
        {
            if (Enum.TryParse<SpecializationPath>(pathName, true, out var path))
            {
                if (activeSpecialization != SpecializationPath.None && activeSpecialization != path)
                {
                    return false;
                }

                activeSpecialization = path;
                specializationNodeLevel = Math.Max(1, specializationNodeLevel + 1);
                RecalculateStats();
                OnUpgradesChanged?.Invoke();
                return true;
            }
            return false;
        }
    }
}
