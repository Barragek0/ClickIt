namespace ClickIt.Features.Pricing;

internal sealed class ExpeditionPriceOverlay : IOverlay
{
    internal const float RegularSiteReachSquared = 300f * 300f;
    internal readonly record struct Row(Expedition2WindowOption Element, long Address, string? RecipeId, decimal? Price, string Text);
    internal sealed record Frame(int Area, long At, PricingPreferences Preferences, PricingSnapshot Market,
        Element Window, long WindowAddress, Element Viewport, Row[] Rows, int BestIndex, long OpenRevision = 0);
    internal readonly record struct Remnant(LabelOnGround Label, long LabelAddress, Entity Entity, long EntityAddress,
        long EntityId, ExpeditionRemnantOfferPolicy.Shape Shape, ExpeditionRemnantOfferPolicy.Offer? Offer, bool HasSelection, string Text, Color Color);
    internal readonly record struct SiteRemnant(Entity Entity, long Address, long EntityId, Vector2 Grid,
        ExpeditionRemnantOfferPolicy.Shape Shape, ExpeditionRemnantOfferPolicy.Offer? Offer, bool HasSelection, bool MapIconVisible, string Text, Color Color, bool Loaded = true);
    internal sealed record GroundFrame(int Area, long At, PricingPreferences Preferences, PricingSnapshot? Market, Remnant[] Remnants);
    // AllTrackedRead covers this snapshot only; it does not assert that the whole site has streamed in.
    internal sealed record SiteFrame(int Area, long At, PricingPreferences Preferences, PricingSnapshot Market, bool AllTrackedRead, SiteRemnant[] Remnants, Vector2? Observer = null, long RetainedReseed = 0, long RemnantRevision = 0)
    {
        internal bool IsCurrent(int area, long now, PricingPreferences preferences, PricingSnapshot? market)
            => Area == area && now >= At && now - At <= 500 && Preferences == preferences && ReferenceEquals(Market, market);
    }
    internal sealed record Detonator(long Address, Vector2 Grid, int Remaining, ImmutableArray<Vector2> Placed)
    {
        internal bool Matches([NotNullWhen(true)] ExpeditionDetonatorInfo? info)
            => info != null && info.Address == Address && info.DetonatorGridPosition.X == Grid.X && info.DetonatorGridPosition.Y == Grid.Y;

        internal bool MatchesPlaced([NotNullWhen(true)] ExpeditionDetonatorInfo? info)
        {
            if (!Matches(info) || info.PlacedExplosiveCount != Placed.Length
                || info.PlacedExplosiveGridPositions is not { } positions || positions.Length != Placed.Length)
                return false;
            for (int i = 0; i < positions.Length; i++)
                if (positions[i].X != Placed[i].X || positions[i].Y != Placed[i].Y)
                    return false;
            return true;
        }

        internal static Detonator? Create(long address, Vector2 grid, int total, int remaining, Vector2 last, Vector2[]? placed)
        {
            if (address <= 0 || grid == Vector2.Zero || grid.X < 0 || grid.Y < 0 || !float.IsFinite(grid.X) || !float.IsFinite(grid.Y)
                || total is < 1 or > 512 || remaining < 0 || placed == null || placed.Length > total || remaining != total - placed.Length
                || placed.Any(point => point == Vector2.Zero || point.X < 0 || point.Y < 0 || !float.IsFinite(point.X) || !float.IsFinite(point.Y))
                || placed.Length > 0 && placed[^1] != last)
                return null;
            return new(address, grid, remaining, ImmutableArray.CreateRange(placed));
        }
    }
    internal readonly record struct RouteRange(float Blast, float Reach)
    {
        // The game draws the ring inside its catch radius by the remnant's minimum extent.
        internal float DrawnBlast => MathF.Max(1f, Blast - ExpeditionRemnantOfferPolicy.BlastExtent);
        internal static RouteRange Calculate(int explosives, int area, int radius, int placement)
        {
            float root = MathF.Floor(MathF.Sqrt(SystemMath.Max(0f, ((float)area + 100f) * 100f)));
            float blast = MathF.Max(1f, MathF.Floor((explosives >= 15 ? 37f : 30f)
                * MathF.Max(0.01f, root / 100f) * MathF.Max(0.01f, 1f + radius / 100f)));
            float reach = MathF.Floor(MathF.Max(1f, 100f + placement) * (explosives >= 15 ? 108f : 90f) / 100f);
            return new(blast, reach);
        }
    }
    internal sealed record RouteSite(SiteFrame Remnants, Detonator Site, WireGrid Wire, ExpeditionWireRouter.Terrain Terrain,
        long DataAddress, RouteRange Range, ImmutableArray<Vector2> Sites, ImmutableArray<SystemDrawingRectangle> PlacementVolumes = default,
        long AreaHash = 0, int? DetonatorQuarterTurns = null)
    {
        internal bool IsOutsidePlacementExclusions(Vector2 point)
            => !ExpeditionPlacementVolumes.InsideDetonatorFootprint(point - Site.Grid, DetonatorQuarterTurns)
                && (PlacementVolumes.IsDefaultOrEmpty || !PlacementVolumes.Any(zone => zone.Contains((int)point.X, (int)point.Y)));
    }
    internal sealed record WireGrid(int Width, int Height, int OriginX, int OriginY, ImmutableArray<byte> Cells)
    {
        internal static WireGrid? Create(int width, int height, int originX, int originY, byte[]? cells)
            => width > 0 && height > 0 && originX >= 0 && originY >= 0 && (long)width * height <= 1 << 22
                && cells != null && cells.Length == (long)width * height
                ? new(width, height, originX, originY, ImmutableArray.CreateRange(cells)) : null;

