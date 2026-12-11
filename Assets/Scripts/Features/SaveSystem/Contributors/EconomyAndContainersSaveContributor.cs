using System;
using System.Collections.Generic;
using UnityEngine;
using FarmBeware.Core.Runtime;
using FeaturesEconomy;
using FeaturesInteraction;
using FeaturesKitchen;
using FeaturesSaveSystem.Core;

namespace FeaturesSaveSystem.Contributors
{
    /// <summary>
    /// Captures and hydrates player wallet, daily market economy stats, and all world container
    /// inventories while preserving legacy v0.2.2 StorageChest fallback behavior.
    /// </summary>
    public sealed class EconomyAndContainersSaveContributor : ISaveStateContributor
    {
        public string ContributorId => "EconomyAndContainers";
        public int CaptureOrder => 200;
        public int HydrationOrder => 200;

        public void Capture(GameSaveData data, SaveContributorContext context)
        {
            if (data == null || context == null)
            {
                return;
            }

            if (ServiceLocator.TryResolve<IWalletService>(out var walletSvc) && walletSvc != null)
            {
                data.gold = walletSvc.CurrentGold;
            }
            else
            {
                PlayerWallet wallet = context.ResolvePlayerWallet();
                if (wallet != null)
                {
                    data.gold = wallet.CurrentGold;
                }
            }

            DailyEconomyManager economy = context.ResolveDailyEconomy();
            if (economy != null)
            {
                data.sweetPotatoPrice = economy.SweetPotatoPrice;
                data.taroPrice = economy.TaroPrice;
                data.cornPrice = economy.CornPrice;
                data.dailyCropsHarvested = economy.dailyCropsHarvested;
                data.dailyCropsSold = economy.dailyCropsSold;
                data.dailyGoldEarnedTrading = economy.dailyGoldEarnedTrading;
                data.dailyMonstersSlain = economy.dailyMonstersSlain;
                data.dailyGoldEarnedCombat = economy.dailyGoldEarnedCombat;
            }

            CaptureContainerInventories(data, context);
        }

        public void Hydrate(GameSaveData data, SaveContributorContext context)
        {
            if (data == null || context == null)
            {
                return;
            }

            PlayerWallet wallet = context.ResolvePlayerWallet();
            if (wallet != null)
            {
                wallet.SetGold(data.gold);
            }

            RestoreContainerInventories(data, context);

            DailyEconomyManager economy = context.ResolveDailyEconomy();
            if (economy != null && data.sweetPotatoPrice > 0)
            {
                economy.RestoreEconomyState(
                    data.sweetPotatoPrice,
                    data.taroPrice,
                    data.cornPrice,
                    data.dailyCropsHarvested,
                    data.dailyCropsSold,
                    data.dailyGoldEarnedTrading,
                    data.dailyMonstersSlain,
                    data.dailyGoldEarnedCombat);
            }
        }

        public void ClearCaches()
        {
        }

        public static void ClearAllContainerInventories(SaveContributorContext context, bool includeStorageChests = true)
        {
            if (context == null)
            {
                return;
            }

            RefrigeratorInteractable fridge = context.ResolveRefrigerator();
            if (fridge != null && fridge.TryGetComponent<InventoryComponent>(out var fridgeInv))
            {
                SaveContributorContext.ClearInventorySlots(fridgeInv);
            }

            KitchenSinkInteractable sink = context.ResolveKitchenSink();
            if (sink != null && sink.TryGetComponent<InventoryComponent>(out var sinkInv))
            {
                SaveContributorContext.ClearInventorySlots(sinkInv);
            }

            TrophySystemManager trophy = context.ResolveTrophyManager();
            if (trophy != null)
            {
                SaveContributorContext.ClearInventorySlots(trophy.CabinetInventory);
                SaveContributorContext.ClearInventorySlots(trophy.RackInventory);
            }

            if (includeStorageChests)
            {
                StorageInteractable[] allStorages = UnityEngine.Object.FindObjectsByType<StorageInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                if (allStorages != null)
                {
                    for (int i = 0; i < allStorages.Length; i++)
                    {
                        StorageInteractable st = allStorages[i];
                        if (st != null && st.TryGetComponent<InventoryComponent>(out var stInv))
                        {
                            SaveContributorContext.ClearInventorySlots(stInv);
                        }
                    }
                }
            }
        }

