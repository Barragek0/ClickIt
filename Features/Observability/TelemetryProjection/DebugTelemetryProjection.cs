namespace ClickIt.Features.Observability.TelemetryProjection
{
    internal static partial class DebugTelemetryProjection
    {
        public static DebugTelemetrySnapshot Build(
            ClickAutomationPort? clickAutomationPort,
            ClickAutomationSupport? clickAutomationSupport,
            LabelDebugService? labelDebugService,
            LazyModeBlockerService? lazyModeBlockerService,
            InventoryProbeService? inventoryProbeService,
            PathfindingService? pathfindingService,
            AltarService? altarService,
            WeightCalculator? weightCalculator,
            PluginRenderingState? renderingState,
            GameController? gameController,
            InputHandler? inputHandler,
            ClickItSettings? settings,
            TimeCache<List<LabelOnGround>>? cachedLabels,
            ErrorHandler? errorHandler,
            LinkAutomationService? skillAutomationService = null,
            ContingencyPlanAutomationService? contingencyPlanAutomationService = null,
            CooldownSkillAutomationService? cooldownSkillAutomationService = null)
        {
            List<string> projectionErrors = [];
            T Capture<T>(string section, Func<T> read, T fallback)
            {
                try { return read(); }
                catch (Exception ex)
                {
                    projectionErrors.Add($"Debug {section} unavailable: {ex.GetType().Name}");
                    return fallback;
                }
            }

            ClickTelemetrySnapshot clickTelemetry = Capture("Click", () => BuildClickTelemetry(
                clickAutomationPort,
                clickAutomationSupport,
                lazyModeBlockerService,
                gameController,
                inputHandler,
                settings,
                cachedLabels), ClickTelemetrySnapshot.Empty);
            LabelTelemetrySnapshot labelTelemetry = Capture("Labels", () => BuildLabelTelemetry(labelDebugService), LabelTelemetrySnapshot.Empty);
            PathfindingTelemetrySnapshot pathfindingTelemetry = Capture("Pathfinding", () => BuildPathfindingTelemetry(pathfindingService), PathfindingTelemetrySnapshot.Empty);
            RenderingTelemetrySnapshot renderingTelemetry = Capture("Rendering", () => BuildRenderingTelemetry(renderingState), RenderingTelemetrySnapshot.Empty);
            StatusTelemetrySnapshot statusTelemetry = Capture("Status", () => BuildStatusTelemetry(gameController, cachedLabels), StatusTelemetrySnapshot.Empty);
            ErrorTelemetrySnapshot errorTelemetry = Capture("Errors", () => BuildErrorTelemetry(errorHandler), ErrorTelemetrySnapshot.Empty);
            InventoryTelemetrySnapshot inventoryTelemetry = Capture("Inventory", () => BuildInventoryTelemetry(inventoryProbeService), InventoryTelemetrySnapshot.Empty);
            AltarTelemetrySnapshot altarTelemetry = Capture("Altar", () => BuildAltarTelemetry(altarService, weightCalculator, settings, gameController), AltarTelemetrySnapshot.Empty);
            HoveredItemMetadataTelemetrySnapshot hoveredItemTelemetry = Capture("Hovered Item", () => BuildHoveredItemMetadataTelemetry(gameController), HoveredItemMetadataTelemetrySnapshot.Empty);
            SkillAutomationTelemetrySnapshot skillAutomationTelemetry = Capture("Skill Automation", () => (HostGame.IsPoE2 && settings?.CastFlameLinkOnMercenaries?.Value == true ? skillAutomationService?.GetDebugSnapshot() : null)
                ?? contingencyPlanAutomationService?.GetDebugSnapshot()
                ?? skillAutomationService?.GetDebugSnapshot()
                ?? SkillAutomationTelemetrySnapshot.Empty, SkillAutomationTelemetrySnapshot.Empty) with
            { CooldownSkills = cooldownSkillAutomationService?.GetDiagnostic() };
            IReadOnlyList<string> craftingTrail = Capture("Crafting", () => clickAutomationSupport?.GetCraftingTrail() ?? [], (IReadOnlyList<string>)[]);
            DelveTelemetrySnapshot delveTelemetry = Capture("Delve", () => renderingState?.DelveRevealOverlay is { } delve
                ? settings?.Enable.Value == true ? delve.GetTelemetry() : DelveTelemetrySnapshot.Inactive
                : DelveTelemetrySnapshot.Empty, DelveTelemetrySnapshot.Empty);
            if (projectionErrors.Count > 0)
                errorTelemetry = errorTelemetry with { RecentErrors = errorTelemetry.RecentErrors.AsValueEnumerable().Concat(projectionErrors.AsValueEnumerable()).ToArray() };

            return new DebugTelemetrySnapshot(
                Click: clickTelemetry,
                Label: labelTelemetry,
                Pathfinding: pathfindingTelemetry,
                Rendering: renderingTelemetry,
                Status: statusTelemetry,
                Errors: errorTelemetry,
                Inventory: inventoryTelemetry,
                Altar: altarTelemetry,
                HoveredItem: hoveredItemTelemetry,
                SkillAutomation: skillAutomationTelemetry)
            {
                CraftingTrail = craftingTrail,
                Delve = delveTelemetry
            };
        }

        private static LabelTelemetrySnapshot BuildLabelTelemetry(LabelDebugService? labelDebugService)
        {
            if (labelDebugService == null)
                return LabelTelemetrySnapshot.Empty;

            (bool labelsAvailable, int totalVisibleLabels, int validVisibleLabels) = labelDebugService.GetVisibleLabelCounts();

            return new LabelTelemetrySnapshot(
                ServiceAvailable: true,
                Label: labelDebugService.GetLatestDebug(),
                LabelTrail: labelDebugService.GetLatestDebugTrail(),
                LabelsAvailable: labelsAvailable,
                TotalVisibleLabels: totalVisibleLabels,
                ValidVisibleLabels: validVisibleLabels);
        }

        private static PathfindingTelemetrySnapshot BuildPathfindingTelemetry(PathfindingService? pathfindingService)
        {
            if (pathfindingService == null)
                return PathfindingTelemetrySnapshot.Empty;

            return new PathfindingTelemetrySnapshot(
                ServiceAvailable: true,
                Pathfinding: pathfindingService.GetDebugSnapshot(),
                OffscreenMovement: pathfindingService.GetLatestOffscreenMovementDebug(),
                OffscreenMovementTrail: pathfindingService.GetLatestOffscreenMovementDebugTrail(),
                RecentEvents: pathfindingService.GetDebugEvents());
        }

        private static RenderingTelemetrySnapshot BuildRenderingTelemetry(PluginRenderingState? renderingState)
        {
            if (renderingState == null)
                return RenderingTelemetrySnapshot.Empty;

            (int text, int frames) = renderingState.DeferredDrawQueue?.GetPendingTextAndFrameCounts() ?? (0, 0);
            return new RenderingTelemetrySnapshot(
                ServiceAvailable: true,
                PendingTextCount: text,
                PendingFrameCount: frames);
        }
    }
}

