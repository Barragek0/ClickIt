namespace ClickIt.Tests.Shared.Features.Pricing;

using global::ClickIt.Features.Pricing;
using global::ClickIt.Features.Pricing.Providers;

[TestClass]
public class PoeNinjaStashParserTests
{
    [TestMethod]
    [TestCategory("Regression")]
    public void SkillGemQuotesRequireAnExactAndUnambiguousVariant()
    {
        JToken response = JToken.Parse("""
            {"lines":[
              {"name":"Fireball","gemLevel":20,"variant":"20","chaosValue":1},
              {"name":"Fireball","gemLevel":20,"gemQuality":20,"variant":"20/20","chaosValue":15},
              {"name":"Fireball","gemLevel":20,"gemQuality":20,"corrupted":true,"variant":"20/20c","chaosValue":25},
              {"name":"Fireball","gemLevel":20,"gemQuality":20,"corrupted":true,"variant":"20/20c","chaosValue":26},
              {"name":"Fireball","gemLevel":21,"gemQuality":23,"corrupted":true,"variant":"21/23c","chaosValue":50},
              {"name":"Fireball","gemLevel":20,"gemQuality":23,"corrupted":true,"variant":"20/23c Imbued","chaosValue":100}
            ]}
            """);
        var prices = new Dictionary<MarketItemKey, decimal>();
        var rates = new PriceRates(100m, 200m);
        PoeNinjaStashParser.Parse(response, PricingHost.PoE1, "SkillGem", rates, prices).Should().HaveCount(6);
        prices[MarketItemKey.CreatePoE1SkillGem("Fireball", 20, 0, false)!.Value].Should().Be(0.005m);
        prices[MarketItemKey.CreatePoE1SkillGem("Fireball", 20, 20, false)!.Value].Should().Be(0.075m);
        prices[MarketItemKey.CreatePoE1SkillGem("Fireball", 21, 23, true)!.Value].Should().Be(0.25m);
        prices.Should().NotContainKey(MarketItemKey.CreatePoE1SkillGem("Fireball", 20, 20, true)!.Value);
        prices.Should().NotContainKey(MarketItemKey.CreatePoE1SkillGem("Fireball", 20, 23, true)!.Value);

        var imbuedPrices = new Dictionary<MarketItemKey, decimal>();
        PoeNinjaStashParser.Parse(response, PricingHost.PoE1, "ImbuedGem", rates, imbuedPrices).Should().HaveCount(6);
        imbuedPrices.Should().BeEmpty();
    }

