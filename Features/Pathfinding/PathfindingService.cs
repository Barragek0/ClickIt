namespace ClickIt.Features.Pathfinding
{
    public sealed class PathfindingService(
        ErrorHandler? errorHandler = null,
        Action<double>? recordProcessingMs = null,
        Action<long>? recordAllocationBytes = null,
        BreakdownRecorder? recordBreakdown = null)
    {
        public const string AStarNoRouteFailureReason = "A* did not find a route.";
        internal const string InterruptedRouteFailureReason = "The active route was cleared during projection.";
        internal const string GroundItemEntityPath = "Metadata/MiscellaneousObjects/WorldItem";
        public const string UnconfirmedTerrainFailureReason = "Terrain replacement is not yet confirmed.";

        private readonly ErrorHandler? _errorHandler = errorHandler;
        private readonly Action<double>? _recordProcessingMs = recordProcessingMs;
        private readonly Action<long>? _recordAllocationBytes = recordAllocationBytes;
        private readonly BreakdownRecorder? _recordBreakdown = recordBreakdown;
        private readonly OffscreenMovementDiagnosticsChannel _offscreenMovementDiagnostics = new();
        private readonly PathfindingTerrainCache _terrainCache = new();
        private readonly PathGridSearch _gridSearch = new();
        private readonly Lock _gridSearchLock = new();
        private long _lastNoRouteTerrainRefreshMs;
        private long _lastGoalDiagnosticMs;
        private GridPoint _diagnosticStart;
        private GridPoint _diagnosticRequestedGoal;
        private GridPoint _diagnosticResolvedGoal;
        private int _diagnosticBudget;
        private string _diagnosticSummary = string.Empty;
        private string _diagnosticMap = string.Empty;
        private int _areaRevision = EntityEventHub.Instance.AreaRevision;
        private readonly DedupEventBuffer _debugEvents = new();

        internal PathfindingRuntimeState RuntimeState { get; } = new();

        public readonly record struct GridPoint(int X, int Y);

        public PathfindingDebugSnapshot GetDebugSnapshot()
            => RuntimeState.GetDebugSnapshot();

        internal void AddDebugStage(string message) => _debugEvents.Add(message);

        internal IReadOnlyList<string> GetDebugEvents() => _debugEvents.Events;

        public IReadOnlyList<Vector2> GetLatestScreenPath()
            => RuntimeState.GetLatestScreenPath();

        public IReadOnlyList<GridPoint> GetLatestGridPath()
            => RuntimeState.GetLatestGridPath();

        public OffscreenMovementDebugSnapshot GetLatestOffscreenMovementDebug()
            => RuntimeState.GetLatestOffscreenMovementDebug();

        public void SetLatestOffscreenMovementDebug(OffscreenMovementDebugSnapshot snapshot)
            => RuntimeState.SetLatestOffscreenMovementDebug(snapshot);

        public void ClearLatestPath()
            => RuntimeState.ClearLatestPath();

        internal void ReleasePreviousArea(int areaRevision)
        {
            if (areaRevision == Volatile.Read(ref _areaRevision))
                return;
            lock (_gridSearchLock)
            {
                if (areaRevision == _areaRevision)
                    return;
                ReleaseTerrainAndPathUnderLock();
                Volatile.Write(ref _areaRevision, areaRevision);
            }
        }

        private void ReleaseTerrainAndPathUnderLock()
        {
            _terrainCache.Walkable = null;
            _terrainCache.DataOwner = null;
            _terrainCache.DataOwnerAddress = 0;
            _terrainCache.GridWidth = 0;
            _terrainCache.GridHeight = 0;
            _terrainCache.NextValidationRow = 0;
            _terrainCache.NextApproachTerrainReadAt = 0;
            _terrainCache.UsingUnconfirmedOwner = false;
            _terrainCache.OwnerChange = default;
            _gridSearch.ReleaseStorage();
            _lastNoRouteTerrainRefreshMs = 0;
            _lastGoalDiagnosticMs = 0;
            _diagnosticSummary = string.Empty;
            _diagnosticMap = string.Empty;
            RuntimeState.ClearTerrain();
        }

        internal (IReadOnlyList<GridPoint> GridPath, IReadOnlyList<Vector2> ScreenPath) GetPathForOverlay(int lineTimeoutMs)
            => RuntimeState.GetPathForOverlay(lineTimeoutMs);

        private void MarkPathBuildAttempt()
            => RuntimeState.MarkPathBuildAttempt();

        private void SetFailedPathBuildSnapshot(int expandedNodes, long computeMs, string targetPath, string failureReason, string searchSummary, string goalAreaMap)
            => RuntimeState.SetFailedPathBuildSnapshot(expandedNodes, computeMs, targetPath, failureReason, searchSummary, goalAreaMap);

        private void SetGoalResolutionDebugSnapshot(
            GridPoint start,
            GridPoint requestedGoal,
            GridPoint resolvedGoal,
            bool usedFallback,
            string note)
            => RuntimeState.SetGoalResolutionDebugSnapshot(start, requestedGoal, resolvedGoal, usedFallback, note);

        private bool Fail(string reason)
        {
            RuntimeState.Fail(reason);

            _errorHandler?.LogMessage(localDebug: true, message: $"PathfindingService: {reason}", frame: 10);
            return false;
        }

        public IReadOnlyList<string> GetLatestOffscreenMovementDebugTrail()
            => _offscreenMovementDiagnostics.GetTrail();

        public void PublishOffscreenMovementDebugEvent(OffscreenMovementDebugEvent debugEvent)
        {
            _offscreenMovementDiagnostics.PublishEvent(debugEvent);
            SetLatestOffscreenMovementDebug(_offscreenMovementDiagnostics.GetLatest());
        }

        public bool TryBuildPathToTarget(GameController? gameController, Entity? target, int maxExpandedNodes)
            => TryBuildPath(gameController, target, null, string.Empty, maxExpandedNodes);

        internal bool IsDirectApproachBlocked(GameController controller, Entity target)
        {
            if (!_gridSearchLock.TryEnter())
                return false;
            try
            {
                if (_areaRevision != EntityEventHub.Instance.AreaRevision
                    || (controller.IngameState?.Data ?? controller.Game?.IngameState?.Data) is not { } data
                    || !PathGridSearch.TryGetGridPos(controller.Player, out GridPoint start)
                    || !PathGridSearch.TryGetGridPos(target, out GridPoint goal)
                    || !PathTerrainSnapshotProvider.TryGetApproachTerrain(_terrainCache, data, data.Address, Environment.TickCount64,
                        static owner => owner.RawPathfindingData, out bool[][] walkable, out bool warmed))
                    return false;

                if (warmed)
                {
                    RuntimeState.SetTerrainSnapshot(new GridPoint(_terrainCache.GridWidth, _terrainCache.GridHeight));
                    AddDebugStage("Pathfind: loaded terrain for loot approach");
                }
                return PathGridSearch.IsDirectApproachBlocked(walkable, start, goal)
                    && (target.Type != EntityType.Chest || !PathGridSearch.HasClearChestApproach(walkable, start, goal,
                        HostGame.IsPoE2 && target.Path?.Contains("Chests/Abyss/", StringComparison.OrdinalIgnoreCase) == true))
                    && !_gridSearch.HasMinorApproachDetour(walkable, start, goal);
            }
            catch { return false; }
            finally { _gridSearchLock.Exit(); }
        }

        internal bool TryBuildPathToPosition(GameController? gameController, GridPoint goal, string targetPath, int maxExpandedNodes,
            long groundItemId = 0)
            => TryBuildPath(gameController, null, goal, targetPath, maxExpandedNodes, groundItemId);

        private bool TryBuildPath(GameController? gameController, Entity? target, GridPoint? position, string targetPath,
            int maxExpandedNodes, long groundItemId = 0)
        {
            long start = Stopwatch.GetTimestamp();
            long allocStart = GC.GetAllocatedBytesForCurrentThread();
            try
            {
                lock (_gridSearchLock)
                {
                    try
                    {
                        return TryBuildPathToTargetCore(gameController, target, position, targetPath, maxExpandedNodes, groundItemId);
                    }
                    catch (Exception ex)
                    {
                        // A failed build may have interrupted a terrain update; do not retain that state.
                        ReleaseTerrainAndPathUnderLock();
                        RuntimeState.Fail($"Path build failed: {ex.Message}");
                        throw;
                    }
                }
            }
            finally
            {
                _recordProcessingMs?.Invoke((Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency);
                _recordAllocationBytes?.Invoke(GC.GetAllocatedBytesForCurrentThread() - allocStart);
            }
        }

        private bool TryBuildPathToTargetCore(GameController? gameController, Entity? target, GridPoint? position, string targetPath,
            int maxExpandedNodes, long groundItemId, bool forceTerrainRefresh = false)
        {
            MarkPathBuildAttempt();

            if (gameController == null || (target == null && !position.HasValue))
            {
                AddDebugStage("Pathfind: aborted - GameController/target unavailable");
                return Fail("GameController/target unavailable.");
            }

            if (!PathGridSearch.TryGetGridPos(gameController.Player, out GridPoint start))
                return Fail("Unable to resolve player grid position.");
            GridPoint goal = position.GetValueOrDefault();
            if (!position.HasValue && !PathGridSearch.TryGetGridPos(target, out goal))
                return Fail("Unable to resolve target grid position.");

            if (target != null)
                targetPath = target.Path ?? string.Empty;

            bool isGroundItem = targetPath == GroundItemEntityPath;
            if (isGroundItem && target != null)
                groundItemId = ReadGroundItemId(target);
            PathfindingRuntimeState.GroundItemRouteKey? routeKey = isGroundItem && groundItemId > 0
                && !AreaClassification.IsAzuriteMine(gameController)
                ? new(groundItemId, EntityEventHub.Instance.AreaRevision, goal, maxExpandedNodes)
                : null;

            long terrainStart = Stopwatch.GetTimestamp();
            long terrainAllocStart = GC.GetAllocatedBytesForCurrentThread();
            if (!PathTerrainSnapshotProvider.TryRefreshTerrainData(gameController, _terrainCache, out bool[][] walkable, out GridPoint dims, out bool terrainFromCache, forceTerrainRefresh, start, goal))
            {
                string reason = _terrainCache.UsingUnconfirmedOwner ? UnconfirmedTerrainFailureReason : "Terrain/pathfinding data unavailable.";
                AddDebugStage($"Pathfind: aborted - {reason}");
                return Fail(reason);
            }

            AddDebugStage(terrainFromCache
                ? $"Pathfind: terrain cache hit grid={dims.X}x{dims.Y}"
                : $"Pathfind: terrain REBUILT grid={dims.X}x{dims.Y} churn={_terrainCache.ChurnRebuildCount}");

            RuntimeState.SetTerrainSnapshot(dims);
            double terrainMs = (Stopwatch.GetTimestamp() - terrainStart) * 1000.0 / Stopwatch.Frequency;
            long terrainBytes = GC.GetAllocatedBytesForCurrentThread() - terrainAllocStart;

            if (terrainFromCache && routeKey is { } key
                && RuntimeState.TryGetGroundItemPath(key, start, walkable, Environment.TickCount64, out var previous, out var remaining))
            {
                long projectionStart = Stopwatch.GetTimestamp();
                long projectionAllocationStart = GC.GetAllocatedBytesForCurrentThread();
                var remainingScreen = ScreenPathProjector.BuildScreenPathApproximation(gameController, remaining, start, goal, target);
                if (!RuntimeState.TryPublishGroundItemProgress(previous, remaining, remainingScreen, start, Environment.TickCount64))
                    return Fail(InterruptedRouteFailureReason);
                RecordBreakdown(terrainBytes, terrainMs, 0, 0, 0, 0,
                    GC.GetAllocatedBytesForCurrentThread() - projectionAllocationStart,
                    Stopwatch.GetElapsedTime(projectionStart).TotalMilliseconds);
                AddDebugStage("Pathfind: reused ground item route");
                return true;
            }

            long goalStart = Stopwatch.GetTimestamp();
            long goalAllocStart = GC.GetAllocatedBytesForCurrentThread();

            if (!PathGridSearch.TryResolveBestEffortGoal(
                    walkable,
                    start,
                    goal,
                    out GridPoint walkableGoal,
                    out bool usedGoalFallback,
                    out string goalResolutionFailureReason))
            {
                AddDebugStage($"Pathfind: goal resolution FAILED start=({start.X},{start.Y}) goal=({goal.X},{goal.Y}) - {goalResolutionFailureReason}");
                SetGoalResolutionDebugSnapshot(
                    start,
                    goal,
                    resolvedGoal: default,
                    usedFallback: false,
                    note: goalResolutionFailureReason);
                return Fail(goalResolutionFailureReason);
            }

            string goalResolutionNote = usedGoalFallback
                ? "Using best-effort intermediate goal toward target."
                : "Using direct walkable goal near target.";
            SetGoalResolutionDebugSnapshot(start, goal, walkableGoal, usedGoalFallback, goalResolutionNote);

            AddDebugStage($"Pathfind: goal start=({start.X},{start.Y}) goal=({goal.X},{goal.Y}) res=({walkableGoal.X},{walkableGoal.Y}) {(usedGoalFallback ? "fallback" : "direct")}");
            double goalMs = (Stopwatch.GetTimestamp() - goalStart) * 1000.0 / Stopwatch.Frequency;
            long goalBytes = GC.GetAllocatedBytesForCurrentThread() - goalAllocStart;

            long astarStart = Stopwatch.GetTimestamp();
            long astarAllocStart = GC.GetAllocatedBytesForCurrentThread();
            Stopwatch sw = Stopwatch.StartNew();
            List<GridPoint>? gridPath;
            int expandedNodes;
            gridPath = _gridSearch.FindPathAStar(walkable, start, walkableGoal, SystemMath.Max(100, maxExpandedNodes), out expandedNodes);
            sw.Stop();
            double astarMs = (Stopwatch.GetTimestamp() - astarStart) * 1000.0 / Stopwatch.Frequency;
            long astarBytes = GC.GetAllocatedBytesForCurrentThread() - astarAllocStart;

            if (gridPath == null || gridPath.Count == 0)
            {
                long now = Environment.TickCount64;
                if (terrainFromCache && !forceTerrainRefresh
                    && (_lastNoRouteTerrainRefreshMs == 0 || now - _lastNoRouteTerrainRefreshMs >= 1000))
                {
                    _lastNoRouteTerrainRefreshMs = now;
                    AddDebugStage("Pathfind: refreshing cached terrain after no route");
                    return TryBuildPathToTargetCore(gameController, target, position, targetPath, maxExpandedNodes, groundItemId, forceTerrainRefresh: true);
                }
                if (expandedNodes > 0 && !_terrainCache.UsingUnconfirmedOwner && !usedGoalFallback)
                {
                    gridPath = _gridSearch.BuildExploredApproachPath(walkable, start, goal, radius: 18);
                    if (gridPath is { Count: > 1 })
                    {
                        walkableGoal = gridPath[^1];
                        usedGoalFallback = true;
                        SetGoalResolutionDebugSnapshot(start, goal, walkableGoal, true, "Using an explored approach tile near the target after the direct goal failed.");
                        AddDebugStage($"Pathfind: explored approach start=({start.X},{start.Y}) target=({goal.X},{goal.Y}) res=({walkableGoal.X},{walkableGoal.Y}) nodes={expandedNodes}");
                    }
                }
                if (gridPath == null || gridPath.Count <= 1)
                {
                    int budget = SystemMath.Max(100, maxExpandedNodes);
                    if (!terrainFromCache || _lastGoalDiagnosticMs == 0 || now - _lastGoalDiagnosticMs >= 1000
                        || _diagnosticStart != start || _diagnosticRequestedGoal != goal || _diagnosticResolvedGoal != walkableGoal || _diagnosticBudget != budget)
                    {
                        (_diagnosticSummary, _diagnosticMap) = _gridSearch.DescribeFailedSearch(walkable, goal, walkableGoal, expandedNodes, budget, terrainFromCache);
                        _diagnosticStart = start;
                        _diagnosticRequestedGoal = goal;
                        _diagnosticResolvedGoal = walkableGoal;
                        _diagnosticBudget = budget;
                        _lastGoalDiagnosticMs = now;
                    }
                    RecordBreakdown(terrainBytes, terrainMs, goalBytes, goalMs, astarBytes, astarMs, 0, 0);
                    AddDebugStage($"Pathfind: A* NO ROUTE start=({start.X},{start.Y}) goal=({walkableGoal.X},{walkableGoal.Y}) nodes={expandedNodes} ms={sw.ElapsedMilliseconds}");
                    SetFailedPathBuildSnapshot(expandedNodes, sw.ElapsedMilliseconds, targetPath,
                        _terrainCache.UsingUnconfirmedOwner ? UnconfirmedTerrainFailureReason : AStarNoRouteFailureReason, _diagnosticSummary, _diagnosticMap);
                    return false;
                }
            }

            AddDebugStage($"Pathfind: route OK start=({start.X},{start.Y}) goal=({walkableGoal.X},{walkableGoal.Y}) nodes={expandedNodes} len={gridPath.Count} ms={sw.ElapsedMilliseconds}");

            long projStart = Stopwatch.GetTimestamp();
            long projAllocStart = GC.GetAllocatedBytesForCurrentThread();
            IReadOnlyList<GridPoint> publishedPath = routeKey.HasValue ? new GroundItemPath(gridPath.ToArray()) : gridPath;
            List<Vector2> screenPath = ScreenPathProjector.BuildScreenPathApproximation(gameController, publishedPath, start, goal, target);

            RuntimeState.SetSuccessfulPathBuildSnapshot(dims, expandedNodes, sw.ElapsedMilliseconds, targetPath,
                publishedPath, screenPath, routeKey);
            double projMs = (Stopwatch.GetTimestamp() - projStart) * 1000.0 / Stopwatch.Frequency;
            long projBytes = GC.GetAllocatedBytesForCurrentThread() - projAllocStart;

            RecordBreakdown(terrainBytes, terrainMs, goalBytes, goalMs, astarBytes, astarMs, projBytes, projMs);
            return true;
        }

        private static long ReadGroundItemId(Entity target)
        {
            try { return target.Id; }
            catch { return 0; }
        }

        private void RecordBreakdown(
            long terrainBytes, double terrainMs,
            long goalBytes, double goalMs,
            long astarBytes, double astarMs,
            long projBytes, double projMs)
        {
            if (_recordBreakdown == null)
                return;
            Span<long> bytes = stackalloc long[4];
            Span<double> ms = stackalloc double[4];
            bytes[0] = terrainBytes; ms[0] = terrainMs;
            bytes[1] = goalBytes; ms[1] = goalMs;
            bytes[2] = astarBytes; ms[2] = astarMs;
            bytes[3] = projBytes; ms[3] = projMs;
            _recordBreakdown.Invoke(bytes, ms);
        }
    }
}
