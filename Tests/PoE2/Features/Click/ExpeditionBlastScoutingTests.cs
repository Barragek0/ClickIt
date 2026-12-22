namespace ClickIt.Tests.PoE2.Features.Click;

using global::ClickIt.Features.Pricing;

[TestClass]
public class ExpeditionBlastScoutingTests
{
    [DataTestMethod]
    [TestCategory("Scenario")]
    [DataRow(0)]
    [DataRow(4)]
    public void ConfirmsChosenRewardsForCompletedBlastsWithOrWithoutUnusedExplosives(int unusedExplosives)
    {
        var preferences = new PricingPreferences();
        var market = new PricingSnapshot(new(PricingHost.PoE2, PricingProvider.PoeNinja, "Test"), DateTimeOffset.UtcNow,
            new PriceRates(20m, 100m), System.Collections.Frozen.FrozenDictionary.ToFrozenDictionary(new Dictionary<MarketItemKey, decimal>()), []);
        var offer = new ExpeditionRemnantOfferPolicy.Offer("reward", "Test", 1, 0.02m);
        var remnant = new ExpeditionPriceOverlay.SiteRemnant(null!, 5, 6, new(120, 100), default, offer, true, true, "", Color.Green);
        var frame = new ExpeditionPriceOverlay.SiteFrame(1, 1000, preferences, market, true, [remnant], new(100, 100), 1);
        var detonator = new ExpeditionPriceOverlay.Detonator(7, new(50, 100), unusedExplosives,
            System.Collections.Immutable.ImmutableArray.Create(new NumericsVector2(100, 100)));
        var site = new ExpeditionPriceOverlay.RouteSite(frame, detonator, null!, null!, 8, new(30, 90),
            System.Collections.Immutable.ImmutableArray.Create(detonator.Grid));
        var scouting = new ExpeditionBlastScouting();

        scouting.Observe(site, frame);
        scouting.Complete(site, frame).Should().BeFalse();
        scouting.Observe(site, frame);
        scouting.Complete(site, frame).Should().BeFalse();
        frame = frame with { At = 1100 };
        scouting.Observe(site, frame);
        scouting.Complete(site, frame).Should().BeTrue();
        scouting.Complete(site, frame with { RetainedReseed = 0 }).Should().BeFalse();
        var distant = frame with { At = 1550, Observer = new(1000, 1000), Remnants = [] };
        scouting.Observe(site, distant);
        scouting.Complete(site, distant).Should().BeTrue();
        var extended = site with { Site = detonator with { Placed = [.. detonator.Placed, new NumericsVector2(200, 100)] } };
        scouting.Observe(extended, distant);
        scouting.Complete(extended, distant).Should().BeFalse();
        frame = frame with { At = 1600, Observer = new(1000, 1000), Remnants = [remnant with { HasSelection = false }] };
        scouting.Observe(site, frame);
        scouting.Complete(site, frame).Should().BeFalse();
        scouting.NextUnchecked(site).Should().Be(new NumericsVector2(100, 100));
        scouting.Complete(site, frame with { AllTrackedRead = false }).Should().BeFalse();
    }
}
