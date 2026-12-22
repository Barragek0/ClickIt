namespace ClickIt.Shared.Input
{
    internal static class Keyboard
    {
        private const int KEYEVENTF_EXTENDEDKEY = 0x0001;
        private const int KEYEVENTF_KEYUP = 0x0002;
        [DllImport("user32.dll")]
        private static extern uint keybd_event(byte bVk, byte bScan, int dwFlags, int dwExtraInfo);
        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int nVirtKey);
        [DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int index);
        [DllImport("user32.dll")]
        private static extern short GetKeyState(int nVirtKey);
        public static void KeyDown(Keys key)
        {
            _ = keybd_event((byte)key, 0, KEYEVENTF_EXTENDEDKEY, 0);
        }
        public static void KeyUp(Keys key)
        {
            _ = keybd_event((byte)key, 0, KEYEVENTF_EXTENDEDKEY | KEYEVENTF_KEYUP, 0);
        }
        public static void KeyPress(Keys key, int delay)
        {
            KeyDown(key);
            if (delay > 0)
                ClickPipelineTiming.Sleep(delay);
            else
                Thread.Sleep(delay);
            KeyUp(key);
        }

        internal static bool IsHotkeyDown(HotkeyNodeV2? hotkey, Func<Keys, bool> keyState)
        {
            if (hotkey?.Value == null)
                return false;
            return IsChordDown(hotkey.Value.Key, hotkey.Value.Win, keyState);
        }

        internal static bool IsChordDown(Keys chord, bool win, Func<Keys, bool> keyState)
        {
            Keys key = chord & Keys.KeyCode;
            return key != Keys.None && keyState(key)
                && ((chord & Keys.Shift) == 0 || keyState(Keys.ShiftKey))
                && ((chord & Keys.Control) == 0 || keyState(Keys.ControlKey))
                && ((chord & Keys.Alt) == 0 || keyState(Keys.Menu))
                && (!win || keyState(Keys.LWin) || keyState(Keys.RWin));
        }

        internal static void KeyPressHotkey(HotkeyNodeV2? hotkey, int delay)
        {
            if (hotkey?.Value == null)
                return;
            Keys chord = hotkey.Value.Key;
            Keys key = chord & Keys.KeyCode;
            if (key == Keys.None)
                return;

            bool shift = (chord & Keys.Shift) != 0 && !IsKeyDown(Keys.ShiftKey);
            bool control = (chord & Keys.Control) != 0 && !IsKeyDown(Keys.ControlKey);
            bool alt = (chord & Keys.Alt) != 0 && !IsKeyDown(Keys.Menu);
            bool win = hotkey.Value.Win && !IsKeyDown(Keys.LWin) && !IsKeyDown(Keys.RWin);
            try
            {
                if (shift) KeyDown(Keys.ShiftKey);
                if (control) KeyDown(Keys.ControlKey);
                if (alt) KeyDown(Keys.Menu);
                if (win) KeyDown(Keys.LWin);
                KeyPress(key, delay);
            }
            finally
            {
                if (win) KeyUp(Keys.LWin);
                if (alt) KeyUp(Keys.Menu);
                if (control) KeyUp(Keys.ControlKey);
                if (shift) KeyUp(Keys.ShiftKey);
            }
        }

        internal static void KeyPressSkillBinding(Keys binding, int delay)
        {
            if ((binding & Keys.Modifiers) != 0)
                KeyPressHotkey(new HotkeyNodeV2(binding), delay);
            else
                KeyPress(binding, delay);
        }

        internal static void PressSkillBinding(Keys binding, int delay)
        {
            Keys key = binding & Keys.KeyCode;
            if (key is not (Keys.LButton or Keys.RButton or Keys.MButton))
            {
                KeyPressSkillBinding(binding, delay);
                return;
            }

            bool shift = (binding & Keys.Shift) != 0 && !IsKeyDown(Keys.ShiftKey);
            bool control = (binding & Keys.Control) != 0 && !IsKeyDown(Keys.ControlKey);
            bool alt = (binding & Keys.Alt) != 0 && !IsKeyDown(Keys.Menu);
            try
            {
                if (shift) KeyDown(Keys.ShiftKey);
                if (control) KeyDown(Keys.ControlKey);
                if (alt) KeyDown(Keys.Menu);
                Mouse.PressButton(ResolvePhysicalMouseKey(key, GetSystemMetrics(23) != 0), delay);
            }
            finally
            {
                if (alt) KeyUp(Keys.Menu);
                if (control) KeyUp(Keys.ControlKey);
                if (shift) KeyUp(Keys.ShiftKey);
            }
        }
        public static bool IsKeyDown(Keys key)
        {
            if (HostGame.IsPoE2)
            {
                // GetAsyncKeyState reports physical mouse buttons; preserve logical button mapping.
                if (key == Keys.LButton || key == Keys.RButton)
                    key = ResolvePhysicalMouseKey(key, GetSystemMetrics(23) != 0);
                return GetAsyncKeyState((int)key) < 0;
            }
            return GetKeyState((int)key) < 0;
        }

        internal static Keys ResolvePhysicalMouseKey(Keys key, bool buttonsSwapped)
            => !buttonsSwapped ? key : key == Keys.LButton ? Keys.RButton : key == Keys.RButton ? Keys.LButton : key;

        internal static bool IsHostKeyDown(Keys key)
        {
#if CLICKIT_POE2
            return IsKeyDown(key);
#else
            return ExileCore.Input.GetKeyState(key);
#endif
        }
    }
}
