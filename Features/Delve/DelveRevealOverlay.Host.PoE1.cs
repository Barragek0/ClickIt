namespace ClickIt.Features.Delve;

internal sealed partial class DelveRevealOverlay
{
    private void RefreshChart(OverlayRefreshContext ctx)
    {
        if (!IsEnabled(ctx.Settings))
        {
            _rememberedStops = [];
            ClearChart();
            return;
        }

        bool revealFullMap = ctx.Settings.RevealDelveMap.Value;
        DelveRouteTarget targets = DelveTargetRoutes.GetSelectedTargets(ctx.Settings);
        DelveRouteOptions routeOptions = targets != DelveRouteTarget.None ? DelveRouteOptions.FromSettings(ctx.Settings) : default;
        if (!routeOptions.CombineTargets || _tripScope.Targets != targets || _tripScope.Options != routeOptions)
            _rememberedStops = [];
        bool showTargetCounts = targets != DelveRouteTarget.None && ctx.Settings.ShowDelveTargetNodeCounts.Value;
        bool showRouteNodes = targets != DelveRouteTarget.None && ctx.Settings.ShowDelveTargetRouteNodes.Value;
        bool showWalls = ctx.Settings.RevealDelveFracturedWalls.Value;
        if (!revealFullMap && targets == DelveRouteTarget.None && !showWalls)
        {
            ClearChart();
            return;
        }

        SubterraneanChart? chart = ctx.GameController?.IngameState?.IngameUi?.DelveWindow;
        if (chart is not { IsValid: true, IsVisible: true }
            || chart.ChildCount == 0
            || chart.GetChildAtIndex(0) is not { IsValid: true, IsVisible: true } viewport
            || chart.GridElement is not { IsValid: true, Address: > 0 } grid
            || !TryReadView(viewport, grid, ctx.WindowArea, out ChartProjection projection, out RectangleF clip))
        {
            ClearChart();
            return;
        }

        long now = Environment.TickCount64;
        // Scope the itinerary to the chart and settings, not to the streamed grid or cells.
        var tripScope = (ctx.GameController, chart.Address, targets, routeOptions);
        bool tripScopeChanged = _tripScope != tripScope;
        if (tripScopeChanged)
        {
            _rememberedStops = [];
            _tripScope = tripScope;
        }
        long chunkHash = grid.ChildHash;
        bool moved = _lastProjection != projection || _lastClip != clip;
        if (moved)
            _lastPan = now;

        bool captureTelemetry = ctx.Settings.DebugMode.Value;
        ChartCapture? capture = _chartCapture;
        if (_exclusionChartAddress != grid.Address)
        {
            _excludedTargets.Clear();
            _exclusionChartAddress = grid.Address;
        }
        TargetToggle? toggle = Interlocked.Exchange(ref _pendingTargetToggle, null);
        bool exclusionsChanged = routeOptions.CombineTargets && capture?.Address == grid.Address && toggle?.ChartAddress == grid.Address;
        if (exclusionsChanged && !_excludedTargets.Remove(toggle!.Position))
            _excludedTargets.Add(toggle.Position);

        bool telemetryDue = captureTelemetry && capture?.TelemetryEnabled != true;
        if (!captureTelemetry && capture?.TelemetryEnabled == true)
        {
            capture = _chartCapture = capture with { TelemetryEnabled = false, Stats = default, Diagnostics = null };
            Volatile.Write(ref _telemetry, DelveTelemetrySnapshot.Inactive);
        }
        bool sameChart = !tripScopeChanged && capture != null && capture.Address == grid.Address && capture.Targets == targets
            && capture.ShowTargetCounts == showTargetCounts && capture.RouteOptions == routeOptions;
        // A combined trip follows the visible area, so a pan invalidates it even when no new
        // chunks stream in. Plain routes ignore the viewport and stay valid.
        bool pannedSinceCapture = routeOptions.CombineTargets && capture is { } previousCapture
            && targets != DelveRouteTarget.None && _lastPan > previousCapture.CapturedAt;
        if (!sameChart || exclusionsChanged || telemetryDue || (targets == DelveRouteTarget.None && !projection.Covers(capture!.Coverage, clip))
            || IsCaptureDue(chunkHash != _captureChunkHash || pannedSinceCapture, now - capture!.CapturedAt, now - _lastPan))
        {
            // Keep the previous graph moving while the more expensive full capture runs.
            if (sameChart && moved && !exclusionsChanged)
                PublishView(capture!, projection, clip, now, revealFullMap, showRouteNodes, showWalls);

            RectangleF coverage = GetLocalCoverage(projection, clip);
            RectangleF routeViewport = GetRouteViewport(projection, clip, grid.Scale);
            capture = CaptureChart(grid, coverage, routeViewport, now, targets, showTargetCounts, routeOptions,
                captureTelemetry: captureTelemetry, excludedTargets: _excludedTargets, rememberedStops: _rememberedStops);
            if (!TryReadView(viewport, grid, ctx.WindowArea, out projection, out clip))
            {
                ClearChart();
                return;
            }

            now = Environment.TickCount64;
            if (_lastProjection != projection || _lastClip != clip)
                _lastPan = now;
            _chartCapture = capture;
            if (capture.RememberedStops is { } order)
                _rememberedStops = order;
            _captureChunkHash = chunkHash;
            _markerCoverage = coverage;
            _markerChunkHash = chunkHash;
            _lastMarkerScan = now;
            PublishView(capture, projection, clip, now, revealFullMap, showRouteNodes, showWalls);
            if (captureTelemetry)
                PublishDelveTelemetry(capture, projection, clip, grid.Scale, moved, captureDue: true, pannedSinceCapture, "Capture");
        }
        else if (ShouldRefreshMarkers(chunkHash != _markerChunkHash, projection.Covers(_markerCoverage, clip), now - _lastMarkerScan))
        {
            RectangleF coverage = GetLocalCoverage(projection, clip);
            RectangleF routeViewport = GetRouteViewport(projection, clip, grid.Scale);
            ChartMarker[] markers = CaptureChart(grid, coverage, routeViewport, now, targets, showTargetCounts, routeOptions, markersOnly: true).Markers;
            if (!TryReadView(viewport, grid, ctx.WindowArea, out projection, out clip))
            {
                ClearChart();
                return;
            }

            now = Environment.TickCount64;
            _chartCapture = capture! with { Markers = markers };
            _markerCoverage = coverage;
            _markerChunkHash = chunkHash;
            _lastMarkerScan = now;
            PublishView(_chartCapture, projection, clip, now, revealFullMap, showRouteNodes, showWalls);
            if (captureTelemetry)
                PublishDelveTelemetry(_chartCapture, projection, clip, grid.Scale, moved, captureDue: false, pannedSinceCapture, "ReusedCapture");
        }
        else if (moved || _lastFullMap != revealFullMap || _lastShowRouteNodes != showRouteNodes || _lastShowWalls != showWalls)
        {
            PublishView(capture!, projection, clip, now, revealFullMap, showRouteNodes, showWalls);
            if (captureTelemetry)
                PublishDelveTelemetry(capture!, projection, clip, grid.Scale, moved, captureDue: false, pannedSinceCapture, "ReusedCapture");
        }
        else
        {
            Volatile.Write(ref _lastCapture, now);
        }
    }

