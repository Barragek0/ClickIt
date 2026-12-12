namespace ClickIt.Features.Pathfinding.Diagnostics
{
    public sealed record PathfindingDebugSnapshot(
        bool TerrainLoaded,
        int AreaWidth,
        int AreaHeight,
        int LastExpandedNodes,
        int LastPathLength,
        long LastComputeMs,
        string LastFailureReason,
        string LastTargetPath,
        PathfindingService.GridPoint LastStart,
        PathfindingService.GridPoint LastRequestedGoal,
        PathfindingService.GridPoint LastResolvedGoal,
        bool LastGoalResolutionUsedFallback,
        string LastGoalResolutionNote)
    {
        public string SearchSummary { get; init; } = string.Empty;
        public string GoalAreaMap { get; init; } = string.Empty;
        public bool HasActivePath { get; init; }
        public long? LastAttemptAgeMs { get; init; }
    }
}
