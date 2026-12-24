namespace ClickIt.Tests.Shared.Features.Pricing;

using global::ClickIt.Features.Pricing;

[TestClass]
public class PriceCurrencyMathTests
{
    [TestMethod]
    [TestCategory("Regression")]
    public void GoodValueColorsUseVibrantGradientWithClampedEndpoints()
    {
        var preferences = new PricingPreferences();
        var rates = new PriceRates(100m, 100m);
        var good = new PricingThresholdSettings { Unit = "chaos", ChaosAmount = 1m };
        PriceCurrencyMath.GoodValueColor(0.001m, good, preferences, rates, true).Should().Be(HostColor.Rgba(255, 72, 72));
        PriceCurrencyMath.GoodValueColor(0.0055m, good, preferences, rates, true).Should().Be(HostColor.Rgba(255, 196, 54));
        PriceCurrencyMath.GoodValueColor(0.01m, good, preferences, rates, true).Should().Be(HostColor.Rgba(88, 255, 122));
        PriceCurrencyMath.GoodValueColor(0.02m, good, preferences, rates, true).Should().Be(HostColor.Rgba(88, 255, 122));
        PriceCurrencyMath.GoodValueColor(0.01m, good, preferences, default, true).Should().Be(Color.White);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void GoodValueUsesItsOwnCurrencyAndDoesNotDependOnCorruptionOrPickupLimits()
    {
        var preferences = new PricingPreferences { Essence = new() { Enabled = true, Unit = "divine", DivineAmount = 5m } };
        var good = new PricingThresholdSettings { Unit = "exalted", ExaltedAmount = 2m };
        var rates = new PriceRates(100m, 20m);
        Color color = PriceCurrencyMath.GoodValueColor(0.02m, good, preferences, rates, true);
        color.Should().Be(HostColor.Rgba(88, 255, 122));
        PriceCurrencyMath.GoodValueColor(0.02m, good, preferences with { Essence = new() { Enabled = false } }, rates, true).Should().Be(color);
        PriceCurrencyMath.GoodValueColor(0.002m, good, preferences, rates, true).Should().Be(HostColor.Rgba(255, 72, 72));
    }

    [TestMethod]
    [TestCategory("Boundary")]
    public void GoodValueThresholdConvertsTheSelectedCurrencyAndRequiresItsRate()
    {
        var preferences = new PricingPreferences { PoE2Structure = "chaos-divine" };
        var rates = new PriceRates(100m, 20m);
        var threshold = new PricingThresholdSettings { Unit = "chaos", ChaosAmount = 1m, ExaltedAmount = 2m, DivineAmount = 3m };

        PriceCurrencyMath.GoodValueThreshold(threshold, preferences, rates, true).Should().Be(0.05m);
        PriceCurrencyMath.GoodValueThreshold(threshold with { Unit = "exalted" }, preferences, rates, true).Should().Be(0.02m);
        PriceCurrencyMath.GoodValueThreshold(threshold with { Unit = "divine" }, preferences, default, true).Should().Be(3m);
        PriceCurrencyMath.GoodValueThreshold(threshold, preferences, default, true).Should().BeNull();
    }

    [DataTestMethod]
    [TestCategory("Regression")]
    [DataRow(false, "exalted-divine", "chaos", "Chaos")]
    [DataRow(true, "exalted-divine", "chaos", "Chaos")]
    [DataRow(true, "chaos-divine", "exalted", "Exalted")]
    [DataRow(true, "chaos-divine", "divine", "Divine")]
    [DataRow(false, "exalted-divine", "automatic", "Exalted")]
    [DataRow(true, "chaos-divine", "automatic", "Chaos")]
    [DataRow(true, "chaos-divine", "lower", "Chaos")]
    public void ThresholdUsesSavedUnitIndependentlyOfDisplayStructure(bool isPoE2, string structure, string unit, string expected)
    {
        var threshold = new PricingThresholdSettings { Unit = unit };
        var preferences = new PricingPreferences { PoE2Structure = structure, Pickup = threshold, Essence = threshold };

        PriceCurrencyMath.ThresholdCurrency(preferences.Pickup, preferences, isPoE2).Should().Be(Enum.Parse<PriceCurrency>(expected));
        PriceCurrencyMath.ThresholdCurrency(preferences.Essence, preferences, isPoE2).Should().Be(Enum.Parse<PriceCurrency>(expected));
    }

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
    public void EssenceRowsUseChaosAndOnlyTotalsSwitchToDivineAboveOne()
    {
        var rates = new PriceRates(100m, 20m);

        PriceCurrencyMath.FormatEssenceAmount(0.025m, rates, total: false, new PricingPreferences(), isPoE2: true).Should().Be("0.5 c");
        PriceCurrencyMath.FormatEssenceAmount(1.2m, rates, total: false, new PricingPreferences(), isPoE2: true).Should().Be("24 c");
        PriceCurrencyMath.FormatEssenceAmount(0.05m, rates, total: true, new PricingPreferences(), isPoE2: true).Should().Be("1 c");
        PriceCurrencyMath.FormatEssenceAmount(1m, rates, total: true, new PricingPreferences(), isPoE2: true).Should().Be("20 c");
        PriceCurrencyMath.FormatEssenceAmount(1.01m, rates, total: true, new PricingPreferences(), isPoE2: true).Should().Be("1.01 div");
        PriceCurrencyMath.FormatEssenceAmount(null, rates, total: true, new PricingPreferences(), isPoE2: true).Should().Be("?");
        PriceCurrencyMath.FormatEssenceAmount(0.025m, new PriceRates(100m, null), total: false, new PricingPreferences(), isPoE2: true).Should().Be("?");
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void PoE2EssenceRowsAndTotalsUseTheSelectedGoodValueCurrency()
    {
        var rates = new PriceRates(200m, 20m);
        var preferences = new PricingPreferences { EssenceGoodValue = new() { Unit = "exalted", ExaltedAmount = 5m } };
        PriceCurrencyMath.FormatEssenceAmount(0.025m, rates, false, preferences, true).Should().Be("5 ex");
        PriceCurrencyMath.FormatEssenceAmount(0.05m, rates, true, preferences, true).Should().Be("10 ex");
        PriceCurrencyMath.FormatEssenceAmount(1.2m, rates, true, preferences, true).Should().Be("1.2 div");
        PriceCurrencyMath.FormatEssenceAmount(0.025m, rates, false, preferences, false).Should().Be("0.5 c");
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
