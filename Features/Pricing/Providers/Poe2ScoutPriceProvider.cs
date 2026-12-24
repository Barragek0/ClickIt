namespace ClickIt.Features.Pricing.Providers;

internal sealed class Poe2ScoutPriceProvider(PriceFeedHttpClient client, TimeProvider clock) : IPriceProvider
{
    private const string BaseUrl = "https://api.poe2scout.com/poe2/Leagues";

    public async Task<PricingSnapshot> FetchAsync(PricingMarket market, CancellationToken cancellationToken)
    {
        if (market.Host != PricingHost.PoE2 || market.Provider != PricingProvider.Poe2Scout || string.IsNullOrWhiteSpace(market.League))
            throw new ArgumentException("Invalid poe2scout market.", nameof(market));

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromMinutes(4));
        JToken leagues = await client.GetJsonAsync(new Uri(BaseUrl), timeout.Token).ConfigureAwait(false);
        if (leagues is not JArray leagueList)
            throw new InvalidDataException("Invalid poe2scout leagues.");
        JToken[] matches = leagueList.Where(item => string.Equals((string?)item["Value"], market.League, StringComparison.OrdinalIgnoreCase)
            || string.Equals((string?)item["ShortName"], market.League, StringComparison.OrdinalIgnoreCase)).ToArray();
        if (matches.Length != 1 || string.IsNullOrWhiteSpace((string?)matches[0]["ShortName"]))
            throw new InvalidDataException("The selected league is unavailable or ambiguous.");
        string league = Uri.EscapeDataString((string)matches[0]["ShortName"]!);
        string root = $"{BaseUrl}/{league}";
        JToken categories = await client.GetJsonAsync(new Uri($"{root}/Items/Categories"), timeout.Token).ConfigureAwait(false);
        if (categories["CurrencyCategories"] is not JArray currencyCategories || categories["UniqueCategories"] is not JArray uniqueCategories ||
            currencyCategories.Count > 40 || uniqueCategories.Count > 40)
            throw new InvalidDataException("Invalid poe2scout category list.");

        var rows = new List<(MarketItemKind Kind, string Name, string Variant, decimal Price)>();
        var displayRows = new List<PricingDisplayRow>();
        var coverage = ImmutableArray.CreateBuilder<string>();
        var categoryLabels = ImmutableArray.CreateBuilder<PricingCategoryLabel>();
        foreach (JToken category in currencyCategories.OrderBy(c => CategoryOrder((string?)c["ApiId"])))
        {
            string? id = (string?)category["ApiId"];
            if (string.IsNullOrWhiteSpace(id))
                throw new InvalidDataException("Invalid poe2scout category identifier.");
            MarketItemKind kind = id.Contains("essence", StringComparison.OrdinalIgnoreCase) ? MarketItemKind.Essence : MarketItemKind.Currency;
            await ReadCategoryAsync(root, "Currencies", id, kind, rows, displayRows, timeout.Token).ConfigureAwait(false);
            coverage.Add("Currencies:" + id);
            if ((string?)category["Label"] is { } label && !string.IsNullOrWhiteSpace(label))
                categoryLabels.Add(new("Currencies:" + id, label));
        }

        foreach (JToken category in uniqueCategories)
        {
            string? id = (string?)category["ApiId"];
            if (string.IsNullOrWhiteSpace(id))
                throw new InvalidDataException("Invalid poe2scout category identifier.");
            await ReadCategoryAsync(root, "Uniques", id, MarketItemKind.Item, rows, displayRows, timeout.Token).ConfigureAwait(false);
            coverage.Add("Uniques:" + id);
            if ((string?)category["Label"] is { } label && !string.IsNullOrWhiteSpace(label))
                categoryLabels.Add(new("Uniques:" + id, label));
        }

        decimal divine = FindCurrency(rows, "Divine Orb");
        decimal exalted = FindCurrency(rows, "Exalted Orb");
        decimal chaos = FindCurrency(rows, "Chaos Orb");
        if (divine <= 0 || exalted != 1m || !rows.Any(row => row.Kind == MarketItemKind.Essence && row.Price > 0))
            throw new InvalidDataException("The required poe2scout currency or essence data is unavailable.");

