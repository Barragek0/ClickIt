namespace ClickIt.Features.Pricing;

internal enum PricingDecision
{
    Allowed,
    Rejected,
    Unavailable
}

internal static class PricingThresholdPolicy
{
    public static PricingDecision Evaluate(
        bool enabled, decimal? valueInDivines, decimal amount, PriceCurrency currency,
        PriceRates rates, bool requireGreater)
    {
        if (!enabled)
            return PricingDecision.Allowed;

        decimal? maximum = PriceCurrencyMath.EffectiveMaximum(currency, rates);
        if (!valueInDivines.HasValue || valueInDivines < 0 || !maximum.HasValue || amount < 0)
            return PricingDecision.Unavailable;

        decimal? threshold = PriceCurrencyMath.ToDivines(SystemMath.Min(amount, maximum.Value), currency, rates);
        if (!threshold.HasValue)
            return PricingDecision.Unavailable;

        bool matches = requireGreater ? valueInDivines >= threshold : valueInDivines < threshold;
        return matches ? PricingDecision.Allowed : PricingDecision.Rejected;
    }
}
