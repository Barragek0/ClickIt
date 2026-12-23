namespace ClickIt.Features.Pricing;

internal sealed class PricingSnapshotStore(string configDirectory, TimeProvider clock)
{
    private const int SchemaVersion = 1;
    private const int MaximumBytes = 32 * 1024 * 1024;
    private const int MaximumAttemptBytes = 128;
    private readonly string _directory = Path.Combine(configDirectory, "PricingCache");

    private sealed record StoredPrice(MarketItemKind Kind, string Name, string Variant, decimal Value);
    private sealed record StoredSnapshot(int Version, PricingMarket Market, DateTimeOffset FetchedAt,
        PriceRates Rates, StoredPrice[] Prices, string[] Coverage, PricingDisplayRow[]? DisplayRows = null,
        PricingCategoryLabel[]? CategoryLabels = null, PricingDisplayRow[]? ExpeditionUniqueRows = null);

    internal (DateTimeOffset? Attempt, DateTimeOffset? RetryUntil) LoadAttemptState(PricingMarket market)
    {
        string path = GetPath(market) + ".attempt";
        if (!File.Exists(path))
            return (null, null);
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (stream.Length > MaximumAttemptBytes)
                return (clock.GetUtcNow(), null);
            using var reader = new StreamReader(stream, Encoding.UTF8);
            string text = reader.ReadToEnd();
            string[] fields = text.Split('\n');
            if (fields.Length is < 1 or > 2 || !DateTimeOffset.TryParseExact(fields[0], "O", CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind, out DateTimeOffset value))
                return (clock.GetUtcNow(), null);
            if (fields.Length == 1)
                return (value, null);
            return DateTimeOffset.TryParseExact(fields[1], "O", CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTimeOffset retry)
                ? (value, retry) : (clock.GetUtcNow(), null);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return (clock.GetUtcNow(), null);
        }
    }

    internal void SaveAttempt(PricingMarket market, DateTimeOffset time, DateTimeOffset? retryUntil = null)
    {
        Directory.CreateDirectory(_directory);
        string path = GetPath(market) + ".attempt";
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                using (var writer = new StreamWriter(stream, new UTF8Encoding(false), leaveOpen: true))
                {
                    writer.Write(time.ToString("O", CultureInfo.InvariantCulture));
                    if (retryUntil.HasValue)
                    {
                        writer.Write('\n');
                        writer.Write(retryUntil.Value.ToString("O", CultureInfo.InvariantCulture));
                    }
                }
                stream.Flush(flushToDisk: true);
            }
            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary))
                File.Delete(temporary);
        }
    }

    public PricingSnapshot? Load(PricingMarket market)
    {
        string path = GetPath(market);
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (stream.Length > MaximumBytes)
                return null;
            using var reader = new StreamReader(stream, Encoding.UTF8);
            using var json = new JsonTextReader(reader) { MaxDepth = 32 };
            StoredSnapshot? stored = JsonSerializer.CreateDefault().Deserialize<StoredSnapshot>(json);
            if (json.Read())
                return null;
            DateTimeOffset now = clock.GetUtcNow();
            if (stored == null || stored.Version != SchemaVersion || stored.Market != market ||
                stored.FetchedAt > now || now - stored.FetchedAt >= TimeSpan.FromHours(2) ||
                stored.Prices == null || stored.Prices.Length > 100_000 || stored.Coverage == null || stored.DisplayRows?.Length > 100_000 || stored.ExpeditionUniqueRows?.Length > 100_000 ||
                stored.Rates.ExaltedPerDivine is <= 0 || stored.Rates.ChaosPerDivine is <= 0)
                return null;

            var prices = new Dictionary<MarketItemKey, decimal>();
            foreach (StoredPrice price in stored.Prices)
            {
                if (price == null || !Enum.IsDefined(price.Kind) || string.IsNullOrWhiteSpace(price.Name) ||
                    price.Variant == null || price.Value <= 0 ||
                    !prices.TryAdd(MarketItemKey.Create(price.Kind, price.Name, price.Variant), price.Value))
                    return null;
            }
            if (stored.Coverage.Any(string.IsNullOrWhiteSpace))
                return null;
            if (stored.CategoryLabels?.Length > 100_000 || stored.CategoryLabels?.Any(category => category == null ||
                string.IsNullOrWhiteSpace(category.Id) || string.IsNullOrWhiteSpace(category.Label)) == true)
                return null;
            if (stored.DisplayRows?.Any(row => row == null || string.IsNullOrWhiteSpace(row.Name) ||
                string.IsNullOrWhiteSpace(row.Category) || string.IsNullOrWhiteSpace(row.SourceUnit) || row.Variant == null ||
                row.SourcePrice is <= 0 || row.DivinePrice is <= 0) == true)
                return null;
            if (stored.ExpeditionUniqueRows?.Any(row => row == null || string.IsNullOrWhiteSpace(row.Name)
                || string.IsNullOrWhiteSpace(row.Category) || string.IsNullOrWhiteSpace(row.SourceUnit) || row.Variant == null
                || row.SourcePrice is <= 0 || row.DivinePrice is <= 0) == true)
                return null;
            return new PricingSnapshot(stored.Market, stored.FetchedAt, stored.Rates, prices.ToFrozenDictionary(), stored.Coverage.ToImmutableArray())
            {
                DisplayRows = stored.DisplayRows?.ToImmutableArray() ?? ImmutableArray<PricingDisplayRow>.Empty,
                ExpeditionUniqueRows = stored.ExpeditionUniqueRows?.ToImmutableArray() ?? ImmutableArray<PricingDisplayRow>.Empty,
                CategoryLabels = stored.CategoryLabels?.ToImmutableArray() ?? ImmutableArray<PricingCategoryLabel>.Empty
            };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or ArgumentException or OverflowException)
        {
            return null;
        }
    }

    public void Save(PricingSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        Directory.CreateDirectory(_directory);
        string path = GetPath(snapshot.Market);
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            var stored = new StoredSnapshot(SchemaVersion, snapshot.Market, snapshot.FetchedAt, snapshot.Rates,
                snapshot.Prices.Select(pair => new StoredPrice(pair.Key.Kind, pair.Key.Name, pair.Key.Variant, pair.Value)).ToArray(),
                snapshot.Coverage.ToArray(), snapshot.DisplayRows.ToArray(), snapshot.CategoryLabels.ToArray(), snapshot.ExpeditionUniqueRows.ToArray());
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                using (var writer = new StreamWriter(stream, new UTF8Encoding(false), leaveOpen: true))
                using (var json = new JsonTextWriter(writer))
                    JsonSerializer.CreateDefault().Serialize(json, stored);
                stream.Flush(flushToDisk: true);
                if (stream.Length > MaximumBytes)
                    throw new InvalidDataException("Pricing snapshot exceeds the size limit.");
            }
            File.Move(temporary, path, overwrite: true);
            Prune(path);
        }
        finally
        {
            if (File.Exists(temporary))
                File.Delete(temporary);
        }
    }

    private string GetPath(PricingMarket market)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(market.League.Trim().ToUpperInvariant()));
        return Path.Combine(_directory, $"pricing-v{SchemaVersion}-{market.Host}-{market.Provider}-{Convert.ToHexString(hash)}.json");
    }

    private void Prune(string activePath)
    {
        FileInfo[] files = new DirectoryInfo(_directory).GetFiles($"pricing-v{SchemaVersion}-*.json")
            .Where(file => Regex.IsMatch(file.Name, @"\Apricing-v1-(PoE1|PoE2)-(PoeWatch|PoeNinja|Poe2Scout)-[0-9A-F]{64}\.json\z", RegexOptions.CultureInvariant))
            .OrderByDescending(file => file.LastWriteTimeUtc).ToArray();
        DateTimeOffset cutoff = clock.GetUtcNow() - TimeSpan.FromDays(7);
        for (int index = 0; index < files.Length; index++)
        {
            if (!string.Equals(files[index].FullName, activePath, StringComparison.OrdinalIgnoreCase) &&
                (index >= 12 || files[index].LastWriteTimeUtc < cutoff.UtcDateTime))
                files[index].Delete();
        }
    }
}