        var prices = new Dictionary<MarketItemKey, decimal>();
        foreach (var group in rows.Where(row => MarketItemKey.IsItemMetadata(row.Variant))
            .GroupBy(row => MarketItemKey.Create(row.Kind, row.Name, row.Variant)))
        {
            decimal value = group.First().Price;
            decimal normalized = value / divine;
            if (normalized > 0 && group.All(row => row.Price == value))
                prices.Add(group.Key, normalized);
        }
        // A single exchange identity can be matched by metadata after an in-game rename.
        foreach (var group in rows.Where(row => row.Kind != MarketItemKind.Item && MarketItemKey.IsItemMetadata(row.Variant))
            .GroupBy(row => MarketItemKey.Create(row.Kind, row.Variant)))
        {
            var keys = group.Select(row => MarketItemKey.Create(row.Kind, row.Name, row.Variant)).Distinct().ToArray();
            if (keys.Length == 1 && prices.TryGetValue(keys[0], out decimal price))
                prices.TryAdd(group.Key, price);
        }
        // Encounter labels only expose essence names. Retain a name quote only when their observed prices agree.
        foreach (var group in rows.Where(row => row.Kind == MarketItemKind.Essence)
            .GroupBy(row => MarketItemKey.Create(row.Kind, row.Name)))
        {
            decimal value = group.First().Price;
            decimal normalized = value / divine;
            if (normalized > 0 && group.All(row => row.Price == value))
                prices.Add(group.Key, normalized);
        }
        return new PricingSnapshot(market, clock.GetUtcNow(), new PriceRates(divine, chaos > 0 ? divine / chaos : null),
            prices.ToFrozenDictionary(), coverage.ToImmutable())
        {
            CategoryLabels = categoryLabels.ToImmutable(),
            DisplayRows = displayRows.Select(row => row with { DivinePrice = row.SourcePrice is > 0 ? row.SourcePrice / divine : null })
                .OrderBy(row => row.Name, StringComparer.OrdinalIgnoreCase).ThenBy(row => row.Category, StringComparer.OrdinalIgnoreCase).ToImmutableArray()
        };
    }

    private async Task ReadCategoryAsync(string root, string type, string category, MarketItemKind kind,
        List<(MarketItemKind Kind, string Name, string Variant, decimal Price)> rows, List<PricingDisplayRow> displayRows,
        CancellationToken cancellationToken)
    {
        int totalPages = 1;
        var pageIds = new HashSet<string>(StringComparer.Ordinal);
        for (int page = 1; page <= totalPages; page++)
        {
            string query = $"{root}/{type}/ByCategory?category={Uri.EscapeDataString(category)}&page={page}&perPage=200&referenceCurrency=exalted";
            JToken response = await client.GetJsonAsync(new Uri(query), cancellationToken).ConfigureAwait(false);
            if (response["Items"] is not JArray items || (int?)response["CurrentPage"] != page ||
                (int?)response["Pages"] is not int pages || pages < 0 || pages > 25 || (page > 1 && pages != totalPages))
                throw new InvalidDataException("Invalid poe2scout page.");
            totalPages = SystemMath.Max(1, pages);
            string fingerprint = string.Join("|", items.Select(item => (string?)item["ApiId"] ?? (string?)item["Text"] ?? string.Empty));
            if (items.Count > 0 && !pageIds.Add(fingerprint))
                throw new InvalidDataException("Repeated poe2scout page.");
            foreach (JToken item in items)
            {
                string? name = (string?)item[kind == MarketItemKind.Item ? "Name" : "Text"];
                JToken? metadata = item["ItemMetadata"];
                string? legacyPath = metadata?.Type == JTokenType.String ? (string?)metadata : null;
                string? path = (string?)item["BaseItemTypeId"] ?? legacyPath;
                string? variant = kind == MarketItemKind.Item
                    ? (string?)(metadata as JObject)?["base_type"] ?? (string?)item["Type"] : path;
                decimal? value = (decimal?)item["CurrentPrice"];
                string? displayName = name ?? (string?)item["Text"];
                if (!string.IsNullOrWhiteSpace(displayName))
                    displayRows.Add(new PricingDisplayRow(type + ":" + category, displayName, variant ?? string.Empty,
                        value is > 0 ? value : null, "exalted", null));
                if (!string.IsNullOrWhiteSpace(name))
                    rows.Add((kind, name, path ?? string.Empty, value is > 0 ? value.Value : 0m));
                if (displayRows.Count > 100_000)
                    throw new InvalidDataException("Too many poe2scout prices.");
            }
        }
    }

    private static int CategoryOrder(string? id)
        => string.Equals(id, "currency", StringComparison.OrdinalIgnoreCase) ? 0
            : id?.Contains("essence", StringComparison.OrdinalIgnoreCase) == true ? 1 : 2;

    private static decimal FindCurrency(List<(MarketItemKind Kind, string Name, string Variant, decimal Price)> rows, string name)
    {
        decimal[] values = rows.Where(row => row.Kind == MarketItemKind.Currency && string.Equals(row.Name, name, StringComparison.OrdinalIgnoreCase))
            .Select(row => row.Price).Distinct().ToArray();
        return values.Length == 1 ? values[0] : 0m;
    }
}
