namespace ClickIt.Features.Ritual;

internal sealed class RitualPriceOverlay : IOverlay
{
    internal readonly record struct Sources(PricingSnapshot? Primary, PricingSnapshot? First, PricingSnapshot? Second)
    {
        internal PricingSnapshot? Market => Primary ?? First ?? Second;
        internal PriceRates Rates => new(
            Primary?.Rates.ExaltedPerDivine ?? First?.Rates.ExaltedPerDivine ?? Second?.Rates.ExaltedPerDivine,
            Primary?.Rates.ChaosPerDivine ?? First?.Rates.ChaosPerDivine ?? Second?.Rates.ChaosPerDivine);
        internal bool MatchesLeague(PricingSnapshot snapshot)
            => Market?.Market is { } market && snapshot.Market.Host == market.Host && snapshot.Market.League == market.League;

        internal bool HasNinjaVariantData => HasNinja(Primary) || HasNinja(First) || HasNinja(Second);

        private bool HasNinja(PricingSnapshot? snapshot)
            => snapshot != null && MatchesLeague(snapshot) && IsNinjaUniqueSource(snapshot);

        internal bool CanIgnoreMissingUnique(bool enabled, string? name, string? baseName, (decimal? Price, PricingProvider? Provider) lookup)
            => enabled && lookup is (null, null) && !string.IsNullOrWhiteSpace(name) && !IsSharedUniqueName(name)
                && !string.IsNullOrWhiteSpace(baseName) && HasAllProviders;

        private bool HasAllProviders
            => Primary is { Market.Host: PricingHost.PoE2 } primary && First is { } first && Second is { } second
                && primary.Market.Provider != first.Market.Provider && primary.Market.Provider != second.Market.Provider
                && first.Market.Provider != second.Market.Provider && MatchesLeague(first) && MatchesLeague(second);

        internal bool CanIgnoreMissingItem(bool enabled, string? name, string? metadata, (decimal? Price, PricingProvider? Provider) lookup)
            => enabled && lookup is (null, null) && !string.IsNullOrWhiteSpace(name) && MarketItemKey.IsItemMetadata(metadata)
                && HasAllProviders
                && !HasRelevantPrice(Primary!, name, metadata!) && !HasRelevantPrice(First!, name, metadata!) && !HasRelevantPrice(Second!, name, metadata!);

        private static bool HasRelevantPrice(PricingSnapshot snapshot, string name, string metadata)
            => snapshot.DisplayRows.AsValueEnumerable().Any(row => (row.DivinePrice is > 0m || row.SourcePrice is > 0m)
                && (string.Equals(row.Name, name, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(row.Name, metadata, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(row.Variant, metadata, StringComparison.OrdinalIgnoreCase)));

        internal (decimal? Price, PricingProvider? Provider) QuoteItem(GroundItemPriceFacts facts)
            => Quote(Primary, facts) ?? Quote(First, facts) ?? Quote(Second, facts) ?? default;

        private (decimal? Price, PricingProvider? Provider)? Quote(PricingSnapshot? snapshot, GroundItemPriceFacts facts)
            => snapshot != null && MatchesLeague(snapshot) && GroundItemPricePolicy.Quote(snapshot, facts) is > 0m and var price
                ? (price, snapshot.Market.Provider) : null;
    }
    internal readonly record struct PriceDiagnostic(string? Base, string? Unique, string? RawUnique, string? Artwork, string? Metadata,
        ItemRarity? Rarity, bool? Identified, bool? Corrupted, string Reason, GroundItemPriceFacts? Facts, bool? InsideViewport, bool? VisibleInViewport,
        RectangleF? ItemRect, RectangleF? Viewport);
    internal readonly record struct Offer(NormalInventoryItem Element, long Address, long ItemAddress, int Version, decimal? Price, string? Text,
        Vector2 Position, PriceDiagnostic? Diagnostic = null, bool IgnoreMissingPrice = false,
        RitualSpendingPolicy.Review Pause = RitualSpendingPolicy.Review.None, bool ExcludeFromSpending = false, string? Name = null);
    internal sealed record Frame(int Area, long At, int? Page, PricingPreferences Preferences, Sources Prices,
        RitualWindow Window, long WindowAddress, Offer[] Offers, bool Complete, decimal Minimum, decimal Maximum, HashSet<int>? DeferredReviews = null)
    {
        internal bool NeedsReview(Offer offer) => offer.Pause != RitualSpendingPolicy.Review.None && DeferredReviews?.Contains(offer.Version) != true;
    }
    private sealed record PriceSource(PricingProvider Provider, Dictionary<(string Name, string Base), decimal?> Unique,
        HashSet<string> MissingBases, HashSet<string> QuotedNames, HashSet<(string Name, string Base)> VariablePrices);
    private sealed record Earnings(int Area, long At, string Text);
    private readonly OverlaySnapshot<Frame> _frame = new();
    private readonly OverlaySnapshot<Earnings> _earnings = new();
    private Sources _indexedSources;
    private PriceSource[] _prices = [];
    private GameController? _artController;
    private Dictionary<string, string?>? _uniqueArtwork;
    private long _nextArtRead;
    private long _lastFullRefresh;
    private bool _windowOpen;
    internal Func<bool>? HasPendingStockAction { get; init; }

    public string Name => "Ritual prices";
    public RenderSection Section => RenderSection.GroundPriceOverlay;
    public OverlayRefreshPolicy RefreshPolicy => OverlayRefreshPolicy.DirtyTracked(_windowOpen ? 10 : 100);
    public bool UsesRefreshLabels => false;
    public TimingChannel? RefreshTimingChannel => null;
    public ProcessingSection ProcessingSection => ProcessingSection.GroundPrices;
    public bool IsEnabled(ClickItSettings settings) => settings.Pricing.RitualShowPriceOverlay
        || settings.Pricing.ShowRitualCurrencyMade || settings.Pricing.RitualAutomationEnabled;

    internal void ShowEarnings(int area, decimal value, PriceRates rates)
    {
        if (FormatEarnings(value, rates) is { } text)
            _earnings.Replace(new(area, Environment.TickCount64, text));
    }

    internal static string? FormatEarnings(decimal value, PriceRates rates)
        => value >= 1m ? $"+{PriceCurrencyMath.FormatAmount(value, "div")}"
            : value > 0m && PriceCurrencyMath.FromDivines(value, PriceCurrency.Exalted, rates) is decimal exalted
                ? $"+{PriceCurrencyMath.FormatAmount(exalted, "ex")}" : null;

    internal static int EarningsAlpha(long elapsed)
        => elapsed is < 0 or >= 4000 ? 0 : elapsed <= 3000 ? 255 : (int)((4000 - elapsed) * 255 / 1000);

    public void Refresh(OverlayRefreshContext ctx)
    {
        PricingPreferences preferences = ctx.Settings.Pricing;
        try
        {
            var state = ctx.GameController?.IngameState;
            RitualWindow? window = state?.IngameUi?.RitualWindow;
            _windowOpen = false;
            if ((!preferences.RitualShowPriceOverlay && !preferences.RitualAutomationEnabled && HasPendingStockAction?.Invoke() != true)
                || window is not { IsValid: true, IsVisible: true, Address: not 0 })
            {
                _frame.Replace(null!);
                return;
            }
            _windowOpen = true;
            Sources sources = ReadSources(ctx.Settings, preferences);
            int? page = state?.ServerData?.RitualState?.RerollsPerformed;
            if (window.Items is not { Count: <= 512 } items)
            {
                _frame.Replace(null!);
                return;
            }
            int area = EntityEventHub.Instance.AreaRevision;
            long now = Environment.TickCount64;
            bool debug = ctx.Settings.DebugMode.Value;
            HashSet<int>? ReadDeferredReviews(Offer[] offers)
                => offers.AsValueEnumerable().Any(offer => offer.Pause != RitualSpendingPolicy.Review.None)
                    && state?.ServerData?.RitualState?.Items is { Count: <= 512 } stock
                    ? stock.AsValueEnumerable().Where(item => item.State == RitualServerDataItemState.Deferred).Select(item => item.Version).ToHashSet()
                    : null;
            if (now - _lastFullRefresh < 100 && _frame.Current is { Complete: true } previous
                && previous.Area == area && previous.WindowAddress == window.Address && previous.Page == page
                && previous.Prices == sources && previous.Preferences == preferences
                && (previous.Offers.Length == 0 || (previous.Offers[0].Diagnostic != null) == debug) && MatchesStock(items, previous.Offers)
                && state?.ServerData?.RitualState?.RerollsPerformed == page)
            {
                _frame.Replace(previous with { At = now, DeferredReviews = ReadDeferredReviews(previous.Offers) });
                return;
            }
            if (_indexedSources != sources)
            {
                _prices = IndexSources(sources);
                _indexedSources = sources;
            }
            List<Offer> offers = [];
            bool complete = true;
            decimal min = decimal.MaxValue, max = 0m;
            bool missing = false;
            bool viewportValid = false;
            string? league = sources.Market?.Market.League;
            bool pauseForHighValue = preferences.RitualPauseForHighValueItems;
            decimal? reviewValue = pauseForHighValue
                ? PriceCurrencyMath.GoodValueThreshold(preferences.RitualReviewValue, preferences, sources.Rates, true) : null;
            decimal? spendingValue = PriceCurrencyMath.GoodValueThreshold(preferences.RitualDeferAndBuy, preferences, sources.Rates, true);
            RectangleF debugViewport = default;
            if (debug) try { viewportValid = LabelGeometry.TryGetElementRectOnScreen(window.InventoryElement, ctx.WindowArea, out debugViewport); } catch { }
            foreach (NormalInventoryItem element in items)
            {
                if (element is not { IsValid: true, IsVisible: true, Address: not 0 } || element.Item is not { IsValid: true, Address: not 0 } item)
                {
                    complete = false;
                    continue;
                }
                Base? itemBase = item.GetComponent<Base>();
                Mods? mods = item.GetComponent<Mods>();
                string? uniqueName = mods is { ItemRarity: ItemRarity.Unique, Identified: true } ? mods.UniqueName : null;
                string? rawUniqueName = uniqueName;
                string? art = null;
                if (mods is { ItemRarity: ItemRarity.Unique, Identified: false })
                {
                    if (!ReferenceEquals(_artController, ctx.GameController))
                    {
                        _artController = ctx.GameController;
                        _uniqueArtwork = null;
                        _nextArtRead = 0;
                    }
                    if (_uniqueArtwork == null && Environment.TickCount64 >= _nextArtRead)
                    {
                        _nextArtRead = Environment.TickCount64 + 5000;
                        try
                        {
                            var descriptions = ctx.GameController!.Files.UniqueItemDescriptions;
                            descriptions.ReloadIfEmptyOrZero();
                            var artwork = BuildArtworkIndex(descriptions.EntriesList.Select(description =>
                                (description.ItemVisualIdentity?.ArtPath, description.UniqueName?.Text)));
                            if (artwork.Count > 0) _uniqueArtwork = artwork;
                        }
                        catch { _uniqueArtwork = null; }
                    }
                    art = item.GetComponent<RenderItem>()?.ResourcePath;
                    uniqueName = art != null && _uniqueArtwork != null && _uniqueArtwork.TryGetValue(art, out string? name) ? name : null;
                }
                if (IsSharedUniqueName(uniqueName))
                    art ??= item.GetComponent<RenderItem>()?.ResourcePath;
                if (art != null) uniqueName = ResolveSharedUniqueName(uniqueName, art, league);
                bool unique = mods?.ItemRarity == ItemRarity.Unique;
                string metadata = unique ? string.Empty : item.Path ?? string.Empty;
                GroundItemPriceFacts? facts = unique ? null
                    : WorldItemPriceFactReader.ReadItem(item, metadata, itemBase, true, includeOtherStackables: true);
                bool variable = false;
                var lookup = unique
                    ? QuoteUnique(_prices, uniqueName, itemBase?.Name, league, out variable)
                    : facts is { } itemFacts ? sources.QuoteItem(itemFacts) : default;
                bool ignore = unique
                    ? sources.CanIgnoreMissingUnique(preferences.RitualIgnoreItemsWithoutPriceData, uniqueName, itemBase?.Name, lookup)
                    : sources.CanIgnoreMissingItem(preferences.RitualIgnoreItemsWithoutPriceData,
                        facts?.Key.Name ?? (mods is { ItemRarity: ItemRarity.Normal or ItemRarity.Magic or ItemRarity.Rare } ? itemBase?.Name : null), metadata, lookup);
                bool needsVariantData = unique && lookup is (> 0m, PricingProvider.Poe2Scout) && !sources.HasNinjaVariantData;
                var (price, pricedBy) = unique && (itemBase?.isCorrupted != false || needsVariantData) ? default : lookup;
                string? nameForReview = unique ? uniqueName : facts?.Key.Name ?? itemBase?.Name;
                var pause = RitualSpendingPolicy.ReviewOffer(nameForReview, unique, variable, price, ignore, reviewValue,
                    preferences.RitualOnlyBuyOmens && !preferences.RitualDeferAllTributeToKing, spendingValue, pauseForHighValue);
                if (price is > 0m and var value)
                {
                    min = SystemMath.Min(min, value);
                    max = SystemMath.Max(max, value);
                }
                else missing = true;
                PriceDiagnostic? diagnostic = null;
                if (debug)
                    try
                    {
                        if (mods?.ItemRarity == ItemRarity.Unique) metadata = item.Path ?? string.Empty;
                        string? rawUnique = mods is { ItemRarity: ItemRarity.Unique, Identified: false } ? mods.UniqueName : rawUniqueName;
                        bool hasRect = LabelGeometry.TryGetElementRectOnScreen(element, ctx.WindowArea, out RectangleF rect);
                        bool? inside = viewportValid && hasRect ? ExpeditionPriceOverlay.IsInsideViewport(rect, debugViewport) : null;
                        bool? visible = viewportValid && hasRect ? TryVisibleItemRect(rect, debugViewport, out _) : null;
                        diagnostic = new(itemBase?.Name, uniqueName, rawUnique, art, metadata, mods?.ItemRarity,
                            mods?.Identified, itemBase?.isCorrupted, price is > 0m ? $"priced by {pricedBy}"
                                : ignore ? "skipped because no source has a price for this item"
                                : sources.Market == null ? "waiting for market pricing data"
                                : needsVariantData ? "waiting for poe.ninja variant data" : mods?.ItemRarity == ItemRarity.Unique
                                ? pricedBy.HasValue ? $"{pricedBy} cannot distinguish the matching unique variants"
                                    : UniquePriceFailure(_prices[0].Unique, uniqueName, itemBase?.Name, itemBase?.isCorrupted, mods.Identified, art, _uniqueArtwork != null, league)
                                : facts == null ? "item identity or quantity is unsupported or unreadable" : "provider has no matching positive quote", facts, inside, visible,
                            hasRect ? rect : null, viewportValid ? debugViewport : null);
                    }
                    catch (Exception error) { diagnostic = new(null, null, null, null, null, null, null, null, $"diagnostic read failed: {error.GetType().Name}", null, null, null, null, null); }
                offers.Add(new(element, element.Address, item.Address, element.ItemVersion, price,
                    price is > 0m ? FormatPrice(price.Value, sources.Rates, preferences) : null, element.Position, diagnostic, ignore,
                    pause, preferences.RitualOnlyBuyOmens && (unique || !RitualSpendingPolicy.IsOmen(nameForReview, metadata)), nameForReview));
            }
            if (area != EntityEventHub.Instance.AreaRevision || state?.ServerData?.RitualState?.RerollsPerformed != page)
            {
                _frame.Replace(null!);
                return;
            }
            if (missing || pauseForHighValue && reviewValue == null || spendingValue == null)
                ReadSources(ctx.Settings, preferences, requestFallback: true);
            _lastFullRefresh = Environment.TickCount64;
            _windowOpen = complete;
            Offer[] captured = offers.ToArray();
            _frame.Replace(new(area, _lastFullRefresh, page, preferences, sources, window, window.Address, captured, complete,
                max == 0m ? 0m : min, max, ReadDeferredReviews(captured)));
        }
        catch
        {
            _windowOpen = false;
            _frame.Replace(null!);
        }
    }

    private static Sources ReadSources(ClickItSettings settings, PricingPreferences preferences, bool requestFallback = false)
    {
        PricingReadContext? read = settings.TransientState.PricingSnapshot?.Invoke();
        if (read is not { Market: { } market } context || !context.MatchesSelection(preferences, PricingHost.PoE2)) return default;
        var fallback = settings.TransientState.RitualFallbackPrices?.Invoke(market, requestFallback) ?? default;
        return new(context.GetSelectedSnapshot(preferences, PricingHost.PoE2), fallback.First, fallback.Second);
    }

    private static bool MatchesStock(IReadOnlyList<NormalInventoryItem> items, Offer[] offers)
    {
        if (items.Count != offers.Length) return false;
        for (int i = 0; i < offers.Length; i++)
        {
            var item = items[i];
            var offer = offers[i];
            if (item is not { IsValid: true, IsVisible: true } || item.Address != offer.Address
                || item.ItemVersion != offer.Version || item.Position != offer.Position || item.Item?.Address != offer.ItemAddress)
                return false;
        }
        return items.Count == offers.Length;
    }

    internal static string FormatPrice(decimal price, PriceRates rates, PricingPreferences preferences)
    {
        PriceCurrency unit = price >= 1m ? PriceCurrency.Divine : PriceCurrencyMath.LowerCurrency(DisplayStructure(preferences), true);
        decimal? amount = PriceCurrencyMath.FromDivines(price, unit, rates);
        if (amount is not decimal value) return "?";
        return value is > 0m and < 0.1m ? "<0.1"
            : $"{decimal.Round(value, 1, MidpointRounding.ToZero):0.#}{(unit == PriceCurrency.Divine ? " d" : string.Empty)}";
    }

    private static string DisplayStructure(PricingPreferences preferences)
        => PriceCurrencyMath.OverlayStructure(preferences.RitualGoodValue, preferences.PoE2Structure);

    internal static string UniquePriceFailure(Dictionary<(string Name, string Base), decimal?> prices, string? name, string? baseName,
        bool? corrupted, bool identified, string? art, bool artworkIndexAvailable, string? league = null)
    {
        if (corrupted == null) return "base or corruption state unavailable";
        if (corrupted == true) return "corrupted unique variant is not priced";
        if (string.IsNullOrWhiteSpace(name)) return identified ? "identified unique name unavailable"
            : !artworkIndexAvailable ? "unique artwork index unavailable" : string.IsNullOrWhiteSpace(art) ? "unique artwork unavailable" : "artwork has no unambiguous unique identity";
        if (string.IsNullOrWhiteSpace(baseName)) return "base name unavailable";
        if (IsSharedUniqueName(name)) return "shared unique name without verified variant artwork";
        string key = NormalizeUniqueName(name, league);
        return prices.TryGetValue((key, NormalizeUniqueBase(baseName, league)), out decimal? quote)
            ? quote is > 0m ? "quote available" : "provider rows have ambiguous, unsupported or unpriced variants"
            : prices.Keys.Any(candidate => candidate.Name == key) ? "provider lists this unique with a different base"
                : "provider has no exact unique name and base match";
    }

    internal static bool TryVisibleItemRect(RectangleF item, RectangleF viewport, out RectangleF visible)
    {
        visible = default;
        if (!float.IsFinite(item.Left) || !float.IsFinite(item.Top) || !float.IsFinite(item.Right) || !float.IsFinite(item.Bottom)
            || !float.IsFinite(viewport.Left) || !float.IsFinite(viewport.Top) || !float.IsFinite(viewport.Right) || !float.IsFinite(viewport.Bottom)
            || item.Width <= 0 || item.Height <= 0 || viewport.Width <= 0 || viewport.Height <= 0) return false;
        float left = MathF.Max(item.Left, viewport.Left), top = MathF.Max(item.Top, viewport.Top);
        float right = MathF.Min(item.Right, viewport.Right), bottom = MathF.Min(item.Bottom, viewport.Bottom);
        if (right <= left || bottom <= top) return false;
        visible = new RectangleF(left, top, right - left, bottom - top);
        return true;
    }

    internal IReadOnlyList<string> GetPricingDiagnostics(ClickItSettings settings)
    {
        Frame? frame = Current(settings);
        if (frame == null)
        {
            PricingReadContext? pricing = settings.TransientState.PricingSnapshot?.Invoke();
            return [$"No current Ritual pricing snapshot (window closed, market unavailable or data stale). Selected={settings.Pricing.PoE2Source}; market={pricing?.Market?.ToString() ?? "?"}; lastSuccess={pricing?.LastSuccessfulRefresh?.ToString("O") ?? "?"}; error={pricing?.LastError ?? "none"}"];
        }
        List<string> lines = [$"Market: {frame.Prices.Market?.Market.Provider.ToString() ?? "unavailable"} / {frame.Prices.Market?.Market.League ?? "?"}; fetched {frame.Prices.Market?.FetchedAt:O}; complete={frame.Complete}; items={frame.Offers.Length}; overlay={settings.Pricing.RitualShowPriceOverlay}",
            $"Backup prices: {frame.Prices.First?.Market.Provider.ToString() ?? "unavailable"}, {frame.Prices.Second?.Market.Provider.ToString() ?? "unavailable"}"];
        foreach (Offer offer in frame.Offers)
        {
            if (offer.Diagnostic is not { } d) { lines.Add($"Version {offer.Version}: diagnostic data unavailable"); continue; }
            string price = offer.Price is decimal value ? ExpeditionPriceOverlay.FormatPrice(value, frame.Prices.Rates, DisplayStructure(frame.Preferences)) : "?";
            lines.Add($"Version {offer.Version} item=0x{offer.ItemAddress:X} base={d.Base ?? "?"} unique={d.Unique ?? "?"} rawUnique={d.RawUnique ?? "?"} rarity={d.Rarity?.ToString() ?? "?"} identified={d.Identified?.ToString() ?? "?"} corrupted={d.Corrupted?.ToString() ?? "?"} price={price} ({d.Reason}) | Review={offer.Pause} | Spending excluded={offer.ExcludeFromSpending}");
            lines.Add($"  metadata={d.Metadata ?? "?"}; artwork={d.Artwork ?? "?"}; key={d.Facts?.Key.ToString() ?? "?"}; quantity={d.Facts?.Quantity.ToString() ?? "?"}; insideViewport={d.InsideViewport?.ToString() ?? "?"}; visibleInViewport={d.VisibleInViewport?.ToString() ?? "?"}");
            lines.Add($"  itemRect={d.ItemRect?.ToString() ?? "?"}; viewport={d.Viewport?.ToString() ?? "?"}");
        }
        return lines;
    }

    internal Frame? Current(ClickItSettings settings)
    {
        Frame? frame = _frame.Current;
        return frame != null && frame.Area == EntityEventHub.Instance.AreaRevision && Environment.TickCount64 - frame.At <= 500
            && frame.Preferences == settings.Pricing
            && frame.Prices == ReadSources(settings, frame.Preferences)
            ? frame : null;
    }

    internal static Dictionary<string, string?> BuildArtworkIndex(IEnumerable<(string? Art, string? Name)> descriptions)
    {
        Dictionary<string, string?> result = new(StringComparer.OrdinalIgnoreCase);
        foreach ((string? art, string? name) in descriptions)
        {
            if (string.IsNullOrWhiteSpace(art)) continue;
            if (string.IsNullOrWhiteSpace(name)) { result[art] = null; continue; }
            if (result.TryGetValue(art, out string? previous))
            {
                if (!string.Equals(previous, name, StringComparison.OrdinalIgnoreCase)) result[art] = null;
            }
            else result.Add(art, name);
        }
        return result;
    }

    internal static decimal? QuoteUnique(PricingSnapshot market, string? name, string? baseName)
        => QuoteUnique(new Sources(market, null, null), name, baseName).Price;

    internal static (decimal? Price, PricingProvider? Provider) QuoteUnique(Sources sources, string? name, string? baseName)
        => QuoteUnique(sources, name, baseName, out _);

    internal static (decimal? Price, PricingProvider? Provider) QuoteUnique(Sources sources, string? name, string? baseName, out bool variable)
        => QuoteUnique(IndexSources(sources), name, baseName, sources.Market?.Market.League, out variable);

    private static PriceSource[] IndexSources(Sources sources)
        => new[] { sources.Primary, sources.First, sources.Second }.OfType<PricingSnapshot>()
            .Where(sources.MatchesLeague)
            .Select(BuildUniqueIndex).ToArray();

    private static bool IsNinjaUniqueSource(PricingSnapshot market)
        => market.Market.Provider == PricingProvider.PoeNinja
            || market.Market.Provider == PricingProvider.PoeWatch && !market.ExpeditionUniqueRows.IsEmpty;

    private static (decimal? Price, PricingProvider? Provider) QuoteUnique(PriceSource[] sources, string? name, string? baseName,
        string? league, out bool variable)
    {
        variable = IsSharedUniqueName(name);
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(baseName) || variable) return default;
        var key = (Name: NormalizeUniqueName(name, league), Base: NormalizeUniqueBase(baseName, league));
        PricingProvider? unresolvedBase = null;
        foreach (var source in sources)
        {
            variable |= source.VariablePrices.Contains(key);
            if (source.MissingBases.Contains(key.Name)) return (null, source.Provider);
            if (source.Unique.TryGetValue(key, out decimal? price) && price != 0m)
            {
                if (price > 0m && source.Provider == PricingProvider.Poe2Scout && sources.AsValueEnumerable().Any(ninja =>
                    ninja.Provider == PricingProvider.PoeNinja && (ninja.MissingBases.Contains(key.Name)
                        || ninja.Unique.TryGetValue(key, out decimal? variant) && variant == null)))
                {
                    variable |= sources.AsValueEnumerable().Any(ninja => ninja.Provider == PricingProvider.PoeNinja && ninja.VariablePrices.Contains(key));
                    return (null, PricingProvider.PoeNinja);
                }
                return (price, source.Provider);
            }
            if (source.QuotedNames.Contains(key.Name)) unresolvedBase ??= source.Provider;
        }
        return (null, unresolvedBase);
    }

    private static bool IsConquerorsMarket(string? league)
        => league?.EndsWith("Conquerors of Wraeclast", StringComparison.OrdinalIgnoreCase) == true;

    private static bool IsSharedUniqueName(string? name)
        => name?.Trim() is { } text && (text.Equals("Guiding Palm", StringComparison.OrdinalIgnoreCase)
            || text.Equals("Sekhema's Resolve", StringComparison.OrdinalIgnoreCase)
            || text.Equals("Sekhema\u2019s Resolve", StringComparison.OrdinalIgnoreCase));

    private static string NormalizeUniqueText(string name) => name.Trim().Replace('\u2019', '\'').ToUpperInvariant();

    internal static string? ResolveSharedUniqueName(string? name, string? art, string? league)
    {
        if (!IsConquerorsMarket(league) || string.IsNullOrWhiteSpace(art)) return name;
        string asset = art.Replace('\\', '/').ToUpperInvariant();
        if (asset.StartsWith("ART/", StringComparison.Ordinal)) asset = asset[4..];
        if (asset.EndsWith(".DDS", StringComparison.Ordinal)) asset = asset[..^4];
        (string Family, string? Name) identity = asset switch
        {
            "2DITEMS/WEAPONS/ONEHANDWEAPONS/SCEPTERS/UNIQUES/GUIDINGPALMFIRE" => ("GUIDING PALM", "Guiding Palm of the Heart"),
            "2DITEMS/WEAPONS/ONEHANDWEAPONS/SCEPTERS/UNIQUES/GUIDINGPALMCOLD" => ("GUIDING PALM", "Guiding Palm of the Eye"),
            "2DITEMS/WEAPONS/ONEHANDWEAPONS/SCEPTERS/UNIQUES/GUIDINGPALMLIGHTNING" => ("GUIDING PALM", "Guiding Palm of the Mind"),
            "2DITEMS/RINGS/UNIQUES/EMBERHEARTSEAL" => ("SEKHEMA'S RESOLVE", "Safrin's Resolve"),
            "2DITEMS/RINGS/UNIQUES/RIMEVEILSEAL" => ("SEKHEMA'S RESOLVE", "Eshtera's Path"),
            "2DITEMS/RINGS/UNIQUES/STORMFORGEDSEAL" => ("SEKHEMA'S RESOLVE", "Zaida's Longevity"),
            _ => default
        };
        return identity.Name != null && (name == null || NormalizeUniqueText(name) == identity.Family) ? identity.Name : name;
    }

    private static string NormalizeUniqueName(string name, string? league)
        => NormalizeUniqueText(name) switch
        {
            "HORNS OF BYNDEN" => "HORNS OF BRYNDEN",
            "BRYNABAS" => "BYRNABAS",
            "SPLINTER OF LORATTA" => "SPLINTER OF LORRATA",
            "VOW OF NOAMA" => "VOW OF NAOMA",
            // Current-league items can have the old host name. Keep permanent-league variants distinct.
            var current when IsConquerorsMarket(league) => current switch
            {
                "AERISVANE'S WINGS" => "PLEDGE OF ABSOLUTION",
                "INFERNOCLASP" => "MOLTEN TENET",
                "KINGSGUARD" => "THE BITING GALE",
                "THE DANCING MIRAGE" => "VOW OF NAOMA",
                "HUSK OF DREAMS" => "REVERIE",
                "KEEPER'S OBLATION" => "BENEVOLENCE",
                "DEAD RINGER" => "GRAVETURN BELL",
                "ROD OF ENERVATION" => "SABLE EDGE",
                "FEAST OF ENTROPY" => "VILE COMMUNION",
                "ITER EXILIUM" => "ECHO OF KALANDRA",
                "DOMHAN'S DESPAIR" => "SILVER WOLVES HEIRLOOM",
                "SEKHEMA'S RESOLVE FIRE" => "SAFRIN'S RESOLVE",
                "SEKHEMA'S RESOLVE COLD" => "ESHTERA'S PATH",
                "SEKHEMA'S RESOLVE LIGHTNING" => "ZAIDA'S LONGEVITY",
                _ => current
            },
            var normalized => normalized
        };

    private static string NormalizeUniqueBase(string baseName, string? league)
        => baseName.Trim().ToUpperInvariant() switch
        {
            var current when IsConquerorsMarket(league) => current switch
            {
                "PRECURSOR TABLET" or "IRRADIATED PRECURSOR TABLET" => "IRRADIATED TABLET",
                "ABYSS PRECURSOR TABLET" => "ABYSS TABLET",
                "BREACH PRECURSOR TABLET" => "BREACH TABLET",
                "DELIRIUM PRECURSOR TABLET" => "DELIRIUM TABLET",
                "EXPEDITION PRECURSOR TABLET" => "EXPEDITION TABLET",
                "RITUAL PRECURSOR TABLET" => "RITUAL TABLET",
                "OVERSEER PRECURSOR TABLET" => "OVERSEER TABLET",
                _ => current
            },
            var normalized => normalized
        };

    private static PriceSource BuildUniqueIndex(PricingSnapshot market)
    {
        Dictionary<(string Name, string Base), decimal?> prices = [];
        HashSet<string> missingBases = new(StringComparer.Ordinal);
        HashSet<string> quotedNames = new(StringComparer.Ordinal);
        HashSet<(string Name, string Base)> corrupted = [];
        HashSet<(string Name, string Base)> variable = [];
        foreach (PricingDisplayRow row in market.ExpeditionUniqueRows.IsEmpty ? market.DisplayRows : market.ExpeditionUniqueRows)
        {
            if (!(row.Category.StartsWith("stash:Unique", StringComparison.OrdinalIgnoreCase)
                || row.Category.StartsWith("Uniques:", StringComparison.OrdinalIgnoreCase)))
                continue;
            string name = NormalizeUniqueName(row.Name, market.Market.League);
            if (row.DivinePrice is > 0m || row.SourcePrice is > 0m) quotedNames.Add(name);
            bool hasNinjaBase = row.Variant.StartsWith("baseType: ", StringComparison.OrdinalIgnoreCase);
            if (string.IsNullOrWhiteSpace(row.Variant) || row.Category.StartsWith("stash:", StringComparison.OrdinalIgnoreCase) && !hasNinjaBase)
            {
                missingBases.Add(name);
                continue;
            }
            string variant = hasNinjaBase ? row.Variant[10..] : row.Variant;
            int extra = variant.IndexOf(", ", StringComparison.Ordinal);
            string baseType = extra >= 0 ? variant[..extra] : variant;
            if (string.IsNullOrWhiteSpace(baseType)) { missingBases.Add(name); continue; }
            var key = (name, NormalizeUniqueBase(baseType, market.Market.League));
            if (hasNinjaBase && variant.Contains(", corrupted: True", StringComparison.OrdinalIgnoreCase))
            {
                corrupted.Add(key);
                continue;
            }
            // Zero is missing data. Null means the feed cannot distinguish the variants.
            decimal? quote = extra >= 0 || row.DivinePrice is not > 0m && row.SourcePrice is > 0m ? null : row.DivinePrice is > 0m ? row.DivinePrice : 0m;
            if (extra >= 0 || prices.TryGetValue(key, out decimal? competing) && competing is > 0m && quote is > 0m && competing != quote)
                variable.Add(key);
            if (prices.TryGetValue(key, out decimal? existing) && existing != quote)
                prices[key] = null;
            else if (!prices.ContainsKey(key))
                prices.Add(key, quote);
        }
        foreach (var key in corrupted)
            if (prices.GetValueOrDefault(key) is not > 0m) prices[key] = null;
        PricingProvider provider = IsNinjaUniqueSource(market) ? PricingProvider.PoeNinja : market.Market.Provider;
        return new(provider, prices, missingBases, quotedNames, variable);
    }

    internal static Color ColorFor(decimal price, decimal min, decimal max, decimal? good)
    {
        if (!good.HasValue || price < good.Value)
        {
            decimal end = good.HasValue && max >= good.Value ? good.Value : max;
            decimal belowFraction = end <= min ? 1m : SystemMath.Clamp((price - min) / (end - min), 0m, 1m);
            return PriceCurrencyMath.Gradient(belowFraction / 2m, 0m, 1m);
        }
        if (min >= good.Value) return PriceCurrencyMath.Gradient(price, min, max);
        decimal fraction = max <= good.Value ? 1m : (price - good.Value) / (max - good.Value);
        return PriceCurrencyMath.Gradient(0.5m + fraction / 2m, 0m, 1m);
    }

    public void Draw(OverlayRenderContext ctx)
    {
        try
        {
            if (ctx.Settings.Pricing.ShowRitualCurrencyMade && _earnings.Current is { } earnings
                && earnings.Area == EntityEventHub.Instance.AreaRevision && EarningsAlpha(Environment.TickCount64 - earnings.At) is > 0 and var alpha
                && ctx.GameController?.IngameState?.IngameUi?.RitualWindow?.IsVisible != true
                && InventoryFullWarningOverlay.TryProjectPlayerPosition(ctx.GameController) is { } screen)
                ctx.DrawQueue.EnqueueScaledText(earnings.Text, new RectangleF(screen.X, screen.Y - 65f, 0, 0),
                    HostColor.Rgba(88, 255, 122, alpha), 2f, outline: 2, centerHorizontally: true);
            if (Current(ctx.Settings) is not { } frame) return;
            if (!frame.Window.IsValid || !frame.Window.IsVisible || frame.Window.Address != frame.WindowAddress
                || !LabelGeometry.TryGetElementRectOnScreen(frame.Window.InventoryElement, ctx.WindowArea, out RectangleF bounds)) return;
            decimal? good = PriceCurrencyMath.GoodValueThreshold(frame.Preferences.RitualGoodValue, frame.Preferences, frame.Prices.Rates, true);
            Offer warning = default;
            foreach (Offer offer in frame.Offers)
            {
                bool paused = frame.Preferences.RitualAutomationEnabled && frame.NeedsReview(offer);
                if (paused && offer.Pause > warning.Pause) warning = offer;
                string? text = paused && offer.Price is not > 0m ? "Automation Paused\nCan't Match Price"
                    : !frame.Preferences.RitualShowPriceOverlay ? null : offer.Text ?? "Can't Match Price";
                if (text == null || !offer.Element.IsValid || !offer.Element.IsVisible || offer.Element.Address != offer.Address
                    || offer.Element.ItemVersion != offer.Version || offer.Element.Item?.Address != offer.ItemAddress
                    || !LabelGeometry.TryGetElementRectOnScreen(offer.Element, ctx.WindowArea, out RectangleF rect)
                    || !TryVisibleItemRect(rect, bounds, out RectangleF visible)) continue;
                ctx.DrawQueue.EnqueueRightAlignedTextBox(text, new RectangleF(visible.X, visible.Y, visible.Width, 0),
                    offer.Price is > 0m and var price ? ColorFor(price, frame.Minimum, frame.Maximum, good) : Color.Red, 1f, offer.Price >= 1m);
            }
            if (warning.Pause is not (RitualSpendingPolicy.Review.None or RitualSpendingPolicy.Review.UnmatchedPrice))
            {
                var threshold = frame.Preferences.RitualReviewValue;
                var unit = PriceCurrencyMath.ThresholdCurrency(threshold, frame.Preferences, true);
                string amount = PriceCurrencyMath.FormatAmount(PriceCurrencyMath.ThresholdAmount(threshold, unit),
                    unit == PriceCurrency.Divine ? "div" : unit == PriceCurrency.Chaos ? "c" : "ex");
                string reason = warning.Pause switch
                {
                    RitualSpendingPolicy.Review.HighValue => $"Item worth {amount} or more",
                    RitualSpendingPolicy.Review.ProtectedName when frame.Preferences.RitualPauseForHighValueItems
                        && warning.Price >= PriceCurrencyMath.GoodValueThreshold(threshold, frame.Preferences, frame.Prices.Rates, true)
                        => $"Protected item worth {amount} or more: {warning.Name}",
                    RitualSpendingPolicy.Review.ProtectedName => $"Protected item: {warning.Name}",
                    RitualSpendingPolicy.Review.VariablePrice => "Variable unique price. Review manually.",
                    RitualSpendingPolicy.Review.ValuableUnique => $"Valuable unique: {warning.Name}",
                    RitualSpendingPolicy.Review.ThresholdUnavailable => "Waiting for the review threshold's currency rate",
                    _ => "Can't Match Price"
                };
                ctx.DrawQueue.EnqueueCenteredTextBox($"Automation Paused\n{reason}", new Vector2(bounds.Center.X, bounds.Top - 30f), Color.Red, 1f);
            }
        }
        catch { }
    }
}
