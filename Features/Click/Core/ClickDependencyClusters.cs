namespace ClickIt.Features.Click.Core
{
    // Shared dependency clusters (S12): the common groups that recur across the Click
    // dependency records, so the large records converge on one shape instead of 26 ad-hoc
    // ones. Each cluster groups the dependencies by concern (telemetry/debug, policy/runtime,
    // selection/read-model, pathing, mechanics/callbacks).
    internal readonly record struct ClickTelemetryDependencies(
        ClickDebugPublicationService ClickDebugPublisher,
        Func<bool> ShouldCaptureClickDebug,
        Action<string> HoldDebugTelemetryAfterSuccess,
        Action<string> DebugLog,
        Action<ClickAllocationBreakdown>? RecordAllocationBreakdown,
        Action<int, long, double>? RecordBreakdownStage);

    internal readonly struct ClickStageMeasurement(Action<int, long, double>? record, int stage) : IDisposable
    {
        private readonly long _start = record == null ? 0 : Stopwatch.GetTimestamp();
        private readonly long _bytes = record == null ? 0 : GC.GetAllocatedBytesForCurrentThread();
        private readonly double _sleep = record == null ? 0 : ClickPipelineTiming.ReadSleepTimeMs();

        public void Dispose()
        {
            if (record != null)
                record(stage, GC.GetAllocatedBytesForCurrentThread() - _bytes,
                    SystemMath.Max(0, StopwatchMath.ElapsedMs(_start) - (ClickPipelineTiming.ReadSleepTimeMs() - _sleep)));
        }
    }

    internal readonly record struct ClickPolicyDependencies(
        ClickItSettings Settings,
        InputHandler InputHandler,
        Func<Vector2, string, bool> PointIsInClickableArea,
        ClickSuccessAnchor? ClickSuccessAnchor);

    internal readonly record struct ClickSelectionDependencies(
        ClickTickContextFactory TickContextFactory,
        ILabelInteractionPort LabelInteractionPort,
        IVisibleMechanicRuntimePort VisibleMechanics,
        LabelSelectionScanEngine LabelSelectionScan,
        SpecialLabelInteractionHandler SpecialLabelInteraction,
        ClickLabelInteractionService LabelInteraction,
        ChestLootSettlementTracker ChestLootSettlement,
        Func<ClickTickContext, ClickCandidates, bool>? TryRankedExpedition = null);

    internal readonly record struct ClickPathingDependencies(
        PathfindingService PathfindingService,
        PathfindingLabelSuppressionEvaluator PathfindingLabelSuppression,
        OffscreenPathingCoordinator OffscreenPathing);

    internal readonly record struct ClickMechanicDependencies(
        AltarAutomationService? AltarAutomation,
        Func<BlightBuildAction>? TryProgressBlightBuilding,
        Func<Entity?>? GetBlightPathfindTarget,
        Func<bool>? IsBlightEncounterActive);
}
