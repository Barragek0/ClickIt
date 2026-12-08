namespace ClickIt.Tests.Shared.Input
{
    [TestClass]
    public class KeyboardHostTests
    {
        [DataTestMethod]
        [DataRow(Keys.LButton, false, Keys.LButton)]
        [DataRow(Keys.RButton, false, Keys.RButton)]
        [DataRow(Keys.LButton, true, Keys.RButton)]
        [DataRow(Keys.RButton, true, Keys.LButton)]
        [DataRow(Keys.F1, true, Keys.F1)]
        [TestCategory("Boundary")]
        public void AsyncMousePolling_RespectsTheLogicalButtonMapping(Keys key, bool swapped, Keys expected)
            => Keyboard.ResolvePhysicalMouseKey(key, swapped).Should().Be(expected);

        [TestMethod]
        [TestCategory("Regression")]
        public void MissingController_ReleasesTheObservedHotkeyEdge_WithoutClearingTheToggle()
        {
            ClickItSettings settings = new();
            settings.ClickLabelKey = new HotkeyNodeV2(Keys.F5);
            settings.ClickHotkeyToggleMode.Value = true;
            InputHandler handler = new(settings);
            object state = RuntimeMemberAccessor.GetRequiredMemberValue(handler, "_hotkeyStateService")!;
            RuntimeMemberAccessor.SetRequiredMember(state, "_clickHotkeyToggled", true);
            RuntimeMemberAccessor.SetRequiredMember(state, "_clickHotkeyWasDown", true);

            handler.IsClickHotkeyActiveForCurrentInputState().Should().BeTrue();

            RuntimeMemberAccessor.GetRequiredMemberValue(state, "_clickHotkeyWasDown").Should().Be(false);
            RuntimeMemberAccessor.GetRequiredMemberValue(state, "_clickHotkeyToggled").Should().Be(true);
        }
    }
}
