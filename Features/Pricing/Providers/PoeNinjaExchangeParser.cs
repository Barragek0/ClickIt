namespace ClickIt.Features.Pricing.Providers;

internal static class PoeNinjaExchangeParser
{
    internal sealed record Result(PriceRates Rates, FrozenDictionary<MarketItemKey, decimal> Prices);

    public static Result ParseCurrency(JToken response)
    {
        if (response["lines"] is not JArray lines || response["core"] is not JObject core ||
            (response["items"] ?? core["items"]) is not JArray items || string.IsNullOrWhiteSpace((string?)core["primary"]))
            throw new InvalidDataException("Invalid poe.ninja exchange response.");

        var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (JToken item in items)
        {
            string? id = (string?)item["id"];
            string? name = (string?)item["name"];
            if (!string.IsNullOrWhiteSpace(id) && !string.IsNullOrWhiteSpace(name) && !names.TryAdd(id, name))
                throw new InvalidDataException("Duplicate poe.ninja currency identifier.");
        }

        var native = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
        foreach (JToken line in lines)
        {
            string? id = (string?)line["id"];
            decimal? value = (decimal?)line["primaryValue"];
            if (id != null && names.TryGetValue(id, out string? name) && value is > 0 && !native.TryAdd(name, value.Value))
                throw new InvalidDataException("Duplicate poe.ninja currency price.");
        }

        decimal? divine = ResolveNativeValue(core, native, "divine", "Divine Orb");
        decimal? exalted = ResolveNativeValue(core, native, "exalted", "Exalted Orb");
        decimal? chaos = ResolveNativeValue(core, native, "chaos", "Chaos Orb");
        if (divine is not > 0)
            throw new InvalidDataException("No usable Divine reference from poe.ninja.");

        var prices = new Dictionary<MarketItemKey, decimal>();
        foreach ((string name, decimal value) in native)
            prices.Add(MarketItemKey.Create(MarketItemKind.Currency, name), value / divine.Value);
        prices[MarketItemKey.Create(MarketItemKind.Currency, "Divine Orb")] = 1m;
        return new Result(new PriceRates(exalted is > 0 ? divine / exalted : null, chaos is > 0 ? divine / chaos : null),
            prices.ToFrozenDictionary());
    }

    public static int AddCategory(JToken response, MarketItemKind kind, PriceRates rates, Dictionary<MarketItemKey, decimal> prices)
    {
        if (response["lines"] is not JArray lines)
            throw new InvalidDataException("Invalid poe.ninja exchange category.");
        if (lines.Count == 0)
            return 0;
        if (response["core"] is not JObject core || (response["items"] ?? core["items"]) is not JArray items)
            throw new InvalidDataException("Missing poe.ninja exchange metadata.");
        string? primary = (string?)core["primary"];
        decimal? divineRate = (decimal?)core["rates"]?["divine"];
        decimal? nativeDivine = divineRate is > 0 ? 1m / divineRate : null;
        nativeDivine ??= primary?.ToLowerInvariant() switch
        {
            "divine" => 1m,
            "exalted" => rates.ExaltedPerDivine,
            "chaos" => rates.ChaosPerDivine,
            _ => null
        };
        if (nativeDivine is not > 0)
            throw new InvalidDataException("No Divine basis for poe.ninja category.");
        var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (JToken item in items)
        {
            string? id = (string?)item["id"];
            string? name = (string?)item["name"];
            if (!string.IsNullOrWhiteSpace(id) && !string.IsNullOrWhiteSpace(name) && !names.TryAdd(id, name))
                throw new InvalidDataException("Duplicate poe.ninja exchange identifier.");
        }
        int count = 0;
        foreach (JToken line in lines)
        {
            string? id = (string?)line["id"];
            decimal? value = (decimal?)line["primaryValue"];
            if (id == null || !names.TryGetValue(id, out string? name) || value is not > 0)
                continue;
            MarketItemKey key = MarketItemKey.Create(kind, name);
            decimal normalized = value.Value / nativeDivine.Value;
            if (normalized <= 0 || (prices.TryGetValue(key, out decimal existing) && existing != normalized))
                throw new InvalidDataException("Conflicting poe.ninja exchange price.");
            prices[key] = normalized;
            if (++count > 100_000 || prices.Count > 100_000)
                throw new InvalidDataException("Too many poe.ninja exchange prices.");
        }
        return count;
    }

    public static IEnumerable<PricingDisplayRow> DisplayCategory(JToken response, string category, PriceRates rates)
    {
        if (response["lines"] is not JArray lines || response["core"] is not JObject core ||
            (response["items"] ?? core["items"]) is not JArray items)
            yield break;
        var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (JToken item in items)
        {
            string? id = (string?)item["id"];
            string? name = (string?)item["name"];
            if (!string.IsNullOrWhiteSpace(id) && !string.IsNullOrWhiteSpace(name))
                names.TryAdd(id, name);
        }
        string primary = (string?)core["primary"] ?? "unavailable";
        decimal? divineRate = (decimal?)core["rates"]?["divine"];
        decimal? nativeDivine = divineRate is > 0 ? 1m / divineRate : primary.ToLowerInvariant() switch
        {
            "divine" => 1m,
            "exalted" => rates.ExaltedPerDivine,
            "chaos" => rates.ChaosPerDivine,
            _ => null
        };
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (JToken line in lines)
        {
            string? id = (string?)line["id"];
            if (id == null || !names.TryGetValue(id, out string? name))
                continue;
            seen.Add(id);
            decimal? value = (decimal?)line["primaryValue"];
            if (value is not > 0)
                value = null;
            decimal? normalized = value.HasValue && nativeDivine is > 0 ? value / nativeDivine : null;
            if (normalized is <= 0)
                normalized = null;
            yield return new PricingDisplayRow(category, name, id, value, primary, normalized);
        }
        if (response["items"] is JArray)
            foreach ((string id, string name) in names)
                if (!seen.Contains(id))
                    yield return new PricingDisplayRow(category, name, id, null, primary, null);
    }

    private static decimal? ResolveNativeValue(JObject core, Dictionary<string, decimal> native, string id, string name)
    {
        if (native.TryGetValue(name, out decimal value))
            return value;
        if (string.Equals((string?)core["primary"], id, StringComparison.OrdinalIgnoreCase))
            return 1m;
        decimal? rate = (decimal?)core["rates"]?[id];
        return rate is > 0 ? 1m / rate : null;
    }
}
