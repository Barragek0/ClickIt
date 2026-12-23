namespace ClickIt.Features.Click.Label
{
    internal sealed class VisibleLabelSnapshotProvider(TimeCache<List<LabelOnGround>> cachedLabels,
        Func<IList<LabelOnGround>?>? getVisibleLabels = null, Func<IList<LabelOnGround>?>? getAllLabels = null)
    {
        private readonly TimeCache<List<LabelOnGround>> _cachedLabels = cachedLabels;
        private readonly TimedValueCache<int, Dictionary<uint, bool>> _labelVisibility = new(50);

        internal IReadOnlyList<LabelOnGround>? GetCachedLabels()
            => _cachedLabels?.Value;

        internal IList<LabelOnGround>? GetVisibleLabels() => getVisibleLabels?.Invoke();

        internal bool HasHiddenLabel(long itemId, int areaRevision)
        {
            if (itemId <= 0 || itemId > uint.MaxValue || getAllLabels == null)
                return false;
            long now = Environment.TickCount64;
            if (!_labelVisibility.TryGetValue(areaRevision, now, out var visibility))
            {
                visibility = ReadLabelVisibility();
                _labelVisibility.SetValue(areaRevision, now, visibility);
            }
            return visibility.TryGetValue((uint)itemId, out bool visible) && !visible;
        }

        private Dictionary<uint, bool> ReadLabelVisibility()
        {
            Dictionary<uint, bool> visibility = [];
            try
            {
                if (getAllLabels?.Invoke() is not { } labels)
                    return visibility;
                int count = labels.Count;
                for (int i = 0; i < count; i++)
                {
                    LabelOnGround label = labels[i];
                    // The label address and entity wrapper can change when an item streams in.
                    if (!DynamicAccess.TryGetDynamicValue(label, static current => current.ItemEntityId, out object? rawId)
                        || rawId is not uint id || id == 0 || visibility.GetValueOrDefault(id)
                        || !DynamicAccess.TryReadBool(label, static current => current.IsVisibleLocal, out bool local)
                        || !DynamicAccess.TryReadBool(label, DynamicAccessProfiles.IsVisible, out bool visible))
                        continue;
                    visibility[id] = local || visible;
                }
                if (labels.Count == count)
                    return visibility;
            }
            catch { }
            visibility.Clear();
            return visibility;
        }
    }
}
