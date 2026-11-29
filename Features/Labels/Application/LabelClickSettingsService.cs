namespace ClickIt.Features.Labels.Application
{
    internal sealed class LabelClickSettingsService(
        ClickItSettings settings,
        IMechanicPrioritySnapshotProvider mechanicPrioritySnapshotProvider,
        Func<IReadOnlyList<LabelOnGround>?, bool> hasLazyModeRestrictedItems,
        Func<Keys, bool> isClickHotkeyHeld,
        GameController? gameController = null)
    {
        private readonly ClickSettingsFactory _factory = new(
            settings,
            mechanicPrioritySnapshotProvider,
            hasLazyModeRestrictedItems,
            isClickHotkeyHeld,
            gameController);

        public ClickSettings Create(IReadOnlyList<LabelOnGround>? allLabels)
            => _factory.Create(allLabels);
    }
}
