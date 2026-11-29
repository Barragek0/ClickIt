namespace ClickIt.Features.Observability
{
    internal sealed record DelveTelemetrySnapshot(
        bool ServiceAvailable,
        string Stage,
        string Notes,
        bool ChartVisible,
        int ChunksSeen,
        int CellsCaptured,
        int ExploredCells,
        int GoalCells,
        int TargetsFilteredByViewport,
        int RouteSegments,
        string Targets,
        string RouteOptions,
        RectangleF Viewport,
        RectangleF VisibleArea,
        float ChartScale,
        long CapturedAtMs,
        long AgeMs,
        bool Moved,
        bool CaptureDue,
        bool PannedSinceCapture,
        string GoalDetail,
        string GoalLinks,
        int RouteCount,
        int Starts,
        int Reachable,
        int GoalEdges)
    {
        internal static readonly DelveTelemetrySnapshot Empty = new(
            ServiceAvailable: false,
            Stage: "unavailable",
            Notes: string.Empty,
            ChartVisible: false,
            ChunksSeen: 0,
            CellsCaptured: 0,
            ExploredCells: 0,
            GoalCells: 0,
            TargetsFilteredByViewport: 0,
            RouteSegments: 0,
            Targets: "none",
            RouteOptions: "none",
            Viewport: default,
            VisibleArea: default,
            ChartScale: 0f,
            CapturedAtMs: 0,
            AgeMs: 0,
            Moved: false,
            CaptureDue: false,
            PannedSinceCapture: false,
            GoalDetail: string.Empty,
            GoalLinks: string.Empty,
            RouteCount: 0,
            Starts: 0,
            Reachable: 0,
            GoalEdges: 0);

        internal static readonly DelveTelemetrySnapshot Inactive = Empty with
        {
            ServiceAvailable = true,
            Stage = "Inactive"
        };
    }
}
