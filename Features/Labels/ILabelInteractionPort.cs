namespace ClickIt.Features.Labels
{
    internal interface ILabelInteractionPort
    {
        SelectionDebugSummary GetSelectionDebugSummary(IReadOnlyList<LabelOnGround>? allLabels, int startIndex, int maxCount);
        void LogSelectionDiagnostics(IReadOnlyList<LabelOnGround>? allLabels, int startIndex, int maxCount);
        string? GetMechanicIdForLabel(LabelOnGround? label);
        string? GetMechanicIdForLabelInContext(LabelOnGround? label, IReadOnlyList<LabelOnGround>? labels)
            => GetMechanicIdForLabel(label);
        bool ShouldCorruptEssence(LabelOnGround label);
    }
}
