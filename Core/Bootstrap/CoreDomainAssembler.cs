namespace ClickIt.Core.Bootstrap
{
    internal readonly record struct CoreDomainServices(
        PerformanceMonitor PerformanceMonitor,
        ErrorHandler ErrorHandler,
        AreaService AreaService,
        LabelReadModelService LabelReadModelService,
        TimeCache<List<LabelOnGround>> CachedLabels,
        AltarService? AltarService,
        LabelFilterPort LabelFilterPort,
        LabelDebugService LabelDebugService,
        LazyModeBlockerService LazyModeBlockerService,
        InventoryProbeService InventoryProbeService,
        InventoryInteractionPolicy InventoryInteractionPolicy,
        ShrineService ShrineService,
        InputHandler InputHandler,
        PathfindingService PathfindingService,
        WeightCalculator? WeightCalculator,
        BlightService? BlightService,
        DeferredDrawQueue DeferredDrawQueue,
        HarvestEncounterUpgrade? HarvestUpgrade = null);

    internal static class CoreDomainAssembler
    {
        // Thin runtime entry wrapper so the injected internal overload stays testable without runtime traversal.
        public static CoreDomainServices Assemble(ClickIt owner, ClickItSettings settings, GameController gameController)
            => Assemble(
                owner,
                settings,
                gameController,
                static (areaService, controller) => areaService.UpdateScreenAreas(controller),
                static controller => controller.Game?.IngameState?.Camera);

        internal static CoreDomainServices Assemble(
            ClickIt owner,
            ClickItSettings settings,
            GameController gameController,
            Action<AreaService, GameController> refreshScreenAreas,
            Func<GameController, Camera?> resolveCamera)
        {
            PerformanceMonitor performanceMonitor = new(settings);
            ErrorHandler errorHandler = new(settings, owner.LogError, owner.LogMessage);
            Camera camera = resolveCamera(gameController)
                ?? throw new InvalidOperationException("Camera is null during plugin initialization.");

            AreaService areaService = new(settings);
            refreshScreenAreas(areaService, gameController);

            LabelFilterPort? groundItemObserver = null;
            LabelReadModelService labelReadModelService = new(
                gameController,
                ms => performanceMonitor.RecordProcessingTiming(ProcessingSection.Label, ms),
                bytes => performanceMonitor.RecordAllocation(ProcessingSection.Label, bytes),
                breakdown => performanceMonitor.RecordLabelScanAllocation(breakdown),
                () => performanceMonitor.MarkInterval(IntervalKind.Label),
                label => groundItemObserver?.ObserveVisibleTraversalLabel(label),
                () => groundItemObserver?.CanUseTraversalLabelCache() == true);
            TimeCache<List<LabelOnGround>> cachedLabels = labelReadModelService.CachedLabels;

            AltarService? altarService = HostGame.IsPoE2 ? null : new(owner, settings, cachedLabels,
                (ReadOnlySpan<long> bytes, ReadOnlySpan<double> ms) => performanceMonitor.RecordBreakdown(ProcessingSection.Altar, bytes, ms));
            InputHandler inputHandler = new(settings, gameController)
            {
                IsShuttingDown = () => owner.State.Runtime.IsShuttingDown,
                DispatchInput = owner.State.Runtime.TryDispatchInput
            };
            LabelFilterPort labelFilterPort = new(settings, new EssenceService(settings), errorHandler, gameController,
                labelReadModelService.IsUnavailableSnapshot, inputHandler.IsClickHotkeyActiveForCurrentInputState);
            groundItemObserver = labelFilterPort;
            ShrineService shrineService = new(gameController, camera);
            PathfindingService pathfindingService = new(
                errorHandler,
                ms => performanceMonitor.RecordProcessingTiming(ProcessingSection.Pathfinding, ms),
                bytes => performanceMonitor.RecordAllocation(ProcessingSection.Pathfinding, bytes),
                (ReadOnlySpan<long> bytes, ReadOnlySpan<double> ms) => performanceMonitor.RecordBreakdown(ProcessingSection.Pathfinding, bytes, ms));
            WeightCalculator? weightCalculator = HostGame.IsPoE2 ? null : new(settings);
            DeferredDrawQueue deferredDrawQueue = new();

            BlightService? blightService = HostGame.IsPoE2 ? null : new(
                settings,
                point => areaService.PointIsInClickableArea(gameController, point),
                (ReadOnlySpan<long> bytes, ReadOnlySpan<double> ms) => performanceMonitor.RecordBreakdown(ProcessingSection.Blight, bytes, ms),
                (bytes, ms) => performanceMonitor.RecordBreakdownStage(ProcessingSection.Blight, PerformanceMonitor.BlightEventsStageIndex, bytes, ms),
                (bytes, ms) => performanceMonitor.RecordBreakdownStage(ProcessingSection.Blight, PerformanceMonitor.BlightEventsStageIndex, bytes, ms),
                region => areaService.IsClientRectangleClickable(gameController, region));

            return new CoreDomainServices(
                performanceMonitor,
                errorHandler,
                areaService,
                labelReadModelService,
                cachedLabels,
                altarService,
                labelFilterPort,
                labelFilterPort.LabelDebugService,
                labelFilterPort.LazyModeBlockerService,
                labelFilterPort.InventoryProbeService,
                labelFilterPort.InventoryInteractionPolicy,
                shrineService,
                inputHandler,
                pathfindingService,
                weightCalculator,
                blightService,
                deferredDrawQueue,
                HostGame.IsPoE2 ? null : new HarvestEncounterUpgrade(settings, labelFilterPort.InventoryInteractionPolicy));
        }
    }
}
