namespace ClickIt.Tests.PoE2.Features.Pricing;

using global::ClickIt.Features.Pricing;

[TestClass]
public class ExpeditionValuableRoutePlannerTests
{
    [TestMethod]
    [TestCategory("Regression")]
    public void SitePlanRoutesAroundAuthoredNoPlacementVolumeOnClearTerrain()
    {
        var preferences = new PricingPreferences();
        var market = new PricingSnapshot(new(PricingHost.PoE2, PricingProvider.PoeNinja, "Test"), DateTimeOffset.UtcNow,
            new PriceRates(20m, 100m), System.Collections.Frozen.FrozenDictionary.ToFrozenDictionary(new Dictionary<MarketItemKey, decimal>()), []);
        var offer = new ExpeditionRemnantOfferPolicy.Offer("reward", "Test", 1, 3m);
        var remnant = new ExpeditionPriceOverlay.SiteRemnant(null!, 5, 6, new(106, 100), default, offer, false, true, "", Color.Green);
        var frame = new ExpeditionPriceOverlay.SiteFrame(1, 0, preferences, market, true, [remnant]);
        var detonator = new ExpeditionPriceOverlay.Detonator(7, new(75, 100), 1, []);
        var wire = ExpeditionPriceOverlay.WireGrid.Create(20, 20, 0, 0, Enumerable.Repeat(byte.MaxValue, 400).ToArray())!;
        var terrain = ExpeditionWireRouter.Terrain.Create(Enumerable.Range(0, 200).Select(_ => Enumerable.Repeat(1, 200).ToArray()).ToArray())!;
        var site = new ExpeditionPriceOverlay.RouteSite(frame, detonator, wire, terrain, 8, new(10, 90),
            [detonator.Grid], [new SystemDrawingRectangle(96, 90, 15, 21)], DetonatorQuarterTurns: 0);

        site.IsOutsidePlacementExclusions(new(96, 90)).Should().BeFalse();
        site.IsOutsidePlacementExclusions(new(110, 110)).Should().BeFalse();
        site.IsOutsidePlacementExclusions(new(111, 110)).Should().BeTrue();
        site.IsOutsidePlacementExclusions(new(110, 111)).Should().BeTrue();

        var plan = ExpeditionPriceOverlay.PlanValuableRemnants(site, CancellationToken.None);
        plan.Should().NotBeNull();
        plan!.Covered.Should().ContainSingle().Which.Should().Be(6);
        var placement = plan.Placements.Should().ContainSingle().Which;
        site.IsOutsidePlacementExclusions(placement).Should().BeTrue();

        var blocked = site with { PlacementVolumes = [new SystemDrawingRectangle(0, 0, 200, 200)] };
        ExpeditionPriceOverlay.PlanValuableRemnants(blocked, CancellationToken.None)!.Placements.Should().BeEmpty();

        var nearby = site with
        {
            Site = detonator with { Grid = new(100, 100) },
            Sites = [new(100, 100)],
            PlacementVolumes = default
        };
        var nearPlan = ExpeditionPriceOverlay.PlanValuableRemnants(nearby, CancellationToken.None)!;
        nearPlan.Covered.Should().Equal(6L);
        nearby.IsOutsidePlacementExclusions(nearPlan.Placements.Should().ContainSingle().Which).Should().BeTrue();
        nearby.IsOutsidePlacementExclusions(remnant.Grid).Should().BeFalse();

        ExpeditionRemnantAutomationPolicy.IsCoveredValuable(site, remnant).Should().BeFalse();
        var placed = site with { Site = detonator with { Placed = [placement], Remaining = 0 } };
        ExpeditionRouteOverlay.ConfirmedPrefix(detonator.Placed, plan.Placements, placed.Site.Placed).Should().Be(1);
        ExpeditionRemnantAutomationPolicy.IsCoveredValuable(placed, remnant).Should().BeTrue();

        var checkedFrame = frame with { At = 1000, Observer = placement, RetainedReseed = 1, Remnants = [remnant with { HasSelection = true }] };
        var scouting = new ExpeditionBlastScouting();
        scouting.Observe(placed, checkedFrame);
        scouting.Complete(placed, checkedFrame).Should().BeFalse();
        scouting.Observe(placed, checkedFrame with { At = 1100 });
        scouting.Complete(placed, checkedFrame).Should().BeTrue();
        ExpeditionRemnantAutomationPolicy.IsCoveredValuable(placed, checkedFrame.Remnants[0]).Should().BeFalse();
    }

    [DataTestMethod]
    [DataRow(0, 0, 23)]
    [DataRow(1, -23, 0)]
    [DataRow(2, 0, -23)]
    [DataRow(3, 23, 0)]
    [TestCategory("Regression")]
    public void DetonatorFootprintFollowsItsFacing(int quarterTurns, int x, int y)
    {
        var edge = new NumericsVector2(x, y);
        ExpeditionPlacementVolumes.InsideDetonatorFootprint(edge, quarterTurns).Should().BeTrue();
        ExpeditionPlacementVolumes.InsideDetonatorFootprint(edge * (24f / 23f), quarterTurns).Should().BeFalse();
        ExpeditionPlacementVolumes.InsideDetonatorFootprint(new(8, 3), quarterTurns).Should().BeTrue();
        ExpeditionPlacementVolumes.InsideDetonatorFootprint(edge, null).Should().BeTrue();
    }

