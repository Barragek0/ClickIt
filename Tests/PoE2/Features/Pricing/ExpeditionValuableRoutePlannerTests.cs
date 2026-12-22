namespace ClickIt.Tests.PoE2.Features.Pricing;

using global::ClickIt.Features.Pricing;

[TestClass]
public class ExpeditionValuableRoutePlannerTests
{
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
    public void MoreRemnantsTakePriorityOverOneMoreExpensiveReward()
    {
        ExpeditionValuableRoutePlanner.Target[] targets =
        [new(1, new(40, 25), 1m), new(2, new(45, 25), 1m), new(3, new(75, 80), 100m)];
        var plan = ExpeditionValuableRoutePlanner.Find(new(10, 10), [], targets, 1m, 10f, 120f, 1,
            static _ => true, static (_, _) => true);

        plan.Should().NotBeNull();
        plan!.Covered.Should().BeEquivalentTo(new long[] { 1L, 2L });
        plan.Value.Should().Be(2m);
    }

    [TestMethod]
    [TestCategory("Scenario")]
    public void SearchCanPreferBridgingToAClusterOverACloserDeadEnd()
    {
        ExpeditionValuableRoutePlanner.Target[] targets =
        [new(1, new(50, 10), 100m), new(2, new(165, 50), 1m), new(3, new(166, 54), 1m), new(4, new(166, 46), 1m)];
        var plan = ExpeditionValuableRoutePlanner.Find(new(50, 50), [], targets, 1m, 8f, 40f, 3,
            static _ => true, static (from, to) => NumericsVector2.Distance(from, to) <= 40f);

        plan.Should().NotBeNull();
        plan!.Covered.Should().BeEquivalentTo(new long[] { 2L, 3L, 4L });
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
    }
}