    private sealed class OverviewHandler : HttpMessageHandler
    {
        public List<Uri> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Uri uri = request.RequestUri!;
            Requests.Add(uri);
            string body = (uri.AbsolutePath, uri.Query) switch
            {
                (_, "") => """[{"id":"Test League","name":"Test League"}]""",
                (string path, string query) when path.Contains("/exchange/") && query.EndsWith("&type=Currency") =>
                    """{"core":{"primary":"chaos","rates":{"divine":0.01},"items":[{"id":"orb","name":"Example Orb"}]},"lines":[{"id":"orb","primaryValue":20}]}""",
                (string path, string query) when path.Contains("/exchange/") &&
                    (query.EndsWith("&type=Essence") || query.EndsWith("&type=Essences")) =>
                    """{"core":{"primary":"divine","items":[{"id":"essence","name":"Example Essence"}]},"lines":[{"id":"essence","primaryValue":0.1}]}""",
                (string path, string query) when path.Contains("/stash/current/currency/") && query.EndsWith("&type=Currency") =>
                    """{"lines":[{"currencyTypeName":"Example Orb","detailsId":"example-orb","chaosEquivalent":40},{"currencyTypeName":"Stash Orb","chaosEquivalent":25}]}""",
                (string path, _) when path.Contains("/stash/current/currency/") =>
                    """{"lines":[{"currencyTypeName":"Unpriced Fragment"},{"currencyTypeName":"Ambiguous Fragment","chaosEquivalent":20},{"currencyTypeName":"Ambiguous Fragment","chaosEquivalent":30}]}""",
                _ => """{"lines":[]}"""
            };
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { RequestMessage = request, Content = new StringContent(body) });
        }
    }

    [DataTestMethod]
    [DataRow(false)]
    [DataRow(true)]
    [TestCategory("Regression")]
    public async Task StashCurrencyCoverageIsPoE1OnlyAndPreservesExchangePrices(bool isPoE2)
    {
        var handler = new OverviewHandler();
        using var client = new PriceFeedHttpClient(handler);
        var provider = new PoeNinjaPriceProvider(client, TimeProvider.System);
        var market = new PricingMarket(isPoE2 ? PricingHost.PoE2 : PricingHost.PoE1, PricingProvider.PoeNinja, "Test League");
        PricingSnapshot snapshot = await provider.FetchAsync(market, CancellationToken.None);

        snapshot.Quote(MarketItemKey.Create(MarketItemKind.Currency, "Example Orb"), 1).Should().Be(0.2m);
        Uri[] requests = handler.Requests.Where(uri => uri.AbsolutePath.Contains("/stash/current/currency/")).ToArray();
        if (isPoE2)
        {
            requests.Should().BeEmpty();
            snapshot.DisplayRows.Should().NotContain(row => row.Category == "stash:Currency" || row.Category == "stash:Fragment");
            return;
        }

        requests.Select(uri => uri.Query).Should().Equal("?league=Test%20League&type=Currency", "?league=Test%20League&type=Fragment");
        snapshot.DisplayRows.Should().Contain(row => row.Category == "stash:Currency" && row.Name == "Example Orb" && row.SourcePrice == 40m);
        snapshot.DisplayRows.Should().Contain(row => row.Category == "stash:Fragment" && row.Name == "Unpriced Fragment" && row.SourcePrice == null);
        snapshot.DisplayRows.Count(row => row.Name == "Ambiguous Fragment").Should().Be(2);
        snapshot.Quote(MarketItemKey.Create(MarketItemKind.Currency, "Ambiguous Fragment"), 1).Should().BeNull();
        snapshot.Quote(MarketItemKey.Create(MarketItemKind.Currency, "Stash Orb"), 1).Should().Be(0.25m);
    }

    [TestMethod]
    [TestCategory("Scenario")]
    public void ParsesBothHostPriceBasesAndPreservesVariants()
    {
        JToken poe1 = JToken.Parse("""{"lines":[{"name":"Test Unique","baseType":"Sword","links":6,"chaosValue":50}]}""");
        JToken poe2 = JToken.Parse("""{"core":{"primary":"exalted","rates":{"divine":0.01}},"lines":[{"name":"Test Unique","variant":"Roll A","primaryValue":25}]}""");
        var rates = new PriceRates(100m, 200m);
        PricingDisplayRow first = PoeNinjaStashParser.Parse(poe1, PricingHost.PoE1, "UniqueWeapon", rates).Single();
        first.SourceUnit.Should().Be("chaos");
        first.DivinePrice.Should().Be(0.25m);
        first.Variant.Should().Contain("Sword").And.Contain("links: 6");
        PricingDisplayRow second = PoeNinjaStashParser.Parse(poe2, PricingHost.PoE2, "UniqueWeapons", rates).Single();
        second.SourceUnit.Should().Be("exalted");
        second.DivinePrice.Should().Be(0.25m);
        second.Variant.Should().Contain("Roll A");
    }

    [TestMethod]
    [TestCategory("EdgeCase")]
    public void EmptyPoE2CategoryNeedsNoCoreButNonemptyCategoryDoes()
    {
        var rates = new PriceRates(100m, 20m);
        PoeNinjaStashParser.Parse(JToken.Parse("""{"lines":[]}"""), PricingHost.PoE2, "UniqueArmours", rates).Should().BeEmpty();
        Action action = () => PoeNinjaStashParser.Parse(JToken.Parse("""{"lines":[{"name":"Example","primaryValue":1}]}"""), PricingHost.PoE2, "UniqueArmours", rates);
        action.Should().Throw<InvalidDataException>();
    }

    [TestMethod]
    [TestCategory("Boundary")]
    public void PreservesRawStashPriceWhenConversionIsUnavailable()
    {
        JToken poe1 = JToken.Parse("""{"lines":[{"name":"Example","chaosValue":50}]}""");
        JToken poe2 = JToken.Parse("""{"core":{"primary":"exalted"},"lines":[{"name":"Example","primaryValue":25}]}""");
        var rates = new PriceRates(null, null);
        PricingDisplayRow first = PoeNinjaStashParser.Parse(poe1, PricingHost.PoE1, "UniqueWeapon", rates).Single();
        PricingDisplayRow second = PoeNinjaStashParser.Parse(poe2, PricingHost.PoE2, "UniqueWeapons", rates).Single();
        first.SourcePrice.Should().Be(50m);
        first.SourceUnit.Should().Be("chaos");
        first.DivinePrice.Should().BeNull();
        second.SourcePrice.Should().Be(25m);
        second.SourceUnit.Should().Be("exalted");
        second.DivinePrice.Should().BeNull();
    }
}
