namespace ClickIt.Features.Click.Interaction
{
    internal sealed class InteractionExecutor(
        ClickItSettings settings,
        PerformanceMonitor performanceMonitor,
        Func<bool> isClickHotkeyActive,
        Func<GameController?, RectangleF> resolveWindow,
        ErrorHandler? errorHandler = null,
        Func<bool>? isInputAvailable = null,
        Func<Action, bool>? dispatchInput = null,
        Action<string, long>? reportDispatchTiming = null,
        Func<bool>? captureDispatchTiming = null)
    {
        private readonly ClickItSettings _settings = settings;
        private readonly PerformanceMonitor _performanceMonitor = performanceMonitor;
        private readonly Func<bool> _isClickHotkeyActive = isClickHotkeyActive;
        private readonly Func<GameController?, RectangleF> _resolveWindow = resolveWindow;
        private readonly ErrorHandler? _errorHandler = errorHandler;
        private long _lastClickTimestampMs;
        private long _successfulClickSequence;
        // Safety-sleep reading taken when a click starts, so the recorded click cost excludes the deliberate hover/post-click settles that happened inside it. Click thread only.
        private double _clickSleepStartMs;

        // Returns true only when the click was actually sent to the OS. Internal rejections (lazy limiter, hotkey inactive, UIHover mismatch, invalid point) return false so callers do not run the success aftermath (path/sticky clearing, pending-chest arming, lever cooldowns).
        internal bool PerformClick(
            Vector2 position,
            Element? expectedElement = null,
            GameController? gameController = null,
            bool forceUiHoverVerification = false,
            bool allowWhenHotkeyInactive = false,
            bool avoidCursorMove = false,
            IntervalKind interval = IntervalKind.Click,
            Func<Element?, bool>? validateSettledHover = null,
            bool allowWhenPaused = false,
            Func<bool>? canDispatchClick = null,
            Func<bool>? finalDispatchCheck = null,
            bool ritualWindowClick = false,
            bool controlLeftClick = false, Action<string>? reportFailure = null, bool pollHoverImmediately = false)
        {
            bool captureTiming = reportDispatchTiming != null && captureDispatchTiming?.Invoke() != false;
            long initialStart = captureTiming ? Stopwatch.GetTimestamp() : 0;
            if (IsPausedInputBlocked(gameController, allowWhenPaused))
            { reportFailure?.Invoke("input paused before preparation"); return false; }
            if (canDispatchClick?.Invoke() == false) return false;
            double initialMs = captureTiming ? Stopwatch.GetElapsedTime(initialStart).TotalMilliseconds : 0;

            _clickSleepStartMs = ClickPipelineTiming.ReadSleepTimeMs();
            long prepareStart = captureTiming ? Stopwatch.GetTimestamp() : 0;
            if (!TryPrepareClickExecution(
                position,
                expectedElement,
                gameController,
                forceUiHoverVerification,
                allowWhenHotkeyInactive,
                avoidCursorMove,
                "click",
                "InteractionExecutor: UIHover verification failed for current mode. Skipping click.",
                logExpectedElementMissing: true,
                out Stopwatch swTotal,
                out SystemDrawingPoint before, validateSettledHover, allowWhenPaused, ritualWindowClick, reportFailure, pollHoverImmediately))
                return false;
            double prepareMs = captureTiming ? Stopwatch.GetElapsedTime(prepareStart).TotalMilliseconds : 0;

            if (validateSettledHover != null)
            {
                try
                {
                    var state = gameController?.IngameState;
                    if (state == null || !validateSettledHover(state.UIHoverElement)
                        || ShouldSkipClickWhenNotLazyAndHotkeyInactive(
                            _settings?.LazyMode?.Value == true, _isClickHotkeyActive(), allowWhenHotkeyInactive))
                    {
                        reportFailure?.Invoke("settled hover or hotkey recheck failed");
                        RestoreCursorIfLazyMode(before, gameController, allowWhenPaused);
                        swTotal.Stop();
                        return false;
                    }
                }
                catch
                {
                    RestoreCursorIfLazyMode(before, gameController, allowWhenPaused);
                    swTotal.Stop();
                    return false;
                }
            }

            long finalCheckStart = captureTiming ? Stopwatch.GetTimestamp() : 0;
            if (IsPausedInputBlocked(gameController, allowWhenPaused))
            { reportFailure?.Invoke("input paused before dispatch"); return false; }

            Func<bool>? dispatchCheck = validateSettledHover == null && expectedElement != null
                ? () => canDispatchClick?.Invoke() != false && IsExpectedHoverCurrent(expectedElement, gameController, forceUiHoverVerification) && finalDispatchCheck?.Invoke() != false
                : finalDispatchCheck == null ? canDispatchClick : () => canDispatchClick?.Invoke() != false && finalDispatchCheck();
            dispatchCheck = GuardPreparedCursor(dispatchCheck, position, before, avoidCursorMove, allowWhenHotkeyInactive, gameController, allowWhenPaused,
                requireCursorCheck: finalDispatchCheck != null);
            bool rightButton = !ritualWindowClick && !controlLeftClick && _settings?.LeftHanded?.Value == true;
            Action click = rightButton ? Mouse.RightClick : Mouse.LeftClick;
            if (controlLeftClick)
                click = () =>
                {
                    if (!Mouse.DisableNativeInput) Keyboard.PressSkillBinding(Keys.Control | Keys.LButton, 1);
                };
            long expectedElementAddress = captureTiming ? expectedElement?.Address ?? 0 : 0;
            double finalCheckMs = captureTiming ? Stopwatch.GetElapsedTime(finalCheckStart).TotalMilliseconds : 0;
            long dispatchStart = Stopwatch.GetTimestamp();
            long dispatchBytes = GC.GetAllocatedBytesForCurrentThread();
            double dispatchSleep = ClickPipelineTiming.ReadSleepTimeMs();
            long inputSentAt = 0;
            Action actualClick = !captureTiming ? click : () => { inputSentAt = Stopwatch.GetTimestamp(); click(); };
            bool dispatched = DispatchInput(actualClick, dispatchCheck);
            double dispatchMs = Stopwatch.GetElapsedTime(dispatchStart).TotalMilliseconds;
            _performanceMonitor.RecordBreakdownStage(ProcessingSection.Click, PerformanceMonitor.ClickDispatchStageIndex,
                GC.GetAllocatedBytesForCurrentThread() - dispatchBytes,
                SystemMath.Max(0, dispatchMs - (ClickPipelineTiming.ReadSleepTimeMs() - dispatchSleep)));
            if (!dispatched)
            {
                RestoreCursorIfLazyMode(before, gameController, allowWhenPaused);
                swTotal.Stop();
                return false;
            }

            if (captureTiming)
            {
                reportDispatchTiming!($"{interval} {(controlLeftClick ? "Ctrl+left" : rightButton ? "right" : "left")} click at ({position.X:0.0},{position.Y:0.0}) element=0x{expectedElementAddress:X} initial={initialMs:0.000}ms prepare={prepareMs:0.000}ms finalCheck={finalCheckMs:0.000}ms dispatch={dispatchMs:0.000}ms (prepare includes hover settle)", inputSentAt);
            }

            _performanceMonitor.MarkInterval(interval);
            _performanceMonitor.RecordClickDispatch();
            if (!ritualWindowClick || _settings?.LazyMode?.Value == true) ClickPipelineTiming.Sleep(10);
            RestoreCursorIfLazyMode(before, gameController, allowWhenPaused);
            MarkLazyModeClickCompleted();
            Interlocked.Increment(ref _successfulClickSequence);
            // Exclude the safety sleeps (hover settle + post-click settle) so the recorded click cost is the true processing time, not the deliberate wait time.
            double trueMs = swTotal.ElapsedMilliseconds - (ClickPipelineTiming.ReadSleepTimeMs() - _clickSleepStartMs);
            _performanceMonitor.RecordSuccessfulClickTiming((long)SystemMath.Max(0, trueMs));
            swTotal.Stop();
            return true;
        }

        internal bool PerformScroll(Vector2 position, GameController gameController, int delta,
            Func<Element?, bool> validateSettledHover, Func<bool> canDispatchScroll, Func<bool> finalDispatchCheck)
        {
            if (delta == 0 || IsPausedInputBlocked(gameController, false) || !canDispatchScroll())
                return false;
            _clickSleepStartMs = ClickPipelineTiming.ReadSleepTimeMs();
            if (!TryPrepareClickExecution(position, null, gameController, false, false, false,
                "scroll", "InteractionExecutor: UIHover verification failed for scroll.", false,
                out Stopwatch timer, out SystemDrawingPoint before, validateSettledHover))
                return false;
            try
            {
                Func<bool> check = () => canDispatchScroll() && finalDispatchCheck();
                bool sent = DispatchInput(() => Mouse.Scroll(delta), GuardPreparedCursor(check, position, before,
                    false, false, gameController, false, requireCursorCheck: true));
                if (sent)
                {
                    _performanceMonitor.MarkInterval(IntervalKind.Click);
                    _performanceMonitor.RecordClickDispatch();
                }
                return sent;
            }
            finally
            {
                RestoreCursorIfLazyMode(before, gameController);
                timer.Stop();
            }
        }

        internal bool PerformClickAndHold(
            Vector2 position,
            Element? expectedElement = null,
            GameController? gameController = null,
            bool forceUiHoverVerification = false,
            bool allowWhenHotkeyInactive = false,
            bool avoidCursorMove = false,
            Func<bool>? canDispatchClick = null,
            Func<bool>? finalDispatchCheck = null)
        {
            if (GameInputSafety.ShouldBlockInput(gameController, _settings) || canDispatchClick?.Invoke() == false)
                return false;

            _clickSleepStartMs = ClickPipelineTiming.ReadSleepTimeMs();
            if (!TryConsumeLazyModeLimiter())
                return false;

            Keys clickKey = _settings.ClickLabelKeyBinding;
            if (clickKey == Keys.None)
                return false;
            if (!TryPrepareClickExecution(
                position,
                expectedElement,
                gameController,
                forceUiHoverVerification,
                allowWhenHotkeyInactive,
                avoidCursorMove,
                "hold click",
                "InteractionExecutor: UIHover verification failed for hold-click. Skipping.",
                logExpectedElementMissing: false,
                out Stopwatch swTotal,
                out SystemDrawingPoint before))
                return false;


            try
            {
                if (GameInputSafety.ShouldBlockInput(gameController, _settings) || canDispatchClick?.Invoke() == false)
                    return false;

                Func<bool>? dispatchCheck = expectedElement != null
                    ? () => canDispatchClick?.Invoke() != false && IsExpectedHoverCurrent(expectedElement, gameController, forceUiHoverVerification)
                    : canDispatchClick;
                bool rightButton = _settings?.LeftHanded?.Value == true;
                Action press = rightButton ? Mouse.RightMouseDown : Mouse.LeftMouseDown;
                Func<bool>? pressCheck = finalDispatchCheck == null ? dispatchCheck : () => dispatchCheck?.Invoke() != false && finalDispatchCheck();
                if (!DispatchInput(press, GuardPreparedCursor(pressCheck, position, before, avoidCursorMove,
                    allowWhenHotkeyInactive, gameController, allowWhenPaused: false, requireCursorCheck: finalDispatchCheck != null)))
                    return false;

                try
                {
                    while (Keyboard.IsHotkeyDown(_settings.ClickLabelKey, Keyboard.IsKeyDown) && !GameInputSafety.ShouldBlockInput(gameController, _settings)
                        && dispatchCheck?.Invoke() != false)
                        ClickPipelineTiming.Sleep(10);
                }
                finally
                {
                    if (rightButton)
                        Mouse.RightMouseUp();
                    else
                        Mouse.LeftMouseUp();
                }
            }
            finally
            {
                RestoreCursorIfLazyMode(before, gameController);
            }

            _performanceMonitor.MarkInterval(IntervalKind.Click);
            _performanceMonitor.RecordClickDispatch();
            MarkLazyModeClickCompleted();
            Interlocked.Increment(ref _successfulClickSequence);
            double trueMs = swTotal.ElapsedMilliseconds - (ClickPipelineTiming.ReadSleepTimeMs() - _clickSleepStartMs);
            _performanceMonitor.RecordSuccessfulClickTiming((long)SystemMath.Max(0, trueMs));
            swTotal.Stop();
            return true;
        }

        internal static bool ShouldSkipClickWhenNotLazyAndHotkeyInactive(bool lazyModeEnabled, bool clickHotkeyActive, bool allowWhenHotkeyInactive = false)
        {
            if (allowWhenHotkeyInactive)
                return false;

            return !lazyModeEnabled && !clickHotkeyActive;
        }

        private bool IsExpectedHoverCurrent(Element expectedElement, GameController? gameController, bool forceVerification)
        {
            if (!forceVerification && _settings.LazyMode.Value != true && _settings.VerifyUIHoverWhenNotLazy.Value != true)
                return true;
            try
            {
                long expectedAddress = expectedElement.Address;
                return expectedAddress != 0
                    && DynamicAccess.TryGetDynamicValue(gameController, DynamicAccessProfiles.GameControllerIngameState, out object? state)
                    && DynamicAccess.TryGetDynamicValue(state, DynamicAccessProfiles.UIHoverElement, out object? hover)
                    && hover is Element element && element.Address == expectedAddress;
            }
            catch
            {
                return false;
            }
        }

        internal static Vector2 ResolveClickExecutionPosition(Vector2 requestedPosition, bool avoidCursorMove)
        {
            if (!avoidCursorMove)
                return requestedPosition;

            SystemDrawingPoint cursor = Mouse.GetCursorPosition();
            return ResolveClickExecutionPosition(requestedPosition, avoidCursorMove, cursor);
        }

        internal static Vector2 ResolveClickExecutionPosition(Vector2 requestedPosition, bool avoidCursorMove, SystemDrawingPoint cursorPosition)
            => avoidCursorMove
                ? new Vector2(cursorPosition.X, cursorPosition.Y)
                : requestedPosition;

        internal static bool ShouldSkipClickDueToHoverMismatch(
            bool lazyModeEnabled,
            bool verifyUiHoverWhenNotLazy,
            ulong expectedAddress,
            ulong hoverAddress,
            bool forceUiHoverVerification = false)
        {
            bool strictHoverVerification = forceUiHoverVerification || lazyModeEnabled || verifyUiHoverWhenNotLazy;
            if (!strictHoverVerification || expectedAddress == 0)
                return false;

            return hoverAddress == 0 || hoverAddress != expectedAddress;
        }

        private bool TryPrepareClickExecution(
            Vector2 position,
            Element? expectedElement,
            GameController? gameController,
            bool forceUiHoverVerification,
            bool allowWhenHotkeyInactive,
            bool avoidCursorMove,
            string clickKind,
            string hoverMismatchMessage,
            bool logExpectedElementMissing,
            out Stopwatch swTotal,
            out SystemDrawingPoint before,
            Func<Element?, bool>? validateSettledHover = null,
            bool allowWhenPaused = false,
            bool ritualWindowClick = false, Action<string>? reportFailure = null, bool pollHoverImmediately = false)
        {
            swTotal = Stopwatch.StartNew();
            if (IsPausedInputBlocked(gameController, allowWhenPaused))
            {
                before = default;
                reportFailure?.Invoke("input paused during preparation");
                swTotal.Stop();
                return false;
            }
            before = Mouse.GetCursorPosition();

            if (!ritualWindowClick && !TryConsumeLazyModeLimiter())
            {
                swTotal.Stop();
                return false;
            }

            if (ShouldSkipClickWhenNotLazyAndHotkeyInactive(
                _settings.LazyMode.Value,
                _isClickHotkeyActive(),
                allowWhenHotkeyInactive))
            {
                swTotal.Stop();
                return false;
            }

            Vector2 executionPosition = _settings.HumaniseMouseMovement.Value || _settings.RandomiseClickTiming.Value
                ? ResolveClickExecutionPosition(position, avoidCursorMove, before)
                : ResolveClickExecutionPosition(position, avoidCursorMove);
            if (!LabelClickPointSearch.TryValidateAutomationScreenPoint(executionPosition, gameController, _resolveWindow, out string invalidPointReason))
            {
                reportFailure?.Invoke($"invalid click position: {invalidPointReason}");
                _errorHandler?.LogMessage(true, true, $"InteractionExecutor: Skipping {clickKind} at {executionPosition} ({invalidPointReason}).", 10);
                swTotal.Stop();
                return false;
            }

            if (!avoidCursorMove && !Mouse.DisableNativeInput)
            {
                if (IsPausedInputBlocked(gameController, allowWhenPaused))
                {
                    swTotal.Stop();
                    return false;
                }
                long moveStart = _settings.DebugMode.Value ? Stopwatch.GetTimestamp() : 0;
                bool moved = TryMoveCursor(executionPosition, gameController, allowWhenPaused, allowWhenDisabled: false, allowWhenHotkeyInactive);
                if (moveStart != 0)
                    _performanceMonitor.RecordBreakdownStage(ProcessingSection.Click, PerformanceMonitor.ClickCursorMoveStageIndex,
                        0, StopwatchMath.ElapsedMs(moveStart));
                if (!moved)
                { reportFailure?.Invoke("cursor movement was rejected"); return false; }
            }

            long hoverStart = _settings.DebugMode.Value ? Stopwatch.GetTimestamp() : 0;
            int randomDelayMs = GetExtraClickDelayMs(_settings, Random.Shared);
            int settleMs = _settings?.LazyMode?.Value == true ? _settings.LazyModeUIHoverSleep.Value : 10;
            int hoverDelayMs = validateSettledHover == null ? settleMs : SystemMath.Max(settleMs, 60);
            int delay = HoverDelay(hoverDelayMs, randomDelayMs, ritualWindowClick, pollHoverImmediately && validateSettledHover != null,
                _settings?.LazyMode?.Value == true);
            if (delay > 0) ClickPipelineTiming.Sleep(delay);
            long hoverDeadline = Environment.TickCount64 + hoverDelayMs;

            if (IsPausedInputBlocked(gameController, allowWhenPaused))
            {
                swTotal.Stop();
                return FinishHover(false);
            }

            Element? uiHover;
            if (validateSettledHover != null)
            {
                try
                {
                    bool verified;
                    while (!(verified = gameController?.IngameState is { } state && validateSettledHover(state.UIHoverElement))
                        && ritualWindowClick && Environment.TickCount64 < hoverDeadline
                        && !IsPausedInputBlocked(gameController, allowWhenPaused) && _isClickHotkeyActive())
                        ClickPipelineTiming.Sleep(5);
                    if (!verified
                        || ShouldSkipClickWhenNotLazyAndHotkeyInactive(_settings?.LazyMode?.Value == true, _isClickHotkeyActive(), allowWhenHotkeyInactive))
                    {
                        reportFailure?.Invoke("hover did not reach target or hotkey became inactive");
                        RestoreCursorIfLazyMode(before, gameController, allowWhenPaused);
                        swTotal.Stop();
                        return FinishHover(false);
                    }
                }
                catch
                {
                    RestoreCursorIfLazyMode(before, gameController, allowWhenPaused);
                    swTotal.Stop();
                    return FinishHover(false);
                }
                return FinishHover(true);
            }

            object? rawHover = null;
            if (gameController != null
                && (!DynamicAccess.TryGetDynamicValue(gameController, DynamicAccessProfiles.GameControllerIngameState, out object? hoverState)
                    || hoverState == null
                    || !DynamicAccess.TryGetDynamicValue(hoverState, DynamicAccessProfiles.UIHoverElement, out rawHover)
                    || (rawHover != null && rawHover is not Element)))
            {
                RestoreCursorIfLazyMode(before, gameController, allowWhenPaused);
                swTotal.Stop();
                return FinishHover(false);
            }
            uiHover = gameController == null ? null : rawHover as Element;
            bool lazyModeEnabled = _settings?.LazyMode?.Value == true;
            bool verifyUiHoverWhenNotLazy = _settings?.VerifyUIHoverWhenNotLazy?.Value != false;
            ulong expectedAddress = unchecked((ulong)(expectedElement?.Address ?? 0));
            ulong hoverAddress = unchecked((ulong)(uiHover?.Address ?? 0));

            if (ShouldSkipClickDueToHoverMismatch(lazyModeEnabled, verifyUiHoverWhenNotLazy, expectedAddress, hoverAddress, forceUiHoverVerification))
            {
                _errorHandler?.LogMessage(true, true, hoverMismatchMessage, 5);
                RestoreCursorIfLazyMode(before, gameController, allowWhenPaused);
                swTotal.Stop();
                return FinishHover(false);
            }

            if (ShouldSkipClickWhenNotLazyAndHotkeyInactive(lazyModeEnabled, _isClickHotkeyActive(), allowWhenHotkeyInactive))
            {
                RestoreCursorIfLazyMode(before, gameController, allowWhenPaused);
                swTotal.Stop();
                return FinishHover(false);
            }

            if (logExpectedElementMissing && expectedAddress == 0)
                _errorHandler?.LogMessage(true, true, "InteractionExecutor: UIHover verification skipped - expectedElement is null", 5);

            return FinishHover(true);

            bool FinishHover(bool ready)
            {
                if (hoverStart != 0)
                    _performanceMonitor.RecordBreakdownStage(ProcessingSection.Click, PerformanceMonitor.ClickHoverStageIndex,
                        0, StopwatchMath.ElapsedMs(hoverStart));
                return ready;
            }
        }

        internal static int HoverDelay(int settleMs, int randomDelayMs, bool ritualWindowClick, bool pollHoverImmediately, bool lazyMode)
            => (ritualWindowClick || pollHoverImmediately && !lazyMode ? 0 : settleMs)
                + randomDelayMs;

        private bool TryConsumeLazyModeLimiter()
        {
            if (_settings?.LazyMode?.Value == true)
            {
                int limiterMs = _settings?.LazyModeClickLimiting?.Value ?? 250;
                long now = Environment.TickCount64;
                long elapsed = now - _lastClickTimestampMs;
                if (_lastClickTimestampMs != 0 && elapsed < limiterMs)
                {
                    _errorHandler?.LogMessage(true, true, $"InteractionExecutor: Skipping click due to LazyMode limiter ({elapsed}ms < {limiterMs}ms)", 5);
                    return false;
                }
            }

            return true;
        }

        private void MarkLazyModeClickCompleted()
        {
            if (_settings?.LazyMode?.Value == true)
                _lastClickTimestampMs = Environment.TickCount64;
        }

        private bool IsPausedInputBlocked(GameController? gameController, bool allowWhenPaused)
            => isInputAvailable?.Invoke() == false || GameInputSafety.ShouldBlockInput(gameController, _settings, allowWhenPaused);

        internal static int GetExtraClickDelayMs(ClickItSettings settings, Random random)
            => settings.RandomiseClickTiming.Value
                ? random.Next(SystemMath.Clamp(settings.RandomClickDelayMs.Value,
                    ClickItSettings.RandomClickDelayMinMs, ClickItSettings.RandomClickDelayMaxMs) + 1)
                : 0;

        private Func<bool>? GuardPreparedCursor(Func<bool>? dispatchCheck, Vector2 position, SystemDrawingPoint before,
            bool avoidCursorMove, bool allowWhenHotkeyInactive, GameController? gameController, bool allowWhenPaused, bool requireCursorCheck)
        {
            if (Mouse.DisableNativeInput || (!requireCursorCheck && !_settings.HumaniseMouseMovement.Value && !_settings.RandomiseClickTiming.Value))
                return dispatchCheck;

            Vector2 expected = ResolveClickExecutionPosition(position, avoidCursorMove, before);
            return () => !IsPausedInputBlocked(gameController, allowWhenPaused) && InputHandler.IsPOEActive(gameController)
                && !ShouldSkipClickWhenNotLazyAndHotkeyInactive(_settings.LazyMode.Value, _isClickHotkeyActive(), allowWhenHotkeyInactive)
                && dispatchCheck?.Invoke() != false && Mouse.TryGetCursorPosition(out SystemDrawingPoint cursor)
                && MathF.Abs(cursor.X - expected.X) <= 1f && MathF.Abs(cursor.Y - expected.Y) <= 1f
                && LabelClickPointSearch.TryValidateAutomationScreenPoint(new Vector2(cursor.X, cursor.Y), gameController, _resolveWindow, out _);
        }

        private void RestoreCursorIfLazyMode(SystemDrawingPoint before, GameController? gameController, bool allowWhenPaused = false)
        {
            if (!IsPausedInputBlocked(gameController, allowWhenPaused) && _settings?.LazyMode?.Value == true && _settings.RestoreCursorInLazyMode?.Value == true)
                try
                {
                    int restoreDelayMs = _settings?.LazyModeRestoreCursorDelayMs?.Value ?? 10;
                    ClickPipelineTiming.Sleep(restoreDelayMs);

                    Vector2 beforeVec = new(before.X, before.Y);
                    if (!LabelClickPointSearch.TryValidateAutomationScreenPoint(beforeVec, gameController, _resolveWindow, out _))
                        return;

                    if (!Mouse.DisableNativeInput && !IsPausedInputBlocked(gameController, allowWhenPaused)
                        && !TryMoveCursor(beforeVec, gameController, allowWhenPaused, allowWhenDisabled: true, allowWhenHotkeyInactive: true))
                        return;

                    _errorHandler?.LogMessage(true, true, $"InteractionExecutor: Restored cursor to {before}", 5);
                }
                catch (Exception ex)
                {
                    _errorHandler?.LogMessage(true, true, $"InteractionExecutor: Failed to restore cursor position: {ex.Message}", 10);
                }

        }

        internal void PerformRitualHover(Vector2 point, GameController controller, Func<bool> canHover)
        {
            if (!Mouse.DisableNativeInput && LabelClickPointSearch.TryValidateAutomationScreenPoint(point, controller, _resolveWindow, out _)
                && Mouse.TryGetCursorPosition(out SystemDrawingPoint cursor) && (cursor.X != (int)point.X || cursor.Y != (int)point.Y))
                DispatchInput(() => Mouse.SetCursorPos((int)point.X, (int)point.Y),
                    () => canHover() && Mouse.TryGetCursorPosition(out SystemDrawingPoint current) && current == cursor);
        }

        private bool DispatchInput(Action input, Func<bool>? canDispatchClick = null)
        {
            if (canDispatchClick != null)
            {
                bool sent = false;
                bool entered = DispatchInput(() =>
                {
                    if (!canDispatchClick())
                        return;
                    input();
                    sent = true;
                });
                return entered && sent;
            }
            if (dispatchInput != null)
                return dispatchInput(input);
            if (isInputAvailable?.Invoke() == false)
                return false;
            input();
            return true;
        }

        private bool TryMoveCursor(Vector2 position, GameController? gameController, bool allowWhenPaused,
            bool allowWhenDisabled, bool allowWhenHotkeyInactive)
        {
            if (!_settings.HumaniseMouseMovement.Value)
                return TryDispatchCursorMove(position, gameController, allowWhenPaused, allowWhenDisabled);
            if (!Mouse.TryGetCursorPosition(out SystemDrawingPoint previous))
                return false;

            Vector2 start = new(previous.X, previous.Y);
            Vector2 destination = new((int)position.X, (int)position.Y);
            RectangleF window;
            try
            {
                if (!LabelClickPointSearch.TryGetIntersection(_resolveWindow(gameController),
                    LabelClickPointSearch.GetVirtualScreenBounds(), out window))
                    return false;
            }
            catch { return false; }
            if (!window.Contains(destination.X, destination.Y))
                return false;
            if (!window.Contains(start.X, start.Y))
                return TryDispatchCursorMove(position, gameController, allowWhenPaused, allowWhenDisabled);

            var path = MouseMovementPath.Create(start, destination, window, Mouse.GetPointerSpeed(), Random.Shared.NextSingle() * 2f - 1f,
                _settings.HumaniseMouseSpeedPercent.Value);
            long started = Stopwatch.GetTimestamp();
            double elapsedMs = 0;
            while (elapsedMs < path.DurationMs)
            {
                ClickPipelineTiming.Sleep((int)SystemMath.Min(8, SystemMath.Ceiling(path.DurationMs - elapsedMs)));
                elapsedMs = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
                if (ShouldSkipClickWhenNotLazyAndHotkeyInactive(_settings.LazyMode.Value, _isClickHotkeyActive(), allowWhenHotkeyInactive))
                    return false;
                Vector2 next = path.PositionAt(elapsedMs);
                var nextPoint = new SystemDrawingPoint((int)SystemMath.Round(next.X), (int)SystemMath.Round(next.Y));
                if (!TryDispatchCursorMove(new Vector2(nextPoint.X, nextPoint.Y), gameController, allowWhenPaused, allowWhenDisabled, previous))
                    return false;
                previous = nextPoint;
            }
            return path.DurationMs > 0 || TryDispatchCursorMove(destination, gameController, allowWhenPaused, allowWhenDisabled, previous);
        }

        private bool TryDispatchCursorMove(Vector2 position, GameController? gameController, bool allowWhenPaused, bool allowWhenDisabled,
            SystemDrawingPoint? expectedCursor = null)
        {
            bool moved = false;
            return DispatchInput(() =>
            {
                if ((!allowWhenDisabled && !_settings.Enable.Value)
                    || !InputHandler.IsPOEActive(gameController) || IsPausedInputBlocked(gameController, allowWhenPaused))
                    return;
                if (expectedCursor is { } previous)
                {
                    moved = Mouse.TryGetCursorPosition(out SystemDrawingPoint cursor) && cursor == previous
                        && Mouse.SetCursorPos((int)position.X, (int)position.Y);
                    return;
                }
                Input.SetCursorPos(new NumericsVector2(position.X, position.Y));
                moved = true;
            }) && moved;
        }
    }
}
