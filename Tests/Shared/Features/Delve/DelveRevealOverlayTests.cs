namespace ClickIt.Tests.Features.Delve;

[TestClass]
public sealed class DelveRevealOverlayTests
{
    [TestMethod]
    [TestCategory("Regression")]
    public void RememberStops_PreservesInputOrderForEqualStopNumbers()
    {
        Dictionary<long, DelveRevealOverlay.ChartCell> cells = new()
        {
            [1] = new(new RectangleF(20, 0, 20, 20), [], HasEncounter: true, Target: DelveRouteTarget.Lich),
            [2] = new(new RectangleF(40, 0, 20, 20), [], HasEncounter: true, Target: DelveRouteTarget.Aul)
        };
        Dictionary<long, DelveTargetRoutes.Detour> stops = new() { [2] = new(1), [1] = new(1) };

        var remembered = DelveCombinedRoutePlanner.RememberStops(cells, stops, null, new RectangleF(0, 0, 100, 100), null);

        remembered.Select(static stop => stop.Key).Should().Equal(
            DelveCombinedRoutePlanner.StopKey.FromCell(cells[2]), DelveCombinedRoutePlanner.StopKey.FromCell(cells[1]));
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void RememberStops_EnumeratesCallerSuppliedDictionary()
    {
        Dictionary<long, DelveRevealOverlay.ChartCell> cells = new()
        {
            [1] = new(new RectangleF(20, 0, 20, 20), [], HasEncounter: true, Target: DelveRouteTarget.Lich),
            [2] = new(new RectangleF(40, 0, 20, 20), [], HasEncounter: true, Target: DelveRouteTarget.Aul)
        };
        var stops = new EnumerableStopDictionary(new Dictionary<long, DelveTargetRoutes.Detour>
        {
            [2] = new(1),
            [1] = new(1)
        });

        var remembered = DelveCombinedRoutePlanner.RememberStops(cells, stops, null, new RectangleF(0, 0, 100, 100), null);

        remembered.Select(static stop => stop.Key).Should().Equal(
            DelveCombinedRoutePlanner.StopKey.FromCell(cells[2]), DelveCombinedRoutePlanner.StopKey.FromCell(cells[1]));
    }

    private sealed class EnumerableStopDictionary(Dictionary<long, DelveTargetRoutes.Detour> entries)
        : IReadOnlyDictionary<long, DelveTargetRoutes.Detour>, IReadOnlyList<KeyValuePair<long, DelveTargetRoutes.Detour>>
    {
        public int Count => entries.Count;
        public IEnumerable<long> Keys => entries.Keys;
        public IEnumerable<DelveTargetRoutes.Detour> Values => entries.Values;
        public DelveTargetRoutes.Detour this[long key] => entries[key];
        KeyValuePair<long, DelveTargetRoutes.Detour> IReadOnlyList<KeyValuePair<long, DelveTargetRoutes.Detour>>.this[int index]
            => throw new InvalidOperationException("The source must be enumerated.");
        public bool ContainsKey(long key) => entries.ContainsKey(key);
        public bool TryGetValue(long key, out DelveTargetRoutes.Detour value) => entries.TryGetValue(key, out value);
        public IEnumerator<KeyValuePair<long, DelveTargetRoutes.Detour>> GetEnumerator() => entries.GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void RememberStops_EnumeratesReadOnlyPreviousStops()
    {
        Dictionary<long, DelveRevealOverlay.ChartCell> cells = new()
        {
            [1] = new(new RectangleF(20, 0, 20, 20), [], HasEncounter: true, Target: DelveRouteTarget.Lich)
        };
        var first = new DelveCombinedRoutePlanner.RememberedStop(DelveCombinedRoutePlanner.StopKey.FromCell(cells[1]), 1);
        var second = new DelveCombinedRoutePlanner.RememberedStop(new(new NumericsVector2(40, 0), DelveRouteTarget.Aul), 2);
        var previous = new EnumeratorOnlyReadOnlyList<DelveCombinedRoutePlanner.RememberedStop>(first, second);
        var stops = new Dictionary<long, DelveTargetRoutes.Detour> { [1] = new(1) };

        DelveCombinedRoutePlanner.RememberStops(cells, stops, previous, new RectangleF(0, 0, 100, 100), null)
            .Should().Equal(first, second);
        DelveCombinedRoutePlanner.RememberStops(cells, null, previous, new RectangleF(0, 0, 100, 100), null)
            .Should().Equal(first, second);
    }

    [TestMethod]
    [TestCategory("Regression")]
    [DataRow(1, true)]
    [DataRow(2, false)]
    [DataRow(8, false)]
    public void CombinedTargetRoutes_PreferRememberedNumbersOnlyWhenTheTripIsAsShort(int remainingTiles, bool keepOrder)
    {
        const DelveRouteTarget targets = DelveRouteTarget.Lich | DelveRouteTarget.Aul;
        var aulRect = new RectangleF(20 * (remainingTiles + 1), 0, 20, 20);
        var lichRect = new RectangleF(0, 20, 20, 20);
        Dictionary<long, DelveRevealOverlay.ChartCell> before = new()
        {
            [1] = new(aulRect, [], HasEncounter: true, Target: DelveRouteTarget.Aul),
            [2] = new(lichRect, [], HasEncounter: true, Target: DelveRouteTarget.Lich)
        };
        var viewport = new RectangleF(-20, -20, 250, 100);
        var remembered = DelveCombinedRoutePlanner.RememberStops(before,
            new Dictionary<long, DelveTargetRoutes.Detour> { [1] = new(1), [2] = new(2) }, null, viewport, null);

        Dictionary<long, DelveRevealOverlay.ChartCell> current = new()
        {
            [100] = new(new RectangleF(0, 0, 20, 20), [101, 200], Explored: true, Visited: true),
            [101] = new(new RectangleF(20, 0, 20, 20), [102], Explored: true, Visited: true),
            [200] = new(lichRect, [], HasEncounter: true, Target: DelveRouteTarget.Lich)
        };
        for (int tile = 2; tile <= remainingTiles + 1; tile++)
        {
            bool target = tile == remainingTiles + 1;
            current[100 + tile] = new(new RectangleF(20 * tile, 0, 20, 20), target ? [] : [101 + tile],
                HasEncounter: true, Target: target ? DelveRouteTarget.Aul : DelveRouteTarget.None);
        }
        long aulAddress = 101 + remainingTiles;
        var options = new DelveRouteOptions(0, CombineTargets: true);
        var fresh = DelveRevealOverlay.BuildRouteLines(current, targets, routeOptions: options, goalViewport: viewport);
        fresh.Detours![200].Stop.Should().Be(1);

        var resumed = DelveRevealOverlay.BuildRouteLines(current, targets, showTargetCounts: true, routeOptions: options,
            goalViewport: viewport, rememberedStops: remembered);

        resumed.Detours![aulAddress].Stop.Should().Be(keepOrder ? 1 : 2);
        resumed.Detours[200].Stop.Should().Be(keepOrder ? 2 : 1);
        if (keepOrder)
            resumed.Detours[aulAddress].Path!.First().Should().Be(101);
        resumed.TargetCounts![keepOrder ? 200 : aulAddress].Should().Be((remainingTiles + 1).ToString());
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void CombinedTargetRoutes_FallBackWhenARequiredEarlierStopBlocksTheRememberedOrder()
    {
        Dictionary<long, DelveRevealOverlay.ChartCell> cells = new()
        {
            [1] = new(new RectangleF(0, 0, 20, 20), [2], Explored: true),
            [2] = new(new RectangleF(20, 0, 20, 20), [3], HasEncounter: true, Target: DelveRouteTarget.Lich),
            [3] = new(new RectangleF(40, 0, 20, 20), [], HasEncounter: true, Target: DelveRouteTarget.Aul)
        };
        DelveCombinedRoutePlanner.RememberedStop[] remembered =
            [new(DelveCombinedRoutePlanner.StopKey.FromCell(cells[3]), 1), new(DelveCombinedRoutePlanner.StopKey.FromCell(cells[2]), 2)];

        var resumed = DelveRevealOverlay.BuildRouteLines(cells, DelveRouteTarget.Lich | DelveRouteTarget.Aul,
            routeOptions: new DelveRouteOptions(0, CombineTargets: true), rememberedStops: remembered);

        resumed.Detours![2].Stop.Should().Be(1);
        resumed.Detours[3].Stop.Should().Be(2);
        resumed.Detours[3].Path.Should().Equal(2L, 3L);
    }

    [TestMethod]
    [TestCategory("Regression")]
    [DataRow(false)]
    [DataRow(true)]
    public void CombinedTargetRoutes_DoNotRetainAnOrderWithExtraEncounters(bool avoidCavern)
    {
        Dictionary<long, DelveRevealOverlay.ChartCell> cells = new()
        {
            [1] = new(new RectangleF(0, 0, 20, 20), [2, 4], Explored: true),
            [2] = new(new RectangleF(20, 0, 20, 20), [3], HasEncounter: true, TimeLostCavern: true),
            [3] = new(new RectangleF(40, 0, 20, 20), [6], HasEncounter: true, Target: DelveRouteTarget.Aul),
            [4] = new(new RectangleF(0, 20, 20, 20), [5]),
            [5] = new(new RectangleF(20, 20, 20, 20), [6], HasEncounter: true, Target: DelveRouteTarget.Lich),
            [6] = new(new RectangleF(40, 20, 20, 20), [])
        };
        DelveCombinedRoutePlanner.RememberedStop[] remembered =
            [new(DelveCombinedRoutePlanner.StopKey.FromCell(cells[3]), 1), new(DelveCombinedRoutePlanner.StopKey.FromCell(cells[5]), 2)];

        var routes = DelveRevealOverlay.BuildRouteLines(cells, DelveRouteTarget.Aul | DelveRouteTarget.Lich,
            routeOptions: new DelveRouteOptions(0, CombineTargets: true, AvoidTimeLostCavern: avoidCavern),
            rememberedStops: remembered);

        routes.Detours![5].Stop.Should().Be(1);
        routes.RouteEncounterAddresses!.Should().NotContain(2);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void CombinedTargetRoutes_AvoidStonewoodHollowWhenThereIsAnAlternative()
    {
        Dictionary<long, DelveRevealOverlay.ChartCell> cells = new()
        {
            [1] = new(new RectangleF(0, 0, 20, 20), [2, 4], Explored: true),
            [2] = new(new RectangleF(20, 0, 20, 20), [3], HasEncounter: true, StonewoodHollow: true),
            [3] = new(new RectangleF(40, 0, 20, 20), [6], HasEncounter: true, Target: DelveRouteTarget.Aul),
            [4] = new(new RectangleF(0, 20, 20, 20), [5]),
            [5] = new(new RectangleF(20, 20, 20, 20), [6], HasEncounter: true, Target: DelveRouteTarget.Lich),
            [6] = new(new RectangleF(40, 20, 20, 20), [])
        };

        var routes = DelveRevealOverlay.BuildRouteLines(cells, DelveRouteTarget.Aul | DelveRouteTarget.Lich,
            routeOptions: new DelveRouteOptions(0, CombineTargets: true, AvoidStonewoodHollow: true));

        routes.Detours.Should().ContainKey(5);
        routes.Detours![5].Stop.Should().Be(1);
        routes.Detours[5].Path.Should().NotContain(2L);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void CombinedTargetRoutes_AvoidAzurite3WhenThereIsAnAlternative()
    {
        Dictionary<long, DelveRevealOverlay.ChartCell> cells = new()
        {
            [1] = new(new RectangleF(0, 0, 20, 20), [2, 4], Explored: true),
            [2] = new(new RectangleF(20, 0, 20, 20), [3], HasEncounter: true, AvoidAzurite3: true),
            [3] = new(new RectangleF(40, 0, 20, 20), [6], HasEncounter: true, Target: DelveRouteTarget.Aul),
            [4] = new(new RectangleF(0, 20, 20, 20), [5]),
            [5] = new(new RectangleF(20, 20, 20, 20), [6], HasEncounter: true, Target: DelveRouteTarget.Lich),
            [6] = new(new RectangleF(40, 20, 20, 20), [])
        };

        var routes = DelveRevealOverlay.BuildRouteLines(cells, DelveRouteTarget.Aul | DelveRouteTarget.Lich,
            routeOptions: new DelveRouteOptions(0, CombineTargets: true, AvoidAzurite3: true));

        routes.Detours.Should().ContainKey(5);
        routes.Detours![5].Stop.Should().Be(1);
        routes.Detours[5].Path.Should().NotContain(2L);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void CombinedTargetRoutes_PreserveTheMostMatchingNumbersWhenTheFullOrderIsImpossible()
    {
        const DelveRouteTarget target = DelveRouteTarget.Lich;
        Dictionary<long, DelveRevealOverlay.ChartCell> cells = new()
        {
            [1] = new(new RectangleF(0, 20, 20, 20), [2], Explored: true),
            [2] = new(new RectangleF(20, 20, 20, 20), [3, 4, 5], HasEncounter: true, Target: target),
            [3] = new(new RectangleF(40, 20, 20, 20), [], HasEncounter: true, Target: target),
            [4] = new(new RectangleF(20, 40, 20, 20), [], HasEncounter: true, Target: target),
            [5] = new(new RectangleF(20, 0, 20, 20), [], HasEncounter: true, Target: target)
        };
        DelveCombinedRoutePlanner.RememberedStop[] remembered =
        [
            new(DelveCombinedRoutePlanner.StopKey.FromCell(cells[3]), 1),
            new(DelveCombinedRoutePlanner.StopKey.FromCell(cells[4]), 2),
            new(DelveCombinedRoutePlanner.StopKey.FromCell(cells[2]), 3),
            new(DelveCombinedRoutePlanner.StopKey.FromCell(cells[5]), 4)
        ];
        var options = new DelveRouteOptions(0, CombineTargets: true);
        var fresh = DelveRevealOverlay.BuildRouteLines(cells, target, routeOptions: options);
        fresh.Detours![5].Stop.Should().Be(2);

        var resumed = DelveRevealOverlay.BuildRouteLines(cells, target, showTargetCounts: true, routeOptions: options, rememberedStops: remembered);

        resumed.Detours![2].Stop.Should().Be(1);
        resumed.Detours[4].Stop.Should().Be(2);
        resumed.Detours[3].Stop.Should().Be(3);
        resumed.Detours[5].Stop.Should().Be(4);
        resumed.TargetCounts![5].Should().Be("4");
        resumed.Detours.Values.Sum(stop => stop.Path!.Count).Should().Be(fresh.Detours.Values.Sum(stop => stop.Path!.Count));
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void RememberStops_RetainsStreamingGapsAndDropsCompletedExcludedAndChangedEncounters()
    {
        DelveCombinedRoutePlanner.RememberedStop[] previous = Enumerable.Range(1, 7)
            .Select(tile => new DelveCombinedRoutePlanner.RememberedStop(new(new NumericsVector2(tile * 20, 0), DelveRouteTarget.Lich), tile)).ToArray();
        Dictionary<long, DelveRevealOverlay.ChartCell> cells = new()
        {
            [102] = new(new RectangleF(40, 0, 20, 20), [], Visited: true),
            [103] = new(new RectangleF(60, 0, 20, 20), [], HasEncounter: true, Target: DelveRouteTarget.Lich),
            [104] = new(new RectangleF(80, 0, 20, 20), [], HasEncounter: true, Target: DelveRouteTarget.Aul),
            [105] = new(new RectangleF(100, 0, 20, 20), [], HasEncounter: true, Target: DelveRouteTarget.Lich),
            [106] = new(new RectangleF(120, 0, 20, 20), [], HasEncounter: true, Target: DelveRouteTarget.Lich),
            [107] = new(new RectangleF(140, 0, 20, 20), [], HasEncounter: true, Target: DelveRouteTarget.Lich)
        };
        var viewport = new RectangleF(0, 0, 128, 20);
        HashSet<NumericsVector2> excluded = [previous[2].Key.Position];
        var stops = new Dictionary<long, DelveTargetRoutes.Detour> { [106] = new(1), [105] = new(2) };

        DelveCombinedRoutePlanner.RememberStops(cells, stops, previous, viewport, excluded)
            .Should().Equal(previous[5] with { Number = 1 }, previous[4] with { Number = 2 }, previous[0], previous[6]);
        DelveCombinedRoutePlanner.RememberStops(new Dictionary<long, DelveRevealOverlay.ChartCell>(), null, previous, viewport, null)
            .Should().Equal(previous);
    }

    [TestMethod]
    [TestCategory("Regression")]
    [DataRow(false)]
    [DataRow(true)]
    public void CombinedTargetRoutes_BacktrackThroughClearedNodes_AndMatchLabelsToLegs(bool includeFourthTarget)
    {
        var settings = new ClickItSettings();
        DelveRouteOptions.FromSettings(settings).CombineTargets.Should().BeTrue();
        Dictionary<long, DelveRevealOverlay.ChartCell> cells = new()
        {
            [1] = new(new RectangleF(20, 40, 20, 20), [2], Explored: true),
            [2] = new(new RectangleF(40, 40, 20, 20), [3, 4], HasEncounter: true),
            [3] = new(new RectangleF(40, 20, 20, 20), [], HasEncounter: true, Target: DelveRouteTarget.Aul),
            [4] = new(new RectangleF(60, 40, 20, 20), [5], HasEncounter: true),
            [5] = new(new RectangleF(80, 40, 20, 20), [6], HasEncounter: true, Target: DelveRouteTarget.Lich),
            [6] = new(new RectangleF(100, 40, 20, 20), includeFourthTarget ? [7] : [],
                HasEncounter: true, Target: DelveRouteTarget.Architect),
            [100] = new(new RectangleF(20, 80, 20, 20), [101], Explored: true),
            [101] = new(new RectangleF(40, 80, 20, 20), [], HasEncounter: true, Target: DelveRouteTarget.CrystalSpire),
        };
        var targets = DelveRouteTarget.Aul | DelveRouteTarget.Lich | DelveRouteTarget.Architect | DelveRouteTarget.CrystalSpire;
        if (includeFourthTarget)
        {
            cells[7] = new(new RectangleF(120, 40, 20, 20), [], HasEncounter: true, Target: DelveRouteTarget.MoltenCavity);
            targets |= DelveRouteTarget.MoltenCavity;
        }

        var lines = DelveRevealOverlay.BuildRouteLines(cells, targets, showTargetCounts: true, routeOptions: DelveRouteOptions.FromSettings(settings));

        lines.TargetCounts![3].Should().Be("2");
        lines.TargetCounts[5].Should().Be("4");
        lines.TargetCounts[6].Should().Be("5");
        lines.TargetCounts[101].Should().Be("1");
        lines.Detours![3].Stop.Should().Be(1);
        lines.Detours[5].Stop.Should().Be(2);
        lines.Detours[6].Stop.Should().Be(3);
        lines.Detours.Should().NotContainKey(101);
        lines.LegLines![0].Should().HaveCount(2);
        lines.LegLines[1].Should().HaveCount(2);
        lines.LegLines[2].Should().HaveCount(1);
        lines.LegDrawing.Should().BeNull();
        if (includeFourthTarget)
            lines.LegLines[3].Should().HaveCount(1);
        lines.Target.Should().ContainSingle();

        var chart = new RectangleF(0, 0, 180, 120);
        var projection = new DelveRevealOverlay.ChartProjection(chart, chart);
        var markers = lines.Detours.Keys.Select(address => new DelveRevealOverlay.ChartMarker(
            cells[address].Rect, new NumericsVector2(.5f, .5f), DelveNodeIcon.Resolve("Fossil"),
            Target: cells[address].Target, Address: address)).ToArray();
        var nodes = DelveRevealOverlay.BuildMarkers(markers, chart, projection, targets: targets,
            targetCounts: lines.TargetCounts, detours: lines.Detours);
        nodes.Select(node => (node.DetourLabel, node.Leg)).Should().Contain(("#1 / 2", 0)).And
            .Contain(("#2 / 4", 1)).And.Contain(("#3 / 5", 2));
        if (includeFourthTarget)
            nodes.Select(node => (node.DetourLabel, node.Leg)).Should().Contain(("#4 / 6", 3));

        settings.CombineDelveTargetRoutes.Value = false;
        var separate = DelveRevealOverlay.BuildRouteLines(cells, targets, showTargetCounts: true,
            routeOptions: DelveRouteOptions.FromSettings(settings));
        separate.Detours.Should().BeNull();
        separate.TargetCounts![5].Should().Be("3");
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void CombinedTargetRoutes_StopBeforeALegThroughTooManyVisitedTilesOutsideTheExploredNetwork()
    {
        var settings = new ClickItSettings();
        Dictionary<long, DelveRevealOverlay.ChartCell> cells = new()
        {
            [1] = new(new RectangleF(0, 0, 20, 20), [2, 19], Explored: true, Visited: true),
            [2] = new(new RectangleF(20, 0, 20, 20), [10], HasEncounter: true),
            [10] = new(new RectangleF(40, 0, 20, 20), [11], HasEncounter: true, Target: DelveRouteTarget.Aul),
            [11] = new(new RectangleF(60, 0, 20, 20), [12], HasEncounter: true, Target: DelveRouteTarget.Lich),
            [12] = new(new RectangleF(80, 0, 20, 20), [], HasEncounter: true, Target: DelveRouteTarget.Architect),
            [19] = new(new RectangleF(0, 20, 20, 20), [20]),
            [30] = new(new RectangleF(0, 160, 20, 20), [], HasEncounter: true, Target: DelveRouteTarget.CrystalSpire)
        };
        for (int i = 0; i < 6; i++)
            cells.Add(20 + i, new(new RectangleF(0, 20 * (i + 2), 20, 20), i < 5 ? [21 + i] : [30], Visited: true));
        const DelveRouteTarget selected = DelveRouteTarget.Aul | DelveRouteTarget.Lich
            | DelveRouteTarget.Architect | DelveRouteTarget.CrystalSpire;

        var lines = DelveRevealOverlay.BuildRouteLines(cells, selected, showTargetCounts: true,
            routeOptions: DelveRouteOptions.FromSettings(settings));

        lines.Detours!.Keys.Should().BeEquivalentTo(new long[] { 10, 11, 12 });
        lines.Detours[10].Stop.Should().Be(1);
        lines.Detours[11].Stop.Should().Be(2);
        lines.Detours[12].Stop.Should().Be(3);
        lines.TargetCounts.Should().BeEquivalentTo(new Dictionary<long, string>
        {
            [10] = "2",
            [11] = "3",
            [12] = "4",
            [30] = "1"
        });
        lines.LegLines![0].Should().HaveCount(2);
        lines.LegLines[1].Should().HaveCount(1);
        lines.LegLines[2].Should().HaveCount(1);
        lines.Target.Should().HaveCount(8);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void CombinedTargetRoutes_UseTheSameExploredExitAsTheSingleTargetRoute()
    {
        Dictionary<long, DelveRevealOverlay.ChartCell> cells = [];
        List<DelveRevealOverlay.CellLink> links = [];

        // Four stops share the left branch. The right branch is connected by an explored
        // corridor longer than the backtrack limit and a second, unfinished way around it.
        AddChain(1, 7, visited: true);
        cells[1] = cells[1] with { Explored = true };
        cells[7] = cells[7] with { Explored = true };
        AddChain(20, 23);
        links.Add(new(1, 20, true));
        for (long stop = 20; stop <= 23; stop++)
            cells[stop] = cells[stop] with { Target = DelveRouteTarget.Lich };
        AddChain(8, 14);
        links.Add(new(7, 8, true));
        cells[14] = cells[14] with { Target = DelveRouteTarget.CrystalSpire };
        AddChain(30, 35);
        links.Add(new(23, 30, true));
        links.Add(new(35, 8, true));

        var options = new DelveRouteOptions(0, CombineTargets: true);
        var direct = DelveTargetRoutes.FindShortestRoutes(cells, links, DelveRouteTarget.CrystalSpire, null, options);
        direct.Should().Contain((7L, 8L));

        Dictionary<long, DelveTargetRoutes.Detour> stops = [];
        Dictionary<(long, long), int> legs = [];
        Dictionary<long, string> counts = [];
        var combined = DelveTargetRoutes.FindShortestRoutes(cells, links, DelveRouteTarget.Lich | DelveRouteTarget.CrystalSpire,
            counts, options, stops, legs);

        stops[14].Stop.Should().Be(5);
        legs.Should().Contain(new KeyValuePair<(long, long), int>((7L, 8L), 4));
        combined.Should().Contain((3L, 4L)).And.NotContain((23L, 30L));
        counts[14].Should().Be("11");

        void AddChain(long first, long last, bool visited = false)
        {
            for (long address = first; address <= last; address++)
            {
                cells.Add(address, new(default, [], HasEncounter: !visited, Visited: visited));
                if (address > first)
                    links.Add(new(address - 1, address, true));
            }
        }
    }

    [TestMethod]
    [TestCategory("Regression")]
    [DataRow(false, false)]
    [DataRow(true, false)]
    [DataRow(true, true)]
    public void CombinedTargetRoutes_WeighCavernAvoidanceAndKeepPathsWithinTheBacktrackBudget(bool avoid, bool detourExhaustsBudget)
    {
        Dictionary<long, DelveRevealOverlay.ChartCell> cells = new()
        {
            [1] = new(new RectangleF(0, 0, 20, 20), [2], Explored: true),
            [2] = new(new RectangleF(20, 0, 20, 20), [3, 10], HasEncounter: true, Target: DelveRouteTarget.Lich),
            [3] = new(new RectangleF(40, 0, 20, 20), [4], HasEncounter: true, TimeLostCavern: true),
            [4] = new(new RectangleF(60, 0, 20, 20), [5], Visited: true),
            [5] = new(new RectangleF(80, 0, 20, 20), [6], Visited: true),
            [6] = new(new RectangleF(100, 0, 20, 20), [], HasEncounter: true, Target: DelveRouteTarget.MoltenCavity),
            [10] = new(new RectangleF(20, 20, 20, 20), [11], HasEncounter: true),
            [11] = new(new RectangleF(20, 40, 20, 20), [12], Visited: detourExhaustsBudget),
            [12] = new(new RectangleF(40, 40, 20, 20), [13], Visited: detourExhaustsBudget),
            [13] = new(new RectangleF(60, 40, 20, 20), [14], Visited: detourExhaustsBudget),
            [14] = new(new RectangleF(60, 20, 20, 20), [4], Visited: detourExhaustsBudget)
        };
        const DelveRouteTarget targets = DelveRouteTarget.Lich | DelveRouteTarget.MoltenCavity;
        var diagnostics = new DelveTargetRoutes.DelveRouteDiagnostics();

        var lines = DelveRevealOverlay.BuildRouteLines(cells, targets, showTargetCounts: true,
            routeOptions: new DelveRouteOptions(0, CombineTargets: true, AvoidTimeLostCavern: avoid), diagnostics: diagnostics);

        lines.Detours![2].Stop.Should().Be(1);
        lines.Detours[6].Stop.Should().Be(2);
        lines.TargetCounts![6].Should().Be("3");
        bool takesDetour = avoid && !detourExhaustsBudget;
        diagnostics.RouteCount.Should().Be(takesDetour ? 9 : 5);
        lines.LegLines![1].Should().HaveCount(takesDetour ? 8 : 4);
        ScreenLine exploredLink = new(new NumericsVector2(70, 10), new NumericsVector2(90, 10));
        ScreenLine exit = new(new NumericsVector2(90, 10), new NumericsVector2(110, 10));
        lines.LegLines[1].Should().Contain(exploredLink);
        var drawing = lines.LegDrawing;
        drawing.Should().NotBeNull();
        drawing!.Lines[1].Should().NotContain(exploredLink).And.Contain(exit);
        drawing.Starts.Should().Equal(new DelveRevealOverlay.LegStart(exit.Start, Stop: 2));
    }

    [TestMethod]
    [TestCategory("Regression")]
    [DataRow(false, 3L)]
    [DataRow(true, 10L)]
    public void CombinedTargetRoutes_DiscountEachInstantEncounterWithoutChangingTheActualCount(bool prioritizeInstants, long firstStep)
    {
        int instant = DelveRouteOptions.Classify("Inhospitable Camp");
        Dictionary<long, DelveRevealOverlay.ChartCell> cells = new()
        {
            [1] = new(new RectangleF(0, 0, 20, 20), [2], Explored: true),
            [2] = new(new RectangleF(20, 0, 20, 20), [3, 10], HasEncounter: true, Target: DelveRouteTarget.Lich),
            [3] = new(new RectangleF(40, 0, 20, 20), [4], HasEncounter: true),
            [4] = new(new RectangleF(60, 0, 20, 20), [], HasEncounter: true, Target: DelveRouteTarget.MoltenCavity),
            [10] = new(new RectangleF(20, 20, 20, 20), [11], HasEncounter: true, EncounterKind: instant),
            [11] = new(new RectangleF(40, 20, 20, 20), [12], HasEncounter: true, EncounterKind: instant),
            [12] = new(new RectangleF(60, 20, 20, 20), [4], HasEncounter: true, EncounterKind: instant)
        };
        List<DelveRevealOverlay.CellLink> links =
        [
            new(1, 2, true), new(2, 3, true), new(3, 4, true),
            new(2, 10, false), new(10, 11, true), new(11, 12, true), new(12, 4, false)
        ];
        var settings = new ClickItSettings
        {
            EnabledDelveEncounterPriorities = prioritizeInstants ? [DelveRouteOptions.InstantEncounters] : []
        };
        Dictionary<long, string> counts = [];
        Dictionary<long, DelveTargetRoutes.Detour> stops = [];
        Dictionary<(long, long), int> legs = [];

        var routes = DelveTargetRoutes.FindShortestRoutes(cells, links, DelveRouteTarget.Lich | DelveRouteTarget.MoltenCavity,
            counts, DelveRouteOptions.FromSettings(settings), stops, legs);

        stops[4].Stop.Should().Be(2);
        routes.Should().Contain((2L, firstStep));
        counts[4].Should().Be(prioritizeInstants ? "5" : "3");
    }

    [TestMethod]
    [TestCategory("Boundary")]
    [DataRow(true)]
    [DataRow(false)]
    public void CombinedTargetRoutes_RespectTheLegBacktrackBudget(bool overBudget)
    {
        var settings = new ClickItSettings();
        int depth = DelveCombinedRoutePlanner.MaxVisitedTilesPerLeg + (overBudget ? 1 : 0);
        Dictionary<long, DelveRevealOverlay.ChartCell> cells = new()
        {
            [1] = new(new RectangleF(0, 0, 20, 20), [2], Explored: true, Visited: true),
            [2] = new(new RectangleF(20, 0, 20, 20), [10], HasEncounter: true),
            [10] = new(new RectangleF(40, 0, 20, 20), [20], HasEncounter: true, Target: DelveRouteTarget.Aul),
            [30] = new(new RectangleF(40, 20 * (depth + 1), 20, 20), [], HasEncounter: true, Target: DelveRouteTarget.Lich)
        };
        for (int i = 0; i < depth; i++)
            cells.Add(20 + i, new(new RectangleF(40, 20 * (i + 1), 20, 20), i + 1 < depth ? [21 + i] : [30], Visited: true));
        const DelveRouteTarget selected = DelveRouteTarget.Aul | DelveRouteTarget.Lich;

        var lines = DelveRevealOverlay.BuildRouteLines(cells, selected, showTargetCounts: true,
            routeOptions: DelveRouteOptions.FromSettings(settings));

        if (overBudget)
        {
            lines.Detours.Should().BeEmpty();
            lines.LegLines.Should().BeNull();
        }
        else
        {
            lines.Detours!.Keys.Should().BeEquivalentTo(new long[] { 10, 30 });
            lines.Detours[10].Stop.Should().Be(1);
            lines.Detours[30].Stop.Should().Be(2);
            lines.LegLines.Should().NotBeNull();
        }
        lines.TargetCounts![10].Should().Be("2");
        lines.TargetCounts[30].Should().Be("3");
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void CombinedTargetRoutes_OnlyChainGoalsInsideTheViewport()
    {
        var settings = new ClickItSettings();
        Dictionary<long, DelveRevealOverlay.ChartCell> cells = new()
        {
            [1] = new(new RectangleF(0, 0, 20, 20), [2], Explored: true),
            [2] = new(new RectangleF(20, 0, 20, 20), [10], HasEncounter: true),
            [10] = new(new RectangleF(40, 0, 20, 20), [11], HasEncounter: true, Target: DelveRouteTarget.Aul),
            [11] = new(new RectangleF(60, 0, 20, 20), [12], HasEncounter: true, Target: DelveRouteTarget.Lich),
            [12] = new(new RectangleF(80, 0, 20, 20), [], HasEncounter: true, Target: DelveRouteTarget.Architect)
        };
        const DelveRouteTarget selected = DelveRouteTarget.Aul | DelveRouteTarget.Lich | DelveRouteTarget.Architect;

        var near = DelveRevealOverlay.BuildRouteLines(cells, selected, showTargetCounts: true,
            routeOptions: DelveRouteOptions.FromSettings(settings), goalViewport: new RectangleF(0, 0, 70, 20));

        near.Detours!.Keys.Should().BeEquivalentTo(new long[] { 10, 11 });
        near.Detours[11].Stop.Should().Be(2);
        near.TargetCounts.Should().BeEquivalentTo(new Dictionary<long, string> { [10] = "2", [11] = "3" });

        var single = DelveRevealOverlay.BuildRouteLines(cells, selected, showTargetCounts: true,
            routeOptions: DelveRouteOptions.FromSettings(settings), goalViewport: new RectangleF(0, 0, 50, 20));

        single.Detours.Should().BeEmpty();
        single.TargetCounts.Should().BeEquivalentTo(new Dictionary<long, string> { [10] = "2" });
        single.Target.Should().HaveCount(2);

        // The same goals are chained whenever the trip is not combined.
        var separate = DelveRevealOverlay.BuildRouteLines(cells, selected, showTargetCounts: true,
            goalViewport: new RectangleF(0, 0, 50, 20));

        separate.Detours.Should().BeNull();
        separate.TargetCounts.Should().BeEquivalentTo(new Dictionary<long, string> { [10] = "2", [11] = "3", [12] = "4" });
    }

    [TestMethod]
    [TestCategory("Regression")]
    [DataRow(false, true, true)]
    [DataRow(true, true, false)]
    [DataRow(true, false, true)]
    public void RouteTargetExclusions_KeepNodesTraversableAndOnlyApplyToCombinedRoutes(bool excluded, bool combine, bool included)
    {
        var targetRect = new RectangleF(20, 20, 20, 20);
        var chart = new RectangleF(0, 0, 100, 60);
        var projection = new DelveRevealOverlay.ChartProjection(chart, chart);
        var targetPosition = new NumericsVector2(targetRect.X, targetRect.Y);
        HashSet<NumericsVector2> exclusions = excluded ? [targetPosition] : [];
        Dictionary<long, DelveRevealOverlay.ChartCell> cells = new()
        {
            [100] = new(new RectangleF(0, 20, 20, 20), [200], Explored: true),
            [200] = new(targetRect, [300], HasEncounter: true, Target: DelveRouteTarget.Lich),
            [300] = new(new RectangleF(40, 20, 20, 20), [], HasEncounter: true, Target: DelveRouteTarget.Lich)
        };
        var lines = DelveRevealOverlay.BuildRouteLines(cells, DelveRouteTarget.Lich, showTargetCounts: true,
            routeOptions: new DelveRouteOptions(0, CombineTargets: combine), excludedTargets: exclusions);

        lines.TargetCounts!.ContainsKey(200).Should().Be(included);
        lines.TargetCounts[300].Should().Be("2");
        int segmentCount = lines.Target.Length + (lines.LegLines?.Sum(leg => leg.Length) ?? 0);
        segmentCount.Should().Be(2);

        DelveRevealOverlay.ChartMarker[] markers =
        [
            new(targetRect, new NumericsVector2(.5f), DelveNodeIcon.Resolve("BossAbyss"), "Lich",
                DelveRouteTarget.Lich, Address: 200, DrawIcon: false)
        ];
        var nodes = DelveRevealOverlay.BuildMarkers(markers, chart, projection, revealFullMap: false,
            targets: DelveRouteTarget.Lich, excludedTargets: combine ? exclusions : null);
        if (combine)
        {
            var node = nodes.Should().ContainSingle().Which;
            var hovered = DelveRevealOverlay.FindHoveredNode(nodes, node.Center);
            (hovered?.ToggleTarget).Should().Be(targetPosition);
            (hovered?.HoverText).Should().Contain(excluded ? "Right-click to re-include" : "Right-click to exclude");
            node.DrawIcon.Should().BeFalse();
        }
        else
        {
            nodes.Should().BeEmpty();
        }
    }

    [TestMethod]
    [TestCategory("Regression")]
    [DataRow(false)]
    [DataRow(true)]
    public void CombinedTargetRoutes_KeepSearchingPastAnOffscreenTarget(bool avoidTimeLostCavern)
    {
        var settings = new ClickItSettings();
        settings.AvoidDelveTimeLostCavern.Value = avoidTimeLostCavern;
        var options = DelveRouteOptions.FromSettings(settings) with { Discounts = 0 };
        Dictionary<long, DelveRevealOverlay.ChartCell> cells = new()
        {
            [1] = new(new RectangleF(0, 0, 20, 20), [2], Explored: true),
            [2] = new(new RectangleF(20, 0, 20, 20), [3], HasEncounter: true, Target: DelveRouteTarget.HumidFissure),
            [3] = new(new RectangleF(40, 0, 20, 20), [4], HasEncounter: true),
            [4] = new(new RectangleF(40, 20, 20, 20), [], HasEncounter: true, Target: DelveRouteTarget.Lich)
        };
        const DelveRouteTarget selected = DelveRouteTarget.HumidFissure | DelveRouteTarget.Lich;

        var lines = DelveRevealOverlay.BuildRouteLines(cells, selected, showTargetCounts: true,
            routeOptions: options, goalViewport: new RectangleF(40, 20, 20, 20));

        lines.Detours.Should().BeEmpty();
        lines.TargetCounts.Should().BeEquivalentTo(new Dictionary<long, string> { [4] = "3" });
        lines.Target.Should().HaveCount(3);
    }

    [TestMethod]
    [TestCategory("Boundary")]
    [DataRow(0.5f, 0f, 0f, 500f, 250f)]
    [DataRow(1f, -250f, -125f, 750f, 375f)]
    [DataRow(2f, -750f, -375f, 1250f, 625f)]
    public void GetRouteViewport_ExpandsToTheFullyZoomedOutArea(float chartScale, float left, float top, float right, float bottom)
    {
        // The chart is drawn at 200px while the 100x50 clip shows a corner of it, so the
        // visible local area is 500x250 and expansion grows it around its centre.
        var projection = new DelveRevealOverlay.ChartProjection(new RectangleF(0, 0, 1000, 1000), new RectangleF(0, 0, 200, 200));
        var clip = new RectangleF(0, 0, 100, 50);

        var viewport = DelveRevealOverlay.GetRouteViewport(projection, clip, chartScale);

        viewport.Left.Should().BeApproximately(left, 0.01f);
        viewport.Top.Should().BeApproximately(top, 0.01f);
        viewport.Right.Should().BeApproximately(right, 0.01f);
        viewport.Bottom.Should().BeApproximately(bottom, 0.01f);
    }

    [TestMethod]
    [TestCategory("Boundary")]
    public void BuildMarkers_CyclesLegColoursPastThePalette()
    {
        var chart = new RectangleF(0, 0, 400, 100);
        var projection = new DelveRevealOverlay.ChartProjection(chart, chart);
        DelveNodeIcon icon = DelveNodeIcon.Resolve("Fossil");
        DelveRevealOverlay.ChartMarker[] markers = new DelveRevealOverlay.ChartMarker[9];
        Dictionary<long, DelveTargetRoutes.Detour> detours = [];
        for (int stop = 1; stop <= 9; stop++)
        {
            markers[stop - 1] = new(new RectangleF(40 * stop, 10, 20, 20), new NumericsVector2(.5f, .5f), icon, Address: stop);
            detours.Add(stop, new DelveTargetRoutes.Detour(stop));
        }

        var nodes = DelveRevealOverlay.BuildMarkers(markers, chart, projection, detours: detours);

        nodes.Select(node => node.Leg).Should().Equal(0, 1, 2, 3, 4, 5, 6, 7, 0);
    }

    [TestMethod]
    [TestCategory("Settings")]
    public void AzuritePriority_AppendsToSavedOrderAndIsOptIn()
    {
        ClickItSettings settings = new()
        {
            DelveEncounterPriorityOrder = ["Primeval Chamber", "Abyssal Chamber", "Ruined Chamber", "Azurite Cavity"]
        };
        // Rows show the tier while the stored keys keep the chart names.
        DelveRouteOptions.GetPriorityOrder(settings).TakeLast(2).Should().Equal("Azurite Cavity", "Azurite Vault");
        DelveRouteOptions.PriorityDisplayName("Azurite Cavity").Should().Be("Azurite I");
        DelveRouteOptions.PriorityDisplayName("Azurite Vault").Should().Be("Azurite II");
        int kind = DelveRouteOptions.Classify("Azurite Vault");
        DelveRouteOptions.Classify("Contents Unknown", "AzuriteVeinII").Should().Be(kind);
        DelveRouteOptions.Classify("Azurite Vault", "AzuriteVeinIII").Should().Be(0);
        DelveRouteOptions.FromSettings(settings).Discount(kind).Should().Be(0);

        settings.EnabledDelveEncounterPriorities.AddRange(["Azurite Cavity", "Azurite Vault"]);
        DelveRouteOptions options = DelveRouteOptions.FromSettings(settings);
        options.Discount(kind).Should().Be(2);
        options.Discount(DelveRouteOptions.Classify("Azurite Cavity")).Should().Be(3);
        options.Discount(DelveRouteOptions.Classify("Primeval Chamber")).Should().Be(4);

        settings.DelveEncounterPriorityOrder = ["Azurite Vault", "Primeval Chamber"];
        options = DelveRouteOptions.FromSettings(settings);
        options.Discount(kind).Should().Be(3);
        options.Discount(DelveRouteOptions.Classify("Azurite Cavity")).Should().Be(2);
    }

    [TestMethod]
    [TestCategory("Regression")]
    [DataRow("Primeval Chamber", "Primeval Ruins", "ProtoVaalCity", "BossProtoVaal")]
    [DataRow("Abyssal Chamber", "Abyssal City", "AbyssalCity", "BossAbyss")]
    [DataRow("Ruined Chamber", "Vaal Outpost", "VaalCity", "BossVaalCity")]
    public void CityPriority_UsesChartNamesAndIcons_AndPreservesSavedKeys(string savedKey, string chartName,
        string cityAsset, string bossAsset)
    {
        ClickItSettings settings = new()
        {
            DelveEncounterPriorityOrder = [savedKey],
            EnabledDelveEncounterPriorities = [savedKey]
        };
        var options = DelveRouteOptions.FromSettings(settings);
        DelveRouteOptions.GetPriorityOrder(settings).Should().Equal("Instant Encounters", "Azurite Cavity", "Azurite Vault");
        int kind = DelveRouteOptions.Classify(DelveRouteOptions.InstantEncounters);
        DelveRouteOptions.Classify(savedKey).Should().Be(kind);
        DelveRouteOptions.Classify(chartName).Should().Be(kind);
        DelveRouteOptions.Classify("Contents Unknown", cityAsset).Should().Be(kind);
        options.Discount(kind).Should().Be(4);
        DelveRouteOptions.Classify(chartName, bossAsset).Should().Be(0);
    }

    [TestMethod]
    [TestCategory("Settings")]
    public void InstantEncounters_GroupEveryInstantEncounterAndKeepTheOldSavedKey()
    {
        int kind = DelveRouteOptions.Classify(DelveRouteOptions.InstantEncounters);

        // The old saved key and every member name resolve to the same row.
        DelveRouteOptions.Classify("City Encounters").Should().Be(kind);
        foreach (string name in new[]
        {
            "Primeval Chamber", "Primeval Ruins", "Abyssal Chamber", "Abyssal City",
            "Ruined Chamber", "Vaal Outpost", "Inhospitable Camp", "Lifeless Camp",
            "Ravaged Camp", "Mouldy Camp", "Singed Camp", "Wretched Camp"
        })
            DelveRouteOptions.Classify(name).Should().Be(kind, name);

        // A saved order written before the rename keeps its position instead of resetting.
        ClickItSettings legacy = new()
        {
            DelveEncounterPriorityOrder = ["Azurite Vault", "City Encounters"],
            EnabledDelveEncounterPriorities = ["City Encounters"]
        };
        DelveRouteOptions.GetPriorityOrder(legacy).Should().Equal("Azurite Vault", "Instant Encounters", "Azurite Cavity");
        DelveRouteOptions.FromSettings(legacy).Discount(kind).Should().Be(3);
        DelveRouteOptions.IsPriorityEnabled(legacy, DelveRouteOptions.InstantEncounters).Should().BeTrue();
        DelveRouteOptions.IsPriorityEnabled(legacy, "Azurite Cavity").Should().BeFalse();
        DelveRouteOptions.IsPriorityEnabled(legacy, "Unknown").Should().BeFalse();
    }

    [DataTestMethod]
    [DataRow("primeval chamber", null, false)]
    [DataRow("Primeval Chamber", null, true)]
    [DataRow("unknown", "protovaalcity", false)]
    [DataRow("unknown", "ProtoVaalCity", true)]
    [DataRow("Primeval Chamber", "protovaalcity", true)]
    [DataRow("Primeval Chamber", "BossProtoVaal", false)]
    [TestCategory("Regression")]
    public void InstantEncounterClassification_PreservesCaseAndAssetPrecedence(string name, string? asset, bool isInstant)
    {
        int instantKind = DelveRouteOptions.Classify(DelveRouteOptions.InstantEncounters);
        (DelveRouteOptions.Classify(name, asset) == instantKind).Should().Be(isInstant);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void InstantEncounterPriority_RequiresAnExactRecognizedSavedName()
    {
        ClickItSettings settings = new() { EnabledDelveEncounterPriorities = ["primeval chamber", "unknown"] };
        DelveRouteOptions.IsPriorityEnabled(settings, DelveRouteOptions.InstantEncounters).Should().BeFalse();
        settings.EnabledDelveEncounterPriorities.Add("City Encounters");
        DelveRouteOptions.IsPriorityEnabled(settings, DelveRouteOptions.InstantEncounters).Should().BeTrue();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void TargetRoutes_RespectCityRowPositionAndCanChooseALongerRoute()
    {
        Dictionary<long, DelveRevealOverlay.ChartCell> cells = new()
        {
            [1] = new(new RectangleF(0, 0, 20, 20), [], Explored: true),
            [2] = new(new RectangleF(20, 0, 20, 20), [], HasEncounter: true, EncounterKind: DelveRouteOptions.Classify("Azurite Cavity")),
            [3] = new(new RectangleF(0, 20, 20, 20), [], HasEncounter: true, EncounterKind: DelveRouteOptions.Classify("Primeval Ruins")),
            [4] = new(new RectangleF(20, 20, 20, 20), [], HasEncounter: true, Target: DelveRouteTarget.Aul)
        };
        List<DelveRevealOverlay.CellLink> links = [new(1, 2, true), new(1, 3, false), new(2, 4, false), new(3, 4, true)];
        ClickItSettings settings = new();
        settings.EnabledDelveEncounterPriorities.Should().Equal("Primeval Chamber", "Abyssal Chamber", "Ruined Chamber");
        DelveTargetRoutes.FindShortestRoutes(cells, links, DelveRouteTarget.Aul, null, DelveRouteOptions.FromSettings(settings))
            .Should().BeEquivalentTo(new[] { (1L, 3L), (3L, 4L) });

        settings.DelveEncounterPriorityOrder = ["Azurite Cavity", "Azurite Vault", DelveRouteOptions.InstantEncounters];
        settings.EnabledDelveEncounterPriorities.Add("Azurite Cavity");
        DelveRouteOptions.GetPriorityOrder(settings).Should().Equal("Azurite Cavity", "Azurite Vault", DelveRouteOptions.InstantEncounters);
        DelveTargetRoutes.FindShortestRoutes(cells, links, DelveRouteTarget.Aul, null, DelveRouteOptions.FromSettings(settings))
            .Should().BeEquivalentTo(new[] { (1L, 2L), (2L, 4L) });

        settings.EnabledDelveEncounterPriorities = ["Primeval Chamber"];
        DelveTargetRoutes.FindShortestRoutes(cells, links, DelveRouteTarget.Aul, null, DelveRouteOptions.FromSettings(settings))
            .Should().BeEquivalentTo(new[] { (1L, 3L), (3L, 4L) });

        links.RemoveAt(3);
        cells.Add(5, new(new RectangleF(40, 20, 20, 20), []));
        links.Add(new(3, 5, true));
        links.Add(new(5, 4, true));
        var counts = new Dictionary<long, string>();
        DelveTargetRoutes.FindShortestRoutes(cells, links, DelveRouteTarget.Aul, counts, DelveRouteOptions.FromSettings(settings))
            .Should().BeEquivalentTo(new[] { (1L, 3L), (3L, 5L), (4L, 5L) });
        counts[4].Should().Be("2");

        settings.EnabledDelveEncounterPriorities.Clear();
        DelveTargetRoutes.FindShortestRoutes(cells, links, DelveRouteTarget.Aul, null, DelveRouteOptions.FromSettings(settings))
            .Should().BeEquivalentTo(new[] { (1L, 2L), (2L, 4L) });
    }

    [TestMethod]
    [TestCategory("Regression")]
    [DataRow(false, 10, 100L)]
    [DataRow(true, 8, 10L)]
    public void PriorityRow_ChangesRouteChoiceWithoutDiscountingTheDisplayedCount(
        bool moveCitiesToBottom, int actualCount, long selectedFirst)
    {
        Dictionary<long, DelveRevealOverlay.ChartCell> cells = new()
        {
            [1] = new(new RectangleF(0, 0, 20, 20), [], Explored: true),
            [2] = new(new RectangleF(200, 20, 20, 20), [], HasEncounter: true, Target: DelveRouteTarget.Aul)
        };
        List<DelveRevealOverlay.CellLink> links = [];
        AddRoute(10, 7, 0, 0);
        AddRoute(100, 9, 3, 20);
        var settings = new ClickItSettings();
        if (moveCitiesToBottom)
            settings.DelveEncounterPriorityOrder = ["Azurite Cavity", "Azurite Vault", DelveRouteOptions.InstantEncounters];
        Dictionary<long, string> counts = [];

        var route = DelveTargetRoutes.FindShortestRoutes(cells, links, DelveRouteTarget.Aul, counts, DelveRouteOptions.FromSettings(settings));

        route.Should().Contain((1L, selectedFirst));
        route.Should().HaveCount(actualCount);
        counts[2].Should().Be(actualCount.ToString(CultureInfo.InvariantCulture));

        void AddRoute(long first, int intermediateCount, int discountedCount, float y)
        {
            long parent = 1;
            for (int i = 0; i < intermediateCount; i++)
            {
                long address = first + i;
                int kind = i < discountedCount ? DelveRouteOptions.Classify("Primeval Ruins") : 0;
                cells.Add(address, new(new RectangleF((i + 1) * 20, y, 20, 20), [], HasEncounter: true, EncounterKind: kind));
                links.Add(new(parent, address, true));
                parent = address;
            }
            links.Add(new(parent, 2, true));
        }
    }

    [TestMethod]
    [TestCategory("Regression")]
    [DataRow(true, 10L)]
    [DataRow(false, 20L)]
    public void PriorityDiscount_StacksForEveryInstantEncounterOnTheRoute(bool prioritizeInstants, long firstStep)
    {
        // Two branches join at the same target. A is a tile longer but carries three instant
        // encounters, B carries one. With the instant row on top each instant costs 4-4=0, so
        // A scores 0+0+0+4=4 and B scores 0+4+4=8 and A wins. Applying the discount once per
        // route would score A 12 against B 8, so B would win instead.
        Dictionary<long, DelveRevealOverlay.ChartCell> cells = new()
        {
            [1] = new(new RectangleF(0, 0, 20, 20), [], Explored: true),
            [10] = new(new RectangleF(20, 0, 20, 20), [], HasEncounter: true,
                EncounterKind: DelveRouteOptions.Classify("Primeval Ruins")),
            [11] = new(new RectangleF(40, 0, 20, 20), [], HasEncounter: true,
                EncounterKind: DelveRouteOptions.Classify("Primeval Ruins")),
            [12] = new(new RectangleF(60, 0, 20, 20), [], HasEncounter: true,
                EncounterKind: DelveRouteOptions.Classify("Primeval Ruins")),
            [20] = new(new RectangleF(20, 40, 20, 20), [], HasEncounter: true,
                EncounterKind: DelveRouteOptions.Classify("Primeval Ruins")),
            [21] = new(new RectangleF(40, 40, 20, 20), [], HasEncounter: true),
            [30] = new(new RectangleF(80, 0, 20, 20), [], HasEncounter: true, Target: DelveRouteTarget.Aul)
        };
        List<DelveRevealOverlay.CellLink> links =
        [
            new(1, 10, true), new(10, 11, true), new(11, 12, true), new(12, 30, true),
            new(1, 20, false), new(20, 21, true), new(21, 30, false)
        ];
        ClickItSettings settings = new();
        // The defaults already prioritise the instant group, so clear them for the control.
        settings.EnabledDelveEncounterPriorities = prioritizeInstants ? [DelveRouteOptions.InstantEncounters] : [];
        if (prioritizeInstants)
            settings.DelveEncounterPriorityOrder = [DelveRouteOptions.InstantEncounters];

        var route = DelveTargetRoutes.FindShortestRoutes(cells, links, DelveRouteTarget.Aul, null,
            DelveRouteOptions.FromSettings(settings));

        // Without the discount the shorter branch wins, so this also guards the fixture itself.
        route.Should().Contain((1L, firstStep));
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void TargetRoutes_StartAtTheClosestExploredEncounterAndKeepOtherHiddenLinksRed()
    {
        Dictionary<long, DelveRevealOverlay.ChartCell> cells = new()
        {
            [1] = new(new RectangleF(0, 0, 20, 20), [2], Hidden: false, Explored: true),
            [2] = new(new RectangleF(20, 0, 20, 20), [3], Hidden: false),
            [3] = new(new RectangleF(40, 0, 20, 20), [4, 5], Target: DelveRouteTarget.Aul),
            [4] = new(new RectangleF(60, 0, 20, 20), [], Hidden: false, Explored: true),
            [5] = new(new RectangleF(40, 20, 20, 20), [], Target: DelveRouteTarget.MoltenCavity),
            [6] = new(new RectangleF(20, 20, 20, 20), [], Target: DelveRouteTarget.Aul)
        };

        var lines = DelveRevealOverlay.BuildRouteLines(cells, DelveRouteTarget.Aul);

        lines.Target.Should().Equal(new ScreenLine(new NumericsVector2(50, 10), new NumericsVector2(70, 10)));
        lines.Revealed.Should().BeEquivalentTo(new ScreenLine[]
        {
            new(new NumericsVector2(30, 10), new NumericsVector2(50, 10)),
            new(new NumericsVector2(50, 10), new NumericsVector2(50, 30))
        });
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void Overlay_ReportsDrawCostWithoutAddingClickProcessing()
    {
        var overlay = new DelveRevealOverlay(() => string.Empty);

        overlay.Section.Should().Be(RenderSection.DelveRevealOverlay);
        overlay.ProcessingSection.Should().Be(ProcessingSection.Unknown);
        overlay.RefreshTimingChannel.Should().BeNull();
    }

    [TestMethod]
    [TestCategory("Settings")]
    public void TargetRoutes_DefaultToThreeBossesThreeFossilsAndMinionAuraItems()
    {
        var settings = new ClickItSettings();
        var expected = DelveRouteTarget.Aul | DelveRouteTarget.Lich | DelveRouteTarget.Architect
            | DelveRouteTarget.CrystalSpire | DelveRouteTarget.MoltenCavity | DelveRouteTarget.HumidFissure
            | DelveRouteTarget.MinionAuraItems;
        var overlay = new DelveRevealOverlay(() => string.Empty);
        settings.RevealDelveMap.Value.Should().BeFalse();
        settings.ShowDelveTargetRoutes.Value.Should().BeTrue();
        settings.RevealDelveFracturedWalls.Value.Should().BeFalse();
        overlay.IsEnabled(settings).Should().BeTrue();
        DelveTargetRoutes.GetSelectedTargets(settings).Should().Be(expected);
        settings.TargetDelveAzurite1.Value = true;
        DelveTargetRoutes.GetSelectedTargets(settings).Should().Be(expected | DelveRouteTarget.Azurite1);
        settings.TargetDelveAzurite1.Value = false;
        settings.TargetDelveAzurite2.Value = true;
        DelveTargetRoutes.GetSelectedTargets(settings).Should().Be(expected | DelveRouteTarget.Azurite2);
        settings.TargetDelveAzurite2.Value = false;
        settings.TargetDelveAzurite3.Value = true;
        DelveTargetRoutes.GetSelectedTargets(settings).Should().Be(expected | DelveRouteTarget.Azurite3);
        settings.TargetDelveAzurite3.Value = false;
        settings.TargetDelveCrystalSpire.Value = false;
        settings.TargetDelveTimeLostCavern.Value = true;
        DelveTargetRoutes.GetSelectedTargets(settings).Should()
            .Be((expected & ~DelveRouteTarget.CrystalSpire) | DelveRouteTarget.TimeLostCavern);
        settings.ShowDelveTargetRoutes.Value = false;
        overlay.IsEnabled(settings).Should().BeFalse();
        settings.RevealDelveFracturedWalls.Value = true;
        overlay.IsEnabled(settings).Should().BeTrue();
        settings.RevealDelveFracturedWalls.Value = false;
        overlay.IsEnabled(settings).Should().BeFalse();
        settings.RevealDelveMap.Value = true;
        overlay.IsEnabled(settings).Should().BeTrue();
        DelveTargetRoutes.GetSelectedTargets(settings).Should().Be(DelveRouteTarget.None);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void BuildRouteLines_CountsUnfinishedEncountersOnEachGreenRoute()
    {
        Dictionary<long, DelveRevealOverlay.ChartCell> cells = new()
        {
            [1] = new(new RectangleF(0, 0, 20, 20), [2], HasEncounter: true, Explored: true),
            [2] = new(new RectangleF(20, 0, 20, 20), [3], HasEncounter: true),
            [3] = new(new RectangleF(40, 0, 20, 20), [4, 9], BehindWall: true),
            [4] = new(new RectangleF(60, 0, 20, 20), [5], HasEncounter: true, Visited: true),
            [5] = new(new RectangleF(80, 0, 20, 20), [6], HasEncounter: true),
            [6] = new(new RectangleF(100, 0, 20, 20), [7], HasEncounter: true),
            [7] = new(new RectangleF(120, 0, 20, 20), [8], HasEncounter: true),
            [8] = new(new RectangleF(140, 0, 20, 20), [12], HasEncounter: true),
            [9] = new(new RectangleF(40, 20, 20, 20), [], HasEncounter: true, Target: DelveRouteTarget.Aul),
            [10] = new(new RectangleF(40, 40, 20, 20), [], HasEncounter: true, Target: DelveRouteTarget.Aul),
            [11] = new(new RectangleF(160, 20, 20, 20), [12], HasEncounter: true, Target: DelveRouteTarget.HumidFissure),
            [12] = new(new RectangleF(160, 0, 20, 20), [], HasEncounter: true, Target: DelveRouteTarget.MoltenCavity)
        };
        const DelveRouteTarget selected = DelveRouteTarget.Aul | DelveRouteTarget.MoltenCavity;

        var withCounts = DelveRevealOverlay.BuildRouteLines(cells, selected, showTargetCounts: true);
        var withoutCounts = DelveRevealOverlay.BuildRouteLines(cells, selected);

        withCounts.Target.Should().Equal(withoutCounts.Target);
        withCounts.TargetCounts.Should().BeEquivalentTo(new Dictionary<long, string> { [9] = "2", [12] = "6" });
        withoutCounts.TargetCounts.Should().BeNull();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void BuildMarkers_ShowsOnlyOnScreenEncounterIconsAlongSelectedRoutesWhenEnabled()
    {
        Dictionary<long, DelveRevealOverlay.ChartCell> cells = new()
        {
            [1] = new(new RectangleF(0, 0, 20, 20), [2], Hidden: false, HasEncounter: true, Explored: true),
            [2] = new(new RectangleF(20, 0, 20, 20), [3], HasEncounter: true),
            [3] = new(new RectangleF(40, 0, 20, 20), [4, 5], BehindWall: true),
            [4] = new(new RectangleF(60, 0, 20, 20), [], HasEncounter: true, Target: DelveRouteTarget.MoltenCavity),
            [5] = new(new RectangleF(40, 20, 20, 20), [], HasEncounter: true, Target: DelveRouteTarget.HumidFissure)
        };
        var chart = new RectangleF(0, -5, 95, 65);
        var projection = new DelveRevealOverlay.ChartProjection(chart, chart);
        const DelveRouteTarget selected = DelveRouteTarget.MoltenCavity;
        var lines = DelveRevealOverlay.BuildRouteLines(cells, selected, showTargetCounts: true);
        var anchor = new NumericsVector2(.5f, .5f);
        DelveRevealOverlay.ChartMarker[] markers =
        [
            new(cells[1].Rect, anchor, DelveNodeIcon.Resolve("AzuriteVein"), Address: 1, DrawIcon: false),
            new(cells[2].Rect, anchor, DelveNodeIcon.Resolve("AzuriteVeinII"), "Intermediate", Address: 2),
            new(cells[4].Rect, anchor, DelveNodeIcon.Resolve("Fossil"), "Target", selected, Address: 4),
            new(cells[5].Rect, anchor, DelveNodeIcon.Resolve("Fossil"), "Side branch", DelveRouteTarget.HumidFissure, Address: 5)
        ];

        lines.RouteEncounterAddresses.Should().BeEquivalentTo(new long[] { 1, 2, 4 });
        var enabled = DelveRevealOverlay.BuildMarkers(markers, chart, projection, false, selected, lines.TargetCounts,
            lines.RouteEncounterAddresses);
        enabled.Select(node => (node.HoverText, node.RemainingNodeCount)).Should().Equal(("Intermediate", null), ("Target", "2"));

        var disabled = DelveRevealOverlay.BuildMarkers(markers, chart, projection, false, selected, lines.TargetCounts);
        disabled.Should().ContainSingle().Which.HoverText.Should().Be("Target");

        var panned = new RectangleF(36, -5, 60, 65);
        DelveRevealOverlay.BuildMarkers(markers, panned, projection, false, selected, lines.TargetCounts, lines.RouteEncounterAddresses)
            .Should().ContainSingle().Which.HoverText.Should().Be("Target");
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void BuildMarkers_AttachesCountsToVisibleTargetsWithoutRedrawingNativeIcons()
    {
        var chart = new RectangleF(0, 0, 120, 100);
        var projection = new DelveRevealOverlay.ChartProjection(chart, chart);
        DelveNodeIcon icon = DelveNodeIcon.Resolve("Fossil");
        DelveRevealOverlay.ChartMarker[] markers =
        [
            new(new RectangleF(10, 10, 20, 20), new NumericsVector2(.5f, .5f), icon,
                "Molten Cavity", DelveRouteTarget.MoltenCavity, Address: 1),
            new(new RectangleF(40, 40, 20, 20), new NumericsVector2(.5f, .5f), icon,
                Target: DelveRouteTarget.MoltenCavity, Address: 2, DrawIcon: false),
            new(new RectangleF(70, 40, 20, 20), new NumericsVector2(.5f, .5f), icon,
                Target: DelveRouteTarget.MoltenCavity, Address: 3, DrawIcon: false),
            new(new RectangleF(150, 40, 20, 20), new NumericsVector2(.5f, .5f), icon,
                Target: DelveRouteTarget.MoltenCavity, Address: 4, DrawIcon: false)
        ];
        Dictionary<long, string> counts = new() { [1] = "3", [2] = "6", [4] = "7" };

        var nodes = DelveRevealOverlay.BuildMarkers(markers, chart, projection, false, DelveRouteTarget.MoltenCavity, counts);
        nodes.Select(node => (node.DrawIcon, node.RemainingNodeCount)).Should().Equal((true, "3"), (false, "6"));
        DelveRevealOverlay.BuildMarkers(markers, chart, projection, false, DelveRouteTarget.MoltenCavity)
            .Should().ContainSingle().Which.RemainingNodeCount.Should().BeNull();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void BuildRouteLines_SeparatesFracturedWallLinksFromOrdinaryHiddenLinks()
    {
        Dictionary<long, DelveRevealOverlay.ChartCell> cells = new()
        {
            [1] = new(new RectangleF(0, 0, 20, 20), [2], Hidden: false, Explored: true),
            [2] = new(new RectangleF(20, 0, 20, 20), [3], Hidden: false, BehindWall: true,
                WallSide: DelveRevealOverlay.WallApproach.West),
            [3] = new(new RectangleF(40, 0, 20, 20), [], Target: DelveRouteTarget.Aul),
            [4] = new(new RectangleF(0, 20, 20, 20), [5]),
            [5] = new(new RectangleF(20, 20, 20, 20), [])
        };

        var red = DelveRevealOverlay.BuildRouteLines(cells, DelveRouteTarget.None);
        red.FracturedWalls.Should().Equal(
            new ScreenLine(new NumericsVector2(10, 10), new NumericsVector2(30, 10)),
            new ScreenLine(new NumericsVector2(30, 10), new NumericsVector2(50, 10)));
        red.Revealed.Should().Equal(new ScreenLine(new NumericsVector2(10, 30), new NumericsVector2(30, 30)));

        var green = DelveRevealOverlay.BuildRouteLines(cells, DelveRouteTarget.Aul);
        green.Target.Should().Equal(red.FracturedWalls);
        green.Revealed.Should().Equal(red.Revealed);
        green.FracturedWalls.Should().BeEmpty();
    }

    [TestMethod]
    [TestCategory("Regression")]
    [DataRow(true)]
    [DataRow(false)]
    public void BuildRouteLines_DoesNotRevealAWallFromTheWrongSide(bool wallCellVisible)
    {
        Dictionary<long, DelveRevealOverlay.ChartCell> cells = new()
        {
            [1] = new(new RectangleF(0, 0, 20, 20), [2]),
            [2] = new(new RectangleF(20, 0, 20, 20), [3], Hidden: !wallCellVisible, BehindWall: true,
                WallSide: DelveRevealOverlay.WallApproach.West),
            [3] = new(new RectangleF(40, 0, 20, 20), [], Hidden: false, Explored: true)
        };
        var lines = DelveRevealOverlay.BuildRouteLines(cells, DelveRouteTarget.None);

        lines.FracturedWalls.Should().BeEmpty();
        lines.Revealed.Should().BeEmpty();
        lines.Target.Should().BeEmpty();
    }

    [TestMethod]
    [TestCategory("Regression")]
    [DataRow(false)]
    [DataRow(true)]
    public void BuildRouteLines_TargetRouteCanReachAFracturedWallViaDarkness(bool showFracturedWalls)
    {
        var settings = new ClickItSettings();
        settings.RevealDelveFracturedWalls.Value = showFracturedWalls;
        Dictionary<long, DelveRevealOverlay.ChartCell> cells = new()
        {
            [1] = new(new RectangleF(0, 0, 20, 20), [2], Hidden: false, Explored: true),
            [2] = new(new RectangleF(20, 0, 20, 20), [3]),
            [3] = new(new RectangleF(40, 0, 20, 20), [4], BehindWall: true,
                WallSide: DelveRevealOverlay.WallApproach.West),
            [4] = new(new RectangleF(60, 0, 20, 20), [], BehindWall: true, Target: DelveRouteTarget.MoltenCavity)
        };

        var lines = DelveRevealOverlay.BuildRouteLines(cells, DelveTargetRoutes.GetSelectedTargets(settings));

        lines.Target.Should().Equal(
            new ScreenLine(new NumericsVector2(10, 10), new NumericsVector2(30, 10)),
            new ScreenLine(new NumericsVector2(30, 10), new NumericsVector2(50, 10)),
            new ScreenLine(new NumericsVector2(50, 10), new NumericsVector2(70, 10)));
        lines.FracturedWalls.Should().BeEmpty();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void BuildRouteLines_RevealedApproachDoesNotExposeASecondWallInDarkness()
    {
        Dictionary<long, DelveRevealOverlay.ChartCell> cells = new()
        {
            [1] = new(new RectangleF(0, 0, 20, 20), [2], Hidden: false),
            [2] = new(new RectangleF(20, 0, 20, 20), [3], BehindWall: true,
                WallSide: DelveRevealOverlay.WallApproach.West),
            [3] = new(new RectangleF(40, 0, 20, 20), [4], BehindWall: true),
            [4] = new(new RectangleF(60, 0, 20, 20), [5], BehindWall: true,
                WallSide: DelveRevealOverlay.WallApproach.West),
            [5] = new(new RectangleF(80, 0, 20, 20), [], BehindWall: true)
        };

        DelveRevealOverlay.BuildRouteLines(cells, DelveRouteTarget.None).FracturedWalls.Should().Equal(
            new ScreenLine(new NumericsVector2(10, 10), new NumericsVector2(30, 10)),
            new ScreenLine(new NumericsVector2(30, 10), new NumericsVector2(50, 10)));
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void BuildMarkers_ShrinksIconsWithNativeChartZoom()
    {
        var chart = new RectangleF(0, 0, 200, 200);
        DelveRevealOverlay.ChartMarker[] markers =
        [
            new(new RectangleF(80, 80, 40, 40), new NumericsVector2(.5f), DelveNodeIcon.Resolve("Fossil"))
        ];
        var fullZoom = new DelveRevealOverlay.ChartProjection(chart, chart);
        var quarterZoom = new DelveRevealOverlay.ChartProjection(chart, new RectangleF(0, 0, 50, 50), Zoom: .25f);

        var fullMarker = DelveRevealOverlay.BuildMarkers(markers, chart, fullZoom).Should().ContainSingle().Which;
        var smallMarker = DelveRevealOverlay.BuildMarkers(markers, chart, quarterZoom).Should().ContainSingle().Which;
        fullMarker.Radius.Should().BeApproximately(16.8f, .001f);
        smallMarker.Radius.Should().BeApproximately(2.97f, .01f);
    }

    [TestMethod]
    [TestCategory("Regression")]
    [DataRow("Crystal Spire", "Fossil", (int)DelveRouteTarget.CrystalSpire)]
    [DataRow("Molten Cavity", "Fossil", (int)DelveRouteTarget.MoltenCavity)]
    [DataRow("Humid Fissure", "Fossil", (int)DelveRouteTarget.HumidFissure)]
    [DataRow("Smuggler's Stash", "Fossil", (int)DelveRouteTarget.SmugglersStash)]
    [DataRow("Smuggler's Stash", "Maps", (int)DelveRouteTarget.None)]
    [DataRow("The Grand Architect's Temple", "BossVaalCity", (int)DelveRouteTarget.Architect)]
    [DataRow("Lich's Tomb", "BossAbyss", (int)DelveRouteTarget.Lich)]
    [DataRow("Aul's Throne", "BossProtoVaal", (int)DelveRouteTarget.Aul)]
    [DataRow("Grim Copse", "Minion", (int)DelveRouteTarget.MinionAuraItems)]
    [DataRow("Azurite Cavity", "AzuriteVein", (int)DelveRouteTarget.Azurite1)]
    [DataRow("Azurite Vault", "AzuriteVeinII", (int)DelveRouteTarget.Azurite2)]
    [DataRow("Azurite Fissure", "AzuriteVeinIII", (int)DelveRouteTarget.Azurite3)]
    [DataRow("Time-Lost Cavern", "Fossil", (int)DelveRouteTarget.TimeLostCavern)]
    [DataRow("Stonewood Hollow", "Fossil", (int)DelveRouteTarget.StonewoodHollow)]
    [DataRow("Haunted Tomb", "Fossil", (int)DelveRouteTarget.HauntedTomb)]
    public void TargetRoutes_MatchesEncounterIdentity(string name, string asset, int target)
        => DelveTargetRoutes.Classify(name, asset).Should().Be((DelveRouteTarget)target);

    [TestMethod]
    [TestCategory("Regression")]
    public void BuildMarkers_KeepsHiddenNodesHoverableAndIconDrawnSoTheOutlinedCountAppliesInDarkness()
    {
        // The count outline must be drawn for nodes in darkness too, so a hidden target keeps DrawIcon = true
        // (it still gets its own count text) instead of being reduced to a bare count-only node.
        var chart = new RectangleF(0, 0, 120, 100);
        var projection = new DelveRevealOverlay.ChartProjection(chart, chart);
        DelveRevealOverlay.ChartMarker[] markers =
        [
            new(new RectangleF(10, 10, 20, 20), new NumericsVector2(.5f, .5f), DelveNodeIcon.Resolve("Fossil"),
                "Molten Cavity", DelveRouteTarget.MoltenCavity, Address: 1, DrawIcon: true),
            new(new RectangleF(40, 10, 20, 20), new NumericsVector2(.5f, .5f), DelveNodeIcon.Resolve("Fossil"),
                Target: DelveRouteTarget.MoltenCavity, Address: 2, DrawIcon: false)
        ];
        Dictionary<long, string> counts = new() { [1] = "2", [2] = "1" };

        var nodes = DelveRevealOverlay.BuildMarkers(markers, chart, projection, false, DelveRouteTarget.MoltenCavity, counts);

        nodes.Select(node => (node.DrawIcon, node.HoverText, node.RemainingNodeCount))
            .Should().Equal((true, "Molten Cavity", "2"), (false, null, "1"));
        nodes.Should().HaveCount(2, "the hidden target still shows its outlined count");
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void BuildMarkers_TargetOnlyModeShowsOnlyTheSelectedEncounters()
    {
        var chart = new RectangleF(0, 0, 200, 200);
        var projection = new DelveRevealOverlay.ChartProjection(chart, chart);
        var fossil = DelveNodeIcon.Resolve("Fossil");
        DelveRevealOverlay.ChartMarker[] markers =
        [
            new(new RectangleF(20, 20, 30, 30), new NumericsVector2(.5f), fossil, "Crystal Spire", DelveRouteTarget.CrystalSpire),
            new(new RectangleF(75, 20, 30, 30), new NumericsVector2(.5f), fossil, "Haunted Tomb", DelveRouteTarget.HauntedTomb)
        ];

        DelveRevealOverlay.BuildMarkers(markers, chart, projection, revealFullMap: false, DelveRouteTarget.CrystalSpire)
            .Should().ContainSingle().Which.HoverText.Should().Be("Crystal Spire");
        DelveRevealOverlay.BuildMarkers(markers, chart, projection).Should().HaveCount(2);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void TargetRoutes_UsesSamePositionForAnEqualLengthRouteAfterAddressesChange()
    {
        Dictionary<long, DelveRevealOverlay.ChartCell> first = new()
        {
            [90] = new(new RectangleF(0, 0, 20, 20), [10], Hidden: false, Explored: true),
            [10] = new(new RectangleF(20, 0, 20, 20), [20], Target: DelveRouteTarget.Aul),
            [20] = new(new RectangleF(40, 0, 20, 20), [], Hidden: false, Explored: true)
        };
        Dictionary<long, DelveRevealOverlay.ChartCell> second = new()
        {
            [80] = first[20],
            [15] = first[10] with { Links = [80, 10] },
            [10] = first[90] with { Links = [] }
        };

        DelveRevealOverlay.BuildRouteLines(first, DelveRouteTarget.Aul).Target.Should().Equal(
            new ScreenLine(new NumericsVector2(10f, 10f), new NumericsVector2(30f, 10f)));
        DelveRevealOverlay.BuildRouteLines(second, DelveRouteTarget.Aul).Target.Should().Equal(
            DelveRevealOverlay.BuildRouteLines(first, DelveRouteTarget.Aul).Target);
    }

    [TestMethod]
    [TestCategory("Regression")]
    [DataRow(true, 299L, 1000L, false)]
    [DataRow(true, 300L, 50L, false)]
    [DataRow(true, 300L, 90L, true)]
    [DataRow(true, 900L, 5L, true)]
    [DataRow(false, 2999L, 1000L, false)]
    [DataRow(false, 3000L, 1000L, true)]
    public void IsCaptureDue_ReusesStableTopologyAndBoundsRefreshDelay(bool chunksChanged, long ageMs, long stillMs, bool expected)
        => DelveRevealOverlay.IsCaptureDue(chunksChanged, ageMs, stillMs).Should().Be(expected);

    [TestMethod]
    [TestCategory("Regression")]
    [DataRow(true, true, 0L, false)]
    [DataRow(true, true, 60L, true)]
    [DataRow(false, false, 0L, true)]
    [DataRow(false, true, 60L, false)]
    public void ShouldRefreshMarkers_UpdatesDuringPanWithoutWaitingForRouteCapture(
        bool chunksChanged, bool covered, long ageMs, bool expected)
        => DelveRevealOverlay.ShouldRefreshMarkers(chunksChanged, covered, ageMs).Should().Be(expected);

    [TestMethod]
    [TestCategory("Regression")]
    public void ProjectConnections_AvoidsChartSizedAllocationWhenAlmostAllLinesAreOffscreen()
    {
        RectangleF clip = new(0, 0, 100, 100);
        var projection = new DelveRevealOverlay.ChartProjection(clip, clip);
        var lines = new ScreenLine[8192];
        Array.Fill(lines, new ScreenLine(new NumericsVector2(500, 10), new NumericsVector2(520, 10)));
        lines[0] = new ScreenLine(new NumericsVector2(10, 10), new NumericsVector2(30, 10));
        _ = DelveRevealOverlay.ProjectConnections(lines, clip, projection);

        long allocationStart = GC.GetAllocatedBytesForCurrentThread();
        ScreenLine[] result = DelveRevealOverlay.ProjectConnections(lines, clip, projection);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - allocationStart;

        result.Should().Equal(lines[0]);
        allocated.Should().BeLessThan(4096);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void ChartProjection_ProjectsSameLocalCellAtNewPanPosition()
    {
        var localGrid = new RectangleF(0, 0, 6912, 117504);
        var grid = new RectangleF(-244.79994f, -21644.396f, 2332.8f, 39657.6f);
        var cell = new RectangleF(2304, 64224, 144, 144);
        var original = new DelveRevealOverlay.ChartProjection(localGrid, grid).Project(cell);
        original.X.Should().BeApproximately(532.80005f, .01f);
        original.Y.Should().BeApproximately(31.20293f, .01f);

        var movedGrid = new RectangleF(grid.X - 80, grid.Y + 35, grid.Width, grid.Height);
        var moved = new DelveRevealOverlay.ChartProjection(localGrid, movedGrid).Project(cell);
        moved.X.Should().BeApproximately(original.X - 80, .01f);
        moved.Y.Should().BeApproximately(original.Y + 35, .01f);
    }

    [TestMethod]
    [TestCategory("Regression")]
    [DataRow(18f, 12f)]
    [DataRow(9f, 12f)]
    [DataRow(5f, 15f)]
    public void PositionRemainingNodeCount_AlignsTextToTheBottomOfTheIcon(float radius, float textHeight)
    {
        var node = new DelveRevealOverlay.Node(new NumericsVector2(40, 60), radius, DelveNodeIcon.Resolve("BossAbyss"));

        var position = DelveRevealOverlay.PositionRemainingNodeCount(node, textHeight);

        position.X.Should().Be(node.Center.X);
        (position.Y + textHeight).Should().BeApproximately(node.Center.Y + radius - 2f, 0.001f);
    }

    [TestMethod]
    [TestCategory("Regression")]
    [DataRow(40f, 25f, 16f, false)]
    [DataRow(190f, 26f, 30f, true)]
    [DataRow(190f, 150f, 24f, true)]
    public void PositionHoverTooltip_KeepsTheTextAndShadowAboveTheCursor(float x, float y, float textHeight, bool nearRight)
    {
        var cursor = new NumericsVector2(x, y);
        var chart = new RectangleF(20, 25, 180, 140);

        var (position, align) = DelveRevealOverlay.PositionHoverTooltip(cursor, chart, textHeight);

        (position.Y + textHeight + 1f).Should().BeLessThan(cursor.Y);
        position.X.Should().Be(x + (nearRight ? -12f : 12f));
        align.Should().Be(nearRight ? FontAlign.Right : FontAlign.Left);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void FindHoverText_UsesTheClosestIconAcrossEncounterTypes()
    {
        var fossil = DelveNodeIcon.Resolve("Fossil");
        DelveRevealOverlay.Node[] nodes =
        [
            new(new NumericsVector2(20, 20), 8f, fossil, "Smuggler's Stash"),
            new(new NumericsVector2(30, 20), 8f, fossil, "Crystal Spire"),
            new(new NumericsVector2(40, 20), 8f, DelveNodeIcon.Resolve("AzuriteVeinIII"), "Azurite III")
        ];

        (DelveRevealOverlay.FindHoveredNode(nodes, new NumericsVector2(27, 20))?.HoverText).Should().Be("Crystal Spire");
        (DelveRevealOverlay.FindHoveredNode(nodes, new NumericsVector2(37, 20))?.HoverText).Should().Be("Azurite III");
        DelveRevealOverlay.FindHoveredNode(nodes, new NumericsVector2(10, 20)).Should().BeNull();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void FindHoveredNode_PreservesFirstEqualDistanceAndIgnoresNonFiniteDistance()
    {
        var icon = DelveNodeIcon.Resolve("Fossil");
        DelveRevealOverlay.Node[] nodes =
        [
            new(new NumericsVector2(float.NaN, 0), 5f, icon, "invalid"),
            new(new NumericsVector2(1, 0), 5f, icon, "first"),
            new(new NumericsVector2(-1, 0), 5f, icon, "second")
        ];

        DelveRevealOverlay.FindHoveredNode(nodes, NumericsVector2.Zero)?.HoverText.Should().Be("first");
        DelveRevealOverlay.FindHoveredNode([nodes[0]], NumericsVector2.Zero).Should().BeNull();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void BuildConnections_CarriesRevealedAndHiddenAnchorsThroughAnUnmarkedCorner()
    {
        Dictionary<long, DelveRevealOverlay.ChartCell> cells = new()
        {
            [1] = new(new RectangleF(0, 0, 20, 20), [2], Hidden: false, Anchor: new NumericsVector2(.8f, .5f), HasEncounter: true),
            [2] = new(new RectangleF(0, 20, 20, 20), [3], BehindWall: true, Anchor: new NumericsVector2(.2f, .7f),
                WallSide: DelveRevealOverlay.WallApproach.North),
            [3] = new(new RectangleF(0, 40, 20, 20), [4], BehindWall: true, Anchor: new NumericsVector2(.4f, .3f)),
            [4] = new(new RectangleF(20, 40, 20, 20), [], Anchor: new NumericsVector2(.5f, .75f), HasEncounter: true),
            [5] = new(new RectangleF(20, 0, 20, 20), [6]),
            [6] = new(new RectangleF(20, 20, 20, 20), [])
        };

        DelveRevealOverlay.BuildConnections(cells).Should().BeEquivalentTo(new ScreenLine[]
        {
            new(new NumericsVector2(16, 10), new NumericsVector2(16, 30)),
            new(new NumericsVector2(16, 30), new NumericsVector2(16, 55)),
            new(new NumericsVector2(16, 55), new NumericsVector2(30, 55)),
            new(new NumericsVector2(30, 10), new NumericsVector2(30, 30))
        });
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void BuildConnections_KeepsUnanchoredRunsStraightAcrossFractionalCellPositions()
    {
        Dictionary<long, DelveRevealOverlay.ChartCell> cells = new()
        {
            [1] = new(new RectangleF(0, 0, 20, 20), [2], Anchor: new NumericsVector2(.25f, .75f)),
            [2] = new(new RectangleF(20, .01f, 20, 20), [3], Anchor: new NumericsVector2(.5f, .4f)),
            [3] = new(new RectangleF(40, .02f, 20, 20), [4]),
            [4] = new(new RectangleF(40, 20, 20, 20), [5]),
            [5] = new(new RectangleF(60, 20, 20, 20), [])
        };

        DelveRevealOverlay.BuildConnections(cells).Should().Equal(
            new ScreenLine(new NumericsVector2(10, 10), new NumericsVector2(30, 10)),
            new ScreenLine(new NumericsVector2(30, 10), new NumericsVector2(50, 10)),
            new ScreenLine(new NumericsVector2(50, 10), new NumericsVector2(50, 30)),
            new ScreenLine(new NumericsVector2(50, 30), new NumericsVector2(70, 30)));
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void BuildConnections_JoinsConflictingOffsetsAtTheSharedEdge()
    {
        Dictionary<long, DelveRevealOverlay.ChartCell> cells = new()
        {
            [1] = new(new RectangleF(0, 0, 20, 20), [2], Anchor: new NumericsVector2(.5f, .25f), HasEncounter: true),
            [2] = new(new RectangleF(20, 0, 20, 20), [1], Anchor: new NumericsVector2(.5f, .75f), HasEncounter: true)
        };

        DelveRevealOverlay.BuildConnections(cells).Should().Equal(
            new ScreenLine(new NumericsVector2(10, 5), new NumericsVector2(20, 5)),
            new ScreenLine(new NumericsVector2(20, 5), new NumericsVector2(20, 15)),
            new ScreenLine(new NumericsVector2(20, 15), new NumericsVector2(30, 15)));
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void BuildConnections_KeepsTheConfirmedWallRouteAcrossRevealedCells()
    {
        Dictionary<long, DelveRevealOverlay.ChartCell> cells = new()
        {
            [1] = new(new RectangleF(0, 0, 20, 20), [2, 4], Hidden: false),
            [2] = new(new RectangleF(20, 0, 20, 20), [3], Hidden: false, BehindWall: true,
                WallSide: DelveRevealOverlay.WallApproach.West),
            [3] = new(new RectangleF(40, 0, 20, 20), [], Hidden: false, BehindWall: true),
            [4] = new(new RectangleF(0, 20, 20, 20), [1], Hidden: false)
        };

        DelveRevealOverlay.BuildConnections(cells).Should().Equal(
            new ScreenLine(new NumericsVector2(10, 10), new NumericsVector2(30, 10)),
            new ScreenLine(new NumericsVector2(30, 10), new NumericsVector2(50, 10)));
    }

    [TestMethod]
    [TestCategory("Regression")]
    [DataRow(true)]
    [DataRow(false)]
    public void BuildConnections_JoinsTheFirstHiddenNodeToTheRevealedNode(bool linkFromRevealed)
    {
        Dictionary<long, DelveRevealOverlay.ChartCell> cells = new()
        {
            [1] = new(new RectangleF(0, 0, 20, 20), [2], Hidden: false),
            [2] = new(new RectangleF(20, 0, 20, 20), linkFromRevealed ? [1, 3] : [1],
                Hidden: false, Anchor: new NumericsVector2(.75f, .25f), HasEncounter: true),
            [3] = new(new RectangleF(40, 0, 20, 20), linkFromRevealed ? [] : [2],
                Anchor: new NumericsVector2(.25f, .25f), HasEncounter: true)
        };

        DelveRevealOverlay.BuildConnections(cells).Should().Equal(
            new ScreenLine(new NumericsVector2(35, 5), new NumericsVector2(45, 5)));
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void BuildConnections_UsesSharedEdgesBetweenLinkedHiddenCells()
    {
        Dictionary<long, DelveRevealOverlay.ChartCell> hiddenCells = new()
        {
            [1] = new(new RectangleF(0, 0, 20, 20), [1, 2, 3, 5, 99]),
            [2] = new(new RectangleF(20, 0, 20, 20), [1, 4]),
            [3] = new(new RectangleF(20, 20, 20, 20), []),
            [4] = new(new RectangleF(40, 0, 20, 20), [2]),
            [5] = new(new RectangleF(60, 0, 20, 20), []),
            [6] = new(new RectangleF(20, -20, 20, 20), [2])
        };

        DelveRevealOverlay.BuildConnections(hiddenCells).Should().BeEquivalentTo(new ScreenLine[]
        {
            new(new NumericsVector2(10, 10), new NumericsVector2(30, 10)),
            new(new NumericsVector2(30, 10), new NumericsVector2(50, 10)),
            new(new NumericsVector2(30, -10), new NumericsVector2(30, 10))
        });
    }

    [TestMethod]
    [TestCategory("Boundary")]
    [DataRow(147f, true)]
    [DataRow(149f, false)]
    public void MayAffectCoverage_KeepsTheNeighborCellNeededForLinksCrossingTheBoundary(float left, bool expected)
    {
        var coverage = new RectangleF(0, 0, 100, 100);
        var chunk = new RectangleF(left, 0, 384, 384);
        DelveRevealOverlay.MayAffectCoverage(chunk, coverage).Should().Be(expected);
    }

    [TestMethod]
    [TestCategory("Regression")]
    [DataRow(20f, 100f, true)]
    [DataRow(26f, 100f, false)]
    [DataRow(0f, 80f, true)]
    [DataRow(0f, 79f, false)]
    public void ChartProjection_CoversOnlyPansAndZoomsInsideTheCapturedMargin(float x, float size, bool expected)
    {
        var originalGrid = new RectangleF(0, 0, 100, 100);
        var projection = new DelveRevealOverlay.ChartProjection(originalGrid, new RectangleF(x, 0, size, size));
        projection.Covers(new RectangleF(-25, -25, 150, 150), originalGrid).Should().Be(expected);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void MergeStraightRuns_CombinesSharedEdgesWithoutBridgingGapsOrTurns()
    {
        var segments = new ScreenLine[258];
        for (int i = 0; i < 256; i++)
            segments[255 - i] = new ScreenLine(new NumericsVector2(i + 1, 10), new NumericsVector2(i, 10));
        segments[256] = new ScreenLine(new NumericsVector2(256, 10), new NumericsVector2(256, 25));
        segments[257] = new ScreenLine(new NumericsVector2(260, 10), new NumericsVector2(280, 10));

        DelveRouteLineMerger.MergeStraightRuns(segments).Should().BeEquivalentTo(new ScreenLine[]
        {
            new(new NumericsVector2(0, 10), new NumericsVector2(256, 10)),
            new(new NumericsVector2(256, 10), new NumericsVector2(256, 25)),
            new(new NumericsVector2(260, 10), new NumericsVector2(280, 10))
        });
    }

    [TestMethod]
    [TestCategory("Parity")]
    public void MergeStraightRuns_PreservesIdentityMutationAndSortingWhenNoMergeOccurs()
    {
        ScreenLine[] empty = [];
        DelveRouteLineMerger.MergeStraightRuns(empty).Should().BeSameAs(empty);

        ScreenLine[] one = [new(new NumericsVector2(3, 4), new NumericsVector2(1, 2))];
        DelveRouteLineMerger.MergeStraightRuns(one).Should().BeSameAs(one);
        one[0].Should().Be(new ScreenLine(new NumericsVector2(3, 4), new NumericsVector2(1, 2)),
            "the fewer-than-two fast path returns without canonicalizing or sorting");

        ScreenLine[] disjoint =
        [
            new(new NumericsVector2(8, 0), new NumericsVector2(7, 0)),
            new(new NumericsVector2(0, 5), new NumericsVector2(0, 4)),
        ];
        DelveRouteLineMerger.MergeStraightRuns(disjoint).Should().BeSameAs(disjoint);
        disjoint.Should().Equal(
            new ScreenLine(new NumericsVector2(0, 4), new NumericsVector2(0, 5)),
            new ScreenLine(new NumericsVector2(7, 0), new NumericsVector2(8, 0)));
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void MergeLegs_PreservesLegOrderAndInnerArrayMutationSemantics()
    {
        ScreenLine[] unchanged = [new(new NumericsVector2(3, 4), new NumericsVector2(1, 2))];
        ScreenLine[] merged =
        [
            new(new NumericsVector2(2, 0), new NumericsVector2(1, 0)),
            new(new NumericsVector2(1, 0), new NumericsVector2(0, 0))
        ];
        ScreenLine[][] legs = [unchanged, [], merged];

        ScreenLine[][] result = DelveRouteLineMerger.MergeLegs(legs);

        result.Should().HaveCount(3);
        result[0].Should().BeSameAs(unchanged);
        result[1].Should().BeSameAs(legs[1]);
        result[2].Should().NotBeSameAs(merged);
        result[2].Should().Equal(new ScreenLine(new NumericsVector2(0, 0), new NumericsVector2(2, 0)));
        merged[0].Should().Be(new ScreenLine(new NumericsVector2(0, 0), new NumericsVector2(2, 0)));
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void CaptureStats_CountExploredCellsAndEveryRouteLeg()
    {
        Dictionary<long, DelveRevealOverlay.ChartCell> cells = new()
        {
            [1] = new(new RectangleF(0, 0, 20, 20), [], Explored: true),
            [2] = new(new RectangleF(20, 0, 20, 20), [], Explored: false),
            [3] = new(new RectangleF(40, 0, 20, 20), [], Explored: true)
        };
        ScreenLine line = new(new NumericsVector2(0, 0), new NumericsVector2(1, 0));
        var lines = new DelveRevealOverlay.RouteLines([], [line], [], LegLines: [[line, line], [], [line]]);
        var diagnostics = new DelveTargetRoutes.DelveRouteDiagnostics();
        diagnostics.Capture(4, 2, ["Lich", "Aul"]);

        var stats = DelveRevealOverlay.BuildCaptureStats(7, cells, lines, diagnostics);

        stats.ChunksSeen.Should().Be(7);
        stats.CellsCaptured.Should().Be(3);
        stats.ExploredCells.Should().Be(2);
        stats.GoalCells.Should().Be(4);
        stats.TargetsFilteredByViewport.Should().Be(2);
        stats.RouteSegments.Should().Be(4);
        stats.Goals.Should().Be("Lich, Aul");
        var withoutDiagnostics = DelveRevealOverlay.BuildCaptureStats(0, [], lines with { LegLines = null }, null);
        withoutDiagnostics.RouteSegments.Should().Be(1);
        withoutDiagnostics.Goals.Should().Be("not planned");
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void RouteDiagnostics_CountPresentGoalLinksIncludingDuplicates()
    {
        Dictionary<long, DelveRevealOverlay.ChartCell> cells = new()
        {
            [1] = new(new RectangleF(0, 0, 20, 20), [], Explored: true),
            [2] = new(new RectangleF(20, 0, 20, 20), [1, 99, 1], Target: DelveRouteTarget.Lich),
            [3] = new(new RectangleF(40, 0, 20, 20), [], Target: DelveRouteTarget.Lich)
        };
        var diagnostics = new DelveTargetRoutes.DelveRouteDiagnostics();

        DelveTargetRoutes.FindShortestRoutes(cells, [], DelveRouteTarget.Lich, null, diagnostics: diagnostics);

        diagnostics.GoalLinks.Should().Be("2:links=3 present=2, 3:links=0 present=0");
    }

    [TestMethod]
    [TestCategory("Boundary")]
    public void ProjectConnections_ClipsLinkedCellsToTheViewportWhenPanningAndZooming()
    {
        var projection = new DelveRevealOverlay.ChartProjection(new RectangleF(0, 0, 100, 100), new RectangleF(-20, -10, 200, 200));
        ScreenLine[] connections =
        [
            new(new NumericsVector2(0, 10), new NumericsVector2(40, 10)),
            new(new NumericsVector2(15, 0), new NumericsVector2(15, 40)),
            new(new NumericsVector2(0, 40), new NumericsVector2(40, 40))
        ];

        DelveRevealOverlay.ProjectConnections(connections, new RectangleF(0, 0, 40, 30), projection)
            .Should().Equal(
                new ScreenLine(new NumericsVector2(0, 10), new NumericsVector2(40, 10)),
                new ScreenLine(new NumericsVector2(10, 0), new NumericsVector2(10, 30)));
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void ProjectLegLines_PreservesLegOrderEmptyLegsAndClipping()
    {
        var projection = new DelveRevealOverlay.ChartProjection(new RectangleF(0, 0, 100, 100), new RectangleF(-20, -10, 200, 200));
        RectangleF clip = new(0, 0, 40, 30);
        ScreenLine[][] legs =
        [
            [new(new NumericsVector2(0, 10), new NumericsVector2(40, 10))],
            [],
            [new(new NumericsVector2(15, 0), new NumericsVector2(15, 40))]
        ];

        ScreenLine[][] result = DelveRevealOverlay.ProjectLegLines(legs, clip, projection);

        result.Should().HaveCount(3);
        result[0].Should().Equal(new ScreenLine(new NumericsVector2(0, 10), new NumericsVector2(40, 10)));
        result[1].Should().BeEmpty();
        result[2].Should().Equal(new ScreenLine(new NumericsVector2(10, 0), new NumericsVector2(10, 30)));
        DelveRevealOverlay.ProjectLegLines(null, clip, projection).Should().BeEmpty();
    }

    [TestMethod]
    [TestCategory("Regression")]
    [DataRow(false, false, true)]
    [DataRow(true, false, false)]
    [DataRow(false, true, false)]
    [DataRow(null, false, false)]
    [DataRow(false, null, false)]
    public void IsHidden_RequiresBothGameVisibilitySignalsToBeFalse(bool? gameDraws, bool? isVisited, bool expected)
    {
        DelveRevealOverlay.IsHidden(gameDraws, isVisited).Should().Be(expected);
    }

    [TestMethod]
    [TestCategory("Settings")]
    public void AvoidTimeLostCavern_IsOffByDefault()
    {
        var settings = new ClickItSettings();

        settings.AvoidDelveTimeLostCavern.Value.Should().BeFalse();
        DelveRouteOptions.FromSettings(settings).AvoidTimeLostCavern.Should().BeFalse();
        settings.AvoidDelveAzurite3.Value.Should().BeFalse();
        DelveRouteOptions.FromSettings(settings).AvoidAzurite3.Should().BeFalse();
    }

    [TestMethod]
    [TestCategory("Settings")]
    [DataRow(true, false, false)]
    [DataRow(false, true, true)]
    [DataRow(true, true, false)]
    [DataRow(false, false, false)]
    public void AvoidTimeLostCavern_GivesWayToTheExplicitTarget(bool target, bool avoid, bool expectedAvoid)
    {
        ClickItSettings settings = new()
        {
            TargetDelveTimeLostCavern = new ToggleNode(target),
            AvoidDelveTimeLostCavern = new ToggleNode(avoid)
        };

        new SettingsNormalizationService().Apply(settings);

        settings.AvoidDelveTimeLostCavern.Value.Should().Be(expectedAvoid);
        settings.TargetDelveTimeLostCavern.Value.Should().Be(target);
        DelveRouteOptions.FromSettings(settings).AvoidTimeLostCavern.Should().Be(expectedAvoid);
    }

    [TestMethod]
    [TestCategory("Settings")]
    [DataRow(true, false, false)]
    [DataRow(false, true, true)]
    [DataRow(true, true, false)]
    [DataRow(false, false, false)]
    public void AvoidStonewoodHollow_GivesWayToTheExplicitTarget(bool target, bool avoid, bool expectedAvoid)
    {
        ClickItSettings settings = new()
        {
            TargetDelveStonewoodHollow = new ToggleNode(target),
            AvoidDelveStonewoodHollow = new ToggleNode(avoid)
        };

        new SettingsNormalizationService().Apply(settings);

        settings.AvoidDelveStonewoodHollow.Value.Should().Be(expectedAvoid);
        settings.TargetDelveStonewoodHollow.Value.Should().Be(target);
        DelveRouteOptions.FromSettings(settings).AvoidStonewoodHollow.Should().Be(expectedAvoid);
    }

    [TestMethod]
    [TestCategory("Settings")]
    [DataRow(true, false, false)]
    [DataRow(false, true, true)]
    [DataRow(true, true, false)]
    [DataRow(false, false, false)]
    public void AvoidAzurite3_GivesWayToTheExplicitTarget(bool target, bool avoid, bool expectedAvoid)
    {
        ClickItSettings settings = new()
        {
            TargetDelveAzurite3 = new ToggleNode(target),
            AvoidDelveAzurite3 = new ToggleNode(avoid)
        };

        new SettingsNormalizationService().Apply(settings);

        settings.AvoidDelveAzurite3.Value.Should().Be(expectedAvoid);
        settings.TargetDelveAzurite3.Value.Should().Be(target);
        DelveRouteOptions.FromSettings(settings).AvoidAzurite3.Should().Be(expectedAvoid);
    }

    [TestMethod]
    [TestCategory("Regression")]
    [DataRow(true)]
    [DataRow(false)]
    public void AvoidTimeLostCavern_RoutesAroundTheAvoidedNodeWhenThereIsAnotherWay(bool avoid)
    {
        // Either the direct two-tile route passes the cavern, or the three-tile detour avoids it.
        Dictionary<long, DelveRevealOverlay.ChartCell> cells = new()
        {
            [1] = new(new RectangleF(0, 20, 20, 20), [2, 3], Explored: true),
            [2] = new(new RectangleF(20, 20, 20, 20), [5], TimeLostCavern: true),
            [3] = new(new RectangleF(0, 0, 20, 20), [4]),
            [4] = new(new RectangleF(20, 0, 20, 20), [5]),
            [5] = new(new RectangleF(40, 20, 20, 20), [], HasEncounter: true, Target: DelveRouteTarget.MoltenCavity)
        };
        ClickItSettings settings = new() { AvoidDelveTimeLostCavern = new ToggleNode(avoid) };

        HashSet<(long, long)> routes = DelveTargetRoutes.FindShortestRoutes(cells,
            [new(1, 2, true), new(2, 5, true), new(1, 3, false), new(3, 4, true), new(4, 5, false)],
            DelveRouteTarget.MoltenCavity, null, DelveRouteOptions.FromSettings(settings));

        if (avoid)
            routes.Should().BeEquivalentTo(new[] { (1L, 3L), (3L, 4L), (4L, 5L) });
        else
            routes.Should().BeEquivalentTo(new[] { (1L, 2L), (2L, 5L) });
    }

    [TestMethod]
    [TestCategory("Regression")]
    [DataRow(true)]
    [DataRow(false)]
    public void AvoidStonewoodHollow_RoutesAroundTheAvoidedNodeWhenThereIsAnotherWay(bool avoid)
    {
        Dictionary<long, DelveRevealOverlay.ChartCell> cells = new()
        {
            [1] = new(new RectangleF(0, 20, 20, 20), [2, 3], Explored: true),
            [2] = new(new RectangleF(20, 20, 20, 20), [5], StonewoodHollow: true),
            [3] = new(new RectangleF(0, 0, 20, 20), [4]),
            [4] = new(new RectangleF(20, 0, 20, 20), [5]),
            [5] = new(new RectangleF(40, 20, 20, 20), [], HasEncounter: true, Target: DelveRouteTarget.MoltenCavity)
        };
        ClickItSettings settings = new() { AvoidDelveStonewoodHollow = new ToggleNode(avoid) };

        HashSet<(long, long)> routes = DelveTargetRoutes.FindShortestRoutes(cells,
            [new(1, 2, true), new(2, 5, true), new(1, 3, false), new(3, 4, true), new(4, 5, false)],
            DelveRouteTarget.MoltenCavity, null, DelveRouteOptions.FromSettings(settings));

        if (avoid)
            routes.Should().BeEquivalentTo(new[] { (1L, 3L), (3L, 4L), (4L, 5L) });
        else
            routes.Should().BeEquivalentTo(new[] { (1L, 2L), (2L, 5L) });
    }

    [TestMethod]
    [TestCategory("Regression")]
    [DataRow(true)]
    [DataRow(false)]
    public void AvoidAzurite3_RoutesAroundTheAvoidedNodeWhenThereIsAnotherWay(bool avoid)
    {
        Dictionary<long, DelveRevealOverlay.ChartCell> cells = new()
        {
            [1] = new(new RectangleF(0, 20, 20, 20), [2, 3], Explored: true),
            [2] = new(new RectangleF(20, 20, 20, 20), [5], AvoidAzurite3: true),
            [3] = new(new RectangleF(0, 0, 20, 20), [4]),
            [4] = new(new RectangleF(20, 0, 20, 20), [5]),
            [5] = new(new RectangleF(40, 20, 20, 20), [], HasEncounter: true, Target: DelveRouteTarget.MoltenCavity)
        };
        ClickItSettings settings = new() { AvoidDelveAzurite3 = new ToggleNode(avoid) };

        HashSet<(long, long)> routes = DelveTargetRoutes.FindShortestRoutes(cells,
            [new(1, 2, true), new(2, 5, true), new(1, 3, false), new(3, 4, true), new(4, 5, false)],
            DelveRouteTarget.MoltenCavity, null, DelveRouteOptions.FromSettings(settings));

        if (avoid)
            routes.Should().BeEquivalentTo(new[] { (1L, 3L), (3L, 4L), (4L, 5L) });
        else
            routes.Should().BeEquivalentTo(new[] { (1L, 2L), (2L, 5L) });
    }

    [TestMethod]
    [TestCategory("Boundary")]
    public void AvoidAzurite3_StillReachesTheTargetWhenTheOnlyRoutePassesIt()
    {
        Dictionary<long, DelveRevealOverlay.ChartCell> cells = new()
        {
            [1] = new(new RectangleF(0, 0, 20, 20), [2], Explored: true),
            [2] = new(new RectangleF(20, 0, 20, 20), [3], AvoidAzurite3: true),
            [3] = new(new RectangleF(40, 0, 20, 20), [], HasEncounter: true, Target: DelveRouteTarget.MoltenCavity)
        };
        ClickItSettings settings = new() { AvoidDelveAzurite3 = new ToggleNode(true) };

        HashSet<(long, long)> routes = DelveTargetRoutes.FindShortestRoutes(cells,
            [new(1, 2, true), new(2, 3, true)], DelveRouteTarget.MoltenCavity, null,
            DelveRouteOptions.FromSettings(settings));

        routes.Should().BeEquivalentTo(new[] { (1L, 2L), (2L, 3L) });
    }

    [TestMethod]
    [TestCategory("Boundary")]
    public void AvoidStonewoodHollow_StillReachesTheTargetWhenTheOnlyRoutePassesIt()
    {
        Dictionary<long, DelveRevealOverlay.ChartCell> cells = new()
        {
            [1] = new(new RectangleF(0, 0, 20, 20), [2], Explored: true),
            [2] = new(new RectangleF(20, 0, 20, 20), [3], StonewoodHollow: true),
            [3] = new(new RectangleF(40, 0, 20, 20), [], HasEncounter: true, Target: DelveRouteTarget.MoltenCavity)
        };
        ClickItSettings settings = new() { AvoidDelveStonewoodHollow = new ToggleNode(true) };

        HashSet<(long, long)> routes = DelveTargetRoutes.FindShortestRoutes(cells,
            [new(1, 2, true), new(2, 3, true)], DelveRouteTarget.MoltenCavity, null,
            DelveRouteOptions.FromSettings(settings));

        routes.Should().BeEquivalentTo(new[] { (1L, 2L), (2L, 3L) });
    }

    [TestMethod]
    [TestCategory("Boundary")]
    public void AvoidTimeLostCavern_StillReachesTheTargetWhenTheOnlyRoutePassesIt()
    {
        Dictionary<long, DelveRevealOverlay.ChartCell> cells = new()
        {
            [1] = new(new RectangleF(0, 0, 20, 20), [2], Explored: true),
            [2] = new(new RectangleF(20, 0, 20, 20), [3], TimeLostCavern: true),
            [3] = new(new RectangleF(40, 0, 20, 20), [], HasEncounter: true, Target: DelveRouteTarget.MoltenCavity)
        };
        ClickItSettings settings = new() { AvoidDelveTimeLostCavern = new ToggleNode(true) };

        HashSet<(long, long)> routes = DelveTargetRoutes.FindShortestRoutes(cells,
            [new(1, 2, true), new(2, 3, true)], DelveRouteTarget.MoltenCavity, null,
            DelveRouteOptions.FromSettings(settings));

        routes.Should().BeEquivalentTo(new[] { (1L, 2L), (2L, 3L) });
    }

    [TestMethod]
    [TestCategory("Regression")]
    [DataRow(3, 10L)]
    [DataRow(6, 2L)]
    public void AvoidTimeLostCavern_WeighsTheExtraEncountersWithPrioritiesDisabled(int detourEncounters, long firstStep)
    {
        Dictionary<long, DelveRevealOverlay.ChartCell> cells = new()
        {
            [1] = new(default, [], Explored: true),
            [2] = new(default, [], HasEncounter: true, TimeLostCavern: true),
            [3] = new(default, [], HasEncounter: true, Target: DelveRouteTarget.MoltenCavity)
        };
        List<DelveRevealOverlay.CellLink> links = [new(1, 2, true), new(2, 3, true), new(1, 10, false)];
        for (int i = 0; i < detourEncounters; i++)
        {
            long address = 10 + i;
            cells.Add(address, new(default, [], HasEncounter: true));
            links.Add(new(address, i + 1 < detourEncounters ? address + 1 : 3, true));
        }

        var routes = DelveTargetRoutes.FindShortestRoutes(cells, links, DelveRouteTarget.MoltenCavity,
            counts: null, options: new DelveRouteOptions(0, AvoidTimeLostCavern: true));

        routes.Should().Contain((1L, firstStep));
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void BuildMarkers_PreservesNodeOffsetWhilePanningAndZooming_AndOmitsOffscreenMarkers()
    {
        var icon = DelveNodeIcon.Resolve("Fossil");
        DelveRevealOverlay.ChartMarker[] cells =
        [
            new(new RectangleF(0, 20, 20, 20), new NumericsVector2(.25f, .75f), icon),
            new(new RectangleF(20, 20, 20, 20), new NumericsVector2(.5f, .5f), icon)
        ];
        DelveRevealOverlay.TryGetScreenClip(new RectangleF(-20, 0, 180, 140), new RectangleF(200, 100, 80, 90), out RectangleF clip)
            .Should().BeTrue();
        var projection = new DelveRevealOverlay.ChartProjection(new RectangleF(0, 0, 100, 100), new RectangleF(20, -10, 200, 200));

        var marker = DelveRevealOverlay.BuildMarkers(cells, clip, projection).Should().ContainSingle().Which;
        marker.Center.X.Should().Be(30f);
        marker.Center.Y.Should().BeApproximately(55.6f, 0.001f);
        marker.Radius.Should().BeApproximately(16.8f, 0.001f);
        marker.Icon.Should().BeSameAs(icon);
    }

    [TestMethod]
    [TestCategory("Boundary")]
    public void NormalizeAnchor_UsesLocalCellSizeAndIgnoresDefaultPositions()
    {
        DelveRevealOverlay.NormalizeAnchor(new NumericsVector2(27, 27), 144, 144).Should().BeNull();
        DelveRevealOverlay.NormalizeAnchor(NumericsVector2.Zero, 144, 144).Should().BeNull();
        DelveRevealOverlay.NormalizeAnchor(new NumericsVector2(36, 108), 144, 144).Should().Be(new NumericsVector2(.25f, .75f));
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void Resolve_UsesEncounterAssetNameAndFallsBackToGenericIcon()
    {
        DelveNodeIcon generic = DelveNodeIcon.Resolve(null);
        DelveNodeIcon fossil = DelveNodeIcon.Resolve("Art/2DArt/UIImages/InGame/Delve/MapEncounters/Fossil");
        DelveNodeIcon azurite = DelveNodeIcon.Resolve("AzuriteVein");

        fossil.Should().BeSameAs(DelveNodeIcon.Resolve("fossil.dds"));
        fossil.Should().NotBeSameAs(generic).And.NotBeSameAs(azurite);
        DelveNodeIcon.Resolve("AzuriteVeinIII").Should().NotBeSameAs(azurite);
        DelveNodeIcon.Resolve("Unrecognized").Should().BeSameAs(generic);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void Resolve_EmbedsTheRequestedChartAndItemTextures()
    {
        string[] keys = ["AzuriteVein", "AzuriteVeinII", "AzuriteVeinIII", "Weapons", "Breach", "Fossil",
            "Armour", "Gems", "Trinkets", "Blood", "Minion", "Bestiary", "Beyond", "Strongbox", "Cold",
            "AbyssEncounter", "Fire", "AbyssalCity", "BossAbyss", "Chaos", "Lightning", "VaalCity",
            "ProtoVaalCity", "Currency", "Maps", "BossVaalCity", "BossProtoVaal", "Chest", "Curse", "Legion",
            "Talisman", "WarbandChaos", "WarbandCold", "WarbandFire", "WarbandLightning"];
        foreach (string key in keys)
        {
            DelveNodeIcon icon = DelveNodeIcon.Resolve("Art/2DArt/UIImages/InGame/Delve/MapEncounters/" + key);
            icon.AssetName.Should().Be(key);

            using Stream? resource = typeof(DelveNodeIcon).Assembly.GetManifestResourceStream($"ClickIt.Delve.Textures.{key}.webp");
            resource.Should().NotBeNull();
            Span<byte> header = new byte[12];
            resource!.ReadExactly(header);
            header[..4].SequenceEqual("RIFF"u8).Should().BeTrue();
            header[8..].SequenceEqual("WEBP"u8).Should().BeTrue();
        }
    }
}
