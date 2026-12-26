namespace ClickIt.Tests.Shared.Features.Pricing;

using global::ClickIt.Features.Pricing;

[TestClass]
public class PriceCurrencyMathTests
{
    [TestMethod]
    [TestCategory("Regression")]
    public void GoodValueColorsUseVibrantGradientWithClampedEndpoints()
    {
        var rates = new PriceRates(100m, 100m);
        var good = new PricingThresholdSettings { Unit = "chaos", ChaosAmount = 1m };
        PriceCurrencyMath.GoodValueColor(0.001m, good, rates).Should().Be(HostColor.Rgba(255, 72, 72));
        PriceCurrencyMath.GoodValueColor(0.0055m, good, rates).Should().Be(HostColor.Rgba(255, 196, 54));
        PriceCurrencyMath.GoodValueColor(0.01m, good, rates).Should().Be(HostColor.Rgba(88, 255, 122));
        PriceCurrencyMath.GoodValueColor(0.02m, good, rates).Should().Be(HostColor.Rgba(88, 255, 122));
        PriceCurrencyMath.GoodValueColor(0.01m, good, default).Should().Be(Color.White);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void GoodValueUsesItsOwnCurrencyAndDoesNotDependOnCorruptionOrPickupLimits()
    {
        var rates = new PriceRates(100m, 20m);
        var preferences = new PricingPreferences
        {
            Pickup = new() { Enabled = true, Unit = "exalted" },
            ItemGoodValue = new() { Unit = "chaos" },
            Essence = new() { Enabled = true, Unit = "chaos" },
            EssenceGoodValue = new() { Unit = "exalted", ExaltedAmount = 2m }
        };
        var itemUnit = PriceCurrencyMath.ItemCurrency(preferences, true);
        var essenceUnit = PriceCurrencyMath.LowerCurrency(preferences.EssenceGoodValue, PriceCurrency.Chaos);
        PriceCurrencyMath.FormatPrice(0.05m, rates, itemUnit, includeLowerUnit: false).Should().Be("1");
        PriceCurrencyMath.FormatPrice(0.05m, rates, essenceUnit).Should().Be("5 ex");
        PriceCurrencyMath.GoodValueColor(0.02m, preferences.EssenceGoodValue, rates).Should().Be(HostColor.Rgba(88, 255, 122));
        PriceCurrencyMath.GoodValueColor(0.002m, preferences.EssenceGoodValue, rates).Should().Be(HostColor.Rgba(255, 72, 72));
    }

    [TestMethod]
    [TestCategory("Boundary")]
    public void GoodValueThresholdConvertsTheSelectedCurrencyAndRequiresItsRate()
    {
        var rates = new PriceRates(100m, 20m);
        var threshold = new PricingThresholdSettings { Unit = "chaos", ChaosAmount = 1m, ExaltedAmount = 2m, DivineAmount = 3m };

        PriceCurrencyMath.GoodValueThreshold(threshold, rates).Should().Be(0.05m);
        PriceCurrencyMath.GoodValueThreshold(threshold with { Unit = "exalted" }, rates).Should().Be(0.02m);
        PriceCurrencyMath.GoodValueThreshold(threshold with { Unit = "divine" }, default).Should().Be(3m);
        PriceCurrencyMath.GoodValueThreshold(threshold, default).Should().BeNull();
    }

    [DataTestMethod]
    [TestCategory("Regression")]
    [DataRow("chaos", "Chaos")]
    [DataRow("exalted", "Exalted")]
    [DataRow("divine", "Divine")]
    public void ThresholdUsesItsExplicitUnit(string unit, string expected)
        => PriceCurrencyMath.ThresholdCurrency(new() { Unit = unit }).Should().Be(Enum.Parse<PriceCurrency>(expected));

    [TestMethod]
    [TestCategory("Boundary")]
    public void RatesConvertAndClampWithoutRoundingAboveOneDivine()
    {
        var rates = new PriceRates(100.129m, 20m);

        PriceCurrencyMath.EffectiveMaximum(PriceCurrency.Exalted, rates).Should().Be(100.12m);
        PriceCurrencyMath.EffectiveMaximum(PriceCurrency.Chaos, rates).Should().Be(20m);
        PriceCurrencyMath.EffectiveMaximum(PriceCurrency.Divine, rates).Should().Be(10m);
        PriceCurrencyMath.ToDivines(10m, PriceCurrency.Chaos, rates).Should().Be(0.5m);
        PriceCurrencyMath.FromDivines(0.5m, PriceCurrency.Chaos, rates).Should().Be(10m);
    }

    [TestMethod]
    [TestCategory("EdgeCase")]
    public void MissingRatesAndOverflowAreUnavailable()
    {
        var rates = new PriceRates(null, 0m);

        PriceCurrencyMath.EffectiveMaximum(PriceCurrency.Exalted, rates).Should().BeNull();
        PriceCurrencyMath.ToDivines(1m, PriceCurrency.Chaos, rates).Should().BeNull();
        PriceCurrencyMath.ToDivines(-1m, PriceCurrency.Divine, rates).Should().BeNull();
        PriceCurrencyMath.FromDivines(decimal.MaxValue, PriceCurrency.Exalted, new PriceRates(2m, null)).Should().BeNull();
        PriceCurrencyMath.EffectiveMaximum(PriceCurrency.Exalted, new PriceRates(decimal.MaxValue, null)).Should().Be(decimal.MaxValue);
    }

    [TestMethod]
    [TestCategory("Boundary")]
    public void PricesOfAtLeastOneDivineUseDivineEvenWithoutExchangeRates()
    {
        var rates = new PriceRates(100m, 20m);

        PriceCurrencyMath.FormatPrice(0.025m, rates, PriceCurrency.Chaos).Should().Be("0.5 c");
        PriceCurrencyMath.FormatPrice(1m, default, PriceCurrency.Chaos, includeLowerUnit: false).Should().Be("1 div");
        PriceCurrencyMath.FormatPrice(1.01m, default, PriceCurrency.Exalted).Should().Be("1.01 div");
        PriceCurrencyMath.FormatPrice(null, rates, PriceCurrency.Chaos).Should().BeNull();
        PriceCurrencyMath.FormatPrice(0.025m, new PriceRates(100m, null), PriceCurrency.Chaos).Should().BeNull();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void SelectingADivineThresholdUsesTheMechanicDefaultBelowOneDivine()
    {
        var rates = new PriceRates(200m, 20m);
        var good = new PricingThresholdSettings { Unit = "divine", DivineAmount = 2m };
        PriceCurrencyMath.GoodValueThreshold(good, rates).Should().Be(2m);
        PriceCurrencyMath.FormatPrice(0.05m, rates, PriceCurrencyMath.LowerCurrency(good, PriceCurrency.Chaos)).Should().Be("1 c");
        PriceCurrencyMath.FormatPrice(0.05m, rates, PriceCurrencyMath.LowerCurrency(good, PriceCurrency.Exalted)).Should().Be("10 ex");
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void FormatsOverlayAmountsWithoutCurrencySuffix()
    {
        PriceCurrencyMath.FormatAmount(12m).Should().Be("12");
        PriceCurrencyMath.FormatAmount(0.001m).Should().Be("<0.01");
        PriceCurrencyMath.FormatAmount(12m, "ex").Should().Be("12 ex");
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void ShowsExaltedOrbsPerChaosUsingBothDivineRates()
    {
        PriceCurrencyMath.FormatChaosToExaltedRate(new PriceRates(100m, 20m)).Should().Be("5 ex");
        PriceCurrencyMath.FormatChaosToExaltedRate(new PriceRates(1m, 200m)).Should().Be("<0.01 ex");
        PriceCurrencyMath.FormatChaosToExaltedRate(new PriceRates(null, 20m)).Should().BeNull();
        PriceCurrencyMath.FormatChaosToExaltedRate(new PriceRates(100m, 0m)).Should().BeNull();
        PriceCurrencyMath.FormatChaosToExaltedRate(new PriceRates(decimal.MaxValue, 0.01m)).Should().BeNull();
    }
}
