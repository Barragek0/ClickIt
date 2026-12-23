namespace ClickIt.Features.Click.Selection
{
    internal readonly record struct OffscreenTraversalTargetResolverDependencies(
        ClickItSettings Settings,
        GameController GameController,
        MechanicPriorityContextProvider MechanicPriorityContextProvider,
        ClickLabelInteractionService LabelInteraction,
        ILabelInteractionPort LabelInteractionPort,
        VisibleLabelSnapshotProvider VisibleLabelSnapshots,
        Func<Vector2, string, bool> IsClickableInEitherSpace,
        PathfindingLabelSuppressionEvaluator PathfindingLabelSuppression,
        Action<string>? DebugLog = null,
        Func<LabelOnGround, IReadOnlyList<LabelOnGround>?, bool>? IsLabelFullyOverlapped = null,
        Func<Entity, bool>? ShouldApproachAltar = null,
        Func<RectangleF, bool>? IsBlightLabelRegionClickable = null);

    internal sealed class OffscreenTraversalTargetResolver(OffscreenTraversalTargetResolverDependencies dependencies)
    {
        private readonly OffscreenTraversalTargetResolverDependencies _dependencies = dependencies;
        internal readonly record struct CachedLabelTarget(LabelOnGround? Label, GroundLabelSnapshotCache.Snapshot Item, int VisibleIndex, int AreaRevision);

        // EntityEventHub retains offscreen structures with one subscription and one path read per event. Their live state is re-read during resolution. Cursed Currency is checked ahead of the short cached result so an unrelated sticky walk cannot continue once an Ultimatum target appears.
        private Entity? _cachedWalkTarget;
        private string? _cachedWalkMechanicId;
        private CachedLabelTarget? _cachedGroundTarget;
        private (GroundLabelSnapshotCache.Snapshot Item, int AreaRevision, long SeenAtMs)? _lastGroundItemApproach;
        private long _cachedWalkTargetAtMs;
        private PricingEligibilityVersion _cachedWalkPricingVersion;
        private long _cachedWalkPricedLabelRevision;
        private int _extraVisibleLabelCursor;
        private long _nextExtraVisibleLabelScanMs;
        private GroundLabelSnapshotCache.Snapshot[]? _retainedSweepItems;
        private RetainedTargetRank[]? _retainedSweepRanks;
        private int _retainedSweepCount;
        private int _retainedSweepIndex;
        private RetainedSweepKey _retainedSweepKey;
        private HashSet<long>? _retainedSweepExcluded;
        internal readonly record struct RetainedTargetRank(int Tier, MechanicRank Rank, float Distance)
            : IComparable<RetainedTargetRank>
        {
            public int CompareTo(RetainedTargetRank other)
                => Tier != other.Tier ? Tier.CompareTo(other.Tier) : CandidateRankingEngine.CompareRanks(Rank, other.Rank);
        }

        private readonly record struct RetainedSweepKey(int Area, long CacheRevision, long GroundItemRevision,
            NumericsVector2 Player, IReadOnlyList<string> Whitelist, IReadOnlyList<string> Blacklist,
            bool ClickItems, bool InventoryFull, bool IsFallback, int FallbackTier, string? RequiredMechanic, MechanicPriorityContext Priority,
            PricingEligibilityVersion PricingVersion);
        internal bool HasPendingRetainedLabelSweep => _retainedSweepItems != null && _retainedSweepIndex < _retainedSweepCount;
        private const long OffscreenTargetCacheWindowMs = 250;
        private readonly record struct TraversalProbe(IReadOnlySet<long>? Excluded, int FallbackTier, string? RequiredMechanicId)
        {
            internal bool IsFallback => Excluded != null;
            internal bool Excludes(Entity entity)
            {
                if (Excluded == null
                    || !DynamicAccess.TryGetDynamicValue(entity, DynamicAccessProfiles.Address, out object? value)
                    || value == null)
                    return false;

                long address = Convert.ToInt64(value);
                return address != 0 && Excluded.Contains(address);
            }
        }

        internal Entity? ResolveHigherPriorityWalkTarget(IReadOnlySet<long> excluded, int fallbackTier, string? requiredMechanicId = null)
            => ResolveHigherPriorityWalkTarget(excluded, fallbackTier, out _, requiredMechanicId);

        internal Entity? ResolveHigherPriorityWalkTarget(IReadOnlySet<long> excluded, int fallbackTier,
            out CachedLabelTarget? cachedGroundTarget, string? requiredMechanicId = null)
        {
            var probe = new TraversalProbe(excluded, fallbackTier, requiredMechanicId);
            cachedGroundTarget = null;
            if (requiredMechanicId is MechanicIds.Fates or MechanicIds.Items)
            {
                var item = ResolveNearestOffscreenLabelBackedTarget(probe);
                cachedGroundTarget = item.CachedItem;
                CachedLabelTarget? retained = ResolveNearestRetainedLabelTarget(probe);
                if (retained == null && HasPendingRetainedLabelSweep)
                {
                    cachedGroundTarget = null;
                    return null;
                }
                if (retained is { } candidate && TryGetCachedLabelDistance(candidate.Item, out float candidateDistance))
                {
                    float currentDistance = float.MaxValue;
                    if (item.CachedItem is { } cached)
                        _ = TryGetCachedLabelDistance(cached.Item, out currentDistance);
                    else if (item.Target != null && !DynamicAccess.TryReadFloat(item.Target, DynamicAccessProfiles.DistancePlayer, out currentDistance))
                        return item.Target;

                    _dependencies.MechanicPriorityContextProvider.Refresh();
                    MechanicPriorityContext context = _dependencies.MechanicPriorityContextProvider.CreateContext();
                    MechanicRank candidateRank = CandidateRankingEngine.BuildRank(candidateDistance, requiredMechanicId, context);
                    MechanicRank currentRank = CandidateRankingEngine.BuildRank(currentDistance, requiredMechanicId, context);
                    if ((item.Target == null && item.CachedItem == null)
                        || OffscreenTargetRanker.ShouldPromoteCandidate(candidateRank, currentRank, true))
                    {
                        cachedGroundTarget = candidate;
                        return null;
                    }
                }
                return item.Target ?? (cachedGroundTarget == null && requiredMechanicId == MechanicIds.Fates
                    ? ResolveNearestOffscreenFateCard(probe) : null);
            }
            return ResolveNearestOffscreenWalkTargetCore(probe, out cachedGroundTarget, out _);
        }

        // Retains any entity that could be an offscreen walk target: an eldritch altar (path marker), an area transition (type or path marker), or a shrine (path marker). One path read + type read per EntityAdded keeps the event handler cheap. The per-category resolution still applies its own targetable/clickable filters on top of this coarse retained set.
        internal static bool IsOffscreenWalkableStructure(Entity entity)
        {
            if (entity == null)
                return false;
            string path = DynamicAccess.TryReadString(entity, DynamicAccessProfiles.Path, out string resolvedPath)
                ? resolvedPath
                : string.Empty;
            if (EntityEventHub.IsShrineEntity(path, entity))
                return true;
            if (EntityEventHub.IsOffscreenStructurePath(path))
                return true;
            try { return entity.Type == EntityType.AreaTransition; }
            catch { return false; }
        }

        private void EnsureStructureSubscription()
        {
            EntityEventHub.Instance.EnsureSubscribed(_dependencies.GameController);
            if (EntityEventHub.Instance.OffscreenStructures.Count == 0 && Environment.TickCount64 - _lastStructureReseedMs >= StructureReseedIntervalMs)
            {
                _lastStructureReseedMs = Environment.TickCount64;
                EntityEventHub.Instance.Reseed();
            }
        }

        private const long StructureReseedIntervalMs = 2000;
        private long _lastStructureReseedMs;

        internal bool TryResolveRankedWalkTarget(ClickTickContext context, ClickCandidates candidates,
            out Entity? entity, out CachedLabelTarget? cachedTarget, out bool pending)
        {
            pending = false;
            entity = ResolveNearestOffscreenWalkTarget(out cachedTarget);
            if (cachedTarget is { } cached && TryGetCachedLabelDistance(cached.Item, out float cachedDistance)
                && CandidateRankingEngine.ShouldPreferWalkTarget(cached.Item.MechanicId, cachedDistance, context, candidates, _dependencies.LabelInteraction))
                return true;
            if (entity != null && _cachedWalkMechanicId is { } mechanicId
                && DynamicAccess.TryReadFloat(entity, DynamicAccessProfiles.DistancePlayer, out float liveDistance)
                && float.IsFinite(liveDistance) && liveDistance > 0
                && CandidateRankingEngine.ShouldPreferWalkTarget(mechanicId, liveDistance, context, candidates, _dependencies.LabelInteraction))
                return true;

            if (HasPendingRetainedLabelSweep)
            {
                var next = _retainedSweepItems![_retainedSweepIndex];
                pending = CandidateRankingEngine.ShouldPreferWalkTarget(next.MechanicId,
                    _retainedSweepRanks![_retainedSweepIndex].Distance, context, candidates, _dependencies.LabelInteraction);
            }
            return false;
        }

        private GroundLabelSnapshotCache.Snapshot? RecentGroundItemApproach
            => _lastGroundItemApproach is { } target && target.AreaRevision == EntityEventHub.Instance.AreaRevision
                && Environment.TickCount64 - target.SeenAtMs < OffscreenTargetCacheWindowMs
                ? target.Item : null;

        internal bool HasRecentGroundItemApproach => RecentGroundItemApproach.HasValue;

        internal void ClearGroundItemHandoff() => _lastGroundItemApproach = null;

        private void RememberGroundItemApproach(CachedLabelTarget? candidate, long now)
        {
            if (candidate is { Item.LabelMechanicId: null } ground)
                _lastGroundItemApproach = (ground.Item, ground.AreaRevision, now);
        }

        internal Entity? ResolveNearestOffscreenWalkTarget()
            => ResolveNearestOffscreenWalkTarget(out _);

        internal Entity? ResolveNearestOffscreenWalkTarget(out CachedLabelTarget? groundTarget)
        {
            groundTarget = null;
            long now = Environment.TickCount64;
            EntityEventHub hub = EntityEventHub.Instance;
            PricingEligibilityVersion pricingVersion = _dependencies.LabelInteractionPort.PricingEligibilityVersion;
            long labelRevision = pricingVersion.Preferences != null ? _dependencies.LabelInteractionPort.GroundLabelCacheRevision : 0;
            bool pricingChanged = _cachedWalkPricingVersion != pricingVersion || _cachedWalkPricedLabelRevision != labelRevision;
            if (pricingChanged)
            {
                _cachedWalkPricingVersion = pricingVersion;
                _cachedWalkPricedLabelRevision = labelRevision;
                ClearGroundItemHandoff();
                ResetRetainedSweep();
            }
            if (!HostGame.IsPoE2 && _dependencies.Settings.ClickUltimatumCursedCurrency.Value)
            {
                hub.EnsureSubscribed(_dependencies.GameController);
                if (hub.UltimatumCursedCurrency.Count > 0
                    && ResolveCursedCurrencyWalkTarget(default(TraversalProbe)) is { } urgentCursedCurrency)
                {
                    _cachedWalkTarget = urgentCursedCurrency;
                    _cachedWalkMechanicId = MechanicIds.UltimatumCursedCurrency;
                    _cachedGroundTarget = null;
                    ClearGroundItemHandoff();
                    _cachedWalkTargetAtMs = now;
                    return urgentCursedCurrency;
                }
            }

            if (!pricingChanged && now - _cachedWalkTargetAtMs < OffscreenTargetCacheWindowMs)
            {
                if (_cachedGroundTarget is { } cachedGround && MechanicIds.GetFallbackTier(cachedGround.Item.MechanicId) == 0
                    && IsCachedLabelTargetEligible(cachedGround, requireCurrentList: false))
                {
                    groundTarget = cachedGround;
                    RememberGroundItemApproach(cachedGround, now);
                    return null;
                }
                if (_cachedWalkTarget == null)
                {
                    if (_cachedGroundTarget == null && _retainedSweepItems == null && !HasRecentGroundItemApproach)
                        return null;
                }
                if (_cachedWalkTarget != null && DynamicAccess.TryReadString(_cachedWalkTarget, DynamicAccessProfiles.Path, out string cachedPath)
                    && !MechanicIds.IsIceCavesFossilPath(cachedPath)
                    && !MechanicIds.IsDelveCrawlerPath(cachedPath)
                    && !MechanicIds.IsSimulacrumPath(cachedPath)
                    && !MechanicIds.IsFatesBossPath(cachedPath)
                    && (!MechanicIds.IsFatesCardPath(cachedPath)
                        || (!HostGame.IsPoE2 && _dependencies.Settings.ClickFates.Value && IsTargetableFateCard(_cachedWalkTarget, cachedPath)))
                    && (!AreaClassification.IsAzuriteMine(_dependencies.GameController)
                        || !cachedPath.Contains("strongbox", StringComparison.OrdinalIgnoreCase)
                        || !_dependencies.LabelInteraction.IsLockedStrongbox(_cachedWalkTarget, _dependencies.VisibleLabelSnapshots.GetCachedLabels()))
                    && IsCachedTargetEnabled(_cachedWalkTarget, cachedPath)
                    && OffscreenPathingMath.IsEligibleDelveTraversalTarget(_cachedWalkTarget, cachedPath))
                    return _cachedWalkTarget;
            }

            Entity? resolved = ResolveNearestOffscreenWalkTargetCore(default, out groundTarget, out _cachedWalkMechanicId);
            _cachedWalkTarget = resolved;
            _cachedGroundTarget = groundTarget;
            if (resolved != null && _cachedWalkMechanicId != MechanicIds.Items)
                ClearGroundItemHandoff();
            else
                RememberGroundItemApproach(groundTarget, now);
            _cachedWalkTargetAtMs = now;
            return resolved;
        }

        private bool IsCachedTargetEnabled(Entity target, string path)
        {
            ClickItSettings settings = _dependencies.Settings;
            if (HostGame.IsPoE2 && MechanicIds.IsDelveOffscreenWalkTargetPath(path))
                return false;
            if (MechanicIds.IsTangledFossilInitiatorPath(path))
                return settings.ClickDelveSpawners.Value;
            if (MechanicIds.IsDelveRewardChestPath(path))
                return ResolveDelveChestMechanic(target, path) != null;
            if (MechanicIds.IsDelveOffscreenWalkTargetPath(path))
                return settings.ClickAzuriteVeins.Value;
            if (OffscreenPathingMath.IsEldritchAltarPath(path))
                return !HostGame.IsPoE2 && OffscreenPathingMath.GetEldritchAltarMechanicIdForPath(settings.ClickExarchAltars.Value, settings.ClickEaterAltars.Value, path) != null;
            if (EntityEventHub.IsShrineEntity(path, target))
                return settings.ClickShrines.Value && ShrineService.IsClickableShrineCandidate(target);
            if (DynamicAccess.TryGetDynamicValue(target, DynamicAccessProfiles.Type, out object? type)
                && type is EntityType entityType
                && (entityType == EntityType.AreaTransition || path.Contains("AreaTransition", StringComparison.OrdinalIgnoreCase)))
                return MechanicClassifier.GetAreaTransitionMechanicId(settings.ClickAreaTransitions.Value, !HostGame.IsPoE2 && settings.ClickLabyrinthTrials.Value, entityType, path) != null;

            IReadOnlyList<LabelOnGround>? labels = GetTraversalLabels();
            if (labels == null || !DynamicAccess.TryReadEntityAddress(target, out long targetAddress) || targetAddress == 0)
                return false;
            foreach (LabelOnGround label in labels)
            {
                if (DynamicAccess.TryGetLabelItemOnGround(label, out Entity? item)
                    && DynamicAccess.TryReadEntityAddress(item, out long address) && address == targetAddress)
                {
                    string? mechanicId = _dependencies.LabelInteractionPort.GetMechanicIdForLabel(label);
                    return !string.IsNullOrWhiteSpace(mechanicId) && _dependencies.LabelInteraction.CanSelectLabel(label, mechanicId);
                }
            }
            return false;
        }

        private Entity? ResolveNearestOffscreenWalkTargetCore(TraversalProbe probe, out CachedLabelTarget? groundTarget,
            out string? resolvedMechanicId)
        {
            groundTarget = null;
            resolvedMechanicId = null;
            Entity? cursedCurrencyTarget = ResolveCursedCurrencyWalkTarget(probe);
            if (cursedCurrencyTarget != null)
            {
                _dependencies.DebugLog?.Invoke("[TraversalResolver] Prioritizing eligible Ultimatum Cursed Currency over other walk targets");
                resolvedMechanicId = MechanicIds.UltimatumCursedCurrency;
                return cursedCurrencyTarget;
            }

            (Entity? labelBackedTarget, string? labelMechanicId, CachedLabelTarget? cachedItem) = ResolveNearestOffscreenLabelBackedTarget(probe);
            CachedLabelTarget? retainedItem = ResolveNearestRetainedLabelTarget(probe);
            (Entity? eldritchAltarTarget, string? eldritchAltarMechanicId) = ResolveNearestOffscreenEldritchAltarTarget(probe);
            Entity? shrineTarget = ResolveNearestOffscreenShrineTarget(probe);
            (Entity? areaTransitionTarget, string? areaTransitionMechanicId) = ResolveNearestOffscreenAreaTransitionTarget(probe);
            (Entity? delveTarget, string? delveMechanicId) = ResolveNearestOffscreenDelveTarget(probe);
            Entity? fateCardTarget = ResolveNearestOffscreenFateCard(probe);

            _dependencies.DebugLog?.Invoke(string.Format("[TraversalResolver] ResolveNearestOffscreenWalkTarget: label={0} altar={1} shrine={2} transition={3}",
                    DescribePath(labelBackedTarget), DescribePath(eldritchAltarTarget),
                    shrineTarget != null ? "yes" : "null", DescribePath(areaTransitionTarget)));

            if (labelBackedTarget == null && cachedItem == null && retainedItem == null && eldritchAltarTarget == null && shrineTarget == null && areaTransitionTarget == null && delveTarget == null && fateCardTarget == null && !HasPendingRetainedLabelSweep)
                return null;

            _dependencies.MechanicPriorityContextProvider.Refresh();
            MechanicPriorityContext mechanicPriorityContext = _dependencies.MechanicPriorityContextProvider.CreateContext();

            Entity? best = null;
            string? bestMechanicId = null;
            MechanicRank bestRank = default;
            bool hasBest = false;

            Consider(labelBackedTarget, labelMechanicId);
            Consider(eldritchAltarTarget, eldritchAltarMechanicId);
            Consider(shrineTarget, MechanicIds.Shrines);
            Consider(areaTransitionTarget, areaTransitionMechanicId);
            Consider(delveTarget, delveMechanicId);
            Consider(fateCardTarget, MechanicIds.Fates);

            CachedLabelTarget? bestGround = null;
            ConsiderGround(cachedItem);
            ConsiderGround(retainedItem);

            if (HasPendingRetainedLabelSweep && (!hasBest
                || _retainedSweepRanks![_retainedSweepIndex].CompareTo(
                    new RetainedTargetRank(MechanicIds.GetFallbackTier(bestMechanicId), bestRank, 0)) < 0))
                return null;

            groundTarget = bestGround;
            resolvedMechanicId = bestMechanicId;
            return best;

            void ConsiderGround(CachedLabelTarget? candidate)
            {
                if (candidate is not { } ground || !TryGetCachedLabelDistance(ground.Item, out float distance))
                    return;
                MechanicRank rank = CandidateRankingEngine.BuildRank(distance, ground.Item.MechanicId, mechanicPriorityContext);
                if (hasBest && new RetainedTargetRank(MechanicIds.GetFallbackTier(ground.Item.MechanicId), rank, distance)
                    .CompareTo(new RetainedTargetRank(MechanicIds.GetFallbackTier(bestMechanicId), bestRank, 0)) >= 0)
                    return;
                best = null;
                bestGround = ground;
                bestMechanicId = ground.Item.MechanicId;
                bestRank = rank;
                hasBest = true;
            }

            void Consider(Entity? candidate, string? mechanicId)
            {
                if (candidate == null
                    || !IsTraversalEntityValid(candidate)
                    || !DynamicAccess.TryReadBool(candidate, DynamicAccessProfiles.IsHidden, out bool isHidden) || isHidden
                    || OffscreenPathingMath.IsEntityHiddenByMinimapIcon(candidate)
                    || string.IsNullOrWhiteSpace(mechanicId)
                    || !DynamicAccess.TryReadFloat(candidate, DynamicAccessProfiles.DistancePlayer, out float distance))
                    return;

                MechanicRank rank = CandidateRankingEngine.BuildRank(distance, mechanicId, mechanicPriorityContext);
                _ = OffscreenTargetRanker.TryPromoteRankedCandidate(
                    ref best, ref bestMechanicId, ref bestRank, ref hasBest, candidate, mechanicId, rank,
                    allowInvalidItem: mechanicId == MechanicIds.Items);
            }
        }

        private Entity? ResolveCursedCurrencyWalkTarget(TraversalProbe probe)
        {
            ClickItSettings settings = _dependencies.Settings;
            if (HostGame.IsPoE2 || !settings.ClickUltimatumCursedCurrency.Value
                || (probe.RequiredMechanicId != null && probe.RequiredMechanicId != MechanicIds.UltimatumCursedCurrency))
                return null;

            EntityEventHub hub = EntityEventHub.Instance;
            hub.EnsureSubscribed(_dependencies.GameController);
            List<Entity> entities = hub.UltimatumCursedCurrency.Snapshot();
            Entity? best = null;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < entities.Count; i++)
            {
                Entity entity = entities[i];
                if (probe.Excludes(entity)
                    || !DynamicAccess.TryReadBool(entity, DynamicAccessProfiles.IsValid, out bool isValid)
                    || !DynamicAccess.TryReadBool(entity, DynamicAccessProfiles.IsHidden, out bool isHidden)
                    || !DynamicAccess.TryReadBool(entity, DynamicAccessProfiles.IsTargetable, out bool isTargetable)
                    || !DynamicAccess.TryReadBool(entity, DynamicAccessProfiles.IsOpened, out bool isOpened)
                    || !DynamicAccess.TryReadString(entity, DynamicAccessProfiles.Path, out string path)
                    || !DynamicAccess.TryReadFloat(entity, DynamicAccessProfiles.DistancePlayer, out float distance)
                    || !CursedCurrencyTargetPolicy.ShouldWalkToward(
                        isValid, isHidden, isTargetable, isOpened, path, distance)
                    || OffscreenPathingMath.IsEntityHiddenByMinimapIcon(entity)
                    || !TryProjectEntityScreenPosition(entity, out _)
                    || (probe.IsFallback && MechanicIds.GetFallbackTier(MechanicIds.UltimatumCursedCurrency) >= probe.FallbackTier))
                    continue;

                var selector = new CursedCurrencyTargetSelector(new(settings, _dependencies.GameController,
                    _dependencies.DebugLog ?? (_ => { }), _dependencies.IsClickableInEitherSpace));
                if (selector.TryRefreshCandidate(entity, out _))
                    continue;

                if (distance >= bestDistance)
                    continue;

                best = entity;
                bestDistance = distance;
            }

            return best;
        }

        internal Entity? ResolveCursedCurrencyWalkTarget(IReadOnlySet<long>? excluded = null)
            => ResolveCursedCurrencyWalkTarget(excluded == null ? default : new TraversalProbe(excluded, 1, null));

        internal bool IsEligibleCursedCurrencyWalkTarget(Entity entity)
        {
            if (HostGame.IsPoE2 || !_dependencies.Settings.ClickUltimatumCursedCurrency.Value
                || !DynamicAccess.TryReadBool(entity, DynamicAccessProfiles.IsValid, out bool valid)
                || !DynamicAccess.TryReadBool(entity, DynamicAccessProfiles.IsHidden, out bool hidden)
                || !DynamicAccess.TryReadBool(entity, DynamicAccessProfiles.IsTargetable, out bool targetable)
                || !DynamicAccess.TryReadBool(entity, DynamicAccessProfiles.IsOpened, out bool opened)
                || !DynamicAccess.TryReadString(entity, DynamicAccessProfiles.Path, out string path)
                || !DynamicAccess.TryReadFloat(entity, DynamicAccessProfiles.DistancePlayer, out float distance))
                return false;
            return CursedCurrencyTargetPolicy.ShouldWalkToward(valid, hidden, targetable, opened, path, distance)
                && !OffscreenPathingMath.IsEntityHiddenByMinimapIcon(entity);
        }

        private Entity? ResolveNearestOffscreenFateCard(TraversalProbe probe)
            => HostGame.IsPoE2 || !_dependencies.Settings.ClickFates.Value ? null : ResolveNearestOffscreenEntityTarget(
                probe, IsTargetableFateCard, static (_, _) => MechanicIds.Fates).Target;

        private static bool IsTargetableFateCard(Entity entity, string path)
            => MechanicIds.IsFatesCardPath(path)
                && DynamicAccess.TryReadBool(entity, DynamicAccessProfiles.IsTargetable, out bool targetable) && targetable;

        private (Entity? Target, string? MechanicId) ResolveNearestOffscreenEldritchAltarTarget(TraversalProbe probe)
        {
            if (HostGame.IsPoE2 || (!_dependencies.Settings.ClickExarchAltars.Value && !_dependencies.Settings.ClickEaterAltars.Value))
                return (null, null);

            return ResolveNearestOffscreenEntityTarget(
                probe,
                includeEntity: static (entity, _) => DynamicAccess.TryReadBool(entity, DynamicAccessProfiles.IsTargetable, out bool isTargetable) && isTargetable,
                resolveMechanicId: (_, path) => OffscreenPathingMath.GetEldritchAltarMechanicIdForPath(
                    _dependencies.Settings.ClickExarchAltars.Value,
                    _dependencies.Settings.ClickEaterAltars.Value,
                    path));
        }

        private (Entity? Target, string? MechanicId) ResolveNearestOffscreenAreaTransitionTarget(TraversalProbe probe)
        {
            bool clickLabyrinthTrials = !HostGame.IsPoE2 && _dependencies.Settings.ClickLabyrinthTrials.Value;
            if (!_dependencies.Settings.ClickAreaTransitions.Value && !clickLabyrinthTrials)
                return (null, null);

            return ResolveNearestOffscreenEntityTarget(
                probe,
                includeEntity: (_, _) => true,
                resolveMechanicId: (entity, path) => MechanicClassifier.GetAreaTransitionMechanicId(
                    _dependencies.Settings.ClickAreaTransitions.Value,
                    clickLabyrinthTrials,
                    entity.Type,
                    path));
        }

        private (Entity? Target, string? MechanicId) ResolveNearestOffscreenDelveTarget(TraversalProbe probe)
        {
            if (HostGame.IsPoE2)
                return (null, null);
            if (!_dependencies.Settings.ClickDelveSpawners.Value
                && !_dependencies.Settings.ClickAzuriteVeins.Value
                && !_dependencies.Settings.ClickBasicChests.Value
                && !_dependencies.Settings.ClickLeagueChestsOther.Value
                && ClickSettingsFactory.BuildEnabledLeagueChestSpecificIds(_dependencies.Settings, true, isPoE2: false).Count == 0)
                return (null, null);

            return ResolveNearestOffscreenEntityTarget(
                probe,
                includeEntity: static (_, path) => MechanicIds.IsDelveOffscreenWalkTargetPath(path),
                resolveMechanicId: (entity, path) => MechanicIds.IsTangledFossilInitiatorPath(path)
                    ? (_dependencies.Settings.ClickDelveSpawners.Value ? MechanicIds.DelveEncounterInitiators : null)
                    : path.Contains("/DelveChests/", StringComparison.OrdinalIgnoreCase) ? ResolveDelveChestMechanic(entity, path)
                    : _dependencies.Settings.ClickAzuriteVeins.Value ? MechanicIds.DelveAzuriteVeins : null);
        }

        private string? ResolveDelveChestMechanic(Entity entity, string path)
        {
            ClickItSettings settings = _dependencies.Settings;
            string name = DynamicAccess.TryReadString(entity, DynamicAccessProfiles.RenderName, out string renderName)
                ? renderName : string.Empty;
            return MechanicClassifier.GetChestMechanicIdFromConfiguredRules(
                settings.ClickBasicChests.Value, true, settings.ClickLeagueChestsOther.Value,
                ClickSettingsFactory.BuildEnabledLeagueChestSpecificIds(settings, true, isPoE2: false),
                EntityType.Chest, path, name);
        }
        private Entity? ResolveNearestOffscreenShrineTarget(TraversalProbe probe)
        {
            if (!_dependencies.Settings.ClickShrines.Value)
                return null;

            return ResolveNearestOffscreenEntityTarget(
                probe,
                includeEntity: (entity, _) => ShrineService.IsClickableShrineCandidate(entity),
                resolveMechanicId: (_, _) => MechanicIds.Shrines).Target;
        }

        private (Entity? Target, string? MechanicId, CachedLabelTarget? CachedItem) ResolveNearestOffscreenLabelBackedTarget(TraversalProbe probe)
        {
            IReadOnlyList<LabelOnGround>? labels = GetTraversalLabels(out Dictionary<long, int>? visibleIndices);
            if (labels == null || labels.Count == 0)
            {
                _dependencies.DebugLog?.Invoke("[TraversalResolver] ResolveNearestOffscreenLabelBackedTarget: no cached labels");
                return (null, null, null);
            }

            _dependencies.DebugLog?.Invoke($"[TraversalResolver] ResolveNearestOffscreenLabelBackedTarget: scanning {labels.Count} cached labels");

            RectangleF windowArea;
            try
            {
                windowArea = GameWindowRectResolver.Resolve(_dependencies.GameController);
            }
            catch
            {
                windowArea = default;
            }
            _dependencies.MechanicPriorityContextProvider.Refresh();
            MechanicPriorityContext mechanicPriorityContext = _dependencies.MechanicPriorityContextProvider.CreateContext();

            int rejectedNoEntity = 0;
            int rejectedDistance = 0;
            int rejectedSuppressed = 0;
            int rejectedNoMechanic = 0;
            int rejectedShouldContinue = 0;
            int rejectedFullyOverlapped = 0;
            bool? delveEncounterActive = MechanicClassifier.GetDelveStrongboxEncounterActive(_dependencies.GameController, labels);
            bool? delveEncounterComplete = null;
            Func<LabelOnGround, Entity, string?> resolveMechanic = _dependencies.LabelInteractionPort.CreateMechanicScan();
            Entity? best = null;
            CachedLabelTarget? bestCached = null;
            LabelOnGround? bestLabel = null;
            string? bestMechanicId = null;
            MechanicRank bestRank = default;
            bool hasBestRank = false;

            long handoffLabelAddress = RecentGroundItemApproach?.LabelAddress ?? 0;
            for (int i = 0; i < labels.Count; i++)
            {
                LabelOnGround? label = labels[i];
                DynamicAccess.TryGetLabelItemOnGround(label, out Entity? entity);
                if (label == null)
                {
                    rejectedNoEntity++;
                    continue;
                }
                if (entity != null && visibleIndices?.ContainsKey(label.Address) == true
                    && DynamicAccess.TryReadBool(entity, DynamicAccessProfiles.IsValid, out bool entityValid)
                    && (!entityValid || (label.Address == handoffLabelAddress && !HasLiveGroundItemMetadata(entity))))
                    entity = null;
                if (entity == null)
                {
                    if (visibleIndices == null || !visibleIndices.TryGetValue(label.Address, out int index)
                        || !_dependencies.LabelInteractionPort.TryGetCachedTraversalLabel(label, out GroundLabelSnapshotCache.Snapshot snapshot)
                        || (probe.RequiredMechanicId != null && probe.RequiredMechanicId != snapshot.MechanicId)
                        || (probe.IsFallback && MechanicIds.GetFallbackTier(snapshot.MechanicId) >= probe.FallbackTier)
                        || (probe.Excluded?.Contains(label.Address) == true)
                        || _dependencies.PathfindingLabelSuppression.ShouldSuppressPathfindingLabel(label)
                        || (!probe.IsFallback && _dependencies.IsLabelFullyOverlapped?.Invoke(label, labels) == true)
                        || !TryGetCachedLabelDistance(snapshot, out float cachedDistance))
                    {
                        rejectedNoEntity++;
                        continue;
                    }
                    var candidate = new CachedLabelTarget(label, snapshot, index, EntityEventHub.Instance.AreaRevision);
                    if (!IsCachedLabelTargetEligible(candidate, requireCurrentList: false))
                        continue;
                    MechanicRank cachedRank = CandidateRankingEngine.BuildRank(cachedDistance, snapshot.MechanicId, mechanicPriorityContext);
                    int cachedTier = MechanicIds.GetFallbackTier(snapshot.MechanicId);
                    int priorTier = MechanicIds.GetFallbackTier(bestMechanicId);
                    if (!hasBestRank || (cachedTier != priorTier ? cachedTier < priorTier : OffscreenTargetRanker.ShouldPromoteCandidate(cachedRank, bestRank, true)))
                    {
                        best = null;
                        bestCached = candidate;
                        bestLabel = label;
                        bestMechanicId = snapshot.MechanicId;
                        bestRank = cachedRank;
                        hasBestRank = true;
                    }
                    continue;
                }
                if (probe.Excludes(entity))
                    continue;
                if (!TryGetOffscreenCandidateDistance(entity, out float distance)
                    && !(IsVisibleGroundItemTraversalTarget(label, entity)
                        && DynamicAccess.TryReadFloat(entity, DynamicAccessProfiles.DistancePlayer, out distance)))
                {
                    rejectedDistance++;
                    continue;
                }
                if (DynamicAccess.TryReadString(entity, DynamicAccessProfiles.Path, out string labelPath)
                    && !OffscreenPathingMath.IsEligibleDelveTraversalTarget(entity, labelPath))
                    continue;
                if (distance > OffscreenPathingMath.OffscreenPathfindingTargetSearchDistance)
                {
                    rejectedDistance++;
                    continue;
                }
                if (_dependencies.PathfindingLabelSuppression.ShouldSuppressPathfindingLabel(label))
                {
                    rejectedSuppressed++;
                    continue;
                }

                if (!probe.IsFallback && _dependencies.IsLabelFullyOverlapped?.Invoke(label, labels) == true)
                {
                    rejectedFullyOverlapped++;
                    continue;
                }

                string? mechanicId = resolveMechanic(label, entity);
                if (string.IsNullOrWhiteSpace(mechanicId))
                {
                    rejectedNoMechanic++;
                    continue;
                }
                if (probe.RequiredMechanicId != null && mechanicId != probe.RequiredMechanicId)
                    continue;
                if (!_dependencies.LabelInteraction.CanSelectLabel(label, mechanicId))
                    continue;
                if ((MechanicClassifier.IsLockedDelveChest(entity, delveEncounterActive.HasValue)
                        && !(delveEncounterComplete ??= MechanicClassifier.HasVisibleDelveCompletionLabel(labels)))
                    || (probe.IsFallback && MechanicIds.GetFallbackTier(mechanicId) >= probe.FallbackTier)
                    || ((probe.IsFallback || delveEncounterActive.HasValue) && MechanicClassifier.IsLockedStrongbox(entity, delveEncounterActive)))
                    continue;

                if (!ShouldContinuePathfindingToLabel(label, entity, labels, windowArea, mechanicId))
                {
                    rejectedShouldContinue++;
                    continue;
                }

                MechanicRank rank = CandidateRankingEngine.BuildRank(distance, mechanicId, mechanicPriorityContext);
                if (OffscreenTargetRanker.TryPromoteRankedCandidate(
                    ref best,
                    ref bestMechanicId,
                    ref bestRank,
                    ref hasBestRank,
                    entity,
                    mechanicId,
                    rank,
                    allowInvalidItem: mechanicId == MechanicIds.Items && IsVisibleGroundItemTraversalTarget(label, entity)))
                {
                    bestLabel = label;
                    bestCached = null;
                }
            }

            // Ranking shares a settings snapshot, while the selected label still uses current settings.
            if (bestCached is { } cachedBest && !IsCachedLabelTargetEligible(cachedBest, requireCurrentList: false))
                return (null, null, null);
            if (bestCached == null && bestLabel != null && _dependencies.LabelInteractionPort.GetMechanicIdForLabel(bestLabel) != bestMechanicId)
                return (null, null, null);
            if (best != null && bestLabel != null && bestMechanicId != null)
                _dependencies.LabelInteractionPort.ObserveTraversalLabel(bestLabel, best, bestMechanicId);

            _dependencies.DebugLog?.Invoke(string.Format("[TraversalResolver] Label scan done: total={0} noEntity={1} dist={2} supp={3} noMech={4} skipCont={5} overlapped={6} best={7}",
                    labels.Count, rejectedNoEntity, rejectedDistance, rejectedSuppressed,
                    rejectedNoMechanic, rejectedShouldContinue, rejectedFullyOverlapped,
                    DescribePath(best)));

            return (best, bestMechanicId, bestCached);
        }

        private (Entity? Target, string? MechanicId) ResolveNearestOffscreenEntityTarget(
            TraversalProbe probe,
            Func<Entity, string, bool> includeEntity,
            Func<Entity, string, string?> resolveMechanicId)
        {
            Entity? best = null;
            float bestDistance = float.MaxValue;
            string? bestMechanicId = null;

            void Consider(Entity entity)
            {
                if (probe.Excludes(entity))
                    return;
                if (!TryPrepareOffscreenEntityTargetCandidate(entity, out string path))
                    return;

                if (MechanicClassifier.IsLockedDelveChest(entity)
                    && !MechanicClassifier.HasVisibleDelveCompletionLabel(_dependencies.VisibleLabelSnapshots.GetCachedLabels()))
                    return;

                if (probe.IsFallback && MechanicIds.IsDelveOffscreenWalkTargetPath(path)
                    && !MechanicIds.IsTangledFossilInitiatorPath(path)
                    && (!MechanicIds.IsDelveRewardChestPath(path)
                        || ResolveDelveChestMechanic(entity, path) == null
                        || !DynamicAccess.TryReadBool(entity, DynamicAccessProfiles.IsTargetable, out bool targetable) || !targetable
                        || (MechanicClassifier.IsLockedDelveChest(entity)
                            && !MechanicClassifier.HasVisibleDelveCompletionLabel(_dependencies.VisibleLabelSnapshots.GetCachedLabels()))))
                    return;

                if (!includeEntity(entity, path))
                    return;

                string? mechanicId = resolveMechanicId(entity, path);
                if (string.IsNullOrWhiteSpace(mechanicId))
                    return;

                if (!DynamicAccess.TryReadFloat(entity, DynamicAccessProfiles.DistancePlayer, out float distance))
                    return;

                if (distance >= bestDistance)
                    return;

                bestDistance = distance;
                best = entity;
                bestMechanicId = mechanicId;
            }

            EnsureStructureSubscription();
            List<Entity> structures = EntityEventHub.Instance.OffscreenStructures.Snapshot();
            if (structures.Count > 0)
            {
                // Event-maintained retained set: only the fixed offscreen structures, not every entity in the area. Far-away structures survive stream-out (the retained cache), so offscreen targets are found without the full valid-entity walk.
                for (int i = 0; i < structures.Count; i++)
                    Consider(structures[i]);
            }
            else
            {
                // Discovery fallback (only when nothing is retained yet): a stale/unseeded retained cache or structures that appeared after the last reseed.
                EntityQueryService.VisitValidEntities(_dependencies.GameController, entity =>
                {
                    Consider(entity);
                    return false;
                });
            }

            return (best, bestMechanicId);
        }

        private bool TryPrepareOffscreenEntityTargetCandidate(Entity? entity, out string path)
        {
            path = string.Empty;

            if (entity == null || !TryGetOffscreenCandidateDistance(entity, out float distance))
                return false;

            path = DynamicAccess.TryReadString(entity, DynamicAccessProfiles.Path, out string resolvedPath)
                ? resolvedPath
                : string.Empty;
            if (OffscreenPathingMath.IsEntityHiddenByMinimapIcon(entity)
                || distance > OffscreenPathingMath.OffscreenPathfindingTargetSearchDistance)
                return false;

            if (!OffscreenPathingMath.IsEligibleDelveTraversalTarget(entity, path))
                return false;

            if (!TryProjectEntityScreenPosition(entity, out Vector2 screen))
                return false;

            if (ClickSafetyPolicy.IsWithinSearchRadius(_dependencies.Settings, entity)
                && _dependencies.IsClickableInEitherSpace(screen, path)
                && !CanApproachUnlabelledDelveTarget(entity, path, _dependencies.VisibleLabelSnapshots.GetCachedLabels()))
                return false;

            return true;
        }

        internal static bool CanApproachUnlabelledDelveTarget(Entity entity, string path, IReadOnlyList<LabelOnGround>? labels)
        {
            bool rewardChest = MechanicIds.IsDelveRewardChestPath(path);
            if ((!rewardChest && !MechanicIds.IsTangledFossilInitiatorPath(path))
                || labels == null
                || !DynamicAccess.TryReadEntityAddress(entity, out long address) || address == 0
                || !OffscreenPathingMath.IsEligibleDelveTraversalTarget(entity, path))
                return false;

            for (int i = 0; i < labels.Count; i++)
            {
                if (!DynamicAccess.TryGetLabelItemOnGround(labels[i], out Entity? item)
                    || !DynamicAccess.TryReadEntityAddress(item, out long itemAddress) || itemAddress == 0)
                    return false;
                if (itemAddress == address)
                    return false;
            }

            return true;
        }

        private bool ShouldContinuePathfindingToLabel(
            LabelOnGround label,
            Entity entity,
            IReadOnlyList<LabelOnGround>? allLabels,
            RectangleF windowArea,
            string mechanicId)
        {
            if (DynamicAccess.TryReadBool(entity, DynamicAccessProfiles.IsValid, out bool valid) && !valid
                && IsVisibleGroundItemTraversalTarget(label, entity))
                return true;

            if (!ClickSafetyPolicy.IsWithinSearchRadius(_dependencies.Settings, entity))
                return true;

            if (mechanicId is MechanicIds.AltarsEaterOfWorlds or MechanicIds.AltarsSearingExarch
                && _dependencies.ShouldApproachAltar?.Invoke(entity) == true)
                return true;

            if (!LabelGeometry.TryGetLabelRect(label, out RectangleF rect))
                return true;

            string path = DynamicAccess.TryReadString(entity, DynamicAccessProfiles.Path, out string resolvedPath)
                ? resolvedPath
                : string.Empty;

            // Blight menus need the full label on screen; other labels just need a clickable part.
            bool blightRequiresFullLabel = path.Contains(Constants.BlightPump, StringComparison.OrdinalIgnoreCase)
                || path.Contains(Constants.BlightFoundation, StringComparison.OrdinalIgnoreCase);

            bool labelInWindow = blightRequiresFullLabel && rect.Left >= 0 && rect.Top >= 0
                && rect.Right <= windowArea.Width && rect.Bottom <= windowArea.Height;
            bool labelClickable = labelInWindow && (_dependencies.IsBlightLabelRegionClickable?.Invoke(rect)
                ?? _dependencies.IsClickableInEitherSpace(rect.Center, path));

            Vector2 windowTopLeft = new(windowArea.X, windowArea.Y);
            (bool clickResolvable, _) = _dependencies.LabelInteraction.TryResolveLabelClickPositionResult(label, null, windowTopLeft, allLabels, path);
            return OffscreenPathingMath.ShouldContinuePathfindingForLabel(
                blightRequiresFullLabel, labelInWindow, labelClickable, clickResolvable);
        }

        private static string DescribePath(Entity? entity)
            => entity == null ? "null" : DynamicAccess.TryReadString(entity, DynamicAccessProfiles.Path, out string path) ? path : "?";

        private IReadOnlyList<LabelOnGround>? GetTraversalLabels()
            => GetTraversalLabels(out _);

        private IReadOnlyList<LabelOnGround>? GetTraversalLabels(out Dictionary<long, int>? visibleIndices)
        {
            visibleIndices = null;
            IReadOnlyList<LabelOnGround>? cached = _dependencies.VisibleLabelSnapshots.GetCachedLabels();
            if (!_dependencies.Settings.WalkTowardOffscreenLabels.Value || cached == null)
                return cached;
            bool hasCachedLabels = _dependencies.LabelInteractionPort.HasCachedGroundLabels;
            long handoffLabelAddress = RecentGroundItemApproach?.LabelAddress ?? 0;
            if (!HostGame.IsPoE2 && !hasCachedLabels && handoffLabelAddress == 0)
                return cached;
            try
            {
                IList<LabelOnGround>? visible = _dependencies.VisibleLabelSnapshots.GetVisibleLabels();
                if (visible == null)
                    return cached;
                List<LabelOnGround> result = new(cached);
                int count = visible.Count;
                int primaryCount = HostGame.IsPoE2 ? SystemMath.Min(count, 1000) : 0;
                int remaining = count - primaryCount;
                long now = Environment.TickCount64;
                int extraCount = hasCachedLabels && remaining > 0 && now >= _nextExtraVisibleLabelScanMs ? SystemMath.Min(remaining, 32) : 0;
                if (remaining > 0)
                    _extraVisibleLabelCursor %= remaining;
                int handoffIndex = -1;
                if (handoffLabelAddress != 0 && !HostGame.IsPoE2)
                {
                    // Probe addresses independently of the rotating scan's metadata-read interval.
                    int handoffProbeCount = SystemMath.Min(count, 32);
                    for (int index = 0; index < handoffProbeCount; index++)
                    {
                        LabelOnGround label = visible[index];
                        if (label.Address != handoffLabelAddress)
                            continue;
                        AddHandoffLabel(result, label, index, ref visibleIndices);
                        handoffIndex = index;
                        break;
                    }
                }
                for (int offset = 0; offset < primaryCount + extraCount; offset++)
                {
                    int i = offset < primaryCount ? offset : primaryCount + ((_extraVisibleLabelCursor + offset - primaryCount) % remaining);
                    if (i == handoffIndex)
                        continue;
                    LabelOnGround label = visible[i];
                    if (handoffLabelAddress != 0 && label.Address == handoffLabelAddress)
                    {
                        AddHandoffLabel(result, label, i, ref visibleIndices);
                        continue;
                    }
                    if (!DynamicAccess.TryGetDynamicValue(label, DynamicAccessProfiles.ItemOnGround, out object? rawItem))
                        continue;
                    if (rawItem is Entity item
                        && DynamicAccess.TryReadBool(item, DynamicAccessProfiles.IsValid, out bool valid) && !valid)
                    {
                        if (_dependencies.LabelInteractionPort.TryGetCachedTraversalLabel(label, out _))
                        {
                            (visibleIndices ??= [])[label.Address] = i;
                            result.Add(label);
                        }
                        else if (IsVisibleGroundItemTraversalTarget(label, item))
                            result.Add(label);
                    }
                    else if (rawItem == null && _dependencies.LabelInteractionPort.TryGetCachedTraversalLabel(label, out _))
                    {
                        (visibleIndices ??= [])[label.Address] = i;
                        result.Add(label);
                    }
                }
                if (extraCount > 0)
                {
                    _extraVisibleLabelCursor = (_extraVisibleLabelCursor + extraCount) % remaining;
                    _nextExtraVisibleLabelScanMs = now + 50;
                }
                return result;
            }
            catch { return cached; }
        }

        private void AddHandoffLabel(List<LabelOnGround> labels, LabelOnGround current, int index, ref Dictionary<long, int>? visibleIndices)
        {
            // The raw snapshot can already contain the renewed label while the sorted snapshot still has its old wrapper.
            long address = current.Address;
            int existing = labels.FindIndex(candidate => candidate.Address == address);
            if (existing >= 0)
                labels[existing] = current;
            else
                labels.Add(current);
            if (_dependencies.LabelInteractionPort.TryGetCachedGroundItem(current, out _))
                (visibleIndices ??= [])[address] = index;
        }

        private CachedLabelTarget? ResolveNearestRetainedLabelTarget(TraversalProbe probe)
        {
            if (!_dependencies.LabelInteractionPort.HasCachedGroundLabels
                || !DynamicAccess.TryGetDynamicValue(_dependencies.GameController.Player, DynamicAccessProfiles.GridPosNum, out object? rawPlayer)
                || rawPlayer is not NumericsVector2 player)
            {
                ResetRetainedSweep();
                return null;
            }

            Dictionary<uint, Entity>? invalid;
            try { invalid = _dependencies.GameController.EntityListWrapper?.NotValidDict; }
            catch { ResetRetainedSweep(); return null; }
            if (invalid == null || invalid.Count == 0)
            {
                ResetRetainedSweep();
                return null;
            }

            var settings = _dependencies.Settings;
            (IReadOnlyList<string> whitelist, IReadOnlyList<string> blacklist) = settings.GetItemTypeMetadataIdentifiers();
            int revision = EntityEventHub.Instance.AreaRevision;
            _dependencies.MechanicPriorityContextProvider.Refresh();
            var priority = _dependencies.MechanicPriorityContextProvider.CreateContext();
            var key = new RetainedSweepKey(revision, _dependencies.LabelInteractionPort.GroundLabelCacheRevision,
                EntityEventHub.Instance.GroundItemRevision, player, whitelist, blacklist, settings.ClickItems.Value,
                _dependencies.LabelInteractionPort.IsCachedGroundItemInventoryFull, probe.IsFallback,
                probe.FallbackTier, probe.RequiredMechanicId, priority, _dependencies.LabelInteractionPort.PricingEligibilityVersion);
            if (_retainedSweepItems != null && (_retainedSweepKey != key
                || !RetainedSweepExclusionsMatch(_retainedSweepExcluded, probe.Excluded)))
                ResetRetainedSweep();

            try
            {
                if (_retainedSweepItems == null)
                {
                    int snapshotCount = _dependencies.LabelInteractionPort.CachedGroundLabelCount;
                    if (snapshotCount == 0)
                        return null;
                    _retainedSweepItems = ArrayPool<GroundLabelSnapshotCache.Snapshot>.Shared.Rent(snapshotCount);
                    _retainedSweepRanks = ArrayPool<RetainedTargetRank>.Shared.Rent(snapshotCount);
                    int count = _dependencies.LabelInteractionPort.CopyCachedGroundLabels(
                        _retainedSweepItems.AsSpan(0, snapshotCount), out long copiedRevision);
                    if (copiedRevision != key.CacheRevision)
                    {
                        ResetRetainedSweep();
                        return null;
                    }
                    int candidates = PrepareRetainedSweepCandidates(_retainedSweepItems, _retainedSweepRanks,
                        count, invalid, player, priority, probe.RequiredMechanicId, probe.IsFallback ? probe.FallbackTier : int.MaxValue);
                    if (key.GroundItemRevision != EntityEventHub.Instance.GroundItemRevision
                        || key.CacheRevision != _dependencies.LabelInteractionPort.GroundLabelCacheRevision)
                    {
                        ResetRetainedSweep();
                        return null;
                    }
                    _retainedSweepCount = candidates;
                    _retainedSweepIndex = 0;
                    _retainedSweepKey = key;
                    _retainedSweepExcluded = probe.Excluded == null ? null : new HashSet<long>(probe.Excluded);
                }
                int checkedCandidates = 0;
                while (TryTakeRetainedSweepCandidate(_retainedSweepItems, _retainedSweepCount,
                    ref _retainedSweepIndex, probe.Excluded, ref checkedCandidates, out var item))
                {
                    var target = new CachedLabelTarget(null, item, -1, revision);
                    bool eligible;
                    try { eligible = IsRetainedLabelTargetEligible(item); }
                    catch { eligible = false; }
                    if (eligible
                        && revision == EntityEventHub.Instance.AreaRevision
                        && key.GroundItemRevision == EntityEventHub.Instance.GroundItemRevision
                        && key.CacheRevision == _dependencies.LabelInteractionPort.GroundLabelCacheRevision)
                    {
                        ResetRetainedSweep();
                        return target;
                    }
                }
                if (_retainedSweepIndex >= _retainedSweepCount)
                    ResetRetainedSweep();
                return null;
            }
            catch
            {
                ResetRetainedSweep();
                return null;
            }
        }

        internal static int PrepareRetainedSweepCandidates(GroundLabelSnapshotCache.Snapshot[] items, RetainedTargetRank[] ranks,
            int count, Dictionary<uint, Entity> invalid, NumericsVector2 player, in MechanicPriorityContext priority,
            string? requiredMechanicId = null, int fallbackTier = int.MaxValue)
        {
            int candidates = 0;
            for (int i = 0; i < count; i++)
            {
                var item = items[i];
                int tier = MechanicIds.GetFallbackTier(item.MechanicId);
                if (item.ItemId <= 0 || item.ItemId > uint.MaxValue || !invalid.ContainsKey((uint)item.ItemId)
                    || tier >= fallbackTier || (requiredMechanicId != null && item.MechanicId != requiredMechanicId))
                    continue;
                float distance = NumericsVector2.Distance(player, item.Grid);
                if (!float.IsFinite(distance) || distance <= 0
                    || distance > OffscreenPathingMath.OffscreenPathfindingTargetSearchDistance)
                    continue;
                items[candidates] = item;
                ranks[candidates++] = new RetainedTargetRank(tier, CandidateRankingEngine.BuildRank(distance, item.MechanicId, priority), distance);
            }
            Array.Sort(ranks, items, 0, candidates);
            return candidates;
        }

        internal static bool TryTakeRetainedSweepCandidate(GroundLabelSnapshotCache.Snapshot[] items, int count,
            ref int index, IReadOnlySet<long>? excluded, ref int checkedCandidates,
            out GroundLabelSnapshotCache.Snapshot item)
        {
            while (index < count && checkedCandidates < 64)
            {
                item = items[index++];
                if (excluded?.Contains(item.LabelAddress) == true)
                    continue;
                checkedCandidates++;
                return true;
            }
            item = default;
            return false;
        }

        private void ResetRetainedSweep()
        {
            if (_retainedSweepItems != null)
                ArrayPool<GroundLabelSnapshotCache.Snapshot>.Shared.Return(_retainedSweepItems, clearArray: true);
            if (_retainedSweepRanks != null)
                ArrayPool<RetainedTargetRank>.Shared.Return(_retainedSweepRanks);
            _retainedSweepItems = null;
            _retainedSweepRanks = null;
            _retainedSweepCount = 0;
            _retainedSweepIndex = 0;
            _retainedSweepExcluded = null;
        }

        internal static bool RetainedSweepExclusionsMatch(IReadOnlySet<long>? saved, IReadOnlySet<long>? current)
            => saved == null ? current == null : current != null && saved.SetEquals(current);

        private bool IsRetainedLabelTargetEligible(GroundLabelSnapshotCache.Snapshot item)
        {
            if (!EntityQueryService.TryGetInvalidEntityById(_dependencies.GameController, item.ItemId, out Entity? entity)
                || entity == null || !MatchesCachedLabelEntity(item, entity)
                || !DynamicAccess.TryReadBool(entity, DynamicAccessProfiles.IsValid, out bool valid) || valid
                || !_dependencies.LabelInteractionPort.IsCachedGroundLabelAllowed(item)
                || (HostGame.IsPoE2 && item.LabelMechanicId == null
                    && _dependencies.VisibleLabelSnapshots.HasHiddenLabel(item.ItemId, EntityEventHub.Instance.AreaRevision)))
                return false;
            return item.LabelMechanicId == null || (!UltimatumLabelMath.IsUltimatumPath(item.EntityPath)
                && IsCachedMechanicStateEligible(item, entity));
        }

        private static bool MatchesCachedLabelEntity(GroundLabelSnapshotCache.Snapshot item, Entity entity)
            => entity.Id == item.ItemId
                && DynamicAccess.TryReadBool(entity, DynamicAccessProfiles.IsHidden, out bool hidden) && !hidden
                && DynamicAccess.TryReadString(entity, DynamicAccessProfiles.Path, out string path) && path == item.EntityPath
                && DynamicAccess.TryGetDynamicValue(entity, DynamicAccessProfiles.GridPosNum, out object? rawGrid)
                && rawGrid is NumericsVector2 grid && grid == item.Grid;

        private bool IsCachedMechanicStateEligible(GroundLabelSnapshotCache.Snapshot item, Entity entity)
        {
            if (item.LabelMechanicId == null)
                return true;
            if (_dependencies.PathfindingLabelSuppression.ShouldSuppressCachedLever(item.EntityPath, item.EntityAddress, item.LabelElementAddress)
                || OffscreenPathingMath.IsEntityHiddenByMinimapIcon(entity)
                || !OffscreenPathingMath.IsEligibleDelveTraversalTarget(entity, item.EntityPath)
                || (item.MechanicId == MechanicIds.Fates && !IsTargetableFateCard(entity, item.EntityPath))
                || (DynamicAccess.TryGetComponent(entity, out Targetable? targetable) && targetable != null
                    && DynamicAccess.TryReadBool(targetable, static value => value.isTargetable, out bool canTarget) && !canTarget))
                return false;
            return CanApproachCachedMechanicChest(item, entity);
        }

        internal static bool CanApproachCachedMechanicChest(GroundLabelSnapshotCache.Snapshot item, Entity entity)
        {
            bool requiresChestState = item.WasChest || item.EntityPath.StartsWith("Metadata/Chests/", StringComparison.OrdinalIgnoreCase);
            if (!DynamicAccess.TryGetComponent<Chest>(entity, out object? chest) || chest == null)
                return !requiresChestState;

            bool openedReadable = DynamicAccess.TryReadBool(chest, DynamicAccessProfiles.IsOpened, out bool opened);
            return (openedReadable ? !opened : !requiresChestState)
                && !(DynamicAccess.TryReadBool(chest, DynamicAccessProfiles.IsLocked, out bool locked) && locked);
        }

        internal bool IsCachedLabelTargetEligible(CachedLabelTarget target, bool requireCurrentList = true)
        {
            if (!_dependencies.Settings.WalkTowardOffscreenLabels.Value || AreaClassification.IsAzuriteMine(_dependencies.GameController)
                || target.AreaRevision != EntityEventHub.Instance.AreaRevision)
                return false;
            try
            {
                if (target.Label == null)
                    return IsRetainedLabelTargetEligible(target.Item)
                        && target.AreaRevision == EntityEventHub.Instance.AreaRevision;
                IList<LabelOnGround>? visible = requireCurrentList
                    ? _dependencies.GameController.Game.IngameState.IngameUi.ItemsOnGroundLabelsVisible
                    : _dependencies.VisibleLabelSnapshots.GetVisibleLabels();
                if (visible == null)
                    return false;
                int count = visible.Count;
                if (target.VisibleIndex < 0 || target.VisibleIndex >= count)
                    return false;
                LabelOnGround current = visible[target.VisibleIndex];
                if (target.Item.LabelMechanicId != null)
                    return IsVisibleCachedMechanicEligible(current, target.Item)
                        && visible.Count == count && target.AreaRevision == EntityEventHub.Instance.AreaRevision;
                return current.Address == target.Item.LabelAddress
                    && DynamicAccess.TryReadBool(current, DynamicAccessProfiles.IsVisible, out bool isVisible) && isVisible
                    && ClickableLabelPolicy.IsLabelElementValid(current)
                    && DynamicAccess.TryGetDynamicValue(current, DynamicAccessProfiles.ItemOnGround, out object? rawItem)
                    && (rawItem == null || (rawItem is Entity liveItem && liveItem.Id == target.Item.ItemId
                        && DynamicAccess.TryReadBool(liveItem, DynamicAccessProfiles.IsValid, out bool valid)
                        && DynamicAccess.TryReadBool(liveItem, DynamicAccessProfiles.IsHidden, out bool hidden) && !hidden
                        && (!valid || CanUseCachedPositionDuringHandoff(target, liveItem))))
                    && _dependencies.LabelInteractionPort.TryGetCachedGroundItem(current, out GroundLabelSnapshotCache.Snapshot currentItem)
                    && currentItem == target.Item
                    && (rawItem == null || _dependencies.LabelInteraction.CanSelectLabel(current, MechanicIds.Items))
                    && !_dependencies.PathfindingLabelSuppression.ShouldSuppressPathfindingLabel(current)
                    && visible.Count == count && target.AreaRevision == EntityEventHub.Instance.AreaRevision;
            }
            catch { return false; }
        }

        private bool IsVisibleCachedMechanicEligible(LabelOnGround label, GroundLabelSnapshotCache.Snapshot item)
        {
            if (label.Address != item.LabelAddress || !label.IsVisible || !ClickableLabelPolicy.IsLabelElementValid(label)
                || !_dependencies.LabelInteractionPort.TryGetCachedTraversalLabel(label, out var current)
                || (current with { ObservedAtMs = 0 }) != (item with { ObservedAtMs = 0 })
                || _dependencies.PathfindingLabelSuppression.ShouldSuppressPathfindingLabel(label, item.EntityPath)
                || !DynamicAccess.TryGetDynamicValue(label, DynamicAccessProfiles.ItemOnGround, out object? rawEntity))
                return false;
            if (rawEntity == null)
            {
                if (!EntityQueryService.TryGetInvalidEntityById(_dependencies.GameController, item.ItemId, out Entity? retained))
                    return false;
                rawEntity = retained;
            }
            return rawEntity is Entity entity && MatchesCachedLabelEntity(item, entity)
                && DynamicAccess.TryReadBool(entity, DynamicAccessProfiles.IsValid, out bool valid) && !valid
                && IsCachedMechanicStateEligible(item, entity);
        }

        private bool CanUseCachedPositionDuringHandoff(CachedLabelTarget target, Entity liveItem)
            => RecentGroundItemApproach is { } recent && recent.ItemId == target.Item.ItemId
                && DynamicAccess.TryReadString(liveItem, DynamicAccessProfiles.Path, out string path) && path == target.Item.EntityPath
                && DynamicAccess.TryGetDynamicValue(liveItem, DynamicAccessProfiles.GridPosNum, out object? rawGrid)
                && rawGrid is NumericsVector2 grid && grid == target.Item.Grid
                && !HasLiveGroundItemMetadata(liveItem);

        private static bool HasLiveGroundItemMetadata(Entity entity)
            => !string.IsNullOrWhiteSpace(EntityHelpers.ResolveWorldItemMetadataPath(entity));

        private bool TryGetCachedLabelDistance(GroundLabelSnapshotCache.Snapshot item, out float distance)
        {
            distance = 0;
            if (!DynamicAccess.TryGetDynamicValue(_dependencies.GameController.Player, DynamicAccessProfiles.GridPosNum, out object? rawPlayer)
                || rawPlayer is not NumericsVector2 player)
                return false;
            distance = NumericsVector2.Distance(player, item.Grid);
            return float.IsFinite(distance) && distance > 0 && distance <= OffscreenPathingMath.OffscreenPathfindingTargetSearchDistance;
        }

        private bool IsVisibleGroundItemTraversalTarget(LabelOnGround label, Entity entity)
        {
            if (!_dependencies.Settings.WalkTowardOffscreenLabels.Value
                || !DynamicAccess.TryReadBool(label, DynamicAccessProfiles.IsVisible, out bool visible) || !visible
                || !ClickableLabelPolicy.IsLabelElementValid(label)
                || !DynamicAccess.TryReadBool(entity, DynamicAccessProfiles.IsHidden, out bool hidden) || hidden
                || !DynamicAccess.TryGetDynamicValue(entity, DynamicAccessProfiles.Type, out object? type) || type is not EntityType.WorldItem
                || !DynamicAccess.TryReadFloat(entity, DynamicAccessProfiles.DistancePlayer, out float distance)
                || !float.IsFinite(distance) || distance <= 0)
                return false;
            try
            {
                return entity.Id > 0;
            }
            catch { return false; }
        }

        internal bool IsTraversalEntityValid(Entity entity)
        {
            if (!DynamicAccess.TryReadBool(entity, DynamicAccessProfiles.IsValid, out bool valid))
                return false;
            if (valid) return true;
            IReadOnlyList<LabelOnGround>? labels = GetTraversalLabels();
            if (labels == null || !DynamicAccess.TryReadEntityAddress(entity, out long address) || address == 0)
                return false;
            foreach (LabelOnGround label in labels)
            {
                if (DynamicAccess.TryGetLabelItemOnGround(label, out Entity? item)
                    && item != null && DynamicAccess.TryReadEntityAddress(item, out long itemAddress) && itemAddress == address
                    && IsVisibleGroundItemTraversalTarget(label, item)
                    && _dependencies.LabelInteractionPort.GetMechanicIdForLabel(label) == MechanicIds.Items
                    && _dependencies.LabelInteraction.CanSelectLabel(label, MechanicIds.Items)
                    && ShouldContinuePathfindingToLabel(label, item, labels, GameWindowRectResolver.Resolve(_dependencies.GameController), MechanicIds.Items))
                    return true;
            }
            return false;
        }

        private static bool TryGetOffscreenCandidateDistance(Entity entity, out float distance)
        {
            distance = 0;
            return DynamicAccess.TryReadBool(entity, DynamicAccessProfiles.IsValid, out bool isValid) && isValid
                && DynamicAccess.TryReadBool(entity, DynamicAccessProfiles.IsHidden, out bool isHidden) && !isHidden
                && DynamicAccess.TryReadFloat(entity, DynamicAccessProfiles.DistancePlayer, out distance);
        }

        private bool TryProjectEntityScreenPosition(Entity entity, out Vector2 screenPosition)
            => EntityScreenProjection.TryProjectEntityScreen(_dependencies.GameController, entity, out screenPosition);
    }
}