        internal byte? MaskAt(int x, int y)
        {
            return TryCell(x, y, out int cell) ? Cells[cell] : null;
        }

        internal bool TryCell(int x, int y, out int cell)
        {
            long cx = 2L * (x - OriginX * 23L + 5) / 23;
            long cy = 2L * (y - OriginY * 23L + 5) / 23;
            bool valid = x >= 0 && y >= 0 && cx >= 0 && cy >= 0 && cx < Width && cy < Height;
            cell = valid ? (int)(cy * Width + cx) : -1;
            return valid;
        }
    }
    private readonly OverlaySnapshot<Frame> _frame = new();
    private long _windowOpenRevision;
    private readonly OverlaySnapshot<GroundFrame> _ground = new();
    private readonly OverlaySnapshot<SiteFrame> _site = new();
    private readonly Lock _siteGate = new();
    private sealed record DetonatedSites(int Area, ImmutableDictionary<Vector2, ImmutableArray<Vector2>> Sites, bool Grand);
    private DetonatedSites? _detonated;
    private ((int Area, long Data, Vector2 Grid, int Width, int Height, int X, int Y) Key, ImmutableArray<SystemDrawingRectangle> Zones) _placementVolumes;
    private readonly ExpeditionRemnantOfferReader _remnants = new();
    private PricingSnapshot? _uniqueMarket;
    private Dictionary<string, (decimal Min, decimal Max)> _uniqueRanges = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<(Row Row, RectangleF Rect, int Index)> _visible = [];

    public string Name => "Expedition prices";
    public RenderSection Section => RenderSection.GroundPriceOverlay;
    public OverlayRefreshPolicy RefreshPolicy => OverlayRefreshPolicy.Throttled(100);
    public TimingChannel? RefreshTimingChannel => null;
    public ProcessingSection ProcessingSection => ProcessingSection.GroundPrices;

    public bool IsEnabled(ClickItSettings settings)
        => settings.Pricing.ExpeditionShowPriceOverlay
            && (settings.ExpeditionPriceInWindow.Value || settings.ExpeditionPriceOnMinimap.Value || settings.ExpeditionPriceOnRemnants.Value);

    internal static bool ShouldReadWindowPrices(ClickItSettings settings)
        => settings.Pricing.ExpeditionShowPriceOverlay && settings.ExpeditionPriceInWindow.Value
            || settings.ClickExpeditionRemnants.Value && settings.ClickExpeditionMostValuableRemnantOption.Value;

    public void Refresh(OverlayRefreshContext ctx)
    {
        PricingPreferences preferences = ctx.Settings.Pricing;
        bool readGround = preferences.ExpeditionShowPriceOverlay && ctx.Settings.ExpeditionPriceOnRemnants.Value
            || ctx.Settings.ClickExpeditionRemnants.Value;
        bool readSite = preferences.ExpeditionPlanValuableRoute || CanTrackRemnantsForWalking(ctx.Settings)
            || preferences.ExpeditionShowPriceOverlay && ctx.Settings.ExpeditionPriceOnMinimap.Value;
        bool readWindow = ShouldReadWindowPrices(ctx.Settings);
        if (!readGround && !readSite && !readWindow)
        {
            _frame.Replace(null!);
            _ground.Replace(null!);
            _site.Replace(null!);
            return;
        }

        PricingSnapshot? market = ctx.Settings.TransientState.PricingSnapshot?.Invoke()
            .GetSelectedSnapshot(preferences, PricingHost.PoE2);
        if (market == null || ctx.GameController == null)
        {
            _frame.Replace(null!);
            if (ctx.GameController != null && ctx.Settings.ClickExpeditionRemnants.Value && !ctx.Settings.ClickExpeditionMostValuableRemnantOption.Value)
                RefreshRemnants(ctx, preferences, null);
            else
                _ground.Replace(null!);
            if (ctx.GameController == null)
                _site.Replace(null!);
            else if (_site.Current is { } previous)
                _site.Replace(previous with { AllTrackedRead = false });
            return;
        }

        if (readGround)
            RefreshRemnants(ctx, preferences, market);
        else
            _ground.Replace(null!);
        if (readSite)
            RefreshSiteRemnants(ctx, preferences, market);
        else
            _site.Replace(null!);

        if (!readWindow)
        {
            _frame.Replace(null!);
            return;
        }

        try
        {
            int area = EntityEventHub.Instance.AreaRevision;
            var window = ctx.GameController.IngameState.IngameUi.Expedition2Window;
            if (window == null || !window.IsVisible || !window.IsValid || window.Address == 0)
            {
                if (_frame.Current != null && window is { IsValid: true, IsVisible: false })
                    _windowOpenRevision++;
                _frame.Replace(null!);
                return;
            }
            var options = window.Options;
            if (options == null || options.Count == 0 || options.Count > 512)
                return;

            if (!ReferenceEquals(_uniqueMarket, market))
            {
                _uniqueRanges = UniqueRewardRanges(market.ExpeditionUniqueRows.IsEmpty ? market.DisplayRows : market.ExpeditionUniqueRows);
                _uniqueMarket = market;
            }
            List<Row> rows = [];
            List<bool> uniqueRows = [];
            Element? viewport = null;
            foreach (var option in options)
            {
                if (option == null || option.Address == 0 || !option.IsValid)
                    continue;
                viewport ??= FindViewport(option);
                var recipe = option.Recipe;
                var reward = recipe?.Reward;
                string? name = reward?.BaseName;
                string? uniqueType = UniqueRewardType(name) ?? UniqueRewardType(recipe?.Description);
                bool unique = uniqueType != null;
                int quantity = SystemMath.Max(1, recipe?.RewardCount ?? 1);
                decimal? price = reward == null ? null : Quote(market, name, reward.Metadata, quantity);
                string text = price.HasValue ? FormatPrice(price.Value, market.Rates, preferences) : "?";
                if (uniqueType != null && _uniqueRanges.TryGetValue(uniqueType, out var range))
                {
                    price = range.Max * quantity;
                    text = $"{FormatPrice(range.Min * quantity, market.Rates, preferences)} - {FormatPrice(price.Value, market.Rates, preferences)}";
                }
                rows.Add(new(option, option.Address, recipe?.Id, price, text));
                uniqueRows.Add(unique);
            }
            if (rows.Count == 0 || area != EntityEventHub.Instance.AreaRevision)
                return;
            _frame.Replace(new(area, Environment.TickCount64, preferences, market,
                window, window.Address, viewport ?? window, rows.ToArray(), BestRewardIndex(rows, uniqueRows), _windowOpenRevision));
        }
        catch
        {
            // A window or recipe can disappear while its remote data is read.
        }
    }

