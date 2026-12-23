namespace ClickIt.Tests.Shared.Features.Pricing;

using global::ClickIt.Features.Pricing;
using global::ClickIt.Features.Pricing.Providers;

[TestClass]
public class PoeWatchExchangeParserTests
{
    private sealed class UniqueSupplementHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Uri uri = request.RequestUri!;
            string body = uri.Host == "api.poe.watch"
                ? """{"items":[{"name":"Divine Orb","exalted":{"value":100,"lowConfidence":false}},{"name":"Essence of the Breach","exalted":{"value":2,"lowConfidence":false}}]}"""
                : uri.AbsolutePath.EndsWith("/leagues", StringComparison.Ordinal)
                    ? """[{"id":"Test League","name":"Test League"}]"""
                    : """{"core":{"primary":"divine"},"lines":[{"name":"Test Ring","baseType":"Gold Ring","primaryValue":3}]}""";
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { RequestMessage = request, Content = new StringContent(body) });
        }
    }

    [TestMethod]
    [TestCategory("Regression")]
    public async Task Poe2WatchSupplementKeepsNinjaUniquePricesSeparateFromWatchPrices()
    {
        using var client = new PriceFeedHttpClient(new UniqueSupplementHandler());
        var provider = new PoeWatchPriceProvider(client, TimeProvider.System);
        var snapshot = await provider.FetchAsync(new(PricingHost.PoE2, PricingProvider.PoeWatch, "Test League"), CancellationToken.None);
        snapshot.Market.Provider.Should().Be(PricingProvider.PoeWatch);
        snapshot.DisplayRows.Should().NotContain(row => row.Name == "Test Ring");
        snapshot.ExpeditionUniqueRows.Should().Contain(row => row.Category == "stash:UniqueAccessories" && row.DivinePrice == 3m);
    }

    [DataTestMethod]
    [DataRow("Essence of Abrasion")]
    [DataRow("Lesser Essence of the Body")]
    [DataRow("Essence of the Breach")]
    [TestCategory("Regression")]
    public void UsesEligiblePairsAndCanonicalEssenceQuote(string essence)
    {
        var response = JObject.Parse("""
            {"items":[
              {"name":"Divine Orb","chaos":{"value":20,"lowConfidence":false},"exalted":{"value":100,"lowConfidence":false}},
              {"name":"Test Essence","chaos":{"value":10,"lowConfidence":false,"volume":100,"divineValue":0.5},
               "divine":{"value":0.3,"lowConfidence":false,"volume":1,"usedForCanonicalPrice":true}}
            ]}
            """);
        response["items"]![1]!["name"] = essence;
        var market = new PricingMarket(PricingHost.PoE2, PricingProvider.PoeWatch, "Test League");
        PricingSnapshot snapshot = PoeWatchExchangeParser.Parse(market, response, DateTimeOffset.UtcNow);
        snapshot.Rates.ExaltedPerDivine.Should().Be(100m);
        snapshot.Rates.ChaosPerDivine.Should().Be(20m);
        snapshot.Quote(MarketItemKey.Create(MarketItemKind.Essence, essence), 1).Should().Be(0.3m);
    }

    [TestMethod]
    [TestCategory("EdgeCase")]
    public void RejectsLowConfidenceReference()
    {
        JToken response = JToken.Parse("""{"items":[{"name":"Divine Orb","chaos":{"value":20,"lowConfidence":true}}]}""");
        var market = new PricingMarket(PricingHost.PoE1, PricingProvider.PoeWatch, "Test League");
        Action action = () => PoeWatchExchangeParser.Parse(market, response, DateTimeOffset.UtcNow);
        action.Should().Throw<InvalidDataException>();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void ShowsLowConfidenceRawPriceWithoutAllowingAutomaticQuote()
    {
        string essence = ClickItSettings.GetEssenceTableNames(true)[0];
        var response = JObject.Parse("""
            {"items":[
              {"name":"Divine Orb","exalted":{"value":100,"lowConfidence":false}},
              {"name":"Essence","exalted":{"value":2,"lowConfidence":false}},
              {"name":"Uncertain Orb","exalted":{"value":7,"lowConfidence":true,"usedForCanonicalPrice":true}}
            ]}
            """);
        response["items"]![1]!["name"] = essence;
        var market = new PricingMarket(PricingHost.PoE2, PricingProvider.PoeWatch, "Test League");
        PricingSnapshot snapshot = PoeWatchExchangeParser.Parse(market, response, DateTimeOffset.UtcNow);

        PricingDisplayRow row = snapshot.DisplayRows.Single(item => item.Name == "Uncertain Orb");
        row.SourcePrice.Should().Be(7m);
        row.SourceUnit.Should().Be("exalted");
        row.DivinePrice.Should().BeNull();
        snapshot.Quote(MarketItemKey.Create(MarketItemKind.Currency, "Uncertain Orb"), 1).Should().BeNull();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void CompactStackablesUseChaosRateAndPreserveExchangeQuote()
    {
        var market = new PricingMarket(PricingHost.PoE1, PricingProvider.PoeWatch, "Test League");
        var prices = new Dictionary<MarketItemKey, decimal> { [MarketItemKey.Create(MarketItemKind.Currency, "Existing Orb")] = 0.4m };
        var snapshot = new PricingSnapshot(market, DateTimeOffset.UtcNow, new PriceRates(100m, 20m),
            System.Collections.Frozen.FrozenDictionary.ToFrozenDictionary(prices), ImmutableArray<string>.Empty);
        JToken rows = JToken.Parse("""
            [{"name":"Existing Orb","group":"stackable","mean":1,"lowConfidence":false},
             {"name":"Other Orb","group":"stackable","mean":5,"lowConfidence":false},
             {"name":"Deafening Essence of Greed","group":"stackable","mean":6,"lowConfidence":false},
             {"name":"Low Confidence Orb","group":"stackable","mean":5,"lowConfidence":true},
             {"name":"Ambiguous Item","group":"weapon","mean":5,"lowConfidence":false}]
            """);
        foreach (JToken response in new[] { rows, new JObject { ["items"] = rows.DeepClone() } })
        {
            PricingSnapshot result = PoeWatchPriceProvider.AddCompactPrices(snapshot, response);
            result.Quote(MarketItemKey.Create(MarketItemKind.Currency, "Existing Orb"), 1).Should().Be(0.4m);
            result.Quote(MarketItemKey.Create(MarketItemKind.Currency, "Other Orb"), 1).Should().Be(0.25m);
            result.Quote(MarketItemKey.Create(MarketItemKind.Essence, "Deafening Essence of Greed"), 1).Should().Be(0.3m);
            result.Quote(MarketItemKey.Create(MarketItemKind.Currency, "Low Confidence Orb"), 1).Should().BeNull();
            result.Quote(MarketItemKey.Create(MarketItemKind.Item, "Ambiguous Item"), 1).Should().BeNull();
            result.DisplayRows.Should().Contain(row => row.Name == "Ambiguous Item" && row.SourcePrice == 5m && row.DivinePrice == 0.25m);
            result.DisplayRows.Should().Contain(row => row.Name == "Low Confidence Orb" && row.SourcePrice == 5m);
        }
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void CompactConflictsDoNotDependOnRowOrderAndDoNotOverrideExchange()
    {
        var market = new PricingMarket(PricingHost.PoE1, PricingProvider.PoeWatch, "Test League");
        MarketItemKey exchangeKey = MarketItemKey.Create(MarketItemKind.Currency, "Exchange Orb");
        MarketItemKey conflictKey = MarketItemKey.Create(MarketItemKind.Currency, "Conflicting Orb");
        var prices = new Dictionary<MarketItemKey, decimal> { [exchangeKey] = 0.4m };
        var snapshot = new PricingSnapshot(market, DateTimeOffset.UtcNow, new PriceRates(100m, 20m),
            System.Collections.Frozen.FrozenDictionary.ToFrozenDictionary(prices), ImmutableArray<string>.Empty);
        JArray rows = JArray.Parse("""
            [{"name":"Conflicting Orb","group":"stackable","mean":2,"lowConfidence":false},
             {"name":"Conflicting Orb","group":"stackable","mean":4,"lowConfidence":false},
             {"name":"Exchange Orb","group":"stackable","mean":2,"lowConfidence":false},
             {"name":"Exchange Orb","group":"stackable","mean":4,"lowConfidence":false}]
            """);
        foreach (JToken response in new[] { rows, new JArray(rows.Reverse().Select(row => row.DeepClone())) })
        {
            PricingSnapshot result = PoeWatchPriceProvider.AddCompactPrices(snapshot, response);
            result.Quote(conflictKey, 1).Should().BeNull();
            result.Quote(exchangeKey, 1).Should().Be(0.4m);
            result.DisplayRows.Should().HaveCount(4);
        }
    }

    [TestMethod]
    [TestCategory("Boundary")]
    public void CompactRetainsRawPricesWhenChaosConversionIsUnavailable()
    {
        var market = new PricingMarket(PricingHost.PoE1, PricingProvider.PoeWatch, "Test League");
        var snapshot = new PricingSnapshot(market, DateTimeOffset.UtcNow, new PriceRates(100m, null),
            System.Collections.Frozen.FrozenDictionary.ToFrozenDictionary(new Dictionary<MarketItemKey, decimal>()), ImmutableArray<string>.Empty);
        JToken rows = JToken.Parse("""[{"name":"Example Orb","group":"stackable","mean":5,"lowConfidence":false}]""");
        PricingSnapshot result = PoeWatchPriceProvider.AddCompactPrices(snapshot, rows);
        result.DisplayRows.Single().SourcePrice.Should().Be(5m);
        result.DisplayRows.Single().DivinePrice.Should().BeNull();
        result.Quote(MarketItemKey.Create(MarketItemKind.Currency, "Example Orb"), 1).Should().BeNull();
    }
}
