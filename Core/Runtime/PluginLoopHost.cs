
namespace ClickIt.Core.Runtime
{
    public partial class PluginLoopHost
    {
        private readonly PluginContext _state;
        private readonly ClickItSettings _settings;
        private readonly GameController _gameController;
        private readonly ErrorHandler _errorHandler;
        // Cached coroutine steps so Guarded(...) does not allocate a Func delegate on every loop iteration.
        private readonly Func<IEnumerator> _scanForAltarsStep;
        private readonly Func<IEnumerator> _clickLabelStep;
        private readonly Func<IEnumerator> _manualUiHoverStep;
        private readonly Func<IEnumerator> _flareStep;
        private readonly Func<IEnumerator> _linkStep;
        private LinkAutomationService? _flameLinkAutomationService;
        private LinkAutomationService? _destructiveLinkAutomationService;
        private VaalMoltenShellAutomationService? _vaalMoltenShellAutomationService;
        private CooldownSkillAutomationService? _cooldownSkillAutomationService;
        private ContingencyPlanAutomationService? _contingencyPlanAutomationService;
        private long _lastCanClickFailureLogTimestampMs;

        public PluginLoopHost(
            PluginContext state,
            ClickItSettings settings,
            GameController gameController,
            ErrorHandler errorHandler)
        {
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _gameController = gameController ?? throw new ArgumentNullException(nameof(gameController));
            _errorHandler = errorHandler ?? throw new ArgumentNullException(nameof(errorHandler));
            _scanForAltarsStep = ScanForAltarsLogic;
            _clickLabelStep = ClickLabel;
            _manualUiHoverStep = ProcessManualUiHoverClick;
            _flareStep = ProcessFlare;
            _linkStep = ProcessLinkAutomation;
        }
        private const int ClickIdleWaitMs = 50;
        private const int ClickNoDispatchWaitMs = 10;
        private const int ClickFrequencyWaitMaxMs = 100;

        // Delve-flare decision cache: per-player-address inputs (darkness-debuff charges, health/ES percent) refreshed at most every FlareCacheWindowMs to avoid re-materializing Player.Buffs.
        private long _flarePlayerOwnerAddress;
        private int _cachedFlareCharges = -1;
        private float _cachedFlareHealth = 100f;
        private float _cachedFlareEnergyShield = 100f;
        private long _flareCacheAtMs;
        private const long FlareCacheWindowMs = 200;

        private static double GetElapsedMs(long startTimestamp)
            => StopwatchMath.ElapsedMs(startTimestamp);

        private void RecordProcessing(ProcessingSection section, long startTimestamp, long startAllocatedBytes, double subtractMs = 0)
        {
            PerformanceMonitor? pm = _state.Services.PerformanceMonitor;
            if (pm == null)
                return;
            pm.RecordProcessingTiming(section, SystemMath.Max(0, GetElapsedMs(startTimestamp) - subtractMs));
            pm.RecordAllocation(section, GC.GetAllocatedBytesForCurrentThread() - startAllocatedBytes);
        }

        // Wait until (target - average time-to-click) since the last dispatch, so consecutive clicks land ~target apart regardless of run length.
        private double ResolveClickTargetTime(double frequencyTarget)
            => SystemMath.Max(1, frequencyTarget - (_state.Services.PerformanceMonitor?.GetAverageTimeToClickMs() ?? 0));

