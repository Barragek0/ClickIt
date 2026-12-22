namespace ClickIt.Features.Pricing.Providers;

internal static class PoeWatchExchangeParser
{
    private static readonly string[] References = ["divine", "chaos", "exalted"];

    public static PricingSnapshot Parse(PricingMarket market, JToken response, DateTimeOffset fetchedAt)
    {
        if (response["items"] is not JArray items || items.Count == 0 || items.Count > 100_000)
            throw new InvalidDataException("Invalid poe.watch exchange response.");
        JToken? divine = Find(items, "Divine Orb");
        JToken? chaos = Find(items, "Chaos Orb");
        JToken? exalted = Find(items, "Exalted Orb");
        decimal? chaosPerDivine = Pair(divine, "chaos") ?? Inverse(Pair(chaos, "divine"));
        decimal? exaltedPerDivine = Pair(divine, "exalted") ?? Inverse(Pair(exalted, "divine"));
        if (exaltedPerDivine == null && chaosPerDivine is > 0 && Pair(exalted, "chaos") is decimal exaltedChaos)
            exaltedPerDivine = chaosPerDivine / exaltedChaos;
        if (chaosPerDivine == null && exaltedPerDivine is > 0 && Pair(chaos, "exalted") is decimal chaosExalted)
            chaosPerDivine = exaltedPerDivine / chaosExalted;
        if (chaosPerDivine is not > 0 && exaltedPerDivine is not > 0)
            throw new InvalidDataException("No usable poe.watch Divine reference.");

        bool isPoE2 = market.Host == PricingHost.PoE2;
        var essenceNames = new HashSet<string>(isPoE2 ? ClickItSettings.PoE2EssenceAllNames : ClickItSettings.EssenceAllTableNames,
            StringComparer.OrdinalIgnoreCase);
        var prices = new Dictionary<MarketItemKey, decimal>();
        var displayRows = new List<PricingDisplayRow>();
        foreach (JToken item in items)
        {
            string? name = (string?)item["name"];
            if (string.IsNullOrWhiteSpace(name))
                continue;
            MarketItemKind kind = essenceNames.Contains(name) || isPoE2 && name.StartsWith("Essence of ", StringComparison.OrdinalIgnoreCase)
                ? MarketItemKind.Essence : MarketItemKind.Currency;
            decimal? price = string.Equals(name, "Divine Orb", StringComparison.OrdinalIgnoreCase) ? 1m
                : string.Equals(name, "Chaos Orb", StringComparison.OrdinalIgnoreCase) ? Inverse(chaosPerDivine)
                : string.Equals(name, "Exalted Orb", StringComparison.OrdinalIgnoreCase) ? Inverse(exaltedPerDivine)
                : Quote(item, chaosPerDivine, exaltedPerDivine);
            string category = (string?)item["category"] ?? "exchange";
            string? reference = References.Where(reference => RawPair(item, reference).HasValue)
                .OrderByDescending(reference => Pair(item, reference).HasValue)
                .ThenByDescending(reference => (bool?)item[reference]?["usedForCanonicalPrice"] == true)
                .ThenByDescending(reference => (decimal?)item[reference]?["volume"] ?? 0m).FirstOrDefault();
            decimal? raw = reference == null ? null : RawPair(item, reference);
            displayRows.Add(new PricingDisplayRow(category, name, string.Empty, raw, reference ?? "unavailable", price));
            if (price is not > 0)
                continue;
            MarketItemKey key = MarketItemKey.Create(kind, name);
            if (prices.TryGetValue(key, out decimal existing) && existing != price.Value)
                throw new InvalidDataException("Conflicting poe.watch prices.");
            prices[key] = price.Value;
        }
        if (!prices.Keys.Any(key => key.Kind == MarketItemKind.Essence))
            throw new InvalidDataException("The poe.watch essence feed is unavailable.");
        return new PricingSnapshot(market, fetchedAt, new PriceRates(exaltedPerDivine, chaosPerDivine),
            prices.ToFrozenDictionary(), displayRows.Select(row => row.Category).Distinct(StringComparer.OrdinalIgnoreCase).ToImmutableArray())
        {
            DisplayRows = displayRows.OrderBy(row => row.Name, StringComparer.OrdinalIgnoreCase)
                .ThenBy(row => row.Category, StringComparer.OrdinalIgnoreCase).ToImmutableArray()
        };
    }

    private static JToken? Find(JArray items, string name)
    {
        JToken[] matches = items.Where(item => string.Equals((string?)item["name"], name, StringComparison.OrdinalIgnoreCase)).ToArray();
        if (matches.Length > 1)
            throw new InvalidDataException("Duplicate poe.watch currency.");
        return matches.SingleOrDefault();
    }

    private static decimal? Pair(JToken? item, string reference)
    {
        JToken? pair = item?[reference];
        return (bool?)pair?["lowConfidence"] == false ? RawPair(item, reference) : null;
    }

    private static decimal? RawPair(JToken? item, string reference)
        => (decimal?)item?[reference]?["value"] is decimal value && value > 0 ? value : null;

    private static decimal? Inverse(decimal? value) => value is > 0 ? 1m / value : null;

    private static decimal? Quote(JToken item, decimal? chaosPerDivine, decimal? exaltedPerDivine)
    {
        var candidates = new List<(bool Canonical, decimal Volume, int Order, decimal Price)>();
        for (int index = 0; index < References.Length; index++)
        {
            string reference = References[index];
            JToken? pair = item[reference];
            decimal? value = Pair(item, reference);
            if (value == null)
                continue;
            decimal? price = (decimal?)pair?["divineValue"];
            if (price is not > 0)
                price = reference switch
                {
                    "divine" => value,
                    "chaos" when chaosPerDivine is > 0 => value / chaosPerDivine,
                    "exalted" when exaltedPerDivine is > 0 => value / exaltedPerDivine,
                    _ => null
                };
            if (price is > 0)
                candidates.Add(((bool?)pair?["usedForCanonicalPrice"] == true, (decimal?)pair?["volume"] ?? 0m, index, price.Value));
        }
        return candidates.OrderByDescending(candidate => candidate.Canonical).ThenByDescending(candidate => candidate.Volume)
            .ThenBy(candidate => candidate.Order).Select(candidate => (decimal?)candidate.Price).FirstOrDefault();
    }
}