    [TestMethod]
    [TestCategory("Scenario")]
    public void UsesOnlyOneOfFiveExplosivesWhenItCoversEveryValuableRemnant()
    {
        ExpeditionValuableRoutePlanner.Target[] targets = [new(1, new(130, 100), 2m), new(2, new(135, 100), 3m)];
        var plan = ExpeditionValuableRoutePlanner.Find(new(100, 100), [], targets, 1m, 10f, 100f, 5,
            static _ => true, static (from, to) => NumericsVector2.Distance(from, to) <= 100f);

        plan.Should().NotBeNull();
        plan!.Covered.Should().BeEquivalentTo(new long[] { 1, 2 });
        plan.Placements.Should().ContainSingle().Which.Should().Be(new NumericsVector2(132, 100));
    }

    [DataTestMethod]
    [DataRow(1)]
    [DataRow(5)]
    [TestCategory("Regression")]
    public void SkipsWireChecksForWorsePlacementsOnceAllRemnantsAreCovered(int remaining)
    {
        var origin = new NumericsVector2(100, 100);
        var target = new NumericsVector2(150, 100);
        List<NumericsVector2> checkedPlacements = [];
        var plan = ExpeditionValuableRoutePlanner.Find(origin, [], [new(1, target, 2m)], 1m, 10f, 90f, remaining,
            static _ => true, (_, to) =>
            {
                checkedPlacements.Add(to);
                return true;
            });

        plan!.Placements.Should().Equal(target);
        plan.Covered.Should().Equal(1L);
        checkedPlacements.Should().Equal(target);
    }

    [TestMethod]
    [TestCategory("Boundary")]
    public void OneBlastCanCoverRemnantsExactlyOneDiameterApart()
    {
        ExpeditionValuableRoutePlanner.Target[] targets = [new(1, new(100, 100), 2m), new(2, new(112, 116), 3m)];
        var plan = ExpeditionValuableRoutePlanner.Find(new(80, 80), [], targets, 1m, 10f, 100f, 5,
            static _ => true, static (_, _) => true);

        plan!.Covered.Should().BeEquivalentTo(new long[] { 1, 2 });
        plan.Placements.Should().ContainSingle().Which.Should().Be(new NumericsVector2(106, 108));
    }

    [TestMethod]
    [TestCategory("Boundary")]
    public void DoesNotAddExplosivesWithoutAnUncoveredValuableTarget()
    {
        var origin = new NumericsVector2(100, 100);
        ExpeditionValuableRoutePlanner.Target[] targets = [new(1, new(130, 100), 2m)];
        ExpeditionValuableRoutePlanner.Find(origin, [], targets, 3m, 10f, 100f, 3,
            static _ => true, static (_, _) => true)!.Placements.Should().BeEmpty();
        var plan = ExpeditionValuableRoutePlanner.Find(origin, [new(130, 100)], targets, 1m, 10f, 100f, 3,
            static _ => true, static (_, _) => true);
        plan!.Covered.Should().Equal(1L);
        plan.Placements.Should().BeEmpty();
    }

    [TestMethod]
    [TestCategory("Scenario")]
    public void OneBlastCanCoverSeveralValuableRemnantsAndExcludeCheaperOnes()
    {
        ExpeditionValuableRoutePlanner.Target[] targets =
        [
            new(1, new(45, 30), 2m), new(2, new(55, 30), 3m), new(3, new(70, 70), 0.5m)
        ];
        var plan = ExpeditionValuableRoutePlanner.Find(new(10, 10), [], targets, 1m, 15f, 100f, 1,
            static _ => true, static (_, _) => true);

        plan.Should().NotBeNull();
        plan!.Placements.Should().HaveCount(1);
        plan.Covered.Should().BeEquivalentTo(new long[] { 1L, 2L });
        plan.Value.Should().Be(5m);
    }