        public void StartCoroutines(BaseSettingsPlugin<ClickItSettings> plugin)
        {
            if (!HostGame.IsPoE2)
            {
                _state.Runtime.AltarCoroutine = new Coroutine(MainScanForAltarsLogic(), plugin, PluginCoroutineNames.AltarScan, false);
                _ = CoroutineRuntime.ParallelRunner.Run(_state.Runtime.AltarCoroutine);
                _state.Runtime.AltarCoroutine.Priority = CoroutinePriority.Normal;
            }

            _state.Runtime.AreaBlockedUiRefreshCoroutine = new Coroutine(MainAreaBlockedUiRefreshCoroutine(), plugin, PluginCoroutineNames.BlockedUiRefresh, true);
            _ = CoroutineRuntime.ParallelRunner.Run(_state.Runtime.AreaBlockedUiRefreshCoroutine);
            _state.Runtime.AreaBlockedUiRefreshCoroutine.Priority = CoroutinePriority.Normal;

            _state.Runtime.ClickLabelCoroutine = new Coroutine(MainClickLabelCoroutine(), plugin, PluginCoroutineNames.ClickLogic, false);
            _ = CoroutineRuntime.ParallelRunner.Run(_state.Runtime.ClickLabelCoroutine);
            _state.Runtime.ClickLabelCoroutine.Priority = CoroutinePriority.High;

            _state.Runtime.ManualUiHoverCoroutine = new Coroutine(MainManualUiHoverClickCoroutine(), plugin, PluginCoroutineNames.ManualUiHover, false);
            _ = CoroutineRuntime.ParallelRunner.Run(_state.Runtime.ManualUiHoverCoroutine);
            _state.Runtime.ManualUiHoverCoroutine.Priority = CoroutinePriority.High;

            if (!HostGame.IsPoE2)
            {
                _state.Runtime.DelveFlareCoroutine = new Coroutine(FlareCoroutine(), plugin, PluginCoroutineNames.DelveFlare, true);
                _ = CoroutineRuntime.ParallelRunner.Run(_state.Runtime.DelveFlareCoroutine);
                _state.Runtime.DelveFlareCoroutine.Priority = CoroutinePriority.Normal;

            }

            _state.Runtime.LinkAutomationCoroutine = new Coroutine(LinkAutomationCoroutine(), plugin, PluginCoroutineNames.LinkAutomation, true);
            _ = CoroutineRuntime.ParallelRunner.Run(_state.Runtime.LinkAutomationCoroutine);
            _state.Runtime.LinkAutomationCoroutine.Priority = CoroutinePriority.Normal;

            // Overlay API: owns the per-overlay refresh coroutines (cadence + timing + error routing).
            _state.Rendering.OverlayRenderHost?.StartAll(
                plugin,
                overlay => new OverlayRefreshContext(
                    _gameController,
                    overlay.UsesRefreshLabels ? _state.Services.CachedLabels?.Value : null,
                    GameWindowRectResolver.Resolve(_gameController),
                    _settings),
                () => !_state.Runtime.IsShuttingDown,
                _state.Services.PerformanceMonitor,
                message => _errorHandler.LogError(message));
        }

        private IEnumerator MainScanForAltarsLogic()
            => WhileEnabled(_scanForAltarsStep, "AltarScan");

        // Idle-yield while the Enable master switch is off instead of terminating: a finished coroutine can never be resumed, so terminating here would leave the plugin dead after the user toggles Enable back on (until a full reload).
        private IEnumerator WhileEnabled(Func<IEnumerator> step, string name, int postStepWaitMs = 0)
        {
            while (!_state.Runtime.IsShuttingDown)
            {
                if (!_settings.Enable)
                {
                    yield return new WaitTime(250);
                    continue;
                }
                yield return Guarded(step, name);
                if (postStepWaitMs > 0)
                    yield return new WaitTime(postStepWaitMs);
            }
        }

        // Catches exceptions escaping a plugin coroutine step and logs them through the plugin ErrorHandler (Recent Errors + game log) instead of letting ExileCore's runner swallow them into the game log only.
        private IEnumerator Guarded(Func<IEnumerator> step, string name)
        {
            bool failed = false;
            IEnumerator inner;
            if (HostGame.IsPoE2)
            {
                IEnumerator? pending = null;
                try
                {
                    pending = step() ?? throw new InvalidOperationException("Coroutine step returned no iterator.");
                }
                catch (Exception ex)
                {
                    _errorHandler.LogError($"[{name}] {ex}");
                    failed = true;
                }
                if (failed)
                {
                    yield return new WaitTime(500);
                    yield break;
                }
                inner = GuardNested(pending!);
            }
            else
            {
                inner = step();
            }
            try
            {
                while (!failed)
                {
                    bool hasNext;
                    try
                    {
                        hasNext = inner.MoveNext();
                    }
                    catch (Exception ex)
                    {
                        _errorHandler.LogError($"[{name}] {ex}");
                        failed = true;
                        break;
                    }
                    if (!hasNext)
                        break;
                    yield return inner.Current;
                }
            }
            finally
            {
                (inner as IDisposable)?.Dispose();
            }

            if (failed)
                yield return new WaitTime(500);

            // The PoE2 scheduler advances nested iterators itself. Wrap each one
            // so a child failure unwinds this step instead of faulting its loop.
            IEnumerator GuardNested(IEnumerator iterator)
            {
                try
                {
                    while (!failed)
                    {
                        bool hasNext;
                        object? current = null;
                        try
                        {
                            hasNext = iterator.MoveNext();
                            if (hasNext)
                                current = iterator.Current;
                        }
                        catch (Exception ex)
                        {
                            _errorHandler.LogError($"[{name}] {ex}");
                            failed = true;
                            break;
                        }

                        if (!hasNext)
                            break;
                        yield return current is IEnumerator nested ? GuardNested(nested) : current;
                    }
                }
                finally
                {
                    try { (iterator as IDisposable)?.Dispose(); }
                    catch (Exception ex)
                    {
                        if (!failed)
                            _errorHandler.LogError($"[{name}] {ex}");
                        failed = true;
                    }
                }
            }
        }

