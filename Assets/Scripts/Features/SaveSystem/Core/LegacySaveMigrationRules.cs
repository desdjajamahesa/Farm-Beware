using System;
using System.Collections.Generic;

namespace FeaturesSaveSystem
{
    /// <summary>
    /// Pure C# backward-compatibility rules for hydrating legacy save payloads
    /// without wiping scene-default storage chests when legacy saves omit Storage entries.
    /// </summary>
    public static class LegacySaveMigrationRules
    {
        /// <summary>
        /// Returns true when a serialized container ID identifies a StorageChest container.
        /// </summary>
        public static bool IsStorageContainerId(string containerId)
        {
            if (string.IsNullOrEmpty(containerId))
            {
                return false;
            }

            return containerId.StartsWith("Storage:", StringComparison.Ordinal) ||
                   string.Equals(containerId, "StorageChest", StringComparison.Ordinal);
        }

        /// <summary>
        /// Returns true when the loaded save payload lacks any explicit Storage container entry
        /// (for example, legacy v0.2.2 JSON where JsonUtility leaves omitted lists empty/non-null),
        /// indicating default StorageChest contents must be preserved rather than cleared.
        /// </summary>
        public static bool ShouldPreserveDefaultStorageContainers(IReadOnlyList<SavedContainerInventory> containerInventories)
        {
            if (containerInventories == null || containerInventories.Count == 0)
            {
                return true;
            }

            for (int i = 0; i < containerInventories.Count; i++)
            {
                SavedContainerInventory entry = containerInventories[i];
                if (entry != null && IsStorageContainerId(entry.containerId))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
