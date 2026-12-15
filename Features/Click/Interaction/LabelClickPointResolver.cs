namespace ClickIt.Features.Click.Interaction
{
    internal sealed class LabelClickPointResolver(ClickItSettings settings)
    {
        private readonly ClickItSettings _settings = settings;

        // Same label's metadata (ItemOnGround/Type/Path/RenderName — 4 DLR reads) is resolved for overlap checks and click-position resolution 2-3x per tick; keyed on the label ADDRESS (stable across snapshots even when wrapper instances differ) with a short TTL.
        private readonly Dictionary<long, ResolvedLabelMetadata> _metadataCache = [];
        private long _metadataCacheWindowStartMs;
        private const long MetadataCacheWindowMs = 250;

        // Cache the broad-phase grid, then verify nearby blockers against live UI state.
        private IReadOnlyList<LabelOnGround>? _gridLabelsRef;
        private BlockerGrid? _gridCells;
        private long _gridBuiltAtMs;
        private const long BlockerGridWindowMs = 250;
        private const float BlockerGridCellSize = 64f;
        private const long MaxBlockerGridCells = 1024;

        // The click coroutine and manual-hover coroutine can run on different threads (CoroutineMultiThreading); both caches are mutated from those paths, so guard them with a lock.
        private readonly Lock _cacheLock = new();

        private readonly record struct ResolvedLabelMetadata(EntityType ItemType, string? ItemPath, string? RenderName);
        private readonly record struct OverlapBlockerDebug(LabelBlocker Blocker, RectangleF UsedRect, bool HasLiveRect);

        // Runtime wrapper over the resolved-value overload so production reads real label geometry.
        internal bool IsLabelFullyOverlapped(LabelOnGround label, IReadOnlyList<LabelOnGround>? allLabels)
            => IsLabelFullyOverlapped(label, allLabels, captureDetails: false, out _);

        internal bool IsLabelFullyOverlapped(LabelOnGround label, IReadOnlyList<LabelOnGround>? allLabels, bool captureDetails, out string? details)
        {
            details = null;
            if (!ShouldAvoidOverlaps() || allLabels == null || allLabels.Count <= 1)
                return false;

            if (!TryResolveLabelRect(label, out RectangleF rect))
                return false;

            EntityType itemType = default;
            string? itemPath = null;
            string? renderName = null;
            if (HostGame.IsPoE2)
            {
                ResolveLabelMetadataCached(label, out itemType, out itemPath, out renderName);
                if (itemPath?.Contains(MechanicIds.ExpeditionEncounterPath, StringComparison.OrdinalIgnoreCase) == true
                    && (!TryGetExpeditionActionElement(label, out Element? action) || !LabelGeometry.TryGetElementRect(action, out rect)))
                    return false;
            }

            List<OverlapBlockerDebug>? debugBlockers = captureDetails ? new(4) : null;
            List<RectangleF> potentialBlockers = CollectPotentialBlockingLabelRectsCached(label, rect, allLabels, debugBlockers);
            if (potentialBlockers.Count == 0)
                return false;

            if (!HostGame.IsPoE2)
                ResolveLabelMetadataCached(label, out itemType, out itemPath, out renderName);
            bool overlapped = IsLabelFullyOverlapped(rect, itemType, itemPath, renderName, potentialBlockers);
            if (overlapped && debugBlockers != null)
            {
                StringBuilder message = new();
                message.Append($"target[{DescribeOverlapLabel(label, ReadLabelElement(label), rect)}] blockers={potentialBlockers.Count}");
                foreach (OverlapBlockerDebug entry in debugBlockers)
                {
                    LabelBlocker blocker = entry.Blocker;
                    message.Append($" blocker[{DescribeOverlapLabel(blocker.Label, blocker.Element, entry.UsedRect)}");
                    message.Append($" source={(entry.HasLiveRect ? "live" : "cached")} indexed={blocker.Rect}]");
                }
                details = message.ToString();
            }
            return overlapped;
        }

        private static string DescribeOverlapLabel(LabelOnGround label, Element? element, RectangleF rect)
        {
            DynamicAccess.TryGetLabelItemOnGround(label, out Entity? entity);
            Entity? item = InventoryDynamicAccess.TryGetWorldItemEntity(entity) ?? entity;
            DynamicAccess.TryReadEntityAddress(entity, out long entityAddress);
            DynamicAccess.TryReadString(item, DynamicAccessProfiles.Path, out string path);
            string visible = DynamicAccess.TryReadBool(element, DynamicAccessProfiles.IsVisible, out bool isVisible)
                ? isVisible.ToString() : "unknown";
            return $"label=0x{label.Address:X} frame=0x{element?.Address ?? 0:X} entity=0x{entityAddress:X} path='{path}' visible={visible} rect={rect}";
        }

        internal bool IsLabelFullyOverlapped(
            RectangleF rect,
            EntityType itemType,
            string? itemPath,
            string? renderName,
            IReadOnlyList<RectangleF> potentialBlockers)
        {
            if (potentialBlockers.Count == 0)
                return false;

            Vector2 preferredPoint = ResolvePreferredPoint(rect, itemType, itemPath, renderName);
            if (LabelClickPointSearch.HasUnblockedOverlapProbePoint(rect, preferredPoint, potentialBlockers))
                return false;

            List<RectangleF> blockedAreas = LabelClickPointSearch.BuildIntersectionOverlaps(rect, potentialBlockers);
            return !LabelClickPointSearch.TryResolveVisibleClickPoint(rect, preferredPoint, blockedAreas, out _);
        }

        // Runtime wrapper over the resolved-value overload so production reads real label geometry.
        internal bool TryCalculateClickPosition(
            LabelOnGround label,
            Vector2 windowTopLeft,
            IReadOnlyList<LabelOnGround>? allLabels,
            Func<Vector2, bool>? isClickableArea,
            out Vector2 clickPosition)
        {
            clickPosition = default;

            if (!TryResolveLabelRect(label, out RectangleF rect))
                return false;

            ResolveLabelMetadataCached(label, out EntityType itemType, out string? itemPath, out string? renderName);
            if (HostGame.IsPoE2 && itemPath?.Contains(MechanicIds.ExpeditionEncounterPath, StringComparison.OrdinalIgnoreCase) == true
                && (!TryGetExpeditionActionElement(label, out Element? action) || !LabelGeometry.TryGetElementRect(action, out rect)))
                return false;

            bool avoidOverlapsEnabled = ShouldAvoidOverlaps();
            IReadOnlyList<RectangleF> blockedAreas = ResolveBlockedAreas(label, rect, allLabels, avoidOverlapsEnabled);

            return TryCalculateClickPosition(
                rect,
                itemType,
                itemPath,
                renderName,
                windowTopLeft,
                blockedAreas,
                isClickableArea,
                out clickPosition,
                avoidOverlapsEnabled);
        }

        internal bool TryCalculateClickPosition(
            RectangleF rect,
            EntityType itemType,
            string? itemPath,
            string? renderName,
            Vector2 windowTopLeft,
            IReadOnlyList<RectangleF> blockedAreas,
            Func<Vector2, bool>? isClickableArea,
            out Vector2 clickPosition,
            bool avoidOverlapsEnabled = true)
        {
            clickPosition = default;

            Vector2 preferredPoint = ResolvePreferredPoint(rect, itemType, itemPath, renderName);
            IReadOnlyList<RectangleF> effectiveBlockedAreas = avoidOverlapsEnabled ? blockedAreas : [];
            if (!LabelClickPointSearch.TryResolveVisibleClickablePoint(rect, preferredPoint, effectiveBlockedAreas, isClickableArea, out Vector2 resolvedPoint))
                return false;

            Vector2 jitteredPoint = ApplyJitterWithinRect(resolvedPoint, rect);
            bool jitterStayedVisible = effectiveBlockedAreas.Count == 0
                || !LabelClickPointSearch.IsPointBlocked(jitteredPoint, effectiveBlockedAreas);
            if (!jitterStayedVisible || !LabelClickPointSearch.IsPointClickable(jitteredPoint, isClickableArea))
                jitteredPoint = resolvedPoint;

            clickPosition = jitteredPoint + windowTopLeft;
            return true;
        }

        private Vector2 ApplyJitterWithinRect(Vector2 resolvedPoint, RectangleF rect)
        {
            float jitterRange = 2f;
            float jitterX = (float)((Random.Shared.NextDouble() * (jitterRange * 2)) - jitterRange);
            float jitterY = (float)((Random.Shared.NextDouble() * (jitterRange * 2)) - jitterRange);
            Vector2 jitteredPoint = resolvedPoint + new Vector2(jitterX, jitterY);

            if (!LabelClickPointSearch.IsPointInsideRect(jitteredPoint, rect))
                return resolvedPoint;

            return jitteredPoint;
        }

        private Vector2 ResolvePreferredPoint(RectangleF rect, EntityType itemType, string? itemPath, string? renderName)
            => WorldItemUiHoverPolicy.ResolvePreferredLabelPoint(
                rect,
                itemType,
                _settings.ChestHeightOffset,
                itemPath,
                renderName);

        private bool ShouldAvoidOverlaps()
            => _settings.AvoidOverlappingLabelClickPoints?.Value != false;

        private static bool TryResolveLabelRect(LabelOnGround label, out RectangleF rect)
            => LabelGeometry.TryGetLabelRect(label, out rect);

        internal static bool TryGetExpeditionActionElement(LabelOnGround? label, out Element? element)
        {
            element = null;
            if (!DynamicAccess.TryGetDynamicValue(label, DynamicAccessProfiles.Label, out object? root)
                || !DynamicAccess.TryGetChildAtIndex(root, 2, out object? section)
                || !DynamicAccess.TryGetChildAtIndex(section, 0, out object? action)
                || action is not Element child
                || !DynamicAccess.TryReadBool(child, DynamicAccessProfiles.IsValid, out bool valid) || !valid
                || !DynamicAccess.TryReadBool(child, DynamicAccessProfiles.IsVisible, out bool visible) || !visible)
                return false;
            element = child;
            return true;
        }

        private List<RectangleF> ResolveBlockedAreas(
            LabelOnGround targetLabel,
            RectangleF targetRect,
            IReadOnlyList<LabelOnGround>? allLabels,
            bool avoidOverlapsEnabled)
            => avoidOverlapsEnabled
                ? CollectBlockingOverlaps(targetLabel, targetRect, allLabels)
                : [];

        private List<RectangleF> CollectBlockingOverlaps(LabelOnGround targetLabel, RectangleF targetRect, IReadOnlyList<LabelOnGround>? allLabels)
            => LabelClickPointSearch.BuildIntersectionOverlaps(
                targetRect,
                CollectPotentialBlockingLabelRectsCached(targetLabel, targetRect, allLabels));

        private readonly record struct LabelBlocker(LabelOnGround Label, Element Element, RectangleF Rect);
        private sealed record BlockerGrid(Dictionary<long, List<LabelBlocker>> Cells, List<LabelBlocker> Large, List<LabelBlocker> All);

        private List<RectangleF> CollectPotentialBlockingLabelRectsCached(
            LabelOnGround targetLabel,
            RectangleF targetRect,
            IReadOnlyList<LabelOnGround>? allLabels,
            List<OverlapBlockerDebug>? debugBlockers = null)
        {
            List<RectangleF> potentialBlockers = LabelClickPointSearch.GetBlockerRects();
            potentialBlockers.Clear();
            if (allLabels == null || allLabels.Count == 0)
                return potentialBlockers;

            long targetAddress = targetLabel.Address;
            Element? targetElement = ReadLabelElement(targetLabel);
            long targetElementAddress = targetElement?.Address ?? 0;
            HashSet<LabelOnGround> examined = s_examinedBlockers ??= new(ReferenceEqualityComparer.Instance);
            examined.Clear();

            BlockerGrid grid = GetOrBuildBlockerGrid(allLabels);
            int minX = CellIndex(targetRect.Left);
            int maxX = CellIndex(targetRect.Right);
            int minY = CellIndex(targetRect.Top);
            int maxY = CellIndex(targetRect.Bottom);
            try
            {
                if (ExceedsGridCellLimit(minX, maxX, minY, maxY))
                {
                    foreach (LabelBlocker blocker in grid.All) Consider(blocker);
                }
                else
                {
                    foreach (LabelBlocker blocker in grid.Large) Consider(blocker);
                    for (long y = minY; y <= maxY; y++)
                        for (long x = minX; x <= maxX; x++)
                            if (grid.Cells.TryGetValue(CellKey((int)x, (int)y), out List<LabelBlocker>? cell))
                                foreach (LabelBlocker blocker in cell) Consider(blocker);
                }

                void Consider(LabelBlocker blocker)
                {
                    if (ReferenceEquals(blocker.Label, targetLabel)
                        || (targetAddress != 0 && blocker.Label.Address == targetAddress)
                        || ReferenceEquals(blocker.Element, targetElement)
                        || (targetElementAddress != 0 && blocker.Element.Address == targetElementAddress)
                        || !examined.Add(blocker.Label)
                        || IsHiddenOrInvalid(blocker.Element))
                        return;
                    bool live = LabelGeometry.TryGetElementRect(blocker.Element, out RectangleF current);
                    RectangleF rect = live ? current : blocker.Rect;
                    if (rect.Intersects(targetRect) && !UltimatumLabelMath.ShouldSuppressInactiveUltimatumLabel(blocker.Label))
                    {
                        potentialBlockers.Add(rect);
                        if (debugBlockers is { Count: < 8 })
                            debugBlockers.Add(new(blocker, rect, live));
                    }
                }
            }
            finally
            {
                examined.Clear();
            }
            return potentialBlockers;
        }

        private BlockerGrid GetOrBuildBlockerGrid(IReadOnlyList<LabelOnGround> allLabels)
        {
            long now = Environment.TickCount64;
            lock (_cacheLock)
            {
                if (_gridCells != null
                    && ReferenceEquals(_gridLabelsRef, allLabels)
                    && now - _gridBuiltAtMs < BlockerGridWindowMs)
                    return _gridCells;

                Dictionary<long, List<LabelBlocker>> cells = [];
                List<LabelBlocker> large = [];
                List<LabelBlocker> all = [];
                for (int i = 0; i < allLabels.Count; i++)
                {
                    LabelOnGround? label = allLabels[i];
                    Element? element = ReadLabelElement(label);
                    if (label == null || element == null
                        || (DynamicAccess.TryReadBool(element, DynamicAccessProfiles.IsValid, out bool valid) && !valid)
                        || !LabelGeometry.TryGetElementRect(element, out RectangleF rect))
                        continue;

                    LabelBlocker blocker = new(label, element, rect);
                    all.Add(blocker);
                    int minX = CellIndex(rect.Left);
                    int maxX = CellIndex(rect.Right);
                    int minY = CellIndex(rect.Top);
                    int maxY = CellIndex(rect.Bottom);
                    if (ExceedsGridCellLimit(minX, maxX, minY, maxY))
                    {
                        large.Add(blocker);
                        continue;
                    }
                    for (long y = minY; y <= maxY; y++)
                        for (long x = minX; x <= maxX; x++)
                        {
                            long key = CellKey((int)x, (int)y);
                            if (!cells.TryGetValue(key, out List<LabelBlocker>? cell))
                                cells[key] = cell = [];
                            cell.Add(blocker);
                        }
                }

                _gridCells = new BlockerGrid(cells, large, all);
                _gridLabelsRef = allLabels;
                _gridBuiltAtMs = now;
                return _gridCells;
            }
        }

        private static Element? ReadLabelElement(LabelOnGround? label)
            => DynamicAccess.TryGetDynamicValue(label, DynamicAccessProfiles.Label, out object? value) ? value as Element : null;

        private static bool IsHiddenOrInvalid(Element element)
            => (DynamicAccess.TryReadBool(element, DynamicAccessProfiles.IsVisible, out bool visible) && !visible)
                || (DynamicAccess.TryReadBool(element, DynamicAccessProfiles.IsValid, out bool valid) && !valid);

        [ThreadStatic]
        private static HashSet<LabelOnGround>? s_examinedBlockers;

        private static int CellIndex(float value)
            => (int)MathF.Floor(value / BlockerGridCellSize);

        private static bool ExceedsGridCellLimit(int minX, int maxX, int minY, int maxY)
        {
            long width = (long)maxX - minX + 1;
            long height = (long)maxY - minY + 1;
            return width <= 0 || height <= 0 || width > MaxBlockerGridCells
                || height > MaxBlockerGridCells || width * height > MaxBlockerGridCells;
        }

        private static long CellKey(int cellX, int cellY)
            => ((long)cellX << 32) | (uint)cellY;

        private void ResolveLabelMetadataCached(LabelOnGround? label, out EntityType itemType, out string? itemPath, out string? renderName)
        {
            if (label == null)
            {
                itemType = EntityType.WorldItem;
                itemPath = null;
                renderName = null;
                return;
            }

            long address = label.Address;
            long now = Environment.TickCount64;
            lock (_cacheLock)
            {
                if (now - _metadataCacheWindowStartMs >= MetadataCacheWindowMs)
                {
                    _metadataCache.Clear();
                    _metadataCacheWindowStartMs = now;
                }
                if (_metadataCache.TryGetValue(address, out ResolvedLabelMetadata cached))
                {
                    itemType = cached.ItemType;
                    itemPath = cached.ItemPath;
                    renderName = cached.RenderName;
                    return;
                }

                ResolveLabelMetadata(label, out itemType, out itemPath, out renderName);
                _metadataCache[address] = new ResolvedLabelMetadata(itemType, itemPath, renderName);
            }
        }

        private static void ResolveLabelMetadata(LabelOnGround? label, out EntityType itemType, out string? itemPath, out string? renderName)
        {
            itemType = EntityType.WorldItem;
            itemPath = null;
            renderName = null;

            if (!DynamicAccess.TryGetLabelItemOnGround(label, out Entity? item))
                return;

            if (DynamicAccess.TryGetDynamicValue(item, DynamicAccessProfiles.Type, out object? rawType) && rawType != null)
                itemType = rawType switch
                {
                    EntityType entityType => entityType,
                    int entityTypeValue => (EntityType)entityTypeValue,
                    _ => EntityType.WorldItem,
                };

            if (DynamicAccess.TryReadString(item, DynamicAccessProfiles.Path, out string resolvedPath))
                itemPath = resolvedPath;

            if (DynamicAccess.TryReadString(item, DynamicAccessProfiles.RenderName, out string resolvedRenderName))
                renderName = resolvedRenderName;
        }
    }
}
