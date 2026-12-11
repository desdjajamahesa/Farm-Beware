using UnityEngine;
using FarmBeware.Core.Runtime;
using FeaturesFarming;
using FeaturesInteraction;
using FeaturesKitchen;
using FeaturesSaveSystem.Contributors;
using FeaturesSaveSystem.Core;

namespace FeaturesSaveSystem
{
    public partial class SaveSystemManager
    {
        #region Game State Capture & Apply

        private SaveStateOrchestrator _stateOrchestrator;
        private SaveContributorContext _contributorContext;

        private void EnsureOrchestratorInitialized()
        {
            if (_contributorContext == null)
            {
                _contributorContext = new SaveContributorContext();
            }

            if (_stateOrchestrator != null)
            {
                return;
            }

            _stateOrchestrator = new SaveStateOrchestrator();
            _stateOrchestrator.Register(new PlayerAndEquipmentSaveContributor());
            _stateOrchestrator.Register(new EconomyAndContainersSaveContributor());
            _stateOrchestrator.Register(new KitchenAndWaterSaveContributor());
            _stateOrchestrator.Register(new TimeAndAtmosphereSaveContributor());
            _stateOrchestrator.Register(new CombatAndFarmingSaveContributor());
            _stateOrchestrator.Register(new ProgressionSaveContributor());
        }

        private void ClearStateCaptureCaches()
        {
            if (_stateOrchestrator != null)
            {
                _stateOrchestrator.ClearAllCaches(_contributorContext);
            }
            else if (_contributorContext != null)
            {
                _contributorContext.ClearCaches();
            }
        }

        private GameSaveData CaptureCurrentGameState()
        {
            EnsureOrchestratorInitialized();
            _contributorContext.BeginPass();

            var data = new GameSaveData
            {
                saveVersion = 1
            };

            _stateOrchestrator.CaptureAll(data, _contributorContext);
            return data;
        }

        /// <summary>
        /// Restores and clamps (&gt;= 1) V0.4 Homestead/Kitchen/Water upgrade levels BEFORE restoring water volumes
        /// or active stove burner slots, preserving backward compatibility with Alpha 0.3.0 saves.
        /// </summary>
        public static void RestoreV04HomesteadLevelsAndWater(
            GameSaveData data,
            KitchenSinkInteractable kitchenSink,
            KitchenStove kitchenStove,
            PlayerWaterBottle waterBottle,
            PlantWaterer plantWaterer)
        {
            if (data == null) return;

            if (kitchenSink != null)
            {
                kitchenSink.SetSinkLevel(Mathf.Max(1, data.kitchenSinkLevel));
            }

            if (kitchenStove != null)
            {
                kitchenStove.SetStoveLevel(Mathf.Max(1, data.kitchenStoveLevel));
            }

            if (waterBottle != null)
            {
                int bottleLv = Mathf.Max(1, data.waterBottleLevel);
                waterBottle.SetBottleLevel(bottleLv);
                float maxCap = waterBottle.MaxWater;
                float bottleAmt = data.waterBottleAmount >= 0f ? Mathf.Clamp(data.waterBottleAmount, 0f, maxCap) : maxCap;
                waterBottle.SetWater(bottleAmt);
            }

            if (plantWaterer != null)
            {
                int watererLv = Mathf.Max(1, data.plantWatererLevel);
                plantWaterer.SetWatererLevel(watererLv);
                float maxCap = plantWaterer.MaxWater;
                float plantAmt = data.plantWatererAmount >= 0f ? Mathf.Clamp(data.plantWatererAmount, 0f, maxCap) : maxCap;
                plantWaterer.SetWater(plantAmt);
            }
        }

        private void ApplyLoadedGameState(GameSaveData data)
        {
            if (data == null)
            {
                return;
            }

            EnsureOrchestratorInitialized();
            _contributorContext.BeginPass();
            _stateOrchestrator.HydrateAll(data, _contributorContext);
        }

        private void ClearAllContainerInventories(bool includeStorageChests = true)
        {
            EnsureOrchestratorInitialized();
            EconomyAndContainersSaveContributor.ClearAllContainerInventories(_contributorContext, includeStorageChests);
        }

        private string GetCurrentPlayerLocationName()
        {
            GameObject player = SaveContributorContext.FindPlayerGameObject();
            if (player != null)
            {
                InteractionZone zone = player.GetComponentInChildren<InteractionZone>();
                if (zone == null)
                {
                    InteractionZone[] zones = FindObjectsByType<InteractionZone>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                    for (int i = 0; i < zones.Length; i++)
                    {
                        InteractionZone z = zones[i];
                        if (z != null && z.ContainsPoint(player.transform.position))
                        {
                            return z.gameObject.name.Replace("Zone", "");
                        }
                    }
                }
                else
                {
                    return zone.gameObject.name.Replace("Zone", "");
                }
            }

            return "Bedroom";
        }

        private ItemData ResolveItem(string itemId)
        {
            EnsureOrchestratorInitialized();
            return _contributorContext.ResolveItem(itemId);
        }

        private void ShowNotification(string msg, Color col)
        {
            if (ServiceLocator.TryResolve<IFloatingTextService>(out var fct) && fct != null)
            {
                GameObject player = SaveContributorContext.FindPlayerGameObject();
                Vector3 pos = player != null ? player.transform.position + Vector3.up * 1.8f : Vector3.zero;
                fct.SpawnText(pos, msg, col);
            }
        }

        #endregion
    }
}
