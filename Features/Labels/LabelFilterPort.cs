namespace ClickIt.Features.Labels
{
    public sealed partial class LabelFilterPort : ILabelInteractionPort
    {
        private readonly ClickItSettings _settings;
        private readonly EssenceService _essenceService;
        private readonly ErrorHandler _errorHandler;
        private readonly GameController? _gameController;
        private readonly Func<IReadOnlyList<LabelOnGround>?, bool>? _isLabelSnapshotUnavailable;
        private readonly Func<bool>? _isClickHotkeyActive;
        private readonly IWorldItemMetadataPolicy _worldItemMetadataPolicy = new WorldItemMetadataPolicy();
        private readonly IMechanicPrioritySnapshotProvider _mechanicPrioritySnapshotService = new MechanicPrioritySnapshotService();
        private readonly LabelSelectionDiagnostics _labelSelectionDiagnostics = new(100);
        private InventoryDomainServices? _inventoryDomainServices;

        internal LabelFilterPort(ClickItSettings settings, EssenceService essenceService, ErrorHandler errorHandler, GameController? gameController,
            Func<IReadOnlyList<LabelOnGround>?, bool>? isLabelSnapshotUnavailable = null,
            Func<bool>? isClickHotkeyActive = null)
        {
            _settings = settings;
            _essenceService = essenceService;
            _errorHandler = errorHandler;
            _gameController = gameController;
            _isLabelSnapshotUnavailable = isLabelSnapshotUnavailable;
            _isClickHotkeyActive = isClickHotkeyActive;
        }

        public SelectionDebugSummary GetSelectionDebugSummary(IReadOnlyList<LabelOnGround>? allLabels, int startIndex, int maxCount)
            => LabelDebugService.GetSelectionDebugSummary(allLabels, startIndex, maxCount);

        public void LogSelectionDiagnostics(IReadOnlyList<LabelOnGround>? allLabels, int startIndex, int maxCount)
            => LabelDebugService.LogSelectionDiagnostics(allLabels, startIndex, maxCount);

        public string? GetMechanicIdForLabel(LabelOnGround? label)
            => LabelMechanicResolutionService.GetMechanicIdForLabel(label);

        public Func<LabelOnGround, Entity, string?> CreateMechanicScan()
            => LabelMechanicResolutionService.CreateMechanicScan();

        public string? GetMechanicIdForLabelInContext(LabelOnGround? label, IReadOnlyList<LabelOnGround>? labels)
            => LabelMechanicResolutionService.GetMechanicIdForLabel(label, labels);

        public bool ShouldCorruptEssence(LabelOnGround label)
            => _essenceService.ShouldCorruptEssence(label.Label);

        internal void PrepareInventoryForFirstUse()
            => InventoryInteractionPolicy.PrepareForFirstUse();

        internal void WarmInventoryForFirstUse()
            => InventoryProbeService.WarmForFirstUse(_gameController);

        private bool ShouldCaptureLabelDebug()
            => _settings.DebugMode.Value && _settings.DebugShowLabels.Value;
    }
}
