namespace ClickIt.Features.Pricing;

internal sealed class ExpeditionRouteOverlay(ExpeditionPriceOverlay prices) : IOverlay, IDisposable
{
    private sealed record Frame(ExpeditionPriceOverlay.RouteSite Site, Vector2[] Points, NumericsVector3[] World, string[] Labels, Camera Camera);
    private readonly OverlaySnapshot<Frame> _frame = new();
    private Task<ExpeditionValuableRoutePlanner.Plan?>? _pending;
    private CancellationTokenSource? _cancel;
    private ExpeditionPriceOverlay.RouteSite? _site;
    private long _retryAt;
    private int _publishedCurrent;
    internal string PlacementStatus { get; private set; } = "Waiting for Expedition route data.";

    public string Name => "Expedition route";
    public RenderSection Section => RenderSection.PathfindingOverlay;
    public OverlayRefreshPolicy RefreshPolicy => OverlayRefreshPolicy.Throttled(250);
    public bool UsesRefreshLabels => false;
    public TimingChannel? RefreshTimingChannel => null;
    public ProcessingSection ProcessingSection => ProcessingSection.GroundPrices;
    public bool IsEnabled(ClickItSettings settings)
        => settings.Pricing.ExpeditionPlanValuableRoute && settings.ExpeditionShowExplosiveOverlay.Value
            && (settings.ExpeditionExplosivesInWorld.Value || settings.ExpeditionExplosivesOnMinimap.Value);

    internal ExpeditionPriceOverlay.RouteSite? PublishedSite => _frame.Current?.Site;

    internal ExpeditionPriceOverlay.RouteSite? CaptureSite(ClickItSettings settings, GameController controller)
    {
        Frame? frame = _frame.Current;
        return settings.Pricing.ExpeditionPlanValuableRoute && frame != null && prices.IsRouteSiteCurrent(frame.Site, settings, controller) ? frame.Site : null;
    }

    internal ExpeditionPriceOverlay.RouteSite? CaptureCompletedSite(ClickItSettings settings, GameController controller)
    {
        Frame? frame = _frame.Current;
        return settings.Pricing.ExpeditionPlanValuableRoute && frame is { Points.Length: 0 }
            && prices.IsRouteSiteCurrent(frame.Site, settings, controller) && ReferenceEquals(frame, _frame.Current) ? frame.Site : null;
    }

    internal bool IsPublishedSite(ExpeditionPriceOverlay.RouteSite site, ClickItSettings settings)
        => Volatile.Read(ref _publishedCurrent) != 0 && settings.Pricing.ExpeditionPlanValuableRoute && _frame.Current is { } frame && ReferenceEquals(frame.Site, site)
            && site.Remnants.Area == EntityEventHub.Instance.AreaRevision && site.Remnants.Preferences == settings.Pricing
            && !prices.IsDetonatedSite(site.Remnants.Area, site.Site.Grid);

    internal (ExpeditionPriceOverlay.RouteSite Site, Vector2 Grid, Camera Camera)? CaptureNext(ClickItSettings settings, GameController controller)
    {
        Frame? frame = _frame.Current;
        return settings.Pricing.ExpeditionPlanValuableRoute && frame is { Points.Length: > 0 } && prices.IsRouteSiteCurrent(frame.Site, settings, controller)
            && ReferenceEquals(frame, _frame.Current) ? (frame.Site, frame.Points[0], frame.Camera) : null;
    }

    internal bool IsPublishedNext(ExpeditionPriceOverlay.RouteSite site, Vector2 grid, ClickItSettings settings)
    {
        Frame? frame = _frame.Current;
        return Volatile.Read(ref _publishedCurrent) != 0 && settings.Pricing.ExpeditionPlanValuableRoute && frame is { Points.Length: > 0 } && ReferenceEquals(frame.Site, site)
            && frame.Points[0] == grid && site.Remnants.Area == EntityEventHub.Instance.AreaRevision
            && site.Remnants.Preferences == settings.Pricing && !prices.IsDetonatedSite(site.Remnants.Area, site.Site.Grid);
    }

