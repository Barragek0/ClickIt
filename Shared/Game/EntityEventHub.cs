namespace ClickIt.Shared.Game;

// ONE subscription to EntityAdded/EntityRemoved/OnAreaChange classifies every entity ONCE (a single path read per event) into every tracked category, including Flame Link companions. Consumers reuse these sets instead of starting independent world scans. A shared retained-cache reseed refills every category in one pass; per-controller rebinding keeps tests and plugin reloads isolated.
internal sealed class EntityEventHub
{
    internal static EntityEventHub Instance { get; } = new();
    internal const string ExpeditionRemnantPath = "Metadata/MiscellaneousObjects/Expedition2/Expedition2Encounter";
    internal const string ExpeditionPlacementIndicatorPath = "Metadata/MiscellaneousObjects/Expedition/ExpeditionPlacementIndicator";
    internal const string ExpeditionDetonatorPath = "Metadata/MiscellaneousObjects/Expedition/ExpeditionDetonator";
    private const string ExpeditionMarkerPath = "Metadata/MiscellaneousObjects/Expedition/ExpeditionMarker";

    private readonly Lock _lock = new();
    private readonly Lock _subscriptionLock = new();
    private readonly Dictionary<long, Entity> _blight = [];
    private readonly Dictionary<long, Entity> _offscreenStructures = [];
    private readonly Dictionary<long, Entity> _settlersOre = [];
    private readonly Dictionary<long, Entity> _shrines = [];
    private readonly Dictionary<long, Entity> _ritualBlockers = [];
    private readonly Dictionary<long, Entity> _lostShipment = [];
    private readonly Dictionary<long, Entity> _ultimatumCursedCurrency = [];
    private readonly Dictionary<long, Entity> _mercenaries = [];
    private readonly Dictionary<long, Entity> _animateGuardians = [];
    private readonly Dictionary<long, Entity> _spectres = [];
    private readonly Dictionary<long, Entity> _iceCaveFossils = [];
    private readonly Dictionary<long, Entity> _delveEncounterNodes = [];
    private readonly Dictionary<long, Entity> _expeditionRemnants = [];
    private readonly Dictionary<long, Entity> _expeditionIndicators = [];
    private readonly Dictionary<long, Entity> _expeditionDetonators = [];
    private readonly Dictionary<long, Entity> _expeditionMarkers = [];
    private readonly HashSet<long> _spentExpeditionDetonators = [];
    private volatile GameController? _subscribedController;
    private EntityListWrapper? _subscribedWrapper;
    private Action? _unsubscribeArea;
    private long _lastReseedMs;
    private long _retainedReseedSerial;
    private long _retainedReseedStamp;
    private volatile int _areaRevision;
    private long _groundItemRevision;
    private long _entityEventRevision;
    private long _expeditionRemnantRevision;
    private long _groundLabelGeneration;
    private long _groundLabelGenerationFloor;
    private readonly Dictionary<long, long> _groundLabelGenerations = [];
    private volatile bool _hasSeenSimulacrumStarter;
    private long _lastSimulacrumDropAt;
    internal int AreaRevision => _areaRevision;
    internal long RetainedReseedStamp => Interlocked.Read(ref _retainedReseedStamp);
    internal long ExpeditionRemnantRevision => Interlocked.Read(ref _expeditionRemnantRevision);
    internal long GroundItemRevision => Interlocked.Read(ref _groundItemRevision);

    internal readonly record struct GroundLabelObservation(int AreaRevision, long EntityId, long? Generation, long EntityEventRevision);

    internal GroundLabelObservation BeginGroundLabelObservation(long id)
    {
        lock (_lock)
            return new GroundLabelObservation(_areaRevision, id, GetTrackedGroundLabelGeneration(id), _entityEventRevision);
    }

    internal long? GetGroundLabelGeneration(long id)
    {
        lock (_lock)
            return GetTrackedGroundLabelGeneration(id);
    }

