namespace ClickIt.Tests.Features.Click.Interaction
{
    [TestClass]
    public class InteractionExecutorTests
    {
        [TestMethod]
        [TestCategory("Regression")]
        public void LockedDispatcher_UsesRitualAuthorityOnlyForExplicitRitualClicks()
        {
            var settings = new ClickItSettings();
            var executor = new InteractionExecutor(settings, new PerformanceMonitor(settings), () => true, TestWindow);
            int normalChecks = 0, ritualChecks = 0;
            var dispatcher = new LockedInteractionDispatcher(executor, _ => true,
                canDispatchAutomaticInput: (_, _) => { normalChecks++; return false; },
                canDispatchRitualInput: _ => { ritualChecks++; return (true, null); });
            var controller = UnpausedInputController.Create();

            dispatcher.PerformClick(new Vector2(-500, -500), null, controller).Should().BeFalse();
            normalChecks.Should().Be(1);
            ritualChecks.Should().Be(0);
            dispatcher.PerformClick(new Vector2(-500, -500), null, controller, ritualWindowClick: true,
                canDispatchClick: () => false).Should().BeFalse();
            normalChecks.Should().Be(1);
            ritualChecks.Should().Be(1);
            dispatcher.PerformClick(new Vector2(-500, -500), null, controller, ritualWindowClick: true,
                allowWhenHotkeyInactive: true).Should().BeFalse();
            ritualChecks.Should().Be(1);
            var withoutRitualAuthority = new LockedInteractionDispatcher(executor, _ => true);
            withoutRitualAuthority.PerformClick(new Vector2(-500, -500), null, controller, ritualWindowClick: true).Should().BeFalse();
        }

