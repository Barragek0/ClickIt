namespace ClickIt.Tests.Shared.Features.Pricing;

using global::ClickIt.Features.Pricing;

[TestClass]
public class PricingThresholdPolicyTests
{
    [TestMethod]
    [TestCategory("Boundary")]
    public void PickupAcceptsEqualityAndEssenceRequiresLessThanThreshold()
    {
        var rates = new PriceRates(100m, 20m);
        PricingThresholdPolicy.Evaluate(true, 1m, 120m, PriceCurrency.Exalted, rates, true).Should().Be(PricingDecision.Allowed);
        PricingThresholdPolicy.Evaluate(true, 1.01m, 120m, PriceCurrency.Exalted, rates, true).Should().Be(PricingDecision.Allowed);
        PricingThresholdPolicy.Evaluate(true, 0.5m, 10m, PriceCurrency.Chaos, rates, false).Should().Be(PricingDecision.Rejected);
        PricingThresholdPolicy.Evaluate(true, 0.49m, 10m, PriceCurrency.Chaos, rates, false).Should().Be(PricingDecision.Allowed);
    }

    [TestMethod]
    [TestCategory("EdgeCase")]
    public void DisabledRuleAllowsUnknownValuesAndEnabledRuleRequiresThem()
    {
        var rates = new PriceRates(null, null);
        PricingThresholdPolicy.Evaluate(false, null, 1m, PriceCurrency.Exalted, rates, true).Should().Be(PricingDecision.Allowed);
        PricingThresholdPolicy.Evaluate(true, null, 1m, PriceCurrency.Divine, rates, true).Should().Be(PricingDecision.Unavailable);
        PricingThresholdPolicy.Evaluate(true, 1m, 1m, PriceCurrency.Exalted, rates, true).Should().Be(PricingDecision.Unavailable);
    }
}
