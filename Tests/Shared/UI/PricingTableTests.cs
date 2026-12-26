namespace ClickIt.Tests.UI;

using global::ClickIt.Features.Pricing;

[TestClass]
public class PricingTableTests
{
    [TestMethod]
    [TestCategory("Scenario")]
    public void IndexSortsAllCategoriesWithoutDiscardingUnpricedVariants()
    {
        var rows = ImmutableArray.Create(
            new PricingDisplayRow("Currency", "Zeta", "", 5m, "chaos", 0.05m),
            new PricingDisplayRow("Uniques", "Alpha", "variant", null, "unavailable", null),
            new PricingDisplayRow("Currency", "Alpha", "", 2m, "chaos", 0.02m));
        PricingTableIndex index = PricingTableIndex.Create(rows, []);
        index.GetRows(PricingTableSort.Price).Select(row => row.Name).Should().Equal("Alpha", "Zeta", "Alpha");
        index.GetRows(PricingTableSort.Item).Should().HaveCount(3);
        index.GetRows(PricingTableSort.Category).Last().SourcePrice.Should().BeNull();
        index.ItemNames.Should().Equal("Alpha", "Zeta");
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void CategorySortUsesVisibleLabels()
    {
        PricingTableIndex index = PricingTableIndex.Create(
            [new("z1", "Item 1", "", null, "chaos", null), new("a2", "Item 2", "", null, "chaos", null)],
            [new("z1", "Alpha"), new("a2", "Zeta"), new("m3", "Middle")]);

        index.CategoryNames.Should().Equal("Alpha", "Zeta");
        index.GetRows(PricingTableSort.Category).Select(row => row.Name).Should().Equal("Item 1", "Item 2");
    }

    [TestMethod]
    [TestCategory("Boundary")]
    public void StatusDistinguishesFreshStaleAndFailedRefresh()
    {
        var time = DateTimeOffset.Parse("2026-01-01T00:00:00Z");
        PricingPanelRenderer.GetStatus(time, time.AddMinutes(14), null).Should().Be("Prices are current.");
        PricingPanelRenderer.GetStatus(time, time.AddMinutes(15), null).Should().Be("Prices are stale. Refresh pending.");
        PricingPanelRenderer.GetStatus(time, time.AddMinutes(2), "HttpRequestException").Should().Contain("failed");
    }

    [TestMethod]
    [TestCategory("Boundary")]
    public void TablePricesUseTheItemCurrencyUntilOneDivine()
    {
        var rates = new PriceRates(100m, 20m);
        var preferences = new PricingPreferences { ItemGoodValue = new() { Unit = "chaos" } };
        var chaos = PriceCurrencyMath.ItemCurrency(preferences, isPoE2: true);
        var exalted = PriceCurrencyMath.ItemCurrency(preferences with { ItemGoodValue = new() { Unit = "exalted" } }, isPoE2: true);
        PriceCurrencyMath.FormatPrice(0.5m, rates, chaos).Should().Be("10 c");
        PriceCurrencyMath.FormatPrice(1m, rates, chaos).Should().Be("1 div");
        PriceCurrencyMath.FormatPrice(0.000001m, rates, exalted).Should().Be("<0.01 ex");
        PriceCurrencyMath.FormatPrice(0.5m, default, exalted).Should().BeNull();
    }
}