    [TestMethod]
    [TestCategory("Scenario")]
    public void BridgePlacementsReachAValuableRemnantBeyondOneThrow()
    {
        ExpeditionValuableRoutePlanner.Target[] targets = [new(7, new(130, 10), 2m)];
        var plan = ExpeditionValuableRoutePlanner.Find(new(10, 10), [], targets, 1m, 15f, 40f, 3,
            static _ => true, static (from, to) => NumericsVector2.Distance(from, to) <= 40f);

        plan.Should().NotBeNull();
        plan!.Covered.Should().Equal(7L);
        plan.Placements.Should().HaveCount(3);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void BridgeCanGoAroundAnObstructionEvenWhenTheTargetIsWithinStraightLineReach()
    {
        ExpeditionValuableRoutePlanner.Target[] targets = [new(7, new(40, 10), 2m)];
        var origin = new NumericsVector2(10, 10);
        var plan = ExpeditionValuableRoutePlanner.Find(origin, [], targets, 1m, 5f, 40f, 2,
            static _ => true, (from, to) => NumericsVector2.Distance(from, to) <= 40f && (from != origin || to.Y >= 25f));

        plan.Should().NotBeNull();
        plan!.Covered.Should().Equal(7L);
        plan.Placements.Should().HaveCount(2);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void ExistingExplosivesAreCountedOnceAndTheBestAffordableRewardWinsATie()
    {
        ExpeditionValuableRoutePlanner.Target[] targets =
        [new(1, new(45, 10), 2m), new(2, new(80, 10), 3m), new(3, new(80, 60), 4m)];
        var plan = ExpeditionValuableRoutePlanner.Find(new(10, 10), [new(40, 10)], targets, 1m, 10f, 100f, 1,
            static _ => true, static (_, _) => true);

        plan.Should().NotBeNull();
        plan!.Covered.Should().BeEquivalentTo(new long[] { 1L, 3L });
        plan.Value.Should().Be(6m);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void HigherTotalValueWinsOverMoreRemnants()
    {
        ExpeditionValuableRoutePlanner.Target[] targets =
        [new(1, new(40, 25), 1m), new(2, new(45, 25), 2.8m), new(3, new(75, 80), 4m)];
        var plan = ExpeditionValuableRoutePlanner.Find(new(10, 10), [], targets, 1m, 10f, 120f, 1,
            static _ => true, static (_, _) => true);

        plan.Should().NotBeNull();
        plan!.Covered.Should().Equal(3L);
        plan.Value.Should().Be(4m);
    }

    [TestMethod]
    [TestCategory("Scenario")]
    public void SearchCanPreferBridgingToAClusterOverACloserDeadEnd()
    {
        ExpeditionValuableRoutePlanner.Target[] targets =
        [new(1, new(50, 10), 2m), new(2, new(165, 50), 1m), new(3, new(166, 54), 1m), new(4, new(166, 46), 1m)];
        var plan = ExpeditionValuableRoutePlanner.Find(new(50, 50), [], targets, 1m, 8f, 40f, 3,
            static _ => true, static (from, to) => NumericsVector2.Distance(from, to) <= 40f);

        plan.Should().NotBeNull();
        plan!.Covered.Should().BeEquivalentTo(new long[] { 2L, 3L, 4L });
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void BridgeSearchKeepsTwoHighValueRewardsInReachDespiteNearbyCheaperTargets()
    {
        ExpeditionValuableRoutePlanner.Target[] targets =
        [
            new(1, new(50, 75), 1m), new(2, new(52, 80), 2.8m),
            new(3, new(50, 120), 1m), new(4, new(45, 120), 1m),
            new(5, new(214, 100), 4m), new(6, new(216, 104), 4m)
        ];
        var plan = ExpeditionValuableRoutePlanner.Find(new(100, 100), [], targets, 1m, 8f, 40f, 3,
            static _ => true, static (from, to) => NumericsVector2.DistanceSquared(from, to) <= 1600f);

        plan.Should().NotBeNull();
        plan!.Covered.Should().BeEquivalentTo(new long[] { 5L, 6L });
        plan.Value.Should().Be(8m);
        plan.Placements.Should().HaveCount(3);
    }

    [TestMethod]
    [TestCategory("Boundary")]
    public void RejectsInvalidFactsAndDoesNotPlanAcrossARejectedWire()
    {
        ExpeditionValuableRoutePlanner.Target[] targets = [new(1, new(50, 20), 2m)];
        var plan = ExpeditionValuableRoutePlanner.Find(new(10, 10), [], targets, 1m, 15f, 100f, 2,
            static _ => true, static (_, _) => false);

        plan.Should().NotBeNull();
        plan!.Placements.Should().BeEmpty();
        plan.Covered.Should().BeEmpty();
        ExpeditionValuableRoutePlanner.Find(new(10, 10), [], targets, 1m, 15f, 100f, 2,
            static _ => false, static (_, _) => true)!.Placements.Should().BeEmpty();
        ExpeditionValuableRoutePlanner.Find(new(10, 10), [], targets, 1m, 15f, float.NaN, 2,
            static _ => true, static (_, _) => true).Should().BeNull();
        ExpeditionValuableRoutePlanner.Find(new(10, 10), [], targets, 1m, 15f, 100f, 2,
            static _ => true, static (_, _) => true, new CancellationToken(true)).Should().BeNull();
        ExpeditionValuableRoutePlanner.Find(new(10, 10), [], [targets[0], targets[0] with { Position = new(60, 20) }], 1m, 15f, 100f, 2,
            static _ => true, static (_, _) => true).Should().BeNull();
        ExpeditionValuableRoutePlanner.Find(new(10, 10), [], targets, 1m, float.MaxValue, 100f, 2,
            static _ => true, static (_, _) => true).Should().BeNull();
    }
}
