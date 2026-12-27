namespace ClickIt.Tests.PoE2.Features.Click;

using global::ClickIt.Features.Pricing;

[TestClass]
public class ExpeditionBlastScoutingTests
{
    [TestMethod]
    [TestCategory("Regression")]
    public void ThresholdEqualRewardDoesNotBlockDetonationWhenGoodValueOnlyIsEnabled()
    {
        var preferences = new PricingPreferences();
        var market = new PricingSnapshot(new(PricingHost.PoE2, PricingProvider.PoeNinja, "Test"), DateTimeOffset.UtcNow,
            new PriceRates(20m, 100m), System.Collections.Frozen.FrozenDictionary<MarketItemKey, decimal>.Empty, []);
        var remnant = new ExpeditionPriceOverlay.SiteRemnant(null!, 5, 6, new(120, 100), default,
            new("reward", "Test", 1, 0.01m), false, true, "", Color.Green);
        var frame = new ExpeditionPriceOverlay.SiteFrame(1, 1000, preferences, market, true, [remnant], new(100, 100), 1);
        var detonator = new ExpeditionPriceOverlay.Detonator(7, new(50, 100), 4, [new(100, 100)]);
        var site = new ExpeditionPriceOverlay.RouteSite(frame, detonator, null!, null!, 8, new(30, 90), [detonator.Grid]);
        var settings = new ClickItSettings();
        var scouting = new ExpeditionBlastScouting();

        settings.ExpeditionOptionGoodValueOnly.Value = true;
        ExpeditionRemnantAutomationPolicy.ShouldSelectCovered(site, remnant, settings).Should().BeTrue();
        settings.ExpeditionRemnantsGoodValueOnly.Value = true;
        ExpeditionRemnantAutomationPolicy.ShouldSelectCovered(site, remnant, settings).Should().BeFalse();
        scouting.Observe(site, frame, onlyAbove: true);
        scouting.Observe(site, frame with { At = 1100 }, onlyAbove: true);
        scouting.Complete(site, frame, onlyAbove: true).Should().BeTrue();
        scouting.Complete(site, frame, onlyAbove: false).Should().BeFalse();
        scouting.Observe(site, frame with { At = 1200 }, onlyAbove: false);
        scouting.Complete(site, frame, onlyAbove: false).Should().BeFalse();
        scouting.NextUnchecked(site).Should().Be(detonator.Placed[0]);
    }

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

        scouting.Observe(site, frame with { Remnants = [], Observer = new(1000, 1000), At = 900 });
        scouting.NextUnchecked(site).Should().BeNull();

        scouting.Observe(site, frame);
        scouting.Complete(site, frame).Should().BeFalse();
        scouting.NextUnchecked(site).Should().Be(site.Site.Placed[0]);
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

    [TestMethod]
    [TestCategory("Regression")]
    public void IncompleteReadsAndUndonePlacementsRequireFreshBlastObservations()
    {
        var preferences = new PricingPreferences();
        var market = new PricingSnapshot(new(PricingHost.PoE2, PricingProvider.PoeNinja, "Test"), DateTimeOffset.UtcNow,
            new PriceRates(20m, 100m), System.Collections.Frozen.FrozenDictionary<MarketItemKey, decimal>.Empty, []);
        var remnant = new ExpeditionPriceOverlay.SiteRemnant(null!, 5, 6, new(120, 100), default,
            new("reward", "Test", 1, 0.02m), true, true, "", Color.Green);
        var frame = new ExpeditionPriceOverlay.SiteFrame(1, 1000, preferences, market, true, [remnant], new(100, 100), 1);
        var detonator = new ExpeditionPriceOverlay.Detonator(7, new(50, 100), 4, [new(100, 100)]);
        var site = new ExpeditionPriceOverlay.RouteSite(frame, detonator, null!, null!, 8, new(30, 90), [detonator.Grid]);
        var scouting = new ExpeditionBlastScouting();

        scouting.Observe(site, frame);
        scouting.Observe(site, frame with { At = 1100, AllTrackedRead = false });
        scouting.Observe(site, frame with { At = 1200 });
        scouting.Complete(site, frame).Should().BeFalse();

        var undone = site with { Site = detonator with { Remaining = 5, Placed = [] } };
        scouting.Observe(undone, frame with { At = 1300 });
        scouting.Observe(site, frame with { At = 1400 });
        scouting.Complete(site, frame).Should().BeFalse();
        scouting.NextUnchecked(site).Should().Be(detonator.Placed[0]);
        scouting.Observe(site, frame with { At = 1500 });
        scouting.Complete(site, frame).Should().BeTrue();
    }

