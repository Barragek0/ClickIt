namespace ClickIt.Features.Click.State
{
    internal sealed class GroundLabelEntityAddressProvider
    {
        private const int CacheWindowMs = 150;

        private readonly Func<IList<LabelOnGround>?> _getLabels;
        private readonly Func<IList<LabelOnGround>?>? _getVisibleLabels;
        private readonly HashSet<long> _observedWorldItemAddresses = [];
        private readonly HashSet<long> _cachedGroundLabelEntityAddresses = [];
        private readonly TimedValueCache<int, IReadOnlySet<long>> _cachedGroundLabelEntityAddressesCache = new(
            CacheWindowMs,
            settings: new TimedValueCacheSettings(
                RequireNonNegativeAge: true,
                RequirePositiveCachedTimestamp: true));

        internal GroundLabelEntityAddressProvider(
            Func<IList<LabelOnGround>?> getLabels,
            Func<IList<LabelOnGround>?>? getVisibleLabels = null)
        {
            _getLabels = getLabels ?? throw new ArgumentNullException(nameof(getLabels));
            _getVisibleLabels = getVisibleLabels;
        }

        internal IReadOnlySet<long> Collect()
        {
            try
            {
                IList<LabelOnGround>? labels = _getLabels();
                int labelCount = labels?.Count ?? 0;
                if (labels == null || labelCount == 0)
                {
                    _cachedGroundLabelEntityAddresses.Clear();
                    _cachedGroundLabelEntityAddressesCache.SetValue(0, Environment.TickCount64, new HashSet<long>());
                    return _cachedGroundLabelEntityAddresses;
                }

                long now = Environment.TickCount64;
                if (_cachedGroundLabelEntityAddressesCache.TryGetValue(labelCount, now, out IReadOnlySet<long> cachedAddresses))
                {
                    // The cache stores a COPY per count, so a hit for this count can never be the count-7 set served for a count-5 query within the same window.
                    _cachedGroundLabelEntityAddresses.Clear();
                    _cachedGroundLabelEntityAddresses.UnionWith(cachedAddresses);
                    return _cachedGroundLabelEntityAddresses;
                }

                _cachedGroundLabelEntityAddresses.Clear();
                _cachedGroundLabelEntityAddresses.EnsureCapacity(labelCount);

                for (int i = 0; i < labelCount; i++)
                {
                    long address = TryResolveEntityAddress(labels[i]);
                    if (address != 0)
                        _cachedGroundLabelEntityAddresses.Add(address);
                }

                _cachedGroundLabelEntityAddressesCache.SetValue(labelCount, now, new HashSet<long>(_cachedGroundLabelEntityAddresses));
            }
            catch
            {
            }

            return _cachedGroundLabelEntityAddresses;
        }

        internal bool TryCollectFresh(out HashSet<long> addresses, bool visibleOnly = false)
        {
            addresses = [];
            try
            {
                IList<LabelOnGround>? labels = visibleOnly && _getVisibleLabels != null ? _getVisibleLabels() : _getLabels();
                if (labels == null)
                    return false;
                int count = labels.Count;
                for (int i = 0; i < count; i++)
                {
                    long address;
                    try { address = TryResolveEntityAddress(labels[i]); }
                    catch { continue; }
                    if (address != 0)
                        addresses.Add(address);
                }
                return labels.Count == count;
            }
            catch
            {
                return false;
            }
        }

        internal bool TryCollectFreshWorldItems(out HashSet<long> addresses)
        {
            addresses = [];
            if (TryCollectWorldItems(_getLabels, addresses, requireReadableType: true))
                return true;
            addresses.Clear();
            return false;
        }

        // A retained label wrapper can outlive its membership in the visible collection.
        // A failed or changing read cannot authorize another click.
        internal bool IsVisibleLabelFresh(LabelOnGround label)
        {
            try
            {
                if (_getVisibleLabels?.Invoke() is not { } labels || label.Address == 0
                    || !DynamicAccess.TryGetLabelItemOnGround(label, out Entity? expected)
                    || !DynamicAccess.TryReadEntityAddress(expected, out long expectedAddress) || expectedAddress == 0)
                    return false;

                int count = labels.Count;
                bool found = false;
                for (int i = 0; i < count; i++)
                {
                    LabelOnGround current = labels[i];
                    if (current.Address != label.Address)
                        continue;
                    if (!DynamicAccess.TryGetLabelItemOnGround(current, out Entity? item)
                        || !DynamicAccess.TryReadEntityAddress(item, out long address))
                        return false;
                    found = address == expectedAddress
                        && DynamicAccess.TryReadBool(current, DynamicAccessProfiles.IsVisible, out bool visible) && visible;
                    break;
                }

                return found && labels.Count == count;
            }
            catch
            {
                return false;
            }
        }

        internal bool TryObserveNewWorldItems(HashSet<long> knownAddresses, out bool foundNew)
        {
            foundNew = false;
            // Keep a failed read from consuming the addresses seen before the failure.
            HashSet<long> observed = _observedWorldItemAddresses;
            observed.Clear();
            if (!TryCollectWorldItems(_getLabels, observed))
            {
                observed.Clear();
                if (_getVisibleLabels == null || !TryCollectWorldItems(_getVisibleLabels, observed))
                    return false;
            }

            foreach (long address in observed)
                foundNew |= knownAddresses.Add(address);
            return true;
        }

        private static bool TryCollectWorldItems(Func<IList<LabelOnGround>?> getLabels, HashSet<long> observed, bool requireReadableType = false)
        {
            try
            {
                if (getLabels() is not { } labels)
                    return false;

                int count = labels.Count;
                for (int i = 0; i < count; i++)
                {
                    LabelOnGround label = labels[i];
                    if (!DynamicAccess.TryGetDynamicValue(label, DynamicAccessProfiles.ItemOnGround, out object? rawItem))
                    {
                        if (requireReadableType) return false;
                        continue;
                    }
                    if (rawItem == null)
                        continue;
                    if (rawItem is not Entity item)
                    {
                        if (requireReadableType) return false;
                        continue;
                    }
                    if (!DynamicAccess.TryGetDynamicValue(item, DynamicAccessProfiles.Type, out object? type) || type is not EntityType entityType)
                    {
                        if (requireReadableType) return false;
                        continue;
                    }
                    if (entityType != EntityType.WorldItem)
                        continue;
                    if (!DynamicAccess.TryReadEntityAddress(item, out long address) || address == 0)
                    {
                        if (requireReadableType) return false;
                        continue;
                    }
                    observed.Add(address);
                }

                return labels.Count == count;
            }
            catch
            {
                // A changing or unreadable list cannot establish a quiet window.
                return false;
            }
        }

        private static long TryResolveEntityAddress(LabelOnGround? label)
        {
            if (!DynamicAccess.TryGetLabelItemOnGround(label, out Entity? item)
                || !DynamicAccess.TryGetDynamicValue(item, DynamicAccessProfiles.Address, out object? rawAddress)
                || rawAddress == null)
            {
                return 0;
            }

            try
            {
                return Convert.ToInt64(rawAddress, CultureInfo.InvariantCulture);
            }
            catch
            {
                return 0;
            }
        }
    }
}
