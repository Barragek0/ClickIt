namespace ClickIt.Features.Pricing.Providers;

internal static class PoeNinjaStashParser
{
    private static readonly string[] VariantFields = ["baseType", "variant", "corrupted", "links", "gemLevel", "gemQuality", "mapTier"];

    internal static ImmutableArray<PricingDisplayRow> AddCurrencyOverview(JToken response, string category, PriceRates rates,
        Dictionary<MarketItemKey, decimal> prices)
    {
        if (response["lines"] is not JArray lines || lines.Count > 100_000)
            throw new InvalidDataException("Invalid poe.ninja stash currency category.");

        var rows = ImmutableArray.CreateBuilder<PricingDisplayRow>();
        foreach (JToken line in lines)
        {
            string? name = (string?)line["currencyTypeName"];
            if (string.IsNullOrWhiteSpace(name))
                throw new InvalidDataException("Missing poe.ninja stash currency name.");
            decimal? raw = (decimal?)line["chaosEquivalent"];
            decimal? normalized = raw is > 0 ? PriceCurrencyMath.ToDivines(raw.Value, PriceCurrency.Chaos, rates) : null;
            rows.Add(new PricingDisplayRow(category, name, (string?)line["detailsId"] ?? string.Empty,
                raw is > 0 ? raw : null, "chaos", normalized is > 0 ? normalized : null));
        }

        foreach (var group in rows.GroupBy(row => MarketItemKey.Create(MarketItemKind.Currency, row.Name)))
        {
            decimal? value = group.First().DivinePrice;
            if (value is > 0 && group.All(row => row.DivinePrice == value))
                prices.TryAdd(group.Key, value.Value);
        }
        return rows.ToImmutable();
    }

    public static ImmutableArray<PricingDisplayRow> Parse(JToken response, PricingHost host, string category, PriceRates rates,
        Dictionary<MarketItemKey, decimal>? prices = null)
    {
        if (response["lines"] is not JArray lines || lines.Count > 100_000)
            throw new InvalidDataException("Invalid poe.ninja stash category.");
        if (lines.Count == 0)
            return ImmutableArray<PricingDisplayRow>.Empty;

        string sourceUnit;
        decimal? nativeDivine;
        if (host == PricingHost.PoE1)
        {
            sourceUnit = "chaos";
            nativeDivine = rates.ChaosPerDivine;
        }
        else
        {
            if (response["core"] is not JObject core || string.IsNullOrWhiteSpace((string?)core["primary"]))
                throw new InvalidDataException("Missing poe.ninja stash price basis.");
            sourceUnit = (string)core["primary"]!;
            decimal? rate = (decimal?)core["rates"]?["divine"];
            nativeDivine = rate is > 0 ? 1m / rate : sourceUnit.ToLowerInvariant() switch
            {
                "divine" => 1m,
                "exalted" => rates.ExaltedPerDivine,
                "chaos" => rates.ChaosPerDivine,
                _ => null
            };
        }
        var rows = ImmutableArray.CreateBuilder<PricingDisplayRow>();
        Dictionary<MarketItemKey, decimal?>? gemQuotes = prices != null && host == PricingHost.PoE1 && category == "SkillGem" ? new() : null;
        foreach (JToken line in lines)
        {
            string? name = (string?)line["name"] ?? (string?)line["baseType"];
            if (string.IsNullOrWhiteSpace(name))
                continue;
            decimal? raw = (decimal?)line[host == PricingHost.PoE1 ? "chaosValue" : "primaryValue"];
            if (raw is not > 0)
                raw = null;
            decimal? normalized = nativeDivine is > 0 ? raw / nativeDivine : null;
            if (normalized is <= 0)
                normalized = null;
            string variant = string.Join(", ", VariantFields.Select(field => (Name: field, Value: line[field]))
                .Where(field => field.Value != null && field.Value.Type != JTokenType.Null && field.Value.ToString() is not "" and not "0" and not "False")
                .Select(field => $"{field.Name}: {field.Value}"));
            rows.Add(new PricingDisplayRow("stash:" + category, name, variant, raw, sourceUnit, normalized));
            if (gemQuotes != null && (int?)line["gemLevel"] is int gemLevel
                && MarketItemKey.CreatePoE1SkillGem(name, gemLevel, (int?)line["gemQuality"] ?? 0, (bool?)line["corrupted"] ?? false) is { } key
                && string.Equals((string?)line["variant"], key.Variant, StringComparison.OrdinalIgnoreCase))
            {
                if (gemQuotes.TryGetValue(key, out decimal? previous) && previous != normalized)
                    gemQuotes[key] = null;
                else
                    gemQuotes.TryAdd(key, normalized);
            }
        }
        if (gemQuotes != null && prices != null)
            foreach ((MarketItemKey key, decimal? quote) in gemQuotes)
                if (quote is > 0)
                    prices.TryAdd(key, quote.Value);
        return rows.ToImmutable();
    }
}