    private void RefreshRemnants(OverlayRefreshContext ctx, PricingPreferences preferences, PricingSnapshot? market)
    {
        if (ctx.Labels == null || ctx.GameController == null)
        {
            _ground.Replace(null!);
            return;
        }
        try
        {
            int area = EntityEventHub.Instance.AreaRevision;
            List<Remnant> entries = [];
            for (int i = 0; i < ctx.Labels.Count; i++)
            {
                try
                {
                    LabelOnGround label = ctx.Labels[i];
                    if (!DynamicAccess.TryGetLabelItemOnGround(label, out Entity? entity) || entity == null
                        || entity.Path?.StartsWith(EntityEventHub.ExpeditionRemnantPath, StringComparison.OrdinalIgnoreCase) != true
                        || GetVisibleLabelElement(label) is not { } element)
                        continue;
                    ExpeditionRemnantOfferPolicy.Offer? best = null;
                    bool hasSelection = false;
                    ExpeditionRemnantOfferPolicy.Shape shape = default;
                    if (market == null || !_remnants.TryRead(ctx.GameController, entity, market, out best, out hasSelection, out shape))
                    {
                        if (ctx.Settings.ClickExpeditionMostValuableRemnantOption.Value
                            || !ExpeditionRemnantOfferReader.TryReadUnselectedShape(ctx.GameController, entity, out shape))
                            continue;
                        best = null;
                        hasSelection = false;
                    }
                    string text = best is { } offer
                        ? $"{(offer.Quantity > 1 ? $"{offer.Quantity}x " : string.Empty)}{offer.Name}  {FormatPrice(offer.Price, market!.Rates, preferences)}"
                        : "Skill Reward";
                    Color color = best is { } priced
                        ? PriceCurrencyMath.GoodValueColor(priced.Price, preferences.ExpeditionGoodValue, preferences, market!.Rates, true) : Color.Red;
                    entries.Add(new(label, element.Address, entity, entity.Address, entity.Id, shape, best, hasSelection, text, color));
                }
                catch
                {
                    // A single stale label must not hide other remnants.
                }
            }
            if (area == EntityEventHub.Instance.AreaRevision)
                _ground.Replace(new(area, Environment.TickCount64, preferences, market, entries.ToArray()));
        }
        catch
        {
            // Keep the last short-lived snapshot if an entity or area changes during the scan.
        }
    }

    private void RefreshSiteRemnants(OverlayRefreshContext ctx, PricingPreferences preferences, PricingSnapshot market)
    {
        if (ctx.GameController == null || !preferences.ExpeditionPlanValuableRoute && !CanTrackRemnantsForWalking(ctx.Settings)
            && !IsMapVisible(ctx.GameController))
        {
            _site.Replace(null!);
            return;
        }
        try
        {
            EntityEventHub.Instance.EnsureSubscribed(ctx.GameController);
            EntityEventHub.Instance.Reseed();
            int area = EntityEventHub.Instance.AreaRevision;
            long reseed = EntityEventHub.Instance.RetainedReseedStamp;
            long remnantRevision = EntityEventHub.Instance.ExpeditionRemnantRevision;
            Vector2? observer = preferences.ExpeditionPlanValuableRoute ? ReadObserver(ctx.GameController) : null;
            List<Entity> entities = EntityEventHub.Instance.ExpeditionRemnants.Snapshot();
            List<SiteRemnant> entries = [];
            bool complete = entities.Count <= 512;
            for (int i = 0; i < entities.Count && i < 512; i++)
            {
                try
                {
                    Entity entity = entities[i];
                    if (!_remnants.TryRead(ctx.GameController, entity, market, out var best, out bool selected, out var shape))
                    {
                        complete = false;
                        continue;
                    }
                    Vector2 grid = entity.GridPos;
                    if (!float.IsFinite(grid.X) || !float.IsFinite(grid.Y) || grid == Vector2.Zero)
                    {
                        complete = false;
                        continue;
                    }
                    string text = best is { } offer ? FormatPrice(offer.Price, market.Rates, preferences) : string.Empty;
                    Color color = best is { } priced
                        ? PriceCurrencyMath.GoodValueColor(priced.Price, preferences.ExpeditionGoodValue, preferences, market.Rates, true) : Color.Red;
                    entries.Add(new(entity, entity.Address, entity.Id, grid, shape, best, selected, HasVisibleMapIcon(entity), text, color));
                }
                catch
                {
                    complete = false;
                    // One streamed-out remnant does not prevent the others from being shown.
                }
            }
            Vector2? after = observer.HasValue ? ReadObserver(ctx.GameController) : null;
            if (!after.HasValue || Vector2.DistanceSquared(observer!.Value, after.Value) > 1f)
                observer = null;
            if (reseed != EntityEventHub.Instance.RetainedReseedStamp)
                reseed = 0;
            if (remnantRevision != EntityEventHub.Instance.ExpeditionRemnantRevision)
                complete = false;
            var beforeMerge = Volatile.Read(ref _detonated);
            SiteRemnant[]? remembered = MergeRemembered(_site.Current, area, market, entries, _remnants.RecipesForArea(area),
                beforeMerge?.Area == area ? beforeMerge.Sites : null, beforeMerge?.Area == area && beforeMerge.Grand);
            lock (_siteGate)
            {
                if (area != EntityEventHub.Instance.AreaRevision)
                    return;
                if (remembered == null)
                {
                    if (_site.Current is { } previous)
                        _site.Replace(previous with { AllTrackedRead = false });
                    return;
                }
                if (_detonated is { } detonated && detonated.Area == area && !ReferenceEquals(detonated, beforeMerge))
                    remembered = remembered.Where(remnant => !IsDetonatedRemnant(remnant, detonated.Sites, detonated.Grand)).ToArray();
                _site.Replace(new(area, Environment.TickCount64, preferences, market, complete && remembered.Length <= 512,
                    remembered, observer, reseed, remnantRevision));
            }
        }
        catch
        {
            // Keep map labels briefly, but do not treat an interrupted scan as complete for routing.
            lock (_siteGate)
                if (_site.Current is { } previous)
                    _site.Replace(previous with { AllTrackedRead = false });
        }
    }

