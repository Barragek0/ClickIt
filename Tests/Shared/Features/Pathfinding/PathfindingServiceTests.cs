namespace ClickIt.Tests.Features.Pathfinding
{
    [TestClass]
    public class PathfindingServiceTests
    {
        private readonly PathGridSearch _gridSearch = new();

        [TestMethod]
        [TestCategory("Regression")]
        public void DirectApproachCheckFindsWallAndAllowsDetourOrOccupiedDestination()
        {
            bool[][] grid = CreateGrid(16, 16, defaultValue: true);
            PathfindingService.GridPoint start = new(2, 4), goal = new(10, 4);
            grid[4][10] = false; // A chest can occupy the final tile.
            PathGridSearch.IsDirectApproachBlocked(grid, start, goal).Should().BeFalse();

            grid[4][6] = false;
            PathGridSearch.IsDirectApproachBlocked(grid, start, goal).Should().BeFalse("a single blocked cell has a small clear detour");

            for (int y = 0; y <= 7; y++)
                grid[y][6] = false;
            PathGridSearch.IsDirectApproachBlocked(grid, start, goal).Should().BeTrue();
            PathGridSearch.IsDirectApproachBlocked(grid, new(2, 8), new(10, 8)).Should().BeFalse();
            PathGridSearch.IsDirectApproachBlocked(grid, start, new(17, 4)).Should().BeFalse();
            new ClickItSettings().PathAroundTerrainBlockedLabels.Value.Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Boundary")]
        public void DirectApproachDetectsBarriersInDiagonalRoutes()
        {
            bool[][] grid = CreateGrid(20, 20, defaultValue: true);
            PathfindingService.GridPoint start = new(2, 2), goal = new(16, 16);
            grid[9][9] = false;
            PathGridSearch.IsDirectApproachBlocked(grid, start, goal).Should().BeFalse();
            for (int y = 0; y < grid.Length; y++) grid[y][9] = false;
            PathGridSearch.IsDirectApproachBlocked(grid, start, goal).Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void CloseChestWithBlockedFootprintCanHandOffToTheNormalClick()
        {
            bool[][] grid = CreateGrid(24, 24, defaultValue: true);
            PathfindingService.GridPoint start = new(10, 18), chest = new(10, 10);
            for (int y = 8; y <= 12; y++)
                for (int x = 7; x <= 13; x++)
                    grid[y][x] = false;
            grid[12][9] = true;

            PathGridSearch.IsDirectApproachBlocked(grid, start, chest).Should().BeTrue();
            PathGridSearch.HasClearChestApproach(grid, start, chest).Should().BeTrue();
            PathGridSearch.HasClearChestApproach(grid, new(10, 23), chest).Should().BeFalse();

            for (int x = 0; x < grid[15].Length; x++)
                grid[15][x] = false;
            PathGridSearch.HasClearChestApproach(grid, start, chest).Should().BeFalse("a nearby chest can still be separated by a wall");
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ChestApproachChecksTheFartherEdgeOnThePlayersSide()
        {
            bool[][] grid = CreateGrid(40, 40, defaultValue: true);
            // Relative positions from the dump: player (-8, 5), resolved approach (-3, 5).
            PathfindingService.GridPoint start = new(12, 25), chest = new(20, 20), approach = new(17, 25);
            for (int y = 17; y <= 25; y++)
                for (int x = 17; x <= 23; x++)
                    grid[y][x] = false;
            grid[approach.Y][approach.X] = true;

            PathGridSearch.TryResolveWalkableGoal(grid, chest, 3, out _).Should().BeFalse();
            PathGridSearch.IsDirectApproachBlocked(grid, start, chest).Should().BeTrue();
            PathGridSearch.HasClearChestApproach(grid, start, chest).Should().BeTrue();

            for (int y = 0; y < grid.Length; y++)
                grid[y][15] = false;
            PathGridSearch.HasClearChestApproach(grid, start, chest).Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void AbyssChestApproachAllowsObservedDistanceButNotAWall()
        {
            bool[][] grid = CreateGrid(60, 60, defaultValue: true);
            PathfindingService.GridPoint chest = new(25, 25), player = new(43, 10);
            for (int y = 16; y <= 34; y++)
                for (int x = 16; x <= 33; x++)
                    grid[y][x] = false;

            PathGridSearch.IsDirectApproachBlocked(grid, player, chest).Should().BeTrue();
            PathGridSearch.HasClearChestApproach(grid, player, chest).Should().BeFalse();
            PathGridSearch.HasClearChestApproach(grid, player, chest, abyssChest: true).Should().BeTrue();
            PathGridSearch.HasClearChestApproach(grid, new(44, 10), chest, abyssChest: true).Should().BeFalse();

            for (int y = 0; y < grid.Length; y++) grid[y][37] = false;
            PathGridSearch.HasClearChestApproach(grid, player, chest, abyssChest: true).Should().BeFalse();
        }

        [DataTestMethod]
        [TestCategory("Regression")]
        [DataRow(false)]
        [DataRow(true)]
        public void MinorApproachDetourAllowsNormalClickButLongWallRequiresPathfinding(bool occupiedTarget)
        {
            bool[][] grid = CreateGrid(48, 42, defaultValue: true);
            PathfindingService.GridPoint start = new(4, 20), goal = new(38, 20);
            grid[goal.Y][goal.X] = !occupiedTarget;

            for (int y = 16; y <= 24; y++)
                grid[y][20] = false;
            PathGridSearch.IsDirectApproachBlocked(grid, start, goal).Should().BeTrue();
            _gridSearch.HasMinorApproachDetour(grid, start, goal).Should().BeTrue();

            for (int y = 8; y <= 32; y++)
                grid[y][20] = false;
            _gridSearch.FindPathAStar(grid, start, goal with { X = 37 }, 2_000, out _).Should().NotBeNull();
            _gridSearch.HasMinorApproachDetour(grid, start, goal).Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        [DataRow(100)]
        [DataRow(1_000)]
        [DataRow(6_000)]
        [DataRow(50_000)]
        [DataRow(60_000)]
        public void FindPathAStar_MatchesDenseOracleAcrossShapesAndSearchBudgets(int budget)
        {
            DensePathGridOracle oracle = new();
            Random random = new(5021);
            for (int i = 0; i < 20; i++)
            {
                bool[][] grid = CreateGrid(11 + i * 2, 19 + i, defaultValue: true);
                for (int y = 0; y < grid.Length; y++)
                    for (int x = 0; x < grid[y].Length; x++)
                        grid[y][x] = random.Next(5) != 0;

                PathfindingService.GridPoint start = new(0, 0);
                PathfindingService.GridPoint goal = new(grid[0].Length - 1, grid.Length - 1);
                grid[0][0] = i % 4 != 0;
                grid[goal.Y][goal.X] = true;
                if (i % 4 == 1)
                {
                    grid[goal.Y - 1][goal.X - 1] = false;
                    grid[goal.Y - 1][goal.X] = false;
                    grid[goal.Y][goal.X - 1] = false;
                }

                var expected = oracle.FindPathAStar(grid, start, goal, budget, out int expectedExpanded);
                var actual = _gridSearch.FindPathAStar(grid, start, goal, budget, out int actualExpanded);
                actualExpanded.Should().Be(expectedExpanded);
                if (expected == null)
                    actual.Should().BeNull();
                else
                    actual.Should().Equal(expected);
            }
        }

        [TestMethod]
        [TestCategory("Boundary")]
        [DataRow(30_001, 50_000, true)]
        [DataRow(50_001, 50_000, false)]
        [DataRow(50_001, 60_000, true)]
        public void FindPathAStar_MatchesDenseOracleOnLongRoutes(int width, int budget, bool shouldReachGoal)
        {
            // The search expands the centre row and discovers both adjacent rows.
            bool[][] grid = CreateGrid(width, 3, defaultValue: true);
            PathfindingService.GridPoint start = new(0, 1);
            PathfindingService.GridPoint goal = new(width - 1, 1);
            DensePathGridOracle oracle = new();

            var expected = oracle.FindPathAStar(grid, start, goal, budget, out int expectedExpanded);
            var actual = _gridSearch.FindPathAStar(grid, start, goal, budget, out int actualExpanded);

            actualExpanded.Should().Be(expectedExpanded).And.Be(SystemMath.Min(width, budget));
            if (shouldReachGoal)
            {
                expected.Should().HaveCount(width);
                actual.Should().Equal(expected!);
            }
            else
            {
                expected.Should().BeNull();
                actual.Should().BeNull();
            }
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void FindPathAStar_ShortSearchDoesNotAllocateAreaSizedBuffers()
        {
            bool[] row = new bool[3842];
            Array.Fill(row, true);
            bool[][] grid = new bool[3059][];
            Array.Fill(grid, row);
            PathfindingService.GridPoint start = new(0, 0);
            PathfindingService.GridPoint goal = new(4, 0);
            _ = _gridSearch.FindPathAStar([[true, true]], start, new(1, 0), 100, out _);

            long before = GC.GetAllocatedBytesForCurrentThread();
            var path = _gridSearch.FindPathAStar(grid, start, goal, 6_000, out _);
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

            path.Should().HaveCount(5);
            allocated.Should().BeLessThan(64 * 1024);
        }

        [TestMethod]
        public void TryBuildPathToTarget_ReturnsFalse_WhenGameControllerIsNull()
        {
            var service = new PathfindingService();
            Entity target = ExileCoreOpaqueFactory.CreateOpaqueEntity();
            service.RuntimeState.SetLatestPathState(
                [new PathfindingService.GridPoint(0, 0), new PathfindingService.GridPoint(1, 0)],
                [new Vector2(10, 10), new Vector2(20, 10)], "PreviousPath");

            bool result = service.TryBuildPathToTarget(gameController: null, target, maxExpandedNodes: 500);

            result.Should().BeFalse();
            service.GetDebugSnapshot().LastFailureReason.Should().Be("GameController/target unavailable.");
            service.GetLatestGridPath().Should().BeEmpty();
            service.GetLatestScreenPath().Should().BeEmpty();
        }

        [TestMethod]
        public void TryBuildPathToTarget_ReturnsFalse_WhenTargetIsNull()
        {
            var service = new PathfindingService();
            GameController gameController = ExileCoreOpaqueFactory.CreateOpaqueGameController();

            bool result = service.TryBuildPathToTarget(gameController, target: null, maxExpandedNodes: 500);

            result.Should().BeFalse();
            service.GetDebugSnapshot().LastFailureReason.Should().Be("GameController/target unavailable.");
            service.GetLatestGridPath().Should().BeEmpty();
            service.GetLatestScreenPath().Should().BeEmpty();
        }

        [TestMethod]
        public void TryBuildPathToTarget_RecordsProcessingTiming_WhenHookProvided()
        {
            double recordedMs = -1;
            var service = new PathfindingService(errorHandler: null, recordProcessingMs: ms => recordedMs = ms);
            Entity target = ExileCoreOpaqueFactory.CreateOpaqueEntity();

            bool result = service.TryBuildPathToTarget(gameController: null, target, maxExpandedNodes: 500);

            result.Should().BeFalse();
            recordedMs.Should().BeGreaterThanOrEqualTo(0, "the processing hook fires even on the early-abort path");
        }

        [TestMethod]
        public void FindPathAStar_FindsPath_OnSimpleWalkableGrid()
        {
            bool[][] grid =
            [
                [true, true, true],
                [true, false, true],
                [true, true, true]
            ];

            var path = _gridSearch.FindPathAStar(
                grid,
                new PathfindingService.GridPoint(0, 0),
                new PathfindingService.GridPoint(2, 2),
                500,
                out int expanded);

            path.Should().NotBeNull();
            path!.Count.Should().BeGreaterThan(0);
            path[0].Should().Be(new PathfindingService.GridPoint(0, 0));
            path[^1].Should().Be(new PathfindingService.GridPoint(2, 2));
            expanded.Should().BeGreaterThan(0);
        }

        [TestMethod]
        public void FindPathAStar_RespectsSearchBudget_WhenTooLow()
        {
            bool[][] grid =
            [
                [true, true, true, true, true],
                [true, true, true, true, true],
                [true, true, true, true, true],
                [true, true, true, true, true],
                [true, true, true, true, true]
            ];

            var path = _gridSearch.FindPathAStar(
                grid,
                new PathfindingService.GridPoint(0, 0),
                new PathfindingService.GridPoint(4, 4),
                1,
                out int expanded);

            path.Should().BeNull();
            expanded.Should().Be(1);
        }

        [TestMethod]
        public void FindPathAStar_ConsecutiveCalls_OnDifferentGrids_DoNotLeakState()
        {
            // A* reuses per-thread search buffers with a generation stamp. Run several searches back-to-back on different-sized grids (with obstacles) and verify each still returns a valid path from its own start to its own goal.
            bool[][] small =
            [
                [true, true, true],
                [true, false, true],
                [true, true, true]
            ];
            bool[][] medium = CreateGrid(width: 12, height: 12, defaultValue: true);
            medium[5][5] = false;
            medium[5][6] = false;
            medium[6][5] = false;
            bool[][] large = CreateGrid(width: 40, height: 40, defaultValue: true);
            for (int i = 10; i < 30; i++)
                large[20][i] = false;

            (bool[][] Grid, PathfindingService.GridPoint Start, PathfindingService.GridPoint Goal)[] cases =
            [
                (small, new PathfindingService.GridPoint(0, 0), new PathfindingService.GridPoint(2, 2)),
                (medium, new PathfindingService.GridPoint(0, 0), new PathfindingService.GridPoint(11, 11)),
                (large, new PathfindingService.GridPoint(0, 0), new PathfindingService.GridPoint(39, 39)),
                (small, new PathfindingService.GridPoint(2, 0), new PathfindingService.GridPoint(0, 2)),
            ];

            for (int i = 0; i < cases.Length; i++)
            {
                (bool[][] grid, PathfindingService.GridPoint start, PathfindingService.GridPoint goal) = cases[i];
                var path = _gridSearch.FindPathAStar(grid, start, goal, 5000, out int expanded);
                path.Should().NotBeNull($"search {i} should find a path");
                path![0].Should().Be(start);
                path[^1].Should().Be(goal);
                expanded.Should().BeGreaterThan(0);
            }
        }

        [TestMethod]
        public void FindPathAStar_AfterBudgetLimitedFailure_SubsequentSearchStillSucceeds()
        {
            bool[][] grid = CreateGrid(width: 20, height: 20, defaultValue: true);

            // First search is starved by a tiny budget and aborts partway through.
            var failed = _gridSearch.FindPathAStar(
                grid,
                new PathfindingService.GridPoint(0, 0),
                new PathfindingService.GridPoint(19, 19),
                2,
                out int failedExpanded);
            failed.Should().BeNull();
            failedExpanded.Should().Be(2);

            // A subsequent search must not be corrupted by the aborted one.
            var path = _gridSearch.FindPathAStar(
                grid,
                new PathfindingService.GridPoint(0, 0),
                new PathfindingService.GridPoint(19, 19),
                5000,
                out int expanded);
            path.Should().NotBeNull();
            path![0].Should().Be(new PathfindingService.GridPoint(0, 0));
            path[^1].Should().Be(new PathfindingService.GridPoint(19, 19));
            expanded.Should().BeGreaterThan(0);
        }

        [TestMethod]
        public void TryResolveWalkableGoal_ReturnsAdjacentWalkableTile_WhenDesiredGoalBlocked()
        {
            bool[][] grid =
            [
                [true, true, true],
                [true, false, true],
                [true, true, true]
            ];

            bool ok = PathGridSearch.TryResolveWalkableGoal(
                grid,
                new PathfindingService.GridPoint(1, 1),
                maxRadius: 2,
                out PathfindingService.GridPoint resolved);

            ok.Should().BeTrue();
            resolved.Should().NotBe(new PathfindingService.GridPoint(1, 1));
            grid[resolved.Y][resolved.X].Should().BeTrue();
        }

        [TestMethod]
        public void TryResolveWalkableGoal_ReturnsFalse_WhenNoWalkableTileInRadius()
        {
            bool[][] grid =
            [
                [false, false, false],
                [false, false, false],
                [false, false, false]
            ];

            bool ok = PathGridSearch.TryResolveWalkableGoal(
                grid,
                new PathfindingService.GridPoint(1, 1),
                maxRadius: 2,
                out _);

            ok.Should().BeFalse();
        }

        [TestMethod]
        public void TryResolveBestEffortGoal_UsesDirectGoal_WhenTargetIsInGridAndWalkable()
        {
            bool[][] grid =
            [
                [true, true, true],
                [true, true, true],
                [true, true, true]
            ];

            bool ok = PathGridSearch.TryResolveBestEffortGoal(
                grid,
                new PathfindingService.GridPoint(0, 0),
                new PathfindingService.GridPoint(2, 2),
                out PathfindingService.GridPoint resolved,
                out bool usedFallback,
                out string failureReason);

            ok.Should().BeTrue();
            usedFallback.Should().BeFalse();
            failureReason.Should().BeEmpty();
            resolved.Should().Be(new PathfindingService.GridPoint(2, 2));
        }

        [TestMethod]
        public void TryResolveBestEffortGoal_UsesFallbackForFarOffGridTarget_AndProducesReachableGoal()
        {
            bool[][] grid =
            [
                [true, true, true, true, true],
                [true, true, true, true, true],
                [true, true, true, true, true],
                [true, true, true, true, true],
                [true, true, true, true, true]
            ];

            PathfindingService.GridPoint start = new PathfindingService.GridPoint(2, 2);
            bool ok = PathGridSearch.TryResolveBestEffortGoal(
                grid,
                start,
                new PathfindingService.GridPoint(250, 250),
                out PathfindingService.GridPoint resolved,
                out bool usedFallback,
                out string failureReason);

            ok.Should().BeTrue();
            usedFallback.Should().BeTrue();
            failureReason.Should().BeEmpty();
            resolved.Should().NotBe(start);

            var path = _gridSearch.FindPathAStar(grid, start, resolved, 500, out int expandedNodes);
            path.Should().NotBeNull();
            path!.Count.Should().BeGreaterThan(1);
            expandedNodes.Should().BeGreaterThan(0);
        }

        [TestMethod]
        public void TryResolveBestEffortGoal_ReturnsFalse_WhenTerrainDataIsUnavailable()
        {
            bool ok = PathGridSearch.TryResolveBestEffortGoal(
                walkable: [],
                start: new PathfindingService.GridPoint(0, 0),
                desiredGoal: new PathfindingService.GridPoint(5, 5),
                out _,
                out bool usedFallback,
                out string failureReason);

            ok.Should().BeFalse();
            usedFallback.Should().BeFalse();
            failureReason.Should().Be("Terrain/pathfinding data unavailable.");
        }

        [TestMethod]
        public void TryResolveBestEffortGoal_ReturnsFalse_WhenStartIsOutsideGrid()
        {
            bool[][] grid =
            [
                [true, true, true],
                [true, true, true],
                [true, true, true]
            ];

            bool ok = PathGridSearch.TryResolveBestEffortGoal(
                grid,
                start: new PathfindingService.GridPoint(-1, 0),
                desiredGoal: new PathfindingService.GridPoint(2, 2),
                out _,
                out bool usedFallback,
                out string failureReason);

            ok.Should().BeFalse();
            usedFallback.Should().BeFalse();
            failureReason.Should().Be("Player grid position is outside walkable grid bounds.");
        }

        [TestMethod]
        public void TryResolveBestEffortGoal_UsesSteppedFallback_WhenClampedGoalHasNoNearbyWalkableTile()
        {
            bool[][] grid = CreateGrid(width: 60, height: 60, defaultValue: false);
            grid[10][10] = true;
            grid[12][12] = true;

            bool ok = PathGridSearch.TryResolveBestEffortGoal(
                grid,
                start: new PathfindingService.GridPoint(10, 10),
                desiredGoal: new PathfindingService.GridPoint(59, 59),
                out PathfindingService.GridPoint resolved,
                out bool usedFallback,
                out string failureReason);

            ok.Should().BeTrue();
            usedFallback.Should().BeTrue();
            failureReason.Should().BeEmpty();
            resolved.Should().Be(new PathfindingService.GridPoint(12, 12));
        }

        [TestMethod]
        public void TryResolveBestEffortGoal_ReturnsFalse_WhenNoReachableWalkableTileExists()
        {
            bool[][] grid = CreateGrid(width: 40, height: 40, defaultValue: false);

            bool ok = PathGridSearch.TryResolveBestEffortGoal(
                grid,
                start: new PathfindingService.GridPoint(10, 10),
                desiredGoal: new PathfindingService.GridPoint(39, 39),
                out _,
                out bool usedFallback,
                out string failureReason);

            ok.Should().BeFalse();
            usedFallback.Should().BeFalse();
            failureReason.Should().Be("No reachable walkable tile found toward target within current terrain coverage.");
        }

        [TestMethod]
        public void TryResolveWalkableSample_ReturnsFalse_WhenSampleIsOutsideGrid()
        {
            bool[][] grid =
            [
                [true, true],
                [true, true]
            ];
            object?[] args = [grid, new PathfindingService.GridPoint(-1, 0), default(PathfindingService.GridPoint)];

            bool ok = InvokePrivateGridMethod<bool>("TryResolveWalkableSample", args);

            ok.Should().BeFalse();
            ((PathfindingService.GridPoint)args[2]!).Should().Be(new PathfindingService.GridPoint(-1, 0));
        }

        [TestMethod]
        public void TryResolveWalkableSample_UsesNearbyWalkableFallback_WhenSampleIsBlocked()
        {
            bool[][] grid =
            [
                [true, true, true],
                [true, false, true],
                [true, true, true]
            ];
            object?[] args = [grid, new PathfindingService.GridPoint(1, 1), default(PathfindingService.GridPoint)];

            bool ok = InvokePrivateGridMethod<bool>("TryResolveWalkableSample", args);

            ok.Should().BeTrue();
            PathfindingService.GridPoint resolved = (PathfindingService.GridPoint)args[2]!;
            resolved.Should().NotBe(new PathfindingService.GridPoint(1, 1));
            grid[resolved.Y][resolved.X].Should().BeTrue();
        }

        [TestMethod]
        public void TryFindFurthestReachableGoalTowardTarget_ReturnsFurthestProgressingWalkableCandidate()
        {
            bool[][] grid = CreateGrid(width: 10, height: 10, defaultValue: false);
            grid[0][0] = true;
            grid[2][2] = true;
            grid[6][6] = true;
            object?[] args = [grid, new PathfindingService.GridPoint(0, 0), new PathfindingService.GridPoint(9, 9), default(PathfindingService.GridPoint)];

            bool ok = InvokePrivateGridMethod<bool>("TryFindFurthestReachableGoalTowardTarget", args);

            ok.Should().BeTrue();
            ((PathfindingService.GridPoint)args[3]!).Should().Be(new PathfindingService.GridPoint(6, 6));
        }

        [TestMethod]
        public void TryFindFurthestReachableGoalTowardTarget_ReturnsFalse_WhenNoProgressingCandidateExists()
        {
            bool[][] grid = CreateGrid(width: 8, height: 8, defaultValue: false);
            grid[0][0] = true;
            object?[] args = [grid, new PathfindingService.GridPoint(0, 0), new PathfindingService.GridPoint(7, 7), default(PathfindingService.GridPoint)];

            bool ok = InvokePrivateGridMethod<bool>("TryFindFurthestReachableGoalTowardTarget", args);

            ok.Should().BeFalse();
            ((PathfindingService.GridPoint)args[3]!).Should().Be(new PathfindingService.GridPoint(0, 0));
        }

        [TestMethod]
        public void FailedSearchDiagnostics_ShowExploredSideOfBarrierAndExhaustedFrontier()
        {
            bool[][] grid = CreateGrid(width: 7, height: 5, defaultValue: true);
            for (int y = 0; y < 5; y++)
                grid[y][3] = false;
            var start = new PathfindingService.GridPoint(1, 2);
            var target = new PathfindingService.GridPoint(5, 2);
            var resolved = new PathfindingService.GridPoint(4, 2);

            _gridSearch.FindPathAStar(grid, start, resolved, 100, out int expanded).Should().BeNull();
            var (summary, map) = _gridSearch.DescribeFailedSearch(grid, target, resolved, expanded, 100, true);

            summary.Should().Contain("frontier exhausted").And.Contain("nearest explored=(2,2)");
            map.Should().Contain("xx#GT");
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void FailedSearch_ApproachesTargetOnExploredSideOfBlockedSarcophagus()
        {
            bool[][] grid = CreateGrid(width: 50, height: 50, defaultValue: true);
            for (int y = 16; y <= 28; y++)
                Array.Fill(grid[y], false);
            var start = new PathfindingService.GridPoint(35, 40);
            var target = new PathfindingService.GridPoint(22, 22);
            var inaccessibleGoal = new PathfindingService.GridPoint(22, 15);

            _gridSearch.FindPathAStar(grid, start, inaccessibleGoal, 5000, out int expanded).Should().BeNull();
            expanded.Should().BeGreaterThan(0);
            var path = _gridSearch.BuildExploredApproachPath(grid, start, target, 18);

            path.Should().NotBeNull();
            path!.First().Should().Be(start);
            path!.Last().Should().Be(new PathfindingService.GridPoint(22, 29));
            path.Should().OnlyContain(point => grid[point.Y][point.X] && point.Y >= 29);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void FailedSearch_ChoosesPlayerNearestAmongEquallyCloseTargetTiles()
        {
            bool[][] grid = CreateGrid(width: 9, height: 9, defaultValue: true);
            Array.Fill(grid[4], false);
            grid[5][4] = false;
            var start = new PathfindingService.GridPoint(6, 8);
            var target = new PathfindingService.GridPoint(4, 4);

            _gridSearch.FindPathAStar(grid, start, new(4, 2), 500, out _).Should().BeNull();
            var path = _gridSearch.BuildExploredApproachPath(grid, start, target, 4);

            path.Should().NotBeNull();
            path!.Last().Should().Be(new PathfindingService.GridPoint(5, 5));
        }

        [TestMethod]
        [TestCategory("Boundary")]
        public void FailedSearch_DoesNotReturnAnApproachWithoutProgressOrNearbyExploration()
        {
            bool[][] grid = CreateGrid(width: 100, height: 3, defaultValue: true);
            var start = new PathfindingService.GridPoint(0, 1);
            var target = new PathfindingService.GridPoint(99, 1);
            _gridSearch.FindPathAStar(grid, start, target, 2, out _).Should().BeNull();
            _gridSearch.BuildExploredApproachPath(grid, start, target, 18).Should().BeNull();

            bool[][] isolated = CreateGrid(width: 3, height: 3, defaultValue: false);
            isolated[1][1] = true;
            isolated[0][0] = true;
            var isolatedStart = new PathfindingService.GridPoint(1, 1);
            var isolatedTarget = new PathfindingService.GridPoint(2, 1);
            _gridSearch.FindPathAStar(isolated, isolatedStart, new(0, 0), 10, out _);
            _gridSearch.BuildExploredApproachPath(isolated, isolatedStart, isolatedTarget, 18).Should().BeNull();
        }

        [TestMethod]
        [TestCategory("Boundary")]
        public void FailedSearchDiagnostics_DistinguishBudgetLimitFromExhaustion()
        {
            bool[][] grid = CreateGrid(width: 100, height: 3, defaultValue: true);
            var start = new PathfindingService.GridPoint(0, 1);
            var target = new PathfindingService.GridPoint(99, 1);

            _gridSearch.FindPathAStar(grid, start, target, 2, out int expanded).Should().BeNull();
            var (summary, _) = _gridSearch.DescribeFailedSearch(grid, target, target, expanded, 2, false);

            summary.Should().Contain("budget reached").And.Contain("none in target area");
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void FailedPathSnapshot_PreservesGoalAndTargetForDiagnostics()
        {
            var state = new PathfindingService().RuntimeState;
            var start = new PathfindingService.GridPoint(453, 711);
            var requested = new PathfindingService.GridPoint(343, 670);
            var resolved = new PathfindingService.GridPoint(343, 663);
            state.MarkPathBuildAttempt();
            state.SetGoalResolutionDebugSnapshot(start, requested, resolved, false, "Direct goal");

            state.SetFailedPathBuildSnapshot(50000, 21, "Metadata/Chests/Test", "No route", "budget reached", "map");

            var snapshot = state.GetDebugSnapshot();
            snapshot.LastTargetPath.Should().Be("Metadata/Chests/Test");
            snapshot.LastResolvedGoal.Should().Be(resolved);
            snapshot.LastRequestedGoal.Should().Be(requested);
            snapshot.SearchSummary.Should().Be("budget reached");
            snapshot.GoalAreaMap.Should().Be("map");

            state.ClearLatestPath();
            snapshot = state.GetDebugSnapshot();
            snapshot.LastTargetPath.Should().Be("Metadata/Chests/Test");
            snapshot.LastResolvedGoal.Should().Be(resolved);
            snapshot.LastFailureReason.Should().Be("No route");
            snapshot.GoalAreaMap.Should().Be("map");
            snapshot.HasActivePath.Should().BeFalse();
            snapshot.LastAttemptAgeMs.Should().NotBeNull();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void GroundItemRoute_AdvancesTheSameRouteAndPublishesMatchingOverlayAndMovement()
        {
            var state = new PathfindingService().RuntimeState;
            PathfindingService.GridPoint[] nodes = [new(1, 2), new(2, 2), new(3, 2), new(4, 3), new(5, 3)];
            var key = new PathfindingRuntimeState.GroundItemRouteKey(1965, 2, nodes[^1], 50_000);
            var path = new GroundItemPath(nodes);
            bool[][] walkable = CreateGrid(8, 8, defaultValue: true);
            state.MarkPathBuildAttempt();
            long now = Environment.TickCount64;
            state.SetSuccessfulPathBuildSnapshot(new(8, 8), 100, 5, "WorldItem", path, [], key);

            state.TryGetGroundItemPath(key, nodes[2], walkable, now, out var previous, out var remaining).Should().BeTrue();
            remaining.Should().Equal(nodes.Skip(2));
            Vector2[] projected = [new(100, 100), new(110, 110), new(120, 110)];
            state.TryPublishGroundItemProgress(previous!, remaining!, projected, nodes[2], now).Should().BeTrue();
            state.GetLatestGridPath().Should().BeSameAs(remaining);
            remaining!.GetVisibleStartIndex(nodes[3]).Should().Be(1);
            remaining.GetVisibleStartIndex(new(5, 4)).Should().Be(0);
            var (drawnGrid, drawnScreen) = state.GetPathForOverlay(1000);
            drawnGrid.Should().BeSameAs(remaining);
            drawnScreen.Should().BeSameAs(projected);
            state.GetDebugSnapshot().LastExpandedNodes.Should().Be(0);
            state.TryGetGroundItemPath(key, nodes[2], walkable, now + 1, out _, out var same).Should().BeTrue();
            same.Should().BeSameAs(remaining);

            state.TryGetGroundItemPath(key with { ItemId = 1966 }, nodes[2], walkable, now, out _, out _).Should().BeFalse();
            state.TryGetGroundItemPath(key with { AreaRevision = 3 }, nodes[2], walkable, now, out _, out _).Should().BeFalse();
            state.TryGetGroundItemPath(key with { Goal = new(6, 3) }, nodes[2], walkable, now, out _, out _).Should().BeFalse();
            state.TryGetGroundItemPath(key, nodes[2], walkable, now + 750, out _, out _).Should().BeFalse();
            state.ClearLatestPath();
            state.TryPublishGroundItemProgress(remaining!, remaining!, projected, nodes[2], now).Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void GroundItemRoute_ReplansFromCurrentTileInsteadOfBacktrackingToANearbyPathTile()
        {
            var state = new PathfindingService().RuntimeState;
            PathfindingService.GridPoint[] nodes = [new(7, 2), new(6, 2), new(5, 2), new(4, 2), new(3, 2)];
            var key = new PathfindingRuntimeState.GroundItemRouteKey(1965, 2, nodes[^1], 500);
            var path = new GroundItemPath(nodes);
            bool[][] walkable = CreateGrid(10, 8, defaultValue: true);
            state.MarkPathBuildAttempt();
            state.SetSuccessfulPathBuildSnapshot(new(10, 8), 100, 5, "WorldItem", path, [], key);
            PathfindingService.GridPoint player = new(6, 3);

            state.TryGetGroundItemPath(key, player, walkable, Environment.TickCount64, out _, out _).Should().BeFalse();

            var newPath = _gridSearch.FindPathAStar(walkable, player, key.Goal, key.SearchBudget, out _);
            newPath.Should().NotBeNull();
            newPath![0].Should().Be(player);
            newPath[1].X.Should().BeLessThan(player.X);
            newPath[^1].Should().Be(key.Goal);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ExploredApproach_PrefersShorterViablePathBetweenEquallyCloseTiles()
        {
            bool[][] walkable = CreateGrid(8, 8, defaultValue: false);
            PathfindingService.GridPoint start = new(1, 5);
            PathfindingService.GridPoint target = new(5, 5);
            PathfindingService.GridPoint cheaperApproach = new(5, 4);
            PathfindingService.GridPoint moreExpensiveApproach = new(4, 5);
            for (int x = 1; x <= 5; x++)
                walkable[3][x] = true;
            walkable[start.Y][start.X] = true;
            walkable[4][1] = true;
            walkable[cheaperApproach.Y][cheaperApproach.X] = true;
            walkable[moreExpensiveApproach.Y][moreExpensiveApproach.X] = true;
            walkable[7][7] = true;

            _gridSearch.FindPathAStar(walkable, start, new(7, 7), 100, out _).Should().BeNull();

            var approach = _gridSearch.BuildExploredApproachPath(walkable, start, target, 4);
            approach.Should().NotBeNull();
            approach![^1].Should().Be(cheaperApproach);
        }

        [TestMethod]
        public void ClearLatestPath_StopsUsingPathButPreservesLastAttempt()
        {
            var service = new PathfindingService();

            service.RuntimeState.SetLatestPathState(
                new List<PathfindingService.GridPoint>
            {
                new PathfindingService.GridPoint(0, 0),
                new PathfindingService.GridPoint(1, 1)
            },
                new List<Vector2>
            {
                new Vector2(10, 10),
                new Vector2(20, 20)
            },
                "Metadata/SomeTarget");

            service.ClearLatestPath();

            service.GetLatestGridPath().Count.Should().Be(0);
            service.GetLatestScreenPath().Count.Should().Be(0);
            service.GetDebugSnapshot().LastTargetPath.Should().Be("Metadata/SomeTarget");
            service.GetDebugSnapshot().HasActivePath.Should().BeFalse();
        }

        [TestMethod]
        public void GetPathForOverlay_HidesExpiredLineWithoutClearingStoredPath()
        {
            var service = new PathfindingService();

            service.RuntimeState.SetLatestPathState(
                new List<PathfindingService.GridPoint>
            {
                new PathfindingService.GridPoint(0, 0),
                new PathfindingService.GridPoint(1, 0)
            },
                screenPath: [new Vector2(10, 20), new Vector2(20, 20)],
                targetPath: "Metadata/SomeTarget",
                lastPathBuildAttemptTickMs: Environment.TickCount64 - 5000);

            var (gridPath, screenPath) = service.GetPathForOverlay(1000);

            gridPath.Should().BeEmpty();
            screenPath.Should().BeEmpty();
            service.GetLatestGridPath().Should().HaveCount(2);
            service.GetLatestScreenPath().Should().HaveCount(2);
            service.GetDebugSnapshot().LastTargetPath.Should().Be("Metadata/SomeTarget");

            service.RuntimeState.MarkPathBuildAttempt();
            service.RuntimeState.SetSuccessfulPathBuildSnapshot(new PathfindingService.GridPoint(3, 1),
                3, 1, "Metadata/NewTarget", [new PathfindingService.GridPoint(1, 0), new PathfindingService.GridPoint(2, 0)],
                [new Vector2(20, 20), new Vector2(30, 20)]);
            service.GetPathForOverlay(1000).GridPath.Should().Equal(service.GetLatestGridPath());
            service.GetDebugSnapshot().LastTargetPath.Should().Be("Metadata/NewTarget");
        }

        [TestMethod]
        public void GetPathForOverlay_ReturnsRecentPath()
        {
            var service = new PathfindingService();

            service.RuntimeState.SetLatestPathState(
                new List<PathfindingService.GridPoint>
            {
                new PathfindingService.GridPoint(0, 0),
                new PathfindingService.GridPoint(1, 0)
            },
                screenPath: [new Vector2(10, 20), new Vector2(20, 20)],
                targetPath: "Metadata/SomeTarget",
                lastPathBuildAttemptTickMs: Environment.TickCount64);

            var (gridPath, screenPath) = service.GetPathForOverlay(1000);

            gridPath.Should().BeSameAs(service.GetLatestGridPath());
            screenPath.Should().BeSameAs(service.GetLatestScreenPath());
        }

        [TestMethod]
        public void PublishOffscreenMovementDebugEvent_UpdatesLatestSnapshotAndTrail()
        {
            var service = new PathfindingService();

            service.PublishOffscreenMovementDebugEvent(new OffscreenMovementDebugEvent(
                Stage: "Traverse",
                TargetPath: "Metadata/OffscreenTarget",
                BuiltPath: true,
                ResolvedFromPath: true,
                ResolvedClickPoint: true,
                WindowCenter: new Vector2(100, 100),
                TargetScreen: new Vector2(150, 140),
                ClickScreen: new Vector2(120, 118),
                PlayerGrid: new Vector2(10, 20),
                TargetGrid: new Vector2(30, 40),
                MovementSkillDebug: "ShieldCharge"));

            OffscreenMovementDebugSnapshot snapshot = service.GetLatestOffscreenMovementDebug();

            snapshot.HasData.Should().BeTrue();
            snapshot.Stage.Should().Be("Traverse");
            snapshot.TargetPath.Should().Be("Metadata/OffscreenTarget");
            snapshot.MovementSkillDebug.Should().Be("ShieldCharge");
            service.GetLatestOffscreenMovementDebugTrail().Should().ContainSingle();
        }

        [TestMethod]
        public void OffscreenMovementTrail_DedupsRepeatedStageAndTargetPath()
        {
            var service = new PathfindingService();
            var evt = new OffscreenMovementDebugEvent(
                Stage: "Traverse",
                TargetPath: "Metadata/OffscreenTarget",
                BuiltPath: true,
                ResolvedFromPath: true,
                ResolvedClickPoint: true,
                WindowCenter: default,
                TargetScreen: default,
                ClickScreen: default,
                PlayerGrid: default,
                TargetGrid: default,
                MovementSkillDebug: "ShieldCharge");

            service.PublishOffscreenMovementDebugEvent(evt);
            service.PublishOffscreenMovementDebugEvent(evt);

            IReadOnlyList<string> trail = service.GetLatestOffscreenMovementDebugTrail();
            trail.Should().ContainSingle("the offscreen movement trail dedups repeated Stage+TargetPath entries");
            trail[0].Should().Contain("(x2)");
        }

        private static bool[][] CreateGrid(int width, int height, bool defaultValue)
        {
            bool[][] grid = new bool[height][];
            for (int y = 0; y < height; y++)
            {
                grid[y] = new bool[width];
                if (!defaultValue)
                    continue;

                Array.Fill(grid[y], true);
            }

            return grid;
        }

        private static T InvokePrivateGridMethod<T>(string methodName, object?[] arguments)
            => (T)typeof(PathGridSearch)
                .GetMethod(methodName, BindingFlags.Static | BindingFlags.NonPublic)!
                .Invoke(null, arguments)!;
    }
}