    public void Refresh(OverlayRefreshContext ctx)
    {
        GameController? controller = ctx.GameController;
        bool planRoute = ctx.Settings.Pricing.ExpeditionPlanValuableRoute;
        bool enabled = planRoute && controller != null;
        bool current = enabled && _site != null && prices.IsRouteSiteCurrent(_site, ctx.Settings, controller!);
        Frame? publishedFrame = _frame.Current;
        if (!current && enabled && _pending == null && publishedFrame != null
            && Advance(publishedFrame, ctx.Settings, controller!) is { } advanced)
        {
            _site = advanced.Site;
            _frame.Replace(publishedFrame = advanced);
            current = true;
        }
        Volatile.Write(ref _publishedCurrent, current && ReferenceEquals(publishedFrame?.Site, _site) ? 1 : 0);
        long now = Environment.TickCount64;
        if (!current)
        {
            Frame? frame = _frame.Current;
            bool discard = !planRoute || frame != null && prices.IsDetonatedSite(frame.Site.Remnants.Area, frame.Site.Site.Grid)
                || _site != null && (_site.Remnants.Area != EntityEventHub.Instance.AreaRevision
                || _site.Remnants.Preferences != ctx.Settings.Pricing) || frame != null && (frame.Site.Remnants.Area != EntityEventHub.Instance.AreaRevision
                || frame.Site.Remnants.Preferences != ctx.Settings.Pricing);
            if (discard)
            {
                _frame.Replace(null!);
                _cancel?.Cancel();
            }
            if (_pending == null)
                _site = null;
        }
        if (_pending != null)
        {
            if (!_pending.IsCompleted)
                return;
            bool published = false;
            if (current && _pending.Status == TaskStatus.RanToCompletion && _pending.Result is { } plan
                && controller!.IngameState.Camera is { } camera)
            {
                NumericsVector3[] world = plan.Placements.Select(point => controller.IngameState.Data.ToWorldWithTerrainHeight(point)).ToArray();
                if (world.All(point => float.IsFinite(point.X) && float.IsFinite(point.Y) && float.IsFinite(point.Z))
                    && prices.IsRouteSiteCurrent(_site!, ctx.Settings, controller))
                {
                    _frame.Replace(new(_site!, plan.Placements, world,
                        Enumerable.Range(_site!.Site.Placed.Length + 1, plan.Placements.Length).Select(i => i.ToString()).ToArray(), camera));
                    Volatile.Write(ref _publishedCurrent, 1);
                    published = true;
                }
            }
            _pending = null;
            _cancel?.Dispose();
            _cancel = null;
            if (published)
            {
                PlacementStatus = "The published Expedition route has no current next placement.";
                return;
            }
            _site = null;
            if (current)
            {
                PlacementStatus = "No Expedition route was published from the current site.";
                _retryAt = Environment.TickCount64 + 1000;
            }
        }
        if (!enabled || current || now < _retryAt)
            return;
        if (prices.CaptureSite(ctx.Settings) is not { AllTrackedRead: true, Remnants.Length: > 0 } remnants)
        {
            PlacementStatus = "Waiting for a complete Expedition remnant and pricing snapshot.";
            return;
        }
        _site = prices.CaptureRouteSite(remnants, ctx.Settings, controller!, out string status);
        PlacementStatus = status;
        if (_site == null)
            return;
        _cancel = new CancellationTokenSource();
        ExpeditionPriceOverlay.RouteSite capture = _site;
        CancellationToken token = _cancel.Token;
        _pending = Task.Run(() => ExpeditionPriceOverlay.PlanValuableRemnants(capture, token), token);
    }

    public void Draw(OverlayRenderContext ctx)
    {
        Frame? frame = _frame.Current;
        if (frame == null || !IsEnabled(ctx.Settings) || ctx.GameController == null || frame.Site.Remnants.Area != EntityEventHub.Instance.AreaRevision
            || frame.Site.Remnants.Preferences != ctx.Settings.Pricing || prices.IsDetonatedSite(frame.Site.Remnants.Area, frame.Site.Site.Grid))
            return;
        bool drawWorld = ctx.Settings.ExpeditionExplosivesInWorld.Value;
        bool drawMinimap = ctx.Settings.ExpeditionExplosivesOnMinimap.Value;
        float radius = frame.Site.Range.DrawnBlast;
        float worldRadius = radius / PoeMapExtension.WorldToGridConversion;
        Vector2 previous = frame.Site.Site.Placed.Length > 0 ? frame.Site.Site.Placed[^1] : frame.Site.Site.Grid;
        for (int i = 0; i < frame.Points.Length; i++)
        {
            Vector2 point = frame.Points[i];
            Color color = i == 0 ? Color.Lime : Color.Yellow;
            if (drawMinimap)
                ctx.DrawQueue.EnqueueMapRouteStep(previous, point, radius, color, frame.Labels[i]);
            if (drawWorld)
            {
                NumericsVector3 world = frame.World[i];
                ctx.DrawQueue.EnqueueLineInWorld(previous, point, 2, color);
                ctx.DrawQueue.EnqueueCircleInWorld(world, worldRadius, color, 1, 32, false);
                Vector2 screen = frame.Camera.WorldToScreen(world);
                ctx.DrawQueue.EnqueueText(frame.Labels[i], screen + new Vector2(1, 1), Color.Black, 0, FontAlign.Center);
                ctx.DrawQueue.EnqueueText(frame.Labels[i], screen, color, 0, FontAlign.Center);
            }
            previous = point;
        }
    }

