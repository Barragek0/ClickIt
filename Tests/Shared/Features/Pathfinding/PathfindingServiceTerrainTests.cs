namespace ClickIt.Tests.Features.Pathfinding
{
    [TestClass]
    public class PathfindingServiceTerrainTests
    {
        [TestMethod]
        [TestCategory("Regression")]
        public void FirstLootApproachLoadsTerrainWithoutAnExistingRouteAndReusesIt()
        {
            var cache = new PathfindingTerrainCache();
            var data = ExileCoreOpaqueFactory.CreateOpaque<IngameData>();
            int[][] terrain = [[1, 1, 0, 1, 1], [1, 1, 1, 1, 1]];
            int reads = 0;
            int[][] Read(IngameData _) { reads++; return terrain; }

            PathTerrainSnapshotProvider.TryGetApproachTerrain(cache, data, 10, 1_000, Read, out var grid, out bool warmed).Should().BeTrue();
            warmed.Should().BeTrue();
            PathGridSearch.IsDirectApproachBlocked(grid, new(0, 0), new(4, 0)).Should().BeTrue();

            PathTerrainSnapshotProvider.TryGetApproachTerrain(cache, data, 10, 2_000, Read, out var next, out warmed).Should().BeTrue();
            warmed.Should().BeFalse();
            next.Should().BeSameAs(grid);
            reads.Should().Be(1);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void UnavailableLootTerrainIsOnlyRetriedAfterTheReadBackoff()
        {
            var cache = new PathfindingTerrainCache();
            var data = ExileCoreOpaqueFactory.CreateOpaque<IngameData>();
            int reads = 0;
            int[][]? Read(IngameData _) => ++reads == 1 ? null : [[1, 1]];

            PathTerrainSnapshotProvider.TryGetApproachTerrain(cache, data, 10, 1_000, Read, out _, out _).Should().BeFalse();
            PathTerrainSnapshotProvider.TryGetApproachTerrain(cache, data, 10, 1_249, Read, out _, out _).Should().BeFalse();
            reads.Should().Be(1);
            PathTerrainSnapshotProvider.TryGetApproachTerrain(cache, data, 10, 1_250, Read, out _, out bool warmed).Should().BeTrue();
            warmed.Should().BeTrue();
            reads.Should().Be(2);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void AreaChange_ReleasesRetainedTerrainAndPath()
        {
            var service = new PathfindingService();
            var cache = (PathfindingTerrainCache)typeof(PathfindingService)
                .GetField("_terrainCache", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(service)!;
            cache.Walkable = [[true, false]];
            cache.GridWidth = 2;
            cache.GridHeight = 1;
            service.RuntimeState.SetTerrainSnapshot(new PathfindingService.GridPoint(2, 1));
            service.RuntimeState.SetLatestPathState(
                [new PathfindingService.GridPoint(0, 0), new PathfindingService.GridPoint(1, 0)],
                [new Vector2(10, 10), new Vector2(20, 10)], "PreviousArea");
            service.RuntimeState.MarkPathBuildAttempt();

            service.ReleasePreviousArea(EntityEventHub.Instance.AreaRevision + 1);

            cache.Walkable.Should().BeNull();
            cache.GridWidth.Should().Be(0);
            cache.GridHeight.Should().Be(0);
            service.GetLatestGridPath().Should().BeEmpty();
            service.GetLatestScreenPath().Should().BeEmpty();
            service.GetDebugSnapshot().TerrainLoaded.Should().BeFalse();
            service.GetDebugSnapshot().LastTargetPath.Should().BeEmpty();
            service.GetDebugSnapshot().LastAttemptAgeMs.Should().BeNull();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void UnexpectedPathBuildFailure_ReleasesCachedTerrainAndPath()
        {
            var settings = new ClickItSettings();
            settings.DebugMode.Value = true;
            settings.LogMessages.Value = true;
            var errors = new ErrorHandler(settings, static (_, _) => { },
                static (_, _) => throw new InvalidOperationException("Unexpected callback failure"));
            var service = new PathfindingService(errors);
            var cache = (PathfindingTerrainCache)typeof(PathfindingService)
                .GetField("_terrainCache", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(service)!;
            cache.Walkable = [[true, true]];
            cache.GridWidth = 2;
            cache.GridHeight = 1;
            service.RuntimeState.SetTerrainSnapshot(new PathfindingService.GridPoint(2, 1));
            service.RuntimeState.SetLatestPathState(
                [new PathfindingService.GridPoint(0, 0), new PathfindingService.GridPoint(1, 0)],
                [new Vector2(10, 10), new Vector2(20, 10)], "PreviousPath");

            Action build = () => service.TryBuildPathToTarget(null, null, 500);
            build.Should().Throw<InvalidOperationException>().WithMessage("Unexpected callback failure");

            cache.Walkable.Should().BeNull();
            service.GetLatestGridPath().Should().BeEmpty();
            service.GetLatestScreenPath().Should().BeEmpty();
            service.GetDebugSnapshot().TerrainLoaded.Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void TerrainRefresh_DetectsChangesWithinSameOwnerAndDimensions()
        {
            typeof(IngameData).GetProperty(nameof(IngameData.RawPathfindingData))!.PropertyType.Should().Be(typeof(int[][]));
            PathfindingTerrainCache cache = new();
            IngameData owner = ExileCoreOpaqueFactory.CreateOpaque<IngameData>();
            int[][] raw = [[1, 0], [1, 1]];
            PathTerrainSnapshotProvider.TryRefreshTerrainData(cache, owner, raw, 10, 1_000,
                out bool[][] original, out _, out _).Should().BeTrue();

            raw[0][1] = 1;
            PathTerrainSnapshotProvider.TryRefreshTerrainData(cache, owner, raw, 10, 1_001,
                out bool[][] updated, out _, out bool fromCache).Should().BeTrue();

            fromCache.Should().BeFalse();
            updated.Should().BeSameAs(original);
            updated[0].Should().Equal(true, true);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void TerrainRefresh_ForcedRefreshFindsChangesOutsideNextValidationSlice()
        {
            PathfindingTerrainCache cache = new();
            IngameData owner = ExileCoreOpaqueFactory.CreateOpaque<IngameData>();
            int[][] raw = Enumerable.Range(0, 100).Select(_ => new[] { 1 }).ToArray();
            PathTerrainSnapshotProvider.TryRefreshTerrainData(cache, owner, raw, 10, 1_000,
                out bool[][] original, out _, out _).Should().BeTrue();
            raw[90][0] = 0;
            PathTerrainSnapshotProvider.TryRefreshTerrainData(cache, owner, raw, 10, 1_001,
                out _, out _, out bool fromCache).Should().BeTrue();
            fromCache.Should().BeTrue();

            PathTerrainSnapshotProvider.TryRefreshTerrainData(cache, owner, raw, 10, 1_002,
                out bool[][] updated, out _, out fromCache, forceRefresh: true).Should().BeTrue();
            fromCache.Should().BeFalse();
            updated.Should().BeSameAs(original);
            updated[90][0].Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void TerrainRefresh_DetectsChangesNearPlayerBeforeTheScheduledSlice()
        {
            PathfindingTerrainCache cache = new();
            IngameData owner = ExileCoreOpaqueFactory.CreateOpaque<IngameData>();
            int[][] raw = Enumerable.Range(0, 100).Select(_ => new[] { 1 }).ToArray();
            PathTerrainSnapshotProvider.TryRefreshTerrainData(cache, owner, raw, 10, 1_000,
                out _, out _, out _).Should().BeTrue();
            raw[90][0] = 0;

            PathTerrainSnapshotProvider.TryRefreshTerrainData(cache, owner, raw, 10, 1_001,
                out bool[][] updated, out _, out bool fromCache, start: new PathfindingService.GridPoint(0, 90)).Should().BeTrue();

            fromCache.Should().BeFalse();
            updated[90][0].Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void TerrainRefresh_RaggedIntRowsDoNotPartiallyOverwriteTheExistingGrid()
        {
            PathfindingTerrainCache cache = new();
            IngameData owner = ExileCoreOpaqueFactory.CreateOpaque<IngameData>();
            PathTerrainSnapshotProvider.TryRefreshTerrainData(cache, owner, new int[][] { [1, 0], [1, 1] }, 10, 1_000,
                out bool[][] original, out _, out _).Should().BeTrue();
            PathTerrainSnapshotProvider.TryRefreshTerrainData(cache, owner, new int[][] { [0, 1], [1] }, 10, 1_001,
                out _, out _, out _, forceRefresh: true).Should().BeFalse();
            original[0].Should().Equal(true, false);
            original[1].Should().Equal(true, true);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void TerrainRefresh_SameShapeKeepsTheLastGoodGridUntilTheNewOwnerIsConfirmed()
        {
            PathfindingTerrainCache cache = new();
            IngameData first = ExileCoreOpaqueFactory.CreateOpaque<IngameData>();
            IngameData next = ExileCoreOpaqueFactory.CreateOpaque<IngameData>();
            int[][] firstTerrain = [[1, 0]];
            int[][] nextTerrain = [[0, 1]];

            PathTerrainSnapshotProvider.TryRefreshTerrainData(cache, first, firstTerrain, 10, 1_000,
                out bool[][] original, out _, out bool fromCache).Should().BeTrue();
            fromCache.Should().BeFalse();
            WeakReference<IngameData> owner = cache.DataOwner!;

            PathTerrainSnapshotProvider.TryRefreshTerrainData(cache, next, nextTerrain, 20, 2_000,
                out bool[][] pending, out _, out fromCache).Should().BeFalse();
            fromCache.Should().BeFalse();
            pending.Should().BeEmpty();
            cache.UsingUnconfirmedOwner.Should().BeTrue();
            cache.Walkable.Should().BeSameAs(original);
            original[0].Should().Equal(true, false);

            PathTerrainSnapshotProvider.TryRefreshTerrainData(cache, next, nextTerrain, 20, 2_100,
                out pending, out _, out fromCache, forceRefresh: true).Should().BeFalse();
            fromCache.Should().BeFalse("unconfirmed terrain must not be used for a route");
            pending.Should().BeEmpty();
            original[0].Should().Equal(true, false);

            PathTerrainSnapshotProvider.TryRefreshTerrainData(cache, next, nextTerrain, 20, 2_150,
                out bool[][] refreshed, out var dims, out fromCache).Should().BeTrue();
            fromCache.Should().BeFalse();
            cache.UsingUnconfirmedOwner.Should().BeFalse();
            dims.Should().Be(new PathfindingService.GridPoint(2, 1));
            refreshed.Should().BeSameAs(original);
            refreshed[0].Should().Equal(false, true);
            cache.DataOwner.Should().BeSameAs(owner);
            owner.TryGetTarget(out IngameData? tracked).Should().BeTrue();
            tracked.Should().BeSameAs(next);
            cache.DataOwnerAddress.Should().Be(20);
            GC.KeepAlive(next);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void TerrainRefresh_DifferentShapeReleasesThePreviousGridOnSuccessfulReplacement()
        {
            PathfindingTerrainCache cache = new();
            IngameData first = ExileCoreOpaqueFactory.CreateOpaque<IngameData>();
            IngameData next = ExileCoreOpaqueFactory.CreateOpaque<IngameData>();
            int[][] firstTerrain = [[1, 0]];
            object[] invalidTerrain = [new[] { 0, 0, 0 }, new[] { 0, 0 }];
            int[][] nextTerrain = [[0, 1, 1]];

            PathTerrainSnapshotProvider.TryRefreshTerrainData(cache, first, firstTerrain, 10, 1_000,
                out bool[][] original, out _, out _).Should().BeTrue();
            PathTerrainSnapshotProvider.TryRefreshTerrainData(cache, next, invalidTerrain, 20, 2_000,
                out _, out _, out _).Should().BeFalse();
            cache.Walkable.Should().BeSameAs(original);
            cache.DataOwnerAddress.Should().Be(10);

            PathTerrainSnapshotProvider.TryRefreshTerrainData(cache, next, nextTerrain, 20, 2_001,
                out bool[][] replacement, out var dims, out bool fromCache).Should().BeTrue();
            fromCache.Should().BeFalse();
            dims.Should().Be(new PathfindingService.GridPoint(3, 1));
            cache.Walkable.Should().BeSameAs(replacement).And.NotBeSameAs(original);
            replacement[0].Should().Equal(false, true, true);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void TerrainRefresh_ResumesCachedTerrainWhenOwnerReverts()
        {
            PathfindingTerrainCache cache = new();
            IngameData first = ExileCoreOpaqueFactory.CreateOpaque<IngameData>();
            IngameData next = ExileCoreOpaqueFactory.CreateOpaque<IngameData>();
            int[][] terrain = [[1, 0]];

            PathTerrainSnapshotProvider.TryRefreshTerrainData(cache, first, terrain, 10, 1_000,
                out bool[][] original, out _, out _).Should().BeTrue();
            PathTerrainSnapshotProvider.TryRefreshTerrainData(cache, next, new int[][] { [0, 1] }, 20, 2_000,
                out _, out _, out _).Should().BeFalse();
            PathTerrainSnapshotProvider.TryRefreshTerrainData(cache, first, terrain, 10, 2_001,
                out bool[][] restored, out _, out bool fromCache).Should().BeTrue();

            cache.UsingUnconfirmedOwner.Should().BeFalse();
            fromCache.Should().BeTrue();
            restored.Should().BeSameAs(original);
            restored[0].Should().Equal(true, false);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void TerrainOwnerChange_RequiresContinuousConfirmationAfterAnAddressFlap()
        {
            TerrainOwnerChangeConfirmation confirmation = default;

            confirmation.ShouldWait(currentAddress: 10, observedAddress: 20, now: 1_000).Should().BeTrue();
            confirmation.ShouldWait(currentAddress: 10, observedAddress: 10, now: 1_010).Should().BeFalse();
            confirmation.ShouldWait(currentAddress: 10, observedAddress: 20, now: 1_300).Should().BeTrue();
            confirmation.ShouldWait(currentAddress: 10, observedAddress: 20, now: 1_449).Should().BeTrue();
            confirmation.ShouldWait(currentAddress: 10, observedAddress: 20, now: 1_450).Should().BeFalse();
        }

        [TestMethod]
        public void TryConvertPathfindingData_ConvertsArrayRows_AndRejectsRaggedRows()
        {
            object good = new object[]
            {
                new object[] { 1, 0, 2 },
                new object[] { 3, 4, 5 }
            };

            object bad = new object[]
            {
                new object[] { 1, 2, 3 },
                new object[] { 4, 5 }
            };

            bool okGood = PathTerrainSnapshotProvider.TryConvertPathfindingData(good, out int[][]? goodGrid);
            bool okBad = PathTerrainSnapshotProvider.TryConvertPathfindingData(bad, out _);

            okGood.Should().BeTrue();
            okBad.Should().BeFalse();
            goodGrid.Should().BeEquivalentTo(new[]
            {
                new[] { 1, 0, 2 },
                new[] { 3, 4, 5 }
            });
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void TryConvertPathfindingData_SkipsInvalidRowsBeforeCheckingShape()
        {
            object[] source = [null!, new object[] { 1, 2 }, new object[] { "bad" }, Array.Empty<int>(), new object[] { 3, 4 }];
            PathTerrainSnapshotProvider.TryConvertPathfindingData(source, out int[][]? grid).Should().BeTrue();
            grid.Should().HaveCount(2);
            grid![0].Should().Equal(1, 2);
            grid[1].Should().Equal(3, 4);

            object[] allInvalid = [null!, Array.Empty<int>(), new object[] { "bad" }];
            PathTerrainSnapshotProvider.TryConvertPathfindingData(allInvalid, out _).Should().BeFalse();
            int[][] direct = [[1, 2], [3]];
            PathTerrainSnapshotProvider.TryConvertPathfindingData(direct, out int[][]? directResult).Should().BeTrue();
            directResult.Should().BeSameAs(direct);
        }

        [TestMethod]
        public void TryConvertRow_ParsesNumericArrays_AndRejectsInvalidValues()
        {
            bool intRowOk = PathTerrainSnapshotProvider.TryConvertRow(new[] { 1, 2, 3 }, out int[]? intRow);
            bool objRowOk = PathTerrainSnapshotProvider.TryConvertRow(new object[] { 4, 5, 6 }, out int[]? objRow);
            bool badRowOk = PathTerrainSnapshotProvider.TryConvertRow(new object[] { 1, "x" }, out _);
            bool nullValueOk = PathTerrainSnapshotProvider.TryConvertRow(new object?[] { 1, (object?)null }, out _);

            intRowOk.Should().BeTrue();
            objRowOk.Should().BeTrue();
            badRowOk.Should().BeFalse();
            nullValueOk.Should().BeFalse();
            intRow.Should().Equal(1, 2, 3);
            objRow.Should().Equal(4, 5, 6);
        }

        [TestMethod]
        public void TryGetRawGridDims_ReadsShapeWithoutConverting()
        {
            bool intOk = PathTerrainSnapshotProvider.TryGetRawGridDims(
                new[] { new[] { 1, 0, 1 }, new[] { 0, 1, 0 } }, out int intWidth, out int intHeight);
            intOk.Should().BeTrue();
            intWidth.Should().Be(3);
            intHeight.Should().Be(2);

            bool objOk = PathTerrainSnapshotProvider.TryGetRawGridDims(
                new object[] { new object[] { 1, 0 }, new object[] { 0, 1 } }, out int objWidth, out int objHeight);
            objOk.Should().BeTrue();
            objWidth.Should().Be(2);
            objHeight.Should().Be(2);

            PathTerrainSnapshotProvider.TryGetRawGridDims(null, out _, out _).Should().BeFalse();
            PathTerrainSnapshotProvider.TryGetRawGridDims(new object[0], out _, out _).Should().BeFalse();
            PathTerrainSnapshotProvider.TryGetRawGridDims(new object[] { new object[0] }, out _, out _).Should().BeFalse();
        }

        [TestMethod]
        public void ShouldUseTerrainCache_ReturnsTrue_WhenDimsAndAreaHashMatch()
        {
            PathfindingTerrainCache cache = new()
            {
                AreaDims = new Vector2i { X = 1242, Y = 1242 },
                AreaHash = 42,
                Walkable = new bool[1][]
            };

            bool result = PathTerrainSnapshotProvider.ShouldUseTerrainCache(
                cache, new Vector2i { X = 1242, Y = 1242 }, 42, cacheableArea: true, hasAreaHash: true);

            result.Should().BeTrue();
        }

        [TestMethod]
        public void ShouldUseTerrainCache_ReturnsFalse_WhenDimsMatchButAreaHashDiffers()
        {
            // Two different maps can share the same grid dimensions; a stale cache must not be reused just because the dimensions match.
            PathfindingTerrainCache cache = new()
            {
                AreaDims = new Vector2i { X = 1242, Y = 1242 },
                AreaHash = 42,
                Walkable = new bool[1][]
            };

            bool result = PathTerrainSnapshotProvider.ShouldUseTerrainCache(
                cache, new Vector2i { X = 1242, Y = 1242 }, 43, cacheableArea: true, hasAreaHash: true);

            result.Should().BeFalse();
        }

        [TestMethod]
        public void ShouldUseTerrainCache_ReturnsFalse_WhenAreaHashIsUnavailable()
        {
            PathfindingTerrainCache cache = new()
            {
                AreaDims = new Vector2i { X = 1242, Y = 1242 },
                AreaHash = 42,
                Walkable = new bool[1][]
            };

            bool result = PathTerrainSnapshotProvider.ShouldUseTerrainCache(
                cache, new Vector2i { X = 1242, Y = 1242 }, 42, cacheableArea: true, hasAreaHash: false);

            result.Should().BeFalse();
        }

        [TestMethod]
        public void ShouldUseTerrainCache_ReturnsFalse_WhenDimsDiffer()
        {
            PathfindingTerrainCache cache = new()
            {
                AreaDims = new Vector2i { X = 1242, Y = 1242 },
                AreaHash = 42,
                Walkable = new bool[1][]
            };

            bool result = PathTerrainSnapshotProvider.ShouldUseTerrainCache(
                cache, new Vector2i { X = 900, Y = 900 }, 42, cacheableArea: true, hasAreaHash: true);

            result.Should().BeFalse();
        }

        [TestMethod]
        public void ShouldUseTerrainCache_ReturnsFalse_WhenNoCachedGridOrAreaNotCacheable()
        {
            PathfindingTerrainCache empty = new();

            bool noGrid = PathTerrainSnapshotProvider.ShouldUseTerrainCache(
                empty, new Vector2i { X = 1242, Y = 1242 }, 42, cacheableArea: true, hasAreaHash: true);
            bool noArea = PathTerrainSnapshotProvider.ShouldUseTerrainCache(
                empty, new Vector2i { X = 0, Y = 0 }, 42, cacheableArea: false, hasAreaHash: true);

            noGrid.Should().BeFalse();
            noArea.Should().BeFalse();
        }

    }
}
