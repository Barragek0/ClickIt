namespace ClickIt.Features.Pricing.Providers;

internal sealed class PoeNinjaPriceProvider(PriceFeedHttpClient client, TimeProvider clock) : IPriceProvider
{
    private static readonly string[] PoE1Exchange = ["Essence", "Fragment", "Runegraft", "AllflameEmber", "Tattoo", "Omen", "DjinnCoin", "Ducat", "EnshroudingCrystal", "DivinationCard", "Artifact", "Oil", "DeliriumOrb", "Scarab", "Astrolabe", "Thread", "Fossil", "Resonator"];
    private static readonly string[] PoE2Exchange = ["Essences", "Fragments", "Abyss", "UncutGems", "LineageSupportGems", "SoulCores", "Idols", "Runes", "Ritual", "Expedition", "Delirium", "Breach", "Verisium", "Forgemarks"];
    private static readonly string[] PoE1Stash = ["Wombgift", "Corpse", "Viscera", "Incubator", "UniqueWeapon", "UniqueArmour", "UniqueAccessory", "UniqueFlask", "UniqueJewel", "ForbiddenJewel", "ShrineBelt", "UniqueTincture", "UniqueRelic", "SkillGem", "ImbuedGem", "ClusterJewel", "Map", "BlightedMap", "BlightRavagedMap", "UniqueMap", "ValdoMap", "Invitation", "Memory", "IncursionTemple", "ScryingOrb", "BaseType", "Flask", "Beast", "Vial"];
    internal static readonly string[] PoE2Stash = ["UniqueWeapons", "UniqueArmours", "UniqueAccessories", "UniqueFlasks", "UniqueCharms", "UniqueJewels", "UniqueSanctumRelics", "UniqueTablets", "PrecursorTablets"];

