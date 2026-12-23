namespace ClickIt.Features.Pricing;

internal enum PricingHost { PoE1, PoE2 }
internal enum PricingProvider { PoeWatch, PoeNinja, Poe2Scout }
internal enum MarketItemKind { Currency, Essence, Item }

internal readonly record struct PricingMarket(PricingHost Host, PricingProvider Provider, string League);

internal readonly record struct MarketItemKey(MarketItemKind Kind, string Name, string Variant)
{
    public static MarketItemKey Create(MarketItemKind kind, string name, string? variant = null)
        => new(kind, name.Trim().ToUpperInvariant(), (variant ?? string.Empty).Trim().ToUpperInvariant());

    public static bool IsItemMetadata(string? value)
        => value?.StartsWith("Metadata/Items/", StringComparison.OrdinalIgnoreCase) == true && value.Length > "Metadata/Items/".Length;

    public static MarketItemKey? CreatePoE1SkillGem(string? name, int level, int quality, bool corrupted)
    {
        if (string.IsNullOrWhiteSpace(name) || level is < 1 or > 40 || quality is < 0 or > 100)
            return null;
        string variant = level.ToString(CultureInfo.InvariantCulture);
        if (quality > 0)
            variant += "/" + quality.ToString(CultureInfo.InvariantCulture);
        if (corrupted)
            variant += "c";
        return Create(MarketItemKind.Item, name, variant);
    }
}

internal sealed record PricingDisplayRow(string Category, string Name, string Variant, decimal? SourcePrice,
    string SourceUnit, decimal? DivinePrice);

internal sealed record PricingCategoryLabel(string Id, string Label);

internal sealed record PricingSnapshot(
    PricingMarket Market,
    DateTimeOffset FetchedAt,
    PriceRates Rates,
    FrozenDictionary<MarketItemKey, decimal> Prices,
    ImmutableArray<string> Coverage)
{
    public ImmutableArray<PricingDisplayRow> DisplayRows { get; init; } = ImmutableArray<PricingDisplayRow>.Empty;
    public ImmutableArray<PricingDisplayRow> ExpeditionUniqueRows { get; init; } = ImmutableArray<PricingDisplayRow>.Empty;
    public ImmutableArray<PricingCategoryLabel> CategoryLabels { get; init; } = ImmutableArray<PricingCategoryLabel>.Empty;
    public PricingTableIndex? TableIndex { get; init; }

    public decimal? Quote(MarketItemKey key, int? quantity)
    {
        if (quantity is not > 0 || !Prices.TryGetValue(key, out decimal price) || price <= 0)
            return null;

        try { return price * quantity.Value; }
        catch (OverflowException) { return null; }
    }
}

internal readonly record struct PricingReadContext(
    PricingMarket? Market, PricingPreferences Preferences, PricingSnapshot? Snapshot, long Revision)
{
    public DateTimeOffset? LastSuccessfulRefresh { get; init; }
    public string? LastError { get; init; }
    public DateTimeOffset? NextAttemptUtc { get; init; }

    public bool MatchesSelection(PricingPreferences preferences, PricingHost host)
        => Market is { } market && preferences.MatchesMarket(market, host);

    public PricingSnapshot? GetSelectedSnapshot(PricingPreferences preferences, PricingHost host)
        => MatchesSelection(preferences, host) && Snapshot?.Market == Market ? Snapshot : null;
}

internal readonly record struct PricingEligibilityVersion(PricingPreferences? Preferences, long Revision);
