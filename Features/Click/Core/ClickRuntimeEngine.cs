namespace ClickIt.Features.Click.Core
{
    internal readonly record struct ClickRuntimeEngineDependencies(
        ClickTelemetryDependencies Telemetry,
        ClickPolicyDependencies Policy,
        ClickSelectionDependencies Selection,
        ClickPathingDependencies Pathing,
        ClickMechanicDependencies Mechanics);

    internal readonly record struct ClickCandidates(
        LostShipmentCandidate? LostShipment,
        SettlersOreCandidate? SettlersOre,
        LabelOnGround? NextLabel,
        string? NextLabelMechanicId,
        CursedCurrencyCandidate? CursedCurrency = null);

    internal readonly record struct DecisionResult(
        bool TrySettlers,
        bool TryLostShipment,
        bool TryShrine,
        bool GroundItemsVisible,
        bool TryCursedCurrency = false);

    internal readonly record struct ExecutionResult(bool ShouldRunPostActions);

    internal sealed class ClickRuntimeEngine(ClickRuntimeEngineDependencies dependencies)
    {
        private readonly struct ClickStageSample(long startBytes, long startTimestamp, double startSleepMs)
        {
            internal long StartBytes { get; } = startBytes;

            private long StartTimestamp { get; } = startTimestamp;

            private double StartSleepMs { get; } = startSleepMs;

            internal static ClickStageSample Capture()
                => new(
                    GC.GetAllocatedBytesForCurrentThread(),
                    Stopwatch.GetTimestamp(),
                    ClickPipelineTiming.ReadSleepTimeMs());

            internal long ReadBytes()
                => GC.GetAllocatedBytesForCurrentThread() - StartBytes;

            internal double ReadMilliseconds()
                => StopwatchMath.ElapsedMs(StartTimestamp) - (ClickPipelineTiming.ReadSleepTimeMs() - StartSleepMs);
        }

        private readonly ClickRuntimeEngineDependencies _dependencies = dependencies;
        private readonly CandidateAcquisitionEngine _acquisitionPhase = new(dependencies);
        private readonly InteractionExecutionEngine _executionPhase = new(dependencies);

        private static IEnumerator RunPostClickActions(InputHandler inputHandler, ExecutionResult executionResult)
        {
            if (!executionResult.ShouldRunPostActions)
                yield break;

            if (inputHandler.TriggerToggleItems())
            {
                int blockMs = inputHandler.GetToggleItemsPostClickBlockMs();
                if (blockMs > 0)
                    yield return new WaitTime(blockMs);
            }
        }

        public IEnumerator Run()
        {
            long runStart = GC.GetAllocatedBytesForCurrentThread();
            long runTimestamp = Stopwatch.GetTimestamp();
            _dependencies.Telemetry.ClickDebugPublisher.PublishClickFlowDebugStage("TickStart", "ProcessRegularClick entered", null);
            var activeEssence = _dependencies.Selection.LabelInteraction.ActiveEssenceCraft();

            if (activeEssence.Id == 0 && _dependencies.Mechanics.AltarAutomation is { } altarAutomation && altarAutomation.HasClickableAltars())
            {
                _dependencies.Telemetry.ClickDebugPublisher.PublishClickFlowDebugStage("AltarBranch", "Clickable altar detected; regular label click path skipped", null);
                ClickStageSample altarSample = ClickStageSample.Capture();
                IEnumerator altar = altarAutomation.ProcessAltarClicking();
                long otherBytes = altarSample.StartBytes - runStart;
                long altarBytes = altarSample.ReadBytes();
                double suspendedMs = 0;
                while (true)
                {
                    long stepStart = GC.GetAllocatedBytesForCurrentThread();
                    bool hasNext = altar.MoveNext();
                    altarBytes += GC.GetAllocatedBytesForCurrentThread() - stepStart;
                    if (!hasNext)
                        break;
                    long suspendedAt = Stopwatch.GetTimestamp();
                    yield return altar.Current;
                    suspendedMs += GetElapsedMs(suspendedAt);
                }
                double altarMs = SystemMath.Max(0, altarSample.ReadMilliseconds() - suspendedMs);
                double totalMs = SystemMath.Max(0, GetElapsedMs(runTimestamp) - ClickPipelineTiming.ReadSleepTimeMs() - suspendedMs);
                // The altar branch replaces the whole click path; its processing time is its own stage and the remainder (run prelude / iterator overhead) lands in Other so the click table accounts for the entire run even when an altar consumes it. Both exclude the intentional safety sleeps.
                _dependencies.Telemetry.RecordAllocationBreakdown?.Invoke(new ClickAllocationBreakdown(
                    ContextBytes: 0, AcquireBytes: 0, RankBytes: 0, ExecuteBytes: 0, PostBytes: 0,
                    OtherBytes: otherBytes, TotalBytes: otherBytes + altarBytes,
                    AltarBytes: altarBytes,
                    AltarMs: altarMs,
                    OtherMs: SystemMath.Max(0, totalMs - altarMs)));
                yield break;
            }

            IEnumerator core = RunCore(runStart, runTimestamp, activeEssence);
            while (core.MoveNext())
                yield return core.Current;
        }

        private IEnumerator RunCore(long runStart, long runTimestamp, (long Id, EssenceHelperBridge.Step Step) activeEssence)
        {
            ClickStageSample contextSample = ClickStageSample.Capture();
            if (!_dependencies.Selection.TickContextFactory.TryCreateRegularClickContext(out ClickTickContext context, activeEssence.Id != 0))
            {
                long earlyCtxBytes = contextSample.ReadBytes();
                long earlyTotal = GC.GetAllocatedBytesForCurrentThread() - runStart;
                double earlyCtxMs = contextSample.ReadMilliseconds();
                double earlyTotalMs = GetElapsedMs(runTimestamp) - ClickPipelineTiming.ReadSleepTimeMs();
                _dependencies.Telemetry.RecordAllocationBreakdown?.Invoke(new ClickAllocationBreakdown(
                    earlyCtxBytes, 0, 0, 0, 0, SystemMath.Max(0, earlyTotal - earlyCtxBytes), earlyTotal,
                    ContextMs: earlyCtxMs,
                    OtherMs: SystemMath.Max(0, earlyTotalMs - earlyCtxMs)));
                yield break;
            }
            long ctxBytes = contextSample.ReadBytes();
            double ctxMs = contextSample.ReadMilliseconds();
            _dependencies.Telemetry.RecordBreakdownStage?.Invoke(PerformanceMonitor.ClickContextStageIndex, ctxBytes, ctxMs);

            LabelOnGround? activeLabel = null;
            if (activeEssence.Id != 0)
            {
                if (context.GroundItemsVisible && activeEssence.Step == EssenceHelperBridge.Step.Wait
                    && _dependencies.Selection.LabelSelectionScan.IsActiveEssenceVisible(context.AllLabels, activeEssence.Id))
                {
                    _dependencies.Pathing.OffscreenPathing.StopKeyboardMovement();
                    _dependencies.Telemetry.ClickDebugPublisher.PublishClickFlowDebugStage("EssenceCraftWaiting", "Waiting for the active essence crafting step", MechanicIds.Essences);
                    long totalBytes = GC.GetAllocatedBytesForCurrentThread() - runStart;
                    double waitingMs = GetElapsedMs(runTimestamp) - ClickPipelineTiming.ReadSleepTimeMs();
                    _dependencies.Telemetry.RecordAllocationBreakdown?.Invoke(new ClickAllocationBreakdown(
                        ctxBytes, 0, 0, 0, 0, SystemMath.Max(0, totalBytes - ctxBytes), totalBytes,
                        ContextMs: ctxMs, OtherMs: SystemMath.Max(0, waitingMs - ctxMs)));
                    yield break;
                }
                if (context.GroundItemsVisible && activeEssence.Step != EssenceHelperBridge.Step.Wait)
                    activeLabel = _dependencies.Selection.LabelSelectionScan.FindActiveEssence(context.AllLabels, activeEssence.Id);
                if (activeLabel == null)
                    _dependencies.Selection.LabelInteraction.ReleaseActiveEssenceCraft(activeEssence.Id);
            }

            ClickStageSample acquireSample = ClickStageSample.Capture();
            ClickCandidates candidates = activeLabel != null
                ? new ClickCandidates(null, null, activeLabel, MechanicIds.Essences)
                : _acquisitionPhase.Collect(context);
            long acquireBytes = acquireSample.ReadBytes();
            double acquireMs = acquireSample.ReadMilliseconds();

            ClickStageSample rankSample = ClickStageSample.Capture();
            DecisionResult decision = activeLabel != null ? default
                : CandidateRankingEngine.Rank(_dependencies.Selection.LabelSelectionScan, _dependencies.Selection.LabelInteraction, context, candidates);
            long rankBytes = rankSample.ReadBytes();
            double rankMs = rankSample.ReadMilliseconds();
            _dependencies.Telemetry.RecordBreakdownStage?.Invoke(PerformanceMonitor.ClickRankStageIndex, rankBytes, rankMs);

            ClickStageSample executeSample = ClickStageSample.Capture();
            ExecutionResult executionResult = _executionPhase.Execute(context, candidates, decision, activeEssence: activeLabel != null);
            if (activeLabel != null && executionResult.ShouldRunPostActions)
                _dependencies.Selection.LabelInteraction.ReleaseActiveEssenceCraft(activeEssence.Id);
            long executeBytes = executeSample.ReadBytes();
            double executeMs = executeSample.ReadMilliseconds();

            long postBytes = 0;
            double postMs = 0;
            double suspendedMs = 0;
            long bytesBeforePost = GC.GetAllocatedBytesForCurrentThread() - runStart;
            if (executionResult.ShouldRunPostActions)
            {
                ClickStageSample postSample = ClickStageSample.Capture();
                IEnumerator postActions = RunPostClickActions(_dependencies.Policy.InputHandler, executionResult);
                postBytes = postSample.ReadBytes();
                while (true)
                {
                    long stepStart = GC.GetAllocatedBytesForCurrentThread();
                    bool hasNext = postActions.MoveNext();
                    postBytes += GC.GetAllocatedBytesForCurrentThread() - stepStart;
                    if (!hasNext)
                        break;
                    long suspendedAt = Stopwatch.GetTimestamp();
                    yield return postActions.Current;
                    suspendedMs += GetElapsedMs(suspendedAt);
                }
                postMs = SystemMath.Max(0, postSample.ReadMilliseconds() - suspendedMs);
                _dependencies.Telemetry.RecordBreakdownStage?.Invoke(PerformanceMonitor.ClickPostStageIndex, postBytes, postMs);
            }

            long total = bytesBeforePost + postBytes;
            long stageSum = ctxBytes + acquireBytes + rankBytes + executeBytes + postBytes;
            double totalMs = SystemMath.Max(0, GetElapsedMs(runTimestamp) - ClickPipelineTiming.ReadSleepTimeMs() - suspendedMs);
            double stageMsSum = ctxMs + acquireMs + rankMs + executeMs + postMs;
            // OtherMs captures the processing outside the named stages (run prelude, debug-stage publishing, iterator machinery, coroutine yields between stages) so the stage timings account for the whole run; both total and stages exclude the intentional safety sleeps.
            _dependencies.Telemetry.RecordAllocationBreakdown?.Invoke(new ClickAllocationBreakdown(
                ctxBytes, acquireBytes, rankBytes, executeBytes, postBytes,
                SystemMath.Max(0, total - stageSum), total,
                ContextMs: ctxMs, AcquireMs: acquireMs, RankMs: rankMs, ExecuteMs: executeMs, PostMs: postMs,
                OtherMs: SystemMath.Max(0, totalMs - stageMsSum)));
        }

        private static double GetElapsedMs(long startTimestamp)
            => StopwatchMath.ElapsedMs(startTimestamp);

    }
}