        private IEnumerator MainAreaBlockedUiRefreshCoroutine()
        {
            while (!_state.Runtime.IsShuttingDown)
            {
                if (!_settings.Enable)
                {
                    yield return new WaitTime(250);
                    continue;
                }
                try
                {
                    // Let the scheduler honor BlockedUiRefreshIntervalMs; forcing here would bypass the documented refresh interval and rebuild blocked rects redundantly.
                    _state.Services.PerformanceMonitor?.MarkInterval(IntervalKind.Area);
                    long start = Stopwatch.GetTimestamp();
                    long allocStart = GC.GetAllocatedBytesForCurrentThread();
                    using (new DlrReadScope(ProcessingSection.AreaBlockedUi))
                        _state.Services.AreaService?.UpdateScreenAreas(_gameController);
                    RecordProcessing(ProcessingSection.AreaBlockedUi, start, allocStart);
                }
                catch (Exception ex)
                {
                    _errorHandler.LogError($"[BlockedUiRefresh] {ex}");
                }

                int waitMs = SystemMath.Max(50, _settings.BlockedUiRefreshIntervalMs?.Value ?? AreaBlockedSnapshotProvider.DefaultBlockedUiRectanglesRefreshIntervalMs);
                yield return new WaitTime(waitMs);
            }
        }

        private IEnumerator ScanForAltarsLogic()
        {
            if (_state.Runtime.IsShuttingDown || _state.Services.PerformanceMonitor == null) yield break;

            _state.Services.PerformanceMonitor.StartCoroutineTiming(TimingChannel.Altar);
            long start = Stopwatch.GetTimestamp();
            long allocStart = GC.GetAllocatedBytesForCurrentThread();
            using (new DlrReadScope(ProcessingSection.Altar))
                _state.Services.AltarService?.ProcessAltarScanningLogic();
            RecordProcessing(ProcessingSection.Altar, start, allocStart);
            _state.Services.PerformanceMonitor.StopCoroutineTiming(TimingChannel.Altar);

            _state.Runtime.AltarCoroutine?.Pause();
        }

        private IEnumerator MainClickLabelCoroutine()
            => WhileEnabled(_clickLabelStep, "ClickLabel");