    public async Task<PricingSnapshot> FetchAsync(PricingMarket market, CancellationToken cancellationToken)
    {
        if (market.Provider != PricingProvider.PoeNinja || string.IsNullOrWhiteSpace(market.League))
            throw new ArgumentException("Invalid poe.ninja market.", nameof(market));
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromMinutes(4));
        string game = market.Host == PricingHost.PoE1 ? "poe1" : "poe2";
        string root = $"https://poe.ninja/{game}/api/economy";
        JToken leagues = await client.GetJsonAsync(new Uri($"{root}/leagues"), timeout.Token).ConfigureAwait(false);
        if (leagues is not JArray list)
            throw new InvalidDataException("Invalid poe.ninja league list.");
        JToken[] matches = list.Where(item => string.Equals((string?)item["id"], market.League, StringComparison.OrdinalIgnoreCase)
            || string.Equals((string?)item["name"], market.League, StringComparison.OrdinalIgnoreCase)).ToArray();
        if (matches.Length != 1 || string.IsNullOrWhiteSpace((string?)matches[0]["id"]))
            throw new InvalidDataException("The selected league is unavailable or ambiguous.");
        string league = Uri.EscapeDataString((string)matches[0]["id"]!);
        string endpoint = $"{root}/exchange/current/overview?league={league}&type=";
        JToken currency = await client.GetJsonAsync(new Uri(endpoint + "Currency"), timeout.Token).ConfigureAwait(false);
        PoeNinjaExchangeParser.Result reference = PoeNinjaExchangeParser.ParseCurrency(currency);
        var prices = reference.Prices.ToDictionary(pair => pair.Key, pair => pair.Value);
        var displayRows = new List<PricingDisplayRow>(PoeNinjaExchangeParser.DisplayCategory(currency, "Currency", reference.Rates));
        var coverage = ImmutableArray.CreateBuilder<string>();
        coverage.Add("Currency");
        foreach (string category in market.Host == PricingHost.PoE1 ? PoE1Exchange : PoE2Exchange)
        {
            JToken response = await client.GetJsonAsync(new Uri(endpoint + Uri.EscapeDataString(category)), timeout.Token).ConfigureAwait(false);
            MarketItemKind kind = category.StartsWith("Essence", StringComparison.Ordinal) ? MarketItemKind.Essence : MarketItemKind.Currency;
            int count = PoeNinjaExchangeParser.AddCategory(response, kind, reference.Rates, prices);
            displayRows.AddRange(PoeNinjaExchangeParser.DisplayCategory(response, category, reference.Rates));
            if (displayRows.Count > 100_000)
                throw new InvalidDataException("Too many poe.ninja display rows.");
            if (kind == MarketItemKind.Essence && count == 0)
                throw new InvalidDataException("The poe.ninja essence feed is unavailable.");
            coverage.Add(category);
        }
        string stashEndpoint = $"{root}/stash/current/item/overview?league={league}&type=";
        foreach (string category in market.Host == PricingHost.PoE1 ? PoE1Stash : PoE2Stash)
        {
            JToken response = await client.GetJsonAsync(new Uri(stashEndpoint + Uri.EscapeDataString(category)), timeout.Token).ConfigureAwait(false);
            ImmutableArray<PricingDisplayRow> stashRows = PoeNinjaStashParser.Parse(response, market.Host, category, reference.Rates, prices);
            displayRows.AddRange(stashRows);
            if (displayRows.Count > 100_000)
                throw new InvalidDataException("Too many poe.ninja display rows.");
            coverage.Add("stash:" + category);
        }
        if (market.Host == PricingHost.PoE1)
        {
            string stashCurrencyEndpoint = $"{root}/stash/current/currency/overview?league={league}&type=";
            foreach (string type in new[] { "Currency", "Fragment" })
            {
                JToken response = await client.GetJsonAsync(new Uri(stashCurrencyEndpoint + type), timeout.Token).ConfigureAwait(false);
                string category = "stash:" + type;
                displayRows.AddRange(PoeNinjaStashParser.AddCurrencyOverview(response, category, reference.Rates, prices));
                if (displayRows.Count > 100_000 || prices.Count > 100_000)
                    throw new InvalidDataException("Too many poe.ninja prices.");
                coverage.Add(category);
            }
        }
        return new PricingSnapshot(market, clock.GetUtcNow(), reference.Rates, prices.ToFrozenDictionary(), coverage.ToImmutable())
        {
            CategoryLabels = coverage.Select(id => new PricingCategoryLabel(id, GetCategoryLabel(id))).ToImmutableArray(),
            DisplayRows = displayRows.OrderBy(row => row.Name, StringComparer.OrdinalIgnoreCase)
                .ThenBy(row => row.Category, StringComparer.OrdinalIgnoreCase).ToImmutableArray()
        };
    }

    private static string GetCategoryLabel(string id)
    {
        bool stash = id.StartsWith("stash:", StringComparison.Ordinal);
        string type = stash ? id[6..] : id;
        string label = type switch
        {
            "Fragment" or "Fragments" => "Fragments",
            "Runegraft" => "Runegrafts",
            "AllflameEmber" => "Allflame Embers",
            "Tattoo" => "Tattoos",
            "Omen" or "Ritual" => "Omens",
            "DjinnCoin" => "Djinn Coins",
            "Ducat" => "Ducats",
            "EnshroudingCrystal" => "Enshrouding Crystals",
            "DivinationCard" => "Divination Cards",
            "Artifact" => "Artifacts",
            "Oil" => "Oils",
            "DeliriumOrb" => "Delirium Orbs",
            "Scarab" => "Scarabs",
            "Astrolabe" => "Astrolabes",
            "Thread" => "Threads",
            "Fossil" => "Fossils",
            "Resonator" => "Resonators",
            "Essence" or "Essences" => "Essences",
            "Abyss" => "Abyssal Bones",
            "UncutGems" => "Uncut Gems",
            "LineageSupportGems" => "Lineage Gems",
            "SoulCores" => "Soul Cores",
            "Delirium" => "Liquid Emotions",
            "Breach" => "Catalysts",
            "Forgemarks" => "Forgemarks & Bloodmarks",
            "Wombgift" => "Wombgifts",
            "Corpse" => "Corpses",
            "Incubator" => "Incubators",
            "UniqueWeapon" or "UniqueWeapons" => "Unique Weapons",
            "UniqueArmour" or "UniqueArmours" => "Unique Armours",
            "UniqueAccessory" or "UniqueAccessories" => "Unique Accessories",
            "UniqueFlask" or "UniqueFlasks" => "Unique Flasks",
            "UniqueCharm" or "UniqueCharms" => "Unique Charms",
            "UniqueJewel" or "UniqueJewels" => "Unique Jewels",
            "ForbiddenJewel" => "Forbidden Jewels",
            "ShrineBelt" => "Shrine Belts",
            "UniqueTincture" => "Unique Tinctures",
            "UniqueRelic" or "UniqueSanctumRelics" => "Unique Relics",
            "UniqueTablets" => "Unique Tablets",
            "PrecursorTablets" => "Precursor Tablets",
            "SkillGem" => "Skill Gems",
            "ImbuedGem" => "Imbued Gems",
            "ClusterJewel" => "Cluster Jewels",
            "Map" => "Maps",
            "BlightedMap" => "Blighted Maps",
            "BlightRavagedMap" => "Blight-ravaged Maps",
            "UniqueMap" => "Unique Maps",
            "ValdoMap" => "Valdo Maps",
            "Invitation" => "Invitations",
            "Memory" => "Memories",
            "IncursionTemple" => "Temples",
            "ScryingOrb" => "Scrying Orbs",
            "BaseType" => "Base Types",
            "Flask" => "Flasks",
            "Beast" => "Beasts",
            "Vial" => "Vials",
            _ => type
        };
        return id is "stash:Currency" or "stash:Fragment" ? $"{label} (Stash)" : label;
    }
}
