namespace ClickIt.Features.Pricing.Providers;

internal sealed class PoeWatchPriceProvider(PriceFeedHttpClient client, TimeProvider clock) : IPriceProvider
{
    private const string BaseUrl = "https://api.poe.watch";

    public async Task<PricingSnapshot> FetchAsync(PricingMarket market, CancellationToken cancellationToken)
    {
        if (market.Provider != PricingProvider.PoeWatch || string.IsNullOrWhiteSpace(market.League))
            throw new ArgumentException("Invalid poe.watch market.", nameof(market));
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromMinutes(4));
        string league = Uri.EscapeDataString(market.League);
        if (market.Host == PricingHost.PoE1)
        {
            JToken leagues = await client.GetJsonAsync(new Uri($"{BaseUrl}/leagues"), timeout.Token).ConfigureAwait(false);
            if (leagues is not JArray list || !list.Any(item => string.Equals((string?)item["name"], market.League, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException("The selected poe.watch league is unavailable.");
        }
        string game = market.Host == PricingHost.PoE1 ? "poe1" : "poe2";
        JToken exchange = await client.GetJsonAsync(new Uri($"{BaseUrl}/exchange/ratios?league={league}&game={game}"), timeout.Token).ConfigureAwait(false);
        PricingSnapshot snapshot = PoeWatchExchangeParser.Parse(market, exchange, clock.GetUtcNow());
        if (market.Host == PricingHost.PoE2)
            return snapshot with { ExpeditionUniqueRows = await FetchExpeditionUniquesAsync(market, snapshot.Rates, timeout.Token).ConfigureAwait(false) };
        JArray compact = await client.GetWatchCompactAsync(new Uri($"{BaseUrl}/compact?league={league}"), timeout.Token).ConfigureAwait(false);
        return AddCompactPrices(snapshot, compact);
    }

    internal async Task<ImmutableArray<PricingDisplayRow>> FetchExpeditionUniquesAsync(PricingMarket market, PriceRates rates, CancellationToken token)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        try
        {
            const string ninja = "https://poe.ninja/poe2/api/economy";
            JToken leagues = await client.GetJsonAsync(new Uri(ninja + "/leagues"), timeout.Token).ConfigureAwait(false);
            JToken[] matches = leagues is JArray list ? list.Where(item => string.Equals((string?)item["id"], market.League, StringComparison.OrdinalIgnoreCase)
                || string.Equals((string?)item["name"], market.League, StringComparison.OrdinalIgnoreCase)).ToArray() : [];
            if (matches.Length != 1 || string.IsNullOrWhiteSpace((string?)matches[0]["id"]))
                return [];
            string ninjaLeague = Uri.EscapeDataString((string)matches[0]["id"]!);
            var uniqueRows = ImmutableArray.CreateBuilder<PricingDisplayRow>();
            foreach (string category in new[] { "UniqueAccessories", "UniqueWeapons", "UniqueArmours", "UniqueFlasks", "UniqueCharms", "UniqueJewels", "UniqueTablets" })
            {
                JToken data = await client.GetJsonAsync(new Uri($"{ninja}/stash/current/item/overview?league={ninjaLeague}&type={category}"), timeout.Token).ConfigureAwait(false);
                uniqueRows.AddRange(PoeNinjaStashParser.Parse(data, PricingHost.PoE2, category, rates));
            }
            return uniqueRows.ToImmutable();
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested) { return []; }
        catch (Exception ex) when (ex is HttpRequestException or IOException or JsonException or InvalidDataException or OverflowException) { return []; }
    }

    internal static async Task<JArray> ReadCompactRowsAsync(JsonTextReader reader, CancellationToken token)
    {
        if (!await reader.ReadAsync(token).ConfigureAwait(false))
            throw new InvalidDataException("Missing poe.watch compact feed.");
        if (reader.TokenType == JsonToken.StartArray)
            return await ReadArrayAsync(reader, token).ConfigureAwait(false);
        if (reader.TokenType != JsonToken.StartObject)
            throw new InvalidDataException("Invalid poe.watch compact feed.");

        JArray? result = null;
        while (await reader.ReadAsync(token).ConfigureAwait(false))
        {
            if (reader.TokenType == JsonToken.EndObject)
                return result ?? throw new InvalidDataException("Missing poe.watch compact items.");
            if (reader.TokenType != JsonToken.PropertyName)
                break;
            bool isItems = string.Equals((string?)reader.Value, "items", StringComparison.Ordinal);
            if (!await reader.ReadAsync(token).ConfigureAwait(false))
                break;
            if (!isItems)
            {
                await reader.SkipAsync(token).ConfigureAwait(false);
                continue;
            }
            if (result != null || reader.TokenType != JsonToken.StartArray)
                throw new InvalidDataException("Invalid poe.watch compact items.");
            result = await ReadArrayAsync(reader, token).ConfigureAwait(false);
        }
        throw new InvalidDataException("Incomplete poe.watch compact feed.");
    }

    private static async Task<JArray> ReadArrayAsync(JsonTextReader reader, CancellationToken token)
    {
        var result = new JArray();
        while (await reader.ReadAsync(token).ConfigureAwait(false))
        {
            if (reader.TokenType == JsonToken.EndArray)
                return result;
            if (reader.TokenType != JsonToken.StartObject || result.Count >= 100_000)
                break;
            var row = new JObject();
            while (await reader.ReadAsync(token).ConfigureAwait(false) && reader.TokenType == JsonToken.PropertyName)
            {
                string field = (string)reader.Value!;
                if (!await reader.ReadAsync(token).ConfigureAwait(false))
                    break;
                if (field is "name" or "group" or "mean" or "lowConfidence" or "category" or "type")
                    row[field] = await JToken.ReadFromAsync(reader, token).ConfigureAwait(false);
                else
                    await reader.SkipAsync(token).ConfigureAwait(false);
            }
            if (reader.TokenType != JsonToken.EndObject)
                break;
            result.Add(row);
        }
        throw new InvalidDataException("Invalid poe.watch compact rows.");
    }

    internal static PricingSnapshot AddCompactPrices(PricingSnapshot snapshot, JToken response)
    {
        JArray? rows = response as JArray ?? response["items"] as JArray;
        if (rows == null || rows.Count > 100_000)
            throw new InvalidDataException("Invalid poe.watch compact feed.");
        var prices = snapshot.Prices.ToDictionary(pair => pair.Key, pair => pair.Value);
        var compactPrices = new Dictionary<MarketItemKey, decimal>();
        var ambiguous = new HashSet<MarketItemKey>();
        var essenceNames = new HashSet<string>(ClickItSettings.EssenceAllTableNames, StringComparer.OrdinalIgnoreCase);
        var displayRows = snapshot.DisplayRows.ToBuilder();
        foreach (JToken row in rows)
        {
            string? name = (string?)row["name"];
            string? group = (string?)row["group"];
            decimal? mean = (decimal?)row["mean"];
            if (!string.IsNullOrWhiteSpace(name))
            {
                string category = (string?)row["category"] ?? "compact";
                string variant = (string?)row["type"] ?? string.Empty;
                decimal? displayedPrice = mean is > 0 && snapshot.Rates.ChaosPerDivine is > 0 ? mean / snapshot.Rates.ChaosPerDivine : null;
                if (displayedPrice is <= 0)
                    displayedPrice = null;
                displayRows.Add(new PricingDisplayRow(category, name, variant, mean is > 0 ? mean : null, "chaos", displayedPrice));
                if (displayRows.Count > 100_000)
                    throw new InvalidDataException("Too many poe.watch display rows.");
            }
            if (string.IsNullOrWhiteSpace(name) || !string.Equals(group, "stackable", StringComparison.OrdinalIgnoreCase) ||
                (bool?)row["lowConfidence"] != false || mean is not > 0 || snapshot.Rates.ChaosPerDivine is not > 0)
                continue;
            MarketItemKey key = MarketItemKey.Create(essenceNames.Contains(name) ? MarketItemKind.Essence : MarketItemKind.Currency, name);
            decimal normalized = mean.Value / snapshot.Rates.ChaosPerDivine.Value;
            if (normalized > 0 && !ambiguous.Contains(key))
            {
                if (compactPrices.TryGetValue(key, out decimal existing) && existing != normalized)
                {
                    compactPrices.Remove(key);
                    ambiguous.Add(key);
                }
                else
                    compactPrices[key] = normalized;
            }
            if (compactPrices.Count + ambiguous.Count > 100_000)
                throw new InvalidDataException("Too many poe.watch prices.");
        }
        foreach ((MarketItemKey key, decimal value) in compactPrices)
            prices.TryAdd(key, value);
        return snapshot with
        {
            Prices = prices.ToFrozenDictionary(),
            Coverage = displayRows.Select(row => row.Category).Distinct(StringComparer.OrdinalIgnoreCase).ToImmutableArray(),
            DisplayRows = displayRows.OrderBy(row => row.Name, StringComparer.OrdinalIgnoreCase)
                .ThenBy(row => row.Category, StringComparer.OrdinalIgnoreCase).ToImmutableArray()
        };
    }
}
