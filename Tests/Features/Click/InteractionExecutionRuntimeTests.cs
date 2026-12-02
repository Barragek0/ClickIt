namespace ClickIt.Tests.Features.Click
{
    [TestClass]
    public class InteractionExecutionRuntimeTests
    {
        [TestMethod]
        [TestCategory("Regression")]
        public void Execute_ForwardsLiveSettingCheckToHoldClick()
        {
            bool enabled = true;
            var runtime = new InteractionExecutionRuntime(new InteractionExecutionRuntimeDependencies(
                _ => true,
                _ => true,
                _ => { },
                (_, _, _, _, _, _, _, _) => false,
                (_, _, _, _, _, _, validate) =>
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
                (point, _, _, _, _, _, _, _) => { dispatchedPoint = point; return true; },
                (_, _, _, _, _, _, _) => false,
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
                (_, _, _, _, _, _, _, _) => { clickCalls++; return true; },
                (_, _, _, _, _, _, _) => { holdCalls++; return true; },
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
                (_, _, _, _, _, _, _, _) => { clickCalls++; return true; },
                (_, _, _, _, _, _, _) => { holdCalls++; return true; },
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
                (_, _, _, _, _, _, _, _) => { clickCalls++; return false; },
                (_, _, _, _, _, _, _) => { return false; },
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
                (_, _, _, _, _, _, _, _) => { clickCalls++; return true; },
                (_, _, _, _, _, _, _) => { holdCalls++; return true; },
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
                (_, _, _, _, _, _, _, _) => { clickCalls++; return true; },
                (_, _, _, _, _, _, _) => { holdCalls++; return true; },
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
                (_, _, _, _, _, _, interval, _) => { capturedInterval = interval; return true; },
                (_, _, _, _, _, _, _) => false,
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
                (_, _, _, _, _, _, interval, _) => { capturedInterval = interval; return true; },
                (_, _, _, _, _, _, _) => false,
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