    private Frame? Advance(Frame frame, ClickItSettings settings, GameController controller)
    {
        try
        {
            if (prices.CaptureSite(settings) is not { AllTrackedRead: true } remnants || remnants.Area != frame.Site.Remnants.Area
                || remnants.Preferences != frame.Site.Remnants.Preferences || !ReferenceEquals(remnants.Market, frame.Site.Remnants.Market)
                || PriceCurrencyMath.GoodValueThreshold(remnants.Preferences.ExpeditionGoodValue, remnants.Preferences, remnants.Market.Rates, true) is not decimal threshold)
                return null;
            var info = controller.IngameState.IngameUi.ExpeditionDetonatorElement?.Info;
            var before = frame.Site.Site;
            bool IsTarget(ExpeditionPriceOverlay.SiteRemnant remnant)
                => remnant.Offer is { } offer && offer.Price >= threshold
                    && ExpeditionPriceOverlay.BelongsToSite(remnant.Grid, before.Grid, frame.Site.Sites);
            if (!before.Matches(info) || info.PlacedExplosiveGridPositions is not { } positions
                || info.PlacedExplosiveCount != positions.Length || positions.Length > before.Placed.Length + frame.Points.Length
                || !SamePlanTargets(frame.Site.Remnants.Remnants, remnants.Remnants, IsTarget))
                return null;
            Vector2[] placed = positions.Select(point => new Vector2(point.X, point.Y)).ToArray();
            bool KeepsCoverage(int i)
            {
                Vector2 actual = placed[before.Placed.Length + i];
                Vector2 planned = frame.Points[i];
                var expected = remnants.Remnants.Where(remnant => IsTarget(remnant)
                    && Vector2.DistanceSquared(planned, remnant.Grid) <= frame.Site.Range.Blast * frame.Site.Range.Blast).ToArray();
                return ExpeditionPlacementPolicy.MatchesLanding(planned, actual, expected, frame.Site.Range.Blast);
            }
            int skipped = ConfirmedPrefix(before.Placed, frame.Points, placed, KeepsCoverage);
            if (skipped > 0 && skipped < frame.Points.Length && !ExpeditionPlacementPolicy.SameCell(placed[^1], frame.Points[skipped - 1]))
            {
                ExpeditionWireRouter router = new(frame.Site.Wire, frame.Site.Terrain);
                if (!router.CanReach(placed[^1], frame.Points[skipped], frame.Site.Range.Reach)
                    || frame.Points.Skip(skipped).Any(point => !ExpeditionValuableRoutePlanner.Spaced(point, placed)))
                    skipped = -1;
            }
            if (skipped < 0)
            {
                _frame.Replace(null!);
                return null;
            }
            var site = frame.Site with { Remnants = remnants, Site = before with
                { Remaining = before.Remaining - skipped, Placed = ImmutableArray.CreateRange(placed) } };
            if (!prices.IsRouteSiteCurrent(site, settings, controller))
                return null;
            return skipped == 0 ? frame with { Site = site }
                : frame with { Site = site, Points = frame.Points[skipped..], World = frame.World[skipped..], Labels = frame.Labels[skipped..] };
        }
        catch { return null; }
    }

    internal static bool SamePlanTargets(ExpeditionPriceOverlay.SiteRemnant[] previous, ExpeditionPriceOverlay.SiteRemnant[] current,
        Func<ExpeditionPriceOverlay.SiteRemnant, bool> isTarget)
        => ReferenceEquals(previous, current) || previous.Where(isTarget).Select(remnant => (remnant.EntityId, remnant.Grid, remnant.Offer?.Price))
            .ToHashSet().SetEquals(current.Where(isTarget).Select(remnant => (remnant.EntityId, remnant.Grid, remnant.Offer?.Price)));

    internal static int ConfirmedPrefix(IReadOnlyList<Vector2> before, IReadOnlyList<Vector2> planned, IReadOnlyList<Vector2> placed,
        Func<int, bool>? keepsCoverage = null)
    {
        int added = placed.Count - before.Count;
        if (added < 0 || added > planned.Count || !before.SequenceEqual(placed.Take(before.Count)))
            return -1;
        for (int i = 0; i < added; i++)
            if (!ExpeditionPlacementPolicy.SameCell(planned[i], placed[before.Count + i]) && keepsCoverage?.Invoke(i) != true)
                return -1;
        return added;
    }

    public void Dispose()
    {
        Volatile.Write(ref _publishedCurrent, 0);
        _cancel?.Cancel();
    }
}