    [DataTestMethod]
    [DataRow("same site", true)]
    [DataRow("different area", false)]
    [DataRow("different chain", false)]
    [DataRow("different prices", false)]
    [DataRow("different threshold", false)]
    [DataRow("different filter", false)]
    [DataRow("unselected reward", false)]
    [TestCategory("Regression")]
    [DoNotParallelize]
    public void ReloadReusesOnlyVerifiedChecksForTheSameLiveExpedition(string change, bool complete)
    {
        var preferences = new PricingPreferences();
        var market = new PricingSnapshot(new(PricingHost.PoE2, PricingProvider.PoeNinja, "Test"), DateTimeOffset.UtcNow,
            new PriceRates(20m, 100m), System.Collections.Frozen.FrozenDictionary.ToFrozenDictionary(new Dictionary<MarketItemKey, decimal>()), []);
        var offer = new ExpeditionRemnantOfferPolicy.Offer("reward", "Test", 1, 0.02m);
        var reward = new ExpeditionPriceOverlay.SiteRemnant(null!, 5, 6, new(120, 100), default, offer, true, true, "", Color.Green);
        var frame = new ExpeditionPriceOverlay.SiteFrame(1, 1000, preferences, market, true, [reward], new(100, 100), 1);
        var detonator = new ExpeditionPriceOverlay.Detonator(7, new(50, 100), 4, [new(100, 100)]);
        var site = new ExpeditionPriceOverlay.RouteSite(frame, detonator, null!, null!, 8, new(30, 90), [detonator.Grid], AreaHash: 123);
        object? previous = AppDomain.CurrentDomain.GetData(ExpeditionBlastScouting.CheckpointSlot);
        AppDomain.CurrentDomain.SetData(ExpeditionBlastScouting.CheckpointSlot, null);
        try
        {
            var original = new ExpeditionBlastScouting();
            original.Observe(site, frame);
            original.Complete(site, frame).Should().BeFalse();
            original.Observe(site, frame with { At = 1200 });
            original.Complete(site, frame).Should().BeTrue();

            var reloaded = frame with { Area = 7, At = 1400, Observer = new(1000, 1000), Market = market with { }, Remnants = [] };
            site = site with { Remnants = reloaded };
            switch (change)
            {
                case "different area":
                    site = site with { AreaHash = 456 };
                    break;
                case "different chain":
                    site = site with { Site = detonator with { Placed = [new(101, 100)] } };
                    break;
                case "different prices":
                    reloaded = reloaded with { Market = market with { FetchedAt = market.FetchedAt.AddSeconds(1) } };
                    break;
                case "different threshold":
                    reloaded = reloaded with { Preferences = preferences with { ExpeditionGoodValue = new() { Unit = "chaos", ChaosAmount = 1.5m } } };
                    break;
                case "unselected reward":
                    reloaded = reloaded with { Remnants = [reward with { HasSelection = false }] };
                    break;
            }
            site = site with { Remnants = reloaded };
            var restarted = new ExpeditionBlastScouting();
            bool onlyAbove = change == "different filter";
            restarted.Observe(site, reloaded, onlyAbove);
            restarted.Complete(site, reloaded, onlyAbove).Should().Be(complete);
            restarted.NextUnchecked(site).Should().Be(change == "unselected reward" ? site.Site.Placed[0] : null);
        }
        finally
        {
            AppDomain.CurrentDomain.SetData(ExpeditionBlastScouting.CheckpointSlot, previous);
        }
    }
}