    private static bool TryReadView(Element viewport, DelveElement grid, RectangleF window,
        out ChartProjection projection, out RectangleF clip)
    {
        projection = default;
        clip = default;
        if (!viewport.IsVisible || !grid.IsValid || !LabelGeometry.TryGetElementRect(viewport, out RectangleF chartBounds)
            || !TryGetScreenClip(chartBounds, window, out clip)
            || !LabelGeometry.TryGetElementRect(grid, out RectangleF gridBounds)
            || !TryGetLocalRect(0, 0, grid.Width, grid.Height, out RectangleF localBounds))
            return false;

        float zoom = grid.Scale;
        projection = new ChartProjection(localBounds, gridBounds, float.IsFinite(zoom) && zoom > 0f ? MathF.Min(1f, zoom) : 1f);
        return true;
    }

    private static ChartCapture CaptureChart(DelveElement grid, RectangleF coverage, RectangleF routeViewport, long now,
        DelveRouteTarget targets, bool showTargetCounts, DelveRouteOptions routeOptions, bool markersOnly = false, bool captureTelemetry = false,
        IReadOnlySet<NumVector2>? excludedTargets = null,
        IReadOnlyList<DelveCombinedRoutePlanner.RememberedStop>? rememberedStops = null)
    {
        if (!DynamicAccess.TryGetDynamicValue(grid, static element => element.Cells, out object? rawChunks)
            || rawChunks is not IList chunks)
            return new ChartCapture(grid.Address, coverage, [], new RouteLines([], [], []), targets, now, showTargetCounts, routeOptions)
            {
                TelemetryEnabled = captureTelemetry,
                RouteViewport = routeViewport
            };

        // Routes can begin at explored nodes beyond the viewport.
        bool planRoutes = !markersOnly && targets != DelveRouteTarget.None;
        Dictionary<long, ChartCell> cells = [];
        List<ChartMarker> markers = [];
        List<DelveCell> revealedCells = [];
        bool hasHiddenRoute = false;
        int chunksSeen = 0;
        for (int i = 0; i < chunks.Count && i < MaxChunks; i++)
        {
            if (chunks[i] is not DelveBigCell chunkElement
                || !TryGetLocalRect(chunkElement.X, chunkElement.Y, chunkElement.Width, chunkElement.Height, out RectangleF chunkRect)
                || (!planRoutes && !MayAffectCoverage(chunkRect, coverage))
                || !DynamicAccess.TryGetDynamicValue(chunkElement, static chunk => chunk.Cells, out object? rawCells)
                || rawCells is not IList chunk)
                continue;

            chunksSeen++;

            for (int j = 0; j < chunk.Count && j < CellsPerChunk; j++)
            {
                if (chunk[j] is not DelveCell { IsValid: true } cell || cell.Address == 0
                    || !TryGetLocalRect(chunkRect.X + cell.X, chunkRect.Y + cell.Y, cell.Width, cell.Height, out RectangleF rect)
                    || (!planRoutes && !(markersOnly ? coverage.Intersects(rect) : Expand(coverage, rect.Width, rect.Height).Intersects(rect)))
                    || cells.ContainsKey(cell.Address))
                    continue;

                if (!DynamicAccess.TryGetDynamicValue(cell, static node => ((bool)node.GameDraws, (bool)node.IsVisited), out object? visibility)
                    || visibility is not ValueTuple<bool, bool> status)
                    continue;

                (bool gameDraws, bool visited) = status;
                bool hidden = IsHidden(gameDraws, visited);
                bool markVisibleTarget = (showTargetCounts || routeOptions.CombineTargets) && !hidden && !visited;
                if (markersOnly && !hidden && !markVisibleTarget)
                    continue;

                // The game can show a destination icon before it shows the route behind the wall.
                bool behindWall = !markersOnly && !visited && ReadVisibility(cell, static node => node.IsBehindWall) == true;
                bool inMarkerCoverage = planRoutes || coverage.Intersects(rect);

                NumVector2? anchor = planRoutes || hidden || behindWall || markVisibleTarget ? ReadAnchor(cell) : null;
                object? feature = planRoutes || anchor.HasValue || behindWall ? ReadFeature(cell) : null;
                string name = string.Empty;
                bool hasEncounter = feature != null && DynamicAccess.TryReadString(feature, static value => value.Name, out name);
                string image = string.Empty;
                if (hasEncounter)
                    DynamicAccess.TryReadString(feature, static value => value.Image, out image);
                DelveNodeIcon? icon = hasEncounter ? DelveNodeIcon.Resolve(image) : null;
                DelveRouteTarget encounterTarget = targets != DelveRouteTarget.None
                    && (!visited || routeOptions.AvoidTimeLostCavern || routeOptions.AvoidStonewoodHollow || routeOptions.AvoidAzurite3)
                    ? DelveTargetRoutes.Classify(name, icon?.AssetName)
                    : DelveRouteTarget.None;
                DelveRouteTarget target = visited ? DelveRouteTarget.None : encounterTarget;
                if (inMarkerCoverage && (hidden || (markVisibleTarget && (target & targets) != 0))
                    && anchor is { } markerAnchor && icon != null)
                    markers.Add(new ChartMarker(rect, markerAnchor, icon, hidden || routeOptions.CombineTargets ? icon.GetTooltip(name) : null,
                        target, cell.Address, hidden));
                if (markersOnly)
                    continue;

                hasHiddenRoute |= hidden || behindWall;
                long[] links = planRoutes || hidden || behindWall ? ReadLinks(cell) : [];
                cells.Add(cell.Address, new ChartCell(rect, links, hidden, behindWall, anchor, hasEncounter,
                    visited && !string.IsNullOrWhiteSpace(image), target,
                    behindWall ? ReadWallApproach(feature) : WallApproach.None, visited,
                    planRoutes && routeOptions.Discounts != 0 ? DelveRouteOptions.Classify(name, icon?.AssetName) : 0,
                    planRoutes && routeOptions.AvoidTimeLostCavern && encounterTarget == DelveRouteTarget.TimeLostCavern,
                    planRoutes && routeOptions.AvoidStonewoodHollow && encounterTarget == DelveRouteTarget.StonewoodHollow,
                    planRoutes && routeOptions.AvoidAzurite3 && encounterTarget == DelveRouteTarget.Azurite3));
                if (!planRoutes && !hidden && !behindWall)
                    revealedCells.Add(cell);
            }
        }

        // The chart may report a boundary link from only one side. Keep the revealed
        // endpoint's anchor so the overlay can join the game's visible route.
        if (!planRoutes && hasHiddenRoute)
        {
            var routeEntrances = new HashSet<long>();
            foreach (ChartCell cell in cells.Values)
            {
                if (cell.NeedsRouteOverlay)
                    routeEntrances.UnionWith(cell.Links);
            }

            foreach (DelveCell cell in revealedCells)
            {
                ChartCell captured = cells[cell.Address];
                long[] links = ReadLinks(cell);
                foreach (long address in links)
                {
                    if (cells.TryGetValue(address, out ChartCell target) && target.NeedsRouteOverlay)
                    {
                        routeEntrances.Add(cell.Address);
                        break;
                    }
                }

                if (!routeEntrances.Contains(cell.Address))
                    continue;

                NumVector2? anchor = ReadAnchor(cell);
                cells[cell.Address] = captured with
                {
                    Links = links,
                    Anchor = anchor,
                    HasEncounter = anchor.HasValue && DynamicAccess.TryReadString(ReadFeature(cell), static value => value.Name, out _)
                };
            }
        }

        DelveTargetRoutes.DelveRouteDiagnostics? routeDiagnostics = planRoutes && captureTelemetry ? new() : null;
        RouteLines lines = markersOnly
            ? new RouteLines([], [], [])
            : BuildRouteLines(cells, targets, showTargetCounts, routeOptions, routeViewport, routeDiagnostics, excludedTargets, rememberedStops);
        if (!markersOnly)
        {
            lines = lines with
            {
                Revealed = DelveRouteLineMerger.MergeStraightRuns(lines.Revealed),
                Target = DelveRouteLineMerger.MergeStraightRuns(lines.Target),
                FracturedWalls = DelveRouteLineMerger.MergeStraightRuns(lines.FracturedWalls),
                LegLines = lines.LegLines?.Select(DelveRouteLineMerger.MergeStraightRuns).ToArray()
            };
            if (lines.LegDrawing is { } drawing)
                lines = lines with { LegDrawing = drawing with { Lines = drawing.Lines.Select(DelveRouteLineMerger.MergeStraightRuns).ToArray() } };
        }

        ChartCapture capture = new(grid.Address, coverage, [.. markers], lines, targets, now, showTargetCounts, routeOptions)
        {
            RememberedStops = planRoutes && routeOptions.CombineTargets
                ? DelveCombinedRoutePlanner.RememberStops(cells, lines.Detours, rememberedStops, routeViewport, excludedTargets)
                : null
        };
        if (!captureTelemetry)
            return capture;

        return capture with
        {
            TelemetryEnabled = true,
            RouteViewport = routeViewport,
            Stats = new DelveCaptureStats(
                ChunksSeen: chunksSeen,
                CellsCaptured: cells.Count,
                ExploredCells: cells.Values.Count(static cell => cell.Explored),
                GoalCells: routeDiagnostics?.MatchedTargets ?? 0,
                TargetsFilteredByViewport: routeDiagnostics?.ExcludedByViewport ?? 0,
                RouteSegments: lines.Target.Length + (lines.LegLines?.Sum(leg => leg.Length) ?? 0),
                Goals: routeDiagnostics?.Goals ?? "not planned"),
            Diagnostics = routeDiagnostics
        };
    }

