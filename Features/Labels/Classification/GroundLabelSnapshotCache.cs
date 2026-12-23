namespace ClickIt.Features.Labels.Classification
{
    // Stores copied values only. Remote entities and components must not survive in this cache.
    internal sealed class GroundLabelSnapshotCache(EntityEventHub? identityHub = null)
    {
        internal readonly record struct Snapshot(long ItemId, NumericsVector2 Grid, string Metadata, string BaseName, bool? IsUnique,
            long LabelAddress, long LabelElementAddress, string LabelText, long ObservedAtMs = 0, long Generation = 0,
            string? LabelMechanicId = null, long EntityAddress = 0, bool WasChest = false, GroundItemPriceFacts? PriceFacts = null, int Quality = 0)
        {
            internal string MechanicId => LabelMechanicId ?? MechanicIds.Items;
            internal string EntityPath => LabelMechanicId == null ? "Metadata/MiscellaneousObjects/WorldItem" : Metadata;
        }

        internal const int MaxEntries = 16_384;
        private readonly Lock _lock = new();
        private readonly Dictionary<long, Snapshot> _snapshots = [];
        private readonly Dictionary<long, long> _labelsByEntityId = [];
        private readonly LinkedList<long> _insertionOrder = new();
        private readonly Dictionary<long, LinkedListNode<long>> _orderNodes = [];
        private int _areaRevision = -1;
        private long _revision;

        internal int Count(int areaRevision)
        {
            lock (_lock)
                return ResetForArea(areaRevision) ? _snapshots.Count : 0;
        }

        // Copy managed values under the lock; candidate selection must not read game memory while holding it.
        internal int CopyTo(int areaRevision, Span<Snapshot> destination, out long revision)
        {
            lock (_lock)
            {
                revision = _revision;
                if (!ResetForArea(areaRevision))
                    return 0;
                revision = _revision;
                int count = 0;
                foreach (Snapshot item in _snapshots.Values)
                {
                    if (count == destination.Length)
                        break;
                    destination[count++] = item;
                }
                return count;
            }
        }

        internal long Revision(int areaRevision)
        {
            lock (_lock)
                return ResetForArea(areaRevision) ? _revision : -1;
        }

        // Used only by Copy All; never reads remote memory or runs in the scan loop.
        internal Snapshot[] GetRecentForDiagnostics(int areaRevision, int limit)
        {
            lock (_lock)
            {
                if (!ResetForArea(areaRevision) || limit <= 0)
                    return [];
                List<Snapshot> result = new(Math.Min(limit, _snapshots.Count));
                for (LinkedListNode<long>? node = _insertionOrder.Last; node != null && result.Count < limit; node = node.Previous)
                    if (_snapshots.TryGetValue(node.Value, out Snapshot item))
                        result.Add(item);
                return [.. result];
            }
        }

        internal bool TryGet(int areaRevision, long labelAddress, out Snapshot snapshot)
        {
            lock (_lock)
            {
                if (!ResetForArea(areaRevision))
                {
                    snapshot = default;
                    return false;
                }
                return _snapshots.TryGetValue(labelAddress, out snapshot);
            }
        }

        internal bool TryGetByItemId(int areaRevision, long itemId, out Snapshot snapshot)
        {
            lock (_lock)
            {
                if (ResetForArea(areaRevision) && _labelsByEntityId.TryGetValue(itemId, out long label)
                    && _snapshots.TryGetValue(label, out snapshot))
                    return true;
                snapshot = default;
                return false;
            }
        }

        internal bool TryMatchRecreatedLabel(int areaRevision, long itemId, NumericsVector2 grid, string labelText,
            long labelAddress, long elementAddress, out Snapshot snapshot)
        {
            lock (_lock)
            {
                if (labelAddress <= 0 || elementAddress <= 0 || !ResetForArea(areaRevision)
                    || !_labelsByEntityId.TryGetValue(itemId, out long oldLabel)
                    || !_snapshots.TryGetValue(oldLabel, out snapshot)
                    || snapshot.Grid != grid || snapshot.LabelText != labelText
                    || (identityHub != null && identityHub.GetGroundLabelGeneration(itemId) != snapshot.Generation))
                {
                    snapshot = default;
                    return false;
                }

                if (oldLabel != labelAddress)
                {
                    if (_snapshots.Remove(labelAddress, out Snapshot replaced))
                    {
                        _insertionOrder.Remove(_orderNodes[labelAddress]);
                        _orderNodes.Remove(labelAddress);
                        ForgetIdentity(areaRevision, replaced.ItemId, labelAddress);
                    }
                    LinkedListNode<long> node = _orderNodes[oldLabel];
                    _orderNodes.Remove(oldLabel);
                    _snapshots.Remove(oldLabel);
                    node.Value = labelAddress;
                    _orderNodes[labelAddress] = node;
                    _labelsByEntityId[itemId] = labelAddress;
                }
                if (snapshot.LabelAddress != labelAddress || snapshot.LabelElementAddress != elementAddress)
                    _revision++;
                snapshot = snapshot with { LabelAddress = labelAddress, LabelElementAddress = elementAddress };
                _snapshots[labelAddress] = snapshot;
                return true;
            }
        }

        internal void Observe(int areaRevision, Snapshot snapshot, EntityEventHub.GroundLabelObservation? observation = null)
        {
            if (snapshot.ItemId <= 0 || snapshot.LabelAddress <= 0
                || snapshot.LabelMechanicId is MechanicIds.Doors or MechanicIds.Levers
                || (snapshot.LabelMechanicId == null && (snapshot.LabelElementAddress <= 0 || string.IsNullOrWhiteSpace(snapshot.LabelText)))
                || string.IsNullOrWhiteSpace(snapshot.Metadata)
                || !float.IsFinite(snapshot.Grid.X) || !float.IsFinite(snapshot.Grid.Y))
                return;

            lock (_lock)
            {
                if (!ResetForArea(areaRevision))
                    return;
                if (identityHub != null)
                {
                    if (observation is not { } ticket || ticket.AreaRevision != areaRevision || ticket.EntityId != snapshot.ItemId
                        || !identityHub.TryTrackGroundLabel(ticket, out long generation))
                        return;
                    snapshot = snapshot with { Generation = generation };
                }
                if (_labelsByEntityId.TryGetValue(snapshot.ItemId, out long oldLabel)
                    && oldLabel != snapshot.LabelAddress && _snapshots.TryGetValue(oldLabel, out Snapshot oldItem))
                {
                    if (oldItem.Generation == snapshot.Generation && oldItem.Grid == snapshot.Grid && oldItem.LabelText == snapshot.LabelText
                        && string.Equals(oldItem.Metadata, snapshot.Metadata, StringComparison.Ordinal))
                        snapshot = snapshot with
                        {
                            BaseName = string.IsNullOrWhiteSpace(snapshot.BaseName) ? oldItem.BaseName : snapshot.BaseName,
                            IsUnique = snapshot.IsUnique ?? oldItem.IsUnique
                        };
                    _snapshots.Remove(oldLabel);
                    _insertionOrder.Remove(_orderNodes[oldLabel]);
                    _orderNodes.Remove(oldLabel);
                }
                if (_snapshots.TryGetValue(snapshot.LabelAddress, out Snapshot prior))
                {
                    if (prior.ItemId != snapshot.ItemId)
                        ForgetIdentity(areaRevision, prior.ItemId, snapshot.LabelAddress);
                    // A partial observation must not erase previously copied facts.
                    if (snapshot.ItemId == prior.ItemId && snapshot.Generation == prior.Generation && snapshot.Grid == prior.Grid
                        && snapshot.LabelText == prior.LabelText && snapshot.LabelElementAddress == prior.LabelElementAddress
                        && string.Equals(snapshot.Metadata, prior.Metadata, StringComparison.Ordinal))
                        snapshot = snapshot with
                        {
                            BaseName = string.IsNullOrWhiteSpace(snapshot.BaseName) ? prior.BaseName : snapshot.BaseName,
                            IsUnique = snapshot.IsUnique ?? prior.IsUnique
                        };
                }
                else
                {
                    if (_snapshots.Count >= MaxEntries)
                    {
                        long oldest = _insertionOrder.First!.Value;
                        _insertionOrder.RemoveFirst();
                        _orderNodes.Remove(oldest);
                        if (_snapshots.Remove(oldest, out Snapshot evicted))
                            ForgetIdentity(areaRevision, evicted.ItemId, oldest);
                    }
                    _orderNodes[snapshot.LabelAddress] = _insertionOrder.AddLast(snapshot.LabelAddress);
                }
                if (!_snapshots.TryGetValue(snapshot.LabelAddress, out Snapshot existing)
                    || (existing with { ObservedAtMs = 0 }) != (snapshot with { ObservedAtMs = 0 }))
                    _revision++;
                _snapshots[snapshot.LabelAddress] = snapshot;
                _labelsByEntityId[snapshot.ItemId] = snapshot.LabelAddress;
            }
        }

        internal void RemoveMechanic(int areaRevision, long itemId, long entityAddress)
        {
            lock (_lock)
            {
                if (entityAddress == 0 || !ResetForArea(areaRevision)
                    || !_labelsByEntityId.TryGetValue(itemId, out long labelAddress)
                    || !_snapshots.TryGetValue(labelAddress, out Snapshot snapshot)
                    || snapshot.LabelMechanicId == null || snapshot.EntityAddress != entityAddress)
                    return;

                _snapshots.Remove(labelAddress);
                _insertionOrder.Remove(_orderNodes[labelAddress]);
                _orderNodes.Remove(labelAddress);
                ForgetIdentity(areaRevision, itemId, labelAddress);
                _revision++;
            }
        }

        private void ForgetIdentity(int areaRevision, long id, long labelAddress)
        {
            if (_labelsByEntityId.GetValueOrDefault(id) != labelAddress)
                return;
            _labelsByEntityId.Remove(id);
            identityHub?.ForgetGroundLabel(areaRevision, id);
        }

        private bool ResetForArea(int areaRevision)
        {
            if (_areaRevision == areaRevision)
                return true;
            if (_areaRevision > areaRevision)
                return false;
            _snapshots.Clear();
            _labelsByEntityId.Clear();
            _insertionOrder.Clear();
            _orderNodes.Clear();
            _areaRevision = areaRevision;
            _revision++;
            return true;
        }
    }
}
