namespace ClickIt.Tests.Shared.Features.Pricing;

using global::ClickIt.Features.Pricing;
using global::ClickIt.Features.Pricing.Providers;
using global::ClickIt.Features.Labels.Inventory;

[TestClass]
public class Poe2ScoutPriceProviderTests
{
    private sealed class Handler(bool repeatPage = false, bool unpricedDuplicate = false) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            string path = request.RequestUri!.AbsolutePath;
            string query = request.RequestUri.Query;
            string body = path.EndsWith("/Leagues", StringComparison.Ordinal) ? "[{\"Value\":\"Test League\",\"ShortName\":\"test\"}]"
                : path.EndsWith("/Categories", StringComparison.Ordinal) ? "{\"CurrencyCategories\":[{\"ApiId\":\"currency\"},{\"ApiId\":\"essences\",\"Label\":\"Essences\"}],\"UniqueCategories\":[{\"ApiId\":\"weapon\"}]}"
                : path.Contains("/Uniques/", StringComparison.Ordinal) ? "{\"CurrentPage\":1,\"Pages\":1,\"Items\":[{\"Name\":\"Test Unique\",\"Type\":\"War Staff\",\"ItemMetadata\":\"Metadata/Items/Test\",\"CurrentPrice\":50},{\"Name\":\"Ambiguous Unique\",\"ItemMetadata\":{\"base_type\":\"Runic Fork\"},\"CurrentPrice\":5}]}"
                : query.Contains("category=currency", StringComparison.OrdinalIgnoreCase)
                    ? """
                      {"CurrentPage":1,"Pages":1,"Items":[
                        {"Text":"Exalted Orb","CurrentPrice":1},
                        {"Text":"Divine Orb","CurrentPrice":100},
                        {"Text":"Chaos Orb","CurrentPrice":5},
                        {"Text":"Example Orb","BaseItemTypeId":"Metadata/Items/Currency/First","ItemMetadata":{"base_type":"Example Orb"},"CurrentPrice":50},
                        {"Text":"Example Orb","BaseItemTypeId":"Metadata/Items/Currency/Second","ItemMetadata":{"base_type":"Example Orb"},"CurrentPrice":10},
                        {"Text":"Other Orb","BaseItemTypeId":"Metadata/Items/Currency/Second","CurrentPrice":12}
                      ]}
                      """
                    : repeatPage ? $"{{\"CurrentPage\":{(query.Contains("page=2") ? 2 : 1)},\"Pages\":2,\"Items\":[{{\"Text\":\"Essence of Test\",\"CurrentPrice\":10}}]}}"
                    : "{\"CurrentPage\":1,\"Pages\":1,\"Items\":[{\"Text\":\"Essence of Test\",\"CurrentPrice\":10}]}";
            if (unpricedDuplicate) body = body.Replace(",\"CurrentPrice\":12", string.Empty, StringComparison.Ordinal);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { RequestMessage = request, Content = new StringContent(body) });
        }
    }

    [TestMethod]
    [TestCategory("Scenario")]
    public async Task ConvertsCurrencyAndEssencePricesFromExaltedReference()
    {
        using var client = new PriceFeedHttpClient(new Handler());
        var provider = new Poe2ScoutPriceProvider(client, TimeProvider.System);
        var market = new PricingMarket(PricingHost.PoE2, PricingProvider.Poe2Scout, "Test League");
        PricingSnapshot snapshot = await provider.FetchAsync(market, CancellationToken.None);
        snapshot.Rates.ExaltedPerDivine.Should().Be(100m);
        snapshot.Rates.ChaosPerDivine.Should().Be(20m);
        snapshot.Quote(MarketItemKey.Create(MarketItemKind.Essence, "Essence of Test"), 2).Should().Be(0.2m);
        var essence = WorldItemPriceFactReader.Create("Metadata/Items/Currency/CurrencyEssenceTest", "Essence of Test", 2, true);
        GroundItemPricePolicy.Quote(snapshot, essence!.Value).Should().Be(0.2m);
        snapshot.Quote(MarketItemKey.Create(MarketItemKind.Item, "Test Unique", "Metadata/Items/Test"), 1).Should().Be(0.5m);
        snapshot.DisplayRows.Should().Contain(row => row.Name == "Test Unique" && row.Variant == "War Staff");
        snapshot.Quote(MarketItemKey.Create(MarketItemKind.Item, "Ambiguous Unique"), 1).Should().BeNull();
        snapshot.DisplayRows.Should().Contain(row => row.Name == "Ambiguous Unique" && row.Variant == "Runic Fork"
            && row.SourcePrice == 5m && row.DivinePrice == 0.05m);
        snapshot.CategoryLabels.Should().ContainSingle().Which.Should().Be(new PricingCategoryLabel("Currencies:essences", "Essences"));
    }

    [DataTestMethod]
    [TestCategory("Regression")]
    [DataRow(false)]
    [DataRow(true)]
    public async Task PickupUsesExactScoutMetadataForSameNameVariants(bool unpricedDuplicate)
    {
        using var client = new PriceFeedHttpClient(new Handler(unpricedDuplicate: unpricedDuplicate));
        var provider = new Poe2ScoutPriceProvider(client, TimeProvider.System);
        var market = new PricingMarket(PricingHost.PoE2, PricingProvider.Poe2Scout, "Test League");
        PricingSnapshot snapshot = await provider.FetchAsync(market, CancellationToken.None);
        var preferences = new PricingPreferences
        {
            PoE2Source = "poe2scout",
            Pickup = new() { Enabled = true, Unit = "divine", DivineAmount = 0.3m }
        };
        GroundItemPriceFacts? first = WorldItemPriceFactReader.Create("Metadata/Items/Currency/First", "Example Orb", 1, true);
        GroundItemPriceFacts? second = WorldItemPriceFactReader.Create("Metadata/Items/Currency/Second", "Example Orb", 1, true);
        GroundItemPriceFacts? unknown = WorldItemPriceFactReader.Create("Metadata/Items/Currency/Unknown", "Example Orb", 1, true);

        GroundItemPricePolicy.Evaluate(preferences, true, snapshot, first).Should().Be(PricingDecision.Allowed);
        GroundItemPricePolicy.Evaluate(preferences, true, snapshot, second).Should().Be(PricingDecision.Rejected);
        GroundItemPricePolicy.Evaluate(preferences, true, snapshot, unknown).Should().Be(PricingDecision.Unavailable);
        GroundItemPricePolicy.Quote(snapshot, first!.Value with { Key = MarketItemKey.Create(MarketItemKind.Currency, "Renamed Orb") }).Should().Be(0.5m);
        GroundItemPricePolicy.Quote(snapshot, second!.Value with { Key = MarketItemKey.Create(MarketItemKind.Currency, "Renamed Orb") }).Should().BeNull();
    }

    [TestMethod]
    [TestCategory("EdgeCase")]
    public async Task RejectsRepeatedPage()
    {
        using var client = new PriceFeedHttpClient(new Handler(repeatPage: true));
        var provider = new Poe2ScoutPriceProvider(client, TimeProvider.System);
        var market = new PricingMarket(PricingHost.PoE2, PricingProvider.Poe2Scout, "Test League");
        await FluentActions.Invoking(() => provider.FetchAsync(market, CancellationToken.None)).Should().ThrowAsync<InvalidDataException>();
    }
}
