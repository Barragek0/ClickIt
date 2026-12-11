namespace ClickIt.Tests.Features.Click;

[TestClass]
public sealed class PortalScrollTests
{
    [DataTestMethod]
    [TestCategory("Boundary")]
    [DataRow(2000L, 1999L, true, true, 10L, 10L, true)]
    [DataRow(2000L, 2000L, true, true, 10L, 10L, false)]
    [DataRow(2000L, 500L, true, true, 10L, 11L, false)]
    [DataRow(2000L, 500L, false, true, 10L, 10L, false)]
    [DataRow(0L, 0L, true, true, 10L, 10L, false)]
    public void PortalWait_ReleasesOnTimeoutAreaChangeOrDisable(long deadline, long now, bool enabled,
        bool areaKnown, long initialArea, long currentArea, bool expected)
        => ClickAutomationPort.ShouldKeepPortalScrollWait(deadline, now, enabled, areaKnown, initialArea, currentArea).Should().Be(expected);

    [TestMethod]
    [TestCategory("Boundary")]
    public void PortalWait_StaysBlockedWhenAreaCannotBeReadUntilDeadline()
        => ClickAutomationPort.ShouldKeepPortalScrollWait(2000, 1000, true, true, 10, null).Should().BeTrue();

    [TestMethod]
    [TestCategory("Settings")]
    public void PortalScroll_IsDisabledWithHostSpecificDefaultKey()
    {
        var settings = new ClickItSettings();
        settings.PortalScrollAutomation.Value.Should().BeFalse();
        settings.PortalScrollHotkey.Value.Key.Should().Be(HostGame.IsPoE2 ? Keys.T : Keys.None);
    }

    [TestMethod]
    [TestCategory("Boundary")]
    public void PortalWait_UsesTheHostSpecificTimeout()
        => ClickAutomationPort.PortalScrollWaitMs.Should().Be(HostGame.IsPoE2 ? 4000 : 2000);
    [TestMethod]
    [TestCategory("Regression")]
    public void PortalVisibilityDelay_RequiresSameVisiblePortalAndRestartsWhenLost()
    {
        var delay = new PortalVisibilityDelay();
        delay.IsReady(1, 1000, 200).Should().BeFalse();
        delay.IsReady(1, 1199, 200).Should().BeFalse();
        delay.IsReady(1, 1200, 200).Should().BeTrue();
        delay.IsReady(2, 1201, 200).Should().BeFalse();
        delay.IsReady(2, 1401, 200).Should().BeTrue();
        delay.Reset();
        delay.IsReady(2, 1500, 200).Should().BeFalse();
        delay.IsReady(2, 1700, 200).Should().BeTrue();
    }

    [TestMethod]
    [TestCategory("Boundary")]
    public void PortalVisibilityDelay_UsesHostSpecificDelay()
    {
        ClickAutomationPort.PortalScrollVisibleDelayMs.Should().Be(HostGame.IsPoE2 ? 200 : 0);
        var delay = new PortalVisibilityDelay();
        delay.IsReady(1, 1000, 0).Should().BeTrue();
    }
}
