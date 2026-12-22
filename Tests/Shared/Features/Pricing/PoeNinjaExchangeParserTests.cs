namespace ClickIt.Tests.Shared.Features.Pricing;

using global::ClickIt.Features.Pricing;
using global::ClickIt.Features.Pricing.Providers;

[TestClass]
public class PoeNinjaExchangeParserTests
{
    [TestMethod]
    [TestCategory("Regression")]
    public void UsesCurrencyRowsAndTreatsCoreRatesAsUnitsPerPrimary()
    {
        JToken response = JToken.Parse("""
            {"core":{"primary":"exalted","rates":{"chaos":0.5},"items":[
              {"id":"divine","name":"Divine Orb"},{"id":"other","name":"Other Orb"}]},
             "lines":[{"id":"divine","primaryValue":100},{"id":"other","primaryValue":5}]}
            """);
        var result = PoeNinjaExchangeParser.ParseCurrency(response);
        result.Rates.ExaltedPerDivine.Should().Be(100m);
        result.Rates.ChaosPerDivine.Should().Be(50m);
        result.Prices[MarketItemKey.Create(MarketItemKind.Currency, "Other Orb")].Should().Be(0.05m);
    }

    [TestMethod]
    [TestCategory("EdgeCase")]
    public void MissingDivineReferenceDoesNotInventAnExchangeRate()
    {
        JToken response = JToken.Parse("""{"core":{"primary":"chaos","rates":{},"items":[]},"lines":[]}""");
        Action action = () => PoeNinjaExchangeParser.ParseCurrency(response);
        action.Should().Throw<InvalidDataException>();
    }

    [TestMethod]
    [TestCategory("Boundary")]
    public void CategoryUsesItsOwnDivineCrossRateAndRejectsMissingBasis()
    {
        JToken response = JToken.Parse("""
            {"core":{"primary":"chaos","rates":{"divine":0.01},"items":[{"id":"chaos","name":"Chaos Orb"}]},
             "items":[{"id":"essence","name":"Test Essence"},{"id":"unpriced","name":"Unpriced Essence"}],
             "lines":[{"id":"essence","primaryValue":5}]}
            """);
        var prices = new Dictionary<MarketItemKey, decimal>();
        PoeNinjaExchangeParser.AddCategory(response, MarketItemKind.Essence, new PriceRates(50m, 100m), prices).Should().Be(1);
        prices[MarketItemKey.Create(MarketItemKind.Essence, "Test Essence")].Should().Be(0.05m);
        var table = PoeNinjaExchangeParser.DisplayCategory(response, "Essence", new PriceRates(50m, 100m)).ToArray();
        table.Should().ContainSingle(row => row.Name == "Test Essence" && row.SourcePrice == 5m && row.DivinePrice == 0.05m && row.SourceUnit == "chaos");
        table.Should().ContainSingle(row => row.Name == "Unpriced Essence" && row.SourcePrice == null);
        table.Should().NotContain(row => row.Name == "Chaos Orb");
        response["core"]!["primary"] = "other";
        response["core"]!["rates"] = new JObject();
        Action action = () => PoeNinjaExchangeParser.AddCategory(response, MarketItemKind.Essence, new PriceRates(50m, 100m), prices);
        action.Should().Throw<InvalidDataException>();
    }
}