    private long? GetTrackedGroundLabelGeneration(long id)
        => _groundLabelGenerations.TryGetValue(id, out long generation) ? SystemMath.Max(generation, _groundLabelGenerationFloor) : null;

    internal bool TryTrackGroundLabel(GroundLabelObservation observation, out long generation)
    {
        lock (_lock)
        {
            generation = 0;
            long? tracked = GetTrackedGroundLabelGeneration(observation.EntityId);
            if (observation.AreaRevision != _areaRevision || observation.EntityId <= 0 || observation.Generation != tracked
                || (!tracked.HasValue && observation.EntityEventRevision != _entityEventRevision))
                return false;

            generation = tracked ?? ++_groundLabelGeneration;
            _groundLabelGenerations[observation.EntityId] = generation;
            return true;
        }
    }

    internal void ForgetGroundLabel(int areaRevision, long id)
    {
        lock (_lock)
            if (areaRevision == _areaRevision)
                _groundLabelGenerations.Remove(id);
    }

    internal bool HasSeenSimulacrumStarter => _hasSeenSimulacrumStarter;
    internal long LastSimulacrumDropAt => Interlocked.Read(ref _lastSimulacrumDropAt);

    // Accumulated entity-event cost (bytes, ms), polled via TakePendingCost so a walking burst shows as one large sample (the Blight "Events" stage) instead of per-event averages.
    private long _pendingCostBytes;
    private double _pendingCostMs;

    internal TrackedEntityView Blight { get; }
    internal TrackedEntityView OffscreenStructures { get; }
    internal TrackedEntityView SettlersOre { get; }
    internal TrackedEntityView Shrines { get; }
    internal TrackedEntityView RitualBlockers { get; }
    internal TrackedEntityView LostShipment { get; }
    internal TrackedEntityView UltimatumCursedCurrency { get; }
    internal TrackedEntityView Mercenaries { get; }
    internal TrackedEntityView AnimateGuardians { get; }
    internal TrackedEntityView Spectres { get; }
    internal TrackedEntityView IceCaveFossils { get; }
    internal TrackedEntityView DelveEncounterNodes { get; }
    internal TrackedEntityView ExpeditionRemnants { get; }
    internal TrackedEntityView ExpeditionIndicators { get; }
    internal TrackedEntityView ExpeditionDetonators { get; }
    internal TrackedEntityView ExpeditionMarkers { get; }

    internal EntityEventHub()
    {
        Blight = new TrackedEntityView(_lock, _blight);
        OffscreenStructures = new TrackedEntityView(_lock, _offscreenStructures);
        SettlersOre = new TrackedEntityView(_lock, _settlersOre);
        Shrines = new TrackedEntityView(_lock, _shrines);
        RitualBlockers = new TrackedEntityView(_lock, _ritualBlockers);
        LostShipment = new TrackedEntityView(_lock, _lostShipment);
        UltimatumCursedCurrency = new TrackedEntityView(_lock, _ultimatumCursedCurrency);
        Mercenaries = new TrackedEntityView(_lock, _mercenaries);
        AnimateGuardians = new TrackedEntityView(_lock, _animateGuardians);
        Spectres = new TrackedEntityView(_lock, _spectres);
        IceCaveFossils = new TrackedEntityView(_lock, _iceCaveFossils);
        DelveEncounterNodes = new TrackedEntityView(_lock, _delveEncounterNodes);
        ExpeditionRemnants = new TrackedEntityView(_lock, _expeditionRemnants);
        ExpeditionIndicators = new TrackedEntityView(_lock, _expeditionIndicators);
        ExpeditionDetonators = new TrackedEntityView(_lock, _expeditionDetonators);
        ExpeditionMarkers = new TrackedEntityView(_lock, _expeditionMarkers);
    }

    internal void ForgetExpeditionDetonator(int areaRevision, long id)
    {
        lock (_lock)
        {
            if (id <= 0 || areaRevision != _areaRevision)
                return;
            _spentExpeditionDetonators.Add(id);
            _expeditionDetonators.Remove(id);
        }
    }

