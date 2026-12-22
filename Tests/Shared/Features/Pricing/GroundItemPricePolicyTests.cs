namespace ClickIt.Tests.Shared.Features.Pricing;

using global::ClickIt.Features.Labels.Inventory;
using global::ClickIt.Features.Pricing;

[TestClass]
public class GroundItemPricePolicyTests
{
    [DataTestMethod]
    [TestCategory("Regression")]
    [DataRow(false, "Metadata/Items/Gems/SkillGemFireball", false, true)]
    [DataRow(true, "Metadata/Items/Gems/SkillGemUncut5", false, true)]
    [DataRow(false, "Metadata/Items/Gold/GoldCoin", false, true)]
    [DataRow(true, "Metadata/Items/Gold/GoldCoin", false, false)]
    [DataRow(true, "Metadata/Items/SoulCores/IdolOfSirrius", false, true)]
    [DataRow(true, "Metadata/Items/SoulCores/SoulCoreOfTacati", false, false)]
    [DataRow(false, "Metadata/Items/Currency/CurrencyCorrupt", false, false)]
    [DataRow(true, "Metadata/Items/Currency/CurrencyCorrupt", false, false)]
    [DataRow(false, "Metadata/Items/Currency/ExampleUnique", true, true)]
    [DataRow(true, "Metadata/Items/Currency/ExampleUnique", true, true)]
    public void PickupExemptionsUseHostCategoriesEvenWhenAQuoteWouldReject(bool isPoE2, string metadata, bool isUnique, bool exempt)
    {
        const string name = "Example Item";
        var key = MarketItemKey.Create(MarketItemKind.Currency, name);
        var quotes = new Dictionary<MarketItemKey, decimal> { [key] = 0.5m };
        var market = new PricingMarket(isPoE2 ? PricingHost.PoE2 : PricingHost.PoE1, PricingProvider.PoeNinja, "Test");
        var snapshot = new PricingSnapshot(market, DateTimeOffset.UtcNow, default,
            System.Collections.Frozen.FrozenDictionary.ToFrozenDictionary(quotes), []);
        var preferences = new PricingPreferences { Pickup = new() { Enabled = true, Unit = "divine", DivineAmount = 1m } };

        GroundItemPricePolicy.AllowsPickup(preferences, isPoE2, snapshot, new(key, 1, metadata), metadata, name, isUnique)
            .Should().Be(exempt);
        var unpriced = MarketItemKey.Create(MarketItemKind.Currency, "Unpriced Item");
        GroundItemPricePolicy.AllowsPickup(preferences, isPoE2, snapshot, new(unpriced, 1, metadata), metadata, "Unpriced Item", isUnique)
            .Should().BeTrue();
    }

    [TestMethod]
    [TestCategory("Boundary")]
    public void EvaluatesWholeStackAndStrictThreshold()
    {
        var key = MarketItemKey.Create(MarketItemKind.Currency, "Chaos Orb");
        var prices = new Dictionary<MarketItemKey, decimal> { [key] = 0.01m };
        var snapshot = new PricingSnapshot(new(PricingHost.PoE2, PricingProvider.PoeNinja, "Test"), DateTimeOffset.UtcNow,
            new PriceRates(100m, 20m), System.Collections.Frozen.FrozenDictionary.ToFrozenDictionary(prices), ImmutableArray<string>.Empty);
        var preferences = new PricingPreferences { Pickup = new PricingThresholdSettings { Enabled = true, Unit = "exalted", ExaltedAmount = 2m } };
        GroundItemPricePolicy.Evaluate(preferences, true, snapshot, new GroundItemPriceFacts(key, 1)).Should().Be(PricingDecision.Rejected);
        GroundItemPricePolicy.Evaluate(preferences, true, snapshot, new GroundItemPriceFacts(key, 3)).Should().Be(PricingDecision.Allowed);
        GroundItemPricePolicy.Evaluate(preferences, true, snapshot, null).Should().Be(PricingDecision.Unavailable);
        GroundItemPricePolicy.Evaluate(preferences with { PoE2Source = "poe.watch" }, true, snapshot, new GroundItemPriceFacts(key, 3))
            .Should().Be(PricingDecision.Unavailable);
        var context = new PricingReadContext(snapshot.Market, preferences, snapshot, 1);
        context.GetSelectedSnapshot(preferences, PricingHost.PoE2).Should().BeSameAs(snapshot);
        var characterChanged = context with { Market = snapshot.Market with { League = "Another League" } };
        characterChanged.GetSelectedSnapshot(preferences, PricingHost.PoE2).Should().BeNull();
    }
}
