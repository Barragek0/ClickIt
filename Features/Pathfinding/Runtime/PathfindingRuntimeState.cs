namespace ClickIt.Features.Pathfinding.Runtime
{
    internal sealed class PathfindingRuntimeState
    {
        private static readonly IReadOnlyList<PathfindingService.GridPoint> EmptyGridPath = [];
        private static readonly IReadOnlyList<Vector2> EmptyScreenPath = [];

        private readonly Lock _stateLock = new();
        private bool _terrainLoaded;
        private PathfindingService.GridPoint _areaDimensions;
        private string _lastFailureReason = string.Empty;
        private int _lastExpandedNodes;
        private int _lastPathLength;
        private long _lastComputeMs;
        private long _lastPathBuildAttemptTickMs;
        private IReadOnlyList<PathfindingService.GridPoint> _lastGridPath = EmptyGridPath;
        private IReadOnlyList<Vector2> _lastScreenPath = EmptyScreenPath;
        private string _lastTargetPath = string.Empty;
        private PathfindingService.GridPoint _lastStart;
        private PathfindingService.GridPoint _lastRequestedGoal;
        private PathfindingService.GridPoint _lastResolvedGoal;
        private bool _lastGoalResolutionUsedFallback;
        private string _lastGoalResolutionNote = string.Empty;
        private string _searchSummary = string.Empty;
        private string _goalAreaMap = string.Empty;
        private OffscreenMovementDebugSnapshot _lastOffscreenMovementDebug = OffscreenMovementDebugSnapshot.Empty;

        private const long GroundItemStallTimeoutMs = 750;
        private (GroundItemRouteKey Key, int BestRemaining, long ProgressAt)? _groundItemRoute;
        internal readonly record struct GroundItemRouteKey(long ItemId, int AreaRevision, PathfindingService.GridPoint Goal, int SearchBudget);

        internal bool TryGetGroundItemPath(GroundItemRouteKey key, PathfindingService.GridPoint player, bool[][] walkable, long now,
            [NotNullWhen(true)] out GroundItemPath? previous, [NotNullWhen(true)] out GroundItemPath? remaining)
        {
            int bestRemaining;
            long progressAt;
            lock (_stateLock)
            {
                previous = null;
                remaining = null;
                if (_groundItemRoute is not { } route || route.Key != key || _lastGridPath is not GroundItemPath path)
                    return false;
                previous = path;
                bestRemaining = route.BestRemaining;
                progressAt = route.ProgressAt;
            }

            remaining = previous.Advance(player, walkable);
            if (remaining == null || (remaining.Count == 1 && player != key.Goal))
                return false;
            return remaining.Count == 1 || remaining.Count < bestRemaining || now - progressAt < GroundItemStallTimeoutMs;
        }

        internal bool TryPublishGroundItemProgress(GroundItemPath previous, GroundItemPath remaining,
            IReadOnlyList<Vector2> screenPath, PathfindingService.GridPoint player, long now)
        {
            lock (_stateLock)
            {
                if (!ReferenceEquals(previous, _lastGridPath) || _groundItemRoute is not { } route)
                    return false;

                if (remaining.Count < route.BestRemaining)
                    _groundItemRoute = (route.Key, remaining.Count, now);
                _lastStart = player;
                _lastExpandedNodes = 0;
                _lastComputeMs = 0;
                _lastPathLength = remaining.Count;
                _lastGridPath = remaining;
                _lastScreenPath = screenPath;
                return true;
            }
        }

        internal PathfindingDebugSnapshot GetDebugSnapshot()
            => ReadState(() => new PathfindingDebugSnapshot(
                TerrainLoaded: _terrainLoaded,
                AreaWidth: _areaDimensions.X,
                AreaHeight: _areaDimensions.Y,
                LastExpandedNodes: _lastExpandedNodes,
                LastPathLength: _lastPathLength,
                LastComputeMs: _lastComputeMs,
                LastFailureReason: _lastFailureReason,
                LastTargetPath: _lastTargetPath,
                LastStart: _lastStart,
                LastRequestedGoal: _lastRequestedGoal,
                LastResolvedGoal: _lastResolvedGoal,
                LastGoalResolutionUsedFallback: _lastGoalResolutionUsedFallback,
                LastGoalResolutionNote: _lastGoalResolutionNote)
            {
                SearchSummary = _searchSummary,
                GoalAreaMap = _goalAreaMap,
                HasActivePath = _lastGridPath.Count > 0,
                LastAttemptAgeMs = _lastPathBuildAttemptTickMs > 0 ? SystemMath.Max(0, Environment.TickCount64 - _lastPathBuildAttemptTickMs) : null
            });

        internal IReadOnlyList<Vector2> GetLatestScreenPath()
        {
            lock (_stateLock)
                return _lastScreenPath;
        }

        internal IReadOnlyList<PathfindingService.GridPoint> GetLatestGridPath()
        {
            lock (_stateLock)
                return _lastGridPath;
        }

        internal OffscreenMovementDebugSnapshot GetLatestOffscreenMovementDebug()
            => ReadState(() => _lastOffscreenMovementDebug);

        internal void SetLatestOffscreenMovementDebug(OffscreenMovementDebugSnapshot snapshot)
            => UpdateState(() => _lastOffscreenMovementDebug = snapshot);

        internal void ClearLatestPath()
        {
            UpdateState(() =>
            {
                _lastGridPath = EmptyGridPath;
                _lastScreenPath = EmptyScreenPath;
                _groundItemRoute = null;
            });
        }

        internal void ClearTerrain()
        {
            UpdateState(() =>
            {
                _terrainLoaded = false;
                _areaDimensions = default;
                ClearPathDataUnsafe(clearFailureReason: true);
                _lastExpandedNodes = 0;
                _lastComputeMs = 0;
                _lastPathBuildAttemptTickMs = 0;
                _lastStart = default;
                _lastRequestedGoal = default;
                _lastOffscreenMovementDebug = OffscreenMovementDebugSnapshot.Empty;
            });
        }

        internal void SetLatestPathState(
            IReadOnlyList<PathfindingService.GridPoint>? gridPath,
            IReadOnlyList<Vector2>? screenPath,
            string? targetPath,
            long? lastPathBuildAttemptTickMs = null)
        {
            UpdateState(() =>
            {
                _lastGridPath = gridPath ?? EmptyGridPath;
                _lastScreenPath = screenPath ?? EmptyScreenPath;
                _groundItemRoute = null;
                _lastPathLength = _lastGridPath.Count;
                _lastTargetPath = targetPath ?? string.Empty;
                if (lastPathBuildAttemptTickMs.HasValue)
                    _lastPathBuildAttemptTickMs = lastPathBuildAttemptTickMs.Value;

            });
        }

        internal (IReadOnlyList<PathfindingService.GridPoint> GridPath, IReadOnlyList<Vector2> ScreenPath) GetPathForOverlay(int lineTimeoutMs)
        {
            int timeoutMs = SystemMath.Max(250, lineTimeoutMs);
            lock (_stateLock)
            {
                long elapsedMs = Environment.TickCount64 - _lastPathBuildAttemptTickMs;
                return elapsedMs < timeoutMs
                    ? (_lastGridPath, _lastScreenPath)
                    : (EmptyGridPath, EmptyScreenPath);
            }
        }

        internal void MarkPathBuildAttempt()
            => UpdateState(() => _lastPathBuildAttemptTickMs = Environment.TickCount64);

        internal void SetFailedPathBuildSnapshot(int expandedNodes, long computeMs, string targetPath, string failureReason, string searchSummary, string goalAreaMap)
        {
            UpdateState(() =>
            {
                _lastExpandedNodes = expandedNodes;
                _lastComputeMs = computeMs;
                _lastTargetPath = targetPath;
                _lastFailureReason = failureReason;
                _lastGridPath = EmptyGridPath;
                _lastScreenPath = EmptyScreenPath;
                _lastPathLength = 0;
                _groundItemRoute = null;
                _searchSummary = searchSummary;
                _goalAreaMap = goalAreaMap;
            });
        }

        internal void SetTerrainSnapshot(PathfindingService.GridPoint dims)
        {
            UpdateState(() =>
            {
                _terrainLoaded = true;
                _areaDimensions = dims;
            });
        }

        internal void SetSuccessfulPathBuildSnapshot(
            PathfindingService.GridPoint dims,
            int expandedNodes,
            long computeMs,
            string targetPath,
            IReadOnlyList<PathfindingService.GridPoint> gridPath,
            IReadOnlyList<Vector2> screenPath,
            GroundItemRouteKey? groundItemRoute = null)
        {
            UpdateState(() =>
            {
                _terrainLoaded = true;
                _areaDimensions = dims;
                _lastExpandedNodes = expandedNodes;
                _lastComputeMs = computeMs;
                _lastPathLength = gridPath.Count;
                _lastFailureReason = string.Empty;
                _searchSummary = string.Empty;
                _goalAreaMap = string.Empty;
                _lastTargetPath = targetPath;
                _lastGridPath = gridPath;
                _lastScreenPath = screenPath;
                _groundItemRoute = groundItemRoute is { } key ? (key, gridPath.Count, _lastPathBuildAttemptTickMs) : null;
            });
        }

        internal void SetGoalResolutionDebugSnapshot(
            PathfindingService.GridPoint start,
            PathfindingService.GridPoint requestedGoal,
            PathfindingService.GridPoint resolvedGoal,
            bool usedFallback,
            string note)
        {
            UpdateState(() =>
            {
                _lastStart = start;
                _lastRequestedGoal = requestedGoal;
                _lastResolvedGoal = resolvedGoal;
                _lastGoalResolutionUsedFallback = usedFallback;
                _lastGoalResolutionNote = note ?? string.Empty;
            });
        }

        internal void Fail(string reason)
        {
            UpdateState(() =>
            {
                _lastFailureReason = reason;
                ClearPathDataUnsafe(clearFailureReason: false);
            });
        }

        private void ClearPathDataUnsafe(bool clearFailureReason)
        {
            _lastGridPath = EmptyGridPath;
            _lastScreenPath = EmptyScreenPath;
            _lastPathLength = 0;
            _groundItemRoute = null;
            _lastTargetPath = string.Empty;
            _lastResolvedGoal = default;
            _lastGoalResolutionUsedFallback = false;
            _lastGoalResolutionNote = string.Empty;
            _searchSummary = string.Empty;
            _goalAreaMap = string.Empty;

            if (clearFailureReason)
                _lastFailureReason = string.Empty;

        }

        private T ReadState<T>(Func<T> action)
        {
            lock (_stateLock)
            {
                return action();
            }
        }

        private void UpdateState(Action action)
        {
            lock (_stateLock)
            {
                action();
            }
        }

        private T UpdateState<T>(Func<T> action)
        {
            lock (_stateLock)
            {
                return action();
            }
        }
    }
}
