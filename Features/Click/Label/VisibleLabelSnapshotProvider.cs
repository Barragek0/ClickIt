namespace ClickIt.Features.Click.Label
{
    internal sealed class VisibleLabelSnapshotProvider(TimeCache<List<LabelOnGround>> cachedLabels, Func<IList<LabelOnGround>?>? getVisibleLabels = null)
    {
        private readonly TimeCache<List<LabelOnGround>> _cachedLabels = cachedLabels;

        internal IReadOnlyList<LabelOnGround>? GetCachedLabels()
            => _cachedLabels?.Value;

        internal IList<LabelOnGround>? GetVisibleLabels() => getVisibleLabels?.Invoke();
    }
}
