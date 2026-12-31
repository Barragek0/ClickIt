namespace ClickIt.Tests.Features.Click
{
    [TestClass]
    public class InteractionExecutionRuntimeTests
    {
        [DataTestMethod]
        [DataRow(0)]
        [DataRow(1)]
        [DataRow(2)]
        [TestCategory("Regression")]
        public void Execute_ForwardsFinalCheckToClickHoldAndGuardedDispatch(int mode)
        {
            int finalChecks = 0;
            int intervals = 0;
            bool ready = true;
            bool Dispatch(Func<bool>? final)
            {
                ready = false;
                return final?.Invoke() == true;
            }

            var runtime = new InteractionExecutionRuntime(new InteractionExecutionRuntimeDependencies(
                _ => true, _ => true, _ => { },
                (_, _, _, _, _, _, _, _, final) => Dispatch(final),
                (_, _, _, _, _, _, _, final) => Dispatch(final),
                () => intervals++,
                PerformGuardedClick: (_, _, _, _, _, _, final, _) => Dispatch(final)));

            bool clicked = runtime.Execute(new InteractionExecutionRequest(
                Vector2.Zero, null, null, UseHoldClick: mode == 1, ForceUiHoverVerification: false,
                AllowWhenHotkeyInactive: false, AvoidCursorMove: false, OutsideWindowLogMessage: "outside",
                ValidateSettledHover: mode == 2 ? static _ => true : null,
                FinalDispatchCheck: () => { finalChecks++; return ready; }));

            clicked.Should().BeFalse();
            finalChecks.Should().Be(1);
            intervals.Should().Be(0);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void Execute_GuardedHoverAlsoRechecksDispatchAuthorization()
        {
            bool enabled = true;
            bool hoverChecked = false;
            bool pollImmediately = false;
            var runtime = new InteractionExecutionRuntime(new InteractionExecutionRuntimeDependencies(
                _ => true, _ => true, _ => { },
                (_, _, _, _, _, _, _, _, _) => false,
                (_, _, _, _, _, _, _, _) => false,
                () => { },
                PerformGuardedClick: (_, _, _, hover, _, guard, final, immediate) =>
                {
                    pollImmediately = immediate;
                    hoverChecked = hover(null);
                    enabled = false;
                    return guard?.Invoke() == true && final?.Invoke() != false;
                }));

            bool result = runtime.Execute(new InteractionExecutionRequest(
                ClickPosition: Vector2.Zero, ExpectedElement: null, Controller: null,
                UseHoldClick: false, ForceUiHoverVerification: false, AllowWhenHotkeyInactive: false,
                AvoidCursorMove: false, OutsideWindowLogMessage: "outside",
                ValidateSettledHover: _ => true, CanDispatchClick: () => enabled, PollHoverImmediately: true));

            result.Should().BeFalse();
            hoverChecked.Should().BeTrue();
            pollImmediately.Should().BeTrue();
        }

        [DataTestMethod]
        [TestCategory("Scenario")]
        [DataRow(false)]
        [DataRow(true)]
        public void Execute_ManualCursorStillMatchingDispatches(bool holdClick)
        {
            int intervals = 0;
            var runtime = new InteractionExecutionRuntime(new InteractionExecutionRuntimeDependencies(
                _ => true, _ => true, _ => { },
                (_, _, _, _, _, _, _, validate, _) => validate?.Invoke() == true,
                (_, _, _, _, _, _, validate, _) => validate?.Invoke() == true,
                () => intervals++, GetCursorPosition: () => new SystemDrawingPoint(450, 360)));

            bool executed = runtime.Execute(new InteractionExecutionRequest(
                ClickPosition: new Vector2(450, 360), ExpectedElement: null, Controller: null,
                UseHoldClick: holdClick, ForceUiHoverVerification: false, AllowWhenHotkeyInactive: true,
                AvoidCursorMove: true, OutsideWindowLogMessage: "outside", CanDispatchClick: () => true));

            executed.Should().BeTrue();
            intervals.Should().Be(1);
        }

        [DataTestMethod]
        [TestCategory("Regression")]
        [DataRow(false)]
        [DataRow(true)]
        public void Execute_ManualCursorMovementCancelsBeforeDispatch(bool holdClick)
        {
            SystemDrawingPoint? cursor = new SystemDrawingPoint(450, 360);
            int dispatchCalls = 0;
            int intervals = 0;
            bool Dispatch(Func<bool>? validate)
            {
                dispatchCalls++;
                validate.Should().NotBeNull();
                validate!().Should().BeTrue();
                cursor = new SystemDrawingPoint(451, 360);
                return validate();
            }

            var runtime = new InteractionExecutionRuntime(new InteractionExecutionRuntimeDependencies(
                _ => true,
                point => point == new Vector2(100, 200),
                _ => { },
                (_, _, _, _, _, _, _, validate, _) => Dispatch(validate),
                (_, _, _, _, _, _, validate, _) => Dispatch(validate),
                () => intervals++,
                GetCursorPosition: () => cursor));
            bool executed = runtime.Execute(new InteractionExecutionRequest(
                ClickPosition: new Vector2(450, 360), ExpectedElement: null, Controller: null,
                UseHoldClick: holdClick, ForceUiHoverVerification: false, AllowWhenHotkeyInactive: true,
                AvoidCursorMove: true, OutsideWindowLogMessage: "outside", ClientClickPosition: new Vector2(100, 200)));

            executed.Should().BeFalse();
            dispatchCalls.Should().Be(1);
            intervals.Should().Be(0);
        }

        [DataTestMethod]
        [TestCategory("Regression")]
        [DataRow(false)]
        [DataRow(true)]
        public void Execute_ManualCursorStillRechecksExistingDispatchGuard(bool holdClick)
        {
            bool enabled = true;
            bool Dispatch(Func<bool>? validate)
            {
                validate.Should().NotBeNull();
                validate!().Should().BeTrue();
                enabled = false;
                return validate();
            }

            var runtime = new InteractionExecutionRuntime(new InteractionExecutionRuntimeDependencies(
                _ => true, _ => true, _ => { },
                (_, _, _, _, _, _, _, validate, _) => Dispatch(validate),
                (_, _, _, _, _, _, validate, _) => Dispatch(validate),
                () => { }, GetCursorPosition: () => new SystemDrawingPoint(450, 360)));
            bool executed = runtime.Execute(new InteractionExecutionRequest(
                ClickPosition: new Vector2(450, 360), ExpectedElement: null, Controller: null,
                UseHoldClick: holdClick, ForceUiHoverVerification: false, AllowWhenHotkeyInactive: true,
                AvoidCursorMove: true, OutsideWindowLogMessage: "outside", CanDispatchClick: () => enabled));

            executed.Should().BeFalse();
        }

        [DataTestMethod]
        [TestCategory("Boundary")]
        [DataRow(false)]
        [DataRow(true)]
        public void Execute_ManualCursorMustBeReadableAndStillAtSelectedPoint(bool unavailable)
        {
            SystemDrawingPoint? cursor = unavailable ? null : new SystemDrawingPoint(451, 360);
            int dispatchCalls = 0;
            var runtime = new InteractionExecutionRuntime(new InteractionExecutionRuntimeDependencies(
                _ => true, _ => true, _ => { },
                (_, _, _, _, _, _, _, _, _) => { dispatchCalls++; return true; },
                (_, _, _, _, _, _, _, _) => { dispatchCalls++; return true; },
                () => { }, GetCursorPosition: () => cursor));

            bool executed = runtime.Execute(new InteractionExecutionRequest(
                ClickPosition: new Vector2(450, 360), ExpectedElement: null, Controller: null,
                UseHoldClick: false, ForceUiHoverVerification: false, AllowWhenHotkeyInactive: true,
                AvoidCursorMove: true, OutsideWindowLogMessage: "outside"));

            executed.Should().BeFalse();
            dispatchCalls.Should().Be(0);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void Execute_ForwardsLiveSettingCheckToHoldClick()
        {
            bool enabled = true;
            var runtime = new InteractionExecutionRuntime(new InteractionExecutionRuntimeDependencies(
                _ => true,
                _ => true,
                _ => { },
                (_, _, _, _, _, _, _, _, _) => false,
                (_, _, _, _, _, _, validate, _) =>
                {
                    validate.Should().NotBeNull();
                    validate!().Should().BeTrue();
                    enabled = false;
                    return validate();
                },
                () => { }));

            bool executed = runtime.Execute(new InteractionExecutionRequest(
                ClickPosition: Vector2.Zero, ExpectedElement: null, Controller: null, UseHoldClick: true,
                ForceUiHoverVerification: false, AllowWhenHotkeyInactive: false, AvoidCursorMove: false,
                OutsideWindowLogMessage: "outside", CanDispatchClick: () => enabled));

            executed.Should().BeFalse();
        }

        [DataTestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void Execute_UsesClientPointForAreaCheck_AndScreenPointForDispatch(bool clientPointAllowed)
        {
            Vector2 clientPoint = new(100, 200);
            Vector2 screenPoint = new(450, 360);
            Vector2? dispatchedPoint = null;
            var runtime = new InteractionExecutionRuntime(new InteractionExecutionRuntimeDependencies(
                _ => true,
                point => point == clientPoint && clientPointAllowed,
                _ => { },
                (point, _, _, _, _, _, _, _, _) => { dispatchedPoint = point; return true; },
                (_, _, _, _, _, _, _, _) => false,
                () => { }));

            bool executed = runtime.Execute(new InteractionExecutionRequest(
                ClickPosition: screenPoint,
                ExpectedElement: null,
                Controller: null,
                UseHoldClick: false,
                ForceUiHoverVerification: false,
                AllowWhenHotkeyInactive: false,
                AvoidCursorMove: false,
                OutsideWindowLogMessage: "outside",
                ClientClickPosition: clientPoint));

            executed.Should().Be(clientPointAllowed);
            dispatchedPoint.Should().Be(clientPointAllowed ? screenPoint : null);
        }

        [TestMethod]
        public void Execute_ReturnsFalse_WhenCursorGateRejects()
        {
            int clickCalls = 0;
            int holdCalls = 0;
            int intervalCalls = 0;

            var runtime = new InteractionExecutionRuntime(new InteractionExecutionRuntimeDependencies(
                _ => false,
                _ => true,
                _ => { },
                (_, _, _, _, _, _, _, _, _) => { clickCalls++; return true; },
                (_, _, _, _, _, _, _, _) => { holdCalls++; return true; },
                () => intervalCalls++));

            bool executed = runtime.Execute(new InteractionExecutionRequest(
                ClickPosition: new Vector2(100, 200),
                ExpectedElement: null,
                Controller: null,
                UseHoldClick: false,
                ForceUiHoverVerification: false,
                AllowWhenHotkeyInactive: false,
                AvoidCursorMove: false,
                OutsideWindowLogMessage: "outside"));

            executed.Should().BeFalse();
            clickCalls.Should().Be(0);
            holdCalls.Should().Be(0);
            intervalCalls.Should().Be(0);
        }

        [TestMethod]
        public void Execute_UsesRegularClickPath_WhenHoldDisabled()
        {
            int clickCalls = 0;
            int holdCalls = 0;
            int intervalCalls = 0;

            var runtime = new InteractionExecutionRuntime(new InteractionExecutionRuntimeDependencies(
                _ => true,
                _ => true,
                _ => { },
                (_, _, _, _, _, _, _, _, _) => { clickCalls++; return true; },
                (_, _, _, _, _, _, _, _) => { holdCalls++; return true; },
                () => intervalCalls++));

            bool executed = runtime.Execute(new InteractionExecutionRequest(
                ClickPosition: new Vector2(100, 200),
                ExpectedElement: null,
                Controller: null,
                UseHoldClick: false,
                ForceUiHoverVerification: false,
                AllowWhenHotkeyInactive: false,
                AvoidCursorMove: false,
                OutsideWindowLogMessage: "outside"));

            executed.Should().BeTrue();
            clickCalls.Should().Be(1);
            holdCalls.Should().Be(0);
            intervalCalls.Should().Be(1);
        }

        [TestMethod]
        public void Execute_ReturnsFalse_WhenClickExecutorRejects_AndSkipsSuccessAftermath()
        {
            int clickCalls = 0;
            int intervalCalls = 0;

            var runtime = new InteractionExecutionRuntime(new InteractionExecutionRuntimeDependencies(
                _ => true,
                _ => true,
                _ => { },
                (_, _, _, _, _, _, _, _, _) => { clickCalls++; return false; },
                (_, _, _, _, _, _, _, _) => { return false; },
                () => intervalCalls++));

            bool executed = runtime.Execute(new InteractionExecutionRequest(
                ClickPosition: new Vector2(100, 200),
                ExpectedElement: null,
                Controller: null,
                UseHoldClick: false,
                ForceUiHoverVerification: false,
                AllowWhenHotkeyInactive: false,
                AvoidCursorMove: false,
                OutsideWindowLogMessage: "outside"));

            executed.Should().BeFalse("an internally-rejected click must not count as executed");
            clickCalls.Should().Be(1);
            intervalCalls.Should().Be(0, "no click interval may be recorded for a click that was not sent");
        }

        [TestMethod]
        public void Execute_UsesHoldClickPath_WhenEnabled()
        {
            int clickCalls = 0;
            int holdCalls = 0;
            int intervalCalls = 0;

            var runtime = new InteractionExecutionRuntime(new InteractionExecutionRuntimeDependencies(
                _ => true,
                _ => true,
                _ => { },
                (_, _, _, _, _, _, _, _, _) => { clickCalls++; return true; },
                (_, _, _, _, _, _, _, _) => { holdCalls++; return true; },
                () => intervalCalls++));

            bool executed = runtime.Execute(new InteractionExecutionRequest(
                ClickPosition: new Vector2(100, 200),
                ExpectedElement: null,
                Controller: null,
                UseHoldClick: true,
                ForceUiHoverVerification: false,
                AllowWhenHotkeyInactive: false,
                AvoidCursorMove: false,
                OutsideWindowLogMessage: "outside"));

            executed.Should().BeTrue();
            clickCalls.Should().Be(0);
            holdCalls.Should().Be(1);
            intervalCalls.Should().Be(1);
        }

        [TestMethod]
        public void Execute_ReturnsFalse_WhenBlockedUiGateRejects()
        {
            int clickCalls = 0;
            int holdCalls = 0;
            int intervalCalls = 0;
            string? debugMessage = null;

            var runtime = new InteractionExecutionRuntime(new InteractionExecutionRuntimeDependencies(
                _ => true,
                _ => false,
                message => debugMessage = message,
                (_, _, _, _, _, _, _, _, _) => { clickCalls++; return true; },
                (_, _, _, _, _, _, _, _) => { holdCalls++; return true; },
                () => intervalCalls++));

            bool executed = runtime.Execute(new InteractionExecutionRequest(
                ClickPosition: new Vector2(100, 200),
                ExpectedElement: null,
                Controller: null,
                UseHoldClick: false,
                ForceUiHoverVerification: false,
                AllowWhenHotkeyInactive: false,
                AvoidCursorMove: false,
                OutsideWindowLogMessage: "outside"));

            executed.Should().BeFalse();
            clickCalls.Should().Be(0);
            holdCalls.Should().Be(0);
            intervalCalls.Should().Be(0);
            debugMessage.Should().Contain("blocked UI rectangle");
        }
        [TestMethod]
        public void Execute_PassesRequestInterval_ToClickDispatch()
        {
            IntervalKind? capturedInterval = null;

            var runtime = new InteractionExecutionRuntime(new InteractionExecutionRuntimeDependencies(
                _ => true,
                _ => true,
                _ => { },
                (_, _, _, _, _, _, interval, _, _) => { capturedInterval = interval; return true; },
                (_, _, _, _, _, _, _, _) => false,
                static () => { }));

            bool executed = runtime.Execute(new InteractionExecutionRequest(
                ClickPosition: new Vector2(100, 200),
                ExpectedElement: null,
                Controller: null,
                UseHoldClick: false,
                ForceUiHoverVerification: false,
                AllowWhenHotkeyInactive: false,
                AvoidCursorMove: false,
                OutsideWindowLogMessage: "outside",
                Interval: IntervalKind.Walk));

            executed.Should().BeTrue();
            capturedInterval.Should().Be(IntervalKind.Walk);
        }

        [TestMethod]
        public void Execute_DefaultsIntervalToClick_WhenNotSpecified()
        {
            IntervalKind? capturedInterval = null;

            var runtime = new InteractionExecutionRuntime(new InteractionExecutionRuntimeDependencies(
                _ => true,
                _ => true,
                _ => { },
                (_, _, _, _, _, _, interval, _, _) => { capturedInterval = interval; return true; },
                (_, _, _, _, _, _, _, _) => false,
                static () => { }));

            runtime.Execute(new InteractionExecutionRequest(
                ClickPosition: new Vector2(100, 200),
                ExpectedElement: null,
                Controller: null,
                UseHoldClick: false,
                ForceUiHoverVerification: false,
                AllowWhenHotkeyInactive: false,
                AvoidCursorMove: false,
                OutsideWindowLogMessage: "outside"));

            capturedInterval.Should().Be(IntervalKind.Click);
        }
    }
}
