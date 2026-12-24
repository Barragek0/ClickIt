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
        private readonly GroundLabelSnapshotCache _groundLabelSnapshots = new(EntityEventHub.Instance);
        private long _groundItemObservationCount;
        private long _groundItemObservationTicks;
        private long _groundItemObservationBytes;
        private readonly IWorldItemMetadataPolicy _worldItemMetadataPolicy;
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
            _worldItemMetadataPolicy = new WorldItemMetadataPolicy(_groundLabelSnapshots,
                CanUseTraversalLabelCache, () => _settings.Pricing?.Pickup.Enabled == true);
        }

        internal bool CanUseTraversalLabelCache()
            => _settings.WalkTowardOffscreenLabels.Value && !AreaClassification.IsAzuriteMine(_gameController);

        public SelectionDebugSummary GetSelectionDebugSummary(IReadOnlyList<LabelOnGround>? allLabels, int startIndex, int maxCount)
            => LabelDebugService.GetSelectionDebugSummary(allLabels, startIndex, maxCount);

        public void LogSelectionDiagnostics(IReadOnlyList<LabelOnGround>? allLabels, int startIndex, int maxCount)
            => LabelDebugService.LogSelectionDiagnostics(allLabels, startIndex, maxCount);

        public string? GetMechanicIdForLabel(LabelOnGround? label)
            => LabelMechanicResolutionService.GetMechanicIdForLabel(label);

        internal ClickSettings CaptureClickSettingsForDiagnostics() => ClickSettingsFactory.Create(null);

        public Func<LabelOnGround, Entity, string?> CreateMechanicScan()
            => LabelMechanicResolutionService.CreateMechanicScan();

        public string? GetMechanicIdForLabelInContext(LabelOnGround? label, IReadOnlyList<LabelOnGround>? labels)
            => LabelMechanicResolutionService.GetMechanicIdForLabel(label, labels);

        internal void ObserveVisibleTraversalLabel(LabelOnGround label)
        {
            if (!CanUseTraversalLabelCache() || _worldItemMetadataPolicy is not WorldItemMetadataPolicy policy)
                return;
            if (_settings.DebugMode?.Value != true)
            {
                ObserveVisibleTraversalLabel(label, policy);
                return;
            }
            long start = Stopwatch.GetTimestamp();
            long bytes = GC.GetAllocatedBytesForCurrentThread();
            try { ObserveVisibleTraversalLabel(label, policy); }
            finally
            {
                Interlocked.Increment(ref _groundItemObservationCount);
                Interlocked.Add(ref _groundItemObservationTicks, Stopwatch.GetTimestamp() - start);
                Interlocked.Add(ref _groundItemObservationBytes, GC.GetAllocatedBytesForCurrentThread() - bytes);
            }
        }

        private void ObserveVisibleTraversalLabel(LabelOnGround label, WorldItemMetadataPolicy policy)
        {
            if (_gameController == null || !DynamicAccess.TryGetLabelItemOnGround(label, out Entity? entity)
                || entity == null || !DynamicAccess.TryGetDynamicValue(entity, DynamicAccessProfiles.Type, out object? type))
                return;
            if (type is EntityType.WorldItem)
            {
                policy.ObserveVisibleGroundItem(_gameController, label, entity);
                return;
            }
            if (_groundLabelSnapshots.TryGet(EntityEventHub.Instance.AreaRevision, label.Address, out var previous)
                && previous.LabelMechanicId != null && Environment.TickCount64 - previous.ObservedAtMs < 250)
                return;
            if (label.IsVisible && ClickableLabelPolicy.IsLabelElementValid(label) && GetMechanicIdForLabel(label) is { } mechanicId)
                ObserveTraversalLabel(label, entity, mechanicId);
        }

        internal string GetGroundItemObservationDiagnostics()
        {
            long count = Interlocked.Read(ref _groundItemObservationCount);
            double averageMs = count == 0 ? 0 : Interlocked.Read(ref _groundItemObservationTicks) * 1000d / Stopwatch.Frequency / count;
            long averageBytes = count == 0 ? 0 : Interlocked.Read(ref _groundItemObservationBytes) / count;
            return $"  Ground label cache: entries={_groundLabelSnapshots.Count(EntityEventHub.Instance.AreaRevision)} observationRuns={count} avg={averageMs:F3}ms/{averageBytes}B (debug-mode background observations only)";
        }

        internal GroundLabelSnapshotCache.Snapshot[] GetGroundLabelSnapshotsForDiagnostics()
            => _groundLabelSnapshots.GetRecentForDiagnostics(EntityEventHub.Instance.AreaRevision, 40);

        internal string DescribeCachedGroundLabel(LabelOnGround label)
        {
            try
            {
                if (!_groundLabelSnapshots.TryGet(EntityEventHub.Instance.AreaRevision, label.Address, out var snapshot))
                    return "none";
                bool identityMatches = WorldItemMetadataPolicy.TryReadLabelIdentity(label, out long element, out string text)
                    && snapshot.LabelElementAddress == element && snapshot.LabelText == text;
                return $"id={snapshot.ItemId} grid=({snapshot.Grid.X:F1},{snapshot.Grid.Y:F1}) metadata={snapshot.Metadata} name={snapshot.BaseName} unique={snapshot.IsUnique?.ToString() ?? "unknown"} identity={identityMatches}";
            }
            catch { return "unavailable"; }
        }

        int ILabelInteractionPort.CachedGroundLabelCount
            => CanUseTraversalLabelCache() ? _groundLabelSnapshots.Count(EntityEventHub.Instance.AreaRevision) : 0;

        long ILabelInteractionPort.GroundLabelCacheRevision
            => _groundLabelSnapshots.Revision(EntityEventHub.Instance.AreaRevision);

        private PricingEligibilityVersion CurrentPricingEligibilityVersion()
        {
            PricingPreferences? preferences = _settings.Pricing;
            return preferences?.Pickup.Enabled == true
                ? new(preferences, _settings.TransientState.PricingSnapshot?.Invoke().Revision ?? -1)
                : default;
        }

        PricingEligibilityVersion ILabelInteractionPort.PricingEligibilityVersion => CurrentPricingEligibilityVersion();

        bool ILabelInteractionPort.IsCachedGroundItemInventoryFull
            => InventoryProbeService.IsInventoryFull(_gameController, out _);

        int ILabelInteractionPort.CopyCachedGroundLabels(Span<GroundLabelSnapshotCache.Snapshot> destination, out long revision)
        {
            if (CanUseTraversalLabelCache())
                return _groundLabelSnapshots.CopyTo(EntityEventHub.Instance.AreaRevision, destination, out revision);
            revision = -1;
            return 0;
        }

        internal void ForgetOpenedChest(int areaRevision, long itemId, long entityAddress)
            => _groundLabelSnapshots.RemoveMechanic(areaRevision, itemId, entityAddress);

        void ILabelInteractionPort.ObserveTraversalLabel(LabelOnGround label, Entity entity, string mechanicId)
            => ObserveTraversalLabel(label, entity, mechanicId);

        private void ObserveTraversalLabel(LabelOnGround label, Entity entity, string mechanicId)
        {
            if (!CanUseTraversalLabelCache() || !IsMechanicCacheEnabled(mechanicId))
                return;

            try
            {
                EntityEventHub hub = EntityEventHub.Instance;
                hub.EnsureSubscribed(_gameController);
                int revision = hub.AreaRevision;
                long labelAddress = label.Address;
                if (_groundLabelSnapshots.TryGet(revision, labelAddress, out var prior)
                    && prior.LabelMechanicId == mechanicId && Environment.TickCount64 - prior.ObservedAtMs < 250)
                    return;
                long id = entity.Id;
                var observation = hub.BeginGroundLabelObservation(id);
                if (!DynamicAccess.TryReadBool(entity, DynamicAccessProfiles.IsValid, out bool valid) || !valid
                    || !DynamicAccess.TryReadBool(entity, DynamicAccessProfiles.IsHidden, out bool hidden) || hidden
                    || !DynamicAccess.TryReadString(entity, DynamicAccessProfiles.Path, out string path)
                    || !DynamicAccess.TryGetDynamicValue(entity, DynamicAccessProfiles.GridPosNum, out object? rawGrid)
                    || rawGrid is not NumericsVector2 grid
                    || !WorldItemMetadataPolicy.TryReadLabelIdentity(label, out long elementAddress, out string text))
                    return;

                string name = string.Empty;
                bool? unique = null;
                if (mechanicId == MechanicIds.Strongboxes)
                {
                    _ = DynamicAccess.TryReadString(entity, DynamicAccessProfiles.RenderName, out name);
                    unique = MechanicClassifier.GetStrongboxUniqueStatus(entity);
                }
                _groundLabelSnapshots.Observe(revision, new GroundLabelSnapshotCache.Snapshot(id, grid, path,
                    name, unique, labelAddress, elementAddress, text, Environment.TickCount64, LabelMechanicId: mechanicId,
                    EntityAddress: entity.Address, WasChest: DynamicAccess.TryGetDynamicValue(entity, DynamicAccessProfiles.Type, out object? type)
                        && type is EntityType.Chest), observation);
            }
            catch { }
        }

        bool ILabelInteractionPort.TryGetCachedTraversalLabel(LabelOnGround label, out GroundLabelSnapshotCache.Snapshot snapshot)
        {
            snapshot = default;
            if (!CanUseTraversalLabelCache())
                return false;
            try
            {
                if (_groundLabelSnapshots.TryGet(EntityEventHub.Instance.AreaRevision, label.Address, out snapshot)
                    && snapshot.LabelMechanicId is { } mechanicId)
                    return IsCachedMechanicAllowed(snapshot, mechanicId)
                        && WorldItemMetadataPolicy.TryReadLabelIdentity(label, out long elementAddress, out string text)
                        && snapshot.LabelElementAddress == elementAddress && snapshot.LabelText == text;
                return ((ILabelInteractionPort)this).TryGetCachedGroundItem(label, out snapshot);
            }
            catch { return false; }
        }

        bool ILabelInteractionPort.IsCachedGroundLabelAllowed(GroundLabelSnapshotCache.Snapshot snapshot)
        {
            try
            {
                return CanUseTraversalLabelCache()
                    && _groundLabelSnapshots.TryGetByItemId(EntityEventHub.Instance.AreaRevision, snapshot.ItemId, out var current)
                    && (current with { ObservedAtMs = 0 }) == (snapshot with { ObservedAtMs = 0 })
                    && (current.LabelMechanicId is { } mechanicId
                        ? IsCachedMechanicAllowed(current, mechanicId)
                        : IsCachedGroundItemAllowed(current));
            }
            catch { return false; }
        }

        bool ILabelInteractionPort.TryGetCachedGroundItem(LabelOnGround label, out GroundLabelSnapshotCache.Snapshot snapshot)
        {
            snapshot = default;
            if (!CanUseTraversalLabelCache() || label == null)
                return false;
            try
            {
                long labelAddress = label.Address;
                int revision = EntityEventHub.Instance.AreaRevision;
                if (_groundLabelSnapshots.TryGet(revision, labelAddress, out snapshot) && snapshot.LabelMechanicId == null
                    && WorldItemMetadataPolicy.TryReadLabelIdentity(label, out long currentElement, out string currentText)
                    && snapshot.LabelElementAddress == currentElement && snapshot.LabelText == currentText)
                    return IsCachedGroundItemAllowed(snapshot);

                if (!DynamicAccess.TryGetLabelItemOnGround(label, out Entity? item) || item == null)
                    return false;
                long itemId = item.Id;
                if (!_groundLabelSnapshots.TryGetByItemId(revision, itemId, out var previous) || previous.LabelMechanicId != null
                    || previous.Generation != EntityEventHub.Instance.GetGroundLabelGeneration(itemId)
                    || !DynamicAccess.TryGetDynamicValue(item, DynamicAccessProfiles.GridPosNum, out object? grid)
                    || grid is not NumericsVector2 currentGrid
                    || !DynamicAccess.TryGetDynamicValue(item, DynamicAccessProfiles.Type, out object? type)
                    || type is not EntityType.WorldItem
                    || !DynamicAccess.TryReadBool(item, DynamicAccessProfiles.IsHidden, out bool hidden) || hidden
                    || !WorldItemMetadataPolicy.TryReadLabelIdentity(label, out long elementAddress, out string labelText)
                    || !_groundLabelSnapshots.TryMatchRecreatedLabel(revision, itemId, currentGrid, labelText,
                        labelAddress, elementAddress, out snapshot))
                {
                    snapshot = default;
                    return false;
                }
                return IsCachedGroundItemAllowed(snapshot);
            }
            catch
            {
                snapshot = default;
                return false;
            }
        }

        private bool IsCachedMechanicAllowed(GroundLabelSnapshotCache.Snapshot snapshot, string mechanicId)
        {
            if (snapshot.Generation != EntityEventHub.Instance.GetGroundLabelGeneration(snapshot.ItemId)
                || !IsMechanicCacheEnabled(mechanicId, snapshot.EntityPath))
                return false;
            if (mechanicId != MechanicIds.Strongboxes)
                return true;

            var (click, dontClick) = _settings.GetStrongboxMetadataIdentifiers();
            return MechanicClassifier.AllowsStrongboxByMetadata(snapshot.EntityPath, snapshot.BaseName, snapshot.IsUnique, click, dontClick);
        }

        private bool IsMechanicCacheEnabled(string mechanicId, string? path = null)
            => mechanicId switch
            {
                MechanicIds.Items or MechanicIds.Doors or MechanicIds.Levers or MechanicIds.BlightTowers
                    or MechanicIds.UltimatumWindow or MechanicIds.UltimatumCursedCurrency
                    or MechanicIds.DelveCurrency or MechanicIds.DelveResonatorStash or MechanicIds.DelveFossil
                    or MechanicIds.DelveEssence or MechanicIds.DelveMaps or MechanicIds.DelveFlareChests or MechanicIds.DelveDynamiteChests
                    or MechanicIds.DelveSpecialArmour or MechanicIds.DelveSpecialTrinket or MechanicIds.DelveSpecialWeapon
                    or MechanicIds.DelveFallbackArmour or MechanicIds.DelveFallbackJewellery or MechanicIds.DelveFallbackWeapons
                    or MechanicIds.DelveAzuriteVeins or MechanicIds.DelveAzuriteOnGround or MechanicIds.DelveEncounterInitiators
                    or MechanicIds.DelveCrawler or MechanicIds.IceCavesFossil => false,
                MechanicIds.FatesBoss => !HostGame.IsPoE2 && _settings.ClickFates.Value,
                MechanicIds.RitualCompleted => _settings.CanClickCompletedRitualAltars(EntityEventHub.Instance.AreaRevision),
                MechanicIds.Harvest => path == null ? _settings.ClickHarvest.Value || _settings.HarvestBossSeeds.Value
                    : MechanicClassifier.IsHarvestBossSeedPath(path) ? _settings.HarvestBossSeeds.Value : _settings.ClickHarvest.Value,
                MechanicIds.Conquerors => HostGame.IsPoE2
                    && ((_settings.ClickConquerorsCorpse.Value
                            && (path == null || path.Contains(MechanicIds.ConquerorsCorpsePath, StringComparison.OrdinalIgnoreCase)))
                        || (_settings.ClickConquerorsWarProvisions.Value
                            && (path == null || path.Contains(MechanicIds.ConquerorsWarProvisionsPath, StringComparison.OrdinalIgnoreCase)))),
                _ => _settings.IsMechanicToggleEnabled(mechanicId)
            };

        private bool IsCachedGroundItemAllowed(GroundLabelSnapshotCache.Snapshot snapshot)
        {
            if (snapshot.Generation != EntityEventHub.Instance.GetGroundLabelGeneration(snapshot.ItemId)
                || string.IsNullOrWhiteSpace(snapshot.BaseName))
                return false;
            (IReadOnlyList<string> whitelist, IReadOnlyList<string> blacklist) = _settings.GetItemTypeMetadataIdentifiers();
            if (!_settings.ClickItems.Value && whitelist.Count == 0)
                return false;
            if (string.IsNullOrWhiteSpace(snapshot.LabelText)
                && (whitelist.Contains("special:mysterious-wombgift-label", StringComparer.OrdinalIgnoreCase)
                    || blacklist.Contains("special:mysterious-wombgift-label", StringComparer.OrdinalIgnoreCase)))
                return false;
            bool allowed = WorldItemMetadataPolicy.AllowsItemByCategory(snapshot.Metadata, snapshot.BaseName, null, snapshot.LabelText,
                whitelist, blacklist, snapshot.IsUnique == true, isPoE2: HostGame.IsPoE2, quality: snapshot.Quality);
            if (!allowed || (!snapshot.IsUnique.HasValue && !WorldItemMetadataPolicy.AllowsItemByCategory(
                snapshot.Metadata, snapshot.BaseName, null, snapshot.LabelText, whitelist, blacklist, true, isPoE2: HostGame.IsPoE2, quality: snapshot.Quality)))
                return false;

            // Without the live item, a full inventory's stack/fit checks cannot be confirmed.
            if (InventoryProbeService.IsInventoryFull(_gameController, out _))
                return false;
            PricingPreferences pricing = _settings.Pricing ?? new();
            if (!pricing.Pickup.Enabled)
                return true;
            PricingSnapshot? priceSnapshot = _settings.TransientState.PricingSnapshot?.Invoke()
                .GetSelectedSnapshot(pricing, HostGame.IsPoE2 ? PricingHost.PoE2 : PricingHost.PoE1);
            return GroundItemPricePolicy.AllowsPickup(pricing, HostGame.IsPoE2, priceSnapshot, snapshot.PriceFacts,
                snapshot.Metadata, snapshot.BaseName, snapshot.IsUnique == true);
        }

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
