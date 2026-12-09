namespace ClickIt.Tests.Shared.Input
{
    [TestClass]
    public class InputHotkeyStateServiceTests
    {
        [TestMethod]
        [TestCategory("Regression")]
        public void ToggleKeys_DoNotGeneratePressOnPoE2FocusReturn()
        {
            var settings = new ClickItSettings
            {
                ClickLabelKey = new HotkeyNodeV2(Keys.F5),
                LazyModeDisableKey = new HotkeyNodeV2(Keys.F6)
            };
            settings.LazyMode.Value = true;
            settings.ClickHotkeyToggleMode.Value = true;
            settings.LazyModeDisableKeyToggleMode.Value = true;
            var service = new InputHotkeyStateService(settings);
            bool pressed = true;
            bool KeyDown(Keys _) => pressed;

            service.IsClickHotkeyActive(KeyDown).Should().BeTrue();
            service.IsLazyModeDisableActive(KeyDown).Should().BeTrue();
            pressed = false;
            service.IsClickHotkeyActive(KeyDown, false).Should().BeTrue();
            service.IsLazyModeDisableActive(KeyDown, false).Should().BeTrue();
            pressed = true;
            service.IsClickHotkeyActive(KeyDown).Should().Be(HostGame.IsPoE2);
            service.IsLazyModeDisableActive(KeyDown).Should().Be(HostGame.IsPoE2);
            if (!HostGame.IsPoE2)
                return;
            pressed = false;
            service.IsClickHotkeyActive(KeyDown).Should().BeTrue();
            service.IsLazyModeDisableActive(KeyDown).Should().BeTrue();
            pressed = true;
            service.IsClickHotkeyActive(KeyDown).Should().BeFalse();
            service.IsLazyModeDisableActive(KeyDown).Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ChordRequiresItsKeyAndEachConfiguredModifier()
        {
            var down = new HashSet<Keys> { Keys.F5, Keys.ControlKey, Keys.ShiftKey, Keys.Menu, Keys.RWin };
            Keys chord = Keys.F5 | Keys.Control | Keys.Shift | Keys.Alt;
            Keyboard.IsChordDown(chord, true, down.Contains).Should().BeTrue();
            foreach (Keys key in new[] { Keys.F5, Keys.ControlKey, Keys.ShiftKey, Keys.Menu, Keys.RWin })
            {
                down.Remove(key);
                Keyboard.IsChordDown(chord, true, down.Contains).Should().BeFalse();
                down.Add(key);
            }
            down.Remove(Keys.RWin);
            down.Add(Keys.LWin);
            Keyboard.IsChordDown(chord, true, down.Contains).Should().BeTrue();
            Keyboard.IsChordDown(Keys.None, false, _ => true).Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ClickHotkey_UsesModifierChordOnPoE2()
        {
            var settings = new ClickItSettings { ClickLabelKey = new HotkeyNodeV2(Keys.F5 | Keys.Control) };
            var service = new InputHotkeyStateService(settings);
            var down = new HashSet<Keys> { Keys.F5 };
            service.IsClickHotkeyActive(down.Contains).Should().BeFalse();
            down.Add(Keys.ControlKey);
            service.IsClickHotkeyActive(down.Contains).Should().Be(HostGame.IsPoE2);
            down.Remove(Keys.ControlKey);
            service.IsClickHotkeyActive(down.Contains).Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void HostHotkey_IncludesSeparateWindowsModifierOnPoE2()
        {
            var hotkey = new HotkeyNodeV2(new HotkeyNodeV2.HotkeyNodeValue(Keys.F5, win: true));
            var down = new HashSet<Keys> { Keys.F5 };
            Keyboard.IsHotkeyDown(hotkey, down.Contains).Should().Be(!HostGame.IsPoE2);
            down.Add(Keys.LWin);
            Keyboard.IsHotkeyDown(hotkey, down.Contains).Should().BeTrue();
        }
        [TestMethod]
        public void ResolveToggleHotkeyActive_HoldMode_ReturnsRawKeyState_AndResetsToggle()
        {
            bool toggled = true;
            bool wasDown = false;

            InputHotkeyStateService.ResolveToggleHotkeyActive(toggleModeEnabled: false, hotkeyPressed: true, ref toggled, ref wasDown).Should().BeTrue();
            InputHotkeyStateService.ResolveToggleHotkeyActive(toggleModeEnabled: false, hotkeyPressed: false, ref toggled, ref wasDown).Should().BeFalse();
            toggled.Should().BeFalse();
        }

        [TestMethod]
        public void ResolveToggleHotkeyActive_ToggleMode_PressEdgeFlipsState()
        {
            bool toggled = false;
            bool wasDown = false;

            // Fresh press edge -> toggled on.
            InputHotkeyStateService.ResolveToggleHotkeyActive(toggleModeEnabled: true, hotkeyPressed: true, ref toggled, ref wasDown).Should().BeTrue();
            // Held (no edge) -> stays on.
            InputHotkeyStateService.ResolveToggleHotkeyActive(toggleModeEnabled: true, hotkeyPressed: true, ref toggled, ref wasDown).Should().BeTrue();
            // Release.
            InputHotkeyStateService.ResolveToggleHotkeyActive(toggleModeEnabled: true, hotkeyPressed: false, ref toggled, ref wasDown).Should().BeTrue();
            // Second press edge -> toggled off.
            InputHotkeyStateService.ResolveToggleHotkeyActive(toggleModeEnabled: true, hotkeyPressed: true, ref toggled, ref wasDown).Should().BeFalse();
        }

        [TestMethod]
        public void IsClickHotkeyActive_ReturnsFalse_WhenNoBindingConfigured()
        {
            var settings = new ClickItSettings();
            settings.ClickLabelKey = new HotkeyNodeV2(Keys.None);
            var service = new InputHotkeyStateService(settings);

            service.IsClickHotkeyActive(static _ => true).Should().BeFalse();
        }

        [TestMethod]
        public void IsClickHotkeyActive_HoldMode_ReflectsKeyState()
        {
            var settings = new ClickItSettings();
            settings.ClickLabelKey = new HotkeyNodeV2(Keys.F5);
            settings.ClickHotkeyToggleMode.Value = false;
            var service = new InputHotkeyStateService(settings);

            service.IsClickHotkeyActive(static _ => true).Should().BeTrue();
            service.IsClickHotkeyActive(static _ => false).Should().BeFalse();
        }

        [TestMethod]
        public void IsLazyModeDisableActive_ToggleMode_TogglesOnFreshPressEdge()
        {
            var settings = new ClickItSettings();
            settings.LazyMode.Value = true;
            settings.LazyModeDisableKeyToggleMode.Value = true;
            var service = new InputHotkeyStateService(settings);

            bool keyDown = true;
            bool first = service.IsLazyModeDisableActive(_ => keyDown);
            bool held = service.IsLazyModeDisableActive(_ => keyDown);
            keyDown = false;
            service.IsLazyModeDisableActive(_ => keyDown);
            keyDown = true;
            bool second = service.IsLazyModeDisableActive(_ => keyDown);

            first.Should().BeTrue();
            held.Should().BeTrue();
            second.Should().BeFalse();
        }
    }
}
