namespace ClickIt.Tests.Features.Essence;

using global::ClickIt.Features.Pricing;

[TestClass]
public class EssenceEncounterPricePolicyTests
{
    [TestMethod]
    [TestCategory("Regression")]
    public void HiddenEssencesPreserveDuplicatesAndRejectMismatchedSnapshots()
    {
        string[] visible = ["Greater Essence of Battle", "Greater Essence of Battle"];
        string[] all = ["Greater Essence of Battle", "Perfect Essence of Ice", "Greater Essence of Battle", "Perfect Essence of Ice"];
        GroundPriceOverlay.FindHiddenEssences(visible, all).Should().Equal("Perfect Essence of Ice", "Perfect Essence of Ice");
        GroundPriceOverlay.FindHiddenEssences(["Greater Essence of Battle", "Essence of Unknown"], all).Should().BeNull();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void MultilineLabelKeepsEachEssenceAtItsOwnLine()
    {
        var rows = EssenceEncounterLabelReader.ReadTextRows(
            "Imprisoned\nGreater Essence of Battle\nGreater Essence of Battle",
            null);

        rows.Should().NotBeNull();
        rows!.Select(row => row.Name).Should().Equal("Greater Essence of Battle", "Greater Essence of Battle");
        rows.Select(row => row.GetLineRect(new RectangleF(40, 20, 160, 60)).Top).Should().Equal(40f, 60f);
        var moved = new RectangleF(50, 40, 180, 90);
        rows.Select(row => row.GetLineRect(moved).Top).Should().Equal(70f, 100f);
        rows.Select(row => row.GetLineRect(moved).Right).Should().Equal(230f, 230f);
    }

    [TestMethod]
    [TestCategory("Boundary")]
    public void CountsDuplicatesAndRequiresStrictlyLessThanThreshold()
    {
        var prices = new Dictionary<MarketItemKey, decimal>
        {
            [MarketItemKey.Create(MarketItemKind.Essence, "Greater Essence of Battle")] = 0.25m,
            [MarketItemKey.Create(MarketItemKind.Essence, "Perfect Essence of Ice")] = 0.5m
        };
        var snapshot = new PricingSnapshot(new(PricingHost.PoE2, PricingProvider.PoeNinja, "Test"), DateTimeOffset.UtcNow,
            new PriceRates(100m, 20m), System.Collections.Frozen.FrozenDictionary.ToFrozenDictionary(prices), ImmutableArray<string>.Empty);
        var preferences = new PricingPreferences { Essence = new PricingThresholdSettings { Enabled = true, Unit = "divine", DivineAmount = 1m } };
        var duplicate = EssenceEncounterLabelReader.ReadText("Greater Essence of Battle\nGreater Essence of Battle\r\nPerfect Essence of Ice\nCorrupted\nVaal Orb");
        var distinct = EssenceEncounterLabelReader.ReadText("Greater Essence of Battle  \nPerfect Essence of Ice  ");
        var unknown = EssenceEncounterLabelReader.ReadText("Greater Essence of Battle\nEssence of Unknown");
        EssenceEncounterPricePolicy.Evaluate(preferences, true, snapshot, duplicate, true).Should().Be(PricingDecision.Rejected);
        EssenceEncounterPricePolicy.Evaluate(preferences, true, snapshot, distinct, true).Should().Be(PricingDecision.Allowed);
        EssenceEncounterPricePolicy.Evaluate(preferences, true, snapshot, unknown, true).Should().Be(PricingDecision.Unavailable);
        EssenceEncounterPricePolicy.Evaluate(preferences, true, snapshot, distinct, false).Should().Be(PricingDecision.Unavailable);
        EssenceEncounterPricePolicy.Evaluate(preferences with { PoE2Source = "poe.watch" }, true, snapshot, distinct, true)
            .Should().Be(PricingDecision.Unavailable);
    }

    [TestMethod]
    [TestCategory("Settings")]
    public void DisabledRuleAllowsMissingData()
    {
        var preferences = new PricingPreferences { Essence = new PricingThresholdSettings { Enabled = false } };
        EssenceEncounterPricePolicy.Evaluate(preferences, true, null, null, false).Should().Be(PricingDecision.Allowed);
    }
}