    private static bool CanTrackRemnantsForWalking(ClickItSettings settings)
        => settings.ClickExpeditionRemnants.Value && settings.ClickExpeditionPathfindToRemnants.Value;

    internal static SiteRemnant[]? MergeRemembered(SiteFrame? previous, int area, PricingSnapshot market, List<SiteRemnant> loaded,
        IReadOnlyList<ExpeditionRemnantOfferPolicy.Recipe>? recipes, ImmutableDictionary<Vector2, ImmutableArray<Vector2>>? detonated = null,
        bool grand = false)
    {
        if (detonated != null)
            loaded.RemoveAll(remnant => IsDetonatedRemnant(remnant, detonated, grand));
        if (previous == null || previous.Area != area)
            return loaded.ToArray();
        var positions = loaded.Select(entry => entry.Grid).ToHashSet();
        foreach (SiteRemnant entry in previous.Remnants)
        {
            if (loaded.Count > 512)
                break;
            if ((detonated == null || !IsDetonatedRemnant(entry, detonated, grand)) && positions.Add(entry.Grid))
            {
                var offer = entry.Offer;
                if (!ReferenceEquals(previous.Market, market) && !ExpeditionRemnantOfferPolicy.TryBest(entry.Shape, recipes,
                    (name, metadata, quantity) => Quote(market, name, metadata, quantity), out offer))
                    return null;
                loaded.Add(entry with { Entity = null!, MapIconVisible = false, Loaded = false, Offer = offer });
            }
        }
        return loaded.ToArray();
    }

    private static bool IsDetonatedRemnant(SiteRemnant remnant, ImmutableDictionary<Vector2, ImmutableArray<Vector2>> sites, bool grand)
        => grand || sites.Any(site => Vector2.DistanceSquared(remnant.Grid, site.Key) <= RegularSiteReachSquared
            && BelongsToSite(remnant.Grid, site.Key, site.Value));

    internal bool IsDetonatedSite(int area, Vector2 grid)
        => Volatile.Read(ref _detonated) is { } detonated && detonated.Area == area && detonated.Sites.ContainsKey(grid);

    internal IEnumerable<Vector2> DetonatedSitePositions(int area)
        => Volatile.Read(ref _detonated) is { } detonated && detonated.Area == area ? detonated.Sites.Keys : [];

    internal bool ConfirmDetonatedSite(RouteSite site, bool activated)
    {
        if (!activated)
            return false;
        lock (_siteGate)
        {
            int area = EntityEventHub.Instance.AreaRevision;
            if (site.Remnants.Area != area)
                return false;
            if (IsDetonatedSite(area, site.Site.Grid))
                return true;
            var sites = _detonated is { } detonated && detonated.Area == area
                ? detonated.Sites : ImmutableDictionary<Vector2, ImmutableArray<Vector2>>.Empty;
            sites = sites.SetItem(site.Site.Grid, site.Sites);
            bool grand = site.Site.Remaining + site.Site.Placed.Length >= 15 || _detonated is { Grand: true } previous && previous.Area == area;
            Volatile.Write(ref _detonated, new(area, sites, grand));
            if (_site.Current is { } current && current.Area == area)
                _site.Replace(current with { Remnants = current.Remnants.Where(remnant => !IsDetonatedRemnant(remnant, sites, grand)).ToArray() });
            return true;
        }
    }

    private static Vector2? ReadObserver(GameController controller)
    {
        try
        {
            Entity? player = controller.Player;
            Vector2 grid = player?.GridPos ?? Vector2.Zero;
            return player?.IsValid == true && grid != Vector2.Zero && grid.X >= 0 && grid.Y >= 0
                && float.IsFinite(grid.X) && float.IsFinite(grid.Y) ? grid : null;
        }
        catch { return null; }
    }

    private static bool IsMapVisible(GameController controller)
    {
        try
        {
            var map = controller.IngameState?.IngameUi?.Map;
            if (map == null)
                return false;
            try
            {
                if (map.SmallMiniMap.IsValid && map.SmallMiniMap.IsVisibleLocal)
                    return true;
            }
            catch { }
            try { return map.LargeMap.IsValid && map.LargeMap.IsVisibleLocal; }
            catch { return false; }
        }
        catch { return false; }
    }

