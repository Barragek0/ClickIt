namespace ClickIt.Features.Essence;

internal static class EssenceEncounterPricePolicy
{
    public static PricingDecision Evaluate(PricingPreferences preferences, bool isPoE2,
        PricingSnapshot? snapshot, IReadOnlyList<string>? essences, bool complete)
    {
        PricingThresholdSettings threshold = preferences.Essence;
        if (!threshold.Enabled)
            return PricingDecision.Allowed;
        if (!complete || snapshot == null || essences == null || essences.Count == 0)
            return PricingDecision.Unavailable;
        PricingHost host = isPoE2 ? PricingHost.PoE2 : PricingHost.PoE1;
        if (!preferences.MatchesMarket(snapshot.Market, host))
            return PricingDecision.Unavailable;

        decimal total = 0m;
        foreach (string name in essences)
        {
            if (string.IsNullOrWhiteSpace(name))
                return PricingDecision.Unavailable;
            decimal? price = snapshot.Quote(MarketItemKey.Create(MarketItemKind.Essence, name), 1);
            if (!price.HasValue)
                return PricingDecision.Unavailable;
            try { total = checked(total + price.Value); }
            catch (OverflowException) { return PricingDecision.Unavailable; }
        }

        PriceCurrency currency = PriceCurrencyMath.ThresholdCurrency(threshold, preferences, isPoE2);
        decimal amount = PriceCurrencyMath.ThresholdAmount(threshold, currency);
        return PricingThresholdPolicy.Evaluate(true, total, amount, currency, snapshot.Rates, requireGreater: false);
    }
}
