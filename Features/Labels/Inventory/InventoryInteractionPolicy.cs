namespace ClickIt.Features.Labels.Inventory
{
    internal sealed class InventoryInteractionPolicy(
        InventoryProbeService probeService,
        InventoryItemEntityService itemEntityService,
        InventoryPickupPolicyEngine pickupPolicy,
        string stoneOfPassageMetadataIdentifier)
    {
        private readonly InventoryProbeService _probeService = probeService;
        private readonly InventoryItemEntityService _itemEntityService = itemEntityService;
        private readonly InventoryPickupPolicyEngine _pickupPolicy = pickupPolicy;
        private readonly string _stoneOfPassageMetadataIdentifier = stoneOfPassageMetadataIdentifier;

        internal void PrepareForFirstUse()
        {
            RuntimeMethodPreparation.Prepare((Func<Entity, GameController?, bool>)ShouldAllowWorldItemWhenInventoryFull);
            _pickupPolicy.PrepareForFirstUse();
        }

        public bool ShouldAllowWorldItemWhenInventoryFull(Entity groundItem, GameController? gameController)
            => _pickupPolicy.ShouldAllowWorldItemWhenInventoryFull(groundItem, gameController);

        internal IReadOnlyList<Entity> ReadCurrentInventoryItems(GameController gameController)
        {
            _itemEntityService.TryEnumerateInventoryItemEntities(gameController, out IReadOnlyList<Entity> items, refresh: true);
            return items;
        }

        internal bool IsInventoryDefinitelyEmpty(GameController gameController)
            => _itemEntityService.IsInventoryDefinitelyEmpty(gameController);

        public bool ShouldAllowClosedDoorPastMechanic(GameController? gameController)
        {
            bool hasStoneOfPassageInInventory = HasMetadataPathInInventory(gameController);
            if (hasStoneOfPassageInInventory)
                return true;

            _ = _probeService.IsInventoryFull(gameController, out InventoryFullProbe probe);
            return InventoryCoreLogic.ShouldAllowClosedDoorPastMechanic(hasStoneOfPassageInInventory, probe.Notes);
        }

        public void ClearForShutdown()
        {
            _probeService.ClearForShutdown();
            _itemEntityService.Dispose();
        }

        private bool HasMetadataPathInInventory(GameController? gameController)
        {
            if (string.IsNullOrWhiteSpace(_stoneOfPassageMetadataIdentifier))
                return false;

            if (!_itemEntityService.TryEnumerateInventoryItemEntities(gameController, out IReadOnlyList<Entity> inventoryItems))
                return false;

            for (int i = 0; i < inventoryItems.Count; i++)
            {
                Entity inventoryItem = inventoryItems[i];
                string metadataPath = inventoryItem?.Path ?? string.Empty;
                if (metadataPath.Contains(_stoneOfPassageMetadataIdentifier, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }
    }
}