        private static void CaptureContainerInventories(GameSaveData data, SaveContributorContext context)
        {
            RefrigeratorInteractable fridge = context.ResolveRefrigerator();
            if (fridge != null && fridge.TryGetComponent<InventoryComponent>(out var fridgeInv))
            {
                CaptureNamedContainer(data, "Refrigerator", fridgeInv);
            }

            KitchenSinkInteractable sink = context.ResolveKitchenSink();
            if (sink != null && sink.TryGetComponent<InventoryComponent>(out var sinkInv))
            {
                CaptureNamedContainer(data, "KitchenSink", sinkInv);
            }

            TrophySystemManager trophy = context.ResolveTrophyManager();
            if (trophy != null)
            {
                CaptureNamedContainer(data, "TrophyCabinet", trophy.CabinetInventory);
                CaptureNamedContainer(data, "TrophyRack", trophy.RackInventory);
            }

            StorageInteractable[] storageChests = UnityEngine.Object.FindObjectsByType<StorageInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (storageChests != null)
            {
                for (int i = 0; i < storageChests.Length; i++)
                {
                    StorageInteractable storage = storageChests[i];
                    if (storage == null || !storage.TryGetComponent<InventoryComponent>(out var stInv))
                    {
                        continue;
                    }

                    stInv.EnsureSlotsAllocated();
                    CaptureNamedContainer(data, SaveContributorContext.GetStorageContainerKey(storage), stInv);
                }
            }
        }

        private static void CaptureNamedContainer(GameSaveData data, string containerId, InventoryComponent inv)
        {
            if (inv == null || inv.slots == null)
            {
                return;
            }

            var saved = new SavedContainerInventory { containerId = containerId };
            SaveContributorContext.CaptureInventorySlots(inv, saved.slots);
            data.containerInventories.Add(saved);
        }

        private static void RestoreContainerInventories(GameSaveData data, SaveContributorContext context)
        {
            bool preserveDefaultStorage = LegacySaveMigrationRules.ShouldPreserveDefaultStorageContainers(data.containerInventories);
            ClearAllContainerInventories(context, includeStorageChests: !preserveDefaultStorage);
            if (data.containerInventories == null)
            {
                return;
            }

            StorageInteractable[] storageChests = UnityEngine.Object.FindObjectsByType<StorageInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Dictionary<string, StorageInteractable> storageByKey = null;
            Dictionary<string, StorageInteractable> storageByName = null;
            if (storageChests != null && storageChests.Length > 0)
            {
                storageByKey = new Dictionary<string, StorageInteractable>(storageChests.Length, StringComparer.Ordinal);
                storageByName = new Dictionary<string, StorageInteractable>(storageChests.Length, StringComparer.Ordinal);
                for (int i = 0; i < storageChests.Length; i++)
                {
                    StorageInteractable st = storageChests[i];
                    if (st == null) continue;
                    string key = SaveContributorContext.GetStorageContainerKey(st);
                    if (!storageByKey.ContainsKey(key))
                    {
                        storageByKey.Add(key, st);
                    }
                    if (!storageByName.ContainsKey(st.gameObject.name))
                    {
                        storageByName.Add(st.gameObject.name, st);
                    }
                }
            }

            for (int i = 0; i < data.containerInventories.Count; i++)
            {
                SavedContainerInventory container = data.containerInventories[i];
                if (container == null || string.IsNullOrEmpty(container.containerId))
                {
                    continue;
                }

                InventoryComponent targetInv = ResolveTargetContainerInventory(
                    container.containerId,
                    context,
                    storageByKey,
                    storageByName);

                if (targetInv != null)
                {
                    SaveContributorContext.RestoreInventorySlots(targetInv, container.slots, context.ResolveItem);
                }
            }
        }

        private static InventoryComponent ResolveTargetContainerInventory(
            string containerId,
            SaveContributorContext context,
            Dictionary<string, StorageInteractable> storageByKey,
            Dictionary<string, StorageInteractable> storageByName)
        {
            if (containerId == "Refrigerator")
            {
                RefrigeratorInteractable fridge = context.ResolveRefrigerator();
                return fridge != null ? fridge.GetComponent<InventoryComponent>() : null;
            }

            if (containerId == "KitchenSink")
            {
                KitchenSinkInteractable sink = context.ResolveKitchenSink();
                return sink != null ? sink.GetComponent<InventoryComponent>() : null;
            }

            if (containerId == "TrophyCabinet")
            {
                TrophySystemManager trophy = context.ResolveTrophyManager();
                return trophy != null ? trophy.CabinetInventory : null;
            }

            if (containerId == "TrophyRack")
            {
                TrophySystemManager trophy = context.ResolveTrophyManager();
                return trophy != null ? trophy.RackInventory : null;
            }

            if (LegacySaveMigrationRules.IsStorageContainerId(containerId))
            {
                StorageInteractable targetStorage = null;
                if (storageByKey != null && !storageByKey.TryGetValue(containerId, out targetStorage) && storageByName != null)
                {
                    string fallbackName = containerId.StartsWith("Storage:", StringComparison.Ordinal)
                        ? containerId.Substring("Storage:".Length)
                        : containerId;
                    int lastSlash = fallbackName.LastIndexOf('/');
                    if (lastSlash >= 0 && lastSlash < fallbackName.Length - 1)
                    {
                        fallbackName = fallbackName.Substring(lastSlash + 1);
                    }
                    storageByName.TryGetValue(fallbackName, out targetStorage);
                }

                if (targetStorage != null && targetStorage.TryGetComponent<InventoryComponent>(out var stInv))
                {
                    stInv.EnsureSlotsAllocated();
                    return stInv;
                }
            }

            return null;
        }
    }
}
