namespace ClickIt.Features.Labels.Application
{
    internal sealed class LabelMechanicResolutionService(
        GameController? gameController,
        Func<IReadOnlyList<LabelOnGround>?, ClickSettings> createClickSettings,
        IWorldItemMetadataPolicy worldItemMetadataPolicy,
        InventoryInteractionPolicy inventoryInteractionPolicy)
    {
        private readonly GameController? _gameController = gameController;
        private readonly Func<IReadOnlyList<LabelOnGround>?, ClickSettings> _createClickSettings = createClickSettings;
        private readonly IWorldItemMetadataPolicy _worldItemMetadataPolicy = worldItemMetadataPolicy;
        private readonly InventoryInteractionPolicy _inventoryInteractionPolicy = inventoryInteractionPolicy;

        public string? GetMechanicIdForLabel(LabelOnGround? label)
            => GetMechanicIdForLabel(label, null);

        public string? GetMechanicIdForLabel(LabelOnGround? label, IReadOnlyList<LabelOnGround>? labels)
        {
            if (label == null || GetEligibleItem(label) is not { } item)
                return null;

            return ResolveMechanicId(label, item, _createClickSettings(labels));
        }

        internal Func<LabelOnGround, Entity, string?> CreateMechanicScan()
        {
            ClickSettings? clickSettings = null;
            return (label, item) => LabelTargetabilityPolicy.IsEntityTargetableForClick(label, item)
                ? ResolveMechanicId(label, item, clickSettings ??= _createClickSettings(null))
                : null;
        }

        private static Entity? GetEligibleItem(LabelOnGround label)
            => label.ItemOnGround is { } item && LabelTargetabilityPolicy.IsEntityTargetableForClick(label, item) ? item : null;

        public string? ResolveMechanicId(LabelOnGround label, Entity item, ClickSettings clickSettings)
            => MechanicClassifier.GetClickableMechanicId(label, item, clickSettings, _gameController, _worldItemMetadataPolicy, _inventoryInteractionPolicy);
    }
}
