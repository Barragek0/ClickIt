namespace ClickIt.Core.Runtime
{
    internal sealed class PluginInputHost
    {
        public static void Tick(PluginContext state, ClickItSettings? settings, GameController? gameController = null)
        {
            PluginRuntimeState runtime = state.Runtime;
            if (runtime.IsShuttingDown)
                return;

            state.Services.PricingRuntime?.Tick(gameController, settings, EntityEventHub.Instance.AreaRevision, Environment.TickCount64);
            state.Services.PathfindingService?.ReleasePreviousArea(EntityEventHub.Instance.AreaRevision);
            state.Services.ClickAutomationPort?.UpdatePortalScrollAutomation();
            state.Services.ClickAutomationPort?.UpdateEssenceHelperBridge();
            state.Services.ClickAutomationPort?.ObserveEncounterProgress();
            if (settings?.Enable.Value == true)
                state.Services.LabelReadModelService?.ObserveLatestGroundItems(Environment.TickCount64);

            bool enabled = settings?.DebugMode.Value == true;
            bool foreground = enabled && PluginClickRuntimeStateEvaluator.ResolvePoeForeground(gameController);
            Keys key = settings?.DumpAllHotkey?.Value.Key ?? Keys.None;
            bool keyDown = foreground && key != Keys.None && Keyboard.IsHotkeyDown(settings?.DumpAllHotkey, Keyboard.IsHostKeyDown);
            bool wasDown = runtime.DumpAllHotkeyWasDown;
            bool trigger = ShouldTriggerDumpHotkey(enabled, foreground, keyDown, ref wasDown);
            runtime.DumpAllHotkeyWasDown = wasDown;
            if (trigger)
                GameStateDumpCoordinator.Current?.QueueDumpAll();

            bool hotkeyPressed = IsClickHotkeyPressed(state);

            bool freshClickActivation = hotkeyPressed && !runtime.ClickInputWasActive;
            if (freshClickActivation)
            {
                Interlocked.Exchange(ref runtime.PendingClickActivationTimestamp, Stopwatch.GetTimestamp());
                state.Services.ClickAutomationSupport?.PublishClickSnapshot(ClickDebugSnapshot.Empty with
                {
                    HasData = true,
                    Stage = "ClickInputActive",
                    Notes = "Click input observed on host tick",
                    TimestampMs = Environment.TickCount64
                });
            }
            else if (!hotkeyPressed && runtime.ClickInputWasActive)
                Interlocked.Exchange(ref runtime.PendingClickActivationTimestamp, 0);
            runtime.ClickInputWasActive = hotkeyPressed;

            if (hotkeyPressed)
                HandleHotkeyPressed(state, freshClickActivation);

            else
                HandleHotkeyReleased(state, settings);


            ResumeAltarScanningIfDue(state);
        }

        internal static bool ShouldTriggerDumpHotkey(bool enabled, bool foreground, bool keyDown, ref bool wasDown)
        {
            bool active = enabled && foreground && keyDown;
            bool pressed = active && !wasDown;
            wasDown = active;
            return pressed;
        }

        internal static bool IsClickHotkeyPressed(PluginContext state)
            => PluginClickRuntimeStateEvaluator.ResolveHotkeyActive(state.Services);

        internal static void HandleHotkeyPressed(PluginContext state, bool freshActivation = false)
        {
            PluginRuntimeState runtime = state.Runtime;
            if (runtime.IsShuttingDown)
                return;
#if CLICKIT_POE2
            if (freshActivation)
                state.Services.ClickAutomationPort?.RetryExpeditionPlacement();
#endif

            runtime.ManualUiHoverCoroutine?.Pause();

            if (HostGame.IsCoroutineExecuting(runtime.ManualUiHoverCoroutine))
            {
                runtime.ClickLabelCoroutine?.Pause();
                return;
            }

            if (runtime.ClickLabelCoroutine?.IsDone == true)
                runtime.ClickLabelCoroutine = PluginCoroutineRegistry.FindClickLogicCoroutine();


#if CLICKIT_POE2
            bool completedStep = runtime.WorkFinished;
            runtime.WorkFinished = false;
            if (completedStep)
                runtime.ClickLabelCoroutine?.ResumeImmediately(allowScheduled: freshActivation);
            else
                runtime.ClickLabelCoroutine?.Resume();
#else
            runtime.WorkFinished = false;
            runtime.ClickLabelCoroutine?.Resume();
#endif
        }

        internal static void HandleHotkeyReleased(PluginContext state, ClickItSettings? settings)
        {
            PluginRuntimeState runtime = state.Runtime;
            PluginServices services = state.Services;
            bool shouldRunManualUiHoverCoroutine = PluginClickRuntimeStateEvaluator.ResolveManualUiHoverMode(
                settings,
                clickHotkeyActive: false);

            if (settings?.Enable?.Value == true && settings.LazyMode.Value != true && !shouldRunManualUiHoverCoroutine)
                services.ClickAutomationPort?.ObservePostChestLootSettlement();
            else if (!shouldRunManualUiHoverCoroutine || settings?.Enable?.Value != true)
                services.ClickAutomationPort?.CancelPostChestLootSettlementState(preservePendingConfirmation: settings?.Enable?.Value == true);

            UpdateManualUiHoverCoroutineForHotkeyRelease(runtime, shouldRunManualUiHoverCoroutine);

            if (runtime.WorkFinished)
                runtime.ClickLabelCoroutine?.Pause();


            services.PerformanceMonitor?.ResetClickCount();
        }

        internal static void ResumeAltarScanningIfDue(PluginContext state)
        {
            PluginRuntimeState runtime = state.Runtime;
            if (runtime.SecondTimer.ElapsedMilliseconds > 200)
            {
                runtime.AltarCoroutine?.Resume();
                runtime.SecondTimer.Restart();
            }
        }

        private static void UpdateManualUiHoverCoroutineForHotkeyRelease(PluginRuntimeState runtime, bool shouldRunCoroutine)
        {
            if (!shouldRunCoroutine)
            {
                runtime.ManualUiHoverCoroutine?.Pause();
                return;
            }

            runtime.ClickLabelCoroutine?.Pause();

            if (HostGame.IsCoroutineExecuting(runtime.ClickLabelCoroutine))
            {
                runtime.ManualUiHoverCoroutine?.Pause();
                return;
            }

            if (runtime.ManualUiHoverCoroutine?.IsDone == true)
                runtime.ManualUiHoverCoroutine = PluginCoroutineRegistry.FindManualUiHoverCoroutine();


            runtime.ManualUiHoverCoroutine?.Resume();
        }
    }
}