    private static long[] ReadLinks(DelveCell cell)
    {
        if (!DynamicAccess.TryGetDynamicValue(cell, static node => node.Connections, out object? raw)
            || raw is not IList links)
            return [];

        Span<long> targets = stackalloc long[ConnectionsPerCell];
        int count = 0;
        for (int i = 0; i < links.Count && i < ConnectionsPerCell; i++)
        {
            object? link = links[i];
            if (DynamicAccess.TryGetDynamicValue(link, static value => (bool)value.IsLinked ? value.DelveCell : null, out object? target)
                && target is DelveCell { Address: > 0 } neighbor)
                targets[count++] = neighbor.Address;
        }

        return targets[..count].ToArray();
    }

    private static NumVector2? ReadAnchor(DelveCell cell)
        => DynamicAccess.TryGetDynamicValue(cell, static node => node.IconPos, out object? raw) && raw is NumVector2 position
            ? NormalizeAnchor(position, cell.Width, cell.Height)
            : null;

    private static object? ReadFeature(DelveCell cell)
        => DynamicAccess.TryGetDynamicValue(cell, static node => node.Feature, out object? feature) ? feature : null;

    private static bool? ReadVisibility(DelveCell cell, Func<dynamic, object?> selector)
        => DynamicAccess.TryReadBool(cell, selector, out bool value) ? value : null;
}
