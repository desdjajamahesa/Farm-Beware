using System.Collections.Generic;
using FarmBeware.Core.Runtime;
using FeaturesInteraction;
using UnityEngine;

namespace FeaturesEconomy
{
    /// <summary>
    /// Interactive Commercial Trading Post shop counter component.
    /// Inherits shared catalog loading, gating, and MerchantShopUI opening from MerchantTableInteractable.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    [RequireComponent(typeof(WorldLabel))]
    [RequireComponent(typeof(Highlightable))]
    public class ShopInteractable : MerchantTableInteractable, IObstructionExempt
    {
        [Header("Trading Post Configuration")]
        [SerializeField] private string shopDisplayName = "Trading Post Merchant (Trade)";
        [SerializeField] private bool includeGeneralProvisions = true;

        protected override void Awake()
        {
            base.Awake();
            var label = GetComponent<WorldLabel>();
            if (label != null && (string.IsNullOrEmpty(label.displayName) || label.displayName == "Merchant Table (Trade)"))
                label.displayName = string.IsNullOrEmpty(shopDisplayName) ? "Trading Post Merchant (Trade)" : shopDisplayName;
        }

        public override void InitializeDefaultStock()
        {
            if (stockItems == null) stockItems = new List<ItemData>();
            if (includeGeneralProvisions || stockItems.Count == 0)
                base.InitializeDefaultStock();
        }

        public void EnsureTradingPostCatalog() => InitializeDefaultStock();

        public static GameObject CreateTradingPostShopCounter(Vector3 position, Quaternion rotation)
        {
            var counterGO = new GameObject("TradingPost_ShopCounter");
            counterGO.transform.SetPositionAndRotation(position, rotation);
            counterGO.layer = 0;
            counterGO.tag = "Untagged";

            var col = counterGO.AddComponent<BoxCollider>();
            col.size = new Vector3(2.4f, 1.2f, 1.4f);
            col.center = new Vector3(0f, 0.55f, 0f);
            col.isTrigger = false;

            counterGO.AddComponent<WorldLabel>().displayName = "Trading Post Merchant (Trade)";
            counterGO.AddComponent<Highlightable>();
            counterGO.AddComponent<ShopInteractable>().InitializeDefaultStock();
            return counterGO;
        }
    }
}
