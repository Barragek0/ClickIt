namespace ClickIt.Features.Labels
{
    internal interface ILabelInteractionPort
    {
        SelectionDebugSummary GetSelectionDebugSummary(IReadOnlyList<LabelOnGround>? allLabels, int startIndex, int maxCount);
        void LogSelectionDiagnostics(IReadOnlyList<LabelOnGround>? allLabels, int startIndex, int maxCount);
        string? GetMechanicIdForLabel(LabelOnGround? label);
        Func<LabelOnGround, Entity, string?> CreateMechanicScan() => (label, _) => GetMechanicIdForLabel(label);
        string? GetMechanicIdForLabelInContext(LabelOnGround? label, IReadOnlyList<LabelOnGround>? labels)
            => GetMechanicIdForLabel(label);
        int CachedGroundLabelCount => 0;
        bool HasCachedGroundLabels => CachedGroundLabelCount > 0;
        long GroundLabelCacheRevision => -1;
        PricingEligibilityVersion PricingEligibilityVersion => default;
        bool IsCachedGroundItemInventoryFull => true;
        int CopyCachedGroundLabels(Span<GroundLabelSnapshotCache.Snapshot> destination, out long revision)
        {
            revision = GroundLabelCacheRevision;
            return 0;
        }
        void ObserveTraversalLabel(LabelOnGround label, Entity entity, string mechanicId) { }
        bool IsCachedGroundLabelAllowed(GroundLabelSnapshotCache.Snapshot snapshot) => false;
        bool TryGetCachedTraversalLabel(LabelOnGround label, out GroundLabelSnapshotCache.Snapshot snapshot)
            => TryGetCachedGroundItem(label, out snapshot);
        bool TryGetCachedGroundItem(LabelOnGround label, out GroundLabelSnapshotCache.Snapshot snapshot)
        {
            snapshot = default;
            return false;
        }
        bool ShouldCorruptEssence(LabelOnGround label);
    }
}
