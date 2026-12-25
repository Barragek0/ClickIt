namespace ClickIt.Features.Observability.TelemetryProjection
{
    internal static partial class DebugTelemetryProjection
    {
        private static ClickTelemetrySnapshot BuildClickTelemetry(
            ClickAutomationPort? clickAutomationPort,
            ClickAutomationSupport? clickAutomationSupport,
            LazyModeBlockerService? lazyModeBlockerService,
            GameController? gameController,
            InputHandler? inputHandler,
            ClickItSettings? settings,
            TimeCache<List<LabelOnGround>>? cachedLabels)
        {
            if (clickAutomationPort == null && settings == null)
                return ClickTelemetrySnapshot.Empty;

            List<UltimatumOptionPreviewSnapshot> ultimatumPreview = [];
            if (clickAutomationPort != null
                && clickAutomationPort.TryGetUltimatumOptionPreview(out List<UltimatumPanelOptionPreview> previews)
                && previews.Count > 0)
                for (int i = 0; i < previews.Count; i++)
                {
                    UltimatumPanelOptionPreview preview = previews[i];
                    ultimatumPreview.Add(new UltimatumOptionPreviewSnapshot(
                        Rect: preview.Rect,
                        ModifierName: preview.ModifierName,
                        PriorityIndex: preview.PriorityIndex,
                        IsSelected: preview.IsSelected));
                }


            return new ClickTelemetrySnapshot(
                ServiceAvailable: clickAutomationPort != null,
                Click: clickAutomationSupport?.GetLatestClickDebug() ?? ClickDebugSnapshot.Empty,
                ClickTrail: clickAutomationSupport?.GetLatestClickDebugTrail() ?? [],
                RuntimeLog: clickAutomationSupport?.GetLatestRuntimeDebugLog() ?? RuntimeDebugLogSnapshot.Empty,
                RuntimeLogTrail: clickAutomationSupport?.GetLatestRuntimeDebugLogTrail() ?? [],
                Ultimatum: clickAutomationSupport?.GetLatestUltimatumDebug() ?? UltimatumDebugSnapshot.Empty,
                UltimatumTrail: clickAutomationSupport?.GetLatestUltimatumDebugTrail() ?? [],
                UltimatumOptionPreview: ultimatumPreview,
                FrequencyTarget: BuildClickFrequencyTargetTelemetry(settings, inputHandler, lazyModeBlockerService, gameController, cachedLabels),
                Settings: ClickSettingsTelemetrySnapshot.FromSettings(settings))
            {
                ExpeditionTrail = clickAutomationSupport?.GetExpeditionTrail() ?? [],
                RitualTrail = clickAutomationSupport?.GetRitualTrail() ?? [],
                RitualDecisions = clickAutomationSupport?.GetRitualDecisions() ?? [],
#if CLICKIT_POE2
                RitualPricing = settings != null ? clickAutomationPort?.RitualOverlay?.GetPricingDiagnostics(settings) ?? [] : []
#endif
            };
        }

        private static ClickFrequencyTargetTelemetrySnapshot BuildClickFrequencyTargetTelemetry(
            ClickItSettings? settings,
            InputHandler? inputHandler,
            LazyModeBlockerService? lazyModeBlockerService,
            GameController? gameController,
            TimeCache<List<LabelOnGround>>? cachedLabels)
        {
            if (settings == null)
                return ClickFrequencyTargetTelemetrySnapshot.Empty;

            PluginClickRuntimeStateSnapshot runtimeState = PluginClickRuntimeStateEvaluator.ResolveSnapshot(
                settings,
                inputHandler,
                lazyModeBlockerService,
                gameController,
                cachedLabels?.Value);

            PluginClickFrequencyTargetDecision frequencyTarget = PluginClickRuntimeStateEvaluator.ResolveFrequencyTargetDecision(
                settings,
                runtimeState);

            return new ClickFrequencyTargetTelemetrySnapshot(
                SettingsAvailable: true,
                ClickTargetMs: frequencyTarget.ClickTargetMs,
                LazyModeTargetMs: frequencyTarget.LazyModeTargetMs,
                ShowLazyModeTarget: frequencyTarget.ShowLazyModeTarget);
        }
    }
}
