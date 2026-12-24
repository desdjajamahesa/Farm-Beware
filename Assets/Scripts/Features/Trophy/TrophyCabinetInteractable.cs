using UnityEngine;

namespace FeaturesInteraction
{
    // Cabinet-specific interaction: enters First-Person Trophy mode
    // while opening the Cabinet <-> Rack UI (Cabinet inventory serves as the source
    // of trophies that can be dragged onto the rack / 3D Snap Points).
    [RequireComponent(typeof(InventoryComponent))]
    public class TrophyCabinetInteractable : MonoBehaviour, IInteractable
    {
        public void Interact(GameObject interactor)
        {
            // Report narrative telemetry for trophy inspection
            FarmBeware.Core.Runtime.NarrativeTelemetryHooks.ReportTrophyInspected();

            // Open Cabinet-ONLY UI first so TrophySystemManager sits on top of ModalStackManager
            // and a single Esc press exits both Trophy Mode and the cabinet panel cleanly.
            if (InventoryManagerUI.Instance != null)
            {
                InventoryComponent cabinetInv = GetComponent<InventoryComponent>();
                InventoryManagerUI.Instance.OpenTrophyCabinetUI(cabinetInv, null);
            }

            // Enter trophy mode (lock player input + switch camera to rack + push onto ModalStack).
            if (TrophySystemManager.Instance != null)
                TrophySystemManager.Instance.EnterTrophyMode();
        }
    }
}