    private static bool HasVisibleMapIcon(Entity entity)
    {
        try
        {
            MinimapIcon? icon = entity.GetComponent<MinimapIcon>();
            return IsMapIconVisible(icon?.IsVisible, icon?.IsHide);
        }
        catch { return false; }
    }

    internal static bool IsMapIconVisible(bool? visible, bool? hidden) => visible == true && hidden == false;

    internal static string FormatPrice(decimal price, PriceRates rates, string structure)
        => price >= 1m ? PriceCurrencyMath.FormatAmount(price, "div") : PriceCurrencyMath.FormatPrice(price, rates, structure, true);

    internal static string FormatPrice(decimal price, PriceRates rates, PricingPreferences preferences)
        => FormatPrice(price, rates, PriceCurrencyMath.OverlayStructure(preferences.ExpeditionGoodValue, preferences.PoE2Structure));

    internal GroundFrame? CaptureGround(ClickItSettings settings)
    {
        GroundFrame? frame = _ground.Current;
        return frame != null && frame.Area == EntityEventHub.Instance.AreaRevision && Environment.TickCount64 - frame.At <= 500
            && frame.Preferences == settings.Pricing
            && ReferenceEquals(frame.Market, settings.TransientState.PricingSnapshot?.Invoke().GetSelectedSnapshot(settings.Pricing, PricingHost.PoE2))
            ? frame : null;
    }

    internal SiteFrame? CaptureSite(ClickItSettings settings)
    {
        SiteFrame? frame = _site.Current;
        return frame != null && frame.IsCurrent(EntityEventHub.Instance.AreaRevision, Environment.TickCount64, settings.Pricing,
            settings.TransientState.PricingSnapshot?.Invoke().GetSelectedSnapshot(settings.Pricing, PricingHost.PoE2))
            ? frame : null;
    }

    internal RouteSite? CaptureRouteSite(SiteFrame frame, ClickItSettings settings, GameController controller, out string status)
    {
        status = "Waiting for the live Expedition detonator and explosive chain.";
        try
        {
            var info = controller.IngameState.IngameUi.ExpeditionDetonatorElement?.Info;
            if (info == null || info.Address == 0)
                return null;
            var grid = info.DetonatorGridPosition;
            var last = info.LastExplosivePosition;
            var positions = info.PlacedExplosiveGridPositions;
            if (positions == null || positions.Length > 512)
                return null;
            Vector2[] placed = positions.Select(point => new Vector2(point.X, point.Y)).ToArray();
            int count = info.PlacedExplosiveCount;
            Detonator? site = Detonator.Create(info.Address, new Vector2(grid.X, grid.Y),
                info.TotalExplosiveCount, info.RemainingExplosiveCount, new Vector2(last.X, last.Y), placed);
            if (site == null || count != placed.Length || IsDetonatedSite(frame.Area, site.Grid))
                return null;
            status = "Waiting for the Expedition encounter list to match the detonator.";
            ImmutableArray<Vector2> sites = ReadSites(info, site);
            if (sites.IsDefault)
                return null;
            status = "Unable to read the Expedition wire grid at the detonator. The custom offsets may be stale.";
            WireGrid? wire = ReadWireGrid(controller, info.Address);
            if (wire == null || !wire.TryCell(grid.X, grid.Y, out _))
                return null;
            status = "Waiting for the Expedition terrain and map stats.";
            var data = controller.IngameState.Data;
            if (data == null || data.Address == 0 || ReadRouteRange(controller, site.Remaining + count) is not { } range
                || ExpeditionWireRouter.Terrain.Create(data.RawPathfindingData) is not { } terrain)
                return null;
            long dataAddress = data.Address;
            var volumeKey = (frame.Area, dataAddress, site.Grid, wire.Width, wire.Height, wire.OriginX, wire.OriginY);
            if (_placementVolumes.Key != volumeKey || _placementVolumes.Zones.IsDefault)
                _placementVolumes = (volumeKey, ExpeditionPlacementVolumes.Read(controller, info.Address, wire));
            var live = controller.IngameState.IngameUi.ExpeditionDetonatorElement?.Info;
            status = "The Expedition inputs changed during route capture.";
            if (controller.IngameState.Data?.Address != dataAddress
                || !site.MatchesPlaced(live) || live.RemainingExplosiveCount != site.Remaining
                || live.TotalExplosiveCount != site.Remaining + count || !live.LastExplosivePosition.Equals(last)
                || !ReadSites(live, site).SequenceEqual(sites)
                || ReadRouteRange(controller, site.Remaining + count) != range || !ReferenceEquals(CaptureSite(settings), frame))
                return null;
            AreaUiSnapshotReader.TryReadCurrentAreaHash(controller, out long areaHash);
            status = _placementVolumes.Zones.IsDefault
                ? "Planning the Expedition route. The optional no-placement volumes could not be read."
                : "Planning the Expedition route.";
            return new(frame, site, wire, terrain, dataAddress, range, sites, _placementVolumes.Zones, areaHash,
                ExpeditionPlacementVolumes.ReadDetonatorQuarterTurns(site.Grid));
        }
        catch { return null; }
    }