        internal IEnumerator ClickLabel()
        {
            ClickAutomationPort? clickPort = _state.Services.ClickAutomationPort;

            if (_state.Runtime.IsShuttingDown || _state.Services.PerformanceMonitor == null || clickPort == null) yield break;

            bool hotkeyActive = PluginClickRuntimeStateEvaluator.ResolveHotkeyActive(_state.Services);
            long readinessStart = Stopwatch.GetTimestamp();
            long readinessBytes = GC.GetAllocatedBytesForCurrentThread();
            if (hotkeyActive)
            {
                long activation = Interlocked.Exchange(ref _state.Runtime.PendingClickActivationTimestamp, 0);
                if (activation != 0)
                    _state.Services.PerformanceMonitor.RecordBreakdownStage(ProcessingSection.Click,
                        PerformanceMonitor.ClickActivationStageIndex, 0, GetElapsedMs(activation));
            }
            bool manualUiHoverMode = ResolveManualUiHoverMode(hotkeyActive);
            if (manualUiHoverMode)
            {
                if (HostGame.IsPoE2)
                    clickPort.StopKeyboardMovement();
                if (GameInputSafety.IsPaused(_gameController)
                    && _state.Services.InputHandler?.CanClickWithoutInputStateForPausedUiInteractions(_gameController) == true
                    && clickPort.TryHandlePausedUiInteractions())
                {
                    _state.Runtime.WorkFinished = true;
                    yield return new WaitTime(ClickIdleWaitMs);
                    yield break;
                }

                _state.Runtime.WorkFinished = true;
                yield return new WaitTime(ClickIdleWaitMs);
                yield break;
            }

            (PluginLazyModeContextSnapshot lazyModeContext, PluginClickRuntimeStateSnapshot runtimeState) = ResolveRegularClickRuntimeState(hotkeyActive);
            bool ultimatumHoverEnabled = _settings.IsUltimatumPreviewRequested();

            bool CanHoverWhileClicking(bool allowWhenPaused)
                => _settings.Enable?.Value == true
                    && (allowWhenPaused
                        ? _state.Services.InputHandler?.CanClickForPausedUiInteractions(_gameController, runtimeState.HasLazyModeRestrictedItems, runtimeState.IsRitualActive)
                        : _state.Services.InputHandler?.CanClick(_gameController, runtimeState.HasLazyModeRestrictedItems, runtimeState.IsRitualActive)) == true;

            PluginClickFrequencyTargetDecision frequencyTarget = PluginClickRuntimeStateEvaluator.ResolveFrequencyTargetDecision(_settings, runtimeState);
            double frequencyTargetMs = frequencyTarget.TargetIntervalMs;
            _state.Services.PerformanceMonitor.RecordClickTargetInterval(frequencyTargetMs);
            double targetTime = ResolveClickTargetTime(frequencyTargetMs);
            long elapsedSinceClickMs = _state.Services.PerformanceMonitor.GetElapsedSinceLastClickMs();
            PluginClickGateDecision gateDecision = PluginClickRuntimeStateEvaluator.ResolveRegularClickGateDecision(
                _state.Services.InputHandler,
                _gameController,
                runtimeState,
                hotkeyActive,
                elapsedSinceClickMs,
                targetTime);
            _state.Services.PerformanceMonitor.RecordBreakdownStage(ProcessingSection.Click,
                PerformanceMonitor.ClickReadinessStageIndex, GC.GetAllocatedBytesForCurrentThread() - readinessBytes,
                GetElapsedMs(readinessStart));
            int idleWaitMs = ClickIdleWaitMs, frequencyWaitMaxMs = ClickFrequencyWaitMaxMs;
#if CLICKIT_POE2
            const int ritualPollMs = 5;
            clickPort.UpdateRitualWindowState();
            if (clickPort.IsVerifyingRitualClose)
                idleWaitMs = frequencyWaitMaxMs = ritualPollMs;
#endif
            if (gateDecision.IsBlocked)
            {
                if (HostGame.IsPoE2 && !gateDecision.CanClick)
                    clickPort.StopKeyboardMovement();
#if CLICKIT_POE2
                if (gateDecision.FailureReason == "Ritual window is open.")
                {
                    clickPort.CancelOffscreenPathingState();
                    bool allowed = _settings.Enable.Value
                        && _state.Services.InputHandler?.CanClickForRitualWindow(_gameController, runtimeState.HasLazyModeRestrictedItems, runtimeState.IsRitualActive) == true;
                    clickPort.TryHandleRitualWindow(allowed);
                    _state.Runtime.WorkFinished = true;
                    yield return new WaitTime(allowed ? ritualPollMs : idleWaitMs);
                    yield break;
                }
#endif
                if (gateDecision.FailureReason == "Ultimatum panel is open.")
                {
                    clickPort.CancelOffscreenPathingState();
                    bool paused = GameInputSafety.IsPaused(_gameController);
                    bool CanInteractWithUltimatum() => _settings.Enable.Value
                        && _state.Services.InputHandler?.CanClickForUltimatum(
                        _gameController, runtimeState.HasLazyModeRestrictedItems, runtimeState.IsRitualActive, paused) == true;
                    if (gateDecision.ReadyByTime && CanInteractWithUltimatum())
                    {
                        if (!ultimatumHoverEnabled || !clickPort.TryProbeUltimatumHoverDuringClick(paused, CanInteractWithUltimatum))
                            clickPort.TryHandleUltimatumWindow();
                    }
                    _state.Runtime.WorkFinished = true;
                    yield return new WaitTime(ClickIdleWaitMs);
                    yield break;
                }
                if (gateDecision.ReadyByTime
                    && gateDecision.FailureReason == "Game is paused."
                    && _state.Services.InputHandler?.CanClickForPausedUiInteractions(_gameController, runtimeState.HasLazyModeRestrictedItems, runtimeState.IsRitualActive) == true
                    && ((ultimatumHoverEnabled
                            && clickPort.TryProbeUltimatumHoverDuringClick(true, () => CanHoverWhileClicking(true)))
                        || clickPort.TryHandlePausedUiInteractions()))
                {
                    _state.Runtime.WorkFinished = true;
                    yield return new WaitTime(ClickIdleWaitMs);
                    yield break;
                }

                if (gateDecision.ShouldCancelOffscreenPathing)
                    clickPort.CancelOffscreenPathingState();

                if (_settings.DebugMode?.Value == true)
                {
                    long now = Environment.TickCount64;
                    if (now - _lastCanClickFailureLogTimestampMs >= 500)
                    {
                        _lastCanClickFailureLogTimestampMs = now;
                        int labelCount = lazyModeContext.Labels?.Count ?? 0;
                        _errorHandler.LogMessage($"[ClickLogic] blocked: reason='{gateDecision.FailureReason}', readyByTime={gateDecision.ReadyByTime}, hasRestricted={runtimeState.HasLazyModeRestrictedItems}, ritualActive={runtimeState.IsRitualActive}, labels={labelCount}", 10);
                    }
                }

                _state.Runtime.WorkFinished = true;

                if (!gateDecision.ReadyByTime && gateDecision.CanClick)
                    yield return new WaitTime(SystemMath.Clamp((int)SystemMath.Ceiling(targetTime - elapsedSinceClickMs), 1, frequencyWaitMaxMs));
                else
                    yield return new WaitTime(idleWaitMs);
                yield break;
            }

            long clickStart = Stopwatch.GetTimestamp();
            long lastDispatch = _state.Services.PerformanceMonitor.LastClickDispatchTimestampMs;
            _state.Services.PerformanceMonitor.MarkClickRunStart();
            ClickPipelineTiming.ResetSleepTime();
            var stepTimer = new CoroutineStepTimer();
            bool runRegularClick;
            using (new DlrReadScope(ProcessingSection.Click))
                runRegularClick = !ultimatumHoverEnabled
                    || !clickPort.TryProbeUltimatumHoverDuringClick(false, () => CanHoverWhileClicking(false));
            _ = ClickPipelineTiming.ConsumeSleepTimeMs();
            double beforeIteratorMs;
            if (runRegularClick)
            {
                IEnumerator iterator = clickPort.ProcessRegularClick();
                beforeIteratorMs = GetElapsedMs(clickStart);
                yield return stepTimer.Measure(iterator);
            }
            else
                beforeIteratorMs = GetElapsedMs(clickStart);
            double clickSleepMs = stepTimer.SleepMs;
            _state.Services.PerformanceMonitor.RecordClickSleepTiming(clickSleepMs);
            double activeMs = beforeIteratorMs + stepTimer.ElapsedMs;
            double processingMs = SystemMath.Max(0, activeMs - clickSleepMs);
            _state.Services.PerformanceMonitor.RecordProcessingTiming(ProcessingSection.Click, processingMs);
            _state.Services.PerformanceMonitor.RecordCoroutineTiming(TimingChannel.Click, activeMs);
            _state.Services.PerformanceMonitor.FinishClickRun(processingMs, clickSleepMs,
                frequencyTargetMs, lastDispatch != _state.Services.PerformanceMonitor.LastClickDispatchTimestampMs);

            _state.Runtime.WorkFinished = true;
            // A no-target scan does not advance the click-frequency gate. Yield briefly so
            // it cannot spin while retaining prompt detection of newly visible targets.
            if (PluginClickRuntimeStateEvaluator.ShouldPaceAfterClickAttempt(
                lastDispatch, _state.Services.PerformanceMonitor.LastClickDispatchTimestampMs))
                yield return new WaitTime(ClickNoDispatchWaitMs);
        }

