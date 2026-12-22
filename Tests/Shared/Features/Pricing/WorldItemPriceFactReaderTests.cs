namespace ClickIt.Tests.Shared.Features.Pricing;

using global::ClickIt.Features.Labels.Inventory;
using global::ClickIt.Features.Pricing;
using global::ClickIt.Features.Pricing.Providers;

[TestClass]
public class WorldItemPriceFactReaderTests
{
    [TestMethod]
    [TestCategory("Regression")]
    public void BuildsCurrencyFactsWithTheObservedStackQuantity()
    {
        var facts = WorldItemPriceFactReader.Create("Metadata/Items/Currency/CurrencyRerollRare", "Chaos Orb", 7, false);
        facts.Should().NotBeNull();
        facts!.Value.Key.Should().Be(MarketItemKey.Create(MarketItemKind.Currency, "Chaos Orb"));
        facts.Value.Quantity.Should().Be(7);
    }

    [TestMethod]
    [TestCategory("Boundary")]
    public void RejectsUnknownQuantityOrUnrelatedIdentity()
    {
        WorldItemPriceFactReader.Create("Metadata/Items/Currency/CurrencyRerollRare", "Chaos Orb", 0, false).Should().BeNull();
        WorldItemPriceFactReader.Create("Metadata/Items/Weapons/Sword", "Chaos Orb", 1, false).Should().BeNull();
        WorldItemPriceFactReader.Create("Metadata/Items/Currency/CurrencyRerollRare", null, 1, false).Should().BeNull();
    }

    [DataTestMethod]
    [DataRow("Metadata/Items/DivinationCards/DivinationCardDisdain", "Disdain", false)]
    [DataRow("Metadata/Items/SoulCores/RuneColdGreater", "Greater Glacial Rune", true)]
    [TestCategory("Regression")]
    public void ExchangeStackUsesTheProviderPriceAndObservedQuantity(string metadata, string name, bool isPoE2)
    {
        var rates = new PriceRates(100, 200);
        var exchange = JObject.Parse("""
            {"core":{"primary":"divine","items":[{"id":"test","name":"Example"}]},
             "lines":[{"id":"test","primaryValue":0.4}]}
            """);
        exchange["core"]!["items"]![0]!["name"] = name;
        var prices = new Dictionary<MarketItemKey, decimal>();
        PoeNinjaExchangeParser.AddCategory(exchange, MarketItemKind.Currency, rates, prices);
        var market = new PricingMarket(isPoE2 ? PricingHost.PoE2 : PricingHost.PoE1, PricingProvider.PoeNinja, "Test");
        var snapshot = new PricingSnapshot(market, DateTimeOffset.UtcNow, rates,
            System.Collections.Frozen.FrozenDictionary.ToFrozenDictionary(prices), []);
        var preferences = new PricingPreferences { Pickup = new() { Enabled = true, Unit = "divine" } };

        GroundItemPricePolicy.Evaluate(preferences, isPoE2, snapshot, WorldItemPriceFactReader.Create(metadata, name, 3, isPoE2))
            .Should().Be(PricingDecision.Allowed);
        GroundItemPricePolicy.Evaluate(preferences, isPoE2, snapshot, WorldItemPriceFactReader.Create(metadata, name, 1, isPoE2))
            .Should().Be(PricingDecision.Rejected);
        WorldItemPriceFactReader.Create(metadata, name, 3, !isPoE2).Should().BeNull();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void PoE1EssenceUsesTheEssencePriceKey()
    {
        GroundItemPriceFacts? facts = WorldItemPriceFactReader.Create(
            "Metadata/Items/Currency/Essence/Test", "Deafening Essence of Greed", 3, false);
        facts.Should().Be(new GroundItemPriceFacts(MarketItemKey.Create(MarketItemKind.Essence, "Deafening Essence of Greed"), 3,
            "Metadata/Items/Currency/Essence/Test"));
    }

    [DataTestMethod]
    [DataRow("Metadata/Items/Currency/Ritual/RitualPinnacleKey", "An Audience with the King", true)]
    [DataRow("Metadata/Items/MapFragments/CurrencyBreachFragment", "Breachstone", true)]
    [DataRow("Metadata/Items/Omens/OmenOfSanctification", "Omen of Sanctification", true)]
    [DataRow("Metadata/Items/Heist/HeistCoin/HeistCoin1", "Rogue's Marker", false)]
    [TestCategory("Regression")]
    public void ExchangeStacksWithSeparatePickupCategoriesStillGetPriceFacts(string metadata, string name, bool isPoE2)
        => WorldItemPriceFactReader.Create(metadata, name, 3, isPoE2)
            .Should().Be(new GroundItemPriceFacts(MarketItemKey.Create(MarketItemKind.Currency, name), 3, metadata));

    [DataTestMethod]
    [DataRow("CurrencyCorruptedEssenceBreach", "Essence of the Breach")]
    [DataRow("CurrencyLesserEssenceLife", "Lesser Essence of the Body")]
    [TestCategory("Regression")]
    public void PoE2GroundEssencesUseTheEncounterPriceKey(string leaf, string name)
    {
        string metadata = "Metadata/Items/Currency/" + leaf;
        var key = MarketItemKey.Create(MarketItemKind.Essence, name);
        var snapshot = new PricingSnapshot(new(PricingHost.PoE2, PricingProvider.PoeNinja, "Test"), DateTimeOffset.UtcNow,
            new PriceRates(100m, 20m), System.Collections.Frozen.FrozenDictionary.ToFrozenDictionary(
                new Dictionary<MarketItemKey, decimal> { [key] = 0.05m }), []);

        var facts = WorldItemPriceFactReader.Create(metadata, name, 2, true);
        facts.Should().Be(new GroundItemPriceFacts(key, 2, metadata));
        GroundItemPricePolicy.Quote(snapshot, facts!.Value).Should().Be(0.10m);
    }

    [DataTestMethod]
    [DataRow("SkillGemUncut20", "Uncut Skill Gem", "Uncut Skill Gem (Level 20)")]
    [DataRow("ReservationGemUncut8", "Uncut Spirit Gem (Level 8)", "Uncut Spirit Gem (Level 8)")]
    [DataRow("SupportGemUncut5", "Uncut Support Gem", "Uncut Support Gem (Level 5)")]
    [TestCategory("Regression")]
    public void PoE2UncutGemQuotesUseTheExactMetadataLevel(string leaf, string observedName, string providerName)
    {
        string metadata = "Metadata/Items/Gems/" + leaf;
        GroundItemPriceFacts? facts = WorldItemPriceFactReader.Create(metadata, observedName, 1, true);
        facts.Should().Be(new GroundItemPriceFacts(MarketItemKey.Create(MarketItemKind.Currency, providerName), 1, metadata));
        WorldItemPriceFactReader.Create(metadata, observedName, 1, false).Should().BeNull();
    }

    [DataTestMethod]
    [DataRow("SkillGemUncut20", "Uncut Skill Gem (Level 19)")]
    [DataRow("SkillGemUncut21", "Uncut Skill Gem")]
    [DataRow("SkillGemUncut20Quest", "Uncut Skill Gem")]
    [DataRow("SupportGemUncut05", "Uncut Support Gem")]
    [DataRow("SkillGemFireball", "Fireball")]
    [TestCategory("Boundary")]
    public void RejectsUnsupportedOrContradictoryGemIdentity(string leaf, string name)
    {
        WorldItemPriceFactReader.Create("Metadata/Items/Gems/" + leaf, name, 1, true).Should().BeNull();
    }
}
