namespace ClickIt.Tests.Shared.Features.Pricing;

using global::ClickIt.Features.Pricing;

[TestClass]
public class PricingSnapshotStoreTests
{
    private sealed class TestClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    [TestMethod]
    [TestCategory("Boundary")]
    public void OversizedAttemptSidecarDefersRefreshLikeOtherInvalidTimingData()
    {
        string directory = Path.Combine(Path.GetTempPath(), "clickit-pricing-" + Guid.NewGuid().ToString("N"));
        try
        {
            var clock = new TestClock();
            var market = new PricingMarket(PricingHost.PoE2, PricingProvider.PoeNinja, "Test League");
            var store = new PricingSnapshotStore(directory, clock);
            store.SaveAttempt(market, clock.Now.AddHours(-1));
            string path = Directory.GetFiles(Path.Combine(directory, "PricingCache"), "*.attempt").Single();
            File.AppendAllText(path, new string('x', 128));
            store.LoadAttemptState(market).Should().Be((clock.Now, (DateTimeOffset?)null));
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void SavedSnapshotRoundTripsAndRejectsExpiryAndCorruption()
    {
        string directory = Path.Combine(Path.GetTempPath(), "clickit-pricing-" + Guid.NewGuid().ToString("N"));
        try
        {
            var clock = new TestClock();
            var store = new PricingSnapshotStore(directory, clock);
            var market = new PricingMarket(PricingHost.PoE2, PricingProvider.PoeNinja, "Test League");
            var prices = new Dictionary<MarketItemKey, decimal> { [MarketItemKey.Create(MarketItemKind.Essence, "Test Essence")] = 0.25m };
            var snapshot = new PricingSnapshot(market, clock.Now, new PriceRates(100m, 20m),
                System.Collections.Frozen.FrozenDictionary.ToFrozenDictionary(prices), ImmutableArray.Create("Essences"))
            {
                DisplayRows = ImmutableArray.Create(new PricingDisplayRow("Essences", "Test Essence", "", 25m, "exalted", 0.25m)),
                ExpeditionUniqueRows = [new("stash:UniqueAccessories", "Test Ring", "baseType: Gold Ring", 2m, "divine", 2m)],
                CategoryLabels = [new("Essences", "Crafting Essences")]
            };

            store.Save(snapshot);
            store.Load(market)!.Quote(MarketItemKey.Create(MarketItemKind.Essence, "test essence"), 2).Should().Be(0.5m);
            store.Load(market)!.DisplayRows.Should().BeEquivalentTo(snapshot.DisplayRows);
            store.Load(market)!.ExpeditionUniqueRows.Should().BeEquivalentTo(snapshot.ExpeditionUniqueRows);
            store.Load(market)!.CategoryLabels.Should().Equal(snapshot.CategoryLabels);
            store.Load(market with { League = "Different" }).Should().BeNull();
            clock.Now += TimeSpan.FromHours(2);
            store.Load(market).Should().BeNull();
            clock.Now -= TimeSpan.FromHours(2);
            string file = Directory.GetFiles(Path.Combine(directory, "PricingCache"), "*.json").Single();
            JObject oldSchema = JObject.Parse(File.ReadAllText(file));
            oldSchema.Remove("CategoryLabels");
            oldSchema.Remove("ExpeditionUniqueRows");
            File.WriteAllText(file, oldSchema.ToString());
            store.Load(market)!.CategoryLabels.Should().BeEmpty();
            store.Load(market)!.ExpeditionUniqueRows.Should().BeEmpty();
            File.WriteAllText(file, "{invalid");
            store.Load(market).Should().BeNull();
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }
}