        private IEnumerator MainManualUiHoverClickCoroutine()
            => WhileEnabled(_manualUiHoverStep, "ManualUiHoverClick", postStepWaitMs: 10);

        private IEnumerator ProcessManualUiHoverClick()
        {
            ClickAutomationPort? clickPort = _state.Services.ClickAutomationPort;

            if (_state.Runtime.IsShuttingDown || _state.Services.PerformanceMonitor == null || clickPort == null || _state.Services.InputHandler == null)
                yield break;

            bool hotkeyActive = PluginClickRuntimeStateEvaluator.ResolveHotkeyActive(_state.Services);
            bool manualUiHoverMode = ResolveManualUiHoverMode(hotkeyActive);
            if (!manualUiHoverMode)
                yield break;

            PluginClickRuntimeStateSnapshot runtimeState = ResolveRitualAwareRuntimeState();
            if (runtimeState.IsRitualActive)
                yield break;

            _state.Services.PerformanceMonitor.RecordClickTargetInterval(_settings.ClickFrequencyTarget.Value);
            double targetTime = ResolveClickTargetTime(_settings.ClickFrequencyTarget.Value);
            long elapsedSinceClickMs = _state.Services.PerformanceMonitor.GetElapsedSinceLastClickMs();
            PluginClickReadinessDecision gateDecision = PluginClickRuntimeStateEvaluator.ResolveManualUiHoverGateDecision(
                _state.Services.InputHandler,
                _gameController,
                elapsedSinceClickMs,
                targetTime);
            if (gateDecision.IsBlocked)
                yield break;

            IReadOnlyList<LabelOnGround>? labels = _state.Services.CachedLabels?.Value;

            _state.Services.PerformanceMonitor.StartCoroutineTiming(TimingChannel.Click);
            long hoverStart = Stopwatch.GetTimestamp();
            long hoverAllocStart = GC.GetAllocatedBytesForCurrentThread();
            ClickPipelineTiming.ResetSleepTime();
            _state.Services.PerformanceMonitor.MarkClickRunStart();
            long lastDispatch = _state.Services.PerformanceMonitor.LastClickDispatchTimestampMs;
            using (new DlrReadScope(ProcessingSection.ManualUiHover))
                clickPort.TryClickManualUiHoverLabel(labels);
            double hoverSleepMs = ClickPipelineTiming.ConsumeSleepTimeMs();
            _state.Services.PerformanceMonitor.FinishClickRun(SystemMath.Max(0, GetElapsedMs(hoverStart) - hoverSleepMs),
                hoverSleepMs, _settings.ClickFrequencyTarget.Value,
                lastDispatch != _state.Services.PerformanceMonitor.LastClickDispatchTimestampMs, "manual hover");
            _state.Services.PerformanceMonitor.RecordClickSleepTiming(hoverSleepMs);
            RecordProcessing(ProcessingSection.ManualUiHover, hoverStart, hoverAllocStart, hoverSleepMs);
            _state.Services.PerformanceMonitor.StopCoroutineTiming(TimingChannel.Click);
        }