    // This is a proposed chain; the placement indicator must still confirm each landing.
    internal static ExpeditionValuableRoutePlanner.Plan? PlanValuableRemnants(RouteSite capture, CancellationToken cancellation)
    {
        if (cancellation.IsCancellationRequested)
            return null;
        decimal? threshold = PriceCurrencyMath.GoodValueThreshold(capture.Remnants.Preferences.ExpeditionGoodValue,
            capture.Remnants.Preferences, capture.Remnants.Market.Rates, true);
        if (!threshold.HasValue)
            return null;
        var targets = capture.Remnants.Remnants.Where(remnant => remnant.Offer.HasValue && BelongsToSite(remnant.Grid, capture.Site.Grid, capture.Sites))
            .Select(remnant => new ExpeditionValuableRoutePlanner.Target(remnant.EntityId, remnant.Grid, remnant.Offer!.Value.Price)).ToArray();
        ExpeditionWireRouter router = new(capture.Wire, capture.Terrain);
        bool CanPlace(Vector2 point) => capture.IsOutsidePlacementExclusions(point)
            && capture.Terrain.Clear((int)point.X, (int)point.Y) && capture.Wire.MaskAt((int)point.X, (int)point.Y) is > 0;
        return ExpeditionValuableRoutePlanner.Find(capture.Site.Grid, capture.Site.Placed, targets, threshold.Value,
            capture.Range.Blast, capture.Range.Reach, capture.Site.Remaining, CanPlace,
            (from, to) => router.CanReach(from, to, capture.Range.Reach), cancellation);
    }

    internal bool IsRouteSiteCurrent(RouteSite capture, ClickItSettings settings, GameController controller)
    {
        if (IsDetonatedSite(capture.Remnants.Area, capture.Site.Grid))
            return false;
        try
        {
            SiteFrame? current = CaptureSite(settings);
            var info = controller.IngameState.IngameUi.ExpeditionDetonatorElement?.Info;
            if (current == null || !current.AllTrackedRead
                || current.Area != capture.Remnants.Area || current.Preferences != capture.Remnants.Preferences
                || !ReferenceEquals(current.Market, capture.Remnants.Market)
                || current.Remnants.Length != capture.Remnants.Remnants.Length || controller.IngameState.Data?.Address != capture.DataAddress
                || !capture.Site.MatchesPlaced(info) || info.RemainingExplosiveCount != capture.Site.Remaining
                || info.TotalExplosiveCount != capture.Site.Remaining + capture.Site.Placed.Length
                || ReadRouteRange(controller, info.TotalExplosiveCount) != capture.Range
                || !ReadSites(info, capture.Site).SequenceEqual(capture.Sites))
                return false;
            return SameRouteRemnants(capture.Remnants.Remnants, current.Remnants);
        }
        catch { return false; }
    }

    internal static bool SameRouteRemnants(SiteRemnant[] previous, SiteRemnant[] current)
    {
        if (ReferenceEquals(previous, current))
            return true;
        if (previous.Length != current.Length)
            return false;
        for (int i = 0; i < previous.Length; i++)
        {
            if (previous[i].EntityId == current[i].EntityId)
            {
                if (!SameRouteRemnant(previous[i], current[i]))
                    return false;
                continue;
            }
            var byId = current.ToDictionary(remnant => remnant.EntityId);
            foreach (SiteRemnant remnant in previous)
                if (!byId.TryGetValue(remnant.EntityId, out SiteRemnant live) || !SameRouteRemnant(remnant, live))
                    return false;
            return true;
        }
        return true;
    }

    internal static bool SameRouteRemnant(SiteRemnant first, SiteRemnant second)
        => first.Address == second.Address && first.EntityId == second.EntityId && first.Grid == second.Grid
            && first.Shape == second.Shape && first.Offer == second.Offer && first.HasSelection == second.HasSelection
            && first.Loaded == second.Loaded;

    internal static bool BelongsToSite(Vector2 point, Vector2 site, ImmutableArray<Vector2> sites)
    {
        float distance = Vector2.DistanceSquared(point, site);
        return float.IsFinite(distance) && sites.Contains(site)
            && sites.All(other => other == site || Vector2.DistanceSquared(point, other) > distance);
    }

    private static ImmutableArray<Vector2> ReadSites(ExpeditionDetonatorInfo info, Detonator site)
    {
        var encounters = info.Encounters;
        if (encounters == null || encounters.Count is < 1 or > 512)
            return default;
        List<Vector2> sites = [];
        bool matched = false;
        foreach (var encounter in encounters)
        {
            var at = encounter.DetonatorGridPosition;
            Vector2 point = new(at.X, at.Y);
            if (point == Vector2.Zero || point.X < 0 || point.Y < 0 || sites.Contains(point))
                return default;
            sites.Add(point);
            if (point == site.Grid)
            {
                if (encounter.TotalExplosiveCount != site.Remaining + site.Placed.Length
                    || encounter.PlacedExplosiveCount != site.Placed.Length)
                    return default;
                matched = true;
            }
        }
        return matched ? [.. sites.OrderBy(point => point.X).ThenBy(point => point.Y)] : default;
    }

    private static RouteRange? ReadRouteRange(GameController controller, int explosives)
    {
        var stats = controller.IngameState.Data.MapStatsVisible;
        if (stats == null)
            return null;
        return RouteRange.Calculate(explosives,
            stats.TryGetValue(GameStat.MapExpeditionExplosionAreaOfEffectPct, out var area) ? area : 0,
            stats.TryGetValue(GameStat.MapExpeditionExplosionRadiusPct, out var radius) ? radius : 0,
            stats.TryGetValue(GameStat.MapExpeditionMaximumPlacementDistancePct, out var placement) ? placement : 0);
    }

