namespace ClickIt.Features.Pricing.Providers;

internal interface IPriceProvider
{
    Task<PricingSnapshot> FetchAsync(PricingMarket market, CancellationToken cancellationToken);
}
