namespace ClickIt.Tests.PoE2.Features.Pricing;

using global::ClickIt.Features.Pricing;

[TestClass]
public class ExpeditionWireRouterTests
{
    [TestMethod]
    [TestCategory("Regression")]
    public void RoutesAroundTerrainUsingTheRequestedPointsDirectionalMasks()
    {
        var grid = ExpeditionPriceOverlay.WireGrid.Create(3, 2, 0, 0, [255, 0, 4, 1, 8, 8])!;
        int[][] terrain = Enumerable.Range(0, 30).Select(_ => Enumerable.Repeat(1, 40).ToArray()).ToArray();
        for (int y = 0; y <= 5; y++)
            terrain[y][11] = 0;
        var router = new ExpeditionWireRouter(grid, ExpeditionWireRouter.Terrain.Create(terrain)!);
        var start = new NumericsVector2(0, 0);
        var end = new NumericsVector2(23, 0);

        router.TryRoute(start, end, out var path).Should().BeTrue();
        path[0].Should().Be(start);
        path[^1].Should().Be(end);
        path.Length.Should().BeGreaterThan(2);
        float wireLength = Enumerable.Range(1, path.Length - 1).Sum(i => NumericsVector2.Distance(path[i - 1], path[i]));
        wireLength.Should().BeGreaterThan(23f);
        router.CanReach(start, end, 23f).Should().BeFalse();
        router.CanReach(start, end, wireLength).Should().BeTrue();
    }

    [TestMethod]
    [TestCategory("Boundary")]
    public void RejectsDisallowedDirectionsAndUnreadableTerrain()
    {
        int[][] terrain = Enumerable.Range(0, 30).Select(_ => Enumerable.Repeat(1, 40).ToArray()).ToArray();
        var blocked = ExpeditionPriceOverlay.WireGrid.Create(3, 2, 0, 0, [255, 0, 2, 1, 8, 8])!;
        var router = new ExpeditionWireRouter(blocked, ExpeditionWireRouter.Terrain.Create(terrain)!);
        router.TryRoute(new(0, 0), new(23, 0), out _).Should().BeFalse();
        router.CanReach(new(0, 0), new(23, 0), 100f).Should().BeFalse();

        var open = ExpeditionPriceOverlay.WireGrid.Create(3, 1, 0, 0, [255, 255, 255])!;
        var clear = new ExpeditionWireRouter(open, ExpeditionWireRouter.Terrain.Create(terrain)!);
        clear.TryRoute(new(0, 0), new(23, 0), out var path).Should().BeTrue();
        path.Should().Equal(new NumericsVector2(0, 0), new NumericsVector2(23, 0));
        var incomplete = new ExpeditionWireRouter(open, ExpeditionWireRouter.Terrain.Create([new int[10]])!);
        incomplete.TryRoute(new(0, 0), new(23, 0), out _).Should().BeFalse();
        router.TryRoute(new(float.NaN, 0), new(23, 0), out _).Should().BeFalse();
    }

    [TestMethod]
    [TestCategory("Boundary")]
    public void AWallInsideOneCoarseCellStillBlocksTheWire()
    {
        var grid = ExpeditionPriceOverlay.WireGrid.Create(1, 1, 0, 0, [255])!;
        var terrain = ExpeditionWireRouter.Terrain.Create([[1, 1, 0, 1, 1]])!;
        var router = new ExpeditionWireRouter(grid, terrain);

        router.TryRoute(new(0, 0), new(1, 0), out _).Should().BeTrue();
        router.TryRoute(new(0, 0), new(4, 0), out _).Should().BeFalse();
    }

    [TestMethod]
    [TestCategory("Boundary")]
    public void TerrainSnapshotIsIsolatedAndRejectsIncompleteRows()
    {
        int[][] rows = [[1, 0], [2, 1]];
        var terrain = ExpeditionWireRouter.Terrain.Create(rows);
        terrain.Should().NotBeNull();
        rows[0][0] = 0;
        terrain!.Clear(0, 0).Should().BeTrue();
        terrain.Clear(1, 0).Should().BeFalse();
        terrain.Clear(0, 1).Should().BeTrue();
        terrain.Clear(2, 0).Should().BeFalse();
        ExpeditionWireRouter.Terrain.Create([[1], [1, 2]]).Should().BeNull();
        ExpeditionWireRouter.Terrain.Create(null).Should().BeNull();
    }
}