        private IEnumerator FlareCoroutine()
        {
            if (_state.Runtime.IsShuttingDown || _state.Services.PerformanceMonitor == null) yield break;

            while (!_state.Runtime.IsShuttingDown)
            {
                if (!_settings.Enable)
                {
                    _state.Runtime.FlareDebug = "Plugin disabled";
                    yield return new WaitTime(250);
                    continue;
                }
                _state.Services.PerformanceMonitor?.MarkInterval(IntervalKind.Flare);
                yield return Guarded(_flareStep, "Flare");
                yield return new WaitTime(100);
            }
        }

        private IEnumerator LinkAutomationCoroutine()
        {
            if (_state.Runtime.IsShuttingDown) yield break;

            while (!_state.Runtime.IsShuttingDown)
            {
                if (!_settings.Enable)
                {
                    yield return new WaitTime(250);
                    continue;
                }

                yield return Guarded(_linkStep, "FlameLink");
                yield return new WaitTime((int)LinkAutomationPolicy.PollIntervalMs);
            }
        }

        private IEnumerator ProcessLinkAutomation()
        {
            InputHandler? inputHandler = _state.Services.InputHandler;
            if (inputHandler == null)
                yield break;

            if (HostGame.IsPoE2)
            {
                _flameLinkAutomationService ??= new LinkAutomationService(_settings, _gameController, inputHandler,
                    point => _state.Services.AreaService?.PointIsInClickableArea(_gameController, point, forceBlockedUiRefresh: false) == true,
                    message => _errorHandler.LogMessage(message, 5));
                _state.Services.LinkAutomationService = _flameLinkAutomationService;
                _contingencyPlanAutomationService ??= new ContingencyPlanAutomationService(_settings, _gameController, inputHandler);
                _state.Services.ContingencyPlanAutomationService = _contingencyPlanAutomationService;
                PerformanceMonitor? monitor = _state.Services.PerformanceMonitor;
                monitor?.StartCoroutineTiming(TimingChannel.SkillAutomation);
                try
                {
                    _flameLinkAutomationService.Update();
                    _contingencyPlanAutomationService.Update();
                    (_state.Services.WhispersAutomationService ??= new(_settings, _gameController, inputHandler, whispers: true)).Update();
                }
                finally { monitor?.StopCoroutineTiming(TimingChannel.SkillAutomation); }
                yield break;
            }

            _flameLinkAutomationService ??= new LinkAutomationService(
                _settings,
                _gameController,
                inputHandler,
                point => _state.Services.AreaService?.PointIsInClickableArea(_gameController, point, forceBlockedUiRefresh: false) == true,
                message => _errorHandler.LogMessage(message, 5));
            _destructiveLinkAutomationService ??= new LinkAutomationService(
                _settings, _gameController, inputHandler,
                point => _state.Services.AreaService?.PointIsInClickableArea(_gameController, point, forceBlockedUiRefresh: false) == true,
                message => _errorHandler.LogMessage(message, 5), destructive: true);
            _vaalMoltenShellAutomationService ??= new VaalMoltenShellAutomationService(_settings, _gameController, inputHandler);
            _cooldownSkillAutomationService ??= new CooldownSkillAutomationService(_settings, _gameController, inputHandler);
            _state.Services.CooldownSkillAutomationService = _cooldownSkillAutomationService;
            _state.Services.LinkAutomationService = (_settings.CastDestructiveLinkOnMercenaries.Value || _settings.CastDestructiveLinkOnAnimateGuardian.Value || _settings.CastDestructiveLinkOnSpectres.Value) ? _destructiveLinkAutomationService : _flameLinkAutomationService;
            PerformanceMonitor? performanceMonitor = _state.Services.PerformanceMonitor;
            performanceMonitor?.StartCoroutineTiming(TimingChannel.SkillAutomation);
            try
            {
                _flameLinkAutomationService.Update();
                _destructiveLinkAutomationService.Update();
                _vaalMoltenShellAutomationService.Update();
                _cooldownSkillAutomationService.Update();
            }
            finally
            {
                performanceMonitor?.StopCoroutineTiming(TimingChannel.SkillAutomation);
            }
            yield break;
        }

