namespace ClickIt.Features.Pricing;

internal static class GroundItemPricePolicy
{
    private static readonly string[] CommonExemptCategories =
    [
        "inscribed-ultimatums", "quest-items", "armour", "weapons", "amulets", "belts", "rings", "quivers",
        "gems", "jewels", "flasks", "expedition-logbooks", "relics"
    ];

    private static readonly string[] PoE1ExemptRules = BuildExemptRules(false,
    [
        "heist-contracts", "heist-quest-contracts", "stone-of-passage", "tinctures", "maps", "wickerman-body-parts",
        "heist-blueprints", "heist-targets", "heist-brooches", "heist-cloaks", "heist-gear", "heist-tools", "trinkets",
        "sanctum-research", "captured-souls", "labyrinth-items", "labyrinth-trinkets", "fishing-rods", "gold"
    ]);

    private static readonly string[] PoE2ExemptRules = BuildExemptRules(true, ["waystones", "tablets", "idols", "charms"]);

    internal static bool AllowsPickup(PricingPreferences preferences, bool isPoE2, PricingSnapshot? snapshot,
        GroundItemPriceFacts? facts, string metadata, string name, bool isUnique, Entity? item = null)
    {
        // Both hosts exempt uniques. The remaining rules use the same matching as the Items table.
        if (isUnique || Evaluate(preferences, isPoE2, snapshot, facts) != PricingDecision.Rejected)
            return true;

        return MetadataIdentifierRuleSet.ContainsAnyMetadataIdentifier(metadata, name, item, string.Empty,
            isPoE2 ? PoE2ExemptRules : PoE1ExemptRules);
    }

    private static string[] BuildExemptRules(bool isPoE2, IReadOnlyList<string> hostCategories)
        => ItemCategoryCatalog.All.Where(category => category.IsAvailable(isPoE2)
                && (CommonExemptCategories.Contains(category.Id) || hostCategories.Contains(category.Id)))
            .SelectMany(category => category.GetMetadataIdentifiers(isPoE2))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

    public static PricingDecision Evaluate(PricingPreferences preferences, bool isPoE2, PricingSnapshot? snapshot,
        GroundItemPriceFacts? facts)
    {
        PricingThresholdSettings threshold = preferences.Pickup;
        if (!threshold.Enabled)
            return PricingDecision.Allowed;
        if (snapshot == null || facts == null)
            return PricingDecision.Unavailable;
        PricingHost host = isPoE2 ? PricingHost.PoE2 : PricingHost.PoE1;
        if (!preferences.MatchesMarket(snapshot.Market, host))
            return PricingDecision.Unavailable;
        PriceCurrency currency = PriceCurrencyMath.ThresholdCurrency(threshold, preferences, isPoE2);
        decimal amount = PriceCurrencyMath.ThresholdAmount(threshold, currency);
        decimal? quote = Quote(snapshot, facts.Value);
        return PricingThresholdPolicy.Evaluate(true, quote, amount, currency, snapshot.Rates, requireGreater: true);
    }

    internal static decimal? Quote(PricingSnapshot snapshot, GroundItemPriceFacts facts)
    {
        MarketItemKey key = facts.Key;
        if (snapshot.Market.Provider == PricingProvider.Poe2Scout)
        {
            if (MarketItemKey.IsItemMetadata(facts.Metadata)
                && (snapshot.Quote(MarketItemKey.Create(key.Kind, key.Name, facts.Metadata), facts.Quantity)
                    ?? snapshot.Quote(MarketItemKey.Create(key.Kind, facts.Metadata!), facts.Quantity)) is { } exact)
                return exact;
            if (key.Kind != MarketItemKind.Essence)
                return null;
        }
        return snapshot.Quote(key, facts.Quantity)
            ?? (snapshot.Market is { Host: PricingHost.PoE2, Provider: PricingProvider.PoeWatch }
                && facts.Metadata is { } metadata && MarketItemKey.IsItemMetadata(metadata)
                ? snapshot.Quote(MarketItemKey.Create(MarketItemKind.Currency, metadata), facts.Quantity) : null);
    }
}