    private static WireGrid? ReadWireGrid(GameController controller, long infoAddress)
    {
        byte[] first = controller.Memory.ReadBytes(infoAddress + ExpeditionOffsets.ExpeditionRouting, sizeof(long));
        if (first == null || first.Length != sizeof(long) || BitConverter.ToInt64(first) <= ExpeditionOffsets.Lowest)
            return null;
        long holderAddress = BitConverter.ToInt64(first);
        byte[] second = controller.Memory.ReadBytes(holderAddress + ExpeditionOffsets.RoutingGrid, sizeof(long));
        if (second == null || second.Length != sizeof(long) || BitConverter.ToInt64(second) <= ExpeditionOffsets.Lowest)
            return null;
        long address = BitConverter.ToInt64(second);
        byte[] header = controller.Memory.ReadBytes(address, 16);
        if (header == null || header.Length != 16)
            return null;
        int width = BitConverter.ToUInt16(header, 0), height = BitConverter.ToUInt16(header, 2);
        int originX = BitConverter.ToUInt16(header, 4), originY = BitConverter.ToUInt16(header, 6);
        long body = BitConverter.ToInt64(header, 8), length = (long)width * height;
        if (width == 0 || height == 0 || length > 1 << 22 || body <= ExpeditionOffsets.Lowest)
            return null;
        byte[] cells = controller.Memory.ReadBytes(body, (int)length);
        if (!first.SequenceEqual(controller.Memory.ReadBytes(infoAddress + ExpeditionOffsets.ExpeditionRouting, sizeof(long)))
            || !second.SequenceEqual(controller.Memory.ReadBytes(holderAddress + ExpeditionOffsets.RoutingGrid, sizeof(long)))
            || !header.SequenceEqual(controller.Memory.ReadBytes(address, 16)))
            return null;
        return WireGrid.Create(width, height, originX, originY, cells);
    }

    internal Frame? CaptureWindow(ClickItSettings settings)
    {
        Frame? frame = _frame.Current;
        return frame != null && frame.Area == EntityEventHub.Instance.AreaRevision && Environment.TickCount64 - frame.At <= 300
            && frame.Preferences == settings.Pricing
            && ReferenceEquals(frame.Market, settings.TransientState.PricingSnapshot?.Invoke().GetSelectedSnapshot(settings.Pricing, PricingHost.PoE2))
            ? frame : null;
    }

    private static Element? GetVisibleLabelElement(LabelOnGround label)
        => DynamicAccess.TryReadBool(label, DynamicAccessProfiles.IsVisible, out bool visible) && visible
            && DynamicAccess.TryGetDynamicValue(label, DynamicAccessProfiles.Label, out object? raw)
            && raw is Element { Address: not 0, IsValid: true } element ? element : null;

    internal static decimal? Quote(PricingSnapshot market, string? name, string? metadata, int count)
    {
        if (string.IsNullOrWhiteSpace(name) || count <= 0)
            return null;
        string? variant = market.Market.Provider == PricingProvider.Poe2Scout ? metadata : null;
        if (market.Market.Provider == PricingProvider.Poe2Scout && !MarketItemKey.IsItemMetadata(variant))
            return market.Quote(MarketItemKey.Create(MarketItemKind.Essence, name), count);
        decimal? result = null;
        foreach (MarketItemKind kind in new[] { MarketItemKind.Currency, MarketItemKind.Essence, MarketItemKind.Item })
        {
            decimal? quote = market.Quote(MarketItemKey.Create(kind, name, variant), count);
            if (!quote.HasValue && kind == MarketItemKind.Essence && variant != null)
                quote = market.Quote(MarketItemKey.Create(kind, name), count);
            if (quote.HasValue && result.HasValue && quote != result)
                return null;
            result ??= quote;
        }
        return result;
    }

    internal static Dictionary<string, (decimal Min, decimal Max)> UniqueRewardRanges(ImmutableArray<PricingDisplayRow> rows)
    {
        Dictionary<string, (decimal Min, decimal Max)> ranges = new(StringComparer.OrdinalIgnoreCase);
        string[] accessories = ["Ring", "Belt", "Amulet"];
        string[] categories = ["Weapon", "Armour", "Flask", "Charm", "Jewel", "Tablet"];
        foreach (PricingDisplayRow row in rows)
        {
            if (row.DivinePrice is not > 0m || !(row.Category.StartsWith("stash:Unique", StringComparison.OrdinalIgnoreCase)
                || row.Category.StartsWith("Uniques:", StringComparison.OrdinalIgnoreCase)))
                continue;
            decimal price = row.DivinePrice.Value;
            void Add(string key)
            {
                ranges[key] = ranges.TryGetValue(key, out var range)
                    ? (SystemMath.Min(range.Min, price), SystemMath.Max(range.Max, price)) : (price, price);
            }
            bool accessory = row.Category.Equals("stash:UniqueAccessories", StringComparison.OrdinalIgnoreCase)
                || row.Category.Equals("Uniques:accessory", StringComparison.OrdinalIgnoreCase);
            foreach (string type in accessories)
                if ((accessory && row.Variant.Contains(type, StringComparison.OrdinalIgnoreCase))
                    || row.Category.Equals("Uniques:" + type, StringComparison.OrdinalIgnoreCase)
                    || row.Category.Equals("Uniques:" + type + "s", StringComparison.OrdinalIgnoreCase))
                { Add(type); Add("Jewellery"); }
            foreach (string type in categories)
                if (row.Category.Equals("stash:Unique" + type + "s", StringComparison.OrdinalIgnoreCase)
                    || row.Category.Equals("Uniques:" + type, StringComparison.OrdinalIgnoreCase)
                    || row.Category.Equals("Uniques:" + type + "s", StringComparison.OrdinalIgnoreCase))
                    Add(type);
        }
        return ranges;
    }

    internal static string? UniqueRewardType(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        name = name.Trim();
        const string markup = "[Rarity|Unique] ";
        string? type = name.StartsWith(markup, StringComparison.OrdinalIgnoreCase) ? name[markup.Length..].Trim()
            : name.StartsWith("Unique ", StringComparison.OrdinalIgnoreCase) ? name[7..].Trim() : null;
        return string.IsNullOrWhiteSpace(type) ? null : type;
    }

