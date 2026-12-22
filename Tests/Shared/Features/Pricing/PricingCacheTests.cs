namespace ClickIt.Tests.Shared.Features.Pricing;

using global::ClickIt.Features.Pricing;

[TestClass]
public class PricingCacheTests
{
    private sealed class TestClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.Parse("2026-01-01T00:00:00Z");
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private static PricingSnapshot Snapshot(PricingMarket market, DateTimeOffset fetchedAt)
    {
        var prices = new Dictionary<MarketItemKey, decimal>
        {
            [MarketItemKey.Create(MarketItemKind.Currency, "Exalted Orb")] = 0.01m
        };
        return new(market, fetchedAt, new PriceRates(100m, 20m),
            System.Collections.Frozen.FrozenDictionary.ToFrozenDictionary(prices), ImmutableArray<string>.Empty);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void ChangedMarketRejectsLatePublicationAndClearsVisibleQuote()
    {
        var clock = new TestClock();
        var cache = new PricingCache(clock);
        var first = new PricingMarket(PricingHost.PoE2, PricingProvider.PoeNinja, "League A");
        var second = first with { League = "League B" };
        long firstGeneration = cache.SetMarket(first);
        cache.TryPublish(firstGeneration, Snapshot(first, clock.Now)).Should().BeTrue();
        cache.Capture().Snapshot.Should().NotBeNull();

        long secondGeneration = cache.SetMarket(second);
        cache.Capture().Snapshot.Should().BeNull();
        cache.Capture().LastSuccessfulRefresh.Should().BeNull();
        cache.TryPublish(firstGeneration, Snapshot(first, clock.Now)).Should().BeFalse();
        cache.TryPublish(secondGeneration, Snapshot(second, clock.Now)).Should().BeTrue();
        cache.Capture().Snapshot!.Market.Should().Be(second);
    }

    [TestMethod]
    [TestCategory("Boundary")]
    public void ExpirationInvalidatesOnceAndStackQuoteRequiresKnownQuantity()
    {
        var clock = new TestClock();
        var cache = new PricingCache(clock);
        var market = new PricingMarket(PricingHost.PoE1, PricingProvider.PoeWatch, "League");
        long generation = cache.SetMarket(market);
        var snapshot = Snapshot(market, clock.Now);
        cache.TryPublish(generation, snapshot).Should().BeTrue();
        var key = MarketItemKey.Create(MarketItemKind.Currency, "exalted orb");
        snapshot.Quote(key, null).Should().BeNull();
        snapshot.Quote(key, 3).Should().Be(0.03m);
        long revision = cache.Capture().Revision;

        clock.Now += TimeSpan.FromHours(2);
        var expired = cache.Capture();
        expired.Snapshot.Should().BeNull();
        expired.LastSuccessfulRefresh.Should().Be(snapshot.FetchedAt);
        expired.Revision.Should().BeGreaterThan(revision);
        cache.Capture().Revision.Should().Be(expired.Revision);
        cache.TryPublish(generation, snapshot).Should().BeFalse();
    }
}