    // Returns the accumulated entity-event cost since the last poll and resets the accumulator.
    internal (long Bytes, double Ms) TakePendingCost()
    {
        lock (_lock)
        {
            (long bytes, double ms) = (_pendingCostBytes, _pendingCostMs);
            _pendingCostBytes = 0;
            _pendingCostMs = 0;
            return (bytes, ms);
        }
    }

    // Subscribe once per controller, then seed from the retained cache (entities already present when we subscribe never fire EntityAdded). Fail-closed for controllers without a readable wrapper. A different controller (plugin reload, test isolation) rebinds instead of reusing stale subscriptions.
    internal void EnsureSubscribed(GameController? controller = null)
    {
        if (controller == null || (ReferenceEquals(_subscribedController, controller) && Volatile.Read(ref _unsubscribeArea) != null))
            return;

        // Multiple coroutines can be the first consumer. Attach each host event only once.
        lock (_subscriptionLock)
        {
            if (ReferenceEquals(_subscribedController, controller))
            {
                if (SubscribeAreaIfAvailable(controller))
                {
                    // An area change may have occurred while the hook was unavailable.
                    ClearAll();
                    ReseedCore();
                }
                return;
            }

            Unsubscribe();
            ClearAll();

            EntityListWrapper? wrapper;
            try { wrapper = controller.EntityListWrapper; }
            catch { return; }
            if (wrapper == null)
                return;

            _subscribedWrapper = wrapper;
            wrapper.EntityAdded += OnEntityAdded;
            wrapper.EntityRemoved += OnEntityRemoved;
            SubscribeAreaIfAvailable(controller);

            _subscribedController = controller;
            ReseedCore();
        }
    }

    private bool SubscribeAreaIfAvailable(GameController controller)
    {
        if (_unsubscribeArea != null)
            return false;

        try
        {
            var area = controller.Area;
            if (area == null)
                return false;
            area.OnAreaChange += OnAreaChanged;
            Volatile.Write(ref _unsubscribeArea, () => area.OnAreaChange -= OnAreaChanged);
            return true;
        }
        catch
        {
            // Entity subscriptions remain active and the next consumer retries the area hook.
            return false;
        }
    }

    // Explicit teardown for plugin disable/reload: unhooks the live GameController events so a disposed composition's handler stops running on every EntityAdded.
    internal void Dispose()
    {
        lock (_subscriptionLock)
        {
            Unsubscribe();
            ClearAll();
        }
    }

    private void Unsubscribe()
    {
        _subscribedController = null;
        if (_subscribedWrapper is { } wrapper)
        {
            _subscribedWrapper = null;
            try { wrapper.EntityAdded -= OnEntityAdded; }
            catch { }
            try { wrapper.EntityRemoved -= OnEntityRemoved; }
            catch { }
        }

        Action? unsubscribeArea = _unsubscribeArea;
        _unsubscribeArea = null;
        try { unsubscribeArea?.Invoke(); }
        catch { }
    }

    // A rebind to a different controller must never keep the previous controller's retained entities: consumers that fail to subscribe (no readable wrapper, e.g. test fakes) would otherwise keep serving stale structures from the old controller.
    private void ClearAll()
    {
        lock (_lock)
        {
            Interlocked.Exchange(ref _retainedReseedStamp, 0);
            _areaRevision++;
            _hasSeenSimulacrumStarter = false;
            _groundLabelGenerations.Clear();
            Interlocked.Exchange(ref _lastSimulacrumDropAt, 0);
            ClearTrackedEntities();
        }
    }

