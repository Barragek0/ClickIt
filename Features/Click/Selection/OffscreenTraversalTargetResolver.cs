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

        // EntityEventHub retains offscreen structures with one subscription and one path read per event. Their live state is re-read during resolution. Cursed Currency is checked ahead of the short cached result so an unrelated sticky walk cannot continue once an Ultimatum target appears.
        private Entity? _cachedWalkTarget;
        private long _cachedWalkTargetAtMs;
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
        {
            var probe = new TraversalProbe(excluded, fallbackTier, requiredMechanicId);
            return requiredMechanicId == MechanicIds.Fates
                ? ResolveNearestOffscreenLabelBackedTarget(probe).Target ?? ResolveNearestOffscreenFateCard(probe)
                : requiredMechanicId == MechanicIds.Items ? ResolveNearestOffscreenLabelBackedTarget(probe).Target
                : ResolveNearestOffscreenWalkTargetCore(probe);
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

        internal Entity? ResolveNearestOffscreenWalkTarget()
        {
            long now = Environment.TickCount64;
            EntityEventHub hub = EntityEventHub.Instance;
            if (!HostGame.IsPoE2 && _dependencies.Settings.ClickUltimatumCursedCurrency.Value)
            {
                hub.EnsureSubscribed(_dependencies.GameController);
                if (hub.UltimatumCursedCurrency.Count > 0
                    && ResolveCursedCurrencyWalkTarget(default(TraversalProbe)) is { } urgentCursedCurrency)
                {
                    _cachedWalkTarget = urgentCursedCurrency;
                    _cachedWalkTargetAtMs = now;
                    return urgentCursedCurrency;
                }
            }

            if (now - _cachedWalkTargetAtMs < OffscreenTargetCacheWindowMs)
            {
                if (_cachedWalkTarget == null)
                    return _cachedWalkTarget;
                if (DynamicAccess.TryReadString(_cachedWalkTarget, DynamicAccessProfiles.Path, out string cachedPath)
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

            Entity? resolved = ResolveNearestOffscreenWalkTargetCore(default);
            _cachedWalkTarget = resolved;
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
                return settings.ClickShrines.Value;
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

        private Entity? ResolveNearestOffscreenWalkTargetCore(TraversalProbe probe)
        {
            Entity? cursedCurrencyTarget = ResolveCursedCurrencyWalkTarget(probe);
            if (cursedCurrencyTarget != null)
            {
                _dependencies.DebugLog?.Invoke("[TraversalResolver] Prioritizing eligible Ultimatum Cursed Currency over other walk targets");
                return cursedCurrencyTarget;
            }

            (Entity? labelBackedTarget, string? labelMechanicId) = ResolveNearestOffscreenLabelBackedTarget(probe);
            (Entity? eldritchAltarTarget, string? eldritchAltarMechanicId) = ResolveNearestOffscreenEldritchAltarTarget(probe);
            Entity? shrineTarget = ResolveNearestOffscreenShrineTarget(probe);
            (Entity? areaTransitionTarget, string? areaTransitionMechanicId) = ResolveNearestOffscreenAreaTransitionTarget(probe);
            (Entity? delveTarget, string? delveMechanicId) = ResolveNearestOffscreenDelveTarget(probe);
            Entity? fateCardTarget = ResolveNearestOffscreenFateCard(probe);

            _dependencies.DebugLog?.Invoke(string.Format("[TraversalResolver] ResolveNearestOffscreenWalkTarget: label={0} altar={1} shrine={2} transition={3}",
                    DescribePath(labelBackedTarget), DescribePath(eldritchAltarTarget),
                    shrineTarget != null ? "yes" : "null", DescribePath(areaTransitionTarget)));

            if (labelBackedTarget == null && eldritchAltarTarget == null && shrineTarget == null && areaTransitionTarget == null && delveTarget == null && fateCardTarget == null)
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

            return best;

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
                    ref best, ref bestMechanicId, ref bestRank, ref hasBest, candidate, mechanicId, rank);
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

        private (Entity? Target, string? MechanicId) ResolveNearestOffscreenLabelBackedTarget(TraversalProbe probe)
        {
            IReadOnlyList<LabelOnGround>? labels = GetTraversalLabels();
            if (labels == null || labels.Count == 0)
            {
                _dependencies.DebugLog?.Invoke("[TraversalResolver] ResolveNearestOffscreenLabelBackedTarget: no cached labels");
                return (null, null);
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
            LabelOnGround? bestLabel = null;
            string? bestMechanicId = null;
            MechanicRank bestRank = default;
            bool hasBestRank = false;

            for (int i = 0; i < labels.Count; i++)
            {
                LabelOnGround? label = labels[i];
                DynamicAccess.TryGetLabelItemOnGround(label, out Entity? entity);
                if (label == null || entity == null)
                {
                    rejectedNoEntity++;
                    continue;
                }
                if (probe.Excludes(entity))
                    continue;
                if (!TryGetOffscreenCandidateDistance(entity, out float distance)
                    && !(IsVisiblePoE2ItemTraversalTarget(label, entity)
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
                    rank))
                    bestLabel = label;
            }

            // Ranking shares a settings snapshot, while the selected label still uses current settings.
            if (bestLabel != null && _dependencies.LabelInteractionPort.GetMechanicIdForLabel(bestLabel) != bestMechanicId)
                return (null, null);

            _dependencies.DebugLog?.Invoke(string.Format("[TraversalResolver] Label scan done: total={0} noEntity={1} dist={2} supp={3} noMech={4} skipCont={5} overlapped={6} best={7}",
                    labels.Count, rejectedNoEntity, rejectedDistance, rejectedSuppressed,
                    rejectedNoMechanic, rejectedShouldContinue, rejectedFullyOverlapped,
                    DescribePath(best)));

            return (best, bestMechanicId);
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
                && IsVisiblePoE2ItemTraversalTarget(label, entity))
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
        {
            IReadOnlyList<LabelOnGround>? cached = _dependencies.VisibleLabelSnapshots.GetCachedLabels();
            if (!HostGame.IsPoE2 || !_dependencies.Settings.WalkTowardOffscreenLabels.Value || cached == null)
                return cached;
            try
            {
                IList<LabelOnGround>? visible = _dependencies.GameController.Game.IngameState.IngameUi.ItemsOnGroundLabelsVisible;
                if (visible == null)
                    return cached;
                List<LabelOnGround> result = new(cached);
                for (int i = 0; i < visible.Count && i < 1000; i++)
                {
                    LabelOnGround label = visible[i];
                    if (DynamicAccess.TryGetLabelItemOnGround(label, out Entity? item) && item != null
                        && DynamicAccess.TryReadBool(item, DynamicAccessProfiles.IsValid, out bool valid) && !valid
                        && IsVisiblePoE2ItemTraversalTarget(label, item))
                        result.Add(label);
                }
                return result;
            }
            catch { return cached; }
        }

        private bool IsVisiblePoE2ItemTraversalTarget(LabelOnGround label, Entity entity)
        {
            if (!HostGame.IsPoE2 || !_dependencies.Settings.WalkTowardOffscreenLabels.Value
                || !DynamicAccess.TryReadBool(label, DynamicAccessProfiles.IsVisible, out bool visible) || !visible
                || !ClickableLabelPolicy.IsLabelElementValid(label)
                || !DynamicAccess.TryReadBool(entity, DynamicAccessProfiles.IsHidden, out bool hidden) || hidden
                || !DynamicAccess.TryGetDynamicValue(entity, DynamicAccessProfiles.Type, out object? type) || type is not EntityType.WorldItem
                || !DynamicAccess.TryReadFloat(entity, DynamicAccessProfiles.DistancePlayer, out float distance)
                || !float.IsFinite(distance) || distance <= 0)
                return false;
            try
            {
                return DynamicAccess.TryGetDynamicValue(label, static value => value.ItemEntityId, out object? id)
                    && id != null && Convert.ToInt64(id) > 0 && Convert.ToInt64(id) == entity.Id;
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
                    && IsVisiblePoE2ItemTraversalTarget(label, item)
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
