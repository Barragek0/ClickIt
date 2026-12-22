namespace ClickIt.Tests.Shared.Features.Pricing;

using global::ClickIt.Features.Pricing;

[TestClass]
public class PriceCurrencyMathTests
{
    [TestMethod]
    [TestCategory("Regression")]
    public void OverlayColorsFollowPickupMinimumAndCorruptionCeiling()
    {
        GroundPriceOverlay.PriceColor(0.87m, 1m, essence: false).Should().Be(Color.Red);
        GroundPriceOverlay.PriceColor(1m, 1m, essence: false).Should().Be(Color.Lime);
        GroundPriceOverlay.PriceColor(1.25m, 1m, essence: false).Should().Be(Color.Lime);
        GroundPriceOverlay.PriceColor(1m, 1m, essence: true).G.Should().Be(0);
        GroundPriceOverlay.PriceColor(0.1m, 1m, essence: true).G.Should().Be(255);
        GroundPriceOverlay.PriceColor(0.5m, 1m, essence: true).R.Should().Be(255);
        GroundPriceOverlay.PriceColor(0.5m, 1m, essence: true).G.Should().Be(255);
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

        PriceCurrencyMath.FormatEssenceAmount(0.025m, rates, total: false).Should().Be("0.5 c");
        PriceCurrencyMath.FormatEssenceAmount(1.2m, rates, total: false).Should().Be("24 c");
        PriceCurrencyMath.FormatEssenceAmount(0.05m, rates, total: true).Should().Be("1 c");
        PriceCurrencyMath.FormatEssenceAmount(1m, rates, total: true).Should().Be("20 c");
        PriceCurrencyMath.FormatEssenceAmount(1.01m, rates, total: true).Should().Be("1.01 div");
        PriceCurrencyMath.FormatEssenceAmount(null, rates, total: true).Should().Be("?");
        PriceCurrencyMath.FormatEssenceAmount(0.025m, new PriceRates(100m, null), total: false).Should().Be("?");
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