    internal static int BestIndex(IEnumerable<decimal?> prices)
    {
        decimal? best = null;
        int bestIndex = -1;
        int index = 0;
        foreach (decimal? price in prices)
        {
            if (price.HasValue && (!best.HasValue || price.Value > best.Value))
            {
                best = price;
                bestIndex = index;
            }
            index++;
        }
        return bestIndex;
    }

    internal static int BestRewardIndex(IReadOnlyList<Row> rows, IReadOnlyList<bool> uniqueRows)
    {
        bool onlyUniques = uniqueRows.All(static unique => unique);
        return BestIndex(rows.Select((row, index) => onlyUniques || !uniqueRows[index] ? row.Price : null));
    }

    internal static bool IsInsideViewport(RectangleF row, RectangleF viewport)
        => float.IsFinite(row.Left) && float.IsFinite(row.Top) && float.IsFinite(row.Right) && float.IsFinite(row.Bottom)
            && float.IsFinite(viewport.Left) && float.IsFinite(viewport.Top) && float.IsFinite(viewport.Right) && float.IsFinite(viewport.Bottom)
            && row.Width > 0f && row.Height > 0f && viewport.Width > 0f && viewport.Height > 0f
            && row.Left >= viewport.Left && row.Right <= viewport.Right && row.Top >= viewport.Top && row.Bottom <= viewport.Bottom;

    private static Element? FindViewport(Element option)
    {
        Element? current = option.Parent;
        RectangleF inner = option.GetClientRect();
        for (int depth = 0; depth < 8 && current != null; depth++)
        {
            RectangleF rect = current.GetClientRect();
            if (rect.Height > 0 && inner.Height > 0 && rect.Height + 1 < inner.Height)
                return current;
            if (rect.Height > 0)
                inner = rect;
            current = current.Parent;
        }
        return null;
    }

    public void Draw(OverlayRenderContext ctx)
    {
        PriceOverlayOcclusion? occlusion = ctx.DrawQueue.PriceOcclusion;
        if (!ctx.Settings.Pricing.ExpeditionShowPriceOverlay || occlusion?.HideAll == true)
            return;
        if (ctx.Settings.ExpeditionPriceOnRemnants.Value)
            DrawRemnants(ctx);
        if (ctx.Settings.ExpeditionPriceOnMinimap.Value)
            DrawMapRemnants(ctx);
        if (!ctx.Settings.ExpeditionPriceInWindow.Value || CaptureWindow(ctx.Settings) is not { } frame)
            return;
        try
        {
            if (!frame.Window.IsValid || !frame.Window.IsVisible || frame.Window.Address != frame.WindowAddress
                || !LabelGeometry.TryGetElementRectOnScreen(frame.Viewport, ctx.WindowArea, out RectangleF view))
                return;
            _visible.Clear();
            decimal? min = null;
            decimal? max = null;
            for (int index = 0; index < frame.Rows.Length; index++)
            {
                Row row = frame.Rows[index];
                if (!row.Element.IsValid || row.Element.Address != row.Address
                    || !LabelGeometry.TryGetElementRectOnScreen(row.Element, ctx.WindowArea, out RectangleF rect)
                    || !IsInsideViewport(rect, view))
                    continue;
                _visible.Add((row, rect, index));
                if (row.Price is decimal value)
                {
                    min = min.HasValue ? SystemMath.Min(min.Value, value) : value;
                    max = max.HasValue ? SystemMath.Max(max.Value, value) : value;
                }
            }
            foreach ((Row row, RectangleF rect, int index) in _visible)
            {
                Color color = row.Price is decimal price ? PriceCurrencyMath.Gradient(price, min!.Value, max!.Value) : Color.FromArgb(255, 255, 72, 72);
                if (index == frame.BestIndex && occlusion?.Covers(rect, padding: 3f) != true)
                    ctx.DrawQueue.EnqueueFrame(rect, Color.LawnGreen, 3);
                ctx.DrawQueue.EnqueueScaledText(row.Text, new RectangleF(rect.Right + 4f, rect.Top, 0f, rect.Height),
                    color, 1f, outline: 2, clipAgainstPriceWindows: true);
            }
        }
        catch
        {
            // Ignore a frame if its remote window has closed or changed.
        }
    }

    private void DrawRemnants(OverlayRenderContext ctx)
    {
        if (CaptureGround(ctx.Settings) is not { Market: not null } frame)
            return;
        foreach (Remnant entry in frame.Remnants)
        {
            try
            {
                if (GetVisibleLabelElement(entry.Label) is not { } element || element.Address != entry.LabelAddress
                    || !DynamicAccess.TryGetLabelItemOnGround(entry.Label, out Entity? entity) || entity == null
                    || entity.Address != entry.EntityAddress
                    || !LabelGeometry.TryGetElementRectOnScreen(element, ctx.WindowArea, out RectangleF rect))
                    continue;
                ctx.DrawQueue.EnqueueCenteredTextBox(entry.Text, new Vector2(rect.Center.X, rect.Bottom + 2f), entry.Color, 1f,
                    glow: entry.Offer is { Price: >= 1m }, clipAgainstPriceWindows: true);
            }
            catch
            {
                // A label can disappear between refresh and draw.
            }
        }
    }

    private void DrawMapRemnants(OverlayRenderContext ctx)
    {
        if (ctx.GameController == null || !IsMapVisible(ctx.GameController) || CaptureSite(ctx.Settings) is not { } frame)
            return;
        foreach (SiteRemnant entry in frame.Remnants)
        {
            try
            {
                if (entry.MapIconVisible && entry.Offer is { } offer && entry.Entity.IsValid && entry.Entity.Address == entry.Address)
                    ctx.DrawQueue.EnqueueMapPriceText(entry.Text, entry.Grid, entry.Color, offer.Price >= 1m);
            }
            catch { }
        }
    }
}
