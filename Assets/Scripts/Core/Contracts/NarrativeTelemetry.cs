using System;
using UnityEngine;

namespace FarmBeware.Core.Runtime
{
    /// <summary>
    /// Decoupled provider returning contextual Greenhollow &amp; Heartroot merchant greetings per campaign arc.
    /// Registered in ServiceLocator so Economy UI can query Storyline context without asmdef coupling.
    /// </summary>
    public interface IMerchantDialogueProvider
    {
        /// <summary>Returns a single-line contextual merchant greeting for the given day and arc.</summary>
        string GetMerchantGreeting(int day, int arcChapter, bool isBossDay, bool isPostEnding);
    }

    /// <summary>
    /// Decoupled narrative telemetry event bus in Core.Runtime.
    /// Preserves acyclic assembly boundaries by allowing external subsystems
    /// (Workbench, Environment, House triggers) to publish gameplay telemetry
    /// without direct asmdef coupling to the Storyline module.
    /// </summary>
    public static class NarrativeTelemetry
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            OnPlayerSafeZoneChanged = null;
            OnWeaponUpgraded = null;
            OnWeaponProgressChanged = null;
            OnCropWashed = null;
        }

        /// <summary>Fired when the player enters or exits a safe house interior.</summary>
        public static event Action<bool> OnPlayerSafeZoneChanged;

        /// <summary>Fired when weapon upgrades or special biochemical paths change.</summary>
        public static event Action<int, bool, bool, bool> OnWeaponUpgraded;

        /// <summary>Fired when V0.4 weapon base level or specialization tree progression changes.</summary>
        public static event Action<int, int, int> OnWeaponProgressChanged;

        /// <summary>Reports change in safe house interior state.</summary>
        public static void ReportSafeZoneChanged(bool isInside)
        {
            OnPlayerSafeZoneChanged?.Invoke(isInside);
        }

        /// <summary>Reports weapon upgrade and path unlocks.</summary>
        public static void ReportWeaponUpgraded(int weaponLevel, bool sweetPotato, bool taro, bool corn)
        {
            OnWeaponUpgraded?.Invoke(weaponLevel, sweetPotato, taro, corn);
        }

        /// <summary>Reports V0.4 weapon base level, active specialization path, and node level.</summary>
        public static void ReportWeaponProgressChanged(int weaponLevel, int specializationPath, int specNodeLevel)
        {
            OnWeaponProgressChanged?.Invoke(weaponLevel, specializationPath, specNodeLevel);
        }

        /// <summary>Fired when a crop is washed in the kitchen sink.</summary>
        public static event Action<string, int> OnCropWashed;

        /// <summary>Reports crop washing at the kitchen sink.</summary>
        public static void ReportCropWashed(string cropName, int count)
        {
            OnCropWashed?.Invoke(cropName, count);
        }
    }
}