        [DataTestMethod]
        [DataRow(true)]
        [DataRow(false)]
        [TestCategory("Regression")]
        public void RitualPurchaseDispatchesCtrlLeftClickOnlyAfterItsFinalGuard(bool allowed)
        {
            var settings = new ClickItSettings();
            settings.LeftHanded.Value = true;
            string? report = null;
            var executor = new InteractionExecutor(settings, new PerformanceMonitor(settings), () => true, TestWindow,
                dispatchInput: action => { action(); return true; }, reportDispatchTiming: (message, _) => report = message);
            var dispatcher = new LockedInteractionDispatcher(executor, _ => true, canDispatchRitualInput: _ => (true, null));
            dispatcher.PerformClick(new Vector2(50, 50), null, UnpausedInputController.Create(),
                ritualWindowClick: true, controlLeftClick: true, finalDispatchCheck: () => allowed).Should().Be(allowed);
            if (allowed) report.Should().Contain("Ctrl+left click");
            else report.Should().BeNull();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void RitualPurchaseReportsRejectedInputAuthority()
        {
            var settings = new ClickItSettings();
            var executor = new InteractionExecutor(settings, new PerformanceMonitor(settings), () => true, TestWindow);
            var dispatcher = new LockedInteractionDispatcher(executor, _ => true, canDispatchRitualInput: _ => (false, "test Ritual authority reason"));
            string? failure = null;

            dispatcher.PerformClick(new Vector2(50, 50), null, UnpausedInputController.Create(), ritualWindowClick: true,
                reportFailure: reason => failure = reason).Should().BeFalse();
            failure.Should().Be("test Ritual authority reason");
        }

        [DataTestMethod]
        [DataRow(false, true, "game is not in the foreground")]
        [DataRow(true, false, "automatic click key state is inactive")]
        [TestCategory("Regression")]
        public void RitualPurchaseReportsTheSpecificInputGate(bool foreground, bool automaticInput, string expected)
        {
            var settings = new ClickItSettings();
            var executor = new InteractionExecutor(settings, new PerformanceMonitor(settings), () => true, TestWindow);
            var dispatcher = new LockedInteractionDispatcher(executor, _ => foreground,
                isAutomaticInputActive: () => automaticInput, canDispatchRitualInput: _ => (true, null));
            string? failure = null;

            dispatcher.PerformClick(new Vector2(50, 50), null, UnpausedInputController.Create(), ritualWindowClick: true,
                reportFailure: reason => failure = reason).Should().BeFalse();
            failure.Should().Be(expected);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void RitualPurchaseReportsInvalidClickPosition()
        {
            var settings = new ClickItSettings();
            var executor = new InteractionExecutor(settings, new PerformanceMonitor(settings), () => true, TestWindow);
            var dispatcher = new LockedInteractionDispatcher(executor, _ => true, canDispatchRitualInput: _ => (true, null));
            string? failure = null;

            dispatcher.PerformClick(new Vector2(-5000, -5000), null, UnpausedInputController.Create(), ritualWindowClick: true,
                reportFailure: reason => failure = reason).Should().BeFalse();
            failure.Should().Contain("invalid click position");
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void HeldRitualActionsUseLeftClickWithoutTheLazyModeLimiter()
        {
            var settings = new ClickItSettings();
            settings.LeftHanded.Value = true;
            settings.LazyMode.Value = true;
            settings.LazyModeClickLimiting.Value = 1000;
            List<string> reports = [];
            var executor = new InteractionExecutor(settings, new PerformanceMonitor(settings), () => true, TestWindow,
                dispatchInput: action => { action(); return true; }, reportDispatchTiming: (message, _) => reports.Add(message));
            var dispatcher = new LockedInteractionDispatcher(executor, _ => true, canDispatchRitualInput: _ => (true, null));
            var controller = UnpausedInputController.Create();
            var point = new Vector2(50, 50);

            dispatcher.PerformClick(point, null, controller).Should().BeTrue();
            dispatcher.PerformClick(point, null, controller).Should().BeFalse();
            dispatcher.PerformClick(point, null, controller, ritualWindowClick: true).Should().BeTrue();
            dispatcher.PerformClick(point, null, controller, ritualWindowClick: true).Should().BeTrue();

            reports.Should().HaveCount(3);
            reports[0].Should().Contain(" right click");
            reports.Skip(1).Should().OnlyContain(report => report.Contains(" left click"));
        }

        [DataTestMethod]
        [DataRow(0)]
        [DataRow(1)]
        [DataRow(2)]
        [TestCategory("Regression")]
        public void LockedDispatcher_RechecksAutomaticClickPolicy(int mode)
        {
            var settings = new ClickItSettings();
            settings.LazyMode.Value = true;
            var executor = new InteractionExecutor(settings, new PerformanceMonitor(settings), () => true, TestWindow);
            int checks = 0;
            int activeChecks = 0;
            var dispatcher = new LockedInteractionDispatcher(executor, _ => true,
                isAutomaticInputActive: () => { activeChecks++; return false; },
                canDispatchAutomaticInput: (_, _) => { checks++; return true; });
            GameController? controller = UnpausedInputController.Create();

            bool dispatched = mode switch
            {
                0 => dispatcher.PerformClick(new Vector2(-500, -500), null, controller),
                1 => dispatcher.PerformHoldClick(new Vector2(-500, -500), null, controller),
                _ => dispatcher.PerformGuardedClick(new Vector2(-500, -500), controller, IntervalKind.Click, static _ => true, false),
            };

            dispatched.Should().BeFalse();
            checks.Should().Be(1);
            activeChecks.Should().Be(1);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void LockedDispatcher_LeavesManualAndPortalAuthorizationToTheirOwnOwners()
        {
            var settings = new ClickItSettings();
            var executor = new InteractionExecutor(settings, new PerformanceMonitor(settings), () => true, TestWindow);
            int checks = 0;
            var dispatcher = new LockedInteractionDispatcher(executor, _ => true,
                canDispatchAutomaticInput: (_, _) => { checks++; return false; });
            GameController? controller = UnpausedInputController.Create();

            dispatcher.PerformClick(new Vector2(-500, -500), null, controller, allowWhenHotkeyInactive: true).Should().BeFalse();
            dispatcher.PerformClick(new Vector2(-500, -500), null, controller, allowWhenHotkeyInactive: true, portalScrollClick: true).Should().BeFalse();
            checks.Should().Be(0);
        }

        [DataTestMethod]
        [DataRow(0)]
        [DataRow(1)]
        [TestCategory("Regression")]
        public void LockedDispatcher_RechecksManualMode(int mode)
        {
            var settings = new ClickItSettings();
            var executor = new InteractionExecutor(settings, new PerformanceMonitor(settings), () => true, TestWindow);
            int checks = 0;
            var dispatcher = new LockedInteractionDispatcher(executor, _ => true,
                canDispatchManualInput: () => { checks++; return false; });
            GameController? controller = UnpausedInputController.Create();

            bool dispatched = mode switch
            {
                0 => dispatcher.PerformClick(new Vector2(-500, -500), null, controller, allowWhenHotkeyInactive: true, avoidCursorMove: true),
                _ => dispatcher.PerformHoldClick(new Vector2(-500, -500), null, controller, allowWhenHotkeyInactive: true, avoidCursorMove: true),
            };

            dispatched.Should().BeFalse();
            checks.Should().Be(1);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void LockedDispatcher_PortalClickDoesNotRequireManualMode()
        {
            var settings = new ClickItSettings();
            var executor = new InteractionExecutor(settings, new PerformanceMonitor(settings), () => true, TestWindow);
            int checks = 0;
            var dispatcher = new LockedInteractionDispatcher(executor, _ => true,
                canDispatchManualInput: () => { checks++; return false; });

            dispatcher.PerformClick(new Vector2(-500, -500), null, UnpausedInputController.Create(),
                allowWhenHotkeyInactive: true, portalScrollClick: true).Should().BeFalse();
            checks.Should().Be(0);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void LockedDispatcher_RejectsManualClickWhenModeChangesDuringPreparation()
        {
            var settings = new ClickItSettings();
            var monitor = new PerformanceMonitor(settings);
            var executor = new InteractionExecutor(settings, monitor, () => true,
                _ => new RectangleF(-32768, -32768, 65536, 65536));
            int checks = 0;
            var dispatcher = new LockedInteractionDispatcher(executor, _ => true,
                canDispatchManualInput: () => ++checks == 1);

            bool dispatched = dispatcher.PerformClick(new Vector2(50, 50), null, UnpausedInputController.Create(),
                allowWhenHotkeyInactive: true, avoidCursorMove: true);

            dispatched.Should().BeFalse();
            checks.Should().Be(2);
            monitor.GetDebugSnapshot().Intervals.Should().NotContainKey(IntervalKind.Click);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void InputDispatch_RechecksAuthorizationInsideDispatchBoundary()
        {
            var settings = new ClickItSettings();
            bool enabled = true;
            bool sent = false;
            var executor = new InteractionExecutor(settings, new PerformanceMonitor(settings), () => true, TestWindow,
                dispatchInput: action => { enabled = false; action(); return true; });
            MethodInfo method = typeof(InteractionExecutor).GetMethod("DispatchInput", BindingFlags.Instance | BindingFlags.NonPublic)!;

            bool result = (bool)method.Invoke(executor, [new Action(() => sent = true), new Func<bool>(() => enabled)])!;

            result.Should().BeFalse();
            sent.Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ClickChecksEligibilityBeforeHoverAndAgainInsideDispatch()
        {
            var settings = new ClickItSettings();
            settings.HumaniseMouseMovement.Value = false;
            settings.RandomiseClickTiming.Value = false;
            settings.DebugMode.Value = true;
            var monitor = new PerformanceMonitor(settings);
            bool insideDispatch = false;
            List<bool> checkLocations = [];
            var executor = new InteractionExecutor(settings, monitor, () => true,
                _ => new RectangleF(-32768, -32768, 65536, 65536),
                dispatchInput: action => { insideDispatch = true; action(); return true; });

            executor.PerformClick(new Vector2(50, 50), gameController: UnpausedInputController.Create(), avoidCursorMove: true,
                canDispatchClick: () => { checkLocations.Add(insideDispatch); return !insideDispatch; }).Should().BeFalse();

            checkLocations.Should().Equal(false, true);
            var stages = monitor.GetBreakdownStats()[ProcessingSection.Click].Stages;
            stages[PerformanceMonitor.ClickHoverStageIndex].Time.MaxMs.Should().BePositive();
            stages[PerformanceMonitor.ClickCursorMoveStageIndex].Time.MaxMs.Should().Be(0d);
        }

        [DataTestMethod]
        [DataRow(false)]
        [DataRow(true)]
        [TestCategory("Regression")]
        public void LockedDispatcher_RunsFinalCheckOnceInsideInputDispatch(bool holdClick)
        {
            var settings = new ClickItSettings { ClickLabelKey = new HotkeyNodeV2(Keys.F) };
            bool insideDispatch = false;
            int finalChecks = 0;
            var executor = new InteractionExecutor(settings, new PerformanceMonitor(settings), () => true,
                _ => new RectangleF(-32768, -32768, 65536, 65536),
                dispatchInput: action => { insideDispatch = true; action(); insideDispatch = false; return true; });
            var dispatcher = new LockedInteractionDispatcher(executor, _ => true);

            bool CheckLabel()
            {
                insideDispatch.Should().BeTrue();
                finalChecks++;
                return false;
            }

            bool result = holdClick
                ? dispatcher.PerformHoldClick(new Vector2(50, 50), null, UnpausedInputController.Create(),
                    allowWhenHotkeyInactive: true, avoidCursorMove: true, finalDispatchCheck: CheckLabel)
                : dispatcher.PerformClick(new Vector2(50, 50), null, UnpausedInputController.Create(),
                    allowWhenHotkeyInactive: true, avoidCursorMove: true, finalDispatchCheck: CheckLabel);

            result.Should().BeFalse();
            finalChecks.Should().Be(1);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void CursorMove_RejectsUnavailableForegroundInsideDispatch()
        {
            var settings = new ClickItSettings();
            bool enteredDispatch = false;
            var executor = new InteractionExecutor(settings, new PerformanceMonitor(settings), () => true, TestWindow,
                dispatchInput: action => { enteredDispatch = true; action(); return true; });
            MethodInfo method = typeof(InteractionExecutor).GetMethod("TryDispatchCursorMove", BindingFlags.Instance | BindingFlags.NonPublic)!;

            bool moved = (bool)method.Invoke(executor, [new Vector2(50, 50), null, false, false, null])!;

            enteredDispatch.Should().BeTrue();
            moved.Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void OptionalMouseControls_DefaultToEnabledWithFiveMillisecondMaximum()
        {
            var settings = new ClickItSettings();
            settings.HumaniseMouseMovement.Value.Should().BeTrue();
            settings.RandomiseClickTiming.Value.Should().BeTrue();
            InteractionExecutor.GetExtraClickDelayMs(settings, new BoundaryRandom(useMaximum: true)).Should().Be(5);

            settings.RandomiseClickTiming.Value = false;
            InteractionExecutor.GetExtraClickDelayMs(settings, new BoundaryRandom(useMaximum: true)).Should().Be(0);
        }

        [TestMethod]
        [TestCategory("Boundary")]
        [DataRow(5)]
        [DataRow(20)]
        [DataRow(50)]
        public void RandomClickTiming_UsesZeroAndTheSelectedMaximumAsInclusiveBounds(int maximum)
        {
            var settings = new ClickItSettings { RandomiseClickTiming = new(true), RandomClickDelayMs = new(maximum, 5, 50) };

            InteractionExecutor.GetExtraClickDelayMs(settings, new BoundaryRandom(useMaximum: false)).Should().Be(0);
            InteractionExecutor.GetExtraClickDelayMs(settings, new BoundaryRandom(useMaximum: true)).Should().Be(maximum);
        }

        private sealed class BoundaryRandom(bool useMaximum) : Random
        {
            public override int Next(int maxValue) => useMaximum ? maxValue - 1 : 0;
        }

        [DataTestMethod]
        [DataRow(0)]
        [DataRow(1)]
        [DataRow(2)]
        [TestCategory("Regression")]
        public void LockedDispatcher_RejectsAutomaticInputWhenLazyModeBecomesBlocked(int mode)
        {
            var settings = new ClickItSettings();
            settings.LazyMode.Value = true;
            var monitor = new PerformanceMonitor(settings);
            var executor = new InteractionExecutor(settings, monitor, () => false, TestWindow);
            var dispatcher = new LockedInteractionDispatcher(executor, _ => true, isAutomaticInputActive: () => false);
            GameController? controller = UnpausedInputController.Create();

            bool dispatched = mode switch
            {
                0 => dispatcher.PerformClick(new Vector2(50, 50), null, controller),
                1 => dispatcher.PerformHoldClick(new Vector2(50, 50), null, controller),
                _ => dispatcher.PerformGuardedClick(new Vector2(50, 50), controller, IntervalKind.Click, static _ => true, false),
            };

            dispatched.Should().BeFalse();
            monitor.GetDebugSnapshot().Intervals.Should().NotContainKey(IntervalKind.Click);
        }

        [DataTestMethod]
        [DataRow(0)]
        [DataRow(1)]
        [DataRow(2)]
        [TestCategory("Regression")]
        public void LockedDispatcher_RejectsEveryClickPathWhenGameLosesFocus(int mode)
        {
            var settings = new ClickItSettings();
            settings.LazyMode.Value = true;
            var monitor = new PerformanceMonitor(settings);
            var executor = new InteractionExecutor(settings, monitor, () => true, TestWindow);
            int focusChecks = 0;
            var dispatcher = new LockedInteractionDispatcher(executor, _ => { focusChecks++; return false; });
            GameController? controller = UnpausedInputController.Create();

            bool dispatched = mode switch
            {
                0 => dispatcher.PerformClick(new Vector2(50, 50), null, controller),
                1 => dispatcher.PerformHoldClick(new Vector2(50, 50), null, controller),
                _ => dispatcher.PerformGuardedClick(new Vector2(50, 50), controller, IntervalKind.Click, static _ => true, false),
            };

            dispatched.Should().BeFalse();
            focusChecks.Should().Be(1);
            monitor.GetDebugSnapshot().Intervals.Should().NotContainKey(IntervalKind.Click);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void LockedDispatcher_RejectsClickWhenFocusChangesDuringPreparation()
        {
            var settings = new ClickItSettings();
            var monitor = new PerformanceMonitor(settings);
            var executor = new InteractionExecutor(settings, monitor, () => true, TestWindow);
            int focusChecks = 0;
            var dispatcher = new LockedInteractionDispatcher(executor, _ => ++focusChecks == 1);

            bool dispatched = dispatcher.PerformClick(new Vector2(50, 50), null, UnpausedInputController.Create());

            dispatched.Should().BeFalse();
            focusChecks.Should().Be(2);
            monitor.GetDebugSnapshot().Intervals.Should().NotContainKey(IntervalKind.Click);
        }

        [DataTestMethod]
        [DataRow(0)]
        [DataRow(1)]
        [DataRow(2)]
        [TestCategory("Regression")]
        public void LockedDispatcher_RejectsAllClickPathsAfterShutdownStarts(int mode)
        {
            var settings = new ClickItSettings();
            var monitor = new PerformanceMonitor(settings);
            var executor = new InteractionExecutor(settings, monitor, () => true, TestWindow);
            var dispatcher = new LockedInteractionDispatcher(executor, _ => true, isInputAvailable: () => false);

            bool dispatched = mode switch
            {
                0 => dispatcher.PerformClick(new Vector2(50, 50), null, UnpausedInputController.Create()),
                1 => dispatcher.PerformHoldClick(new Vector2(50, 50), null, UnpausedInputController.Create()),
                _ => dispatcher.PerformGuardedClick(new Vector2(50, 50), UnpausedInputController.Create(), IntervalKind.Click, static _ => true, false),
            };

            dispatched.Should().BeFalse();
            monitor.GetDebugSnapshot().Intervals.Should().NotContainKey(IntervalKind.Click);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void PerformClick_RejectsShutdownDuringPreparation()
        {
            var settings = new ClickItSettings();
            var monitor = new PerformanceMonitor(settings);
            bool active = true;
            var executor = new InteractionExecutor(settings, monitor, () => { active = false; return true; }, TestWindow, isInputAvailable: () => active);

            executor.PerformClick(new Vector2(50, 50), gameController: UnpausedInputController.Create()).Should().BeFalse();
            monitor.GetDebugSnapshot().Intervals.Should().NotContainKey(IntervalKind.Click);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void PerformClick_DoesNotReportDispatchWhenInputBoundaryRejectsIt()
        {
            var settings = new ClickItSettings();
            var monitor = new PerformanceMonitor(settings);
            var executor = new InteractionExecutor(settings, monitor, () => true, TestWindow, dispatchInput: _ => false);

            executor.PerformClick(new Vector2(50, 50), gameController: UnpausedInputController.Create()).Should().BeFalse();
            monitor.GetDebugSnapshot().Intervals.Should().NotContainKey(IntervalKind.Click);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void PerformClick_RejectsClickWhenHotkeyIsReleasedDuringPreparation()
        {
            var settings = new ClickItSettings();
            settings.LazyMode.Value = false;
            var monitor = new PerformanceMonitor(settings);
            int hotkeyChecks = 0;
            var executor = new InteractionExecutor(settings, monitor, () => ++hotkeyChecks == 1, TestWindow);

            bool dispatched = executor.PerformClick(new Vector2(50, 50), gameController: UnpausedInputController.Create());

            dispatched.Should().BeFalse();
            hotkeyChecks.Should().Be(2);
            monitor.GetDebugSnapshot().Intervals.Should().NotContainKey(IntervalKind.Click);
        }

        [TestMethod]
        public void PerformClick_MarksClickInterval_WhenClickIsDispatched()
        {
            var settings = new ClickItSettings();
            var monitor = new PerformanceMonitor(settings);
            var executor = new InteractionExecutor(settings, monitor, () => true, TestWindow);

            executor.PerformClick(new Vector2(50f, 50f), gameController: UnpausedInputController.Create());
            executor.PerformClick(new Vector2(50f, 50f), gameController: UnpausedInputController.Create());

            PerformanceMetricsSnapshot snapshot = monitor.GetDebugSnapshot();
            snapshot.Intervals.Should().NotBeNull();
            snapshot.Intervals.Should().ContainKey(IntervalKind.Click);
            snapshot.Intervals![IntervalKind.Click].SampleCount.Should().Be(1);
        }

        [TestMethod]
        public void PerformClick_MarksWalkInterval_WhenWalkInterval()
        {
            var settings = new ClickItSettings();
            var monitor = new PerformanceMonitor(settings);
            var executor = new InteractionExecutor(settings, monitor, () => true, TestWindow);

            executor.PerformClick(new Vector2(50f, 50f), gameController: UnpausedInputController.Create(), interval: IntervalKind.Walk);
            executor.PerformClick(new Vector2(50f, 50f), gameController: UnpausedInputController.Create(), interval: IntervalKind.Walk);

            PerformanceMetricsSnapshot snapshot = monitor.GetDebugSnapshot();
            snapshot.Intervals.Should().NotBeNull();
            snapshot.Intervals.Should().ContainKey(IntervalKind.Walk);
            snapshot.Intervals![IntervalKind.Walk].SampleCount.Should().Be(1);
            snapshot.Intervals.Should().NotContainKey(IntervalKind.Click);
        }

        [TestMethod]
        public void PerformClick_DoesNotMarkWalkInterval_WhenWalkClickIsRejected()
        {
            var settings = new ClickItSettings();
            var monitor = new PerformanceMonitor(settings);
            var executor = new InteractionExecutor(settings, monitor, () => false, TestWindow);

            executor.PerformClick(new Vector2(50f, 50f), gameController: UnpausedInputController.Create(), interval: IntervalKind.Walk);

            monitor.GetDebugSnapshot().Intervals.Should().NotContainKey(IntervalKind.Walk);
        }

        [TestMethod]
        public void PerformClick_DoesNotMarkClickInterval_WhenClickIsRejected()
        {
            var settings = new ClickItSettings();
            var monitor = new PerformanceMonitor(settings);
            var executor = new InteractionExecutor(settings, monitor, () => false, TestWindow);

            executor.PerformClick(new Vector2(50f, 50f), gameController: UnpausedInputController.Create());

            monitor.GetDebugSnapshot().Intervals.Should().NotContainKey(IntervalKind.Click);
        }

        [TestMethod]
        public void PerformClick_LogsAndReturns_WhenLazyModeLimiterIsActive()
        {
            var settings = new ClickItSettings();
            settings.DebugMode.Value = true;
            settings.LogMessages.Value = true;
            settings.LazyMode.Value = true;
            settings.LazyModeClickLimiting.Value = 500;
            var messages = new List<string>();
            var executor = new InteractionExecutor(
                settings,
                new PerformanceMonitor(settings),
                () => true,
                TestWindow,
                new ErrorHandler(settings, static (_, _) => { }, (message, _) => messages.Add(message)));

            RuntimeMemberAccessor.SetRequiredMember(executor, "_lastClickTimestampMs", Environment.TickCount64);

            executor.PerformClick(new Vector2(10f, 20f), gameController: UnpausedInputController.Create());

            messages.Should().ContainSingle(message => message.Contains("LazyMode limiter", StringComparison.Ordinal));
        }

        [TestMethod]
        public void PerformClick_LogsAndReturns_WhenPointOutsideVirtualScreen()
        {
            var settings = new ClickItSettings();
            settings.DebugMode.Value = true;
            settings.LogMessages.Value = true;
            var messages = new List<string>();
            var executor = new InteractionExecutor(
                settings,
                new PerformanceMonitor(settings),
                () => true,
                TestWindow,
                new ErrorHandler(settings, static (_, _) => { }, (message, _) => messages.Add(message)));

            executor.PerformClick(new Vector2(-5000f, -5000f), gameController: UnpausedInputController.Create());

            messages.Should().ContainSingle(message => message.Contains("Skipping click at", StringComparison.Ordinal)
                && message.Contains("outside virtual screen bounds", StringComparison.Ordinal));
        }

        [TestMethod]
        public void PerformClickAndHold_LogsAndReturns_WhenLazyModeLimiterIsActive()
        {
            var settings = new ClickItSettings
            {
                ClickLabelKey = new HotkeyNodeV2(Keys.F)
            };
            settings.DebugMode.Value = true;
            settings.LogMessages.Value = true;
            settings.LazyMode.Value = true;
            settings.LazyModeClickLimiting.Value = 500;
            var messages = new List<string>();
            var executor = new InteractionExecutor(
                settings,
                new PerformanceMonitor(settings),
                () => true,
                TestWindow,
                new ErrorHandler(settings, static (_, _) => { }, (message, _) => messages.Add(message)));

            RuntimeMemberAccessor.SetRequiredMember(executor, "_lastClickTimestampMs", Environment.TickCount64);

            executor.PerformClickAndHold(new Vector2(10f, 20f), gameController: UnpausedInputController.Create());

            messages.Should().ContainSingle(message => message.Contains("LazyMode limiter", StringComparison.Ordinal));
        }

        [TestMethod]
        public void PerformClickAndHold_LogsAndReturns_WhenPointOutsideVirtualScreen()
        {
            var settings = new ClickItSettings
            {
                ClickLabelKey = new HotkeyNodeV2(Keys.F)
            };
            settings.DebugMode.Value = true;
            settings.LogMessages.Value = true;
            var messages = new List<string>();
            var executor = new InteractionExecutor(
                settings,
                new PerformanceMonitor(settings),
                () => true,
                TestWindow,
                new ErrorHandler(settings, static (_, _) => { }, (message, _) => messages.Add(message)));

            executor.PerformClickAndHold(new Vector2(-5000f, -5000f), gameController: UnpausedInputController.Create());

            messages.Should().ContainSingle(message => message.Contains("Skipping hold click at", StringComparison.Ordinal)
                && message.Contains("outside virtual screen bounds", StringComparison.Ordinal));
        }

        [TestMethod]
        public void PerformClick_LogsInvalidPoint_WhenHotkeyInactiveButAllowed()
        {
            var settings = new ClickItSettings();
            settings.DebugMode.Value = true;
            settings.LogMessages.Value = true;
            var messages = new List<string>();
            var executor = new InteractionExecutor(
                settings,
                new PerformanceMonitor(settings),
                () => false,
                TestWindow,
                new ErrorHandler(settings, static (_, _) => { }, (message, _) => messages.Add(message)));

            executor.PerformClick(new Vector2(-5000f, -5000f), gameController: UnpausedInputController.Create(), allowWhenHotkeyInactive: true);

            messages.Should().ContainSingle(message => message.Contains("Skipping click at", StringComparison.Ordinal)
                && message.Contains("outside virtual screen bounds", StringComparison.Ordinal));
        }

        [TestMethod]
        public void PerformClickAndHold_LogsInvalidPoint_WhenHotkeyInactiveButAllowed()
        {
            var settings = new ClickItSettings
            {
                ClickLabelKey = new HotkeyNodeV2(Keys.F)
            };
            settings.DebugMode.Value = true;
            settings.LogMessages.Value = true;
            var messages = new List<string>();
            var executor = new InteractionExecutor(
                settings,
                new PerformanceMonitor(settings),
                () => false,
                TestWindow,
                new ErrorHandler(settings, static (_, _) => { }, (message, _) => messages.Add(message)));

            executor.PerformClickAndHold(new Vector2(-5000f, -5000f), gameController: UnpausedInputController.Create(), allowWhenHotkeyInactive: true);

            messages.Should().ContainSingle(message => message.Contains("Skipping hold click at", StringComparison.Ordinal)
                && message.Contains("outside virtual screen bounds", StringComparison.Ordinal));
        }

        [DataTestMethod]
        [DataRow(false, false, false, true)]
        [DataRow(false, true, false, false)]
        [DataRow(true, false, false, false)]
        [DataRow(true, true, false, false)]
        [DataRow(false, false, true, false)]
        [DataRow(false, true, true, false)]
        [DataRow(true, false, true, false)]
        [DataRow(true, true, true, false)]
        public void ShouldSkipClickWhenNotLazyAndHotkeyInactive_ReturnsExpected(bool lazyModeEnabled, bool clickHotkeyActive, bool allowWhenHotkeyInactive, bool expected)
        {
            bool shouldSkip = InteractionExecutor.ShouldSkipClickWhenNotLazyAndHotkeyInactive(lazyModeEnabled, clickHotkeyActive, allowWhenHotkeyInactive);

            shouldSkip.Should().Be(expected);
        }

        [DataTestMethod]
        [DataRow(false, false, 0UL, 0UL, false, false)]
        [DataRow(false, true, 0UL, 999UL, false, false)]
        [DataRow(false, false, 123UL, 999UL, true, true)]
        [DataRow(true, false, 123UL, 123UL, false, false)]
        [DataRow(true, false, 123UL, 0UL, false, true)]
        [DataRow(false, false, 123UL, 999UL, false, false)]
        [DataRow(false, true, 123UL, 999UL, false, true)]
        [DataRow(false, true, 123UL, 123UL, false, false)]
        [DataRow(false, false, 123UL, 0UL, true, true)]
        [DataRow(false, false, 0UL, 999UL, true, false)]
        [DataRow(true, true, 123UL, 999UL, false, true)]
        [DataRow(true, true, 123UL, 123UL, true, false)]
        public void ShouldSkipClickDueToHoverMismatch_ReturnsExpected(
            bool lazyModeEnabled,
            bool verifyUiHoverWhenNotLazy,
            ulong expectedAddress,
            ulong hoverAddress,
            bool forceUiHoverVerification,
            bool expected)
        {
            bool shouldSkip = InteractionExecutor.ShouldSkipClickDueToHoverMismatch(
                lazyModeEnabled,
                verifyUiHoverWhenNotLazy,
                expectedAddress,
                hoverAddress,
                forceUiHoverVerification);

            shouldSkip.Should().Be(expected);
        }

        [TestMethod]
        public void ResolveClickExecutionPosition_ReturnsRequestedPosition_WhenCursorMoveIsAllowed()
        {
            Vector2 requested = new(321f, 654f);

            Vector2 resolved = InteractionExecutor.ResolveClickExecutionPosition(requested, avoidCursorMove: false);

            resolved.Should().Be(requested);
        }

        [TestMethod]
        public void ResolveClickExecutionPosition_ReturnsSuppliedCursorPosition_WhenCursorMoveIsAvoided()
        {
            Vector2 resolved = InteractionExecutor.ResolveClickExecutionPosition(
                new Vector2(321f, 654f),
                avoidCursorMove: true,
                cursorPosition: new SystemDrawingPoint(100, 200));

            resolved.Should().Be(new Vector2(100f, 200f));
        }

        [TestMethod]
        public void TryPrepareClickExecution_ReturnsTrue_AndLogsExpectedElementMissing_WhenExecutionCanProceed()
        {
            var settings = new ClickItSettings();
            settings.DebugMode.Value = true;
            settings.LogMessages.Value = true;
            var messages = new List<string>();
            var executor = new InteractionExecutor(
                settings,
                new PerformanceMonitor(settings),
                () => true,
                TestWindow,
                new ErrorHandler(settings, static (_, _) => { }, (message, _) => messages.Add(message)));

            bool ok = InvokeTryPrepareClickExecution(
                executor,
                position: new Vector2(50f, 50f),
                expectedElement: null,
                gameController: null,
                forceUiHoverVerification: false,
                allowWhenHotkeyInactive: false,
                avoidCursorMove: false,
                clickKind: "click",
                hoverMismatchMessage: "hover mismatch",
                logExpectedElementMissing: true,
                out _,
                out _);

            ok.Should().BeTrue();
            messages.Should().ContainSingle(message => message.Contains("expectedElement is null", StringComparison.Ordinal));
        }

        [TestMethod]
        public void TryPrepareClickExecution_ReturnsFalse_AndLogsHoverMismatch_WhenForcedVerificationFails()
        {
            var settings = new ClickItSettings();
            settings.DebugMode.Value = true;
            settings.LogMessages.Value = true;
            var messages = new List<string>();
            var executor = new InteractionExecutor(
                settings,
                new PerformanceMonitor(settings),
                () => true,
                TestWindow,
                new ErrorHandler(settings, static (_, _) => { }, (message, _) => messages.Add(message)));
            Element expectedElement = CreateElementWithAddress(123);

            bool ok = InvokeTryPrepareClickExecution(
                executor,
                position: new Vector2(50f, 50f),
                expectedElement: expectedElement,
                gameController: null,
                forceUiHoverVerification: true,
                allowWhenHotkeyInactive: false,
                avoidCursorMove: false,
                clickKind: "click",
                hoverMismatchMessage: "hover mismatch",
                logExpectedElementMissing: true,
                out _,
                out _);

            ok.Should().BeFalse();
            messages.Should().ContainSingle(message => message.Contains("hover mismatch", StringComparison.Ordinal));
        }

#if CLICKIT_POE2
        [DataTestMethod]
        [DataRow(false)]
        [DataRow(true)]
        [TestCategory("Regression")]
        public void PerformClick_RechecksHoverInsideInputDispatch(bool changeHover)
        {
            var settings = new ClickItSettings();
            settings.VerifyUIHoverWhenNotLazy.Value = true;
            var monitor = new PerformanceMonitor(settings);
            Element expected = CreateElementWithAddress(123);
            var state = new MutableHoverState { UIHoverElement = expected };
            var controller = (UnpausedInputController.ControllerProbe)UnpausedInputController.Create()!;
            controller.IngameState = state;
            var executor = new InteractionExecutor(settings, monitor, () => true, TestWindow,
                dispatchInput: action =>
                {
                    if (changeHover)
                        state.UIHoverElement = CreateElementWithAddress(456);
                    action();
                    return true;
                });

            bool clicked = executor.PerformClick(new Vector2(50, 50), expected, controller);

            clicked.Should().Be(!changeHover);
        }

        public sealed class MutableHoverState
        {
            public Element? UIHoverElement { get; set; }
        }

        [TestMethod]
        [TestCategory("Boundary")]
        public void TryPrepareClickExecution_RejectsUnreadableHoverState()
        {
            var settings = new ClickItSettings();
            var executor = new InteractionExecutor(settings, new PerformanceMonitor(settings), () => true, TestWindow);
            var controller = (UnpausedInputController.ControllerProbe)UnpausedInputController.Create()!;
            controller.IngameState = new object();

            bool ok = InvokeTryPrepareClickExecution(
                executor, new Vector2(50f, 50f), null, controller,
                forceUiHoverVerification: false, allowWhenHotkeyInactive: false, avoidCursorMove: true,
                clickKind: "click", hoverMismatchMessage: "hover mismatch", logExpectedElementMissing: true,
                out _, out _);

            ok.Should().BeFalse();
        }
#endif

        [TestMethod]
        public void MarkLazyModeClickCompleted_UpdatesTimestamp_WhenLazyModeEnabled()
        {
            var settings = new ClickItSettings();
            settings.LazyMode.Value = true;
            var executor = new InteractionExecutor(settings, new PerformanceMonitor(settings), () => true, TestWindow);

            InvokePrivateVoid(executor, "MarkLazyModeClickCompleted");

            ReadPrivateLong(executor, "_lastClickTimestampMs").Should().BeGreaterThan(0);
        }

        [TestMethod]
        public void MarkLazyModeClickCompleted_DoesNotUpdateTimestamp_WhenLazyModeDisabled()
        {
            var settings = new ClickItSettings();
            var executor = new InteractionExecutor(settings, new PerformanceMonitor(settings), () => true, TestWindow);
            RuntimeMemberAccessor.SetRequiredMember(executor, "_lastClickTimestampMs", 77L);

            InvokePrivateVoid(executor, "MarkLazyModeClickCompleted");

            ReadPrivateLong(executor, "_lastClickTimestampMs").Should().Be(77);
        }

        [TestMethod]
        public void TryConsumeLazyModeLimiter_ReturnsTrue_WhenNoPreviousLazyClickWasRecorded()
        {
            var settings = new ClickItSettings();
            settings.LazyMode.Value = true;
            settings.LazyModeClickLimiting.Value = 500;
            var executor = new InteractionExecutor(settings, new PerformanceMonitor(settings), () => true, TestWindow);

            InvokePrivateBool(executor, "TryConsumeLazyModeLimiter").Should().BeTrue();
        }

        [TestMethod]
        public void RestoreCursorIfLazyMode_DoesNothing_WhenLazyModeIsDisabled()
        {
            var settings = new ClickItSettings();
            settings.DebugMode.Value = true;
            settings.LogMessages.Value = true;
            var messages = new List<string>();
            var executor = new InteractionExecutor(
                settings,
                new PerformanceMonitor(settings),
                () => true,
                TestWindow,
                new ErrorHandler(settings, static (_, _) => { }, (message, _) => messages.Add(message)));

            InvokePrivateVoid(executor, "RestoreCursorIfLazyMode", [new SystemDrawingPoint(10, 20), null, false]);

            messages.Should().BeEmpty();
        }

        [TestMethod]
        public void RestoreCursorIfLazyMode_DoesNothing_WhenRestoreCursorSettingIsDisabled()
        {
            var settings = new ClickItSettings();
            settings.DebugMode.Value = true;
            settings.LogMessages.Value = true;
            settings.LazyMode.Value = true;
            settings.RestoreCursorInLazyMode.Value = false;
            var messages = new List<string>();
            var executor = new InteractionExecutor(
                settings,
                new PerformanceMonitor(settings),
                () => true,
                TestWindow,
                new ErrorHandler(settings, static (_, _) => { }, (message, _) => messages.Add(message)));

            InvokePrivateVoid(executor, "RestoreCursorIfLazyMode", [new SystemDrawingPoint(10, 20), null, false]);

            messages.Should().BeEmpty();
        }

        [TestMethod]
        public void RestoreCursorIfLazyMode_ReturnsWithoutLogging_WhenPreviousCursorPointIsUnsafe()
        {
            var settings = new ClickItSettings();
            settings.DebugMode.Value = true;
            settings.LogMessages.Value = true;
            settings.LazyMode.Value = true;
            settings.RestoreCursorInLazyMode.Value = true;
            var messages = new List<string>();
            var executor = new InteractionExecutor(
                settings,
                new PerformanceMonitor(settings),
                () => true,
                TestWindow,
                new ErrorHandler(settings, static (_, _) => { }, (message, _) => messages.Add(message)));

            InvokePrivateVoid(executor, "RestoreCursorIfLazyMode", [new SystemDrawingPoint(-5000, -5000), null, false]);

            messages.Should().BeEmpty();
        }

        [DataTestMethod]
        [TestCategory("Regression")]
        [DataRow(false, false, false, 60)]
        [DataRow(false, true, false, 0)]
        [DataRow(false, true, true, 60)]
        [DataRow(true, false, false, 0)]
        [DataRow(true, false, true, 0)]
        public void ImmediateHoverPollingSkipsOnlyTheFixedWait(bool ritual, bool immediate, bool lazy, int expectedSettle)
        {
            InteractionExecutor.HoverDelay(60, 5, ritual, immediate, lazy)
                .Should().Be(expectedSettle + 5);
        }

        private static bool InvokeTryPrepareClickExecution(
            InteractionExecutor executor,
            Vector2 position,
            Element? expectedElement,
            GameController? gameController,
            bool forceUiHoverVerification,
            bool allowWhenHotkeyInactive,
            bool avoidCursorMove,
            string clickKind,
            string hoverMismatchMessage,
            bool logExpectedElementMissing,
            out Stopwatch stopwatch,
            out SystemDrawingPoint before)
        {
            gameController ??= UnpausedInputController.Create();
            object?[] args =
            [
                position,
                expectedElement,
                gameController,
                forceUiHoverVerification,
                allowWhenHotkeyInactive,
                avoidCursorMove,
                clickKind,
                hoverMismatchMessage,
                logExpectedElementMissing,
                null,
                null,
                null,
                false,
                false,
                null,
                false
            ];

            bool result = InvokePrivate<bool>(executor, "TryPrepareClickExecution", args);
            stopwatch = (Stopwatch)args[9]!;
            before = (SystemDrawingPoint)args[10]!;
            return result;
        }

        private static RectangleF TestWindow(GameController? controller) => new(0, 0, 1920, 1080);

        private static bool InvokePrivateBool(object instance, string methodName)
            => InvokePrivate<bool>(instance, methodName, []);

        private static void InvokePrivateVoid(object instance, string methodName)
            => InvokePrivate<object?>(instance, methodName, []);

        private static void InvokePrivateVoid(object instance, string methodName, object?[] args)
            => InvokePrivate<object?>(instance, methodName, args);

        private static T InvokePrivate<T>(object instance, string methodName, object?[] args)
        {
            MethodInfo method = instance.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic)
                ?? throw new InvalidOperationException($"Unable to find method '{methodName}'.");

            object? result = method.Invoke(instance, args);
            return result is T value ? value : (T)result!;
        }

        private static long ReadPrivateLong(object instance, string memberName)
            => (long)RuntimeMemberAccessor.GetRequiredMemberValue(instance, memberName)!;

        private static Element CreateElementWithAddress(long address)
        {
            Element element = ExileCoreOpaqueFactory.CreateOpaque<Element>();
            RuntimeMemberAccessor.SetRequiredMember(element, "Address", address);
            return element;
        }

    }
}