    private void ClearTrackedEntities()
    {
        _blight.Clear();
        _offscreenStructures.Clear();
        _settlersOre.Clear();
        _shrines.Clear();
        _ritualBlockers.Clear();
        _lostShipment.Clear();
        _ultimatumCursedCurrency.Clear();
        _mercenaries.Clear();
        _animateGuardians.Clear();
        _spectres.Clear();
        _iceCaveFossils.Clear();
        _delveEncounterNodes.Clear();
        _expeditionRemnants.Clear();
        _expeditionIndicators.Clear();
        _expeditionDetonators.Clear();
        _expeditionMarkers.Clear();
        _spentExpeditionDetonators.Clear();
    }

    // Shared reseed (one full retained-cache walk refills every category), gated at the hub level so concurrent consumer-driven reseeds (blight + offscreen both use a 2s cadence) run at most one walk per window.
    private const long ReseedIntervalMs = 2000;

    internal void Reseed()
    {
        lock (_subscriptionLock)
        {
            long now = Environment.TickCount64;
            if (_subscribedController == null || now - _lastReseedMs < ReseedIntervalMs)
                return;
            _lastReseedMs = now;
            ReseedCore();
        }
    }

    // Clears and re-seeds from the retained cache of the currently subscribed controller, classifying every entity into every category. Seed from the retained cache; fall back to the valid-only view when the retained cache is unreadable (test fakes, defensive).
    private void ReseedCore()
    {
        Interlocked.Exchange(ref _retainedReseedStamp, 0);
        int areaRevision;
        lock (_lock)
        {
            ClearTrackedEntities();
            areaRevision = _areaRevision;
        }
        GameController? gc = _subscribedController;
        if (gc == null)
            return;
        long start = Stopwatch.GetTimestamp();
        long allocStart = GC.GetAllocatedBytesForCurrentThread();
        try
        {
            bool readable = true;
            if (!EntityQueryService.TryVisitRetainedEntities(gc, entity => readable &= Classify(entity, areaRevision)))
                EntityQueryService.VisitValidEntities(gc, entity => { Classify(entity, areaRevision); return false; });
            else if (readable)
                lock (_lock)
                    if (areaRevision == _areaRevision && ReferenceEquals(gc, _subscribedController))
                        Interlocked.Exchange(ref _retainedReseedStamp, Interlocked.Increment(ref _retainedReseedSerial));
        }
        finally
        {
            AccumulateCost(
                GC.GetAllocatedBytesForCurrentThread() - allocStart,
                (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency);
        }
    }

    private void OnEntityAdded(Entity entity)
    {
        if (entity == null)
            return;
        long start = Stopwatch.GetTimestamp();
        long allocStart = GC.GetAllocatedBytesForCurrentThread();
        try
        {
            Classify(entity, _areaRevision, added: true);
        }
        finally
        {
            AccumulateCost(
                GC.GetAllocatedBytesForCurrentThread() - allocStart,
                (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency);
        }
    }

    private void OnEntityRemoved(Entity entity)
    {
        if (entity == null)
            return;
        long start = Stopwatch.GetTimestamp();
        long allocStart = GC.GetAllocatedBytesForCurrentThread();
        try
        {
            long id = TryGetEntityId(entity);
            lock (_lock)
            {
                InvalidateGroundLabelOnRemoval(id);
                _blight.Remove(id);
                _offscreenStructures.Remove(id);
                _settlersOre.Remove(id);
                _shrines.Remove(id);
                _ritualBlockers.Remove(id);
                _lostShipment.Remove(id);
                _ultimatumCursedCurrency.Remove(id);
                _mercenaries.Remove(id);
                _animateGuardians.Remove(id);
                _spectres.Remove(id);
                _iceCaveFossils.Remove(id);
                _delveEncounterNodes.Remove(id);
                if (_expeditionRemnants.Remove(id)) _expeditionRemnantRevision++;
                _expeditionIndicators.Remove(id);
                _expeditionDetonators.Remove(id);
                _expeditionMarkers.Remove(id);
            }
        }
        finally
        {
            AccumulateCost(
                GC.GetAllocatedBytesForCurrentThread() - allocStart,
                (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency);
        }
    }

    private void OnAreaChanged(AreaInstance area)
        => ClearAll();

    // ONE path read shared by every category, plus a direct type read only for the offscreen AreaTransition fallback. This is the only read on the walking-triggered entity-event burst regardless of how many categories are registered.
    private bool Classify(Entity entity, int areaRevision, bool added = false)
    {
        GameController? controller = _subscribedController;
        if (controller == null)
            return false;

        string path = ReadPath(entity);
        long id = TryGetEntityId(entity);
        bool readable = true;
        if (path.Length == 0 || id <= 0)
        {
            try { readable = !entity.IsValid; }
            catch { readable = false; }
        }

        // Most of these categories only have consumers in PoE1.
        bool isPoE1 = !HostGame.IsPoE2;
        bool isBlight = isPoE1 && IsBlightPath(path);
        bool isSettlers = isPoE1 && MechanicRuleCatalog.IsSettlersOrePath(path);
        bool isShrine = IsShrineEntity(path, entity);
        bool isRitual = path.Contains(RitualBlockerMarker, StringComparison.Ordinal);
        bool isLostShipment = isPoE1 && IsLostShipmentPath(path);
        bool isUltimatumCursedCurrency = isPoE1 && MechanicIds.IsUltimatumCursedCurrencyPath(path);
        bool isMercenary = isPoE1 ? IsMercenaryPath(path) : IsPoE2MercenaryPath(path);
        bool isAnimateGuardian = isPoE1 && IsAnimateGuardianPath(path);
        bool isSpectre = isPoE1 && IsSpectrePath(path);
        bool isIceCaveFossil = isPoE1 && MechanicIds.IsIceCavesFossilPath(path);
        bool isDelveEncounterNode = isPoE1 && MechanicIds.IsDelveEncounterNodePath(path);
        bool isExpeditionRemnant = !isPoE1 && path.StartsWith(ExpeditionRemnantPath, StringComparison.OrdinalIgnoreCase);
        bool isExpeditionIndicator = !isPoE1 && path.Equals(ExpeditionPlacementIndicatorPath, StringComparison.OrdinalIgnoreCase);
        bool isExpeditionDetonator = !isPoE1 && path.Contains("Expedition/ExpeditionDetonator", StringComparison.OrdinalIgnoreCase);
        bool isExpeditionMarker = !isPoE1 && path.StartsWith(ExpeditionMarkerPath, StringComparison.OrdinalIgnoreCase);
        bool isOffscreen = IsOffscreenStructurePath(path) || isShrine;
        if (!isOffscreen)
        {
            try { isOffscreen = entity.Type == EntityType.AreaTransition; }
            catch { }
        }

        lock (_lock)
        {
            if (areaRevision != _areaRevision || !ReferenceEquals(controller, _subscribedController))
                return false;

            if (added)
                InvalidateGroundLabelOnAdd(id);

            if (!_hasSeenSimulacrumStarter && MechanicIds.IsSimulacrumPath(path))
                _hasSeenSimulacrumStarter = true;
            if (added && _hasSeenSimulacrumStarter
                && path.Equals("Metadata/MiscellaneousObjects/WorldItem", StringComparison.OrdinalIgnoreCase))
                Interlocked.Exchange(ref _lastSimulacrumDropAt, Environment.TickCount64);
            if (isBlight) _blight[id] = entity;
            if (isOffscreen) _offscreenStructures[id] = entity;
            if (isSettlers) _settlersOre[id] = entity;
            if (isShrine) _shrines[id] = entity;
            if (isRitual) _ritualBlockers[id] = entity;
            if (isLostShipment) _lostShipment[id] = entity;
            if (isUltimatumCursedCurrency) _ultimatumCursedCurrency[id] = entity;
            if (isMercenary) _mercenaries[id] = entity;
            if (isAnimateGuardian) _animateGuardians[id] = entity;
            if (isSpectre) _spectres[id] = entity;
            if (isIceCaveFossil) _iceCaveFossils[id] = entity;
            if (isDelveEncounterNode) _delveEncounterNodes[id] = entity;
            if (isExpeditionRemnant && (!_expeditionRemnants.TryGetValue(id, out Entity? remnant) || !ReferenceEquals(remnant, entity)))
            {
                _expeditionRemnants[id] = entity;
                _expeditionRemnantRevision++;
            }
            if (isExpeditionIndicator) _expeditionIndicators[id] = entity;
            if (isExpeditionDetonator && !_spentExpeditionDetonators.Contains(id)) _expeditionDetonators[id] = entity;
            if (isExpeditionMarker) _expeditionMarkers[id] = entity;
        }
        return readable;
    }

    // Only the snapshot cache registers IDs. These callbacks never add entries.
    private void InvalidateGroundLabelOnAdd(long id)
    {
        _entityEventRevision++;
        if (id <= 0)
        {
            // An unidentified add could represent reuse of any tracked ID.
            _groundLabelGenerationFloor = ++_groundLabelGeneration;
            Interlocked.Increment(ref _groundItemRevision);
        }
        else if (_groundLabelGenerations.ContainsKey(id))
        {
            _groundLabelGenerations[id] = ++_groundLabelGeneration;
            Interlocked.Increment(ref _groundItemRevision);
        }
    }

    private void InvalidateGroundLabelOnRemoval(long id)
    {
        _entityEventRevision++;
        // Stream-out can raise removal while the retained index still confirms the same target.
        if (id <= 0 || _groundLabelGenerations.ContainsKey(id))
            Interlocked.Increment(ref _groundItemRevision);
    }

    // Path read is DIRECT first (the freeze-rule pattern: the entity-event burst must never do a dynamic dispatch per entity), falling back to a DynamicAccess read only for test probes whose base Path getter throws. In production the direct read succeeds, so the hub adds ZERO DLR reads per entity — the shared reseed and per-event classification stay off the DLR counter.
    private static string ReadPath(Entity entity)
    {
        try
        {
            string? direct = entity.Path;
            return direct ?? string.Empty;
        }
        catch
        {
        }
        return DynamicAccess.TryReadString(entity, DynamicAccessProfiles.Path, out string resolved)
            ? resolved
            : string.Empty;
    }

    private void AccumulateCost(long bytes, double ms)
    {
        lock (_lock)
        {
            _pendingCostBytes += bytes;
            _pendingCostMs += ms;
        }
    }

    // Fail-safe Id read (the established pattern): the obfuscated base getter throws on uninitialized entities, and a 0-key fallback preserves presence semantics for those.
    private static long TryGetEntityId(Entity entity)
    {
        try { return entity.Id; }
        catch { return 0; }
    }

    internal const string BlightObjectsMetadata = "Metadata/Terrain/Leagues/Blight/Objects/";
    private const string BlightTowerPathMarker = "BlightTower";
    private const string BlightFoundationPathMarker = "BlightFoundation";
    private const string ShrinePathMarker = "DarkShrine";
    private const string RitualBlockerMarker = "RitualBlocker";
    private const string LostShipmentCratePathMarker = "LostShipmentCrate";
    private const string LostShipmentLoosePathMarker = "LostShipment";
    private const string MercenaryPathMarker = "Monsters/Mercenaries/Mercenary";
    private const string AnimateGuardianPathMarker = "Monsters/AnimatedItem/AnimatedArmour";
    private const string SpectrePathMarker = "LeagueAzmeri/SpecialCorpses";

    private static bool IsBlightPath(string path)
        => path.Contains(BlightObjectsMetadata, StringComparison.OrdinalIgnoreCase)
        || (path.Contains("Blight", StringComparison.OrdinalIgnoreCase)
            && (path.Contains("Spawner", StringComparison.OrdinalIgnoreCase)
                || path.Contains("Portal", StringComparison.OrdinalIgnoreCase)))
        || path.Contains(BlightTowerPathMarker, StringComparison.OrdinalIgnoreCase)
        || path.Contains(BlightFoundationPathMarker, StringComparison.OrdinalIgnoreCase);

    internal static bool IsLostShipmentPath(string path)
        => path.Contains(LostShipmentCratePathMarker, StringComparison.OrdinalIgnoreCase)
        || path.Contains(LostShipmentLoosePathMarker, StringComparison.OrdinalIgnoreCase);

    internal static bool IsMercenaryPath(string path)
        => path.Contains(MercenaryPathMarker, StringComparison.OrdinalIgnoreCase)
            && path.Contains("Allied", StringComparison.OrdinalIgnoreCase);

    internal static bool IsPoE2MercenaryPath(string path)
        => path.Contains("Companions/SquirePlayerSummoned", StringComparison.OrdinalIgnoreCase);

    internal static bool IsAnimateGuardianPath(string path)
        => path.Contains(AnimateGuardianPathMarker, StringComparison.OrdinalIgnoreCase);

    internal static bool IsSpectrePath(string path)
        => path.Contains(SpectrePathMarker, StringComparison.OrdinalIgnoreCase);

    // Current-league shrines (e.g. Shrouded Shrine) carry the Shrine component but a path without "DarkShrine"; the component read is gated on a path hint to keep the event burst one read per entity.
    internal static bool IsShrineEntity(string path, Entity entity)
    {
        if (path.Contains(ShrinePathMarker, StringComparison.OrdinalIgnoreCase))
            return true;
        if (!path.Contains("Shrine", StringComparison.OrdinalIgnoreCase))
            return false;
        return DynamicAccess.TryHasComponent<Shrine>(entity, out bool hasShrine) && hasShrine;
    }

    // Shared offscreen-structure path classification (also used by OffscreenTraversalTargetResolver's tested IsOffscreenWalkableStructure so the path markers live in one place).
    internal static bool IsOffscreenStructurePath(string path)
        => path.Contains(Constants.CleansingFireAltar, StringComparison.OrdinalIgnoreCase)
        || path.Contains(Constants.TangleAltar, StringComparison.OrdinalIgnoreCase)
        || path.Contains("AreaTransition", StringComparison.OrdinalIgnoreCase)
        || path.Contains("LabyrinthTrial", StringComparison.OrdinalIgnoreCase)
        || path.Contains("TrialPortal", StringComparison.OrdinalIgnoreCase)
        || path.Contains("Labyrinth/Trial", StringComparison.OrdinalIgnoreCase)
        || MechanicIds.IsDelveOffscreenWalkTargetPath(path)
        || MechanicIds.IsFatesCardPath(path)
        || path.Contains(ShrinePathMarker, StringComparison.OrdinalIgnoreCase);
}

// A category's retained-entity view over the shared hub: Snapshot/Count/Any/Clear all take the hub's shared lock, so event handlers and consumers never deadlock or race.
internal sealed class TrackedEntityView
{
    private readonly Lock _lock;
    private readonly Dictionary<long, Entity> _entities;

    internal TrackedEntityView(Lock sharedLock, Dictionary<long, Entity> entities)
    {
        _lock = sharedLock;
        _entities = entities;
    }

    internal List<Entity> Snapshot()
    {
        lock (_lock) return [.. _entities.Values];
    }

    internal void CopyTo(List<Entity> destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        lock (_lock)
        {
            destination.Clear();
            foreach (Entity entity in _entities.Values)
                destination.Add(entity);
        }
    }

    internal int Count
    {
        get { lock (_lock) return _entities.Count; }
    }

    // Allocation-free existence check (e.g. presence semantics with a live-validity predicate).
    internal bool Any(Func<Entity, bool> predicate)
    {
        lock (_lock)
        {
            foreach (Entity entity in _entities.Values)
                if (predicate(entity))
                    return true;
            return false;
        }
    }

    // Clears the retained set WITHOUT unsubscribing, so live events keep refilling it.
    internal void Clear()
    {
        lock (_lock) _entities.Clear();
    }
}