        // The whole body runs synchronously (the only yield is the post-use cooldown), so timing is recorded here around the actual work — measuring around `yield return Guarded(...)` in the caller instead would span the coroutine scheduler's frame gap and report ~16ms of noise.
        private IEnumerator ProcessFlare()
        {
            if (!_settings.ClickDelveFlares)
            {
                _state.Runtime.FlareDebug = "Flares disabled";
                yield break;
            }

            PerformanceMonitor? perf = _state.Services.PerformanceMonitor;
            if (perf == null)
            {
                _state.Runtime.FlareDebug = "Performance monitor unavailable";
                yield break;
            }

            perf.StartCoroutineTiming(TimingChannel.Flare);
            long start = Stopwatch.GetTimestamp();
            long allocStart = GC.GetAllocatedBytesForCurrentThread();
            long now = Environment.TickCount64;
            Entity? player = _gameController?.Player;
            bool usedFlare = false;

            using (new DlrReadScope(ProcessingSection.Flare))
            {
                if (player != null)
                {
                    // Player.Buffs materializes every buff wrapper and FindDarknessDebuffCharges reads each buff's Name/Charges over the obfuscated game types. Cache the decision inputs per player address with a short window; the darkness-debuff decision tolerates 200ms staleness.
                    if (now - _flareCacheAtMs >= FlareCacheWindowMs || player.Address != _flarePlayerOwnerAddress)
                    {
                        _flarePlayerOwnerAddress = player.Address;
                        _flareCacheAtMs = now;
                        _cachedFlareCharges = PluginDelveFlarePolicy.FindDarknessDebuffCharges(player.Buffs);
                        _cachedFlareHealth = GetPlayerHealthPercent();
                        _cachedFlareEnergyShield = GetPlayerEnergyShieldPercent();
                    }

                    bool useFlare = PluginDelveFlarePolicy.ShouldUseFlare(
                        _cachedFlareCharges,
                        _settings.DarknessDebuffStacks.Value,
                        _cachedFlareHealth,
                        _settings.DelveFlareHealthThreshold.Value,
                        _cachedFlareEnergyShield,
                        _settings.DelveFlareEnergyShieldThreshold.Value);
                    bool backgroundAllowed = false;
                    string? failureReason = null;
                    Keys flareKey = _settings.DelveFlareHotkeyBinding & Keys.KeyCode;
                    if (useFlare)
                    {
                        InputHandler? inputHandler = _state.Services.InputHandler;
                        backgroundAllowed = flareKey != Keys.None && !Keyboard.IsKeyDown(flareKey)
                            && inputHandler?.CanPerformBackgroundAutomation(_gameController!) == true && !Mouse.DisableNativeInput;
                        if (!backgroundAllowed && _settings.DebugMode.Value)
                            failureReason = flareKey == Keys.None ? "flare hotkey unbound" : Keyboard.IsKeyDown(flareKey) ? "flare hotkey held"
                                : inputHandler == null ? "input handler unavailable" : Mouse.DisableNativeInput ? "native input disabled" : "background safety gate blocked";
                    }

                    if (_settings.DebugMode.Value)
                        _state.Runtime.FlareDebug = $"evaluatedAt={now} inputsAt={_flareCacheAtMs} stacks={_cachedFlareCharges}/{_settings.DarknessDebuffStacks.Value} health={_cachedFlareHealth:F1}/{_settings.DelveFlareHealthThreshold.Value}% es={_cachedFlareEnergyShield:F1}/{_settings.DelveFlareEnergyShieldThreshold.Value}% thresholdsMet={useFlare} backgroundAllowed={backgroundAllowed} reason={failureReason ?? "none"} flareKey={_settings.DelveFlareHotkeyBinding}";

                    if (useFlare && backgroundAllowed && _settings.ClickDelveFlares)
                    {
                        usedFlare = _state.Services.InputHandler?.TryDispatchBackgroundInput(_gameController!,
                            () => Keyboard.KeyPressHotkey(_settings.DelveFlareHotkey, 50)) == true;
                        if (usedFlare)
                            _errorHandler.LogMessage($"Used delve flare (buff charges: {_cachedFlareCharges}, health: {_cachedFlareHealth:F1}%, es: {_cachedFlareEnergyShield:F1}%)", 5);
                    }
                }
                else
                    _state.Runtime.FlareDebug = "Player unavailable";
            }

            RecordProcessing(ProcessingSection.Flare, start, allocStart);
            perf.StopCoroutineTiming(TimingChannel.Flare);

            if (usedFlare)
                yield return new WaitTime(1000);
        }

        internal float GetPlayerHealthPercent()
            => GetPlayerStatPercent(static life => life.Health.Current, static life => life.Health.Max);

        internal float GetPlayerEnergyShieldPercent()
            => GetPlayerStatPercent(static life => life.EnergyShield.Current, static life => life.EnergyShield.Max);

        private float GetPlayerStatPercent(Func<Life, int> currentSelector, Func<Life, int> maxSelector)
        {
#if RUNTIME_EXILECORE
            try
            {
                Entity? player = _gameController?.Player;
                if (player == null)
                    return float.NaN;

                Life life = player.GetComponent<Life>();
                if (life == null)
                    return float.NaN;

                int max = maxSelector(life);
                int current = currentSelector(life);
                return current < 0 || max < current ? float.NaN : max == 0 ? 0f : (float)current / max * 100f;
            }
            catch
            {
                return float.NaN;
            }
#else
            return float.NaN;
#endif
        }
    }
}
